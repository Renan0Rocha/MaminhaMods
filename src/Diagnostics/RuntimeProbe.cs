using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BoplMorePlayers.Diagnostics
{
    // Registra valores que ficam serializados em cenas e assets e, por isso, não aparecem no
    // código decompilado (ANALISE.md, seção 9). Somente leitura: não altera nada no jogo.
    internal static class RuntimeProbe
    {
        public static void OnSceneLoaded(Scene scene)
        {
            // Preenchido por printText.Awake quando o menu principal carrega.
            if (!string.IsNullOrEmpty(Constants.version))
            {
                LogOnce.Info("probe:version", $"Constants.version = '{Constants.version}'");
            }

            if (SteamManager.instance != null)
            {
                LogOnce.Info("probe:steamManager",
                    $"SteamManager: checkForDesyncs = {SteamManager.instance.checkForDesyncs}, " +
                    $"startFrameBuffer = {SteamManager.instance.startFrameBuffer}");
            }

            // CharacterSelectHandler_online.CheckForMods() procura este GameObject para detectar mods.
            LogOnce.Info($"probe:managerVisible:{scene.name}",
                $"[{scene.name}] GameObject 'BepInEx_Manager' visível para o jogo: {GameObject.Find("BepInEx_Manager") != null}");

            // FindObjectsOfTypeAll também encontra objetos inativos e assets carregados.
            foreach (TeamColors teamColors in Resources.FindObjectsOfTypeAll<TeamColors>())
            {
                LogOnce.Info($"probe:TeamColors:{teamColors.name}", $"TeamColors '{teamColors.name}': {teamColors.Length} times");
            }

            foreach (PlayerColors playerColors in Resources.FindObjectsOfTypeAll<PlayerColors>())
            {
                LogOnce.Info($"probe:PlayerColors:{playerColors.name}", $"PlayerColors '{playerColors.name}': {playerColors.Length} cores");
            }

            foreach (CharacterSelectHandler_online handler in Resources.FindObjectsOfTypeAll<CharacterSelectHandler_online>())
            {
                LogOnce.Info($"probe:CSHandlerOnline:{Location(handler)}",
                    $"CharacterSelectHandler_online [{Location(handler)}]: " +
                    $"networkPlayerBoxes = {handler.networkPlayerBoxes?.Length}, loadingCircles = {handler.loadingCircles?.Length}");
            }

            foreach (SteamFrame frame in Resources.FindObjectsOfTypeAll<SteamFrame>())
            {
                LogOnce.Info($"probe:SteamFrame:{Location(frame)}",
                    $"SteamFrame [{Location(frame)}]: squares = {frame.squares?.Count}, " +
                    $"lookingForPlayersCircles = {frame.lookingForPlayersCircles?.Length}");
            }

            foreach (CharacterStatsList stats in Resources.FindObjectsOfTypeAll<CharacterStatsList>())
            {
                LogOnce.Info($"probe:CharacterStatsList:{Location(stats)}",
                    $"CharacterStatsList [{Location(stats)}]: winnersOfDraw = {stats.winnersOfDraw?.Length}, " +
                    $"teams2v2WinnersRef = {stats.teams2v2WinnersRef?.Length}, teams3v1WinnersRef = {stats.teams3v1WinnersRef?.Length}");
            }

            foreach (GameSessionHandler session in Resources.FindObjectsOfTypeAll<GameSessionHandler>())
            {
                if (session.teamSpawns == null)
                {
                    continue;
                }

                string spawns = string.Join(", ", session.teamSpawns.Select(spawn => ((Vector2)spawn).ToString("F2")));
                LogOnce.Info($"probe:teamSpawns:{Location(session)}",
                    $"GameSessionHandler [{Location(session)}]: {session.teamSpawns.Length} teamSpawns = {spawns}");
            }
        }

        private static string Location(Component component)
        {
            string sceneName = component.gameObject.scene.name;
            return string.IsNullOrEmpty(sceneName) ? $"asset:{component.name}" : $"{sceneName}/{component.name}";
        }
    }
}
