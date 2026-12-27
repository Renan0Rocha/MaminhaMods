using BoplMorePlayers.Central;
using BoplMorePlayers.Network;
using Xunit;

namespace BoplMorePlayers.Tests
{
    // Uma rodada no modo central sem o jogo e sem esperar o tempo passar: cada jogador tem a própria tela e a própria internet, com
    // atraso, variação, perda e engasgos. Update repete, em miniatura, o que Host.Update faz com o relógio da simulação.
    internal sealed class VirtualMatch
    {
        private const double Step = 1.0 / 60.0;

        internal sealed class VirtualPlayer
        {
            private readonly VirtualMatch match;
            private double timePassed;
            private double lastUpdate;
            private double currentStall;
            private int press;

            public VirtualPlayer(VirtualMatch match, int id)
            {
                this.match = match;
                Id = id;
            }

            public int Id { get; }
            public CentralRound Round { get; private set; } = null!;
            public PlayoutPace Pace { get; } = new();

            // Metade do caminho de ida: o atraso entre dois jogadores é a soma dos dois.
            public double Latency { get; set; } = 0.015;
            public double Jitter { get; set; } = 0.004;
            public double Loss { get; set; }
            public double FrameSeconds { get; set; } = Step;
            public double LoadedAt { get; set; }

            // Períodos em que nada sai nem chega; o que é da hora do engasgo chega junto no fim, e o de uma queda se perde.
            public List<(double From, double To)> Hiccups { get; } = new();
            public List<(double From, double To)> Outages { get; } = new();

            public bool Left { get; set; }

            // O jogo está carregando outro mapa: recebe pacotes, mas a tela não anda.
            public bool Paused { get; set; }
            public int Simulated { get; private set; }
            public List<double> Stalls { get; } = new();
            public List<double> StallsAt { get; } = new();
            public List<int> Delays { get; } = new();
            public List<double> SimulatedAt { get; } = new();
            public int Presses { get; private set; }
            public double NextUpdate { get; set; }

            public void Begin(int hub, int[] ids, uint seed)
            {
                Round = new CentralRound(seed, Id, hub, ids.Where(id => id != Id), 0, Pace, (to, packet) => match.Send(Id, to, packet));
                timePassed = 0;
                Simulated = 0;
                lastUpdate = match.Now;
            }

            public void Update(double now)
            {
                double elapsed = now - lastUpdate;
                lastUpdate = now;
                double delta = Math.Min(elapsed, 8 * Step);
                int due = Math.Max(0, (int)Math.Floor((timePassed + delta) / Step - Simulated + 1e-9));
                int extra = Round.Update(now, elapsed, Simulated, due, ReadCommand);
                if (!Round.Started)
                {
                    return;
                }

                Delays.Add(Round.Delay);
                timePassed += delta + extra * Step;
                while (timePassed / Step - Simulated + 1e-9 >= 1)
                {
                    if (Round.Frames.Count == Simulated)
                    {
                        timePassed -= elapsed;
                        currentStall += elapsed;
                        return;
                    }

                    if (currentStall > 0)
                    {
                        Stalls.Add(currentStall);
                        StallsAt.Add(now);
                        currentStall = 0;
                    }

                    Simulated++;
                    SimulatedAt.Add(now);
                }
            }

            // Anda para os lados e, de vez em quando, dá um toque curto no pulo.
            private PlayerCommand ReadCommand()
            {
                press--;
                if (press < -match.random.Next(15, 90))
                {
                    press = 3;
                    Presses++;
                }

                ushort walking = (int)(match.Now * 1.5 + Id) % 2 == 0 ? PlayerCommand.A : PlayerCommand.D;
                return new PlayerCommand((byte)(match.Now * 40 + Id), (ushort)(walking | (press > 0 ? PlayerCommand.Jump : 0)));
            }
        }

        private readonly Random random;
        private readonly PriorityQueue<(int From, int To, byte[] Data, int Size), double> network = new();
        private readonly HashSet<(int, int)> cuts = new();

        public VirtualMatch(int players, int seed = 1)
        {
            random = new Random(seed);
            Players = Enumerable.Range(1, players).Select(id => new VirtualPlayer(this, id)).ToList();
        }

        public List<VirtualPlayer> Players { get; }
        public double Now { get; private set; }
        public long BytesSent { get; private set; }
        public int LargestPacket { get; private set; }

        public VirtualPlayer this[int id] => Players[id - 1];

        public IEnumerable<VirtualPlayer> Present => Players.Where(player => !player.Left);

