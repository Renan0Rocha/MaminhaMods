using System;
using System.Collections.Generic;
using System.IO;
using BoplMorePlayers.Network;

namespace BoplMorePlayers.Central
{
    // Uma rodada em que um jogador, o central, junta os comandos de todos e devolve os quadros prontos. No jogo original cada um
    // espera os comandos de cada um dos outros, então um engasgo na internet de qualquer pessoa para a tela de todas, e com mais
    // gente há mais engasgos. Aqui cada um só depende da própria internet e da do central.
    //
    // O central nunca espera ninguém: sem o comando de alguém, repete o último (CommandLane). Os quadros ficam guardados até o
    // fim da rodada (FrameLog), e quem ficou para trás recebe o que perdeu e alcança os outros. Como todos simulam exatamente os
    // mesmos quadros, todos veem a mesma partida.
    //
    // Se o central sai ou cai, o jogador de menor id entre os que ficaram continua a partir do quadro mais novo que alguém tiver.
    //
    // Não depende da Unity nem da Steam (CentralMode faz a ligação com o jogo), para os testes rodarem com uma rede de mentira.
    internal sealed class CentralRound
    {
        private const double StepSeconds = 1.0 / 60.0;
        private const int MaxCommandsPerPacket = 40;
        private const int MaxCommandsAtOnce = 4;
        private const int MaxFramePacketBytes = 1000;

        // Sem novidade para contar, ou com quem não está respondendo, basta falar de vez em quando.
        private const double RepeatSeconds = 1.0 / 30.0;
        private const double QuietRepeatSeconds = 0.1;
        private const double QuietAfter = 1.0;

        // No começo da rodada, o central espera todos carregarem o mapa; ao assumir o lugar de outro, espera saber até que quadro
        // cada um chegou. Passado o prazo, segue sem quem falta.
        public const double StartPatience = 20.0;
        private const double TakeoverPatience = 3.0;

        // Quando o central emudece, este jogador pergunta aos outros. Se eles respondem que também não o ouvem, outro assume; se
        // ninguém responde, ou se os outros o ouvem bem, o problema é a internet daqui. Trocar deixa o central de fora, então vale
        // esperar bastante pela volta dele. Os 10 s são os mesmos com que o jogo original e a Steam desistem de uma conexão.
        private const double AskOthersAfter = 1.0;
        private const double ReplaceHubAfter = 8.0;
        private const double OthersLostHubFor = 6.0;
        private const double LostAfter = 10.0;

        // O central que não ouve ninguém é quem ficou sem internet: para e espera, como no jogo original, em vez de seguir sozinho.
        private const double PauseAfter = 0.5;

        // O comando do próprio central valeria na hora, antes dos de todo mundo. Ele espera como os outros, mas sem passar do que
        // o jogo original já o faria esperar.
        private const int LongestLocalWait = 4;
        private const int LocalWaitReviewFrames = 60;

        // O central passa o papel adiante se a internet dele parou todos por este tempo na rodada, somando os engasgos. Só serve quem
        // teve menos da metade disso em falhas próprias e não está longe: a distância até o central atrasa os comandos de todos.
        private const double BadHubSeconds = 0.1;
        private const int NearSteps = 2;

        // Acima do limite não é mais o tempo da viagem, é a internet parada.
        private const double RoundTripWeight = 0.1;
        private const double LongestRoundTrip = 1.0;

        private sealed class Peer
        {
            public int Id;
            public CommandLane Lane = new CommandLane();
            public bool Follows;
            public int FramesReceived;
            public int Delay;
            public int Hub;
            public double HubSilence;
            public double HeardAt = double.NegativeInfinity;
            public double SentAt = double.NegativeInfinity;
        }

        private readonly SortedDictionary<int, Peer> peers = new SortedDictionary<int, Peer>();
        private readonly Queue<PlayerCommand> unconfirmed = new Queue<PlayerCommand>();
        private readonly CommandLane localLane = new CommandLane();
        private readonly PlayoutPace pace;
        private readonly Action<int, PacketWriter> send;
        private readonly PacketWriter packet = new PacketWriter(1200);
        private readonly PlayerCommand[] nextFrame = new PlayerCommand[Protocol.MaxPlayers];
        private readonly List<int> delays = new List<int>();

        private int keyboards;
        private uint newestCommand;
        private uint lastUsedCommand;
        private double commandClock;
        private uint timedCommand;
        private double timedCommandSentAt;
        private int localWait = LongestLocalWait - 1;
        private bool begun;
        private double begunAt;
        private bool following;
        private bool gathering;
        private bool replacedHub;
        private double gatherUntil;
        private double producingSince;
        private double hubHeardAt;

