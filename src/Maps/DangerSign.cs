using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BoplMorePlayers.Maps
{
    // Um DANGER que pisca pouco antes de a condição começar. Não conta qual é: só avisa que vem alguma coisa.
    internal sealed class DangerSign : MonoBehaviour
    {
        private const string Font = "dyn_jp_pl_tr_ptbr";

        private static readonly Color hot = new Color(1f, 0.2f, 0.12f);
        private static readonly Color bright = new Color(1f, 0.86f, 0.2f);

        private Func<bool> warns;
        private CanvasGroup group;
        private TextMeshProUGUI text;
        private float shown;
        private float time;

        public static void Create(Transform parent, Func<bool> warns)
        {
            var node = new GameObject("aviso de perigo", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            node.transform.SetParent(parent, false);
            var canvas = node.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            var scaler = node.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            DangerSign sign = node.AddComponent<DangerSign>();
            sign.warns = warns;
            sign.group = node.GetComponent<CanvasGroup>();
            sign.group.alpha = 0f;
            sign.group.blocksRaycasts = false;

            var words = new GameObject("texto", typeof(RectTransform));
            var rect = (RectTransform)words.transform;
            rect.SetParent(node.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.84f);
            rect.sizeDelta = new Vector2(700f, 110f);
            rect.localRotation = Quaternion.Euler(0f, 0f, -3f);
            TextMeshProUGUI text = sign.text = words.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset font = Resources.FindObjectsOfTypeAll<TMP_FontAsset>().FirstOrDefault(asset => asset.name == Font);
            if (font != null)
            {
                text.font = font;
            }

            text.text = "DANGER!";
            text.fontStyle = FontStyles.Bold;
            text.fontSize = 76f;
            text.characterSpacing = 8f;
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            text.raycastTarget = false;
            text.outlineColor = new Color32(35, 5, 10, 255);
            text.outlineWidth = 0.22f;
        }

        // Salta para a tela, pisca e some quando a condição começa.
        private void Update()
        {
            bool now = warns();
            time = now ? time + Time.deltaTime : 0f;
            shown = Mathf.MoveTowards(shown, now ? 1f : 0f, Time.deltaTime / (now ? 0.15f : 0.3f));
            group.alpha = shown;
            if (now)
            {
                float blink = 0.5f + 0.5f * Mathf.Sin(time * 14f);
                text.color = Color.Lerp(hot, bright, blink);
                text.transform.localScale = Vector3.one * (Mathf.Lerp(1.5f, 1f, shown) + 0.05f * blink);
            }
        }
    }
}
