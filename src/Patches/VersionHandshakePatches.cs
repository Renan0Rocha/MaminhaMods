using BoplMorePlayers.Network;
using BoplMorePlayers.Updates;
using HarmonyLib;
using Steamworks;
using Steamworks.Data;
using TMPro;
using UnityEngine;

namespace BoplMorePlayers.Patches
{
    // Só quem tem exatamente a mesma versão do mod fica no mesmo lobby: qualquer diferença no que entra na simulação
    // (por exemplo, onde cada um nasce) dessincronizaria a partida. O jogo já grava Constants.version no lobby ao
    // criá-lo, compara com ela ao entrar (SteamManager.JoinLobby), mostra as duas no menu quando não batem e filtra o
    // matchmaking por ela; basta acrescentar o mod a Constants.version.
    internal static class VersionTag
    {
        public static readonly string Suffix = BuildSuffix();

        private static string BuildSuffix()
        {
            string suffix = $" + {Plugin.Name} {Plugin.Version}";
#if DEBUG
            // Builds de desenvolvimento só se aceitam se forem o mesmo DLL: o MVID muda a cada compilação diferente.
            suffix += "-" + typeof(VersionTag).Assembly.ManifestModule.ModuleVersionId.ToString("N").Substring(0, 8);
#endif
            return suffix;
        }

        public static bool IsTagged(string version) => version != null && version.EndsWith(Suffix);
    }

    [HarmonyPatch(typeof(printText), nameof(printText.Awake))]
    internal static class PrintTextAwakePatch
    {
        // printText.Awake reatribui Constants.version com o texto do rótulo sempre que o menu carrega.
        private static void Postfix(printText __instance)
        {
            if (string.IsNullOrEmpty(Constants.version) || VersionTag.IsTagged(Constants.version))
            {
                return;
            }

            Constants.version += VersionTag.Suffix;

            // No canto do menu, cada jogador confere se instalou o mod e se a versão é a mesma dos outros. No rótulo
            // original só cabe "2.5.1"; alinhado à direita e sem quebra de linha, o texto cresce para dentro da tela.
            var label = __instance.GetComponent<TextMeshProUGUI>();
            label.enableWordWrapping = false;
            label.margin = Vector4.zero;
            label.horizontalAlignment = HorizontalAlignmentOptions.Right;
            label.text = Constants.version;
            Plugin.Log.LogInfo($"Versão anunciada no lobby: '{Constants.version}'");

            // O lobby próprio é criado de forma assíncrona na inicialização; se ele gravou a versão
            // antes desta marca existir, corrige o dado.
            SteamManager steamManager = SteamManager.instance;
            if (steamManager == null || !SteamClient.IsValid || !steamManager.currentLobby.Id.IsValid)
            {
                return;
            }

            Lobby lobby = steamManager.currentLobby;
            if (lobby.IsOwnedBy(SteamClient.SteamId) && lobby.GetData("version") != Constants.version)
            {
                lobby.SetData("version", Constants.version);
            }
        }
    }

    [HarmonyPatch(typeof(SteamManager), nameof(SteamManager.OnLobbyEnteredCallback))]
    internal static class LeaveIncompatibleLobbyPatch
    {
        // Quando as versões não batem, SteamManager.JoinLobby mostra o erro mas continua membro do lobby
        // Steam: vira um jogador fantasma que nunca fica pronto e impede o dono de iniciar a partida.
        private static void Postfix(Lobby lobby)
        {
            if (!SteamClient.IsValid || string.IsNullOrEmpty(Constants.version) || lobby.IsOwnedBy(SteamClient.SteamId))
            {
                return;
            }

            string lobbyVersion = lobby.GetData("version");
            if (lobbyVersion == Constants.version)
            {
                return;
            }

            Plugin.Log.LogWarning($"Saindo do lobby {lobby.Id}: versão '{lobbyVersion}' é incompatível com '{Constants.version}'.");
            lobby.Leave();
            ModUpdate.Look();
        }
    }
}
