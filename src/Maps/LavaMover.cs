using BoplFixedMath;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Faz uma pedra se mexer sozinha, conforme o LavaMotion dela: pender com o peso de quem está nela, passear de um lado para o outro e,
    // de tempos em tempos, tremer e mergulhar na lava. No jogo, andar ou pular não mexe com as plataformas: só explosões e habilidades empurram.
    //
    // Entra na simulação. Muda só o lugar e o ângulo para os quais a pedra volta sozinha, e por diferença, porque habilidades e a morte
    // súbita também os mudam. Quem está grudado por baixo pesa igual. Fica em um objeto à parte: a cópia que uma habilidade faz da
    // pedra não se mexe.
    internal sealed class LavaMover : MonoUpdatable
    {
        // Depois das partes do gêiser (LavaGeyser) e antes do que nasce durante a partida.
        private const int HierarchyPlace = 50000010;

        // Do meio do jogador à borda da pedra, contando quem cresceu um pouco.
        private static readonly Fix Touch = (Fix)2L;

        private static readonly Fix WarningSeconds = (Fix)(long)DivePlan.WarningTicks / (Fix)60L;
        private static readonly Fix WarningShake = LavaLayout.Hundredths(25);

        // Nulo no que a pedra não faz.
        private RockTilt tilt;
        private RockDive dive;
        private RockDrift drift;
        private StickyRoundedRectangle rock;
        private AnimateVelocity home;
        private ShakablePlatform shaker;

        public static void Create(Transform parent, StickyRoundedRectangle rock, LavaMotion motion)
        {
            var node = new GameObject("pedra que se mexe");
            node.transform.SetParent(parent, false);
            LavaMover mover = node.AddComponent<LavaMover>();
            mover.HierarchyNumber = HierarchyPlace + motion.Rock;
            mover.tilt = motion.Leans ? new RockTilt() : null;
            mover.dive = motion.Dive != null ? new RockDive(motion.Dive) : null;
            mover.drift = motion.Drift != null ? new RockDrift(motion.Drift) : null;
            mover.rock = rock;
            mover.home = rock.GetComponent<AnimateVelocity>();
            mover.shaker = rock.GetComponent<ShakablePlatform>();
        }

        public override void Init()
        {
        }

        public override void UpdateSim(Fix SimDeltaTime)
        {
            // Enquanto as pedras entram na tela, o jogo é que as leva, com esta parte desligada; no fim, ele as põe no lugar da cena. O que
            // elas andassem antes disso se perderia.
            if (rock == null || rock.IsDestroyed || !home.enabled || GameTime.IsTimeStopped())
            {
                return;
            }

            if (tilt != null)
            {
                Lean();
            }

            if (dive != null)
            {
                Dive();
            }

            if (drift != null)
            {
                Vec2 before = drift.Offset;
                drift.Step(GameSessionHandler.HasGameEnded());
                home.homePosition += drift.Offset - before;
            }
        }

        private void Dive()
        {
            Fix before = dive.Depth;
            DiveStage stage = dive.Stage;
            dive.Step(GameSessionHandler.HasGameEnded());
            home.homePosition += new Vec2(Fix.Zero, before - dive.Depth);

            // Uma habilidade que já esteja sacudindo a pedra continua.
            if (dive.Stage == DiveStage.Warning && stage != DiveStage.Warning && shaker.CurrentShakePriority == Fix.Zero)
            {
                shaker.AddShake(WarningSeconds, WarningShake);
            }
        }

        private void Lean()
        {
            Fix load = Fix.Zero;
            foreach (Player player in PlayerHandler.Get().PlayerList())
            {
                if (player.IsAlive && Vec2.Distance(rock.GetClosestPoint(player.Position), player.Position) < Touch)
                {
                    load += RockTilt.Place(Vec2.Dot(player.Position - rock.groundBody.position, rock.groundBody.right), rock.extents.x);
                }
            }

            home.homeRotation = (home.homeRotation + tilt.Step(load) + Fix.PiTimes2) % Fix.PiTimes2;
        }

        private void Awake()
        {
            Updater.RegisterUpdatable(this);
        }
    }
}
