using System;
using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    // Quando vem um perigo de hora marcada: a maré, uma queda de lava ou um jato de vapor. Conta os passos da simulação (60 por segundo)
    // e nunca usa float.
    internal sealed class HazardClock
    {
        private readonly int first;
        private readonly int[] lengths;
        private int length;

        // Do nascimento dos jogadores ao primeiro aviso, e depois quanto dura cada etapa. wait: do fim de um ao aviso do outro.
        public HazardClock(int first, int warning, int rising, int standing, int falling, int wait)
        {
            this.first = first;
            lengths = new[] { wait, warning, rising, standing, falling };
            length = first;
        }

        // As mesmas etapas do gêiser.
        public GeyserStage Stage { get; private set; }

        public int Tick { get; private set; }

        public bool Burns => Stage >= GeyserStage.Rising;

        public Fix Progress => (Fix)(long)Tick / (Fix)(long)length;

        // De 0 a 1, quanto ele já veio.
        public Fix Level
        {
            get
            {
                switch (Stage)
                {
                    case GeyserStage.Rising:
                        return RockDive.Smooth(Progress);
                    case GeyserStage.Standing:
                        return Fix.One;
                    case GeyserStage.Falling:
                        return Fix.One - RockDive.Smooth(Progress);
                    default:
                        return Fix.Zero;
                }
            }
        }

        // Sem rodada, não começa nada novo e o que vinha para onde está, para não matar quem venceu.
        public void Step(bool noRound)
        {
            if (noRound && Stage <= GeyserStage.Warning)
            {
                Enter(GeyserStage.Quiet, first);
                return;
            }

            if (noRound && Stage == GeyserStage.Rising)
            {
                return;
            }

            if (++Tick >= length)
            {
                GeyserStage next = Stage == GeyserStage.Falling ? GeyserStage.Quiet : Stage + 1;
                Enter(next, lengths[(int)next]);
            }
        }

        private void Enter(GeyserStage stage, int ticks)
        {
            Stage = stage;
            Tick = 0;
            length = ticks;
        }
    }

    // Quando cai cada bola de uma chuva.
    internal sealed class RainClock
    {
        private readonly int first;
        private readonly int period;
        private readonly int drops;
        private int tick;

        private RainClock(int first, int period, int drops, int apart, int fall)
        {
            this.first = first;
            this.period = period;
            this.drops = drops;
            ApartTicks = apart;
            FallTicks = fall;
            tick = -first;
        }

        public int ApartTicks { get; }

        // Os 2 segundos antes da primeira bola da rodada.
        public bool Warns => tick < 0 && tick >= -120;

        // Da marca no chão até a bola bater.
        public int FallTicks { get; }

        // A do mapa de lava: 6 bolas em 3 segundos, de 9 em 9 segundos.
        public static RainClock Embers() => new RainClock(first: 360, period: 540, drops: 6, apart: 30, fall: 60);

        // A de meteoros: 5 em 3 segundos, de 9 em 9 segundos. Demoram mais para cair, porque pode ser em qualquer mapa.
        public static RainClock Meteors() => new RainClock(first: 300, period: 540, drops: 5, apart: 36, fall: 84);

        // Devolve se uma bola saiu neste passo, e em que x ela cai. draw sorteia um inteiro, do primeiro até antes do segundo.
        public bool Step(bool noRound, Func<int, int, int> draw, out int x)
        {
            x = 0;
            if (noRound)
            {
                tick = -first;
                return false;
            }

            tick = tick + 1 == period ? 0 : tick + 1;
            if (tick < 0 || tick >= drops * ApartTicks || tick % ApartTicks != 0)
            {
                return false;
            }

            x = draw(-GeyserClock.Reach, GeyserClock.Reach + 1);
            return true;
        }
    }
}
