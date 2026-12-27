using System.Collections.Generic;
using BoplMorePlayers.Network;
using UnityEngine;

namespace BoplMorePlayers.Match
{
    // O asset TeamColors do jogo traz 4 times (azul, laranja, verde e rosa) e é indexado direto pelo número do time em
    // toda a interface. Aqui ele ganha mais 4, um por jogador possível.
    internal static class TeamPalette
    {
        public const int TeamCount = Protocol.MaxPlayers;

        // O preenchimento é o fundo do círculo de cada habilidade: nenhum ícone pode sumir nele mais do que some nas cores
        // originais (o pior caso é o ímã no laranja). Cores claras não servem, porque metade dos ícones é amarela, branca ou
        // ciano. O texto (cor da borda) é tão legível quanto nos times originais. Conferir com "rodar.ps1 -Modo icones".
        private static readonly (string Fill, string Border, string Saturated)[] extraTeams =
        {
            ("#A81036", "#1E010B", "#FF3D6E"), // vermelho
            ("#6B4FD8", "#2A1570", "#9B6BFF"), // roxo
            ("#565D6B", "#15171D", "#AEB6C4"), // grafite
            ("#1ABCB8", "#0C5C54", "#2BFFE1")  // turquesa
        };

        // A referência também impede que a Unity descarte o asset alterado e recarregue o original na troca de cena.
        private static readonly List<TeamColors> extended = new List<TeamColors>();
        private static bool enabled;

        public static bool IsExtended => extended.Count > 0;

        // Só depois que os patches que aceitam times acima do 4º estiverem no lugar.
        public static void Enable()
        {
            enabled = true;
            ExtendLoaded();
        }

        // Chamado a cada cena carregada: o asset só existe na memória depois que a primeira cena o referencia.
        public static void ExtendLoaded()
        {
            if (!enabled)
            {
                return;
            }

            foreach (TeamColors palette in Resources.FindObjectsOfTypeAll<TeamColors>())
            {
                Extend(palette);
            }
        }

        private static void Extend(TeamColors palette)
        {
            TeamColor[] original = palette.teamColors;
            if (original == null || original.Length == 0 || original.Length >= TeamCount)
            {
                return;
            }

            var teams = new TeamColor[TeamCount];
            for (int i = 0; i < teams.Length; i++)
            {
                teams[i] = i < original.Length ? original[i] : CreateTeam(i, extraTeams[(i - original.Length) % extraTeams.Length]);
            }

            palette.teamColors = teams;
            palette.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            extended.Add(palette);
            Plugin.Log.LogInfo($"Times disponíveis: {teams.Length} (o jogo original tem {original.Length}).");
        }

        private static TeamColor CreateTeam(int team, (string Fill, string Border, string Saturated) colors)
        {
            return new TeamColor
            {
                team = team,
                fill = Parse(colors.Fill),
                border = Parse(colors.Border),
                saturated = Parse(colors.Saturated)
            };
        }

        private static Color Parse(string html)
        {
            ColorUtility.TryParseHtmlString(html, out Color color);
            return color;
        }
    }
}
