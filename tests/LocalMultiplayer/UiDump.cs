using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BoplLocalMultiplayer
{
    // Grava a hierarquia dos canvas (posição, tamanho, âncoras, imagens, textos e componentes) para desenhar e conferir a interface.
    internal static class UiDump
    {
        public static void Write(string name)
        {
            if (!TestSettings.Screenshots)
            {
                return;
            }

            var text = new StringBuilder();
            foreach (Canvas canvas in Object.FindObjectsOfType<Canvas>(true).Where(canvas => canvas.isRootCanvas).OrderBy(canvas => canvas.name))
            {
                text.AppendLine($"# {canvas.gameObject.scene.name}/{canvas.name} modo={canvas.renderMode} escala={canvas.scaleFactor} ordem={canvas.sortingOrder}");
                Append(text, canvas.transform, 0);
            }

            File.WriteAllText(Path.Combine(TestSettings.OutputDir, $"ui-{name}-{TestSettings.Index}.txt"), text.ToString());
        }

        private static void Append(StringBuilder text, Transform node, int depth)
        {
            text.Append(' ', depth * 2).Append(node.gameObject.activeSelf ? "+ " : "- ").Append(node.name);
            if (node is RectTransform rect)
            {
                var corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                text.Append($" pos={V(rect.anchoredPosition)} tam={V(rect.sizeDelta)} anc={V(rect.anchorMin)}-{V(rect.anchorMax)} piv={V(rect.pivot)} esc={V(rect.localScale)} tela={V(corners[0])}..{V(corners[2])}");
            }

            if (node.TryGetComponent(out Image image))
            {
                text.Append($" imagem={(image.sprite == null ? "-" : $"{image.sprite.name} {V(image.sprite.rect.size)} bordas={image.sprite.border}")} {image.type} proporção={image.preserveAspect} #{ColorUtility.ToHtmlStringRGBA(image.color)}");
            }

            if (node.TryGetComponent(out TextMeshProUGUI label))
            {
                text.Append($" texto=\"{label.text}\" {(label.font == null ? "-" : label.font.name)} {label.fontSize:0.#} (auto={label.enableAutoSizing}) {label.fontStyle} #{ColorUtility.ToHtmlStringRGBA(label.color)}");
            }

            text.Append(" [").Append(string.Join(",", node.GetComponents<Component>().Where(part => part != null && !(part is Transform) && !(part is CanvasRenderer)).Select(part => part.GetType().Name))).AppendLine("]");
            foreach (Transform child in node)
            {
                Append(text, child, depth + 1);
            }
        }

        private static string V(Vector2 value) => string.Format(CultureInfo.InvariantCulture, "({0:0.##},{1:0.##})", value.x, value.y);
    }
}
