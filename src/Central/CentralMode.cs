using System;
using System.Collections.Generic;
using BoplFixedMath;
using BoplMorePlayers.Match;
using BoplMorePlayers.Network;
using Steamworks;
using Steamworks.Data;
using UnityEngine;

namespace BoplMorePlayers.Central
{
    // Liga CentralRound ao jogo. O relógio da simulação e o laço que dá os passos continuam sendo os de Host.Update; o que muda é a
    // origem dos comandos: em vez de uma fila por jogador, com cada passo esperando por todas, os quadros prontos do central.
    internal static class CentralMode
    {
        // O jogo guarda só este tanto de comandos passados para prever a mira de quem está dentro de uma plataforma.
        private const int LongestDelay = Host.MaxInputDelayBufferSize - 1;

        // Quem ainda não viu o fim da rodada quando o dono da sala começa a próxima corre até lá, por no máximo este tempo.
        private const int HurrySteps = 8;
        private const double HurryPatience = 5.0;

        private static readonly Func<PlayerCommand> readLocalCommand = ReadLocalCommand;

        private static PlayoutPace pace = new PlayoutPace();
        private static CentralRound current;
        private static CentralRound previous;
        private static int beganInFrame;
        private static Action startNextRound;
        private static double hurryUntil;

        // A rodada em andamento usa o modo central.
        public static bool IsActive => current != null && SteamManager.networkClientHandle.hasBeenInitialized;

        public static CentralRound Round => IsActive ? current : null;

        // O placar desta rodada ainda não saiu nesta tela, que pode estar segundos atrás da do central.
        public static bool IsRoundUnfinished => IsActive && current.Started && !GameSessionHandler.GameIsPaused;

        private static double Now => Time.realtimeSinceStartupAsDouble;

        public static void Register()
        {
            ModNetwork.RegisterHandler(ModMessageType.Commands,
                (sender, payload) => FindRound(payload.ReadUInt32())?.OnCommands(PlayerIdOf(sender), payload, Now));
            ModNetwork.RegisterHandler(ModMessageType.CentralFrames,
                (sender, payload) => FindRound(payload.ReadUInt32())?.OnFrames(PlayerIdOf(sender), payload, Now));
        }

        // Chamado depois de Host.Init, em toda rodada online, no modo central ou não.
        public static void BeginRound(Host host)
        {
            // Quem está atrasado ainda pode precisar do fim da rodada anterior.
            previous = current;
            current = null;
            startNextRound = null;
            if (previous != null)
            {
                previous.Finished = true;
            }

            MatchSetup setup = OnlineMatch.Setup;
            if (!GameLobby.isOnlineGame || GameLobby.isPlayingAReplay || setup == null || setup.HubPlayerId == 0)
            {
                return;
            }

            var others = new List<int>();
            int keyboards = 0;
            foreach (Client client in host.clients)
            {
                others.Add(client.PlayerId);
                keyboards |= client.steamConnection.lobby_usesKeyboardAndMouse ? Bit(client.PlayerId) : 0;
            }

            Player localPlayer = PlayerHandler.Get().GetPlayer(host.localPlayerId);
            keyboards |= localPlayer != null && localPlayer.UsesKeyboardAndMouse ? Bit(host.localPlayerId) : 0;
            current = new CentralRound(setup.Seed, host.localPlayerId, setup.HubPlayerId, others, keyboards, pace, Send);
            beganInFrame = Time.frameCount;
        }

        // De volta à sala: a próxima partida pode ter outra gente e outra internet.
        public static void ForgetMatch()
        {
            current = null;
            previous = null;
            startNextRound = null;
            pace = new PlayoutPace();
        }

        // Chamado antes de Host.Update. Falso quando este jogador saiu da partida, e o resto do método não deve rodar.
        public static bool BeforeUpdate()
        {
            if (!IsActive)
            {
                return true;
            }

            // Lê a rede logo antes de usar o que chegou, sem depender da ordem em que a Unity atualiza os objetos. Uma das mensagens
            // pode encerrar a partida.
            SteamManager.instance.socket?.Receive(2048);
            if (!IsActive)
            {
                return true;
            }

            if (current.IsLost(Now))
            {
                LeaveAlone();
                return false;
            }

            if (startNextRound != null && (!IsRoundUnfinished || Now > hurryUntil))
            {
                Action start = startNextRound;
                startNextRound = null;
                start();
            }

            return true;
        }

        // No lugar de Host.ProcessNetworkPackets.
        public static void Process(Host host)
        {
            // O mapa da rodada nova só termina de carregar no quadro seguinte ao de Host.Init.
            if (Time.frameCount == beganInFrame)
            {
                return;
            }

            double now = Now;
            FollowRoster(host, now);
            int due = DueSteps(host);
            int simulated = host.UpdatesPlacedInDelayBuffer - host.InputBuffer.Count;
            int extra = current.Update(now, Time.unscaledDeltaTime, simulated, due, readLocalCommand);
            if (startNextRound != null)
            {
                extra = Math.Max(extra, Math.Min(current.Frames.Count - simulated - due, HurrySteps));
            }

            host.allClientsSynced = current.Started;
            if (!current.Started)
            {
                return;
            }

            // Iguais, para Host.Update não tentar ajustar o atraso por conta própria.
            Host.delayBufferSize = host.targetDelayBufferSize = Mathf.Clamp(current.Delay, 1, LongestDelay);
            host.timePassed += extra * (float)GameTime.FixedTimeStep;
            while (host.UpdatesPlacedInDelayBuffer < current.Frames.Count)
            {
                Enqueue(host, host.UpdatesPlacedInDelayBuffer + 1);
            }
        }