        // keyboards: quem joga no teclado e no mouse, um bit por jogador. É o que a sala informou; vale o que cada um disser aqui.
        public CentralRound(uint seed, int localId, int hubId, IEnumerable<int> otherIds, int keyboards, PlayoutPace pace, Action<int, PacketWriter> send)
        {
            Seed = seed;
            LocalId = localId;
            HubId = hubId;
            foreach (int id in otherIds)
            {
                peers.Add(id, new Peer { Id = id });
            }

            this.keyboards = keyboards;
            this.pace = pace;
            this.send = send;
            gathering = IsHub;
            pace.BeginRound();
        }

        public uint Seed { get; }

        public int LocalId { get; }

        public int HubId { get; private set; }

        public bool IsHub => HubId == LocalId;

        public FrameLog Frames { get; } = new FrameLog();

        // A partir daqui a simulação anda.
        public bool Started => Frames.Count > 0;

        public int Keyboards => keyboards;

        // Quantos passos se passam entre apertar um botão e ele valer.
        public int Delay { get; private set; } = 1;

        // Em segundos, do envio de um comando até o central confirmar; 0 enquanto não se sabe, e no próprio central.
        public double RoundTrip { get; private set; }

        // No central: as vezes em que ele deixou de ouvir todos ao mesmo tempo. A falha é da internet dele, e parou a tela de todos.
        public GapMeter Silence { get; } = new GapMeter();

        // A rodada acabou para este jogador, mas algum outro ainda pode estar terminando de recebê-la.
        public bool Finished { get; set; }

        public IEnumerable<int> OtherIds => peers.Keys;

        // Um quadro da tela. simulated: passos que a simulação já deu; due: passos que estão na hora. Devolve quantos passos dar a
        // mais (ou a menos, no começo) para andar junto com os outros.
        public int Update(double now, double elapsed, int simulated, int due, Func<PlayerCommand> readCommand)
        {
            if (!begun)
            {
                begun = true;
                begunAt = now;
                hubHeardAt = now;
                gatherUntil = now + StartPatience;
            }

            if (!IsHub && Started && now - hubHeardAt > ReplaceHubAfter && OthersLostHubToo(now))
            {
                RemovePlayer(HubId, now);
            }

            int extra = 0;
            if (!IsHub)
            {
                if (Started)
                {
                    ReadCommands(now, elapsed, readCommand);
                    extra = Follow(simulated, due);
                }
            }
            else if (!gathering || FinishGathering(now))
            {
                ReadCommands(now, elapsed, readCommand);
                Silence.Add(elapsed, HearsNobody(now, elapsed));
                if (!HearsNobody(now, PauseAfter))
                {
                    // O relógio da simulação só anda depois do primeiro quadro.
                    Produce(Math.Max(1, simulated + due));
                }
            }

            // Os quadros prontos que faltam simular, contando o de agora, e os comandos que ainda não viraram quadro.
            int unused = IsHub ? localLane.Waiting : (int)Math.Min(newestCommand - lastUsedCommand, MaxCommandsPerPacket);
            Delay = Math.Max(1, Frames.Count - simulated + unused - 1);
            Send(now);
            return extra;
        }

        public void RemovePlayer(int id, double now)
        {
            if (!peers.Remove(id) || id != HubId)
            {
                return;
            }

            HubId = LocalId;
            foreach (int other in peers.Keys)
            {
                HubId = Math.Min(HubId, other);
            }

            replacedHub = true;
            hubHeardAt = now;
            if (IsHub)
            {
                gathering = true;
                gatherUntil = now + (Started ? TakeoverPatience : StartPatience);
            }
        }

        // Sem notícias por tanto tempo que não adianta mais esperar.
        public bool IsLost(double now)
        {
            if (!begun || peers.Count == 0)
            {
                return false;
            }

            double patience = Started ? LostAfter : StartPatience + LostAfter;
            return IsHub ? now - begunAt > patience && HearsNobody(now, LostAfter) : now - hubHeardAt > patience;
        }

        // No central: este jogador caiu, e os outros continuam aqui.
        public bool HasLost(int id, double now)
        {
            return IsHub && Started && !HearsNobody(now, QuietAfter) && peers.TryGetValue(id, out Peer peer)
                   && now - Math.Max(peer.HeardAt, producingSince) > LostAfter;
        }

        // No central: as falhas da internet de um jogador, incluindo as que foram da internet daqui.
        public GapMeter GapsOf(int id) => peers.TryGetValue(id, out Peer peer) ? peer.Lane.Gaps : null;

