using System;

namespace BoplMorePlayers.Maps
{
    // Só avança nos passos da partida, nunca com o relógio da máquina.
    internal sealed class StormClock
    {
        public const int Second = 60;
        private int below;
        private int remaining = 10 * Second;
        public int Strikes { get; private set; }
        public bool NextIsLethal => IsLethal(Strikes + 1);
        public static bool IsLethal(int strike) => strike >= 2;
        public int TicksLeft => remaining;
        public bool Locked => remaining <= Second;
        public bool Cloud { get; private set; }
        public bool Sparks => Cloud && remaining <= 2 * Second;
        public bool Warn { get; private set; }

        public bool Step(int time, bool high)
        {
            Warn = false;
            if (time <= 5 * Second) return false;
            if (high) below = 0;
            else if (++below >= 3 * Second)
            {
                remaining = 10 * Second;
                Strikes = 0;
                Cloud = false;
                return false;
            }

            // Já travou: cai mesmo que o alvo se teletransporte. Antes disso, descer pausa a exposição.
            if (!high && !Locked)
            {
                Cloud = false;
                return false;
            }

            bool fast = time >= 60 * Second;
            if (fast && Strikes > 0) remaining = Math.Min(remaining, 2 * Second + 1);
            remaining--;
            Cloud = remaining <= 4 * Second;
            Warn = remaining == 2 * Second;
            if (remaining > 0) return false;
            Strikes++;
            remaining = (fast ? 2 : 5) * Second;
            Cloud = fast && high;
            Warn = Cloud;
            return true;
        }
    }

    internal sealed class StormDamage
    {
        public int Hits { get; private set; }
        private int last;
        public bool Healed(int time) => time - last >= 15 * StormClock.Second;

        public bool Hit(int time, int resistance)
        {
            if (Healed(time)) Hits = 0;
            last = time;
            return ++Hits >= Math.Max(2, resistance);
        }
    }
}
