using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BoplFixedMath;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace BoplLocalMultiplayer
{
    // Uma pessoa de verdade contra robôs (RockBot), todos nesta cópia, pelo caminho do LOCAL. Os robôs entram na sala, escolhem
    // e ficam prontos sozinhos; a partida só começa com a pessoa dentro, e quem começa é ela. Com Levels, as rodadas abrem os
    // níveis da lista, um depois do outro, no lugar do sorteio.
    internal sealed class HandMatch : MonoBehaviour
    {
        private const int FirstLevelScene = 6;
        private const float SecondsBeforeRoom = 2f;
        private const float SecondsBeforeSeats = 1f;
        private const float SecondsBetweenSeats = 0.15f;
        private const float SecondsToGetReady = 0.8f;
        private const float SecondsBeforeScore = 1.5f;
        private const int SecondsWithoutPerson = 20;

        private static readonly System.Random random = TestSettings.Seed == 0 ? new System.Random() : new System.Random(TestSettings.Seed);
        private static readonly Dictionary<int, RockBot> brains = new Dictionary<int, RockBot>();
        private static readonly Dictionary<string, int> uses = new Dictionary<string, int>();
        private static readonly Dictionary<int, string> lastUses = new Dictionary<int, string>();
        private static readonly List<Robot> robots = new List<Robot>();
        private static GameSessionHandler brainsRound;
        private static int missileOwner;
        private static bool personIsOut;
        private static bool brainFailed;

        private int scene;
        private float secondsInScene;
        private float secondsPaused;
        private float nextSeat;
        private static int levelsOpened;

        private int round;
        private bool openedRoom;
        private bool wroteScore;

        // O controle só existe para o jogo: o robô não aperta os botões dele (RobotInputPatch).
        private sealed class Robot
        {
            public Gamepad Pad;
            public float SatAt = -1f;
        }

        internal static void Install(Harmony harmony)
        {
            harmony.PatchAll(typeof(RobotInputPatch));
            harmony.PatchAll(typeof(AbilityUsePatch));
            harmony.PatchAll(typeof(MissileHitPatch));
            harmony.PatchAll(typeof(DeathPatch));
            if (TestSettings.Levels.Length > 0)
            {
                harmony.PatchAll(typeof(FirstLevelPatch));
                harmony.PatchAll(typeof(NextLevelPatch));
            }
        }

        // Com uma fase só em Levels, toda rodada é nela; com várias, uma depois da outra.
        internal static int LevelNow => TestSettings.Levels[levelsOpened % TestSettings.Levels.Length];

        internal static bool IsRobot(Player player) => !player.UsesKeyboardAndMouse && robots.Any(robot => robot.Pad == player.inputDevice);

        internal static bool IsRobot(CharacterSelectBox box)
        {
            return box.menuState != CharSelectMenu.join && !box.UseskeyboardMouse && robots.Any(robot => robot.Pad == box.currentGamePad);
        }

        private void Start()
        {
            Host.recordReplay = false;
            if (TestSettings.ChecksHandMatch)
            {
                gameObject.AddComponent<HandMatchCheck>();
            }
        }

        private void Update()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.handle != scene)
            {
                scene = active.handle;
                secondsInScene = 0f;
                secondsPaused = 0f;
                nextSeat = 0f;
                wroteScore = false;
                robots.ForEach(robot => robot.SatAt = -1f);
            }

            secondsInScene += Time.unscaledDeltaTime;
            if (active.name == "MainMenu")
            {
                OpenRoomOnce();
            }
            else if (active.name == "CharacterSelect")
            {
                SeatRobots();
            }
            else if (active.buildIndex >= FirstLevelScene && GameSessionHandler.GameIsPaused && !wroteScore)
            {
                secondsPaused += Time.unscaledDeltaTime;
                if (secondsPaused > SecondsBeforeScore)
                {
                    wroteScore = true;
                    WriteScore();
                }
            }
        }

        private void OpenRoomOnce()
        {
            if (openedRoom || secondsInScene < SecondsBeforeRoom || SteamManager.instance == null || Settings.Get() == null)
            {
                return;
            }

            openedRoom = true;
            for (int i = 0; i < TestSettings.Robots; i++)
            {
                robots.Add(new Robot { Pad = InputSystem.AddDevice<Gamepad>($"Robô {i + 1}") });
            }

            PlayButton local = FindObjectsOfType<PlayButton>().First(button => !button.startOnlineInstead && !button.startTutorialInstead);
            local.InputActive = true;
            local.Click();
        }

        // O mesmo caso toda vez que a sala abre: na volta de uma partida, o jogo já devolveu os robôs às vagas, sem ficarem prontos.
        private void SeatRobots()
        {
            CharacterSelectHandler room = CharacterSelectHandler.selfRef;
            if (secondsInScene < SecondsBeforeSeats || room == null || room.goingBackOperation != null)
            {
                return;
            }

            CharacterSelectBox[] boxes = room.characterSelectBoxes;
            bool personInside = boxes.Any(box => box.menuState != CharSelectMenu.join && !IsRobot(box));
            for (int i = 0; i < robots.Count; i++)
            {
                Robot robot = robots[i];
                CharacterSelectBox box = boxes.FirstOrDefault(taken => IsRobot(taken) && taken.currentGamePad == robot.Pad);
                if (box == null)
                {
                    box = secondsInScene < nextSeat ? null : FreeBox(boxes, i + 1);
                    if (box != null)
                    {
                        nextSeat = secondsInScene + SecondsBetweenSeats;
                        Sit(robot, box);
                    }

                    continue;
                }

                if (robot.SatAt < 0f)
                {
                    robot.SatAt = secondsInScene;
                    ChooseAbilities(box);
                }

                // O último a ficar pronto espera a pessoa: só com robôs, o jogo já liberaria o começo.
                bool mayBeReady = i > 0 || personInside;
                if (box.menuState == CharSelectMenu.select && mayBeReady && secondsInScene - robot.SatAt > SecondsToGetReady)
                {
                    box.OnEnterReady();
                }
                else if (box.menuState == CharSelectMenu.ready && !mayBeReady)
                {
                    box.OnEnterSelect();
                }
            }
        }

        // A primeira vaga fica para a pessoa, enquanto houver outra.
        private static CharacterSelectBox FreeBox(CharacterSelectBox[] boxes, int preferred)
        {
            if (preferred < boxes.Length && boxes[preferred].menuState == CharSelectMenu.join)
            {
                return boxes[preferred];
            }

            return boxes.LastOrDefault(box => box.menuState == CharSelectMenu.join);
        }

        // O que CharSelectClickToJoin faz com quem aperta A, sem o som.
        private static void Sit(Robot robot, CharacterSelectBox box)
        {
            CharacterSelectBox.deviceIds[box.RectangleIndex] = robot.Pad.deviceId;
            box.UseskeyboardMouse = false;
            box.currentGamePad = robot.Pad;
            box.OnEnterSelect();
        }

        private static void ChooseAbilities(CharacterSelectBox box)
        {
            NamedSpriteList all = SteamManager.instance.abilityIcons;
            List<int> known = RobotShot.KnownAbilities.Select(all.IndexOf).Where(index => index > 1).OrderBy(_ => random.Next()).ToList();
            int next = 0;
            foreach (SelectAbility ability in box.selectables.OfType<SelectAbility>())
            {
                ability.Select(known[next++ % known.Count]);
            }
        }

        private void WriteScore()
        {
            round++;
            List<Player> players = PlayerHandler.Get().PlayerList();
            string scores = string.Join(" ", players.Select(player =>
                $"P{player.Id}{(IsRobot(player) ? "" : "(pessoa)")}={player.GamesWon}v/{player.Kills}k/{(player.WonThisRound ? "venceu" : player.CauseOfDeath.ToString())}"));
            HarnessPlugin.Log.LogInfo($"[rodada {round}] {SceneManager.GetActiveScene().name}, {(float)Updater.SimTimeSinceLevelLoaded:F0} s de jogo: {scores}");
            HarnessPlugin.Log.LogInfo($"[rodada {round}] habilidades: {string.Join(", ", uses.OrderByDescending(entry => entry.Value).Select(entry => $"{entry.Key} {entry.Value}"))}");
            GeyserWatch.LogRound(round);
            ShieldWatch.LogRound(round);
            uses.Clear();
        }

        // Uma decisão por passo da simulação, e não por quadro desenhado: o robô joga igual em qualquer PC.
        [HarmonyPatch(typeof(Updater), nameof(Updater.TickSimulation))]
        private static class RobotInputPatch
        {
            private static void Prefix()
            {
                GameSessionHandler session = GameSessionHandler.selfRef;
                if (session == null || session.slimeControllers == null || GameSessionHandler.GameIsPaused)
                {
                    return;
                }

                if (session != brainsRound)
                {
                    brainsRound = session;
                    brains.Clear();
                    lastUses.Clear();
                    personIsOut = false;
                }

                List<Player> players = PlayerHandler.Get().PlayerList();
                if (!personIsOut && !players.Any(player => player.IsAlive && !IsRobot(player)))
                {
                    // Quem já morreu não fica esperando os robôs se acharem: a morte súbita vem logo.
                    personIsOut = true;
                    session.TimeBeforeSuddenDeath = Fix.Min(session.TimeBeforeSuddenDeath, Updater.SimTimeSinceLevelLoaded + (Fix)(long)SecondsWithoutPerson);
                }

                foreach (Player player in players.Where(IsRobot))
                {
                    if (TestSettings.IdleBots)
                    {
                        player.OverrideInputWithNetworkInput(default);
                        continue;
                    }
                    if (!brains.TryGetValue(player.Id, out RockBot brain))
                    {
                        brains[player.Id] = brain = new RockBot(player, random.Next());
                    }

                    player.OverrideInputWithNetworkInput(DecideSafely(brain));
                }
            }

            // Uma exceção daqui pararia a simulação inteira: o robô só fica parado neste passo, e a primeira vai para o log.
            private static InputPacket DecideSafely(RockBot brain)
            {
                try
                {
                    return brain.Decide();
                }
                catch (Exception error)
                {
                    if (!brainFailed)
                    {
                        brainFailed = true;
                        HarnessPlugin.Log.LogError($"[jogar] O robô falhou: {error}");
                    }

                    return new InputPacket();
                }
            }
        }

        [HarmonyPatch(typeof(SlimeController), nameof(SlimeController.EnterAbility))]
        private static class AbilityUsePatch
        {
            private static void Prefix(SlimeController __instance, int abilityIndex)
            {
                string name = RobotShot.NameOf(__instance.abilities[abilityIndex]);
                uses.TryGetValue(name, out int count);
                uses[name] = count + 1;
                lastUses[__instance.playerNumber] = $"{name} aos {(float)Updater.SimTimeSinceLevelLoaded:F1} s";
            }
        }

        // O jogo não guarda de quem é a explosão do míssil: a morte por ela chega ao Kill com o número 0.
        [HarmonyPatch(typeof(Missile), nameof(Missile.OnCollide))]
        private static class MissileHitPatch
        {
            private static void Prefix(Missile __instance) => missileOwner = __instance.GetComponent<Item>().OwnerId;
        }

        // Mostra se os robôs morrem uns pelos outros, na lava ou pela própria habilidade.
        [HarmonyPatch(typeof(Player), nameof(Player.Kill))]
        private static class DeathPatch
        {
            private static void Prefix(Player __instance, int idOfKiller, CauseOfDeath causeOfDeath)
            {
                string nobody = GeyserWatch.Burned(__instance, idOfKiller, causeOfDeath) ? "gêiser" : "ninguém";
                string killer = idOfKiller == Constants.ENVIRONMENTAL_PLAYER_ID ? nobody : idOfKiller == 0 ? $"míssil de P{missileOwner}" : $"P{idOfKiller}";
                lastUses.TryGetValue(__instance.Id, out string lastUse);
                HarnessPlugin.Log.LogInfo($"[morte] aos {(float)Updater.SimTimeSinceLevelLoaded:F1} s: P{__instance.Id} por {killer} ({causeOfDeath}); usou por último {lastUse ?? "nada"}.");
            }
        }

        [HarmonyPatch(typeof(CharacterSelectHandler), nameof(CharacterSelectHandler.TryStartGame_inner))]
        private static class FirstLevelPatch
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                MethodInfo load = AccessTools.Method(typeof(SceneManager), nameof(SceneManager.LoadScene), new[] { typeof(string) });
                List<CodeInstruction> codes = instructions.ToList();
                codes.Single(code => code.Calls(load)).operand = AccessTools.Method(typeof(FirstLevelPatch), nameof(Open));
                return codes;
            }

            public static void Open(string scene)
            {
                levelsOpened = 0;
                GameSession.SetCurrentLevel((byte)LevelNow);
                GameSessionHandler.LoadNextLevelScene();
            }
        }

        // Por último: o mod também olha o que saiu.
        [HarmonyPatch(typeof(GameSession), nameof(GameSession.RandomBagLevel))]
        private static class NextLevelPatch
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(ref int __result)
            {
                levelsOpened++;
                __result = LevelNow;
                GameSession.currentLevel = (byte)__result;
            }
        }
    }
}
