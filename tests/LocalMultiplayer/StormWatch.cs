using BoplFixedMath;
using HarmonyLib;
using UnityEngine;

namespace BoplLocalMultiplayer
{
    // -Tempestade baixa a faixa para todos. -Camper suspende P1 no teste online ou um robô em jogar.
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
            if (ticks == 570 && TestSettings.RecordStorm && TestSettings.Index == 0 &&
                TestSettings.Screenshots && TestSettings.IsMuted)
                SoundRecorder.Begin("raios", 12f);
            if (TestSettings.Camper)
            {
                foreach (var slime in __instance.slimeControllers)
                {
                    if (slime == null || slime.IsDestroyed) continue;
                    bool local = TestSettings.Mode == "jogar";
                    if (local ? !HandMatch.IsRobot(PlayerHandler.Get().GetPlayer(slime.playerNumber)) : slime.playerNumber != 1) continue;
                    var col = slime.GetActivePlayerCollision();
                    if (col == null) continue;
                    if (col.physics.IsGrounded()) col.physics.UnGround(false, false);
                    col.body.position = new Vec2(local ? Fix.Zero : (Fix)(-14L), (Fix)30L);
                    col.body.externalVelocity = Vec2.zero;
                    break;
                }
            }
            if (ticks == 739 || ticks == 859 || ticks == 901 || ticks == 914 ||
                ticks == 1110 || ticks == 1175 || ticks == 1200)
                HarnessPlugin.Screenshot("raio" + ticks);
        }
    }
}
