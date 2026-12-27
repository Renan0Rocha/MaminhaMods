using System;
using BoplMorePlayers.Match;
using BoplMorePlayers.Network;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BoplMorePlayers.Room
{
    // A sala local (todos no mesmo PC) traz 4 vagas; aqui ela ganha as que faltam para 8. Até 3 pessoas, a tela é igual à
    // original; a partir da 4ª, aparece mais uma vaga por vez, e a fileira encolhe quando não cabe mais na tela.
    internal static class LocalBoxes
    {
        private const int BoxCount = Protocol.MaxPlayers;
        private const float MoveSpeed = 12f;

        // Personagens iniciais das vagas novas: vermelho, verde, azul e laranja. As originais começam com amarelo, rosa,
        // turquesa e branco.
        private static readonly int[] extraColors = { 4, 9, 10, 7 };
        private static readonly float[] noDelays = new float[BoxCount];

        private static LocalBoxRow row;
        private static RectTransform canvas;
        private static float restHeight;
        private static Vector3 restScale;
        private static OffScreenPanel[][] panels;
        private static Vector2 exitCenter;
        private static float[] exitDelays;
        private static bool arranged;

        // Antes de CharacterSelectHandler.Start, que devolve cada um à sua vaga na volta de uma partida. Nessa hora, todos
        // os Awake da cena já rodaram e nenhum Update rodou.
        public static void Add(CharacterSelectHandler handler)
        {
            CharacterSelectBox[] boxes = handler.characterSelectBoxes;
            row = null;
            if (!TeamPalette.IsExtended || boxes == null || boxes.Length < 2 || boxes.Length >= BoxCount)
            {
                return;
            }

            CharacterSelectBox template = boxes[boxes.Length - 1];
            Transform parent = template.transform.parent;
            var expanded = new CharacterSelectBox[BoxCount];
            Array.Copy(boxes, expanded, boxes.Length);

            // Dentro de um objeto inativo, o Awake da cópia espera até ela estar pronta.
            var holder = new GameObject("LocalBoxes");
            holder.SetActive(false);
            holder.transform.SetParent(parent, worldPositionStays: false);
            for (int i = boxes.Length; i < BoxCount; i++)
            {
                expanded[i] = CreateBox(template, holder.transform, i, extraColors[(i - boxes.Length) % extraColors.Length]);
            }

            for (int i = boxes.Length; i < BoxCount; i++)
            {
                expanded[i].transform.SetParent(parent, worldPositionStays: false);
            }

            Object.Destroy(holder);
            handler.characterSelectBoxes = expanded;

            // Uma posição a mais do que vagas, como no original: com a sala cheia, CharSelectClickToJoin precisa cair em
            // uma que não é de ninguém.
            CharacterSelectBox.occupiedRectangles = new bool[BoxCount + 1];
            CharacterSelectBox.deviceIds = new int[BoxCount + 1];

            canvas = (RectTransform)handler.GetComponentInParent<Canvas>().rootCanvas.transform;
            row = new LocalBoxRow(RestPosition(boxes[0]).x, RestPosition(template).x, boxes.Length);
            restHeight = RestPosition(template).y;
            restScale = template.transform.localScale;
            panels = Array.ConvertAll(expanded, Panels);
            exitCenter = handler.center;
            exitDelays = new float[BoxCount];
            Array.Copy(handler.animateOutDelays, exitDelays, boxes.Length);
            handler.animateOutDelays = exitDelays;
            arranged = false;
        }

        // A cada frame, depois de CharacterSelectHandler.Update.
        public static void Arrange(CharacterSelectHandler handler)
        {
            // Na saída para o menu, quem move as vagas é o jogo.
            if (row == null || handler.goingBackOperation != null)
            {
                return;
            }

            CharacterSelectBox[] boxes = handler.characterSelectBoxes;
            int columns = row.Columns(boxes.Length, index => boxes[index].menuState != CharSelectMenu.join);
            float screenWidth = canvas.rect.width * canvas.lossyScale.x / boxes[0].transform.parent.lossyScale.x;
            Vector3 scale = restScale * row.Scale(columns, screenWidth);
            float step = arranged ? 1f - Mathf.Exp(-MoveSpeed * Time.deltaTime) : 1f;
            arranged = true;
            for (int i = 0; i < boxes.Length; i++)
            {
                var rect = (RectTransform)boxes[i].transform;
                var position = new Vector2(row.X(i, columns, screenWidth), restHeight);
                rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, position, step);
                rect.localScale = Vector3.Lerp(rect.localScale, scale, step);
                foreach (OffScreenPanel panel in panels[i])
                {
                    panel.KeepDistance(rect.localScale.x / restScale.x);
                }
            }

            // Na saída, cada vaga foge do centro, e as duas do meio esperam as de fora. Com mais de 4, todas saem juntas, e
            // o centro desce um nada para que a do meio, que ficaria parada em cima dele, saia por cima.
            bool likeOriginal = columns == row.OriginalCount;
            handler.animateOutDelays = likeOriginal ? exitDelays : noDelays;
            handler.center = likeOriginal ? exitCenter : exitCenter + Vector2.down;
        }

        private static CharacterSelectBox CreateBox(CharacterSelectBox template, Transform holder, int index, int color)
        {
            CharacterSelectBox box = Object.Instantiate(template, holder);
            UndoAwake(template, box);
            box.name = $"Rectangle{index + 1}";
            box.RectangleIndex = index;
            box.GetComponentInChildren<TeamSelector>(true).selectedIndex = index;
            box.GetComponentInChildren<SelectColor>(true).selectedIndex = color;
            return box;
        }

        // O modelo já passou pelo Awake: os painéis foram para fora da tela, os textos podem ter sido traduzidos e a lista
        // de habilidades foi montada. A cópia volta a ser como no arquivo da cena, de onde o Awake dela parte.
        private static void UndoAwake(CharacterSelectBox template, CharacterSelectBox copy)
        {
            AnimateInOutUI[] panels = template.GetComponentsInChildren<AnimateInOutUI>(true);
            AnimateInOutUI[] copiedPanels = copy.GetComponentsInChildren<AnimateInOutUI>(true);
            for (int i = 0; i < panels.Length; i++)
            {
                // Nulo em objeto inativo: o Awake ainda não rodou, então não há o que desfazer.
                float[] rest = panels[i].originalHeights;
                for (int j = 0; rest != null && j < rest.Length; j++)
                {
                    copiedPanels[i].UpdatePos(copiedPanels[i].animatedTransforms[j], rest[j]);
                }
            }

            for (int i = 0; i < template.originalAbilitySelectPos.Length; i++)
            {
                var ability = (RectTransform)copy.selectables[CharacterSelectBox.ab3Index + i].transform;
                ability.anchoredPosition = new Vector2(ability.anchoredPosition.x, template.originalAbilitySelectPos[i]);
            }

            LocalizedText[] texts = template.GetComponentsInChildren<LocalizedText>(true);
            LocalizedText[] copiedTexts = copy.GetComponentsInChildren<LocalizedText>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                // O texto em inglês é a chave da tradução.
                if (texts[i].enText != null)
                {
                    copiedTexts[i].GetComponent<TextMeshProUGUI>().text = texts[i].enText;
                }
            }

            foreach (AbilityGridEntry entry in copy.GetComponentsInChildren<AbilityGridEntry>(true))
            {
                Object.DestroyImmediate(entry.gameObject);
            }
        }

        private static OffScreenPanel[] Panels(CharacterSelectBox box)
        {
            return new[]
            {
                new OffScreenPanel(box.animateJoin),
                new OffScreenPanel(box.animateSelect),
                new OffScreenPanel(box.animateReady),
                new OffScreenPanel(box.abilityGrid.GetComponent<AnimateInOutUI>())
            };
        }

        private static Vector2 RestPosition(CharacterSelectBox box) => ((RectTransform)box.transform).anchoredPosition;
    }
}
