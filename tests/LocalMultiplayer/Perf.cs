using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using BoplFixedMath;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Scripting;

namespace BoplLocalMultiplayer
{
    // Mede, por rodada, o que uma pessoa sente como travamento: quadros em que a partida parou esperando os comandos de
    // alguém, o atraso dos comandos, o custo de cada parte do quadro e o lixo de memória. Ligado por BMPH_MEASURE.
    internal static class Perf
    {
        private sealed class Meter
        {
            public readonly List<double> Samples = new List<double>(8192);
            public long StartedAt;

            public string Describe(int frames)
            {
                if (Samples.Count == 0)
                {
                    return "-";
                }

                double[] sorted = Samples.OrderBy(value => value).ToArray();
                double total = sorted.Sum();
                return string.Format(CultureInfo.InvariantCulture, "média {0:F3} p99 {1:F2} máx {2:F2} ms, {3:F3} ms/quadro",
                    total / sorted.Length, sorted[(int)(sorted.Length * 0.99)], sorted[sorted.Length - 1], total / Math.Max(1, frames));
            }
        }

        private static readonly Dictionary<string, Meter> meters = new Dictionary<string, Meter>();
        private static readonly Dictionary<MethodBase, Meter> metersByMethod = new Dictionary<MethodBase, Meter>();
        private static readonly Dictionary<string, int> waitedFor = new Dictionary<string, int>();
        private static readonly List<double> frameTimes = new List<double>(8192);
        private static readonly List<double> delays = new List<double>(8192);
        private static readonly List<double> realDelays = new List<double>(4096);
        private static readonly List<KeyValuePair<int, double>> buttonChanges = new List<KeyValuePair<int, double>>();
        private static readonly List<double> stalls = new List<double>();
        private static int[] ticksPerFrame = new int[10];
        private static uint seed;
        private static bool measuring;
        private static double roundStartedAt;
        private static double longestFrame;
        private static float longestFrameAt;
        private static int firstTick;
        private static int lastTick;
        private static int ticksBefore;
        private static float haltedBefore;
        private static int buttonsRead;
        private static int buttonsApplied;
        private static int lostChanges;
        private static int stalledFrames;
        private static double currentStall;
        private static int collections;
        private static long lastMemory;
        private static double allocated;
        private static bool describedGame;

        public static void Install(Harmony harmony)
        {
            Measure(harmony, "simulação", typeof(Updater), nameof(Updater.TickSimulation));
            Measure(harmony, "receber", typeof(SteamManager), nameof(SteamManager.Update));
            Measure(harmony, "juntar comandos", typeof(Host), nameof(Host.ProcessNetworkPackets));
            Measure(harmony, "enviar", typeof(Host), nameof(Host.BroadcastInputPacket));
            Measure(harmony, "texto de depuração", typeof(Host), nameof(Host.renderDebugText));
            Measure(harmony, "checksum", typeof(Updater), nameof(Updater.ComputeChecksum));
            Measure(harmony, "Host.Update", typeof(Host), nameof(Host.Update));
            harmony.Patch(AccessTools.Method(typeof(Host), nameof(Host.Update)),
                prefix: new HarmonyMethod(typeof(Perf), nameof(BeforeHostUpdate)) { priority = Priority.First },
                postfix: new HarmonyMethod(typeof(Perf), nameof(AfterHostUpdate)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(Host), nameof(Host.CurrentInputAsPacket)),
                postfix: new HarmonyMethod(typeof(Perf), nameof(AfterReadingInput)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(Player), nameof(Player.OverrideInputWithNetworkInput)),
                prefix: new HarmonyMethod(typeof(Perf), nameof(BeforeApplyingInput)));
        }

        // O atraso de verdade, sem confiar na conta de ninguém: da leitura de uma mudança nos botões até ela valer na simulação.
        private static void AfterReadingInput(InputPacket __result)
        {
            int buttons = ButtonsOf(__result);
            if (measuring && buttons != buttonsRead)
            {
                buttonChanges.Add(new KeyValuePair<int, double>(buttons, Time.realtimeSinceStartupAsDouble));
            }

            buttonsRead = buttons;
        }

