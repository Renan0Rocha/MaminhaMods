using System.Collections;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace BoplLocalMultiplayer
{
    // Faz o que a pessoa faz quando sai uma versão nova: espera o aviso no menu e clica nele até o jogo fechar. O rodar.ps1 abre
    // a mesma cópia de novo, e aí o aviso não pode mais aparecer.
    internal sealed class UpdateTour : MonoBehaviour
    {
        private const string NoticeName = "BoplMorePlayers.Update";
        private const float MaxWait = 20f;

        // Antes de o menu abrir: procura as versões no endereço do teste, que pode ser uma pasta (file:///). Sem endereço, vale o
        // que está gravado na DLL do mod: é assim que se confere uma versão já publicada.
        public static void UseTestAddress()
        {
            if (TestSettings.UpdateAddress.Length == 0)
            {
                return;
            }

            AccessTools.Field(AccessTools.TypeByName("BoplMorePlayers.Updates.ModUpdate"), "repository")
                .SetValue(null, TestSettings.UpdateAddress == "previa" ? "" : TestSettings.UpdateAddress);
        }

        private void Update()
        {
            WindowPlacement.Update();
        }

        private IEnumerator Start()
        {
            HarnessPlugin.AddMissingDevices();
            if (TestSettings.UpdateAddress == "previa")
            {
                while (GameObject.Find("MaminhaMods.History") == null) yield return null;
                yield return new WaitForSecondsRealtime(2f);
                var history = (RectTransform)GameObject.Find("MaminhaMods.History").transform;
                yield return LocalMatch.Photo("menu-mod");
                AccessTools.Method(AccessTools.TypeByName("BoplMorePlayers.Updates.UpdateButton"), "Show")
                    .Invoke(null, new object[] { "ATUALIZAR", "Saiu uma versão nova do mod\nO segundo raio já mata. A nuvem vermelha com caveira avisa quando há perigo." });
                yield return LocalMatch.Photo("atualizar");
                LocalMatch.ClickOn(history);
                yield return LocalMatch.Photo("novidades");
                LocalMatch.ClickOn(history);
                HarnessPlugin.Quit("prévia do menu concluída");
                yield break;
            }
            string title = null;
            float waiting = 0f;
            while (waiting < MaxWait)
            {
                yield return null;
                waiting += Time.unscaledDeltaTime;
                GameObject notice = GameObject.Find(NoticeName);
                if (notice == null)
                {
                    continue;
                }

                TextMeshProUGUI[] texts = notice.GetComponentsInChildren<TextMeshProUGUI>();
                if (texts[0].text == title)
                {
                    continue;
                }

                title = texts[0].text;
                waiting = 0f;
                HarnessPlugin.Log.LogInfo($"[atualizar] {title} | {texts[1].text.Replace("\n", " / ")}");
                yield return LocalMatch.Photo(title.ToLower().Replace(' ', '-').Replace(".", ""));
                if (title == "BAIXAR O ZIP")
                {
                    HarnessPlugin.Quit("a atualização não deu certo, e o botão passou a levar ao ZIP");
                    yield break;
                }

                // O clique em FECHAR O JOGO fecha o jogo por conta do mod: se não fechar, o laço acaba e o motivo sai errado.
                LocalMatch.ClickOn((RectTransform)texts[0].transform);
            }

            HarnessPlugin.Quit(title == null ? "nenhum aviso de versão nova" : $"PAROU em {title}");
        }
    }
}
