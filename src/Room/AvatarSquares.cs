using System;
using System.Collections.Generic;
using BoplMorePlayers.Network;
using UnityEngine;
using UnityEngine.UI;

namespace BoplMorePlayers.Room
{
    // Avatares da Steam no canto superior esquerdo: o original tem 3 convidados e, com 4 ou mais, esconder os avatares
    // nas configurações lançaria IndexOutOfRange (SteamFrame.HideAllAvatars).
    internal static class AvatarSquares
    {
        private const int MaxRemotePlayers = Protocol.MaxPlayers - 1;

        // Antes de SteamFrame.Awake.
        public static void Add(SteamFrame frame)
        {
            List<SteamFrameButton> squares = frame.squares;
            if (squares.Count < 2 || squares.Count >= MaxRemotePlayers)
            {
                return;
            }

            int originalCount = squares.Count;
            SteamFrameButton template = squares[originalCount - 1];
            Vector2 last = Position(template);
            Vector2 step = last - Position(squares[originalCount - 2]);
            for (int i = originalCount; i < MaxRemotePlayers; i++)
            {
                SteamFrameButton square = UnityEngine.Object.Instantiate(template, template.transform.parent);
                square.name = $"Button{i + 1}";
                ((RectTransform)square.transform).anchoredPosition = last + step * (i - originalCount + 1);

                // Sem um material próprio, a cópia mostraria o avatar do quadrado de onde veio.
                square.image.material = new Material(template.image.material);

                int index = i;
                square.button.onClick = new Button.ButtonClickedEvent();
                square.button.onClick.AddListener(() => frame.ClickKickPlayer(index));
                squares.Add(square);
            }

            frame.lookingForPlayersCircles = ExpandCircles(frame.lookingForPlayersCircles, step);
            frame.currentSquareColors = new int[squares.Count];
        }

        private static Image[] ExpandCircles(Image[] circles, Vector2 step)
        {
            int originalCount = circles.Length;
            var expanded = new Image[MaxRemotePlayers];
            Array.Copy(circles, expanded, originalCount);
            Image template = circles[originalCount - 1];
            for (int i = originalCount; i < expanded.Length; i++)
            {
                expanded[i] = UnityEngine.Object.Instantiate(template, template.transform.parent);
                expanded[i].rectTransform.anchoredPosition = template.rectTransform.anchoredPosition + step * (i - originalCount + 1);
            }

            return expanded;
        }

        private static Vector2 Position(SteamFrameButton square) => ((RectTransform)square.transform).anchoredPosition;
    }
}
