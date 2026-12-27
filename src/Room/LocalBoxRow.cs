using System;

namespace BoplMorePlayers.Room
{
    // Contas da fileira de vagas da sala local, separadas da Unity para os testes de unidade. As medidas são as do objeto
    // que contém as vagas ("Rectangles"); com 4 colunas, o resultado é a posição original de cada uma.
    internal sealed class LocalBoxRow
    {
        // Folga em cada borda quando as vagas encolhem para caber, em fração da largura da tela.
        private const float Margin = 0.02f;

        private readonly float center;
        private readonly float spacing;

        public LocalBoxRow(float firstBox, float lastBox, int originalCount)
        {
            OriginalCount = originalCount;
            center = (firstBox + lastBox) / 2f;
            spacing = (lastBox - firstBox) / (originalCount - 1);
        }

        public int OriginalCount { get; }

        // As vagas originais aparecem sempre. As novas, só até a última ocupada, e há sempre uma livre à vista para o
        // próximo entrar.
        public int Columns(int boxCount, Func<int, bool> isTaken)
        {
            int columns = OriginalCount;
            bool freeInSight = false;
            for (int i = 0; i < boxCount; i++)
            {
                bool taken = isTaken(i);
                if (taken || !freeInSight)
                {
                    columns = Math.Max(columns, i + 1);
                    freeInSight |= !taken;
                }
            }

            return columns;
        }

        public float Scale(int columns, float screenWidth)
        {
            return Math.Min(1f, screenWidth * (1f - 2f * Margin) / (spacing * columns));
        }

        public float X(int index, int columns, float screenWidth)
        {
            // As escondidas esperam fora da tela, à direita, de onde entram deslizando.
            return index < columns
                ? center + (index - (columns - 1) / 2f) * spacing * Scale(columns, screenWidth)
                : center + screenWidth / 2f + spacing;
        }
    }
}
