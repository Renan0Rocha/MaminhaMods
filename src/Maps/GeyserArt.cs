using System;

namespace BoplMorePlayers.Maps
{
    // As partes do gêiser: a lava que corre no jato, em duas camadas, uma gota e uma bolha dela, o facho do aviso e um clarão redondo.
    internal static class GeyserArt
    {
        // Medidas das duas camadas do jato, em unidades da cena. Emendam em cima e embaixo, para correr sem parar.
        public const float FlowHeight = 28f;
        private const float FlowWidth = 7f;
        private const float FlowDetail = 36f;

        // Até onde a lava chega com certeza e até onde as pontas dela podem ir, contando do meio (0) à beira do desenho (1).
        public const float SolidEdge = 0.86f;
        private const float FarthestEdge = 0.98f;

        // Repetições do acaso na altura do desenho. Baixo e fino, para sair em fios compridos.
        private const int Period = 10;

        private static readonly Paint white = Paint.Hex(0xFFF6C4);
        private static readonly Paint yellow = Paint.Hex(0xFFCB40);
        private static readonly Paint orange = Paint.Hex(0xFF8418);
        private static readonly Paint red = Paint.Hex(0xE2440C);
        private static readonly Paint rim = Paint.Hex(0x7E1A0A);
        private static readonly Paint crust = Paint.Hex(0x4A1D18);

        // A lava grossa de fora: a beira irregular e escura, fios mais quentes e pedaços de crosta que ela arrasta.
        public static Picture DrawFlow(int seed)
        {
            return Draw((side, height) =>
            {
                float x = side * FlowWidth * 0.5f;
                float bend = Noise.Fractal(x * 0.6f + 5f, height, 2, seed, Period) - 0.5f;
                float inside = (Edge(side, height, seed + 10) - Math.Abs(side)) * FlowWidth * 0.5f;
                float thread = Noise.Fractal(x * 1.25f + bend * 1.8f + 5f, height, 3, seed + 20, Period);

                float heat = Curve.Step(0f, 2.6f, inside) * 0.42f + thread * 0.95f;
                Paint color = Paint.Mix(red, orange, Curve.Step(0.42f, 0.62f, heat));
                color = Paint.Mix(color, yellow, Curve.Step(0.72f, 0.88f, heat));
                color = Paint.Mix(color, white, Curve.Step(0.95f, 1.08f, heat));

                // A crosta anda entortada nas duas direções, senão os pedaços saem quadrados.
                float lean = Noise.Fractal(x * 1.4f + 5f, height * 2f, 2, seed + 60, Period * 2) - 0.5f;
                float piece = Noise.Fractal(x * 1.1f + bend * 3.2f + 9f, height * 2f + lean * 1.6f, 3, seed + 40, Period * 2);
                color = Paint.Mix(color, red, Curve.Step(0.62f, 0.68f, piece));
                color = Paint.Mix(color, crust, Curve.Step(0.68f, 0.72f, piece) * 0.92f);

                color = Paint.Mix(color, red, Curve.Step(0.5f, 0.2f, inside));
                color = Paint.Mix(color, rim, Curve.Step(0.2f, 0.1f, inside));
                return color.WithAlpha(Curve.Step(0f, 0.05f, inside));
            });
        }

        // O meio, tão quente que é quase branco. Vai na frente e corre mais depressa.
        public static Picture DrawCore(int seed)
        {
            return Draw((side, height) =>
            {
                float x = side * FlowWidth * 0.5f;
                float bend = Noise.Fractal(x * 0.6f + 5f, height, 3, seed, Period) - 0.5f;
                float thread = Noise.Fractal(x * 1.7f + bend * 3.4f + 5f, height + bend, 3, seed + 20, Period);
                float light = thread + 0.3f * (1f - Math.Abs(side) * 2.2f);
                Paint color = Paint.Mix(Paint.Mix(orange, yellow, Curve.Step(0.6f, 0.66f, light)), white, Curve.Step(0.69f, 0.78f, light));
                return color.WithAlpha(Curve.Step(0.56f, 0.63f, light) * Curve.Step(0.8f, 0.55f, Math.Abs(side)));
            });
        }

