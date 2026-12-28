using BoplMorePlayers.Maps;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class LavaTurnTests
    {
        private const int Lava = 124;

        // Cada sorteio dá uma rodada diferente, da 2 à 10: a chance é igual para todas.
        [Fact]
        public void TheLavaComesInAnyRoundFromTheSecondToTheTenth()
        {
            int[] rounds = Enumerable.Range(0, 9).Select(pick => RoundOfTheLava(Play(Turn(pick), 20))).ToArray();

            Assert.Equal(Enumerable.Range(2, 9), rounds);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(4)]
        [InlineData(8)]
        public void NoLevelRepeats_AndTheLavaComesOnce(int pick)
        {
            List<int> levels = Play(Turn(pick), 125);

            Assert.Equal(Enumerable.Range(0, 125), levels.OrderBy(level => level));
        }

        [Fact]
        public void IfTheGameDrawsTheLavaBeforeItsTurn_ItDoesNotComeAgain()
        {
            List<int> levels = Play(Turn(pick: 8), 20, round => round == 3 ? Lava : 0);

            Assert.Equal(3, RoundOfTheLava(levels));
        }

        // Cada PC sorteia a própria vez, e só a do dono da sala vale.
        [Theory]
        [InlineData(8, 0, 6)]
        [InlineData(8, 7, 9)]
        [InlineData(1, 8, 3)]
        [InlineData(3, 0, 5)]
        public void WhoTakesOverTheRoom_KeepsTheLavaToOnce(int hostPick, int guestPick, int expected)
        {
            var played = new bool[125];
            var levels = new List<int>();
            Play(Turn(hostPick), 5, played, levels);
            Play(Turn(guestPick), 15, played, levels);

            Assert.Equal(expected, RoundOfTheLava(levels));
        }

        private static LavaTurn Turn(int pick)
        {
            return new LavaTurn((from, to) =>
            {
                Assert.Equal(9, to - from);
                return from + pick;
            });
        }

        // Falha se a lava não sair ou sair mais de uma vez.
        private static int RoundOfTheLava(List<int> levels)
        {
            Assert.Single(levels, Lava);
            return levels.IndexOf(Lava) + 1;
        }

        private static List<int> Play(LavaTurn turn, int rounds, Func<int, int> favorite = null)
        {
            var levels = new List<int>();
            Play(turn, rounds, new bool[125], levels, favorite);
            return levels;
        }

        // O sorteio do jogo, com a troca do mod: a partida abre na fase 0 e, no fim de cada rodada, marca a que acabou e tira outra. Aqui
        // sai a primeira que ainda não saiu, ou a que favorite pedir para a rodada.
        private static void Play(LavaTurn turn, int rounds, bool[] played, List<int> levels, Func<int, int> favorite = null)
        {
            for (int i = 0; i < rounds; i++)
            {
                int wanted = favorite?.Invoke(levels.Count + 1) ?? 0;
                int next = levels.Count > 0 && turn.IsNext(played, Lava) ? Lava : !played[wanted] ? wanted : Array.IndexOf(played, false);
                played[next] = true;
                levels.Add(next);
            }
        }
    }
}
