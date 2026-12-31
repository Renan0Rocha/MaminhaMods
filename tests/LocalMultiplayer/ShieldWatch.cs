using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;

namespace BoplLocalMultiplayer
{
    // O Escudão, visto de fora: cada cópia escreve de que ele defendeu cada jogador, e quando ("P3 de Arrow em 12.4 s"). Se foi igual em
    // todas, as linhas se juntam em uma só no resumo de rodar.ps1.
    internal static class ShieldWatch
    {
        // Um laser bate a cada passo: só conta de novo depois deste tempo sem bater.
        private const float SameHit = 0.5f;

        private static readonly List<string> blocks = new List<string>();
        private static readonly Dictionary<string, float> last = new Dictionary<string, float>();

        public static void Install(Harmony harmony)
        {
            harmony.PatchAll(typeof(RoundStartPatch));
            harmony.PatchAll(typeof(BlockPatch));
        }

        public static void LogRound(int round)
        {
            if (blocks.Count > 0)
            {
                HarnessPlugin.Log.LogInfo($"[rodada {round}] escudo: {string.Join("; ", blocks)}");
            }
        }

        [HarmonyPatch(typeof(GameSessionHandler), nameof(GameSessionHandler.SpawnPlayers))]
        private static class RoundStartPatch
        {
            private static void Postfix()
            {
                blocks.Clear();
                last.Clear();
            }
        }

        // Só o escudo pula o código do jogo que mata.
        [HarmonyPatch(typeof(PlayerCollision), nameof(PlayerCollision.KillPlayerOnCollision))]
        private static class BlockPatch
        {
            private static void Postfix(PlayerCollision __instance, CollisionInformation collision, bool __runOriginal)
            {
                if (__runOriginal || collision.colliderPP.fixTrans == null)
                {
                    return;
                }

                float now = (float)Updater.SimTimeSinceLevelLoaded;
                string hit = $"P{__instance.GetPlayerId()} de {collision.colliderPP.fixTrans.name.Replace("(Clone)", "")}";
                if (!last.TryGetValue(hit, out float before) || now - before > SameHit)
                {
                    blocks.Add(string.Format(CultureInfo.InvariantCulture, "{0} em {1:F1} s", hit, now));
                }

                last[hit] = now;
            }
        }
    }
}
