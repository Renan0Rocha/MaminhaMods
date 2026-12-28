using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    // A volta de uma pedra em torno de um ponto, como a cabine de uma roda-gigante.
    internal sealed class OrbitPlan
    {
        public readonly Fix Radius;

        // Onde ela nasce na volta, em radianos: 0 é a direita do centro, e cresce contra o relógio.
        public readonly Fix Start;
        public readonly bool Clockwise;
        public readonly int Ticks;

        // O raio em centésimos e o começo em graus.
        public OrbitPlan(int radius, int start, bool clockwise, int ticks)
        {
            Radius = LavaLayout.Hundredths(radius);
            Start = Fix.PiTimes2 * (Fix)(long)start / (Fix)360L;
            Clockwise = clockwise;
            Ticks = ticks;
        }
    }

    // Onde uma pedra que dá voltas está. Ela não gira: fica sempre reta. Entra na simulação, sem float.
    internal sealed class RockOrbit
    {
        private readonly OrbitPlan plan;
        private int tick;

        public RockOrbit(OrbitPlan plan)
        {
            this.plan = plan;
        }

        // Quanto ela está longe de onde nasceu.
        public Vec2 Offset
        {
            get
            {
                Fix turn = Fix.PiTimes2 * (Fix)(long)tick / (Fix)(long)plan.Ticks;
                Fix angle = plan.Clockwise ? plan.Start - turn : plan.Start + turn;
                return tick == 0 ? Vec2.zero : (new Vec2(angle) - new Vec2(plan.Start)) * plan.Radius;
            }
        }

        public void Step(bool noRound)
        {
            if (!noRound)
            {
                tick = (tick + 1) % plan.Ticks;
            }
        }
    }
}
