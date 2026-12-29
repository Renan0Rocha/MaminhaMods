using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BoplFixedMath;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BoplLocalMultiplayer
{
    // Uma rodada acelerada, sem rede, para cada habilidade do jogo: todos os jogadores a têm no primeiro botão, com
    // outras duas sorteadas. Procura código que só funciona para os jogadores 1 a 4 e conta quem usou o quê.
    internal sealed class AbilityArena : MonoBehaviour
    {
        private const int FirstLevelScene = 6;
        private const float RoundSeconds = 30f;
        private static readonly int[] levels = { 0, 1, 5, 20, 30, 41, 60, 70, 90, 100 };

        private static readonly Dictionary<string, int[]> uses = new Dictionary<string, int[]>();
        private static BotBrain[] brains;
        // -Jogadores 2 -Habilidades "Great Shield,Bow" -Rodadas 2 compara frente e costas.
        private static readonly bool Duel = TestSettings.Abilities.Length == 2 && PlayerCount == 2;
        private static int duelRound;

        private static int PlayerCount => int.Parse(System.Environment.GetEnvironmentVariable("BMPH_PLAYERS") ?? "8");

        private IEnumerator Start()
        {
            HarnessPlugin.AddMissingDevices();
            while (SceneManager.GetActiveScene().name != "MainMenu" || SteamManager.instance == null || Settings.Get() == null)
            {
                yield return null;
            }

            yield return new WaitForSecondsRealtime(1.5f);
            Host.recordReplay = false;
            GameLobby.isOnlineGame = false;
            Application.targetFrameRate = -1;

            int abilityCount = SteamManager.instance.abilityIcons.sprites.Count - 1;
            int total = Duel ? TestSettings.Rounds : abilityCount * TestSettings.Rounds;
            for (int round = TestSettings.Index; round < total; round += TestSettings.Count)
            {
                yield return RunRound(round, 1 + round % abilityCount, abilityCount);
            }

            File.WriteAllLines(Path.Combine(TestSettings.OutputDir, $"habilidades-{TestSettings.Index}.tsv"),
                uses.Select(entry => $"{entry.Key}\t{string.Join("\t", entry.Value.Skip(1))}"));
            HarnessPlugin.Quit($"arena concluída, {total} rodadas ao todo");
        }

        private static IEnumerator RunRound(int round, int ability, int abilityCount)
        {
            var random = new System.Random(round * 7919 + 17);
            PlayerColors colors = Resources.FindObjectsOfTypeAll<PlayerColors>().First();
            var players = new List<Player>();
            duelRound = round;
            if (Duel) previousHit = "";
            for (int i = 0; i < PlayerCount; i++)
            {
                if (Duel) ability = SteamManager.instance.abilityIcons.IndexOf(TestSettings.Abilities[i]);
                if (ability < 1) throw new System.ArgumentException(TestSettings.Abilities[i]);
                players.Add(CharacterSelectHandler_online.InitPlayer(i + 1, (byte)(i % colors.Length), (byte)i, (byte)ability,
                    (byte)random.Next(1, abilityCount + 1), (byte)random.Next(1, abilityCount + 1), 3, colors));
            }

            brains = players.Select(player => new BotBrain(round * 101 + player.Id)).ToArray();
            int level = Duel ? 0 : levels[round % levels.Length];
            HarnessPlugin.Log.LogInfo($"[arena] rodada {round}, nível {level}: {players[0].Abilities[0].name}");

            Time.timeScale = 1f;
            Updater.ReInit();
            Updater.InitSeed((uint)(5000 + round));
            PlayerHandler.Get().SetPlayerList(players);
            GameSession.Init();
            GameSession.SetCurrentLevel((byte)level);
            Updater.PreLevelLoad();
            SceneManager.LoadScene(FirstLevelScene + level, LoadSceneMode.Single);
            if (!WinnerTriangleCanvas.HasBeenSpawned)
            {
                SceneManager.LoadScene("winnerTriangle", LoadSceneMode.Additive);
            }

            Updater.PostLevelLoad();
            yield return null;
            yield return null;

            Time.timeScale = Duel ? 3f : 10f;
            bool captured = false;
            float deadline = Time.realtimeSinceStartup + 20f;
            while ((float)Updater.SimTimeSinceLevelLoaded < (Duel ? 12 : RoundSeconds) && Time.realtimeSinceStartup < deadline
                   && ((float)Updater.SimTimeSinceLevelLoaded < 2f || !GameSessionHandler.HasGameEnded()))
            {
                if (Duel && !captured && (float)Updater.SimTimeSinceLevelLoaded > 8.6f)
                {
                    captured = true;
                    HarnessPlugin.Screenshot("duelo" + round);
                }
                yield return null;
            }

            HarnessPlugin.Log.LogInfo($"[arena] rodada {round} parou em {(float)Updater.SimTimeSinceLevelLoaded:F0} s, vivos: {players.Count(player => player.IsAlive)}");
            Time.timeScale = 1f;
            brains = null;
        }

        [HarmonyPatch(typeof(Updater), nameof(Updater.TickSimulation))]
        internal static class ArenaInputPatch
        {
            private static void Prefix()
            {
                if (brains == null)
                {
                    return;
                }

                List<Player> players = PlayerHandler.Get().PlayerList();
                for (int i = 0; i < players.Count && i < brains.Length; i++)
                {
                    var input = new InputPacket();
                    if (Duel)
                    {
                        float t = (float)Updater.SimTimeSinceLevelLoaded;
                        players[i].UsesKeyboardAndMouse = true;
                        Vec2 aim = players[1-i].Position - players[i].Position;
                        if (i == 0 && duelRound % 2 == 1) aim = -aim;
                        input.joystickAngle = Player.InputProfile.JoyStickAngleByteFromVector(Vec2.NormalizedSafe(aim));
                        input.ab1 = i == 0 ? t >= 8 && t < 8.3f : t >= 8.1f && t < 8.85f;
                    }
                    else brains[i].Decide(players[i], ref input);
                    players[i].OverrideInputWithNetworkInput(input);
                }
            }
        }

        private static string previousHit;

        [HarmonyPatch(typeof(PlayerCollision), nameof(PlayerCollision.KillPlayerOnCollision))]
        internal static class HitPatch
        {
            private static void Postfix(PlayerCollision __instance, CollisionInformation collision, bool __result, bool __runOriginal)
            {
                if (!Duel || __instance.GetPlayerId() != 1 || collision.colliderPP.fixTrans == null) return;
                if (__runOriginal && !__result) return;
                string hit = collision.colliderPP.fixTrans.name + (__result ? " matou" : " bloqueado");
                if (previousHit == hit) return;
                previousHit = hit;
                HarnessPlugin.Log.LogInfo($"[duelo] rodada {duelRound}, {hit} em {(float)Updater.SimTimeSinceLevelLoaded:F2}s");
            }
        }

        [HarmonyPatch(typeof(SlimeController), nameof(SlimeController.EnterAbility))]
        internal static class AbilityUsePatch
        {
            private static void Prefix(SlimeController __instance, int abilityIndex)
            {
                string name = __instance.abilities[abilityIndex] == null ? "?" : __instance.abilities[abilityIndex].name.Replace("(Clone)", "");
                if (Duel) HarnessPlugin.Log.LogInfo($"[duelo] {name} em {__instance.body.position}");
                if (!uses.TryGetValue(name, out int[] byPlayer))
                {
                    uses[name] = byPlayer = new int[9];
                }

                byPlayer[Mathf.Clamp(__instance.playerNumber, 0, 8)]++;
            }
        }
    }
}
