using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    // Os mapas de lava da fase 130 em diante, na ordem dos desenhos que lhes deram origem. LavaLayout os põe depois dos primeiros seis.
    internal static class LavaMoreMaps
    {
        // O jogo divide por estas medidas: uma cápsula tem 0,01 de lado reto, nunca 0.
        private const int Capsule = 1;

        public static LavaMap[] Create() => new[]
        {
            Seesaws(),
            Organ(),
            Wave(),
            Drifting(),
            Whale(),
            Press(),
            Countdown(),
            MusicalChairs(),
            Tide(),
            FerrisWheels(),
            ThinCrust(),
            Lungs(),
            Vents(),
            FireCurtain(),
            EmberRain(),
            Scales(),
            Lavafalls(),
            Belts(),
            Catapults(),
            Propeller(),
        };

        // Todo chão grande pende com o peso. As três colunas são firmes.
        private static LavaMap Seesaws()
        {
            return new LavaMap(
                "Gangorras",
                new[]
                {
                    new LavaRock(-4500, -300, 30, 680, 320, 0, 24, 135, 60),
                    new LavaRock(4500, -300, 30, 680, 320, 0, 24, 135, 60),
                    new LavaRock(-2100, -300, 1080, Capsule, 220, 0, 20, 175, 60),
                    new LavaRock(2100, -300, 1080, Capsule, 220, 0, 20, 175, 60),
                    new LavaRock(0, -600, 30, 380, 320, 0, 18, 55, 60),
                    new LavaRock(0, 1800, 780, Capsule, 220, 0, 17, 90, 60),
                    new LavaRock(-2400, 1300, 780, Capsule, 220, 0, 17, 90, 60),
                    new LavaRock(2400, 1300, 780, Capsule, 220, 0, 17, 90, 60),
                },
                new[]
                {
                    Point(-2100, 170), Point(2100, 170),
                    Point(-2400, 1770), Point(2400, 1770),
                    Point(0, 2270), Point(0, 350),
                    Point(-4500, 950), Point(4500, 950),
                },
                new LavaMotion(2, leans: true),
                new LavaMotion(3, leans: true),
                new LavaMotion(5, leans: true),
                new LavaMotion(6, leans: true),
                new LavaMotion(7, leans: true));
        }

        // Sete tubos que sobem e descem trocados: o vizinho que era degrau vira parede.
        private static LavaMap Organ()
        {
            var up = new DriftPlan(0, 1400, 300);
            var down = new DriftPlan(0, -1400, 300);

            return new LavaMap(
                "Órgão",
                new[]
                {
                    new LavaRock(-3900, -1700, 100, 1000, 300, 0, 33, 305, 40),
                    new LavaRock(1300, -1700, 100, 1000, 300, 0, 33, 305, 40),
                    new LavaRock(-1300, -1700, 100, 1000, 300, 0, 33, 305, 40),
                    new LavaRock(0, -300, 100, 1000, 300, 0, 33, 305, 40),
                    new LavaRock(-2600, -300, 100, 1000, 300, 0, 33, 305, 40),
                    new LavaRock(2600, -300, 100, 1000, 300, 0, 33, 305, 40),
                    new LavaRock(3900, -1700, 100, 1000, 300, 0, 33, 305, 40),
                    new LavaRock(0, 2000, 450, Capsule, 250, 0, 14, 40, 60),
                },
                new[]
                {
                    Point(-1300, -150), Point(1300, -150),
                    Point(-2600, 1250), Point(2600, 1250),
                    Point(0, 2500), Point(0, 1250),
                    Point(-3900, -150), Point(3900, -150),
                },
                new LavaMotion(0, drift: up),
                new LavaMotion(1, drift: up),
                new LavaMotion(2, drift: up),
                new LavaMotion(6, drift: up),
                new LavaMotion(3, drift: down),
                new LavaMotion(4, drift: down),
                new LavaMotion(5, drift: down));
        }

        // O chão afunda em sequência, das pontas para o meio.
        private static LavaMap Wave()
        {
            var ends = new DivePlan(firstWait: 360, wait: 540, sinking: 90, under: 60, rising: 90, deepest: 1050);
            var second = new DivePlan(firstWait: 480, wait: 540, sinking: 90, under: 60, rising: 90, deepest: 1050);
            var third = new DivePlan(firstWait: 600, wait: 540, sinking: 90, under: 60, rising: 90, deepest: 1050);
            var middle = new DivePlan(firstWait: 720, wait: 540, sinking: 90, under: 60, rising: 90, deepest: 1050);

            return new LavaMap(
                "Onda",
                new[]
                {
                    new LavaRock(-4350, -500, 275, Capsule, 300, 0, 14, 30, 60),
                    new LavaRock(4350, -500, 275, Capsule, 300, 0, 14, 30, 60),
                    new LavaRock(-2900, -500, 275, Capsule, 300, 0, 14, 30, 60),
                    new LavaRock(2900, -500, 275, Capsule, 300, 0, 14, 30, 60),
                    new LavaRock(-1450, -500, 275, Capsule, 300, 0, 14, 30, 60),
                    new LavaRock(1450, -500, 275, Capsule, 300, 0, 14, 30, 60),
                    new LavaRock(0, -500, 275, Capsule, 300, 0, 14, 30, 60),
                    new LavaRock(0, 1000, 300, Capsule, 250, 0, 12, 20, 60),
                },
                new[]
                {
                    Point(-1450, 50), Point(1450, 50),
                    Point(-2900, 50), Point(2900, 50),
                    Point(0, 1500), Point(0, 50),
                    Point(-4350, 50), Point(4350, 50),
                },
                new LavaMotion(0, dive: ends),
                new LavaMotion(1, dive: ends),
                new LavaMotion(2, dive: second),
                new LavaMotion(3, dive: second),
                new LavaMotion(4, dive: third),
                new LavaMotion(5, dive: third),
                new LavaMotion(6, dive: middle));
        }

        // Dois continentes se juntam no meio e se afastam. O andar do meio anda ao contrário.
        private static LavaMap Drifting()
        {
            return new LavaMap(
                "Deriva",
                new[]
                {
                    new LavaRock(-3200, -600, 1150, Capsule, 350, 0, 33, 390, 40),
                    new LavaRock(3200, -600, 1150, Capsule, 350, 0, 33, 390, 40),
                    new LavaRock(-1400, 700, 250, Capsule, 250, 0, 12, 20, 60),
                    new LavaRock(1400, 700, 250, Capsule, 250, 0, 12, 20, 60),
                    new LavaRock(0, 600, 350, Capsule, 250, 0, 13, 25, 60),
                    new LavaRock(0, 1900, 400, Capsule, 250, 0, 14, 35, 60),
                    new LavaRock(-2800, 1700, 350, Capsule, 250, 0, 13, 25, 60),
                    new LavaRock(2800, 1700, 350, Capsule, 250, 0, 13, 25, 60),
                },
                new[]
                {
                    Point(-1400, 1200), Point(1400, 1200),
                    Point(-2800, 2200), Point(2800, 2200),
                    Point(0, 2400), Point(0, 1100),
                    Point(-3200, 0), Point(3200, 0),
                },
                new LavaMotion(0, drift: new DriftPlan(1540, 0, 420)),
                new LavaMotion(1, drift: new DriftPlan(-1540, 0, 420)),
                new LavaMotion(2, drift: new DriftPlan(-2200, 0, 420)),
                new LavaMotion(3, drift: new DriftPlan(2200, 0, 420)));
        }

        // Uma pedra enorme, o melhor chão do mapa, que passa boa parte do tempo dentro da lava.
        private static LavaMap Whale()
        {
            return new LavaMap(
                "Baleia",
                new[]
                {
                    new LavaRock(-3400, -200, 80, 780, 320, 0, 29, 200, 50),
                    new LavaRock(3400, -200, 80, 780, 320, 0, 29, 200, 50),
                    new LavaRock(-2000, 1100, 150, Capsule, 250, 0, 10, 10, 60),
                    new LavaRock(2000, 1100, 150, Capsule, 250, 0, 10, 10, 60),
                    new LavaRock(0, -400, 1900, Capsule, 600, 0, 45, 1485, 40),
                    new LavaRock(0, 1700, 350, Capsule, 250, 0, 13, 25, 60),
                    new LavaRock(-4600, 1200, 100, Capsule, 250, 0, 10, 10, 60),
                    new LavaRock(4600, 1200, 100, Capsule, 250, 0, 10, 10, 60),
                },
                new[]
                {
                    Point(-3400, 1150), Point(3400, 1150),
                    Point(-2000, 1600), Point(2000, 1600),
                    Point(0, 2200), Point(0, 450),
                    Point(-4600, 1700), Point(4600, 1700),
                },
                new LavaMotion(4, dive: new DivePlan(firstWait: 480, wait: 360, sinking: 180, under: 360, rising: 150, deepest: 1450)));
        }

        // Tetos que descem sobre o chão e sobem de volta. Sempre sobra espaço para passar.
        private static LavaMap Press()
        {
            return new LavaMap(
                "Prensa",
                new[]
                {
                    new LavaRock(-3100, -600, 550, Capsule, 350, 0, 22, 105, 60),
                    new LavaRock(3100, -600, 550, Capsule, 350, 0, 22, 105, 60),
                    new LavaRock(-3100, 500, 600, Capsule, 300, 0, 20, 90, 60),
                    new LavaRock(3100, 500, 600, Capsule, 300, 0, 20, 90, 60),
                    new LavaRock(0, -700, 1150, Capsule, 350, 0, 33, 390, 40),
                    new LavaRock(0, 1500, 1000, Capsule, 300, 0, 26, 230, 50),
                    new LavaRock(-4600, 0, 20, 720, 280, 0, 21, 115, 60),
                    new LavaRock(4600, 0, 20, 720, 280, 0, 21, 115, 60),
                },
                new[]
                {
                    Point(-3100, 1050), Point(3100, 1050),
                    Point(-3100, 0), Point(3100, 0),
                    Point(0, 2050), Point(0, -100),
                    Point(-4600, 1250), Point(4600, 1250),
                },
                new LavaMotion(5, drift: new DriftPlan(0, -1200, 300)),
                new LavaMotion(2, drift: new DriftPlan(0, 1100, 300)),
                new LavaMotion(3, drift: new DriftPlan(0, 1100, 300)));
        }

        // Cada par de pedras afunda e não volta, de fora para dentro. Sobram a gangorra e a pedra do alto.
        private static LavaMap Countdown()
        {
            var ends = new DivePlan(firstWait: 600, sinking: 180, deepest: 1050);
            var second = new DivePlan(firstWait: 1200, sinking: 180, deepest: 1700);
            var third = new DivePlan(firstWait: 1800, sinking: 180, deepest: 2050);

            return new LavaMap(
                "Contagem final",
                new[]
                {
                    new LavaRock(-4420, -600, 200, Capsule, 400, 0, 18, 45, 60),
                    new LavaRock(4420, -600, 200, Capsule, 400, 0, 18, 45, 60),
                    new LavaRock(-3020, 100, 170, Capsule, 350, 0, 15, 30, 60),
                    new LavaRock(3020, 100, 170, Capsule, 350, 0, 15, 30, 60),
                    new LavaRock(0, 800, 650, Capsule, 250, 0, 17, 75, 60),
                    new LavaRock(0, 2000, 150, Capsule, 250, 0, 10, 10, 60),
                    new LavaRock(-1750, 500, 150, Capsule, 300, 0, 12, 20, 60),
                    new LavaRock(1750, 500, 150, Capsule, 300, 0, 12, 20, 60),
                },
                new[]
                {
                    Point(-1750, 1050), Point(1750, 1050),
                    Point(-3020, 700), Point(3020, 700),
                    Point(0, 2500), Point(0, 1300),
                    Point(-4420, 50), Point(4420, 50),
                },
                new LavaMotion(0, dive: ends),
                new LavaMotion(1, dive: ends),
                new LavaMotion(2, dive: second),
                new LavaMotion(3, dive: second),
                new LavaMotion(6, dive: third),
                new LavaMotion(7, dive: third),
                new LavaMotion(4, leans: true));
        }

        // O chão inteiro some ao mesmo tempo, e só ficam três lugares pequenos.
        private static LavaMap MusicalChairs()
        {
            var low = new DivePlan(firstWait: 480, wait: 480, sinking: 90, under: 120, rising: 90, deepest: 1000);
            var tall = new DivePlan(firstWait: 480, wait: 480, sinking: 90, under: 120, rising: 90, deepest: 1450);

            return new LavaMap(
                "Dança das cadeiras",
                new[]
                {
                    new LavaRock(-1800, -300, 30, 980, 320, 0, 30, 270, 50),
                    new LavaRock(1800, -300, 30, 980, 320, 0, 30, 270, 50),
                    new LavaRock(-3150, -600, 350, Capsule, 350, 0, 18, 55, 60),
                    new LavaRock(3150, -600, 350, Capsule, 350, 0, 18, 55, 60),
                    new LavaRock(0, -600, 750, Capsule, 350, 0, 26, 175, 50),
                    new LavaRock(0, 1600, 100, Capsule, 250, 0, 10, 10, 60),
                    new LavaRock(-4600, -400, 100, 300, 300, 0, 18, 45, 60),
                    new LavaRock(4600, -400, 100, 300, 300, 0, 18, 45, 60),
                },
                new[]
                {
                    Point(-1800, 1250), Point(1800, 1250),
                    Point(-3150, 0), Point(3150, 0),
                    Point(0, 2100), Point(0, 0),
                    Point(-4600, 450), Point(4600, 450),
                },
                new LavaMotion(2, dive: low),
                new LavaMotion(3, dive: low),
                new LavaMotion(4, dive: low),
                new LavaMotion(6, dive: tall),
                new LavaMotion(7, dive: tall));
        }

        // A lava sobe, engole o andar de baixo e depois o devolve.
        private static LavaMap Tide()
        {
            return new LavaMap(
                "Maré",
                new[]
                {
                    new LavaRock(-1650, -700, 900, Capsule, 350, 0, 29, 245, 50),
                    new LavaRock(1650, -700, 900, Capsule, 350, 0, 29, 245, 50),
                    new LavaRock(-3800, 250, 400, Capsule, 300, 0, 16, 45, 60),
                    new LavaRock(3800, 250, 400, Capsule, 300, 0, 16, 45, 60),
                    new LavaRock(0, 300, 200, Capsule, 300, 0, 13, 20, 60),
                    new LavaRock(0, 2000, 250, Capsule, 250, 0, 12, 20, 60),
                    new LavaRock(-2000, 1300, 350, Capsule, 250, 0, 13, 25, 60),
                    new LavaRock(2000, 1300, 350, Capsule, 250, 0, 13, 25, 60),
                },
                new[]
                {
                    Point(-3800, 800), Point(3800, 800),
                    Point(-2000, 1800), Point(2000, 1800),
                    Point(0, 2500), Point(0, 850),
                    Point(-1650, -100), Point(1650, -100),
                })
            {
                Hazard = LavaHazard.Tide,
            };
        }

        // Seis cabines dão voltas em duas rodas. As da mesma roda giram juntas, a 120 graus uma da outra.
        private static LavaMap FerrisWheels()
        {
            return new LavaMap(
                "Rodas-gigantes",
                new[]
                {
                    new LavaRock(-2600, 1800, 150, Capsule, 250, 0, 10, 10, 60),
                    new LavaRock(2600, 1800, 150, Capsule, 250, 0, 10, 10, 60),
                    new LavaRock(-1561, 0, 150, Capsule, 250, 0, 10, 10, 60),
                    new LavaRock(1561, 0, 150, Capsule, 250, 0, 10, 10, 60),
                    new LavaRock(0, -600, 250, Capsule, 350, 0, 16, 40, 60),
                    new LavaRock(0, 1400, 350, Capsule, 250, 0, 13, 25, 60),
                    new LavaRock(-3639, 0, 150, Capsule, 250, 0, 10, 10, 60),
                    new LavaRock(3639, 0, 150, Capsule, 250, 0, 10, 10, 60),
                },
                new[]
                {
                    Point(-1561, 500), Point(1561, 500),
                    Point(-2600, 2300), Point(2600, 2300),
                    Point(0, 1900), Point(0, 0),
                    Point(-3639, 500), Point(3639, 500),
                },
                new LavaMotion(0, orbit: new OrbitPlan(1200, 90, clockwise: false, ticks: 960)),
                new LavaMotion(2, orbit: new OrbitPlan(1200, 330, clockwise: false, ticks: 960)),
                new LavaMotion(6, orbit: new OrbitPlan(1200, 210, clockwise: false, ticks: 960)),
                new LavaMotion(1, orbit: new OrbitPlan(1200, 90, clockwise: true, ticks: 960)),
                new LavaMotion(3, orbit: new OrbitPlan(1200, 210, clockwise: true, ticks: 960)),
                new LavaMotion(7, orbit: new OrbitPlan(1200, 330, clockwise: true, ticks: 960)));
        }

        // Cinco pedras racham debaixo de quem está nelas. As outras três são firmes.
        private static LavaMap ThinCrust()
        {
            return new LavaMap(
                "Casca fina",
                new[]
                {
                    new LavaRock(-2100, -500, 1100, Capsule, 200, 0, 19, 165, 60),
                    new LavaRock(2100, -500, 1100, Capsule, 200, 0, 19, 165, 60),
                    new LavaRock(-2500, 800, 550, Capsule, 200, 0, 13, 40, 60),
                    new LavaRock(2500, 800, 550, Capsule, 200, 0, 13, 40, 60),
                    new LavaRock(0, -700, 50, Capsule, 400, 0, 15, 25, 60),
                    new LavaRock(0, 1400, 800, Capsule, 200, 0, 16, 85, 60),
                    new LavaRock(-4400, -400, 30, 580, 320, 0, 22, 105, 60),
                    new LavaRock(4400, -400, 30, 580, 320, 0, 22, 105, 60),
                },
                new[]
                {
                    Point(-2500, 1250), Point(2500, 1250),
                    Point(-2100, -50), Point(2100, -50),
                    Point(0, 1850), Point(0, -50),
                    Point(-4400, 750), Point(4400, 750),
                },
                new LavaMotion(0, crumbles: 1000),
                new LavaMotion(1, crumbles: 1000),
                new LavaMotion(2, crumbles: 2250),
                new LavaMotion(3, crumbles: 2250),
                new LavaMotion(5, crumbles: 2850));
        }

        // Metade das pedras incha enquanto a outra murcha.
        private static LavaMap Lungs()
        {
            return new LavaMap(
                "Pulmões",
                new[]
                {
                    new LavaRock(-1500, -600, 700, Capsule, 300, 0, 21, 115, 60),
                    new LavaRock(1500, -600, 700, Capsule, 300, 0, 21, 115, 60),
                    new LavaRock(-3800, -300, 100, Capsule, 300, 0, 11, 15, 60),
                    new LavaRock(3800, -300, 100, Capsule, 300, 0, 11, 15, 60),
                    new LavaRock(0, 500, 100, Capsule, 300, 0, 11, 15, 60),
                    new LavaRock(0, 2000, 200, Capsule, 250, 0, 11, 15, 60),
                    new LavaRock(-2500, 1400, 650, Capsule, 250, 0, 17, 75, 60),
                    new LavaRock(2500, 1400, 650, Capsule, 250, 0, 17, 75, 60),
                },
                new[]
                {
                    Point(-1500, -50), Point(1500, -50),
                    Point(-3800, 250), Point(3800, 250),
                    Point(0, 2500), Point(0, 1050),
                    Point(-2500, 1900), Point(2500, 1900),
                },
                new LavaMotion(0, swell: new SwellPlan(700, 100)),
                new LavaMotion(1, swell: new SwellPlan(700, 100)),
                new LavaMotion(2, swell: new SwellPlan(100, 550)),
                new LavaMotion(3, swell: new SwellPlan(100, 550)),
                new LavaMotion(4, swell: new SwellPlan(100, 700)),
                new LavaMotion(6, swell: new SwellPlan(650, 150)),
                new LavaMotion(7, swell: new SwellPlan(650, 150)));
        }

        // Dos vãos sai vapor, que joga para o alto em vez de matar. Não há gêiser.
        private static LavaMap Vents()
        {
            return new LavaMap(
                "Chaminés",
                new[]
                {
                    new LavaRock(-2100, -600, 350, Capsule, 350, 0, 18, 55, 60),
                    new LavaRock(2100, -600, 350, Capsule, 350, 0, 18, 55, 60),
                    new LavaRock(-4200, -600, 300, Capsule, 350, 0, 17, 45, 60),
                    new LavaRock(4200, -600, 300, Capsule, 350, 0, 17, 45, 60),
                    new LavaRock(0, -600, 250, Capsule, 350, 0, 16, 40, 60),
                    new LavaRock(0, 1400, 250, Capsule, 250, 0, 12, 20, 60),
                    new LavaRock(-2150, 1400, 350, Capsule, 250, 0, 13, 25, 60),
                    new LavaRock(2150, 1400, 350, Capsule, 250, 0, 13, 25, 60),
                },
                new[]
                {
                    Point(-2100, 0), Point(2100, 0),
                    Point(-4200, 0), Point(4200, 0),
                    Point(0, 1900), Point(0, 0),
                    Point(-2150, 1900), Point(2150, 1900),
                })
            {
                Hazard = LavaHazard.Vents,
            };
        }

        // Os gêiseres vêm em fila, em lugares fixos.
        private static LavaMap FireCurtain()
        {
            return new LavaMap(
                "Cortina de fogo",
                new[]
                {
                    new LavaRock(-2700, -600, 750, Capsule, 350, 0, 26, 175, 50),
                    new LavaRock(2700, -600, 750, Capsule, 350, 0, 26, 175, 50),
                    new LavaRock(-4600, -100, 80, 480, 320, 0, 22, 90, 60),
                    new LavaRock(4600, -100, 80, 480, 320, 0, 22, 90, 60),
                    new LavaRock(0, -700, 850, Capsule, 350, 0, 28, 220, 50),
                    new LavaRock(0, 1700, 450, Capsule, 250, 0, 14, 40, 60),
                    new LavaRock(-1500, 600, 450, Capsule, 250, 0, 14, 40, 60),
                    new LavaRock(1500, 600, 450, Capsule, 250, 0, 14, 40, 60),
                },
                new[]
                {
                    Point(-1500, 1100), Point(1500, 1100),
                    Point(-2700, 0), Point(2700, 0),
                    Point(0, 2200), Point(0, -100),
                    Point(-4600, 950), Point(4600, 950),
                })
            {
                Hazard = LavaHazard.Curtain,
            };
        }

        // Bolas de lava caem do céu, e as pedras servem de abrigo.
        private static LavaMap EmberRain()
        {
            return new LavaMap(
                "Chuva de brasa",
                new[]
                {
                    new LavaRock(-3100, -500, 950, Capsule, 350, 0, 30, 270, 50),
                    new LavaRock(3100, -500, 950, Capsule, 350, 0, 30, 270, 50),
                    new LavaRock(-1700, 1800, 200, Capsule, 250, 0, 11, 15, 60),
                    new LavaRock(1700, 1800, 200, Capsule, 250, 0, 11, 15, 60),
                    new LavaRock(0, -700, 950, Capsule, 350, 0, 30, 270, 50),
                    new LavaRock(0, 600, 550, Capsule, 250, 0, 16, 55, 60),
                    new LavaRock(-3100, 800, 400, Capsule, 250, 0, 14, 35, 60),
                    new LavaRock(3100, 800, 400, Capsule, 250, 0, 14, 35, 60),
                },
                new[]
                {
                    Point(-3100, 100), Point(3100, 100),
                    Point(-3100, 1300), Point(3100, 1300),
                    Point(0, 1100), Point(0, -100),
                    Point(-1700, 2300), Point(1700, 2300),
                })
            {
                Hazard = LavaHazard.Rain,
            };
        }

        // Dois pratos ligados: o que tem mais gente desce e o outro sobe.
        private static LavaMap Scales()
        {
            return new LavaMap(
                "Balança",
                new[]
                {
                    new LavaRock(-2550, 0, 1050, Capsule, 250, 0, 23, 200, 60),
                    new LavaRock(2550, 0, 1050, Capsule, 250, 0, 23, 200, 60),
                    new LavaRock(-4600, -500, 50, 400, 300, 0, 18, 55, 60),
                    new LavaRock(4600, -500, 50, 400, 300, 0, 18, 55, 60),
                    new LavaRock(0, -300, 60, 660, 340, 0, 27, 155, 50),
                    new LavaRock(0, 1900, 350, Capsule, 250, 0, 13, 25, 60),
                    new LavaRock(-2500, 1600, 300, Capsule, 250, 0, 12, 20, 60),
                    new LavaRock(2500, 1600, 300, Capsule, 250, 0, 12, 20, 60),
                },
                new[]
                {
                    Point(-2550, 500), Point(2550, 500),
                    Point(-2500, 2100), Point(2500, 2100),
                    Point(0, 2400), Point(0, 950),
                    Point(-4600, 450), Point(4600, 450),
                })
            {
                Pans = new[] { 0, 1 },
            };
        }

        // Duas quedas de lava dividem o mapa em três salas.
        private static LavaMap Lavafalls()
        {
            return new LavaMap(
                "Cachoeiras",
                new[]
                {
                    new LavaRock(-3000, -600, 750, Capsule, 350, 0, 26, 175, 50),
                    new LavaRock(3000, -600, 750, Capsule, 350, 0, 26, 175, 50),
                    new LavaRock(-4450, 600, 100, 100, 300, 0, 14, 20, 60),
                    new LavaRock(4450, 600, 100, 100, 300, 0, 14, 20, 60),
                    new LavaRock(0, -600, 650, Capsule, 350, 0, 24, 135, 60),
                    new LavaRock(0, 900, 500, Capsule, 250, 0, 15, 45, 60),
                    new LavaRock(-2700, 800, 400, Capsule, 250, 0, 14, 35, 60),
                    new LavaRock(2700, 800, 400, Capsule, 250, 0, 14, 35, 60),
                },
                new[]
                {
                    Point(-3000, 0), Point(3000, 0),
                    Point(-2700, 1300), Point(2700, 1300),
                    Point(0, 1400), Point(0, 0),
                    Point(-4450, 1250), Point(4450, 1250),
                })
            {
                Hazard = LavaHazard.Falls,
            };
        }

        // O chão anda e leva quem está nele, e de tempos em tempos inverte.
        private static LavaMap Belts()
        {
            return new LavaMap(
                "Esteiras",
                new[]
                {
                    new LavaRock(-2650, -600, 1180, Capsule, 320, 0, 31, 365, 40),
                    new LavaRock(2650, -600, 1180, Capsule, 320, 0, 31, 365, 40),
                    new LavaRock(-4600, 400, 50, 100, 300, 0, 13, 20, 60),
                    new LavaRock(4600, 400, 50, 100, 300, 0, 13, 20, 60),
                    new LavaRock(0, -600, 350, Capsule, 350, 0, 18, 55, 60),
                    new LavaRock(0, 1800, 450, Capsule, 250, 0, 14, 40, 60),
                    new LavaRock(-2100, 800, 850, Capsule, 250, 0, 20, 125, 60),
                    new LavaRock(2100, 800, 850, Capsule, 250, 0, 20, 125, 60),
                },
                new[]
                {
                    Point(-2650, -30), Point(2650, -30),
                    Point(-2100, 1300), Point(2100, 1300),
                    Point(0, 2300), Point(0, 0),
                    Point(-4600, 1050), Point(4600, 1050),
                },
                new LavaMotion(0, belt: BeltWay.Left),
                new LavaMotion(1, belt: BeltWay.Right),
                new LavaMotion(6, belt: BeltWay.Right),
                new LavaMotion(7, belt: BeltWay.Left));
        }

        // Quatro pedras jogam para o alto quem fica nelas.
        private static LavaMap Catapults()
        {
            return new LavaMap(
                "Catapultas",
                new[]
                {
                    new LavaRock(-1500, -600, 200, Capsule, 300, 0, 13, 20, 60),
                    new LavaRock(1500, -600, 200, Capsule, 300, 0, 13, 20, 60),
                    new LavaRock(-4300, -600, 200, Capsule, 300, 0, 13, 20, 60),
                    new LavaRock(4300, -600, 200, Capsule, 300, 0, 13, 20, 60),
                    new LavaRock(0, -600, 250, Capsule, 350, 0, 16, 40, 60),
                    new LavaRock(0, 1800, 650, Capsule, 250, 0, 17, 75, 60),
                    new LavaRock(-2900, 300, 300, Capsule, 300, 0, 15, 35, 60),
                    new LavaRock(2900, 300, 300, Capsule, 300, 0, 15, 35, 60),
                },
                new[]
                {
                    Point(-1500, -50), Point(1500, -50),
                    Point(-2900, 850), Point(2900, 850),
                    Point(0, 2300), Point(0, 0),
                    Point(-4300, -50), Point(4300, -50),
                },
                new LavaMotion(0, launches: true),
                new LavaMotion(1, launches: true),
                new LavaMotion(2, launches: true),
                new LavaMotion(3, launches: true));
        }

        // Uma pá gigante gira no meio do mapa.
        private static LavaMap Propeller()
        {
            return new LavaMap(
                "Hélice",
                new[]
                {
                    new LavaRock(-2300, -700, 250, Capsule, 350, 0, 16, 40, 60),
                    new LavaRock(2300, -700, 250, Capsule, 350, 0, 16, 40, 60),
                    new LavaRock(-4100, -300, 350, Capsule, 350, 0, 18, 55, 60),
                    new LavaRock(4100, -300, 350, Capsule, 350, 0, 18, 55, 60),
                    new LavaRock(0, 0, 1050, Capsule, 250, 0, 23, 200, 60),
                    new LavaRock(0, 1850, 400, Capsule, 250, 0, 14, 35, 60),
                    new LavaRock(-2450, 900, 350, Capsule, 250, 0, 13, 25, 60),
                    new LavaRock(2450, 900, 350, Capsule, 250, 0, 13, 25, 60),
                },
                new[]
                {
                    Point(-2300, -100), Point(2300, -100),
                    Point(-4100, 300), Point(4100, 300),
                    Point(0, 2350), Point(0, 500),
                    Point(-2450, 1400), Point(2450, 1400),
                },
                new LavaMotion(4, spins: true));
        }

        private static Vec2 Point(int x, int y) => LavaLayout.Point(x, y);
    }
}
