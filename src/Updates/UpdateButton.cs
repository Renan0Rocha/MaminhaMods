using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BoplMorePlayers.Updates
{
    // O aviso de versão nova: um botão à direita dos do menu, com uma explicação embaixo.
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

        private Image image;
        private TextMeshProUGUI title;
        private TextMeshProUGUI caption;

        public static void Show(string title, string caption)
        {
            if (current == null)
            {
                current = Create();
            }

            current.title.text = title;
            current.caption.text = caption;
        }

        public void OnPointerClick(PointerEventData eventData) => ModUpdate.OnClick();

        public void OnPointerEnter(PointerEventData eventData) => image.color = LightGreen;

        public void OnPointerExit(PointerEventData eventData) => image.color = Green;

        // Medidas em uma tela de 1280 x 720. Como no menu do jogo, tudo cresce com a largura da tela.
        private static UpdateButton Create()
        {
            var canvas = new GameObject("BoplMorePlayers.Update", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);

            var button = Add<Image>(canvas.transform, new Vector2(292f, 150f), new Vector2(250f, 72f)).gameObject.AddComponent<UpdateButton>();
            button.image = button.GetComponent<Image>();
            button.image.sprite = FindLoaded<Sprite>(ButtonSprite);
            button.image.color = Green;
            button.title = AddText(button.transform, Vector2.zero, new Vector2(205f, 48f), 38f);
            button.caption = AddText(button.transform, new Vector2(0f, -80f), new Vector2(250f, 80f), 19f);
            button.caption.verticalAlignment = VerticalAlignmentOptions.Top;
            button.caption.outlineColor = DarkBlue;
            button.caption.outlineWidth = 0.3f;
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
