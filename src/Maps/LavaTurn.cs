using System;
using System.Linq;

namespace BoplMorePlayers.Maps
{
    // Em que rodada a lava sai, e em qual dos mapas dela. No sorteio do jogo eles seriam poucos entre mais de 120, e quase ninguém os
    // veria: aqui sai um deles, uma vez em cada partida, em uma rodada surpresa do começo dela.
    internal sealed class LavaTurn
    {
        // A primeira rodada é sempre a mesma fase do jogo.
        public const int Earliest = 2;
        public const int Latest = 10;

        private readonly int round;
        private readonly int first;
        private readonly int count;

        // A fase de lava desta partida.
        public int Level { get; }

        // draw sorteia um número inteiro, do primeiro até antes do segundo. As fases de lava são count, seguidas, a partir de first.
        public LavaTurn(Func<int, int, int> draw, int first, int count)
        {
            this.first = first;
            this.count = count;
            round = draw(Earliest, Latest + 1);
            Level = draw(first, first + count);
        }

        // played diz quais fases já saíram na partida, contando a que acabou de acabar. Se o sorteio do jogo trouxe a lava antes da vez
        // dela, ela não se repete. E quem assume a sala com a própria vez já passada dá a lava na rodada seguinte.
        public bool IsNext(bool[] played) => !played.Skip(first).Take(count).Any(wasPlayed => wasPlayed) && played.Count(wasPlayed => wasPlayed) + 1 >= round;

        // Saiu uma fase: se for de lava, as outras também saem da sacola, para não haver duas rodadas de lava na mesma partida.
        public void Came(int level, bool[] played)
        {
            if (level < first || level >= first + count)
            {
                return;
            }

            for (int i = first; i < first + count; i++)
            {
                played[i] = true;
            }
        }
    }
}
