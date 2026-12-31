using BoplMorePlayers.Maps;
using HarmonyLib;

namespace BoplMorePlayers.Patches
{
    [HarmonyPatch(typeof(GameSessionHandler), nameof(GameSessionHandler.SpawnPlayers))]
    internal static class StormStartPatch
    {
        internal static Storm Current;
        private static void Postfix(GameSessionHandler __instance)
        {
            Current = StormRules.FallsIn(__instance.levelType) ? __instance.gameObject.AddComponent<Storm>() : null;
        }
    }

    [HarmonyPatch(typeof(GameSessionHandler), nameof(GameSessionHandler.UpdateSim))]
    internal static class StormStepPatch
    {
        private static void Postfix(GameSessionHandler __instance)
        {
            Storm storm = StormStartPatch.Current;
            if (storm != null && storm.gameObject == __instance.gameObject && !GameTime.IsTimeStopped())
                storm.Step(__instance.gameInProgress);
        }
    }

    [HarmonyPatch(typeof(SlimeController), nameof(SlimeController.ReSpawn))]
    internal static class StormRevivePatch
    {
        private static void Postfix(SlimeController __instance)
        {
            if (StormStartPatch.Current != null) StormStartPatch.Current.ResetSlime(__instance);
        }
    }
}
