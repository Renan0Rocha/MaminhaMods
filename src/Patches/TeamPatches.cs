using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BoplMorePlayers.Room;
using BoplMorePlayers.Match;
using HarmonyLib;

namespace BoplMorePlayers.Patches
{
    // GameSessionHandler.SpawnPlayers conta os jogadores de cada time em um "new int[4]" e lê teamSpawns[4]: o 5º time
    // derrubava a rodada. O vetor passa a ter 8 posições e o ponto de cada jogador vem de SpawnPlan.
    [HarmonyPatch(typeof(GameSessionHandler), nameof(GameSessionHandler.SpawnPlayers))]
    internal static class SpawnPlayersPatch
    {
        private const int VanillaTeams = 4;

        private static void Prefix(GameSessionHandler __instance)
        {
            SpawnPlan.Prepare(__instance);
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> codes = instructions.ToList();
            int arrays = 0;
            int spawns = 0;
            for (int i = 1; i < codes.Count; i++)
            {
                if (codes[i].opcode == OpCodes.Newarr && (Type)codes[i].operand == typeof(int) && codes[i - 1].LoadsConstant(VanillaTeams))
                {
                    codes[i - 1].opcode = OpCodes.Ldc_I4;
                    codes[i - 1].operand = TeamPalette.TeamCount;
                    arrays++;
                }
                else if (IsPlayerInstantiation(codes[i]))
                {
                    // InstantiateFixed(PlayerPrefab, pos): pos está no topo da pilha.
                    codes.Insert(i, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SpawnPlan), nameof(SpawnPlan.Next))));
                    i++;
                    spawns++;
                }
            }

            PatchGuard.ExpectOnce(arrays, "new int[4] em GameSessionHandler.SpawnPlayers");
            PatchGuard.ExpectOnce(spawns, "InstantiateFixed(PlayerPrefab, pos) em GameSessionHandler.SpawnPlayers");
            return codes;
        }

        private static bool IsPlayerInstantiation(CodeInstruction code)
        {
            return code.opcode == OpCodes.Call
                   && code.operand is MethodInfo method
                   && method.DeclaringType == typeof(FixTransform)
                   && method.Name == nameof(FixTransform.InstantiateFixed)
                   && method.IsGenericMethod
                   && method.GetGenericArguments()[0] == typeof(SlimeController)
                   && method.GetParameters().Length == 2;
        }
    }

    // SteamManager.JoinLobby chama SetTeamColor(MemberCount - 1). Com alguém sem o mod na sala, o número pode passar do
    // último time e TeamSelector.Update lançaria IndexOutOfRange a cada frame.
    [HarmonyPatch(typeof(TeamSelector), nameof(TeamSelector.Select))]
    internal static class TeamSelectorRangePatch
    {
        private static void Prefix(TeamSelector __instance, ref int index)
        {
            int teamCount = __instance.teams.Length;
            if (teamCount > 0 && index >= teamCount)
            {
                index %= teamCount;
            }
        }
    }

    [HarmonyPatch(typeof(CharacterSelectHandler_online), nameof(CharacterSelectHandler_online.Start))]
    internal static class InitialTeamPatch
    {
        private static void Postfix(CharacterSelectHandler_online __instance)
        {
            InitialTeam.OnRoomOpened(__instance);
        }
    }

    [HarmonyPatch(typeof(CharacterSelectHandler_online), nameof(CharacterSelectHandler_online.Update))]
    internal static class ArrivalTeamPatch
    {
        private static void Postfix(CharacterSelectHandler_online __instance)
        {
            InitialTeam.Update(__instance);
        }
    }

    [HarmonyPatch(typeof(TeamSelector), nameof(TeamSelector.Move))]
    internal static class ChosenTeamPatch
    {
        private static void Prefix()
        {
            InitialTeam.OnChosen();
        }
    }

    [HarmonyPatch(typeof(CSBox_online), nameof(CSBox_online.Init))]
    internal static class RemoteTeamGuessPatch
    {
        private static void Postfix(SteamConnection targetPlayer)
        {
            InitialTeam.GuessFor(targetPlayer);
        }
    }
}
