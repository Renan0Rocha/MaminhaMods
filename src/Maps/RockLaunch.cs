using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    // Uma catapulta: a pedra afunda um pouco com quem fica nela e, depois de 1 segundo, sobe de uma vez e joga todos para o alto. Entra
    // na simulação, sem float.
    internal sealed class RockLaunch
    {
        public const int CalmTicks = 180;
        public const int LoadTicks = 60;

        // No alto e voltando: 2 segundos. Depois, mais 3 para armar.
        public const int HighTicks = 15;
        public const int ReturnTicks = 105;
        public const int ArmTicks = 180;

        // Quanto quem é lançado sobe.
        public static readonly Fix Height = (Fix)24L;

        private static readonly Fix rise = (Fix)9L;
        private static readonly Fix sag = LavaLayout.Hundredths(60);

        private int calm = CalmTicks;
        private int loaded;
        private int since = HighTicks + ReturnTicks;

        // Quanto a pedra está acima do lugar dela.
        public Fix Offset
        {
            get
            {
                if (since < HighTicks)
                {
                    return rise;
                }

                if (since < HighTicks + ReturnTicks)
                {
                    return rise * (Fix.One - RockDive.Smooth((Fix)(long)(since - HighTicks) / (Fix)(long)ReturnTicks));
                }

                return -sag * (Fix)(long)loaded / (Fix)(long)LoadTicks;
            }
        }

        // De 0 a 1, quanto falta para disparar.
        public Fix Load => (Fix)(long)loaded / (Fix)(long)LoadTicks;

        public bool Armed => calm == 0;

        // Devolve se disparou neste passo.
        public bool Step(bool standing, bool noRound)
        {
            if (since < HighTicks + ReturnTicks)
            {
                since++;
                return false;
            }

            if (noRound)
            {
                loaded = 0;
                return false;
            }

            if (calm > 0)
            {
                calm--;
                return false;
            }

            loaded = standing ? loaded + 1 : 0;
            if (loaded < LoadTicks)
            {
                return false;
            }

            loaded = 0;
            since = 0;
            calm = ArmTicks;
            return true;
        }

        // A velocidade que faz alguém subir height, com a gravidade do jogo: a cada passo ela tira gravity, e mais uma parte da
        // velocidade, até a queda chegar a fastest.
        public static Fix SpeedFor(Fix height, Fix gravity, Fix fastest)
        {
            Fix low = Fix.Zero;
            Fix high = (Fix)400L;
            for (int i = 0; i < 16; i++)
            {
                Fix middle = (low + high) / (Fix)2L;
                if (Climb(middle, gravity, fastest) < height)
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            return high;
        }

        internal static Fix Climb(Fix speed, Fix gravity, Fix fastest)
        {
            Fix climbed = Fix.Zero;
            for (int i = 0; i < 300 && speed > Fix.Zero; i++)
            {
                speed -= gravity + speed * gravity / fastest;
                climbed += Fix.Max(speed, Fix.Zero) / (Fix)60L;
            }

            return climbed;
        }
    }
}