        public void Begin(int hub = 1, uint seed = 7)
        {
            int[] ids = Present.Select(player => player.Id).ToArray();
            foreach (VirtualPlayer player in Present)
            {
                player.Begin(hub, ids, seed);
                player.NextUpdate = Math.Max(player.LoadedAt, Now) + random.NextDouble() * Step;
            }
        }

        public void Run(double seconds)
        {
            double end = Now + seconds;
            while (true)
            {
                VirtualPlayer next = Present.MinBy(player => player.NextUpdate)!;
                double arrival = network.TryPeek(out _, out double at) ? at : double.MaxValue;
                if (Math.Min(next.NextUpdate, arrival) > end)
                {
                    Now = end;
                    return;
                }

                if (arrival <= next.NextUpdate)
                {
                    Now = arrival;
                    Deliver(network.Dequeue());
                    continue;
                }

                Now = next.NextUpdate;
                if (!next.Paused)
                {
                    next.Update(Now);
                }

                // Os quadros de um jogo a 60 fps não saem em intervalos perfeitos.
                next.NextUpdate = Now + next.FrameSeconds * (0.97 + 0.06 * random.NextDouble());
            }
        }

        // A Steam avisa cada um, cada qual no seu tempo, de que um jogador saiu.
        public void Leave(int id, double noticeSeconds = 0.2)
        {
            this[id].Left = true;
            foreach (VirtualPlayer player in Present.ToList())
            {
                Run(random.NextDouble() * noticeSeconds);
                player.Round.RemovePlayer(id, Now);
            }
        }

        // Os dois deixam de se ouvir, mas continuam falando com os outros.
        public void Cut(int a, int b)
        {
            cuts.Add((a, b));
            cuts.Add((b, a));
        }

        // Onde os quadros de dois jogadores deixam de ser iguais; 0 se um é só mais curto que o outro.
        public static int FirstDifference(VirtualPlayer a, VirtualPlayer b)
        {
            for (int frame = 1; frame <= Math.Min(a.Round.Frames.Count, b.Round.Frames.Count); frame++)
            {
                for (int id = 1; id <= Protocol.MaxPlayers; id++)
                {
                    if (!a.Round.Frames.Get(frame, id).SameAs(b.Round.Frames.Get(frame, id)))
                    {
                        return frame;
                    }
                }
            }

            return 0;
        }

        // Quantas vezes o pulo de um jogador foi apertado, nos quadros que valeram.
        public static int PressesOf(int id, FrameLog frames)
        {
            int presses = 0;
            bool before = false;
            for (int frame = 1; frame <= frames.Count; frame++)
            {
                bool now = (frames.Get(frame, id).Buttons & PlayerCommand.Jump) != 0;
                presses += now && !before ? 1 : 0;
                before = now;
            }

            return presses;
        }

        private void Send(int from, int to, PacketWriter packet)
        {
            int size = ModPacket.Seal(packet);
            BytesSent += size;
            LargestPacket = Math.Max(LargestPacket, size);
            VirtualPlayer sender = this[from];
            VirtualPlayer receiver = this[to];
            if (random.NextDouble() < sender.Loss + receiver.Loss || IsOut(sender, Now) || cuts.Contains((from, to)))
            {
                return;
            }

            double leaves = AfterHiccup(sender, Now);
            double arrives = leaves + sender.Latency + receiver.Latency + random.NextDouble() * (sender.Jitter + receiver.Jitter);
            if (IsOut(receiver, arrives))
            {
                return;
            }

            network.Enqueue((from, to, (byte[])packet.Buffer.Clone(), size), AfterHiccup(receiver, arrives));
        }

        private void Deliver((int From, int To, byte[] Data, int Size) item)
        {
            VirtualPlayer receiver = this[item.To];
            if (receiver.Left || Now < receiver.LoadedAt)
            {
                return;
            }

            Assert.True(ModPacket.TryReadHeader(item.Data, item.Size, out _, out ModMessageType type, out int length));
            var reader = new PacketReader(item.Data, ModPacket.HeaderSize, length);
            if (reader.ReadUInt32() != receiver.Round.Seed)
            {
                return;
            }

            if (type == ModMessageType.Commands)
            {
                receiver.Round.OnCommands(item.From, reader, Now);
            }
            else
            {
                receiver.Round.OnFrames(item.From, reader, Now);
            }
        }

        private static bool IsOut(VirtualPlayer player, double at) => player.Outages.Any(outage => at >= outage.From && at < outage.To);

        private static double AfterHiccup(VirtualPlayer player, double at)
        {
            foreach ((double from, double to) in player.Hiccups)
            {
                if (at >= from && at < to)
                {
                    return to;
                }
            }

            return at;
        }
    }
}
