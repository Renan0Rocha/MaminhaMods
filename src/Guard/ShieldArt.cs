using System;
using BoplMorePlayers.Maps;

namespace BoplMorePlayers.Guard
{
    // Os desenhos do escudo, no traço do jogo: cor lisa e contorno preto, como o arco e a broca. O verde puro vira a cor de cada jogador.
    internal static class ShieldArt
    {
        public const float PixelsPerUnit = 64f;

        // A parte desenhada, em unidades do jogo, contando do centro do personagem. O escudo fica do lado direito dele.
        public const float Left = 0.9f;
        public const float Width = 2.1f;
        public const float Height = 4.6f;

        // O ícone, no canto de baixo da folha dele.
        public const float IconPixelsPerUnit = 50f;
        public const int IconWidth = 170;
        public const int IconHeight = 146;

        // O jogo põe atrás de cada ícone um círculo na cor do time, e o tira da mesma folha do ícone, sempre deste lugar. As medidas são
        // as da folha do jogo, que tem o dobro do tamanho.
        private const int SheetSize = 1024;
        private const float CircleX = 84.75f;
        private const float CircleY = 953.3f;
        private const float CircleRadius = 52.25f;
        private const float CircleRim = 7f;

        // Em passos da partida: cada quadro da abertura dura três e, pronto, o escudo alterna dois desenhos quase iguais, como tudo no
        // jogo.
        public const int OpeningTicks = 9;
        private const int FrameTicks = 3;
        private const int IdleTicks = 8;
        private const int StruckTicks = 4;

        private static readonly Paint ink = Paint.Hex(0x000000);
        private static readonly Paint body = Paint.Hex(0x00FF00);
        private static readonly Paint struck = Paint.Hex(0xFFFFFF);

        // Os dois tons que o jogo usa nos ícones do que o personagem faz com o próprio corpo.
        private static readonly Paint yellow = Paint.Hex(0xF6F740);
        private static readonly Paint shade = Paint.Hex(0xCDD21E);

        private static readonly Paint rim = Paint.Hex(0x909090);

        // Um quadro da animação.
        public readonly struct Pose
        {
            // Onde fica o meio dele, a metade da largura e da altura, e quanto a barriga e as pontas se curvam.
            public readonly float Middle;
            public readonly float Half;
            public readonly float Tall;
            public readonly float Belly;
            public readonly float Bend;

            // O friso e o umbo só aparecem no escudo pronto: antes disso ele é só uma massa, como tudo o que o personagem faz.
            public readonly bool Finished;
            public readonly bool Struck;
            public readonly int Seed;

            public Pose(float middle, float half, float tall, float belly, float bend, bool finished, int seed, bool struck = false)
            {
                Middle = middle;
                Half = half;
                Tall = tall;
                Belly = belly;
                Bend = bend;
                Finished = finished;
                Seed = seed;
                Struck = struck;
            }
        }

        // Ele sai do corpo como uma bola, se estica, passa do ponto e volta. Depois vêm os dois desenhos do escudo pronto e o do golpe.
        public static readonly Pose[] Poses =
        {
            new Pose(1.5f, 0.34f, 0.5f, 0.1f, 0f, false, 1),
            new Pose(1.7f, 0.42f, 1.15f, 0.22f, 0.2f, false, 2),
            new Pose(1.95f, 0.26f, 2.12f, 0.2f, 0.17f, false, 3),
            new Pose(1.87f, 0.42f, 1.85f, 0.28f, 0.17f, true, 4),
            new Pose(1.87f, 0.42f, 1.85f, 0.28f, 0.17f, true, 9),
            new Pose(1.87f, 0.42f, 1.85f, 0.28f, 0.17f, true, 4, true),
        };

        // Qual das poses mostrar, há quantos passos ele abriu, quantos faltam e há quantos levou o último golpe. Fecha pelo mesmo
        // caminho da abertura, ainda protegendo: enquanto houver escudo na tela, ele vale.
        public static int Frame(int age, int left, int sinceHit)
        {
            const int Ready = OpeningTicks / FrameTicks;
            if (sinceHit >= 0 && sinceHit < StruckTicks)
            {
                return Poses.Length - 1;
            }

            int edge = Math.Max(0, Math.Min(age, left - 1)) / FrameTicks;
            return edge < Ready ? edge : Ready + age / IdleTicks % 2;
        }

