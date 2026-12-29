using BoplMorePlayers.Maps;
using BoplMorePlayers.Match;
using HarmonyLib;

namespace BoplMorePlayers.Patches
{
    // O formato de replay do jogo só guarda 4 jogadores (NetworkTools.SerializeReplay_compressed), e a partida online do mod
    // não monta o cabeçalho dele. Com a gravação vazia, SaveReplay não cria o arquivo.
    // Desligar Host.recordReplay também evitaria o arquivo, mas é ele que faz a partida local sortear uma seed nova
    // (Updater.TickSimulation): sem isso, os sorteios saíam na mesma ordem toda vez que o jogo era aberto.
    [HarmonyPatch(typeof(Host), nameof(Host.SaveReplay))]
    internal static class SaveReplayPatch
    {
        private const int VanillaPlayers = 4;

        private static void Prefix(Host __instance)
        {
            bool isModMatch = GameLobby.isOnlineGame && OnlineMatch.Setup != null;

            // Uma fase do mod também não cabe: o replay abre pelo número da cena, e ela não tem uma. Nem uma condição de mapa.
            if (isModMatch || PlayerHandler.Get().NumberOfPlayers() > VanillaPlayers || LavaLevel.IsOpen || MapConditions.Now != MapCondition.None)
            {
                __instance.inputRecording.Clear();
            }
        }
    }
}
