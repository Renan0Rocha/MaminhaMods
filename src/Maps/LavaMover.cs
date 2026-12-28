using System.Collections.Generic;
using BoplFixedMath;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Faz uma pedra se mexer sozinha, conforme o LavaMotion dela. No jogo, andar ou pular não mexe com as plataformas: só explosões e
    // habilidades empurram.
    //
    // Entra na simulação. Muda só o lugar e o ângulo para os quais a pedra volta sozinha, e por diferença, porque habilidades e a morte
    // súbita também os mudam. Quem está grudado por baixo pesa igual. Fica em um objeto à parte: a cópia que uma habilidade faz da
    // pedra não se mexe.
    internal sealed class LavaMover : MonoUpdatable
    {
        // Depois das partes do gêiser (LavaGeyser) e antes do que nasce durante a partida.
        private const int HierarchyPlace = 50000010;

        // Do meio do jogador à borda da pedra, contando quem cresceu um pouco.
        private static readonly Fix touch = (Fix)2L;

        private static readonly Fix warningSeconds = (Fix)(long)DivePlan.WarningTicks / (Fix)60L;
        private static readonly Fix warningShake = LavaLayout.Hundredths(25);

        private readonly List<PlayerPhysics> riders = new List<PlayerPhysics>();

        // Nulo no que a pedra não faz.
        private RockTilt tilt;
        private RockDive dive;
        private RockDrift drift;
        private RockOrbit orbit;
        private AnimateVelocity home;
        private ShakablePlatform shaker;

        // Lidos também por quem desenha.
        internal StickyRoundedRectangle Rock { get; private set; }

        // As medidas com que ela nasceu.
        internal LavaRock Shape { get; private set; }

        internal RockCrumble Crumble { get; private set; }

        internal RockSwell Swell { get; private set; }

        internal RockBelt Belt { get; private set; }

        internal RockLaunch Launch { get; private set; }

        internal RockSpin Spin { get; private set; }

        // Para onde a pedra volta sozinha.
        internal Vec2 Home => home.homePosition;

        public static void Create(Transform parent, StickyRoundedRectangle rock, LavaRock shape, LavaMotion motion)
        {
            var node = new GameObject("pedra que se mexe");
            node.transform.SetParent(parent, false);
            LavaMover mover = node.AddComponent<LavaMover>();
            mover.HierarchyNumber = HierarchyPlace + motion.Rock;
            mover.tilt = motion.Leans ? new RockTilt() : null;
            mover.dive = motion.Dive != null ? new RockDive(motion.Dive) : null;
            mover.drift = motion.Drift != null ? new RockDrift(motion.Drift) : null;
            mover.orbit = motion.Orbit != null ? new RockOrbit(motion.Orbit) : null;
            mover.Crumble = motion.Crumbles > 0 ? new RockCrumble(motion.Crumbles) : null;
            mover.Swell = motion.Swell != null ? new RockSwell(motion.Swell) : null;
            mover.Belt = motion.Belt != BeltWay.Still ? new RockBelt(motion.Belt == BeltWay.Right) : null;
            mover.Launch = motion.Launches ? new RockLaunch() : null;
            mover.Spin = motion.Spins ? new RockSpin() : null;
            mover.Rock = rock;
            mover.Shape = shape;
            mover.home = rock.GetComponent<AnimateVelocity>();
            mover.shaker = rock.GetComponent<ShakablePlatform>();
        }

        // Alguém está nela ou logo em cima.
        internal static bool Holds(StickyRoundedRectangle rock, Player player) =>
            player.IsAlive && Vec2.Distance(rock.GetClosestPoint(player.Position), player.Position) < touch;

        // Treme por 1 segundo. Uma habilidade que já esteja sacudindo a pedra continua.
        internal static void Warn(ShakablePlatform shaker)
        {
            if (shaker.CurrentShakePriority == Fix.Zero)
            {
                shaker.AddShake(warningSeconds, warningShake);
            }
        }

        public override void Init()
        {
        }

        public override void UpdateSim(Fix SimDeltaTime)
        {
            // Enquanto as pedras entram na tela, o jogo é que as leva, com esta parte desligada; no fim, ele as põe no lugar da cena. O que
            // elas andassem antes disso se perderia.
            if (Rock == null || Rock.IsDestroyed || !home.enabled || GameTime.IsTimeStopped())
            {
                return;
            }

            bool noRound = GameSessionHandler.HasGameEnded();
            if (tilt != null)
            {
                Lean();
            }

            if (dive != null)
            {
                Dive(noRound);
            }

            if (drift != null)
            {
                Vec2 before = drift.Offset;
                drift.Step(noRound);
                home.homePosition += drift.Offset - before;
            }

            if (orbit != null)
            {
                Vec2 before = orbit.Offset;
                orbit.Step(noRound);
                home.homePosition += orbit.Offset - before;
            }

            if (Spin != null)
            {
                bool warned = Spin.Warns;
                Turn(Spin.Step(noRound));
                if (Spin.Warns && !warned)
                {
                    Warn(shaker);
                }
            }

            if (Swell != null)
            {
                Resize(noRound);
            }

            if (Belt != null)
            {
                Belt.Step(noRound);
                Carry(noRound ? Fix.Zero : Belt.Speed, SimDeltaTime);
            }

            if (Launch != null)
            {
                Throw(noRound);
            }

            if (Crumble != null)
            {
                Break(noRound);
            }
        }

        private void Dive(bool noRound)
        {
            Fix before = dive.Depth;
            DiveStage stage = dive.Stage;
            dive.Step(noRound);
            Raise(before - dive.Depth);
            if (dive.Stage == DiveStage.Warning && stage != DiveStage.Warning)
            {
                Warn(shaker);
            }
        }

        private void Lean()
        {
            Fix load = Fix.Zero;
            foreach (Player player in PlayerHandler.Get().PlayerList())
            {
                if (Holds(Rock, player))
                {
                    load += RockTilt.Place(Vec2.Dot(player.Position - Rock.groundBody.position, Rock.groundBody.right), Rock.extents.x);
                }
            }

            Turn(tilt.Step(load));
        }

        // Quem está em cima fica onde está. O jogo guarda o lugar de cada um como uma parte da volta da pedra, que muda com o tamanho.
        private void Resize(bool noRound)
        {
            Fix before = Swell.HalfWidth;
            bool warned = Swell.WarnsShrink;
            Swell.Step(noRound);
            if (Swell.WarnsShrink && !warned)
            {
                Warn(shaker);
            }

            if (Swell.HalfWidth == before)
            {
                return;
            }

            FindRiders();
            Rock.rr.SetExtents(new Vec2(Swell.HalfWidth * Rock.rr.Scale, Rock.rr.CalcExtents().y));
            Rock.UpdateBounds();
            foreach (PlayerPhysics rider in riders)
            {
                rider.LocalPlatformPos = Rock.LocalPlayerPosFromPos(rider.body.position, rider.radius);
            }

            foreach (IPlatformAttachable thing in Rock.GetComponentsInChildren<IPlatformAttachable>())
            {
                thing.RepositionOnParent();
            }
        }

        private void Carry(Fix speed, Fix seconds)
        {
            FindRiders();
            foreach (PlayerPhysics rider in riders)
            {
                rider.LocalPlatformPos = Rock.moveAlongSurface(rider.body, rider.radius, speed, seconds, rider.LocalPlatformPos);
            }
        }

        // O jogo já sabe soltar todos de uma pedra com um empurrão, e tira cada um da habilidade em que estiver.
        private void Throw(bool noRound)
        {
            FindRiders();
            Fix before = Launch.Offset;
            bool fired = Launch.Step(riders.Count > 0, noRound);
            Raise(Launch.Offset - before);
            if (fired)
            {
                PlayerPhysics first = riders[0];
                Rock.DropAllAttachedPlayers(-1, RockLaunch.SpeedFor(RockLaunch.Height, first.gravity_accel * first.gravity_modifier, first.gravity_maxFallSpeed));
            }
        }

        private void Break(bool noRound)
        {
            FindRiders();
            int worn = Crumble.Worn;
            Fix before = Crumble.Depth;
            CrumbleStage stage = Crumble.Stage;
            Crumble.Step(riders.Count > 0, noRound);
            Raise(before - Crumble.Depth);
            if (Crumble.Worn != worn && Crumble.Worn == RockCrumble.ShakesAt)
            {
                Warn(shaker);
            }

            if (Crumble.Stage != CrumbleStage.Solid)
            {
                if (stage == CrumbleStage.Solid)
                {
                    Rock.DropAllAttachedPlayers(-1, Fix.Zero);
                }

                // Atravessa as pedras de baixo, em vez de parar em cima delas. Desligada, a física do jogo não a move: vai daqui. E tem de
                // ser a cada passo, porque o jogo a religa quando alguém ainda anda nela.
                Rock.rr.enabled = false;
                Rock.groundBody.velocity = Vec2.zero;
                Rock.groundBody.position = home.homePosition;
            }
            else if (stage != CrumbleStage.Solid)
            {
                // Quem estiver no lugar dela fica em cima, em vez de ser esmagado.
                Rock.rr.enabled = true;
                Rock.pickupPlayerFrames = 10;
            }
        }

        private void Raise(Fix height) => home.homePosition += new Vec2(Fix.Zero, height);

        private void Turn(Fix angle) => home.homeRotation = (home.homeRotation + angle + Fix.PiTimes2) % Fix.PiTimes2;

        // Todos os que estão grudados nela, na ordem da simulação.
        private void FindRiders()
        {
            riders.Clear();
            foreach (MonoUpdatable item in Updater.updatables)
            {
                if (item is PlayerPhysics rider && rider != null && !rider.IsDestroyed && rider.isActiveAndEnabled && rider.IsGrounded()
                    && rider.attachedGround == Rock && rider.body != null)
                {
                    riders.Add(rider);
                }
            }
        }

        private void Awake()
        {
            Updater.RegisterUpdatable(this);
        }
    }
}
