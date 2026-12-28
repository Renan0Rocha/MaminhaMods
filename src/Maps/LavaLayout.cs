using System.Linq;
using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    // Uma pedra do mapa: retângulo de meias medidas HalfWidth x HalfHeight com os cantos arredondados por Radius, como as
    // plataformas do jogo. As medidas entram em centésimos.
    internal sealed class LavaRock
    {
        public readonly Vec2 Position;
        public readonly Fix Angle;
        public readonly Fix HalfWidth;
        public readonly Fix HalfHeight;
        public readonly Fix Radius;

        // Quanto ela resiste a ser empurrada e girada, e com que velocidade volta ao ângulo dela.
        public readonly Fix Mass;
        public readonly Fix MomentOfInertia;
        public readonly Fix RotationSpeed;

        public LavaRock(int x, int y, int halfWidth, int halfHeight, int radius, int angle, int mass, int momentOfInertia, int rotationSpeed)
        {
            Position = LavaLayout.Point(x, y);
            Angle = LavaLayout.Hundredths(angle);
            HalfWidth = LavaLayout.Hundredths(halfWidth);
            HalfHeight = LavaLayout.Hundredths(halfHeight);
            Radius = LavaLayout.Hundredths(radius);
            Mass = (Fix)(long)mass;
            MomentOfInertia = (Fix)(long)momentOfInertia;
            RotationSpeed = (Fix)(long)rotationSpeed;
        }
    }

    // Como uma pedra se mexe sozinha (LavaMover).
    internal sealed class LavaMotion
    {
        // O lugar dela em LavaMap.Rocks.
        public readonly int Rock;

        // Pende com o peso de quem está nela.
        public readonly bool Leans;

        // Quando mergulha na lava, ou nulo.
        public readonly DivePlan Dive;

        // Por onde passeia, ou nulo.
        public readonly DriftPlan Drift;

        // Em volta de que ponto gira, ou nulo.
        public readonly OrbitPlan Orbit;

        // Até onde cai, em centésimos, quando racha com quem está nela. Zero se é firme.
        public readonly int Crumbles;

        // Como incha e murcha, ou nulo.
        public readonly SwellPlan Swell;

        // Para que lado a superfície leva quem está nela.
        public readonly BeltWay Belt;

        // Joga para o alto quem fica nela.
        public readonly bool Launches;

        // Gira em volta de si mesma.
        public readonly bool Spins;

        public LavaMotion(int rock, bool leans = false, DivePlan dive = null, DriftPlan drift = null, OrbitPlan orbit = null,
            int crumbles = 0, SwellPlan swell = null, BeltWay belt = BeltWay.Still, bool launches = false, bool spins = false)
        {
            Orbit = orbit;
            Crumbles = crumbles;
            Swell = swell;
            Belt = belt;
            Launches = launches;
            Spins = spins;
            Drift = drift;
            Rock = rock;
            Leans = leans;
            Dive = dive;
        }
    }

    internal enum BeltWay
    {
        Still,
        Left,
        Right,
    }

    // O que há no mapa além da lava. Em todos, menos em Vents e em Curtain, sai também o gêiser sorteado.
    internal enum LavaHazard
    {
        None,

        // A lava sobe e desce.
        Tide,

        // Vapor que levanta, no lugar do gêiser.
        Vents,

        // Gêiseres em fila, no lugar do sorteado.
        Curtain,

        // Bolas de lava que caem do céu.
        Rain,

        // Quedas de lava que dividem o mapa.
        Falls,
    }

    // Um mapa de lava: onde fica cada pedra e onde nasce cada time.
    internal sealed class LavaMap
    {
        public readonly string Name;

        // Uma para cada plataforma de LavaLayout.ScenePlatforms, na mesma ordem.
        public readonly LavaRock[] Rocks;

        // Um pouco acima do chão. As fases do jogo só têm os 4 primeiros; aqui há um para cada um dos 8 times, na ordem que deixa os
        // dois lados iguais com 2, 4, 5, 6 ou 8 times.
        public readonly Vec2[] Spawns;

        // As pedras que não ficam paradas.
        public readonly LavaMotion[] Motions;

        public LavaHazard Hazard { get; set; }

        // As duas pedras que são os pratos de uma balança, ou nulo.
        public int[] Pans { get; set; }

        // A maior largura que a pedra chega a ter.
        public Fix WidestOf(int rock)
        {
            LavaMotion motion = Motions.FirstOrDefault(motion => motion.Rock == rock && motion.Swell != null);
            return motion != null ? motion.Swell.Widest : Rocks[rock].HalfWidth;
        }

        public LavaMap(string name, LavaRock[] rocks, Vec2[] spawns, params LavaMotion[] motions)
        {
            Motions = motions;
            Name = name;
            Rocks = rocks;
            Spawns = spawns;
        }
    }

    // Os mapas de lava. Para criar mais um, acrescente-o a Maps, sempre no fim: a posição dele na lista é o número da fase.
    //
    // Estes números entram na simulação e têm de sair iguais em todos os PCs. Por isso são inteiros convertidos para Fix, nunca
    // float. Os pesos seguem os das plataformas do jogo do mesmo tamanho. A lava fica na altura -11,3, e nenhuma pedra pode passar da
    // altura do gêiser (LavaGeyser.FullHeight).
    internal static class LavaLayout
    {
        // O jogo divide por estas medidas: uma cápsula tem 0,01 de lado reto, nunca 0.
        private const int Capsule = 1;

        // As plataformas da cena do jogo que viram as pedras, na ordem em que ela as lista.
        public static readonly string[] ScenePlatforms =
        {
            "BigCapsule (2)", "BigCapsule (3)", "smallCapsule (4)", "smallCapsule (5)",
            "smallCapsule (6)", "smallCapsule (3)", "smallCapsule", "BigRoundedRectangle",
        };

        // Duas ilhas quase na lava, com um vão no meio.
        private static readonly LavaMap Islands = new LavaMap(
            "Ilhas",
            new[]
            {
                // Colunas nas pontas, com o pé dentro da lava.
                new LavaRock(-4600, -600, Capsule, 600, 320, 0, 20, 80, 60),
                new LavaRock(4600, -600, Capsule, 600, 320, 0, 20, 80, 60),
                new LavaRock(3000, 750, 450, Capsule, 280, 0, 15, 50, 60),

                // A pedrinha do meio, por cima do vão.
                new LavaRock(0, 400, 220, Capsule, 240, 0, 14, 40, 60),

                // As duas ilhas encostam na lava e descem um pouco para o vão entre elas.
                new LavaRock(-1900, -800, 1050, Capsule, 440, -10, 40, 400, 40),
                new LavaRock(1900, -800, 1050, Capsule, 440, 10, 40, 400, 40),
                new LavaRock(-3000, 750, 450, Capsule, 280, 0, 15, 50, 60),
                new LavaRock(0, 1900, 500, Capsule, 300, 0, 18, 70, 60),
            },
            new[]
            {
                Point(-2000, -100), Point(2000, -100),
                Point(-3000, 1290), Point(3000, 1290),
                Point(0, 2460), Point(0, 900),
                Point(-4600, 580), Point(4600, 580),
            });

        // Degraus dos dois lados, que sobem até um topo pequeno. Por dentro, uma câmara com teto.
        private static readonly LavaMap Volcano = new LavaMap(
            "Vulcão",
            new[]
            {
                // O pé do vulcão, dentro da lava.
                new LavaRock(-4000, -800, 500, Capsule, 400, 0, 22, 110, 60),
                new LavaRock(4000, -800, 500, Capsule, 400, 0, 22, 110, 60),

                // Os degraus de baixo e os de cima.
                new LavaRock(-2400, 100, 500, Capsule, 300, 0, 18, 70, 60),
                new LavaRock(2400, 100, 500, Capsule, 300, 0, 18, 70, 60),
                new LavaRock(-1150, 900, 300, Capsule, 280, 0, 14, 45, 60),
                new LavaRock(1150, 900, 300, Capsule, 280, 0, 14, 45, 60),

                // O chão da câmara e o topo.
                new LavaRock(0, -600, 700, 200, 400, 0, 40, 400, 40),
                new LavaRock(0, 1800, 350, Capsule, 300, 0, 15, 55, 60),
            },
            new[]
            {
                Point(-2400, 660), Point(2400, 660),
                Point(-4000, -140), Point(4000, -140),
                Point(0, 2360), Point(0, 260),
                Point(-1150, 1440), Point(1150, 1440),
            });

        // Colunas finas de alturas diferentes, todas com o pé na lava, e a do meio partida em duas.
        private static readonly LavaMap Columns = new LavaMap(
            "Colunas",
            new[]
            {
                // As das pontas, de altura média.
                new LavaRock(-4300, -450, Capsule, 750, 300, 0, 21, 100, 60),
                new LavaRock(4300, -450, Capsule, 750, 300, 0, 21, 100, 60),

                // As baixas e as altas.
                new LavaRock(-2850, -800, Capsule, 380, 320, 0, 17, 55, 60),
                new LavaRock(2850, -800, Capsule, 380, 320, 0, 17, 55, 60),
                new LavaRock(-1400, -150, Capsule, 1070, 280, 0, 25, 210, 50),
                new LavaRock(1400, -150, Capsule, 1070, 280, 0, 25, 210, 50),

                // A partida: o toco e o pedaço que flutua por cima dele.
                new LavaRock(0, -850, Capsule, 330, 320, 0, 16, 50, 60),
                new LavaRock(0, 1500, Capsule, 320, 280, 0, 15, 50, 60),
            },
            new[]
            {
                Point(-1400, 1460), Point(1400, 1460),
                Point(-4300, 860), Point(4300, 860),
                Point(0, 2360), Point(0, 60),
                Point(-2850, 160), Point(2850, 160),
            });

        // Uma ponte entre dois paredões, que pende para o lado em que há mais gente e, de tempos em tempos, mergulha na lava.
        private static readonly LavaMap Bridge = new LavaMap(
            "Ponte",
            new[]
            {
                // Os paredões, dentro da lava.
                new LavaRock(-4200, -400, 300, 500, 350, 0, 40, 400, 40),
                new LavaRock(4200, -400, 300, 500, 350, 0, 40, 400, 40),

                // Um degrau baixo ao pé de cada um.
                new LavaRock(-2700, -900, 200, Capsule, 320, 0, 18, 60, 60),
                new LavaRock(2700, -900, 200, Capsule, 320, 0, 18, 60, 60),

                // A ponte, no alto.
                new LavaRock(0, 100, 1700, Capsule, 180, 0, 20, 250, 30),

                // Rampas que descem para o meio, e a pedra de cima.
                new LavaRock(-2700, 1200, 500, Capsule, 220, -45, 17, 80, 50),
                new LavaRock(2700, 1200, 500, Capsule, 220, 45, 17, 80, 50),
                new LavaRock(0, 1650, 700, Capsule, 260, 0, 22, 140, 50),
            },
            new[]
            {
                Point(-4200, 710), Point(4200, 710),

                // Na ponta alta de cada rampa, onde o chão é reto.
                Point(-3150, 1897), Point(3150, 1897),
                Point(0, 2170), Point(0, 540),
                Point(-2700, -320), Point(2700, -320),
            },
            new LavaMotion(4, leans: true, dive: new DivePlan(firstWait: 480, wait: 420, sinking: 150, under: 60, rising: 150, deepest: 1550)));

        // O chão da cratera, no meio dos paredões, afunda por partes: a do meio e as dos lados se revezam, 7,5 segundos cada.
        private static readonly DivePlan CraterCenter = new DivePlan(firstWait: 480, wait: 510, sinking: 120, under: 90, rising: 120, deepest: 850);
        private static readonly DivePlan CraterSides = new DivePlan(firstWait: 930, wait: 510, sinking: 120, under: 90, rising: 120, deepest: 850);

        private static readonly LavaMap Crater = new LavaMap(
            "Cratera",
            new[]
            {
                // Os paredões.
                new LavaRock(-4300, 0, 250, 1050, 350, 0, 45, 600, 40),
                new LavaRock(4300, 0, 250, 1050, 350, 0, 45, 600, 40),

                // As encostas, que descem para o meio.
                new LavaRock(-2600, 300, 500, Capsule, 250, -50, 18, 90, 50),
                new LavaRock(2600, 300, 500, Capsule, 250, 50, 18, 90, 50),

                // O chão, em três partes.
                new LavaRock(0, -750, 300, Capsule, 300, 0, 17, 60, 60),
                new LavaRock(-1550, -750, 350, Capsule, 300, 0, 18, 65, 60),
                new LavaRock(1550, -750, 350, Capsule, 300, 0, 18, 65, 60),

                // Uma bola de pedra que o vulcão cuspiu.
                new LavaRock(0, 1100, Capsule, Capsule, 450, 0, 20, 80, 60),
            },
            new[]
            {
                // Na ponta alta de cada encosta, onde o chão é reto.
                Point(-3039, 1050), Point(3039, 1050),
                Point(-4300, 1660), Point(4300, 1660),
                Point(0, 1810), Point(0, -190),
                Point(-1550, -190), Point(1550, -190),
            },
            new LavaMotion(4, dive: CraterCenter),
            new LavaMotion(5, dive: CraterSides),
            new LavaMotion(6, dive: CraterSides));

        // Ilhas pequenas e leves que nunca param: três andares deslizam para os lados, cada um no seu ritmo, e as do meio sobem e descem.
        private static readonly LavaMap Archipelago = new LavaMap(
            "Arquipélago",
            new[]
            {
                // O andar de baixo, rente à lava.
                new LavaRock(-1200, -900, 200, Capsule, 250, 0, 11, 28, 60),
                new LavaRock(1200, -900, 200, Capsule, 250, 0, 11, 28, 60),

                // O do meio e o de cima.
                new LavaRock(-3600, 200, 180, Capsule, 240, 0, 10, 25, 60),
                new LavaRock(3600, 200, 180, Capsule, 240, 0, 10, 25, 60),
                new LavaRock(-1400, 1100, 160, Capsule, 230, 0, 10, 24, 60),
                new LavaRock(1400, 1100, 160, Capsule, 230, 0, 10, 24, 60),

                // As que sobem e descem.
                new LavaRock(0, -700, 160, Capsule, 240, 0, 10, 24, 60),
                new LavaRock(0, 2000, 200, Capsule, 240, 0, 11, 28, 60),
            },
            new[]
            {
                Point(-3600, 700), Point(3600, 700),
                Point(-1400, 1590), Point(1400, 1590),
                Point(0, 2500), Point(0, -200),
                Point(-1200, -390), Point(1200, -390),
            },
            new LavaMotion(0, drift: new DriftPlan(-2200, 0, 300)),
            new LavaMotion(1, drift: new DriftPlan(2200, 0, 300)),
            new LavaMotion(2, drift: new DriftPlan(2000, 0, 360)),
            new LavaMotion(3, drift: new DriftPlan(-2000, 0, 360)),
            new LavaMotion(4, drift: new DriftPlan(-1800, 0, 420)),
            new LavaMotion(5, drift: new DriftPlan(1800, 0, 420)),
            new LavaMotion(6, drift: new DriftPlan(0, 1000, 300)),
            new LavaMotion(7, drift: new DriftPlan(0, -650, 360)));

        public static readonly LavaMap[] Maps = new[] { Islands, Volcano, Columns, Bridge, Crater, Archipelago }.Concat(LavaMoreMaps.Create()).ToArray();

        internal static Fix Hundredths(int value) => (Fix)(long)value / (Fix)100L;

        internal static Vec2 Point(int x, int y) => new Vec2(Hundredths(x), Hundredths(y));
    }
}
