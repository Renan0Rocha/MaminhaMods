using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BoplMorePlayers.Maps;
using HarmonyLib;
using UnityEngine;

namespace BoplMorePlayers.Patches
{
    // Uma vaga a mais no sorteio das fases para cada mapa de lava, e a vez da lava nesta partida. Só o PC do dono da sala sorteia, mas os
    // dois existem em todos: cada um marca as fases que já saíram, e outra pessoa pode assumir a sala no meio.
    [HarmonyPatch(typeof(GameSession), nameof(GameSession.Init))]
    internal static class LevelDrawPatch
    {
        private static void Postfix()
        {
            GameSession.playedLevelsBag = new bool[LavaLevel.Count];
            LavaLevel.Turn = new LavaTurn(UnityEngine.Random.Range, LavaLevel.First, LavaLayout.Maps.Length);
        }
    }

    // Na vez da lava, ela entra no lugar da fase que o jogo acabou de sortear, que continua na sacola para outra rodada.
    [HarmonyPatch(typeof(GameSession), nameof(GameSession.RandomBagLevel))]
    internal static class LavaTurnPatch
    {
        private static void Postfix(ref int __result)
        {
            if (LavaLevel.Turn.IsNext(GameSession.playedLevelsBag))
            {
                GameSession.currentLevel = (byte)LavaLevel.Turn.Level;
                __result = LavaLevel.Turn.Level;
                LavaLook.PrepareRocks(LavaLayout.Maps[__result - LavaLevel.First]);
            }

            LavaLevel.Turn.Came(__result, GameSession.playedLevelsBag);
        }
    }

    // Os convidados recebem a fase já sorteada. Marcam a lava também, porque um deles pode assumir a sala.
    [HarmonyPatch(typeof(GameSession), nameof(GameSession.SetCurrentLevel))]
    internal static class LavaCamePatch
    {
        private static void Postfix(byte nextLevel)
        {
            LavaLevel.Turn?.Came(nextLevel, GameSession.playedLevelsBag);
            if (LavaLevel.IsLava(nextLevel))
            {
                LavaLook.PrepareRocks(LavaLayout.Maps[nextLevel - LavaLevel.First]);
            }
        }
    }

    // A fase do mod não tem cena própria: LoadNextLevelScene passa a perguntar ao mod qual abrir.
    [HarmonyPatch(typeof(GameSessionHandler), nameof(GameSessionHandler.LoadNextLevelScene))]
    internal static class LevelScenePatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo currentLevel = AccessTools.Method(typeof(GameSession), nameof(GameSession.CurrentLevel));
            List<CodeInstruction> codes = instructions.ToList();

            int replaced = 0;
            foreach (CodeInstruction code in codes.Where(code => code.Calls(currentLevel)))
            {
                code.operand = AccessTools.Method(typeof(LavaLevel), nameof(LavaLevel.SceneLevel));
                replaced++;
            }

            PatchGuard.ExpectOnce(replaced, "CurrentLevel() em GameSessionHandler.LoadNextLevelScene");
            return codes;
        }
    }

    // Antes de a partida ler onde ficam as plataformas e tirá-las de cena para a animação de entrada.
    [HarmonyPatch(typeof(GameSessionHandler), nameof(GameSessionHandler.Awake))]
    internal static class BuildLavaLevelPatch
    {
        private static void Prefix(GameSessionHandler __instance)
        {
            if (!LavaLevel.Open())
            {
                return;
            }

            try
            {
                LavaLevel.Build(__instance);
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError($"O mapa de lava não pôde ser montado: {exception}");
                return;
            }

            // À parte: um erro aqui não muda o jogo, só deixa o mapa feio ou com o som da água.
            Try("a aparência", () => LavaLook.Apply(__instance));
            Try("os sons", LavaSounds.Prepare);
        }

        private static void Try(string what, Action step)
        {
            try
            {
                step();
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError($"O mapa de lava ficou sem {what}: {exception}");
            }
        }
    }

    // O respingo de quem cai troca de cor e de som ao nascer, antes de aparecer na tela. Só ele tem SpawnWaterRing.
    [HarmonyPatch(typeof(PlayAnimation), nameof(PlayAnimation.Awake))]
    internal static class LavaSplashPatch
    {
        private static void Postfix(PlayAnimation __instance)
        {
            if (LavaLevel.IsOpen && __instance.TryGetComponent(out SpawnWaterRing _))
            {
                LavaSplash.Show(__instance.GetComponent<SpriteRenderer>());
            }
        }
    }

    // E o círculo que se abre em volta dele também.
    [HarmonyPatch(typeof(AnimateWaveRing), nameof(AnimateWaveRing.Awake))]
    internal static class LavaRingPatch
    {
        private static void Postfix(AnimateWaveRing __instance)
        {
            if (LavaLevel.IsOpen)
            {
                __instance.GetComponent<SpriteRenderer>().color = LavaSplash.Ring;
            }
        }
    }
}
