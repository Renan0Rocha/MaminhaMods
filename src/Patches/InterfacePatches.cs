using System;
using BoplMorePlayers.Room;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BoplMorePlayers.Patches
{
    [HarmonyPatch(typeof(CharacterSelectHandler_online), nameof(CharacterSelectHandler_online.Start))]
    internal static class AddRemoteBoxesPatch
    {
        private static void Prefix(CharacterSelectHandler_online __instance)
        {
            RemoteBoxes.Add(__instance);
        }
    }

    [HarmonyPatch(typeof(CharacterSelectHandler_online), nameof(CharacterSelectHandler_online.Update))]
    internal static class ArrangeRemoteBoxesPatch
    {
        private static void Postfix(CharacterSelectHandler_online __instance)
        {
            RemoteBoxes.Arrange(__instance);
        }
    }

    [HarmonyPatch(typeof(SteamFrame), nameof(SteamFrame.Awake))]
    internal static class AvatarSquaresPatch
    {
        private static void Prefix(SteamFrame __instance)
        {
            // Os repetidos se destroem no Awake; só o primeiro vale.
            if (!SteamFrame.IsInitialized)
            {
                AvatarSquares.Add(__instance);
            }
        }
    }

    // Fila de personagens entre as rodadas (placar e troca de habilidades): o espaçamento original foi feito para 4 e,
    // com mais gente, a fila cobria os botões à esquerda.
    [HarmonyPatch(typeof(HandleAbilitySelectUI), nameof(HandleAbilitySelectUI.Init))]
    internal static class AbilityRowPatch
    {
        private const int VanillaPlayers = 4;

        // Sobra entre os círculos na fila original; encolher menos do que o espaçamento mantém tudo legível.
        private const float ScaleSlack = 1.2f;

        private static void Prefix(HandleAbilitySelectUI __instance, out float __state)
        {
            __state = __instance.Separation;
            __instance.Separation *= SpacingScale();
        }

        private static void Postfix(HandleAbilitySelectUI __instance, float __state)
        {
            __instance.Separation = __state;
            float scale = Mathf.Min(1f, ScaleSlack * SpacingScale());
            foreach (AbilitySelectCircle circle in __instance.Selectors)
            {
                circle.trans.localScale *= scale;
            }
        }

        // A fila parte da borda direita da tela, e um círculo ocupa cerca de um espaçamento. Com mais de 4, ela termina no
        // mesmo ponto em que a de 4 termina.
        private static float SpacingScale()
        {
            int playerCount = PlayerHandler.Get().NumberOfPlayers();
            return playerCount <= VanillaPlayers ? 1f : VanillaPlayers / (playerCount - 1 + ScaleSlack);
        }
    }

    // CharacterStatsList.OnEnable preenche winnersOfDraw[m] para cada vencedor de um empate, e o array só tem 4
    // imagens. Com 5+ vencedores, a exceção interromperia o método antes de ativar os botões de próxima rodada e
    // a partida travaria.
    [HarmonyPatch(typeof(CharacterStatsList), nameof(CharacterStatsList.OnEnable))]
    internal static class DrawWinnersSlotsPatch
    {
        private static void Prefix(CharacterStatsList __instance)
        {
            Image[] slots = __instance.winnersOfDraw;
            int playerCount = PlayerHandler.Get().NumberOfPlayers();
            if (slots == null || slots.Length == 0 || slots.Length >= playerCount)
            {
                return;
            }

            Image template = slots[slots.Length - 1];
            var expanded = new Image[playerCount];
            Array.Copy(slots, expanded, slots.Length);
            for (int i = slots.Length; i < playerCount; i++)
            {
                expanded[i] = UnityEngine.Object.Instantiate(template, template.transform.parent);
            }

            __instance.winnersOfDraw = expanded;
        }
    }
}
