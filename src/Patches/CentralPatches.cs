using BoplMorePlayers.Central;
using HarmonyLib;

namespace BoplMorePlayers.Patches
{
    [HarmonyPatch(typeof(Host), nameof(Host.Update))]
    internal static class CentralUpdatePatch
    {
        private static bool Prefix() => CentralMode.BeforeUpdate();
    }

    // No modo central, quem manda os comandos pela rede é CentralRound; Host.Update continua chamando estes dois.
    [HarmonyPatch]
    internal static class CentralSilencePatch
    {
        [HarmonyPatch(typeof(Host), nameof(Host.BroadcastInputPacket)), HarmonyPrefix]
        private static bool Broadcast() => !CentralMode.IsActive;

        [HarmonyPatch(typeof(Host), nameof(Host.RebroadcastLastInputPacket)), HarmonyPrefix]
        private static bool Rebroadcast() => !CentralMode.IsActive;
    }

    // Um convidado pediu a próxima rodada, e a tela do dono da sala ainda não chegou ao placar. No original isso quase não
    // acontece, porque todos andam juntos; aqui, ele pularia o fim da rodada. O convidado pode pedir de novo.
    [HarmonyPatch(typeof(CharacterStatsList), nameof(CharacterStatsList.OnNextLevelWasSuggested))]
    internal static class EarlySuggestionPatch
    {
        private static bool Prefix() => !CentralMode.IsRoundUnfinished;
    }
}
