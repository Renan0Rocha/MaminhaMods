using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    // Uma pedra do mapa: retângulo de meias medidas HalfWidth x HalfHeight com os cantos arredondados por Radius, como as
    // plataformas do jogo. As medidas entram em centésimos.
    internal sealed class LavaRock
    {
        // Nome da plataforma da cena do jogo que vira esta pedra.
        public readonly string SceneName;
        public readonly Vec2 Position;
        public readonly Fix Angle;
        public readonly Fix HalfWidth;
        public readonly Fix HalfHeight;
        public readonly Fix Radius;

        // Quanto ela resiste a ser empurrada e girada, e com que velocidade volta ao ângulo dela.
        public readonly Fix Mass;
        public readonly Fix MomentOfInertia;
        public readonly Fix RotationSpeed;

        public LavaRock(string sceneName, int x, int y, int halfWidth, int halfHeight, int radius, int angle, int mass, int momentOfInertia, int rotationSpeed)
        {
            SceneName = sceneName;
            Position = new Vec2(LavaLayout.Hundredths(x), LavaLayout.Hundredths(y));
            Angle = LavaLayout.Hundredths(angle);
            HalfWidth = LavaLayout.Hundredths(halfWidth);
            HalfHeight = LavaLayout.Hundredths(halfHeight);
            Radius = LavaLayout.Hundredths(radius);
            Mass = (Fix)(long)mass;
            MomentOfInertia = (Fix)(long)momentOfInertia;
            RotationSpeed = (Fix)(long)rotationSpeed;
        }
    }

    // Onde fica cada pedra do mapa de lava, na ordem em que a cena do jogo lista as plataformas dela.
    //
    // Estes números entram na simulação e têm de sair iguais em todos os PCs. Por isso são inteiros convertidos para Fix, nunca
    // float. Os pesos seguem os das plataformas do jogo do mesmo tamanho.
    internal static class LavaLayout
    {
        // O jogo divide por estas medidas: uma cápsula tem 0,01 de lado reto, nunca 0.
        private const int Capsule = 1;

        public static readonly LavaRock[] Rocks =
        {
            // Colunas nas pontas, com o pé dentro da lava.
            new LavaRock("BigCapsule (2)", -4600, -600, Capsule, 600, 320, 0, 20, 80, 60),
            new LavaRock("BigCapsule (3)", 4600, -600, Capsule, 600, 320, 0, 20, 80, 60),
            new LavaRock("smallCapsule (4)", 3000, 750, 450, Capsule, 280, 0, 15, 50, 60),

            // A pedrinha do meio, por cima do vão.
            new LavaRock("smallCapsule (5)", 0, 400, 220, Capsule, 240, 0, 14, 40, 60),

            // As duas ilhas encostam na lava e descem um pouco para o vão entre elas.
            new LavaRock("smallCapsule (6)", -1900, -800, 1050, Capsule, 440, -10, 40, 400, 40),
            new LavaRock("smallCapsule (3)", 1900, -800, 1050, Capsule, 440, 10, 40, 400, 40),
            new LavaRock("smallCapsule", -3000, 750, 450, Capsule, 280, 0, 15, 50, 60),
            new LavaRock("BigRoundedRectangle", 0, 1900, 500, Capsule, 300, 0, 18, 70, 60),
        };

        // Onde nasce cada time, um pouco acima do chão. As fases do jogo só têm os 4 primeiros; aqui há um para cada um dos 8, na
        // ordem que deixa os dois lados iguais com 2, 4, 5, 6 ou 8 times.
        public static readonly Vec2[] Spawns =
        {
            Point(-2000, -100), Point(2000, -100),
            Point(-3000, 1290), Point(3000, 1290),
            Point(0, 2460), Point(0, 900),
            Point(-4600, 580), Point(4600, 580),
        };

        internal static Fix Hundredths(int value) => (Fix)(long)value / (Fix)100L;

        private static Vec2 Point(int x, int y) => new Vec2(Hundredths(x), Hundredths(y));
    }
}
