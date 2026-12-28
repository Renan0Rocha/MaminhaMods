using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    // Uma pá: fica deitada, treme, dá uma volta inteira e, da próxima vez, gira para o outro lado. Entra na simulação, sem float.
    internal sealed class RockSpin
    {
        public const int FirstWaitTicks = 300;
        public const int WarningTicks = 60;
        public const int TurnTicks = 840;

        private int tick = -FirstWaitTicks;

        // A primeira volta é contra o relógio.
        public bool Clockwise { get; private set; }

        public bool Warns => tick >= 0 && tick < WarningTicks;

        public bool Turns => tick >= WarningTicks;

        // Quanto já girou nesta volta, em radianos.
        private Fix Turned
        {
            get
            {
                Fix turn = Turns ? Fix.PiTimes2 * RockDive.Smooth((Fix)(long)(tick - WarningTicks) / (Fix)(long)TurnTicks) : Fix.Zero;
                return Clockwise ? -turn : turn;
            }
        }

        // Devolve quanto o ângulo mudou.
        public Fix Step(bool noRound)
        {
            if (noRound)
            {
                tick = Turns ? tick : -FirstWaitTicks;
                return Fix.Zero;
            }

            Fix before = Turned;
            if (++tick < WarningTicks + TurnTicks)
            {
                return Turned - before;
            }

            // A volta fecha exatamente onde começou.
            Fix last = (Clockwise ? -Fix.PiTimes2 : Fix.PiTimes2) - before;
            tick = 0;
            Clockwise = !Clockwise;
            return last;
        }
    }
}
