using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    internal enum CrumbleStage
    {
        // Inteira, ou rachando.
        Solid,

        // Caiu: ninguém se segura nela até voltar.
        Falling,
        Gone,
        Returning,
    }

    // Uma pedra que racha debaixo de quem está nela, cai e depois volta inteira. Entra na simulação, sem float.
    internal sealed class RockCrumble
    {
        // Quanto aguenta pisada, somando tudo, e quando começa a tremer.
        public const int Lasts = 180;
        public const int ShakesAt = 120;

        // Volta ao lugar 6 segundos depois de cair.
        public const int FallingTicks = 45;
        public const int ReturningTicks = 60;
        public const int GoneTicks = 360 - FallingTicks - ReturningTicks;

        private readonly Fix deepest;
        private int tick;

        // Em centésimos, até ficar toda coberta.
        public RockCrumble(int deepest)
        {
            this.deepest = LavaLayout.Hundredths(deepest);
        }

        public CrumbleStage Stage { get; private set; }

        // Passos em que alguém já esteve nela.
        public int Worn { get; private set; }

        public Fix Depth
        {
            get
            {
                switch (Stage)
                {
                    case CrumbleStage.Falling:
                        Fix fallen = (Fix)(long)tick / (Fix)(long)FallingTicks;
                        return deepest * fallen * fallen;
                    case CrumbleStage.Gone:
                        return deepest;
                    case CrumbleStage.Returning:
                        return deepest * (Fix.One - RockDive.Smooth((Fix)(long)tick / (Fix)(long)ReturningTicks));
                    default:
                        return Fix.Zero;
                }
            }
        }

        public void Step(bool loaded, bool noRound)
        {
            if (Stage == CrumbleStage.Solid)
            {
                if (loaded && !noRound && ++Worn >= Lasts)
                {
                    Enter(CrumbleStage.Falling);
                }

                return;
            }

            tick++;
            if (Stage == CrumbleStage.Falling && tick >= FallingTicks)
            {
                Enter(CrumbleStage.Gone);
            }
            else if (Stage == CrumbleStage.Gone && tick >= GoneTicks)
            {
                Enter(CrumbleStage.Returning);
            }
            else if (Stage == CrumbleStage.Returning && tick >= ReturningTicks)
            {
                Worn = 0;
                Enter(CrumbleStage.Solid);
            }
        }

        private void Enter(CrumbleStage stage)
        {
            Stage = stage;
            tick = 0;
        }
    }
}