        // No central, ao fim da rodada: quem deve ser o central da próxima.
        public int NextHub()
        {
            if (Silence.Total < BadHubSeconds)
            {
                return LocalId;
            }

            int nearest = int.MaxValue;
            foreach (Peer peer in peers.Values)
            {
                nearest = Math.Min(nearest, peer.Delay);
            }

            Peer steadiest = null;
            foreach (Peer peer in peers.Values)
            {
                if (peer.Delay <= nearest + NearSteps && (steadiest == null || peer.Lane.Gaps.Total < steadiest.Lane.Gaps.Total))
                {
                    steadiest = peer;
                }
            }

            return steadiest != null && steadiest.Lane.Gaps.Total - Silence.Total < Silence.Total / 2 ? steadiest.Id : LocalId;
        }

        public void OnCommands(int from, PacketReader reader, double now)
        {
            if (!peers.TryGetValue(from, out Peer peer))
            {
                return;
            }

            peer.Hub = reader.ReadByte();
            bool usesKeyboard = reader.ReadByte() != 0;
            int framesReceived = (int)reader.ReadUInt32();
            peer.HubSilence = reader.ReadByte() * 0.1;
            peer.Delay = reader.ReadByte();
            uint newest = reader.ReadUInt32();
            int count = reader.ReadByte();
            if (count > newest)
            {
                throw new InvalidDataException($"{count} comandos, mas o mais novo é o {newest}.");
            }

            peer.HeardAt = now;
            if (!IsHub)
            {
                if (peer.HubSilence >= AskOthersAfter && now - peer.SentAt >= QuietRepeatSeconds)
                {
                    SendCommands(peer.Id, now);
                }

                return;
            }

            if (peer.Hub != LocalId)
            {
                return;
            }

            peer.Follows = true;
            peer.FramesReceived = Math.Max(peer.FramesReceived, framesReceived);
            if (!Started)
            {
                keyboards = usesKeyboard ? keyboards | Bit(from) : keyboards & ~Bit(from);
            }

            for (uint number = newest - (uint)count + 1; number <= newest; number++)
            {
                byte angle = reader.ReadByte();
                peer.Lane.Add(number, new PlayerCommand(angle, reader.ReadUInt16()));
            }

            if (Finished)
            {
                SendFrames(peer.Id, peer.FramesReceived + 1, now);
            }
        }

        public void OnFrames(int from, PacketReader reader, double now)
        {
            uint received = reader.ReadUInt32();
            uint used = reader.ReadUInt32();
            int hubKeyboards = reader.ReadByte();
            int hubFrames = (int)reader.ReadUInt32();
            if (IsHub)
            {
                // Quem chegou mais longe manda ao novo central os quadros que ele não recebeu do anterior.
                if (gathering)
                {
                    Frames.Read(reader);
                }

                return;
            }

            if (from != HubId)
            {
                return;
            }

            hubHeardAt = now;
            while (unconfirmed.Count > 0 && newestCommand - (uint)unconfirmed.Count + 1 <= received)
            {
                unconfirmed.Dequeue();
            }

            if (timedCommand != 0 && received >= timedCommand)
            {
                double roundTrip = now - timedCommandSentAt;
                timedCommand = 0;
                if (roundTrip < LongestRoundTrip)
                {
                    RoundTrip = RoundTrip == 0 ? roundTrip : RoundTrip + (roundTrip - RoundTrip) * RoundTripWeight;
                }
            }

            lastUsedCommand = Math.Max(lastUsedCommand, used);
            keyboards = hubKeyboards;
            Frames.Read(reader);
            if (replacedHub && hubFrames < Frames.Count)
            {
                SendFrames(HubId, hubFrames + 1, now);
            }
        }

        // Um comando por passo de tempo, mesmo com a tela parada esperando o central: o que a pessoa aperta durante um engasgo
        // chega depois, em vez de se perder. O arredondamento evita que a variação normal dos quadros dê 0 ou 2 em vez de 1.
        private void ReadCommands(double now, double elapsed, Func<PlayerCommand> readCommand)
        {
            commandClock = Math.Min(commandClock + elapsed, MaxCommandsAtOnce * StepSeconds);
            while (commandClock >= StepSeconds / 2)
            {
                commandClock -= StepSeconds;
                newestCommand++;
                PlayerCommand command = readCommand();
                if (IsHub)
                {
                    localLane.Add(newestCommand, command);
                    continue;
                }

                unconfirmed.Enqueue(command);
                if (unconfirmed.Count > MaxCommandsPerPacket)
                {
                    unconfirmed.Dequeue();
                }

                if (timedCommand == 0)
                {
                    timedCommand = newestCommand;
                    timedCommandSentAt = now;
                }
            }
        }

        private int Follow(int simulated, int due)
        {
            if (!following)
            {
                following = true;
                return -pace.StartingWait;
            }

            return pace.Advance(Frames.Count - simulated, due);
        }

