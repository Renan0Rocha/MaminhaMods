using BoplMorePlayers.Room;
using HarmonyLib;

namespace BoplMorePlayers.Patches
{
    [HarmonyPatch(typeof(CharacterSelectHandler), nameof(CharacterSelectHandler.Start))]
    internal static class AddLocalBoxesPatch
    {
        private static void Prefix(CharacterSelectHandler __instance)
        {
            LocalBoxes.Add(__instance);
        }
    }

    [HarmonyPatch(typeof(CharacterSelectHandler), nameof(CharacterSelectHandler.Update))]
    internal static class ArrangeLocalBoxesPatch
    {
        private static void Postfix(CharacterSelectHandler __instance)
        {
            LocalBoxes.Arrange(__instance);
        }
    }
}
