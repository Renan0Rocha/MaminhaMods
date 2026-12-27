using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BoplLocalMultiplayer
{
    // Confere a sala local com mais de 4 vagas: as que o mod cria têm de ser iguais à 4ª do jogo, sem nenhuma ligação com
    // ela, e todas têm de caber na tela sem se sobrepor.
    internal static class LocalBoxCheck
    {
        private const int OriginalCount = 4;

        // As vagas no mesmo estado que a 4ª (livre, escolhendo, com a lista aberta ou pronta) só podem diferir no que é de
        // cada pessoa: cor do time e do personagem.
        public static void Compare(string moment, CharacterSelectBox[] boxes)
        {
            CharacterSelectBox original = boxes[OriginalCount - 1];
            for (int i = OriginalCount; i < boxes.Length; i++)
            {
                if (boxes[i].menuState != original.menuState)
                {
                    continue;
                }

                var differences = new List<string>();
                TeamColor from = Team(original);
                TeamColor to = Team(boxes[i]);
                CompareChildren(original.transform, boxes[i].transform, "", from, to, differences);
                HarnessPlugin.Log.LogInfo($"[vaga {i + 1}] {moment}: {(differences.Count == 0 ? "igual à vaga 4" : $"{differences.Count} DIFERENÇAS da vaga 4: {string.Join(" | ", differences.Take(12))}")}");
            }
        }

        // Um campo da cópia que ainda aponte para outra vaga faria uma pessoa mexer na vaga de outra.
        public static void References(CharacterSelectBox[] boxes)
        {
            for (int i = OriginalCount; i < boxes.Length; i++)
            {
                Transform mine = boxes[i].transform;
                var outside = new List<string>();
                foreach (MonoBehaviour part in mine.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    foreach (KeyValuePair<string, Object> reference in SerializedReferences(part))
                    {
                        // O que está acima dela na hierarquia (o Canvas) é de todas.
                        Transform target = reference.Value is GameObject other ? other.transform : (reference.Value as Component)?.transform;
                        if (target != null && target.gameObject.scene.IsValid() && !target.IsChildOf(mine) && !mine.IsChildOf(target))
                        {
                            outside.Add($"{part.GetType().Name} em {part.name}, {reference.Key} -> {target.name}");
                        }
                    }
                }

                HarnessPlugin.Log.LogInfo($"[vaga {i + 1}] {(outside.Count == 0 ? "não aponta para nada fora dela" : $"APONTA PARA FORA: {string.Join(" | ", outside.Take(12))}")}");
            }
        }

        // A parte mais larga de uma vaga é a borda da lista de habilidades; fechada, ela fica acima da tela, no mesmo x.
        public static void Row(string moment, CharacterSelectBox[] boxes)
        {
            var problems = new List<string>();
            float edge = 0f;
            int visible = 0;
            foreach (CharacterSelectBox box in boxes)
            {
                var corners = new Vector3[4];
                box.abilityGrid.borderImage.rectTransform.GetWorldCorners(corners);
                float left = corners[0].x;
                float right = corners[2].x;
                bool taken = box.menuState != CharSelectMenu.join;
                if (left >= Screen.width)
                {
                    if (taken)
                    {
                        problems.Add($"{box.name} OCUPADA FORA DA TELA");
                    }

                    continue;
                }

                visible++;
                if (left < edge - 0.5f || right > Screen.width + 0.5f)
                {
                    problems.Add($"{box.name} SOBREPOSTA OU CORTADA ({F(left)} a {F(right)}, livre a partir de {F(edge)}, tela {Screen.width})");
                }

                edge = right;
            }

            problems.AddRange(boxes.SelectMany(HiddenPanelsInSight));
            int people = boxes.Count(box => box.menuState != CharSelectMenu.join);
            int firstFree = System.Array.FindIndex(boxes, box => box.menuState == CharSelectMenu.join);
            if (firstFree >= visible)
            {
                problems.Add($"a primeira vaga livre ({firstFree + 1}) NÃO APARECE");
            }

            HarnessPlugin.Log.LogInfo($"[fileira] {moment}: {people} na sala, {visible} vagas à vista, escala {F(boxes[0].transform.localScale.x)}, tela {Screen.width}x{Screen.height}: " +
                                      (problems.Count == 0 ? "ok" : string.Join(" | ", problems)));
        }

        // Cada vaga tem os painéis de todos os momentos, e os que não são do momento atual esperam fora da tela. Na volta de
        // uma partida, o jogo deixa o painel ENTRAR parado atrás da coluna de quem já está na vaga: coberto, não aparece.
        private static IEnumerable<string> HiddenPanelsInSight(CharacterSelectBox box)
        {
            var screen = new Rect(0f, 0f, Screen.width, Screen.height);
            var inFront = new List<Rect>();
            foreach (Transform panel in box.transform.Cast<Transform>().Reverse())
            {
                bool expected = panel.name.StartsWith("JOIN") ? box.menuState == CharSelectMenu.join
                    : panel.name.StartsWith("SELECT") ? box.menuState == CharSelectMenu.select || box.menuState == CharSelectMenu.abilityGrid
                    : panel.name.StartsWith("READY") ? box.menuState == CharSelectMenu.ready
                    : box.menuState == CharSelectMenu.abilityGrid;
                if (expected)
                {
                    inFront.Add(ScreenRect((RectTransform)panel));
                    continue;
                }

                // Com máscara, o que passa do painel não é desenhado.
                Graphic[] parts = panel.GetComponent<Mask>() != null ? panel.GetComponents<Graphic>() : panel.GetComponentsInChildren<Graphic>();
                foreach (Graphic part in parts.Where(part => part.enabled))
                {
                    Rect rect = ScreenRect(part.rectTransform);
                    if (rect.Overlaps(screen) && !inFront.Any(front => CoveredFraction(rect, front) > 0.9f))
                    {
                        yield return $"{box.name}/{panel.name}/{part.name} ESCONDIDO À VISTA";
                    }
                }
            }
        }

        private static Rect ScreenRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private static float CoveredFraction(Rect rect, Rect front)
        {
            float width = Mathf.Min(rect.xMax, front.xMax) - Mathf.Max(rect.xMin, front.xMin);
            float height = Mathf.Min(rect.yMax, front.yMax) - Mathf.Max(rect.yMin, front.yMin);
            return Mathf.Max(0f, width) * Mathf.Max(0f, height) / (rect.width * rect.height);
        }

        private static void CompareChildren(Transform a, Transform b, string path, TeamColor from, TeamColor to, List<string> differences)
        {
            if (a.childCount != b.childCount)
            {
                differences.Add($"{path} tem {a.childCount} e {b.childCount} filhos");
                return;
            }

            CompareParts(a, b, path, from, to, differences);
            for (int i = 0; i < a.childCount; i++)
            {
                var first = (RectTransform)a.GetChild(i);
                var second = (RectTransform)b.GetChild(i);
                string child = $"{path}/{first.name}";
                Check(child, "nome", first.name, second.name, differences);
                Check(child, "ativo", first.gameObject.activeSelf, second.gameObject.activeSelf, differences);
                Check(child, "posição", V(first.anchoredPosition), V(second.anchoredPosition), differences);
                Check(child, "tamanho", V(first.sizeDelta), V(second.sizeDelta), differences);
                Check(child, "escala", V(first.localScale), V(second.localScale), differences);
                Check(child, "rotação", F(first.localEulerAngles.z), F(second.localEulerAngles.z), differences);
                CompareChildren(first, second, child, from, to, differences);
            }
        }

        private static void CompareParts(Transform a, Transform b, string path, TeamColor from, TeamColor to, List<string> differences)
        {
            MonoBehaviour[] first = a.GetComponents<MonoBehaviour>();
            MonoBehaviour[] second = b.GetComponents<MonoBehaviour>();
            Check(path, "componentes", string.Join(",", first.Select(part => part.GetType().Name)), string.Join(",", second.Select(part => part.GetType().Name)), differences);
            for (int i = 0; i < first.Length && i < second.Length; i++)
            {
                string name = first[i].GetType().Name;
                // Animações curtas se desligam sozinhas quando acabam; as das duas vagas começam em momentos diferentes.
                if (!(first[i] is AnimateTransformUI))
                {
                    Check(path, $"{name}.enabled", first[i].enabled, second[i].enabled, differences);
                }

                if (first[i] is Image imageA && second[i] is Image imageB)
                {
                    // O personagem parado é animado quadro a quadro.
                    if (a.GetComponentInParent<WobbleAnimation>() == null)
                    {
                        Check(path, "imagem", imageA.sprite == null ? "" : imageA.sprite.name, imageB.sprite == null ? "" : imageB.sprite.name, differences);
                    }
                }

                // O rótulo do alto mostra o nome da opção em que o cursor parou por último; numa vaga livre, ele nem aparece.
                if (first[i] is TextMeshProUGUI textA && second[i] is TextMeshProUGUI textB && a.name != "Text_leaveActive")
                {
                    Check(path, "texto", textA.text, textB.text, differences);
                    Check(path, "fonte", $"{textA.font.name} {F(textA.fontSize)} {textA.fontStyle}", $"{textB.font.name} {F(textB.fontSize)} {textB.fontStyle}", differences);
                }

                if (first[i] is Graphic graphicA && second[i] is Graphic graphicB && !SameColor(graphicA.color, graphicB.color)
                    && !IsTeamColor(graphicA.color, graphicB.color, from, to))
                {
                    differences.Add($"{path} cor: {ColorUtility.ToHtmlStringRGBA(graphicA.color)} e {ColorUtility.ToHtmlStringRGBA(graphicB.color)}");
                }
            }
        }

        private static bool IsTeamColor(Color a, Color b, TeamColor from, TeamColor to)
        {
            return (SameColor(a, from.fill) && SameColor(b, to.fill))
                   || (SameColor(a, from.border) && SameColor(b, to.border))
                   || (SameColor(a, from.saturated) && SameColor(b, to.saturated));
        }

        private static bool SameColor(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.02f && Mathf.Abs(a.g - b.g) < 0.02f && Mathf.Abs(a.b - b.b) < 0.02f && Mathf.Abs(a.a - b.a) < 0.02f;
        }

        private static void Check<T>(string path, string what, T a, T b, List<string> differences)
        {
            if (!EqualityComparer<T>.Default.Equals(a, b))
            {
                differences.Add($"{path} {what}: {a} e {b}");
            }
        }

        private static TeamColor Team(CharacterSelectBox box)
        {
            TeamSelector selector = box.GetComponentInChildren<TeamSelector>(true);
            return selector.teams.teamColors[selector.selectedIndex];
        }

        private static IEnumerable<KeyValuePair<string, Object>> SerializedReferences(MonoBehaviour part)
        {
            for (System.Type type = part.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
            {
                foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    object value = field.GetValue(part);
                    if (value is Object direct)
                    {
                        yield return new KeyValuePair<string, Object>(field.Name, direct);
                    }
                    else if (value is UnityEventBase unityEvent)
                    {
                        for (int i = 0; i < unityEvent.GetPersistentEventCount(); i++)
                        {
                            yield return new KeyValuePair<string, Object>(field.Name, unityEvent.GetPersistentTarget(i));
                        }
                    }
                    else if (value is IList list)
                    {
                        foreach (object item in list)
                        {
                            if (item is Object reference)
                            {
                                yield return new KeyValuePair<string, Object>(field.Name, reference);
                            }
                        }
                    }
                }
            }
        }

        private static string V(Vector2 value) => $"({F(value.x)}, {F(value.y)})";

        private static string F(float value) => value.ToString("0.0#", CultureInfo.InvariantCulture);
    }
}
