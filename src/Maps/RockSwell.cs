using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    // Uma pedra que incha e murcha para os lados. As medidas são as de LavaRock.HalfWidth, em centésimos.
    internal sealed class SwellPlan
    {
        public const int HoldTicks = 240;
        public const int ChangeTicks = 180;

        // O tamanho em que nasce e o outro.
        public readonly Fix First;
        public readonly Fix Second;

        public SwellPlan(int first, int second)
        {
            First = LavaLayout.Hundredths(first);
            Second = LavaLayout.Hundredths(second);
        }

        public Fix Widest => Fix.Max(First, Second);
    }

    // O tamanho de uma pedra que incha e murcha. Entra na simulação, sem float.
    internal sealed class RockSwell
    {
        private const int Half = SwellPlan.HoldTicks + SwellPlan.ChangeTicks;

        private readonly SwellPlan plan;
        private int tick;

        public RockSwell(SwellPlan plan)
        {
            this.plan = plan;
        }

        public Fix HalfWidth
        {
            get
            {
                Fix from = tick < Half ? plan.First : plan.Second;
                Fix to = tick < Half ? plan.Second : plan.First;
                int changing = tick % Half - SwellPlan.HoldTicks;
                return changing <= 0 ? from : from + (to - from) * RockDive.Smooth((Fix)(long)changing / (Fix)(long)SwellPlan.ChangeTicks);
            }
        }

        // No segundo antes de começar a murchar.
        public bool WarnsShrink
        {
            get
            {
                int left = SwellPlan.HoldTicks - tick % Half;
                return left > 0 && left <= DivePlan.WarningTicks && plan.First > plan.Second == tick < Half;
            }
        }

        public void Step(bool noRound)
        {
            if (!noRound)
            {
                tick = (tick + 1) % (2 * Half);
            }
        }
    }
}
