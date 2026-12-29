using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace BoplMorePlayers.Updates
{
    // Vê no GitHub se saiu uma versão nova do mod. Se saiu, avisa no menu (UpdateButton); só baixa e troca o arquivo quando a
    // pessoa clica.
    //
    // De propósito, não usa nenhuma classe do jogo: se uma atualização dele quebrar o mod, é por aqui que o conserto chega.
    internal static class ModUpdate
    {
        private enum Step
        {
            UpToDate,
            Available,
            Downloading,
            Installed,
            Failed
        }

        private const string MenuScene = "MainMenu";
        private const int CheckTimeout = 15;
        private const int DownloadTimeout = 120;

        // O endereço do repositório no GitHub (RepositoryUrl, no BoplMorePlayers.csproj). Vazio: não há onde procurar.
        private static string repository = typeof(ModUpdate).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "RepositoryUrl")?.Value ?? "";

        private static MonoBehaviour plugin;
        private static string dllPath;
        private static bool isChecking;
        private static Step step;
        private static Release latest;

        private static bool IsBusy => step == Step.Downloading || step == Step.Installed;

        public static void Start(MonoBehaviour owner, string path, bool checkForUpdates)
        {
            if (checkForUpdates)
            {
                plugin = owner;
                dllPath = path;
                ModFile.DeleteLeftovers(path);
            }
            SceneManager.sceneLoaded += (scene, _) =>
            {
                if (scene.name == MenuScene)
                {
                    UpdateButton.ShowHistory();
                    if (!checkForUpdates) return;
                    ShowStep();
                    Look();
                }
            };
        }

        // Ao abrir o menu e quando uma sala recusa a pessoa por estar em outra versão (Plugin.LookForUpdates).
        public static void Look()
        {
            if (plugin != null && repository.Length > 0 && !isChecking && !IsBusy)
            {
                plugin.StartCoroutine(Check());
            }
        }

        // O clique faz o que o botão está dizendo no momento.
        public static void OnClick()
        {
            switch (step)
            {
                case Step.Available:
                    SetStep(Step.Downloading);
                    plugin.StartCoroutine(Install());
                    break;
                case Step.Installed:
                    Application.Quit();
                    break;
                case Step.Failed:
                    Application.OpenURL($"{repository}/releases/latest/download/BoplMorePlayers.zip");
                    break;
            }
        }

        private static IEnumerator Check()
        {
            byte[] answer = null;
            isChecking = true;
            yield return Download("releases/latest/download/versao.txt", CheckTimeout, data => answer = data);
            isChecking = false;
            if (answer == null || IsBusy)
            {
                yield break;
            }

            Release release = Release.Parse(Encoding.UTF8.GetString(answer));
            if (release == null)
            {
                Plugin.Log.LogWarning("O versao.txt do GitHub não descreve uma versão do mod.");
            }
            else if (!release.IsNewerThan(Plugin.Version))
            {
                Plugin.Log.LogInfo($"O mod está na versão mais nova ({Plugin.Version}).");
            }
            else
            {
                Plugin.Log.LogInfo($"Saiu a versão {release.Version} do mod; esta é a {Plugin.Version}.");
                latest = release;
                SetStep(Step.Available);
            }
        }

        private static IEnumerator Install()
        {
            byte[] dll = null;
            yield return Download($"releases/download/v{latest.Version}/BoplMorePlayers.dll", DownloadTimeout, data => dll = data);
            SetStep(dll != null && TryReplace(dll) ? Step.Installed : Step.Failed);
        }

        private static bool TryReplace(byte[] dll)
        {
            if (!latest.Matches(dll))
            {
                Plugin.Log.LogError($"O arquivo baixado da versão {latest.Version} não confere com o publicado; nada mudou.");
                return false;
            }

            try
            {
                ModFile.Replace(dllPath, dll);
                Plugin.Log.LogInfo($"Versão {latest.Version} instalada; vale quando o jogo abrir de novo.");
                return true;
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError($"Não consegui trocar o arquivo do mod: {exception}");
                return false;
            }
        }

        private static IEnumerator Download(string path, int timeout, Action<byte[]> onSuccess)
        {
            using (UnityWebRequest request = UnityWebRequest.Get($"{repository}/{path}"))
            {
                request.timeout = timeout;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    onSuccess(request.downloadHandler.data);
                }
                else
                {
                    Plugin.Log.LogWarning($"Não consegui baixar {path} do GitHub: {request.error}.");
                }
            }
        }

        private static void SetStep(Step next)
        {
            step = next;
            ShowStep();
        }

        // Fora do menu não há o que mostrar; na volta, o botão aparece no passo em que estiver.
        private static void ShowStep()
        {
            if (step == Step.UpToDate || SceneManager.GetActiveScene().name != MenuScene)
            {
                return;
            }

            switch (step)
            {
                case Step.Available:
                    UpdateButton.Show("ATUALIZAR", $"Saiu a versão {latest.Version} do mod\n{latest.News}");
                    break;
                case Step.Downloading:
                    UpdateButton.Show("BAIXANDO...", $"Versão {latest.Version}");
                    break;
                case Step.Installed:
                    UpdateButton.Show("FECHAR O JOGO", $"Versão {latest.Version} instalada!\nAbra o jogo de novo para usar");
                    break;
                case Step.Failed:
                    UpdateButton.Show("BAIXAR O ZIP", "Não deu para atualizar daqui.\nBaixe o ZIP, feche o jogo e abra o Instalar");
                    break;
            }
        }
    }
}