        private static void BeforeApplyingInput(Player __instance, InputPacket current)
        {
            if (!measuring || !__instance.IsLocalPlayer)
            {
                return;
            }

            int buttons = ButtonsOf(current);
            if (buttons == buttonsApplied)
            {
                return;
            }

            // Sem par: o central parou o boneco de quem ficou sem internet, ou a mudança é de antes de a medida começar.
            buttonsApplied = buttons;
            int index = buttonChanges.FindIndex(change => change.Key == buttons);
            if (index >= 0)
            {
                lostChanges += index;
                realDelays.Add((Time.realtimeSinceStartupAsDouble - buttonChanges[index].Value) * 1000.0);
                buttonChanges.RemoveRange(0, index + 1);
            }
        }

        private static int ButtonsOf(InputPacket input)
        {
            return (input.jump ? 1 : 0) | (input.ab1 ? 2 : 0) | (input.ab2 ? 4 : 0) | (input.ab3 ? 8 : 0)
                   | (input.w ? 16 : 0) | (input.a ? 32 : 0) | (input.s ? 64 : 0) | (input.d ? 128 : 0);
        }

        private static void Measure(Harmony harmony, string name, Type type, string method)
        {
            MethodInfo target = AccessTools.Method(type, method);
            var meter = new Meter();
            meters[name] = meter;
            metersByMethod[target] = meter;
            harmony.Patch(target,
                prefix: new HarmonyMethod(typeof(Perf), nameof(StartMeter)) { priority = Priority.First + 1 },
                postfix: new HarmonyMethod(typeof(Perf), nameof(StopMeter)) { priority = Priority.Last - 1 });
        }

        private static void StartMeter(MethodBase __originalMethod)
        {
            Meter meter = metersByMethod[__originalMethod];
            meter.StartedAt = Stopwatch.GetTimestamp();
        }

        private static void StopMeter(MethodBase __originalMethod)
        {
            Meter meter = metersByMethod[__originalMethod];
            if (measuring)
            {
                meter.Samples.Add((Stopwatch.GetTimestamp() - meter.StartedAt) * 1000.0 / Stopwatch.Frequency);
            }
        }

        private static void BeforeHostUpdate(Host __instance)
        {
            ticksBefore = Updater.SimulationTicks;
            haltedBefore = __instance.timeSpentHalted;
        }

        private static void AfterHostUpdate(Host __instance)
        {
            if (!describedGame && __instance.hasBeenInitialized && GameLobby.isOnlineGame)
            {
                describedGame = true;
                DescribeGame(__instance);
            }

            bool playing = GameLobby.isOnlineGame && __instance.hasBeenInitialized && __instance.allClientsSynced && !GameSession.inMenus
                           && !GameSessionHandler.GameIsPaused && Updater.SimulationTicks > 60;
            if (!playing || SteamManager.startParameters.seed != seed)
            {
                Report(__instance);
                seed = SteamManager.startParameters.seed;
                if (!playing)
                {
                    return;
                }
            }

            double now = Time.realtimeSinceStartupAsDouble;
            if (!measuring)
            {
                Begin(now);
                return;
            }

            int ticks = Updater.SimulationTicks - ticksBefore;
            lastTick = Updater.SimulationTicks;
            ticksPerFrame[Math.Min(ticks, ticksPerFrame.Length - 1)]++;
            double frame = Time.unscaledDeltaTime * 1000.0;
            frameTimes.Add(frame);
            if (frame > longestFrame)
            {
                longestFrame = frame;
                longestFrameAt = (float)Updater.SimTimeSinceLevelLoaded;
            }

            delays.Add(Host.delayBufferSize);

            // Host.Update só soma em timeSpentHalted quando está na hora do próximo passo e a fila está vazia; cada passo dado zera.
            bool stalled = ticks > 0 ? __instance.timeSpentHalted > 0 : __instance.timeSpentHalted > haltedBefore;
            if (stalled)
            {
                stalledFrames++;
                currentStall += frame;
                Client slowest = __instance.clients.OrderBy(client => client.InputPacketsReceived).FirstOrDefault();
                if (slowest != null)
                {
                    waitedFor.TryGetValue(slowest.steamConnection.steamName, out int count);
                    waitedFor[slowest.steamConnection.steamName] = count + 1;
                }
            }
            else if (currentStall > 0)
            {
                stalls.Add(currentStall);
                currentStall = 0;
            }

            long memory = GC.GetTotalMemory(false);
            if (memory > lastMemory)
            {
                allocated += memory - lastMemory;
            }

            lastMemory = memory;
        }

