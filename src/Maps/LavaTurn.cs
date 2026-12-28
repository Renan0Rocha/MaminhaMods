using System;
using System.Linq;

namespace BoplMorePlayers.Maps
{
    // Em que rodada o mapa de lava sai. No sorteio do jogo ele seria um entre 125 mapas, e quase ninguém o veria: aqui ele sai uma vez
    // em cada partida, em uma rodada surpresa do começo dela.
    internal sealed class LavaTurn
    {
        // A primeira rodada é sempre a mesma fase do jogo.
        public const int Earliest = 2;
        public const int Latest = 10;

        private readonly int round;

        // draw sorteia um número inteiro, do primeiro até antes do segundo.
        public LavaTurn(Func<int, int, int> draw)
        {
            round = draw(Earliest, Latest + 1);
        }

        // played diz quais fases já saíram na partida, contando a que acabou de acabar. Se o sorteio do jogo trouxe a lava antes da vez
        // dela, ela não se repete. E quem assume a sala com a própria vez já passada dá a lava na rodada seguinte.
        public bool IsNext(bool[] played, int lava) => !played[lava] && played.Count(wasPlayed => wasPlayed) + 1 >= round;
    }
}
