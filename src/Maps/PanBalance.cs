using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    internal enum BalanceStage
    {
        Even,
        Warning,
        Sinking,
        Under,
        Returning,
    }

    // Dois pratos ligados: o que tem mais gente desce e o outro sobe. Com gente demais de um lado, ele mergulha na lava. Entra na
    // simulação, sem float.
    internal sealed class PanBalance
    {
        public const int WarningTicks = 60;
        public const int UnderTicks = 120;

        // Quanto cada pessoa a mais pesa, até onde os pratos vão e com quantas a mais o pesado mergulha.
        public static readonly Fix PerPerson = (Fix)4L;
        public static readonly Fix Reach = (Fix)8L;
        public const int TooMany = 3;

        // Até o prato ficar todo coberto.
        public static readonly Fix Deepest = (Fix)15L;

        private static readonly Fix slow = (Fix)4L / (Fix)60L;
        private static readonly Fix fast = (Fix)10L / (Fix)60L;

        private int tick;
        private bool leftSinks;

        public BalanceStage Stage { get; private set; }

        // Altura de cada prato em relação ao meio.
        public Fix Left { get; private set; }

        public Fix Right { get; private set; }

        public void Step(int left, int right, bool noRound)
        {
            tick++;
            int more = left - right;
            Fix heavy;
            Fix light;
            switch (Stage)
            {
                case BalanceStage.Even:
                    if (!noRound && (more >= TooMany || more <= -TooMany))
                    {
                        leftSinks = more > 0;
                        Enter(BalanceStage.Warning);
                    }

                    Tip(noRound ? 0 : more);
                    return;

                // Se alguém pular fora a tempo, ele não mergulha.
                case BalanceStage.Warning:
                    if (noRound || (leftSinks ? more : -more) < TooMany)
                    {
                        Enter(BalanceStage.Even);
                    }
                    else if (tick >= WarningTicks)
                    {
                        Enter(BalanceStage.Sinking);
                    }

                    Tip(noRound ? 0 : more);
                    return;
                case BalanceStage.Sinking:
                    if (noRound)
                    {
                        return;
                    }

                    heavy = Toward(leftSinks ? Left : Right, -Deepest, fast);
                    light = Toward(leftSinks ? Right : Left, Reach, slow);
                    if (heavy == -Deepest)
                    {
                        Enter(BalanceStage.Under);
                    }

                    break;
                case BalanceStage.Under:
                    heavy = -Deepest;
                    light = Toward(leftSinks ? Right : Left, Reach, slow);
                    if (tick >= UnderTicks)
                    {
                        Enter(BalanceStage.Returning);
                    }

                    break;
                default:
                    heavy = Toward(leftSinks ? Left : Right, Fix.Zero, fast);
                    light = Toward(leftSinks ? Right : Left, Fix.Zero, slow);
                    if (heavy == Fix.Zero && light == Fix.Zero)
                    {
                        Enter(BalanceStage.Even);
                    }

                    break;
            }

            Left = leftSinks ? heavy : light;
            Right = leftSinks ? light : heavy;
        }

        public bool Shakes(bool left) => Stage == BalanceStage.Warning && left == leftSinks;

        private void Tip(int more)
        {
            Fix target = Fix.Clamp(PerPerson * (Fix)(long)more, -Reach, Reach);
            Left = Toward(Left, -target, slow);
            Right = Toward(Right, target, slow);
        }

        private void Enter(BalanceStage stage)
        {
            Stage = stage;
            tick = 0;
        }

        private static Fix Toward(Fix from, Fix to, Fix step) => from + Fix.Clamp(to - from, -step, step);
    }
}
