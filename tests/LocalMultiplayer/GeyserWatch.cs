using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace BoplLocalMultiplayer
{
    // O gêiser do mapa de lava, visto de fora: ele é do mod, e aqui só se conhece o nome do objeto. Cada cópia escreve quando e
    // onde ele saiu e quem queimou, com os segundos desde o aviso ("P3+1.25"). O aviso só é visto no passo seguinte ao que começou:
    // quem está em cima quando o jato sai morre em 0.98. Se foi igual em todas, as linhas se juntam em uma só no resumo de rodar.ps1.
    internal static class GeyserWatch
    {
        // Metade da largura do jato e mais um jogador crescido.
        private const float JetReach = 6f;

        private static readonly List<string> jets = new List<string>();
        private static FixTransform geyser;
        private static bool wasOut;
        private static float outSince;

        // Onde ele avisa ou sai agora. Enquanto espera a vez, fica guardado bem abaixo da lava.
        public static float? X =>
            geyser != null && !geyser.IsDestroyed && (float)geyser.position.y > -50f ? (float)geyser.position.x : (float?)null;

        // Ninguém matou, não foi queda nem esmagamento, e o jogador estava no jato. O lugar conta porque dois raios que se cruzam também
        // matam em nome de ninguém.
        public static bool Burned(Player player, int idOfKiller, CauseOfDeath cause) =>
            idOfKiller == Constants.ENVIRONMENTAL_PLAYER_ID && cause == CauseOfDeath.Other &&
            X.HasValue && Mathf.Abs((float)player.Position.x - X.Value) < JetReach;

        public static void Install(Harmony harmony)
        {
            harmony.PatchAll(typeof(RoundStartPatch));
            harmony.PatchAll(typeof(JetPatch));
            harmony.PatchAll(typeof(BurnPatch));
        }

        public static void LogRound(int round)
        {
            if (jets.Count > 0)
            {
                HarnessPlugin.Log.LogInfo($"[rodada {round}] gêiser: {string.Join("; ", jets)}");
            }
        }

        [HarmonyPatch(typeof(GameSessionHandler), nameof(GameSessionHandler.SpawnPlayers))]
        private static class RoundStartPatch
        {
            private static void Postfix()
            {
                jets.Clear();
                wasOut = false;
                GameObject node = GameObject.Find("gêiser");
                geyser = node == null ? null : node.GetComponent<FixTransform>();
            }
        }

        [HarmonyPatch(typeof(GameSessionHandler), nameof(GameSessionHandler.UpdateSim))]
        private static class JetPatch
        {
            private static void Postfix()
            {
                float? x = X;
                if (x.HasValue && !wasOut)
                {
                    outSince = (float)Updater.SimTimeSinceLevelLoaded;
                    jets.Add(string.Format(CultureInfo.InvariantCulture, "{0:F1} s em {1:F0}", outSince, x.Value));
                }

                wasOut = x.HasValue;
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.Kill))]
        private static class BurnPatch
        {
            private static void Prefix(Player __instance, int idOfKiller, CauseOfDeath causeOfDeath)
            {
                if (jets.Count > 0 && Burned(__instance, idOfKiller, causeOfDeath))
                {
                    float after = (float)Updater.SimTimeSinceLevelLoaded - outSince;
                    jets[jets.Count - 1] += string.Format(CultureInfo.InvariantCulture, " P{0}+{1:F2}", __instance.Id, after);
                }
            }
        }
    }
}