        // Uma gota de cauda comprida, com a cabeça à esquerda: é para esse lado que a Unity acha que a partícula voa.
        public static Picture DrawDrop()
        {
            const int Size = 96;
            const int Beads = 28;
            const float Head = 0.4f;
            return Picture.Draw(Size, Size, (column, row) =>
            {
                float x = column / Size;
                float y = row / Size - 0.5f;

                // Contas em fila, cada vez menores: a gota é tudo o que alguma delas cobre.
                float inside = -1f;
                for (int bead = 0; bead < Beads; bead++)
                {
                    float back = bead / (Beads - 1f);
                    inside = Math.Max(inside, Head * (1f - back) - Length(x - Curve.Mix(Head + 0.03f, 0.98f, back), y));
                }

                Paint color = Paint.Mix(rim, red, Curve.Step(0.02f, 0.05f, inside));
                color = Paint.Mix(color, orange, Curve.Step(0.06f, 0.11f, inside));
                color = Paint.Mix(color, yellow, Curve.Step(0.14f, 0.2f, inside));
                color = Paint.Mix(color, white, Curve.Step(0.24f, 0.31f, inside));
                return color.WithAlpha(Curve.Step(0f, 0.02f, inside));
            });
        }

        // Uma bolha da lava, vista de lado: a película deixa ver um pouco de trás, e a parte de baixo some dentro do mar.
        public static Picture DrawBubble()
        {
            const int Size = 96;
            return Picture.Draw(Size, Size, (column, row) =>
            {
                float x = column * 2f / Size - 1f;
                float y = row * 2f / Size - 1f;
                float inside = 0.82f - Length(x, y + 0.12f);
                Paint color = Paint.Mix(rim, red, Curve.Step(0.03f, 0.08f, inside));
                color = Paint.Mix(color, orange, Curve.Step(0.1f, 0.24f, inside));
                color = Paint.Mix(color, yellow, Curve.Step(0.3f, 0.75f, inside) * 0.75f);

                // O brilho de cima.
                float shine = Curve.Step(0.22f, 0.12f, Length(x + 0.26f, (y - 0.3f) * 1.7f));
                color = Paint.Mix(color, white, shine);
                float film = Curve.Mix(1f, 0.72f, Curve.Step(0.1f, 0.5f, inside));
                return color.WithAlpha(Curve.Step(0f, 0.03f, inside) * film * Curve.Step(-0.75f, -0.2f, y));
            });
        }

        // O facho de luz que mostra por onde o jato vai passar, visto de lado: mais forte nas beiras, para se saber onde acaba.
        public static Picture DrawBeam()
        {
            const int Size = 128;
            return Picture.Draw(Size, Size, (column, row) =>
            {
                float side = Math.Abs(column * 2f / Size - 1f);
                float edge = (side - 0.88f) / 0.045f;
                float light = 0.5f * Curve.Step(0.97f, 0.86f, side) + 0.5f * (float)Math.Exp(-edge * edge);
                float height = row / Size;
                return new Paint(1f, 1f, 1f, light * Curve.Step(1f, 0.72f, height) * Curve.Step(0f, 0.04f, height) * (1f - 0.35f * height));
            });
        }

        // Um clarão redondo, que some antes da beira do desenho.
        public static Picture DrawGlow()
        {
            const int Size = 128;
            return Picture.Draw(Size, Size, (column, row) =>
            {
                float distance = Length(column * 2f / Size - 1f, row * 2f / Size - 1f);
                return new Paint(1f, 1f, 1f, (float)Math.Exp(-distance * distance * 4.5f) * Curve.Step(1f, 0.6f, distance));
            });
        }

        // side vai de -1 a 1; height conta as repetições do acaso.
        private static Picture Draw(Func<float, float, Paint> colorAt)
        {
            const int Width = (int)(FlowWidth * FlowDetail);
            const int Height = (int)(FlowHeight * FlowDetail);
            return Picture.Draw(Width, Height, (column, row) => colorAt(column * 2f / Width - 1f, row / Height * Period));
        }

        // Cada lado tem as próprias pontas.
        private static float Edge(float side, float height, int seed)
        {
            float ragged = Noise.Fractal(side < 0f ? 0.5f : 4.5f, height * 2f, 3, seed, Period * 2);
            return Curve.Mix(SolidEdge, FarthestEdge, Curve.Step(0.2f, 0.8f, ragged));
        }

        private static float Length(float x, float y) => (float)Math.Sqrt(x * x + y * y);
    }
}
