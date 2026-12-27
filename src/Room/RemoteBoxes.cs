using System;
using BoplMorePlayers.Network;
using UnityEngine;

namespace BoplMorePlayers.Room
{
    // A tela da sala traz 3 caixas de convidado; aqui ela ganha uma para cada vaga e se arruma em duas fileiras.
    internal static class RemoteBoxes
    {
        private const int MaxRemotePlayers = Protocol.MaxPlayers - 1;

        // Medidas em unidades do objeto "Rectangles" da cena ChSelect_online: caixas de 595 x 637, 838 entre colunas.
        // Quatro colunas mais juntas ainda cabem entre a caixa do jogador local e a borda direita.
        private const float RowSpacing = 690f;
        private const float WideFirstColumn = 700f;
        private const float WideColumnSpacing = 775f;

        private static Vector2[] originalPositions = Array.Empty<Vector2>();
        private static int arrangedColumns;

        // Antes de CharacterSelectHandler_online.Start: todos os Awake da cena já rodaram.
        public static void Add(CharacterSelectHandler_online handler)
        {
            CSBox_online[] boxes = handler.networkPlayerBoxes;
            arrangedColumns = 0;
            if (boxes == null || boxes.Length == 0 || boxes.Length >= MaxRemotePlayers)
            {
                return;
            }

            originalPositions = Array.ConvertAll(boxes, RestPosition);
            CSBox_online template = boxes[boxes.Length - 1];
            var expanded = new CSBox_online[MaxRemotePlayers];
            Array.Copy(boxes, expanded, boxes.Length);
            for (int i = boxes.Length; i < expanded.Length; i++)
            {
                expanded[i] = UnityEngine.Object.Instantiate(template, template.transform.parent);
                expanded[i].name = $"OnlinePlayerBox ({i})";
                CopyRestPositions(template, expanded[i]);
            }

            handler.networkPlayerBoxes = expanded;
        }

        // A cada frame: até 6 convidados usam as 3 colunas originais; o 7º abre a quarta coluna.
        public static void Arrange(CharacterSelectHandler_online handler)
        {
            CSBox_online[] boxes = handler.networkPlayerBoxes;
            int originalColumns = originalPositions.Length;
            if (boxes == null || boxes.Length < MaxRemotePlayers || originalColumns == 0)
            {
                return;
            }

            int used = boxes.Length;
            while (used > 0 && !boxes[used - 1].isVisible)
            {
                used--;
            }

            int columns = used > originalColumns * 2 ? originalColumns + 1 : originalColumns;
            if (columns == arrangedColumns)
            {
                return;
            }

            arrangedColumns = columns;
            for (int i = 0; i < boxes.Length; i++)
            {
                Vector2 position = columns == originalColumns
                    ? originalPositions[i % columns]
                    : new Vector2(WideFirstColumn + WideColumnSpacing * (i % columns), originalPositions[0].y);
                MoveTo(boxes[i], position + Vector2.up * RowSpacing * (i / columns));
            }
        }

        // AnimateInOutUI anima só a altura, entre startHeight e a altura guardada em originalHeights.
        private static void MoveTo(CSBox_online box, Vector2 position)
        {
            var animation = box.GetComponent<AnimateInOutUI>();
            var rect = (RectTransform)box.transform;
            animation.originalHeights[0] = position.y;
            bool isResting = box.isVisible && animation.timeSinceAnimateIn >= animation.animate01.Duration();
            rect.anchoredPosition = new Vector2(position.x, isResting ? position.y : rect.anchoredPosition.y);
        }

        private static Vector2 RestPosition(CSBox_online box)
        {
            var animation = box.GetComponent<AnimateInOutUI>();
            return new Vector2(((RectTransform)box.transform).anchoredPosition.x, animation.originalHeights[0]);
        }

        // AnimateInOutUI.Awake guarda a posição do momento como a de repouso; a cópia nasce com o modelo já fora da
        // tela, então recebe as posições de repouso do modelo.
        private static void CopyRestPositions(CSBox_online template, CSBox_online copy)
        {
            AnimateInOutUI[] from = template.GetComponentsInChildren<AnimateInOutUI>(true);
            AnimateInOutUI[] to = copy.GetComponentsInChildren<AnimateInOutUI>(true);
            for (int i = 0; i < from.Length; i++)
            {
                to[i].originalHeights = (float[])from[i].originalHeights.Clone();
            }
        }
    }
}
