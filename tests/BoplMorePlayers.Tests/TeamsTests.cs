using BoplMorePlayers.Match;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class TeamsTests
    {
        [Theory]
        [InlineData(1, 1)]
        [InlineData(2, 3)]
        [InlineData(5, 7)]
        [InlineData(6, -1)]
        public void NthFree_SkipsTakenTeams(int n, int expected)
        {
            int[] taken = { 0, 2, 5 };

            Assert.Equal(expected, Teams.NthFree(n, 8, taken.Contains));
        }
    }
}
