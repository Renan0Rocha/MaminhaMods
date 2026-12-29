using System.Collections.Generic;
using System.Linq;
using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    // O alto de uma plataforma, e a largura dela.
    internal struct Shelf
    {
        public Fix Top;
        public Fix Width;

        public Shelf(Fix top, Fix width)
        {
            Top = top;
            Width = width;
        }
    }

    // Até onde a água sobe: umas vezes engole só as plataformas mais baixas, outras quase todas, desde que sobre lugar seco para todos.
    internal static class FloodPlan
    {
        // Quantos números diferentes Level aceita, a partir do zero.
        public const int Draws = 10000;

        // Quanto ela passa por cima da última que engole.
        private static readonly Fix over = Fix.One;

        // Quanto as que sobram ficam acima dela.
        private static readonly Fix dry = LavaLayout.Hundredths(250);

        // Largura seca: esta parte do total, e nunca menos que o bastante para 8 pessoas.
        private static readonly Fix share = LavaLayout.Hundredths(30);
        private static readonly Fix least = (Fix)14L;

        private static readonly Fix highest = (Fix)24L;

        // Devolve a altura da água para um número sorteado, igual a water se não há para onde subir.
        public static Fix Level(IEnumerable<Shelf> platforms, Fix water, int drawn)
        {
            // Pelo alto e depois pela largura: a ordem em que elas chegam não pode mudar nada.
            List<Shelf> shelves = platforms.Where(shelf => shelf.Top > water)
                .OrderByDescending(shelf => shelf.Top.m_rawValue).ThenBy(shelf => shelf.Width.m_rawValue).ToList();
            if (shelves.Count == 0)
            {
                return water;
            }

            Fix total = Fix.Zero;
            foreach (Shelf shelf in shelves)
            {
                total += shelf.Width;
            }

            Fix needed = Fix.Max(total * share, least);
            Fix kept = Fix.Zero;

            // Os vãos entre uma plataforma e a de baixo onde a água pode parar.
            var gaps = new List<(Fix Low, Fix High)>();
            for (int i = 0; i + 1 < shelves.Count; i++)
            {
                kept += shelves[i].Width;
                Fix low = shelves[i + 1].Top + over;
                Fix high = Fix.Min(shelves[i].Top - dry, water + highest);
                if (kept >= needed && low <= high)
                {
                    gaps.Add((low, high));
                }
            }

            // Nenhuma pode sumir: a água chega perto da mais baixa, e quem escorrega não volta.
            if (gaps.Count == 0)
            {
                Fix near = Fix.Max(water, Fix.Min(shelves[shelves.Count - 1].Top - dry, water + highest));
                gaps.Add((water + (near - water) / (Fix)2L, near));
            }

            // O mesmo número escolhe o vão e em que altura dele.
            int place = drawn * gaps.Count;
            (Fix lowest, Fix top) = gaps[place / Draws];
            return lowest + (top - lowest) * (Fix)(long)(place % Draws) / (Fix)(long)Draws;
        }
    }
}
