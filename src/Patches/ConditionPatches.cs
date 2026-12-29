using System;
using BoplFixedMath;
using BoplMorePlayers.Maps;
using HarmonyLib;

namespace BoplMorePlayers.Patches
{
    // Depois que o mod decidiu se a fase é de lava (BuildLavaLevelPatch, antes do Awake) e o jogo achou as plataformas.
    [HarmonyPatch(typeof(GameSessionHandler), nameof(GameSessionHandler.Awake))]
    internal static class ConditionStartPatch
    {
        private static void Postfix(GameSessionHandler __instance)
        {
            MapConditions.Open(__instance);
            try
            {
                MapConditions.Show(__instance);
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError($"A condição da rodada ficou sem aparência: {exception}");
            }
        }
    }

    // A gravidade de cada pessoa é dela, e também vale para quem nasce ou renasce no meio da rodada.
    [HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.AddGravityFactor))]
    internal static class GravityPatch
    {
        private static void Prefix(PlayerPhysics __instance, out Fix __state)
        {
            __state = __instance.gravity_accel;
            if (LowGravity.On)
            {
                __instance.gravity_accel = __state * LowGravity.Share;
            }
        }

        private static void Postfix(PlayerPhysics __instance, Fix __state) => __instance.gravity_accel = __state;
    }
}
