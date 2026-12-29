using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BoplMorePlayers.Updates
{
    // Ações do mod no canto da versão, fora da coluna de ações do jogo.
    //
    // Como o ModUpdate, não usa nenhuma classe do jogo. O desenho e a letra são os do menu dele, achados pelo nome; se mudarem de
    // nome, fica um retângulo com a letra padrão.
    internal sealed class UpdateButton : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        private const string ButtonSprite = "RoundedBanner_2";
        private const string PortugueseFont = "dyn_jp_pl_tr_ptbr";
        private static readonly Color32 Green = new Color32(0x2F, 0xB3, 0x4F, 0xFF);
        private static readonly Color32 LightGreen = new Color32(0x45, 0xD1, 0x68, 0xFF);
        private static readonly Color32 DarkBlue = new Color32(0x0C, 0x3D, 0x63, 0xFF);

        private static UpdateButton current;
        private static UpdateButton history;
        private bool isHistory;
        private GameObject panel;

        private Image image;
        private TextMeshProUGUI title;
        private TextMeshProUGUI caption;

        public static void ShowHistory()
        {
            if (history != null) return;
            var canvas = new GameObject("MaminhaMods.Menu", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            history = Create(canvas.transform, true);
            current = Create(canvas.transform, false);
            current.gameObject.SetActive(false);
            history.title.text = "NOVIDADES";
            using var stream = typeof(UpdateButton).Assembly.GetManifestResourceStream("CHANGELOG.md");
            using var reader = new StreamReader(stream);
            var entries = Regex.Matches(reader.ReadToEnd(), @"(?m)^## ([0-9.]+)[^\n]*\n\s*([^\r\n]+)")
                .Cast<System.Text.RegularExpressions.Match>().Take(3).Select(m => $"<color=#8CEBFF>V{m.Groups[1].Value}</color>   {m.Groups[2].Value}");
            history.caption.text = string.Join("\n\n", entries);
            history.panel.SetActive(false);
        }

        public static void Show(string title, string caption)
        {
            ShowHistory();
            current.gameObject.SetActive(true);
            history.panel.SetActive(false);
            history.title.text = "NOVIDADES";
            Dock(history.image.rectTransform, 217);
            ((RectTransform)history.panel.transform).anchoredPosition = new Vector2(187, 62);
            current.panel.SetActive(true);
            current.title.text = title;
            current.caption.text = caption;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (!isHistory) { ModUpdate.OnClick(); return; }
            bool open = !panel.activeSelf;
            panel.SetActive(open);
            current.panel.SetActive(!open);
            title.text = open ? "VOLTAR" : "NOVIDADES";
        }

        public void OnPointerEnter(PointerEventData eventData) => image.color = LightGreen;

        public void OnPointerExit(PointerEventData eventData) => image.color = isHistory ? DarkBlue : Green;

        // Medidas em uma tela de 1280 x 720. Como no menu do jogo, tudo cresce com a largura da tela.
        private static void Dock(RectTransform rect, float margin)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 0);
            rect.anchoredPosition = new Vector2(-margin, 51);
        }

        private static UpdateButton Create(Transform parent, bool news)
        {
            float width = news ? 157 : 179;
            var button = Add<Image>(parent, Vector2.zero, new Vector2(width, 52)).gameObject.AddComponent<UpdateButton>();
            button.name = news ? "MaminhaMods.History" : "BoplMorePlayers.Update";
            button.isHistory = news;
            button.image = button.GetComponent<Image>();
            Dock(button.image.rectTransform, 30);
            button.image.sprite = FindLoaded<Sprite>(ButtonSprite);
            button.image.color = news ? DarkBlue : Green;
            button.title = AddText(button.transform, Vector2.zero, new Vector2(width - 26, 38), 22);
            float height = news ? 260 : 110;
            var bg = Add<Image>(button.transform, Vector2.zero, new Vector2(344, height));
            bg.rectTransform.anchorMin = bg.rectTransform.anchorMax = bg.rectTransform.pivot = new Vector2(1, 0);
            bg.rectTransform.anchoredPosition = new Vector2(0, 62);
            bg.raycastTarget = false;
            bg.color = DarkBlue;
            button.panel = bg.gameObject;
            button.caption = AddText(bg.transform, Vector2.zero, new Vector2(312, height - 20), 17);
            button.caption.richText = news;
            button.caption.alignment = TextAlignmentOptions.MidlineLeft;
            return button;
        }

        private static T FindLoaded<T>(string name) where T : Object => Resources.FindObjectsOfTypeAll<T>().FirstOrDefault(asset => asset.name == name);

        private static TextMeshProUGUI AddText(Transform parent, Vector2 position, Vector2 size, float fontSize)
        {
            var text = Add<TextMeshProUGUI>(parent, position, size);
            TMP_FontAsset font = FindLoaded<TMP_FontAsset>(PortugueseFont);
            if (font != null)
            {
                text.font = font;
            }

            // A letra do menu só tem maiúsculas.
            text.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 10f;
            text.fontSizeMax = fontSize;
            text.raycastTarget = false;
            return text;
        }

        private static T Add<T>(Transform parent, Vector2 position, Vector2 size) where T : Component
        {
            var part = new GameObject(typeof(T).Name, typeof(RectTransform), typeof(T));
            var rect = (RectTransform)part.transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return part.GetComponent<T>();
        }
    }
}
