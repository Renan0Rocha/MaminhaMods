using System.Collections.Generic;
using BoplMorePlayers.Network;

namespace BoplMorePlayers.Match
{
    internal readonly struct ChecksumComparison
    {
        public ChecksumComparison(ulong peer, int tick, ulong local, ulong remote)
        {
            Peer = peer;
            Tick = tick;
            Local = local;
            Remote = remote;
        }

        public ulong Peer { get; }
        public int Tick { get; }
        public ulong Local { get; }
        public ulong Remote { get; }
        public bool Matches => Local == Remote;
    }

    internal sealed class PeerTally
    {
        public int Comparisons;
        public int Mismatches;
    }

    // Guarda os checksums da simulação desta máquina e dos outros jogadores, por rodada (seed) e frame, e compara os
    // dois assim que o mesmo frame chega dos dois lados, em qualquer ordem. Não depende da Unity: DesyncMonitor faz
    // a ponte com o jogo.
    internal sealed class ChecksumLedger
    {
        private struct RemoteSample
        {
            public ulong Peer;
            public uint Seed;
            public int Tick;
            public ulong Checksum;
        }

        private readonly int capacity;
        private readonly Dictionary<int, ulong> localByTick = new Dictionary<int, ulong>();
        private readonly Queue<int> localTicksInOrder = new Queue<int>();
        private readonly List<RemoteSample> pendingRemote = new List<RemoteSample>();

        // capacity: quantos frames locais guardar; checksums remotos esperando comparação ficam limitados a
        // capacity por jogador.
        public ChecksumLedger(int capacity)
        {
            this.capacity = capacity;
        }

        public uint CurrentSeed { get; private set; }

        public int LocalSamples { get; private set; }

        public Dictionary<ulong, PeerTally> Tallies { get; } = new Dictionary<ulong, PeerTally>();

        // Descarta o que era da rodada anterior, mas mantém checksums remotos que já chegaram da nova.
        public void BeginRound(uint seed)
        {
            CurrentSeed = seed;
            LocalSamples = 0;
            localByTick.Clear();
            localTicksInOrder.Clear();
            Tallies.Clear();
            pendingRemote.RemoveAll(sample => sample.Seed != seed);
        }

        public List<ChecksumComparison> AddLocal(int tick, ulong checksum)
        {
            if (!localByTick.ContainsKey(tick))
            {
                localTicksInOrder.Enqueue(tick);
                if (localTicksInOrder.Count > capacity)
                {
                    localByTick.Remove(localTicksInOrder.Dequeue());
                }
            }

            localByTick[tick] = checksum;
            LocalSamples++;

            var comparisons = new List<ChecksumComparison>();
            for (int i = 0; i < pendingRemote.Count; i++)
            {
                RemoteSample sample = pendingRemote[i];
                if (sample.Seed == CurrentSeed && sample.Tick == tick)
                {
                    comparisons.Add(Compare(sample.Peer, tick, checksum, sample.Checksum));
                    pendingRemote.RemoveAt(i);
                    i--;
                }
            }

            return comparisons;
        }

        public ChecksumComparison? AddRemote(ulong peer, uint seed, int tick, ulong checksum)
        {
            if (seed == CurrentSeed && localByTick.TryGetValue(tick, out ulong local))
            {
                return Compare(peer, tick, local, checksum);
            }

            pendingRemote.Add(new RemoteSample { Peer = peer, Seed = seed, Tick = tick, Checksum = checksum });
            if (pendingRemote.Count > capacity * Protocol.MaxPlayers)
            {
                pendingRemote.RemoveAt(0);
            }

            return null;
        }

        private ChecksumComparison Compare(ulong peer, int tick, ulong local, ulong remote)
        {
            if (!Tallies.TryGetValue(peer, out PeerTally tally))
            {
                tally = new PeerTally();
                Tallies[peer] = tally;
            }

            tally.Comparisons++;
            if (local != remote)
            {
                tally.Mismatches++;
            }

            return new ChecksumComparison(peer, tick, local, remote);
        }
    }
}
