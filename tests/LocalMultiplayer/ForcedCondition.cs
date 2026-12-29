using System.Reflection;
using HarmonyLib;

namespace BoplLocalMultiplayer
{
    // Escolhe a condição de mapa de cada rodada no lugar do sorteio do mod, que aqui só se conhece pelo nome. Uma partida nova começa a
    // lista de novo.
    internal static class ForcedCondition
    {
        private static int rounds;

        public static void Install(Harmony harmony)
        {
            MethodInfo draw = AccessTools.Method("BoplMorePlayers.Maps.MapConditions:Draw");
            if (draw == null || TestSettings.Conditions.Length > 0 && TestSettings.Conditions[0] < 0)
            {
                return;
            }

            harmony.Patch(draw, postfix: new HarmonyMethod(typeof(ForcedCondition), nameof(Choose)));
            harmony.Patch(AccessTools.Method(typeof(GameSession), nameof(GameSession.Init)), postfix: new HarmonyMethod(typeof(ForcedCondition), nameof(Restart)));
        }

        private static void Choose(ref int __result)
        {
            int[] wanted = TestSettings.Conditions;
            HarnessPlugin.Log.LogInfo($"[condição] o mod sorteou {__result} com a semente {SteamManager.startParameters.seed}.");
            __result = wanted.Length == 0 ? 0 : wanted[rounds++ % wanted.Length];
        }

        private static void Restart() => rounds = 0;
    }
}
