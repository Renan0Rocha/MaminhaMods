using BoplMorePlayers.Room;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class LocalBoxRowTests
    {
        private const int BoxCount = 8;
        private const float Spacing = 800f;

        // Larguras de tela nas medidas do objeto que contém as vagas, cuja escala é 0,95. Nenhuma tela dá menos de 4096.
        private const float NormalScreen = 4096f / 0.95f;
        private const float UltrawideScreen = 5160f / 0.95f;

        // As 4 vagas do jogo ficam em x = 0, 800, 1600 e 2400.
        private readonly LocalBoxRow row = new LocalBoxRow(0f, 3 * Spacing, 4);

        [Theory]
        [InlineData("", 4)]
        [InlineData("1", 4)]
        [InlineData("1 2 3", 4)]
        [InlineData("1 2 3 4", 5)]
        [InlineData("1 2 3 4 5 6", 7)]
        [InlineData("1 2 3 4 5 6 7", 8)]
        [InlineData("1 2 3 4 5 6 7 8", 8)]
        public void Columns_ShowsOneFreeBoxAfterTheFirstFour(string taken, int expected)
        {
            Assert.Equal(expected, Columns(taken));
        }

        // Quem está mais à direita não muda de lugar quando alguém sai, e a vaga que ficou livre no meio basta.
        [Theory]
        [InlineData("1 3 4", 4)]
        [InlineData("1 2 4 5 6", 6)]
        [InlineData("8", 8)]
        public void Columns_GapCountsAsTheFreeBox(string taken, int expected)
        {
            Assert.Equal(expected, Columns(taken));
        }

        [Theory]
        [InlineData(NormalScreen)]
        [InlineData(UltrawideScreen)]
        public void FourColumns_StayWhereTheGamePutsThem(float screenWidth)
        {
            Assert.Equal(1f, row.Scale(4, screenWidth));
            for (int i = 0; i < 4; i++)
            {
                Assert.Equal(i * Spacing, row.X(i, 4, screenWidth), 2);
            }
        }

        [Theory]
        [InlineData(4, NormalScreen)]
        [InlineData(5, NormalScreen)]
        [InlineData(6, NormalScreen)]
        [InlineData(7, NormalScreen)]
        [InlineData(8, NormalScreen)]
        [InlineData(6, UltrawideScreen)]
        [InlineData(8, UltrawideScreen)]
        public void EveryColumn_FitsTheScreenWithoutOverlapping(int columns, float screenWidth)
        {
            // Uma vaga ocupa, no máximo, a distância original entre duas.
            float halfBox = Spacing * row.Scale(columns, screenWidth) / 2f;
            float screenLeft = 1.5f * Spacing - screenWidth / 2f;
            float edge = screenLeft;
            for (int i = 0; i < columns; i++)
            {
                float x = row.X(i, columns, screenWidth);
                Assert.True(x - halfBox >= edge - 0.01f, $"vaga {i + 1} de {columns} começa em {x - halfBox}, antes de {edge}");
                edge = x + halfBox;
            }

            float screenRight = screenLeft + screenWidth;
            Assert.True(edge <= screenRight, $"a última de {columns} termina em {edge}, depois da borda ({screenRight})");
            for (int i = columns; i < BoxCount; i++)
            {
                Assert.True(row.X(i, columns, screenWidth) - halfBox >= screenRight, $"a vaga {i + 1}, escondida, aparece com {columns} colunas");
            }
        }

        [Fact]
        public void Scale_ShrinksOnlyWhenTheRowNoLongerFits()
        {
            Assert.Equal(1f, row.Scale(5, NormalScreen));
            Assert.True(row.Scale(6, NormalScreen) < 1f);
            Assert.True(row.Scale(8, NormalScreen) < row.Scale(7, NormalScreen));
            Assert.Equal(1f, row.Scale(6, UltrawideScreen));
        }

        private int Columns(string taken)
        {
            HashSet<string> people = taken.Split(' ').ToHashSet();
            return row.Columns(BoxCount, index => people.Contains((index + 1).ToString()));
        }
    }
}
