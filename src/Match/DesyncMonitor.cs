using System;
using System.Collections.Generic;
using System.Text;
using BoplMorePlayers.Network;
using Steamworks;
using UnityEngine;

namespace BoplMorePlayers.Match
{
    // Compara o estado da simulação entre as máquinas a cada segundo e registra no log o primeiro frame em que ele
    // diverge. O jogo tem uma checagem própria (SteamManager.checkForDesyncs), mas ela vem desligada, serializa o estado
    // inteiro a cada frame e encerra a rodada quando acha diferença; esta só registra.
    internal static class DesyncMonitor
    {
        // A simulação roda a 60 frames por segundo.
        private const int SampleInterval = 60;
        private const int StoredSamples = 32;

        private static readonly ChecksumLedger ledger = new ChecksumLedger(StoredSamples);
        private static readonly Dictionary<int, string> playersAtTick = new Dictionary<int, string>();
        private static readonly HashSet<ulong> reportedPeers = new HashSet<ulong>();
        private static bool reportedError;

        public static void Register()
        {
            ModNetwork.RegisterHandler(ModMessageType.StateChecksum, OnRemoteChecksum);
        }

        // Postfix de Updater.TickSimulation. Uma exceção aqui cairia no catch de Host.Update, que encerra a rodada.
        public static void OnSimulationTick()
        {
            try
            {
                SampleIfDue();
            }
            catch (Exception exception)
            {
                if (!reportedError)
                {
                    reportedError = true;
                    Plugin.Log.LogError($"Erro no monitor de dessincronia (a partida continua): {exception}");
                }
            }
        }

        public static void LogRoundSummary()
        {
            // Rodadas de menos de ~3 s não dão amostras suficientes para concluir nada.
            if (ledger.LocalSamples < 3)
            {
                return;
            }

            if (ledger.Tallies.Count == 0)
            {
                Plugin.Log.LogWarning($"Sincronia da rodada (seed {ledger.CurrentSeed}): nenhuma comparação em " +
                                      $"{ledger.LocalSamples} amostras; os checksums dos outros jogadores não chegaram.");
                return;
            }

            foreach (KeyValuePair<ulong, PeerTally> entry in ledger.Tallies)
            {
                string result = entry.Value.Mismatches == 0 ? "todas iguais" : $"{entry.Value.Mismatches} DIFERENTES";
                Plugin.Log.LogInfo($"Sincronia da rodada (seed {ledger.CurrentSeed}): {entry.Value.Comparisons} comparações " +
                                   $"com {Peers.Describe(entry.Key)}, {result}.");
            }
        }

        private static void SampleIfDue()
        {
            int tick = Updater.SimulationTicks;
            if (tick == 0 || tick % SampleInterval != 0)
            {
                return;
            }

            // Pausado é a tela de vencedores, com objetos só de interface; no frame em que um nível carrega, a cena
            // antiga ainda está sendo destruída.
            if (!GameLobby.isOnlineGame || GameLobby.isPlayingAReplay || GameSessionHandler.GameIsPaused || Updater.LoadedALevelThisUpdate)
            {
                return;
            }

            Host host = SteamManager.networkClientHandle;
            MatchSetup setup = OnlineMatch.Setup;
            if (host == null || !host.hasBeenInitialized || setup == null)
            {
                return;
            }

            if (setup.Seed != ledger.CurrentSeed)
            {
                LogRoundSummary();
                ledger.BeginRound(setup.Seed);
                playersAtTick.Clear();
                reportedPeers.Clear();
            }

            ulong checksum = Updater.ComputeChecksum();
            playersAtTick[tick] = DescribePlayers();
            playersAtTick.Remove(tick - StoredSamples * SampleInterval);

            foreach (ChecksumComparison comparison in ledger.AddLocal(tick, checksum))
            {
                Report(comparison);
            }

            PacketWriter packet = ModPacket.Create(ModMessageType.StateChecksum);
            packet.WriteUInt32(setup.Seed);
            packet.WriteUInt32((uint)tick);
            packet.WriteUInt64(checksum);
            ModNetwork.Broadcast(packet);
        }

        private static void OnRemoteChecksum(SteamId sender, PacketReader payload)
        {
            uint seed = payload.ReadUInt32();
            int tick = (int)payload.ReadUInt32();
            ulong checksum = payload.ReadUInt64();

            ChecksumComparison? comparison = ledger.AddRemote(sender.Value, seed, tick, checksum);
            if (comparison.HasValue)
            {
                Report(comparison.Value);
            }
        }

        // Só a primeira diferença de cada jogador por rodada: depois dela, a simulação continua divergindo.
        private static void Report(ChecksumComparison comparison)
        {
            if (comparison.Matches || !reportedPeers.Add(comparison.Peer))
            {
                return;
            }

            playersAtTick.TryGetValue(comparison.Tick, out string players);
            Plugin.Log.LogError($"DESSINCRONIA com {Peers.Describe(comparison.Peer)} no frame {comparison.Tick} da rodada " +
                                $"(seed {ledger.CurrentSeed}): checksum aqui {comparison.Local:X16}, lá {comparison.Remote:X16}. " +
                                $"Jogadores nesta máquina nesse frame: {players}");
        }

        private static string DescribePlayers()
        {
            var text = new StringBuilder();
            foreach (Player player in PlayerHandler.Get().PlayerList())
            {
                Vector2 position = (Vector2)player.Position;
                text.Append($"id {player.Id} em ({position.x:F2}, {position.y:F2}){(player.IsAlive ? "" : " morto")}; ");
            }

            return text.ToString();
        }
    }
}
