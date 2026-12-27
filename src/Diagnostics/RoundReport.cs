using System;
using System.Collections.Generic;
using System.Linq;
using BoplMorePlayers.Central;
using BoplMorePlayers.Match;
using BoplMorePlayers.Network;
using Steamworks;
using UnityEngine;

namespace BoplMorePlayers.Diagnostics
{
    // No fim de cada rodada online, cada jogo registra como ela foi na própria tela e conta aos outros: o LogOutput.log de uma
    // pessoa só já mostra quem teve travadas, e de quem era a internet que falhou. O central conta também quem deve ser o próximo.
    internal static class RoundReport
    {
        // Os primeiros instantes são do carregamento do mapa, não da rede.
        private const int FirstTick = 60;
        private const double ShortestRound = 3.0;

        private static readonly Dictionary<string, int> waitedFor = new Dictionary<string, int>();
        private static RoundMeter meter;
        private static string description;
        private static float haltedBefore;
        private static int ticksBefore;

        public static void Register()
        {
            ModNetwork.RegisterHandler(ModMessageType.RoundReport, OnReceived);
        }

        public static void BeforeHostUpdate(Host host)
        {
            haltedBefore = host.timeSpentHalted;
            ticksBefore = Updater.SimulationTicks;
        }

        public static void AfterHostUpdate(Host host)
        {
            bool playing = host.hasBeenInitialized && host.allClientsSynced && GameLobby.isOnlineGame && OnlineMatch.Setup != null
                           && !GameSession.inMenus && !GameSessionHandler.GameIsPaused && Updater.SimulationTicks >= FirstTick;
            if (!playing)
            {
                Finish();
                return;
            }

            if (meter == null)
            {
                meter = new RoundMeter();
                description = Describe(OnlineMatch.Setup);
                waitedFor.Clear();
            }

            // timeSpentHalted só cresce quando Host.Update quis dar um passo e não tinha os comandos; volta a 0 a cada passo dado.
            bool stepped = Updater.SimulationTicks != ticksBefore;
            bool stalled = stepped ? host.timeSpentHalted > 0 : host.timeSpentHalted > haltedBefore;
            meter.Add(Time.unscaledDeltaTime, stalled, Host.delayBufferSize);
            meter.RoundTrip = CentralMode.Round?.RoundTrip ?? LongestPing(host) / 1000.0;
            if (stalled && CentralMode.Round == null)
            {
                Client slowest = host.clients.OrderBy(client => client.InputPacketsReceived).First();
                waitedFor.TryGetValue(slowest.steamConnection.steamName, out int count);
                waitedFor[slowest.steamConnection.steamName] = count + 1;
            }
        }

        private static double LongestPing(Host host)
        {
            double longest = 0;
            for (int i = 0; i < host.clients.Count; i++)
            {
                longest = Math.Max(longest, host.clients[i].ping);
            }

            return longest;
        }

        private static void Finish()
        {
            if (meter == null)
            {
                return;
            }

            RoundMeter finished = meter;
            meter = null;
            if (finished.Seconds < ShortestRound)
            {
                return;
            }

            Plugin.Log.LogInfo($"Rede da rodada ({description}): {finished}.{Blame()}");
            CentralRound round = CentralMode.Round;
            int nextHub = round != null && round.IsHub ? round.NextHub() : 0;
            if (nextHub != 0)
            {
                OnlineMatch.PreferHub(nextHub);
            }

            PacketWriter packet = ModPacket.Create(ModMessageType.RoundReport);
            packet.WriteByte((byte)nextHub);
            finished.Write(packet);
            ModNetwork.Broadcast(packet);
        }

        // De quem era a internet que falhou, até onde dá para ver daqui.
        private static string Blame()
        {
            if (waitedFor.Count > 0)
            {
                return " Quadros esperando por: " + string.Join(", ", waitedFor.OrderByDescending(entry => entry.Value).Select(entry => $"{entry.Key} {entry.Value}")) + ".";
            }

            CentralRound round = CentralMode.Round;
            if (round == null || !round.IsHub)
            {
                return "";
            }

            IEnumerable<string> gaps = round.OtherIds.Select(id => $"{NameOf(id)} {DescribeGaps(round.GapsOf(id))}");
            return $" Falhas na internet do central, que param todos: {DescribeGaps(round.Silence)}; de cada um, contando essas: {string.Join(", ", gaps)}.";
        }

        private static string DescribeGaps(GapMeter gaps) => gaps.Count == 0 ? "0" : $"{gaps.Count} (a maior de {gaps.Worst * 1000:F0} ms)";

        private static string NameOf(int playerId) => Peers.Describe(OnlineMatch.Setup.FindByPlayerId(playerId)?.SteamId ?? 0);

        private static string Describe(MatchSetup setup)
        {
            string hub = setup.HubPlayerId == 0 ? "todos com todos" : $"central: {NameOf(setup.HubPlayerId)}";
            return $"seed {setup.Seed}, {setup.Players.Count} jogadores, {hub}";
        }

        private static void OnReceived(SteamId sender, PacketReader payload)
        {
            int nextHub = payload.ReadByte();
            if (nextHub != 0)
            {
                OnlineMatch.PreferHub(nextHub);
            }

            Plugin.Log.LogInfo($"Rede da rodada na tela de {Peers.Describe(sender)}: {RoundMeter.Read(payload)}.");
        }
    }
}
