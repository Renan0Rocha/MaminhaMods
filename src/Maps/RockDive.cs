using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    internal enum DiveStage
    {
        // No alto, parada.
        Up,

        // Ainda no alto, mas tremendo: vai descer.
        Warning,

        Sinking,

        // Toda debaixo da lava.
        Under,

        Rising,
    }

    // Os tempos do mergulho de uma pedra, em passos da simulação (60 por segundo), e até onde ela desce, em centésimos.
    internal sealed class DivePlan
    {
        // Do primeiro sinal até começar a descer: 1 segundo, em todas.
        public const int WarningTicks = 60;

        // Do nascimento dos jogadores ao primeiro aviso, e da volta ao alto ao aviso seguinte.
        public readonly int FirstWaitTicks;
        public readonly int WaitTicks;

        public readonly int SinkingTicks;
        public readonly int UnderTicks;
        public readonly int RisingTicks;

        // Do alto até ficar toda coberta.
        public readonly Fix Deepest;

        // Depois de descer, não volta mais.
        public readonly bool Once;

        // Afunda uma vez só e fica lá.
        public DivePlan(int firstWait, int sinking, int deepest)
            : this(firstWait, 1, sinking, 1, 1, deepest)
        {
            Once = true;
        }

        public DivePlan(int firstWait, int wait, int sinking, int under, int rising, int deepest)
        {
            FirstWaitTicks = firstWait;
            WaitTicks = wait;
            SinkingTicks = sinking;
            UnderTicks = under;
            RisingTicks = rising;
            Deepest = LavaLayout.Hundredths(deepest);
        }
    }

    // Quando uma pedra mergulha na lava e quanto ela já desceu. Entra na simulação: conta os passos dela (60 por segundo) e nunca usa
    // float, para sair igual em todos os PCs. Não há sorteio: depois do primeiro mergulho, dá para saber quando vem o próximo.
    internal sealed class RockDive
    {
        private readonly DivePlan plan;
        private int length;

        public RockDive(DivePlan plan)
        {
            this.plan = plan;
            length = plan.FirstWaitTicks;
        }

        public DiveStage Stage { get; private set; }

        // Passos desde que esta etapa começou.
        public int Tick { get; private set; }

        // Quanto ela está abaixo do alto.
        public Fix Depth
        {
            get
            {
                switch (Stage)
                {
                    case DiveStage.Sinking:
                        return plan.Deepest * Smooth((Fix)(long)Tick / (Fix)(long)length);
                    case DiveStage.Under:
                        return plan.Deepest;
                    case DiveStage.Rising:
                        return plan.Deepest * (Fix.One - Smooth((Fix)(long)Tick / (Fix)(long)length));
                    default:
                        return Fix.Zero;
                }
            }
        }

        // Um passo da simulação. Sem rodada (antes de os jogadores nascerem ou depois que alguém venceu), ela não começa a descer e para
        // onde está se já descia, para não matar quem venceu.
        public void Step(bool noRound)
        {
            if (noRound && Stage <= DiveStage.Warning)
            {
                Enter(DiveStage.Up, plan.FirstWaitTicks);
                return;
            }

            if (noRound && Stage == DiveStage.Sinking)
            {
                return;
            }

            if (plan.Once && Stage == DiveStage.Under)
            {
                return;
            }

            Tick++;
            if (Tick < length)
            {
                return;
            }

            switch (Stage)
            {
                case DiveStage.Up:
                    Enter(DiveStage.Warning, DivePlan.WarningTicks);
                    break;
                case DiveStage.Warning:
                    Enter(DiveStage.Sinking, plan.SinkingTicks);
                    break;
                case DiveStage.Sinking:
                    Enter(DiveStage.Under, plan.UnderTicks);
                    break;
                case DiveStage.Under:
                    Enter(DiveStage.Rising, plan.RisingTicks);
                    break;
                default:
                    Enter(DiveStage.Up, plan.WaitTicks);
                    break;
            }
        }

        private void Enter(DiveStage stage, int ticks)
        {
            Stage = stage;
            Tick = 0;
            length = ticks;
        }

        // De 0 a 1, começando e acabando devagar.
        internal static Fix Smooth(Fix progress) => progress * progress * ((Fix)3L - (Fix)2L * progress);
    }
}
