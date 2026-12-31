using System.Collections.Generic;
using BoplFixedMath;
using HarmonyLib;
using UnityEngine;

namespace BoplLocalMultiplayer
{
    // -Tempestade baixa a faixa para todos. -Camper suspende P1 no teste online ou um robô em jogar.
    [HarmonyPatch(typeof(GameSessionHandler), nameof(GameSessionHandler.UpdateSim))]
    internal static class StormWatch
    {
        // A nuvem desce, a carga se junta, a mira trava e o raio cai: primeiro o fraco, depois o que mata.
        private static readonly HashSet<int> Photos = new HashSet<int>
        {
            668, 680, 739, 795, 830, 859, 901, 905, 909, 914, 925, 1040, 1110, 1175, 1200, 1204, 1212, 1222,
        };

        private static GameSessionHandler current;
        private static int ticks;
        private static int rounds;

        private static void Prefix(GameSessionHandler __instance)
        {
            if (!__instance.gameInProgress || GameTime.IsTimeStopped()) return;
            if (current != __instance)
            {
                current = __instance;
                ticks = 0;
                rounds++;
                Component storm = __instance.GetComponent("Storm");
                if (TestSettings.Camper || TestSettings.Storm)
                    HarnessPlugin.Log.LogInfo($"[raio] rodada {rounds}, fase de {__instance.levelType}: {(storm == null ? "sem" : "com")} tempestade");
                if (TestSettings.Storm && storm != null) AccessTools.Field(storm.GetType(), "limit").SetValue(storm, SceneBounds.WaterHeight);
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
            if (Photos.Contains(ticks)) HarnessPlugin.Screenshot($"raio{rounds}-{ticks}");
        }
    }
}