        // Um domo visto de lado, com a beira perto do personagem e o umbo para fora.
        public static Picture Plate(Pose pose)
        {
            const float Pixel = 1f / PixelsPerUnit;
            return Picture.Draw((int)(Width * PixelsPerUnit), (int)(Height * PixelsPerUnit), (px, py) =>
            {
                float x = px * Pixel + Left;
                float y = py * Pixel - Height * 0.5f;

                // A mão treme um pouco, e a grossura do traço varia.
                float shake = (Noise.Smooth(x * 1.7f, y * 1.7f, pose.Seed) - 0.5f) * 0.05f;
                float line = 0.055f + (Noise.Smooth(x * 1.3f, y * 1.3f, pose.Seed + 50) - 0.5f) * 0.03f;

                float across = x - pose.Middle + pose.Bend * y * y;
                float dome = Oval(across, y, pose.Half + (across > 0f ? pose.Belly : 0f), pose.Tall) + shake;
                float shape = dome;
                float details = 9f;
                if (pose.Finished)
                {
                    float boss = Oval(across - (pose.Half + pose.Belly) * 0.78f, y, 0.3f, 0.4f) + shake;
                    float trim = across - 0.13f;
                    float frieze = Oval(trim, y, pose.Half * 0.8f + (trim > 0f ? pose.Belly * 0.9f : 0f), pose.Tall * 0.82f) + shake;
                    shape = Math.Min(dome, boss);
                    details = Math.Min(dome < 0f ? Math.Abs(boss) - 0.028f : 9f, boss > 0f ? Math.Abs(frieze) - 0.024f : 9f);
                }

                float filled = Cover(shape + line, Pixel) * (1f - Cover(details, Pixel));
                return Paint.Mix(ink, pose.Struck ? struck : body, filled).WithAlpha(Cover(shape, Pixel));
            });
        }

        public static Picture IconSheet() =>
            Picture.Draw(SheetSize, SheetSize, (x, y) => x < IconWidth && y < IconHeight ? Icon(x, y) : Circle(x - CircleX, y - CircleY));

        // Um escudo de frente, um pouco inclinado, sem contorno: do jeito e do tamanho dos ícones do jogo.
        private static Paint Icon(float px, float py)
        {
            const float Size = 0.94f;
            const float Pixel = 1f / (IconPixelsPerUnit * Size);
            const float Turn = 0.21f;
            float cos = (float)Math.Cos(Turn);
            float sin = (float)Math.Sin(Turn);
            float x = (px - IconWidth * 0.5f) * Pixel;
            float y = (py - IconHeight * 0.5f) * Pixel;
            (x, y) = (x * cos - y * sin, x * sin + y * cos);
            float shield = Crest(x, y);
            float boss = Length(x, y - 0.06f) - 0.21f;
            Paint color = Paint.Mix(yellow, shade, Cover(shield + 0.17f, Pixel) * (1f - Cover(boss, Pixel)));
            return color.WithAlpha(Cover(shield, Pixel));
        }

        // Branco com a beira cinza: o jogo multiplica pela cor do time.
        private static Paint Circle(float x, float y)
        {
            float edge = Length(x, y) - CircleRadius;
            return Paint.Mix(rim, struck, Cover(edge + CircleRim, 1f)).WithAlpha(Cover(edge, 1f));
        }

        // O contorno de um brasão: lados retos em cima, que se fecham em ponta embaixo.
        private static float Crest(float x, float y)
        {
            const float Corner = 0.16f;
            x = Math.Abs(x);
            float side = (y > 0.25f ? x - 0.7f : Length(x + 0.7f, y - 0.25f) - 1.4f) + Corner;
            float top = y - 0.8f + Corner;
            return Length(Math.Max(side, 0f), Math.Max(top, 0f)) + Math.Min(Math.Max(side, top), 0f) - Corner;
        }

        // Quanto do pixel fica do lado de dentro.
        private static float Cover(float distance, float pixel) => Curve.Clamp(0.5f - distance / pixel);

        private static float Length(float x, float y) => (float)Math.Sqrt(x * x + y * y);

        // A distância até a beira de uma elipse, quase exata perto dela. Negativa por dentro.
        private static float Oval(float x, float y, float a, float b)
        {
            float near = Length(x / a, y / b);
            float slope = Length(x / (a * a), y / (b * b));
            return slope < 0.00001f ? -Math.Min(a, b) : near * (near - 1f) / slope;
        }
    }
}
