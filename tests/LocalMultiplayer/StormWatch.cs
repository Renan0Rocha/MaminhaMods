using BoplFixedMath;
using HarmonyLib;
using UnityEngine;

namespace BoplLocalMultiplayer
{
    // -Tempestade baixa a faixa para todos. -Camper mantém só P1 acima do limite normal.
    [HarmonyPatch(typeof(GameSessionHandler), nameof(GameSessionHandler.UpdateSim))]
    internal static class StormWatch
    {
        private static Component current;
        private static int ticks;

        private static void Prefix(GameSessionHandler __instance)
        {
            if (!__instance.gameInProgress || GameTime.IsTimeStopped()) return;
            if (current == null || current.gameObject != __instance.gameObject)
            {
                current = __instance.GetComponent("Storm");
                if (current == null) return;
                ticks = 0;
                if (TestSettings.Storm) AccessTools.Field(current.GetType(), "limit").SetValue(current, SceneBounds.WaterHeight);
            }

            ++ticks;
            if (TestSettings.Camper)
            {
                foreach (var slime in __instance.slimeControllers)
                {
                    if (slime == null || slime.IsDestroyed || slime.playerNumber != 1) continue;
                    var col = slime.GetActivePlayerCollision();
                    if (col == null) continue;
                    if (col.physics.IsGrounded()) col.physics.UnGround(false, false);
                    col.body.position = new Vec2((Fix)(-14L), (Fix)30L);
                    col.body.externalVelocity = Vec2.zero;
                }
            }
            if (ticks == 859 || ticks == 901 || ticks == 1230)
                HarnessPlugin.Screenshot("raio" + ticks);
        }
    }
}