        private void Produce(int untilFrame)
        {
            while (Frames.Count < untilFrame)
            {
                if (Frames.Count % LocalWaitReviewFrames == 0)
                {
                    ReviewLocalWait();
                }

                // Quem já saiu fica parado.
                Array.Clear(nextFrame, 0, nextFrame.Length);
                foreach (Peer peer in peers.Values)
                {
                    peer.Lane.UsesKeyboard = (keyboards & Bit(peer.Id)) != 0;
                    nextFrame[peer.Id - 1] = peer.Lane.Next(keep: 0);
                }

                nextFrame[LocalId - 1] = localLane.Next(localWait);
                Frames.Append(nextFrame);
            }
        }

        private void ReviewLocalWait()
        {
            delays.Clear();
            foreach (Peer peer in peers.Values)
            {
                if (peer.Delay > 0)
                {
                    delays.Add(peer.Delay);
                }
            }

            if (delays.Count == 0)
            {
                return;
            }

            delays.Sort();
            int target = Math.Min(delays[delays.Count / 2], LongestLocalWait);
            localWait += Math.Sign(target - localWait);
        }

        private bool FinishGathering(double now)
        {
            bool everyone = true;
            int newest = Frames.Count;
            foreach (Peer peer in peers.Values)
            {
                everyone &= peer.Follows;
                newest = Math.Max(newest, peer.FramesReceived);
            }

            gathering = (!everyone || Frames.Count < newest) && now < gatherUntil;
            producingSince = now;
            return !gathering;
        }

        private bool HearsNobody(double now, double seconds)
        {
            foreach (Peer peer in peers.Values)
            {
                if (now - peer.HeardAt <= seconds)
                {
                    return false;
                }
            }

            return peers.Count > 0;
        }

        private bool OthersLostHubToo(double now)
        {
            bool someoneAnswered = false;
            foreach (Peer peer in peers.Values)
            {
                if (peer.Id == HubId || now - peer.HeardAt > QuietAfter)
                {
                    continue;
                }

                if (peer.HubSilence < OthersLostHubFor && !HasReplacedHub(peer))
                {
                    return false;
                }

                someoneAnswered = true;
            }

            return someoneAnswered;
        }

        // Quem já trocou o central conta o silêncio do novo, que acabou de assumir. Se o central dele é um que este jogador já trocou, é o
        // contrário: ele continua ouvindo o antigo.
        private bool HasReplacedHub(Peer peer) => peer.Hub != HubId && (peer.Hub == LocalId || peers.ContainsKey(peer.Hub));

        private void Send(double now)
        {
            if (IsHub)
            {
                foreach (Peer peer in peers.Values)
                {
                    bool hasNews = peer.FramesReceived < Frames.Count && now - peer.HeardAt <= QuietAfter;
                    if (hasNews || now - peer.SentAt >= QuietRepeatSeconds)
                    {
                        SendFrames(peer.Id, peer.FramesReceived + 1, now);
                    }
                }

                return;
            }

            bool asking = Started && now - hubHeardAt >= AskOthersAfter;
            foreach (Peer peer in peers.Values)
            {
                if (peer.Id == HubId ? unconfirmed.Count > 0 || now - peer.SentAt >= RepeatSeconds : asking && now - peer.SentAt >= QuietRepeatSeconds)
                {
                    SendCommands(peer.Id, now);
                }
            }
        }

        private void SendFrames(int to, int first, double now)
        {
            Peer peer = peers[to];
            peer.SentAt = now;
            ModPacket.Begin(packet, ModMessageType.CentralFrames);
            packet.WriteUInt32(Seed);
            packet.WriteUInt32(peer.Lane.LastReceived);
            packet.WriteUInt32(peer.Lane.LastUsed);
            packet.WriteByte((byte)keyboards);
            packet.WriteUInt32((uint)Frames.Count);
            Frames.Write(packet, first, MaxFramePacketBytes);
            send(to, packet);
        }

        private void SendCommands(int to, double now)
        {
            double silence = Started ? now - hubHeardAt : 0;
            peers[to].SentAt = now;
            ModPacket.Begin(packet, ModMessageType.Commands);
            packet.WriteUInt32(Seed);
            packet.WriteByte((byte)HubId);
            packet.WriteByte((byte)((keyboards & Bit(LocalId)) != 0 ? 1 : 0));
            packet.WriteUInt32((uint)Frames.Count);
            packet.WriteByte((byte)Math.Min(byte.MaxValue, silence * 10));
            packet.WriteByte((byte)Math.Min(byte.MaxValue, Delay));
            packet.WriteUInt32(newestCommand);
            packet.WriteByte((byte)unconfirmed.Count);
            foreach (PlayerCommand command in unconfirmed)
            {
                packet.WriteByte(command.Angle);
                packet.WriteUInt16(command.Buttons);
            }

            send(to, packet);
        }

        private static int Bit(int playerId) => 1 << (playerId - 1);
    }
}