        // Termina a rodada antes de carregar a próxima: quem a deixasse pela metade ficaria com o placar diferente do dos outros.
        public static void FinishRoundThen(Action start)
        {
            startNextRound = start;
            hurryUntil = Now + HurryPatience;
        }

        private static void FollowRoster(Host host, double now)
        {
            int keyboards = current.Keyboards;
            for (int id = 1; id <= Protocol.MaxPlayers; id++)
            {
                // Quem joga no teclado anda pelas teclas, e quem joga no controle, pelo ângulo. Vale também para quem não tem conexão com
                // este PC: os comandos dessa pessoa chegam pelo central.
                Player player = PlayerHandler.Get().GetPlayer(id);
                if (player != null && id != host.localPlayerId)
                {
                    player.UsesKeyboardAndMouse = (keyboards & Bit(id)) != 0;
                }

                Client client = host.clients.Find(other => other.PlayerId == id);
                if (client == null)
                {
                    current.RemovePlayer(id, now);
                    continue;
                }

                // Quem decide se alguém caiu é CentralRound, não o relógio de Host.Update.
                client.inputReceivedTimeStamp = Time.unscaledTime;
                if (current.HasLost(id, now))
                {
                    Plugin.Log.LogWarning($"{client.steamConnection.steamName} ficou sem responder e está fora da partida.");
                    Peers.Drop(client.steamConnection);
                }
            }
        }

        // Quantos passos Host.Update vai querer dar neste quadro da tela, com a mesma conta dele.
        private static int DueSteps(Host host)
        {
            double step = (double)GameTime.FixedTimeStep;
            float timePassed = host.timePassed + Mathf.Min(Time.deltaTime, 8f * (float)GameTime.FixedTimeStep);
            int due = 0;
            while (timePassed - (Updater.SimulationTicks + due) * step >= step)
            {
                due++;
            }

            return due;
        }

        private static void Enqueue(Host host, int number)
        {
            InputPacketQuad frame = default;
            InputPacketQuad extraFrame = default;
            for (int id = 1; id <= Protocol.MaxPlayers; id++)
            {
                InputFrames.Assign(ref frame, ref extraFrame, id, ToInput(current.Frames.Get(number, id), (uint)number));
            }

            InputFrames.Enqueue(host, frame, extraFrame);
        }

        // O mesmo caminho do original: além de ler o controle, ele prevê a mira e guarda o comando para as próximas previsões.
        private static PlayerCommand ReadLocalCommand()
        {
            Host host = SteamManager.networkClientHandle;
            host.inputPacketsSent++;
            host.UpdateLocalInputHistory();
            return ToCommand(host.sentPacketHistory.Dequeue());
        }

        private static void LeaveAlone()
        {
            Plugin.Log.LogWarning("Nenhum sinal dos outros jogadores há tempo demais: a internet daqui caiu. Saindo da partida sozinho.");
            ErrorHandlingTextDisconnect.SetMainMenuLogMessage(Settings.Get().Language == Language.PTBR
                ? "Sua internet caiu, e a partida continuou sem você."
                : "Your connection dropped, and the match went on without you.");
            GameSessionHandler.LeaveGame(abandonLobbyEntirely: false);
        }

        private static void Send(int playerId, PacketWriter packet)
        {
            PlayerSetup player = OnlineMatch.Setup.FindByPlayerId(playerId);
            SteamConnection connection = player == null ? null : Peers.FindConnection(player.SteamId);
            if (connection != null && connection.Connected)
            {
                ModNetwork.Send(connection, packet, SendType.NoNagle);
            }
        }

        private static CentralRound FindRound(uint seed)
        {
            if (current != null && current.Seed == seed)
            {
                return current;
            }

            return previous != null && previous.Seed == seed ? previous : null;
        }

        private static int PlayerIdOf(SteamId steamId) => OnlineMatch.Setup?.FindBySteamId(steamId.Value)?.PlayerId ?? 0;

        private static int Bit(int playerId) => 1 << (playerId - 1);

        private static PlayerCommand ToCommand(InputPacket input)
        {
            int buttons = (input.jump ? PlayerCommand.Jump : 0)
                          | (input.ab1 ? PlayerCommand.Ability1 : 0)
                          | (input.ab2 ? PlayerCommand.Ability2 : 0)
                          | (input.ab3 ? PlayerCommand.Ability3 : 0)
                          | (input.start ? PlayerCommand.Start : 0)
                          | (input.select ? PlayerCommand.Select : 0)
                          | (input.w ? PlayerCommand.W : 0)
                          | (input.a ? PlayerCommand.A : 0)
                          | (input.s ? PlayerCommand.S : 0)
                          | (input.d ? PlayerCommand.D : 0);
            return new PlayerCommand(input.joystickAngle, (ushort)buttons);
        }

        private static InputPacket ToInput(PlayerCommand command, uint number)
        {
            return new InputPacket
            {
                seqNumber = number,
                joystickAngle = command.Angle,
                jump = (command.Buttons & PlayerCommand.Jump) != 0,
                ab1 = (command.Buttons & PlayerCommand.Ability1) != 0,
                ab2 = (command.Buttons & PlayerCommand.Ability2) != 0,
                ab3 = (command.Buttons & PlayerCommand.Ability3) != 0,
                start = (command.Buttons & PlayerCommand.Start) != 0,
                select = (command.Buttons & PlayerCommand.Select) != 0,
                w = (command.Buttons & PlayerCommand.W) != 0,
                a = (command.Buttons & PlayerCommand.A) != 0,
                s = (command.Buttons & PlayerCommand.S) != 0,
                d = (command.Buttons & PlayerCommand.D) != 0
            };
        }
    }
}
