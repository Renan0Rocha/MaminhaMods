using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    // Uma pedra cuja superfície anda e leva quem está nela, invertendo de tempos em tempos. Entra na simulação, sem float.
    internal sealed class RockBelt
    {
        public const int TurnTicks = 480;

        private static readonly Fix speed = (Fix)6L;

        private readonly bool startsRight;
        private int tick;

        public RockBelt(bool startsRight)
        {
            this.startsRight = startsRight;
        }

        // Em unidades por segundo. Positivo leva para a direita quem está em cima.
        public Fix Speed => GoesRight ? speed : -speed;

        public bool GoesRight => tick < TurnTicks == startsRight;

        // No segundo antes de inverter.
        public bool Warns => TurnTicks - tick % TurnTicks <= DivePlan.WarningTicks;

        public void Step(bool noRound)
        {
            if (!noRound)
            {
                tick = (tick + 1) % (2 * TurnTicks);
            }
        }
    }
}