        private static void Begin(double now)
        {
            measuring = true;
            roundStartedAt = now;
            longestFrame = 0;
            firstTick = lastTick = Updater.SimulationTicks;
            ticksPerFrame = new int[10];
            stalledFrames = 0;
            currentStall = 0;
            stalls.Clear();
            waitedFor.Clear();
            frameTimes.Clear();
            delays.Clear();
            realDelays.Clear();
            buttonChanges.Clear();
            buttonsApplied = buttonsRead;
            lostChanges = 0;
            allocated = 0;
            lastMemory = GC.GetTotalMemory(false);
            collections = GC.CollectionCount(0);
            foreach (Meter meter in meters.Values)
            {
                meter.Samples.Clear();
            }
        }

        private static void Report(Host host)
        {
            if (!measuring)
            {
                return;
            }

            measuring = false;
            double seconds = Time.realtimeSinceStartupAsDouble - roundStartedAt;
            if (frameTimes.Count < 120)
            {
                return;
            }

            int ticks = lastTick - firstTick;
            double[] sorted = frameTimes.OrderBy(value => value).ToArray();
            double[] sortedDelays = realDelays.DefaultIfEmpty(0).OrderBy(value => value).ToArray();
            var text = new StringBuilder();
            text.AppendFormat(CultureInfo.InvariantCulture,
                "[medida] rodada {0}, {1} jogadores: {2:F0} s, {3:F1} passos/s, {4:F0} fps; parou {5} vezes ({6:F1}/min), {7:F0} ms ao todo, " +
                "pior {8:F0} ms, por causa de {9}; atraso {10:F1} passos, medido {17:F0} ms (p95 {18:F0}, {19} toques perdidos de {20}); quadro p50 {11:F1} p99 {12:F1} máx {13:F0} ms, aos {21:F1} s; passos por quadro {14}; " +
                "lixo {15:F0} KB/s, {16} coletas",
                OnlineBot.Round, host.clients.Count + 1, seconds, ticks / seconds, frameTimes.Count / seconds, stalls.Count,
                stalls.Count / seconds * 60, stalls.Sum(), stalls.Count > 0 ? stalls.Max() : 0,
                waitedFor.Count == 0 ? "ninguém" : string.Join(" ", waitedFor.OrderByDescending(entry => entry.Value).Select(entry => $"{entry.Key}={entry.Value}")),
                delays.Average(), sorted[sorted.Length / 2], sorted[(int)(sorted.Length * 0.99)], sorted[sorted.Length - 1],
                string.Join("/", ticksPerFrame.Take(5)), allocated / 1024 / seconds, GC.CollectionCount(0) - collections,
                sortedDelays.Average(), sortedDelays[(int)(sortedDelays.Length * 0.95)], lostChanges, realDelays.Count, longestFrameAt);
            HarnessPlugin.Log.LogInfo(text.ToString());

            foreach (KeyValuePair<string, Meter> entry in meters)
            {
                HarnessPlugin.Log.LogInfo($"[custo] {host.clients.Count + 1} jogadores, {entry.Key}: {entry.Value.Describe(frameTimes.Count)}");
            }
        }

        private static void DescribeGame(Host host)
        {
            HarnessPlugin.Log.LogInfo(string.Format(CultureInfo.InvariantCulture,
                "[jogo] ExtraInputDelayMillis {0}, ExtraInputDelayVariation {1}, StandardDeviationMultiple {2}, extraDelayBuffer {3}, " +
                "delayBufferDecreaseResistence {4}, AdaptiveInputDelayBuffer {5}, PingMeasurmentsRate {6}, catchupWindow {7}, packetLoss {8}, " +
                "passo {9:F5} s, coleta incremental {10} (fatia {11} ms), runInBackground {12}, texto de depuração ativo {13}, vSync {14}, alvo {15} fps",
                host.ExtraInputDelayMillis, host.ExtraInputDelayVariation, host.StandardDeviationMultiple, host.extraDelayBuffer,
                host.delayBufferDecreaseResistence, host.AdaptiveInputDelayBuffer, Host.PingMeasurmentsRate, host.catchupWindow, host.packetLoss,
                (double)GameTime.FixedTimeStep, GarbageCollector.isIncremental, GarbageCollector.incrementalTimeSliceNanoseconds / 1e6,
                HarnessPlugin.GameRunsInBackground, host.DebugTextRenderer != null && host.DebugTextRenderer.isActiveAndEnabled,
                QualitySettings.vSyncCount, Application.targetFrameRate));
        }
    }
}
