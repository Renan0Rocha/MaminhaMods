using System.Collections.Generic;
using BoplFixedMath;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Os perigos que só alguns mapas de lava têm. Todos entram na simulação e nenhum desenha nada: quem os mostra é LavaSigns.
    internal static class LavaHazards
    {
        // Depois das pedras que se mexem (LavaMover) e antes do que nasce durante a partida.
        public const int Tide = 50000030;
        public const int Vents = 50000031;
        public const int Balance = 50000032;
        public const int Falls = 50000040;
        public const int Rain = 50000060;
        public const int Geysers = 50000100;

        public static void Create(Transform parent, LavaMap map, StickyRoundedRectangle[] grounds)
        {
            switch (map.Hazard)
            {
                case LavaHazard.Tide:
                    Add<LavaTide>(parent, "maré", Tide);
                    break;
                case LavaHazard.Vents:
                    Add<LavaVents>(parent, "vapor", Vents);
                    return;
                case LavaHazard.Falls:
                    Add<LavaFalls>(parent, "quedas de lava", Falls);
                    break;
                case LavaHazard.Rain:
                    Add<LavaRain>(parent, "chuva de lava", Rain);
                    break;
                case LavaHazard.Curtain:
                    GeyserRoute[] routes = GeyserRoute.Curtain();
                    for (int i = 0; i < routes.Length; i++)
                    {
                        LavaGeyser.Create(parent, new GeyserClock(routes[i]), Geysers + i * LavaGeyser.Numbers);
                    }

                    return;
            }

            LavaGeyser.Create(parent, new GeyserClock(), LavaGeyser.FirstHierarchyNumber);
            if (map.Pans != null)
            {
                Add<LavaBalance>(parent, "balança", Balance).Hold(grounds[map.Pans[0]], grounds[map.Pans[1]]);
            }
        }

        private static T Add<T>(Transform parent, string name, int number)
            where T : MonoUpdatable
        {
            var node = new GameObject(name);
            node.transform.SetParent(parent, false);
            T hazard = node.AddComponent<T>();
            hazard.HierarchyNumber = number;
            return hazard;
        }
    }

    // A lava sobe até engolir o andar de baixo, espera e desce.
    internal sealed class LavaTide : MonoUpdatable
    {
        public static readonly Fix Height = LavaLayout.Hundredths(1430);

        public HazardClock Clock { get; } = new HazardClock(first: 480, warning: 60, rising: 240, standing: 240, falling: 240, wait: 480);

        public override void Init()
        {
        }

        public override void UpdateSim(Fix SimDeltaTime)
        {
            if (!GameTime.IsTimeStopped())
            {
                Clock.Step(GameSessionHandler.HasGameEnded());
                LavaWater.Raise(Height * Clock.Level);
            }
        }

        private void Awake()
        {
            Updater.RegisterUpdatable(this);
        }

        // As outras fases têm água na altura de sempre.
        private void OnDestroy() => LavaWater.Raise(Fix.Zero);
    }

    // Jatos de vapor nos vãos, que levantam quem está no ar.
    internal sealed class LavaVents : MonoUpdatable
    {
        // Os dois vãos de dentro e os dois de fora se revezam.
        public static readonly Fix[] Places = { (Fix)10L, LavaLayout.Hundredths(3180) };
        public static readonly Fix HalfWidth = LavaLayout.Hundredths(260);

        // Solta um pouco antes de y = 20: o embalo leva até lá.
        private static readonly Fix top = (Fix)17L;
        private static readonly Fix push = (Fix)8L;
        private static readonly Fix fastest = (Fix)32L;

        public HazardClock[] Clocks { get; } =
        {
            new HazardClock(first: 180, warning: 60, rising: 1, standing: 118, falling: 1, wait: 180),
            new HazardClock(first: 360, warning: 60, rising: 1, standing: 118, falling: 1, wait: 180),
        };

        public override void Init()
        {
        }

        public override void UpdateSim(Fix SimDeltaTime)
        {
            if (GameTime.IsTimeStopped())
            {
                return;
            }

            bool noRound = GameSessionHandler.HasGameEnded();
            for (int i = 0; i < Clocks.Length; i++)
            {
                Clocks[i].Step(noRound);
                if (Clocks[i].Burns)
                {
                    Lift(Places[i]);
                }
            }
        }

        private static void Lift(Fix place)
        {
            foreach (MonoUpdatable item in Updater.updatables)
            {
                if (item is PlayerPhysics player && player != null && !player.IsDestroyed && player.isActiveAndEnabled && !player.IsGrounded()
                    && player.body != null && player.body.position.y < top && Fix.Abs(Fix.Abs(player.body.position.x) - place) < HalfWidth
                    && player.body.selfImposedVelocity.y < fastest)
                {
                    player.body.selfImposedVelocity.y = Fix.Min(fastest, player.body.selfImposedVelocity.y + push);
                }
            }
        }

        private void Awake()
        {
            Updater.RegisterUpdatable(this);
        }
    }

    // Duas quedas de lava que trancam o mapa em três salas.
    internal sealed class LavaFalls : MonoUpdatable
    {
        public static readonly Fix Place = LavaLayout.Hundredths(1450);
        public static readonly Fix HalfWidth = LavaLayout.Hundredths(250);

        private LavaBox[] boxes;

        public HazardClock Clock { get; } = new HazardClock(first: 300, warning: 60, rising: 15, standing: 270, falling: 15, wait: 360);

        // De onde a lava vem, acima de tudo.
        public static Fix Top => SceneBounds.BlastZone_YMax;

        public override void Init()
        {
        }

        public override void UpdateSim(Fix SimDeltaTime)
        {
            if (GameTime.IsTimeStopped())
            {
                return;
            }

            bool noRound = GameSessionHandler.HasGameEnded();
            Clock.Step(noRound);

            // Desce do alto e, no fim, acaba de cair pelo pé.
            Fix height = (Top - LavaWater.Base) * Clock.Level;
            Fix center = Clock.Stage == GeyserStage.Falling ? LavaWater.Base + height / (Fix)2L : Top - height / (Fix)2L;
            for (int i = 0; i < boxes.Length; i++)
            {
                if (height > Fix.One)
                {
                    boxes[i].Show(new Vec2(i == 0 ? -Place : Place, center), new Vec2(HalfWidth, height / (Fix)2L), !noRound);
                }
                else
                {
                    boxes[i].Hide();
                }
            }
        }

        private void Awake()
        {
            Updater.RegisterUpdatable(this);
            boxes = new LavaBox[2];
            for (int i = 0; i < boxes.Length; i++)
            {
                boxes[i] = new LavaBox(new GameObject("queda de lava"), transform, LavaHazards.Falls + 1 + i * LavaBox.Numbers);
            }
        }
    }

    // Bolas de lava que caem do céu e param na primeira pedra.
    internal class LavaRain : MonoUpdatable
    {
        public static readonly Fix Radius = LavaLayout.Hundredths(250);

        // Quanto a bola ainda queima depois de bater.
        private const int BurstTicks = 4;

        private static readonly Fix top = (Fix)46L;

        private RainClock clock;

        protected List<StickyRoundedRectangle> Rocks { get; } = new List<StickyRoundedRectangle>();

        public bool Warns => clock.Warns;

        // Uma acaba de cair antes de a quarta sair.
        public Ball[] Balls { get; private set; }

        public override void Init()
        {
        }

        public override void UpdateSim(Fix SimDeltaTime)
        {
            if (GameTime.IsTimeStopped())
            {
                return;
            }

            bool noRound = GameSessionHandler.HasGameEnded();
            MapConditions.FindRocks(Rocks);
            if (clock.Step(noRound, Updater.RandomInt, out int x))
            {
                foreach (Ball ball in Balls)
                {
                    if (!ball.Falls)
                    {
                        ball.Start(Aim(x));
                        break;
                    }
                }
            }

            foreach (Ball ball in Balls)
            {
                if (ball.Falls && ball.Step(GroundAt(ball.X, out StickyRoundedRectangle rock), noRound) && !noRound)
                {
                    Land(rock);
                }
            }
        }

        protected virtual RainClock NewClock() => RainClock.Embers();

        // Onde cai a bola do número sorteado, de -GeyserClock.Reach a GeyserClock.Reach.
        protected virtual Fix Aim(int drawn) => (Fix)(long)drawn;

        // Uma bola bateu na pedra, ou em nenhuma.
        protected virtual void Land(StickyRoundedRectangle rock)
        {
        }

        private Fix GroundAt(Fix x, out StickyRoundedRectangle hit)
        {
            Fix ground = LavaWater.Base;
            hit = null;
            foreach (StickyRoundedRectangle rock in Rocks)
            {
                if (Raycast.RayCastRoundedRect(new Vec2(x, top), Vec2.down, rock.rr.GetRoundedRect(), out Fix near, out _) && near >= Fix.Zero
                    && top - near > ground)
                {
                    ground = top - near;
                    hit = rock;
                }
            }

            return ground;
        }

        private void Awake()
        {
            Updater.RegisterUpdatable(this);
            clock = NewClock();
            Balls = new Ball[3];
            for (int i = 0; i < Balls.Length; i++)
            {
                Balls[i] = new Ball(new LavaBox(new GameObject("bola de lava"), transform, LavaHazards.Rain + 1 + i * LavaBox.Numbers), clock.FallTicks);
            }
        }

        internal sealed class Ball
        {
            private static readonly Vec2 half = new Vec2(Radius, Radius);

            private readonly LavaBox box;
            private readonly int fallTicks;
            private int tick;

            public Ball(LavaBox box, int fallTicks)
            {
                this.box = box;
                this.fallTicks = fallTicks;
            }

            public bool Falls { get; private set; }

            // Já bateu, e ainda queima no lugar.
            public bool Landed => Falls && tick >= fallTicks;

            public Fix X { get; private set; }

            public Fix Y { get; private set; }

            // Onde ela vai bater.
            public Fix Ground { get; private set; }

            public void Start(Fix x)
            {
                Falls = true;
                X = x;
                Y = top;
                tick = 0;
            }

            // Devolve se ela bateu neste passo.
            public bool Step(Fix ground, bool noRound)
            {
                tick++;
                if (tick > fallTicks + BurstTicks)
                {
                    Falls = false;
                    box.Hide();
                    return false;
                }

                // Para com o fundo na pedra: quem está embaixo dela fica a salvo.
                Ground = ground;
                Fix fallen = Fix.Min(Fix.One, (Fix)(long)tick / (Fix)(long)fallTicks);
                Y = top - (top - ground - Radius) * fallen * fallen;
                box.Show(new Vec2(X, Y), half, !noRound);
                return tick == fallTicks;
            }
        }
    }

    // Liga duas pedras como os pratos de uma balança (PanBalance).
    internal sealed class LavaBalance : MonoUpdatable
    {
        private readonly PanBalance balance = new PanBalance();
        private StickyRoundedRectangle left;
        private StickyRoundedRectangle right;

        public void Hold(StickyRoundedRectangle left, StickyRoundedRectangle right)
        {
            this.left = left;
            this.right = right;
        }

        public override void Init()
        {
        }

        public override void UpdateSim(Fix SimDeltaTime)
        {
            // Sem um dos pratos, o outro fica onde está.
            if (left == null || left.IsDestroyed || right == null || right.IsDestroyed || GameTime.IsTimeStopped())
            {
                return;
            }

            AnimateVelocity leftHome = left.GetComponent<AnimateVelocity>();
            AnimateVelocity rightHome = right.GetComponent<AnimateVelocity>();
            if (!leftHome.enabled || !rightHome.enabled)
            {
                return;
            }

            Fix leftBefore = balance.Left;
            Fix rightBefore = balance.Right;
            BalanceStage stage = balance.Stage;
            balance.Step(CountOn(left), CountOn(right), GameSessionHandler.HasGameEnded());
            leftHome.homePosition += new Vec2(Fix.Zero, balance.Left - leftBefore);
            rightHome.homePosition += new Vec2(Fix.Zero, balance.Right - rightBefore);
            if (balance.Stage == BalanceStage.Warning && stage != BalanceStage.Warning)
            {
                LavaMover.Warn((balance.Shakes(true) ? left : right).GetComponent<ShakablePlatform>());
            }
        }

        private static int CountOn(StickyRoundedRectangle rock)
        {
            int count = 0;
            foreach (Player player in PlayerHandler.Get().PlayerList())
            {
                count += LavaMover.Holds(rock, player) ? 1 : 0;
            }

            return count;
        }

        private void Awake()
        {
            Updater.RegisterUpdatable(this);
        }
    }
}
