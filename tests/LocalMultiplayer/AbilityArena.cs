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

        // -Jogadores 2 -Habilidades "Great Shield,Bow" -Rodadas 2 compara frente e costas: P1 usa a primeira e P2 atira nele com a outra.
        private static readonly bool Duel = TestSettings.Abilities.Length == 2 && PlayerCount == 2;

        // Quando a recarga mais longa já acabou: a do escudo leva 6 segundos, e no começo da rodada falta mais 1,5.
        private const float DuelStart = 10f;
        private const float DuelSeconds = 14f;

        // Em que passos sai uma foto, contando de quando P1 usou a habilidade e de quando algo bateu nele pela primeira vez.
        private static readonly HashSet<int> usePhotos = new HashSet<int> { 1, 3, 6, 9, 12, 16, 24, 40, 100, 114, 118, 121, 124, 127, 130, 134, 140 };
        private static readonly HashSet<int> hitPhotos = new HashSet<int> { 1, 3, 5, 8, 11, 15, 20 };
        private static int duelRound;
        private static int usedAt;
        private static int hitAt;
        private static bool close;

        // De onde P2 ataca, visto de P1, quanto tempo depois dele e por quanto tempo segura o botão: o laser só sai e o míssil só é
        // guiado enquanto ele está apertado. De mais longe, uma plataforma fica no caminho dos tiros. É dela que o míssil sai, e antes,
        // porque demora a chegar. O meteoro cai reto.
        private static (int X, int Y, float Wait, float Hold) Attack => TestSettings.Abilities[1] switch
        {
            "Beam" => (11, 1, 0.1f, 2.5f),
            "Meteor" => (0, 14, 0.1f, 0.6f),
            "Missile" => (12, 8, -0.7f, 2.5f),
            _ => (11, 1, 0.1f, 1.1f),
        };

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
            previousHit = "";
            usedAt = hitAt = int.MaxValue;
            close = false;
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
            bool recorded = !Duel || !TestSettings.RecordStorm || !TestSettings.Screenshots;
            float deadline = Time.realtimeSinceStartup + (Duel ? 60f : 20f);
            while ((float)Updater.SimTimeSinceLevelLoaded < (Duel ? DuelSeconds : RoundSeconds) && Time.realtimeSinceStartup < deadline
                   && ((float)Updater.SimTimeSinceLevelLoaded < 2f || !GameSessionHandler.HasGameEnded()))
            {
                if (Duel && (float)Updater.SimTimeSinceLevelLoaded > DuelStart - 1f)
                {
                    // Devagar, para cada passo ter o próprio quadro; com o som, na velocidade do jogo.
                    Time.timeScale = TestSettings.RecordStorm ? 1f : 0.25f;
                    if (!recorded)
                    {
                        recorded = true;
                        SoundRecorder.Begin("duelo" + round, DuelSeconds - DuelStart);
                    }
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
                float t = (float)Updater.SimTimeSinceLevelLoaded;
                if (Duel && !close && t >= DuelStart + Attack.Wait)
                {
                    close = true;
                    SceneTweaks.Throw(1, players[0].Position + new Vec2((Fix)Attack.X, (Fix)Attack.Y));
                }

                for (int i = 0; i < players.Count && i < brains.Length; i++)
                {
                    var input = new InputPacket();
                    if (Duel)
                    {
                        players[i].UsesKeyboardAndMouse = true;

                        // O míssil é guiado de onde ele está, e é para ele que P1 olha.
                        Vec2 threat = players[1].InSparkShot ? players[1].CustomAimAbilityPosition : players[1].Position;
                        Vec2 aim = players[0].Position - threat;
                        if (i == 0 && duelRound % 2 == 0) aim = -aim;

                        // A flecha cai no caminho.
                        if (i == 1 && TestSettings.Abilities[1] == "Bow") aim += Vec2.up * Fix.Abs(aim.x) * (Fix)0.1f;
                        input.joystickAngle = Player.InputProfile.JoyStickAngleByteFromVector(Vec2.NormalizedSafe(aim));
                        float start = i == 0 ? DuelStart : DuelStart + Attack.Wait;
                        input.ab1 = t >= start && t < start + (i == 0 ? 0.3f : Attack.Hold);
                    }
                    else brains[i].Decide(players[i], ref input);
                    players[i].OverrideInputWithNetworkInput(input);
                }

                if (Duel && !TestSettings.RecordStorm)
                {
                    int used = Updater.SimulationTicks - usedAt;
                    int hit = Updater.SimulationTicks - hitAt;
                    if (hitPhotos.Contains(hit)) HarnessPlugin.Screenshot($"duelo{duelRound}-bateu{hit:D2}", 3);
                    else if (usePhotos.Contains(used)) HarnessPlugin.Screenshot($"duelo{duelRound}-{used:D3}", 3);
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
                hitAt = Mathf.Min(hitAt, Updater.SimulationTicks);
                HarnessPlugin.Log.LogInfo($"[duelo] rodada {duelRound}, {hit} em {(float)Updater.SimTimeSinceLevelLoaded:F2}s");
            }
        }

        [HarmonyPatch(typeof(SlimeController), nameof(SlimeController.EnterAbility))]
        internal static class AbilityUsePatch
        {
            private static void Prefix(SlimeController __instance, int abilityIndex)
            {
                string name = __instance.abilities[abilityIndex] == null ? "?" : __instance.abilities[abilityIndex].name.Replace("(Clone)", "");
                if (Duel)
                {
                    if (__instance.playerNumber == 1) usedAt = Updater.SimulationTicks;
                    Vector3 place = Camera.main.WorldToViewportPoint((Vector2)__instance.body.position);
                    HarnessPlugin.Log.LogInfo($"[duelo] P{__instance.playerNumber} usa {name} em {__instance.body.position}, na tela {place.x:F3} e {place.y:F3}");
                }

                if (!uses.TryGetValue(name, out int[] byPlayer))
                {
                    uses[name] = byPlayer = new int[9];
                }

                byPlayer[Mathf.Clamp(__instance.playerNumber, 0, 8)]++;
            }
        }
    }
}
