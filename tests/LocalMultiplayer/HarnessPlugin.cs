using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BoplLocalMultiplayer
{
    [BepInPlugin("com.renanrocha.boplmoreplayers.localmultiplayer", "BoplLocalMultiplayer", "1.0.0")]
    public class HarnessPlugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;

        // Como o jogo vem configurado: se falso, ele para quando a pessoa troca de janela.
        internal static bool GameRunsInBackground { get; private set; }

        private static readonly Dictionary<string, int> problems = new Dictionary<string, int>();

        // Uma exceção que atravessa uma rotina do robô para a rotina, e a cópia ficaria parada até o tempo limite. As do
        // próprio jogo também passam por aqui, quando a mensagem chega pela Steam simulada, e não param o robô.
        private static readonly Regex robotRoutine = new Regex(@"BoplLocalMultiplayer\.(?!SteamPatches)\w+\+<\w+>d__\d+\.MoveNext");

        // O que esta cópia faz depois da etapa atual, sem fechar o jogo.
        private static readonly Queue<Type> nextStages = new Queue<Type>();
        private static GameObject driver;
        private static int stage;

        // Um PC fraco leva mais tempo em cada quadro.
        private void Update()
        {
            if (TestSettings.SlowFrameMs > 0)
            {
                double until = Wire.NowMs() + TestSettings.SlowFrameMs;
                while (Wire.NowMs() < until)
                {
                }
            }
        }

        private void Awake()
        {
            Log = Logger;
            if (!TestSettings.Enabled)
            {
                Log.LogInfo("Sem BMPH_INDEX: ambiente de teste desligado.");
                return;
            }

            GameRunsInBackground = Application.runInBackground;
            if (!TestSettings.PersonPlays)
            {
                Application.runInBackground = true;
            }

            if (TestSettings.IsMuted)
            {
                AudioListener.volume = 0f;
            }

            Application.logMessageReceived += OnUnityLog;

            var harmony = new Harmony("com.renanrocha.boplmoreplayers.localmultiplayer");
            harmony.PatchAll(typeof(SteamPatches));
            harmony.PatchAll(typeof(RelayCallsPatch));
            harmony.PatchAll(typeof(KeepUserSettingsPatch));
            harmony.PatchAll(typeof(KeepUserReplaysPatch));
            harmony.PatchAll(typeof(ReplaysInTestFolderPatch));
            GeyserWatch.Install(harmony);
            ShieldWatch.Install(harmony);
            ForcedCondition.Install(harmony);
            if (TestSettings.Storm || TestSettings.Camper) harmony.PatchAll(typeof(StormWatch));
            Wire.Open();

            if (TestSettings.Mode == "mapas")
            {
                harmony.PatchAll(typeof(EarlySuddenDeathPatch));
                nextStages.Enqueue(typeof(MapTour));
            }
            else if (TestSettings.Mode == "local")
            {
                nextStages.Enqueue(typeof(LocalMatch));
            }
            else if (TestSettings.Mode == "atualizar")
            {
                UpdateTour.UseTestAddress();
                nextStages.Enqueue(typeof(UpdateTour));
            }
            else if (TestSettings.Mode == "icones")
            {
                nextStages.Enqueue(typeof(IconSheet));
            }
            else if (TestSettings.Mode == "habilidades")
            {
                harmony.PatchAll(typeof(AbilityArena.ArenaInputPatch));
                harmony.PatchAll(typeof(AbilityArena.HitPatch));
                harmony.PatchAll(typeof(AbilityArena.AbilityUsePatch));
                nextStages.Enqueue(typeof(AbilityArena));
            }
            else if (TestSettings.Mode == "jogar")
            {
                HandMatch.Install(harmony);
                nextStages.Enqueue(typeof(HandMatch));
            }
            else
            {
                harmony.PatchAll(typeof(BotInputPatch));
                harmony.PatchAll(typeof(ForcedDrawPatch));
                harmony.PatchAll(typeof(FixedRoundPatch));
                harmony.PatchAll(typeof(EarlySuddenDeathPatch));
                if (TestSettings.Levels.Length > 0 && !TestSettings.DrawsLevels)
                {
                    harmony.PatchAll(typeof(ForcedLevelPatch));
                }

                if (TestSettings.Measure)
                {
                    Perf.Install(harmony);
                }

                Type[] stages = TestSettings.LocalAround > 0
                    ? new[] { typeof(LocalMatch), typeof(OnlineBot), typeof(LocalMatch) }
                    : new[] { typeof(OnlineBot) };
                Array.ForEach(stages, nextStages.Enqueue);
            }

            if (nextStages.Contains(typeof(LocalMatch)))
            {
                harmony.PatchAll(typeof(LocalMatch.RandomStatePatch));
                harmony.PatchAll(typeof(LocalMatch.RoomStartTimePatch));
            }

            driver = new GameObject("BoplLocalMultiplayer") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(driver);
            driver.AddComponent(nextStages.Dequeue());
            Log.LogInfo($"Cópia {TestSettings.Index + 1} de {TestSettings.Count}, modo {TestSettings.Mode}.");
        }

        internal static bool IsLastStage => nextStages.Count == 0;

        // Fim de uma etapa que deu certo; quem encontra um problema chama Quit direto.
        internal static void FinishStage(string reason)
        {
            if (IsLastStage)
            {
                Quit(reason);
                return;
            }

            Log.LogInfo($"[teste] etapa concluída: {reason}.");
            stage++;
            driver.AddComponent(nextStages.Dequeue());
        }

        // Da segunda etapa em diante, espera todas as cópias terminarem a anterior: cada uma deixa um arquivo quando chega.
        internal static IEnumerator WaitForOtherCopies()
        {
            if (stage == 0)
            {
                yield break;
            }

            File.WriteAllText(Path.Combine(TestSettings.OutputDir, $"etapa{stage}-{TestSettings.Index}.txt"), "");
            while (Directory.GetFiles(TestSettings.OutputDir, $"etapa{stage}-*.txt").Length < TestSettings.Count)
            {
                yield return new WaitForSecondsRealtime(0.5f);
            }
        }

        // Sem janela, a Unity não cria teclado nem mouse, e o jogo lê Keyboard.current sem conferir se é nulo.
        // Não pode rodar no Awake do plugin: nessa hora o InputSystem ainda está se inicializando.
        internal static void AddMissingDevices()
        {
            if (Keyboard.current == null)
            {
                InputSystem.AddDevice<Keyboard>();
            }

            if (Mouse.current == null)
            {
                InputSystem.AddDevice<Mouse>();
            }

            // Numa janela sem foco, a Unity desliga os dispositivos de verdade.
            InputSystem.EnableDevice(Keyboard.current);
            InputSystem.EnableDevice(Mouse.current);
        }

        // Conta erros e exceções por mensagem; o resumo sai no fim do teste.
        private static void OnUnityLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Log)
            {
                return;
            }

            string firstLine = message.Split('\n')[0];
            string key = $"{type}: {firstLine}";
            problems.TryGetValue(key, out int count);
            problems[key] = count + 1;
            if (count == 0 && type != LogType.Warning)
            {
                Log.LogError($"[unity] {key}\n{stackTrace}");
            }

            if (type == LogType.Exception && robotRoutine.IsMatch(stackTrace))
            {
                Quit($"O ROBÔ FALHOU: {firstLine}");
            }
        }

        internal static void WriteProblems()
        {
            var lines = new List<string>();
            foreach (KeyValuePair<string, int> entry in problems)
            {
                lines.Add($"{entry.Value}x {entry.Key}");
            }

            File.WriteAllLines(Path.Combine(TestSettings.OutputDir, $"problemas-{TestSettings.Index}.txt"), lines);
        }

        internal static void Quit(string reason)
        {
            WriteProblems();
            Log.LogInfo($"[teste] fim: {reason}. Pacotes de jogo: {Wire.GamePacketsSent} enviados, {Wire.GamePacketsReceived} recebidos.");
            File.WriteAllText(Path.Combine(TestSettings.OutputDir, $"fim-{TestSettings.Index}.txt"), reason);
            Application.Quit();
        }

        // Fecha na hora: ninguém é avisado, ao contrário de Application.Quit.
        internal static void Vanish(string reason)
        {
            File.WriteAllText(Path.Combine(TestSettings.OutputDir, $"fim-{TestSettings.Index}.txt"), reason);
            System.Diagnostics.Process.GetCurrentProcess().Kill();
        }

        // detail: quantas vezes maior que a janela, para olhar de perto.
        internal static void Screenshot(string name, int detail = 1)
        {
            if (TestSettings.Screenshots)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(TestSettings.OutputDir, $"{name}-{TestSettings.Index}.png"), detail);
            }
        }
    }
}
