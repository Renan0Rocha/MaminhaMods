using System;
using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    internal enum GeyserStage
    {
        // Nada à vista: espera a próxima vez.
        Quiet,

        // A lava ferve no lugar de onde o jato vai sair.
        Warning,

        // O jato sobe, fica de pé e desce. Queima nos três.
        Rising,
        Standing,
        Falling,
    }

    // O caminho de um gêiser de lugares fixos: por onde ele passa, sempre na mesma ordem, e quanto espera entre um jato e outro.
    internal sealed class GeyserRoute
    {
        // Um par de jatos por segundo, e 3 segundos entre a ida e a volta.
        private const int Pairs = 4;
        private const int Apart = 60;
        private const int Rest = 180;
        private const int EruptionTicks = GeyserClock.WarningTicks + GeyserClock.RisingTicks + GeyserClock.StandingTicks + GeyserClock.FallingTicks;
        private const int PassTicks = (Pairs - 1) * Apart + EruptionTicks + Rest;

        public readonly int FirstWait;
        public readonly int Wait;
        public readonly int[] Places;

        private GeyserRoute(int firstWait, int wait, params int[] places)
        {
            FirstWait = firstWait;
            Wait = wait;
            Places = places;
        }

        // Os jatos varrem o mapa das pontas para o meio e voltam pelos vãos que a ida deixou. São 8 gêiseres, cada um com a sua parte.
        public static GeyserRoute[] Curtain()
        {
            var routes = new GeyserRoute[Pairs * 2];
            for (int i = 0; i < routes.Length; i++)
            {
                int pair = i / 2;
                int side = i % 2 == 0 ? 1 : -1;
                int first = 360 + pair * Apart;
                int inward = side * (42 - pair * 12);

                // A volta começa com um jato só, no meio.
                routes[i] = pair == 0 && side < 0
                    ? new GeyserRoute(first, 2 * PassTicks - EruptionTicks, inward)
                    : new GeyserRoute(first, PassTicks - EruptionTicks, inward, side * pair * 12);
            }

            return routes;
        }
    }

    // Quando, onde e até que altura sai o gêiser do mapa de lava. Entra na simulação: conta os passos dela (60 por segundo) em vez de
    // tempo, usa o sorteio dela e nunca float, para sair igual em todos os PCs.
    internal sealed class GeyserClock
    {
        // Do primeiro sinal até o jato: 1 segundo exato.
        public const int WarningTicks = 60;
        public const int RisingTicks = 12;
        public const int StandingTicks = 40;
        public const int FallingTicks = 26;

        // O primeiro vem 5 segundos depois de os jogadores nascerem; os outros, de 4 a 8 segundos depois de o anterior acabar.
        public const int FirstWaitTicks = 300;
        public const int ShortestWaitTicks = 240;
        public const int LongestWaitTicks = 480;

        // Sai em qualquer unidade inteira de uma ponta à outra das pedras, mas nunca perto de onde saiu o último.
        public const int Reach = 46;
        public const int Apart = 12;

        // Nulo no gêiser sorteado.
        private readonly GeyserRoute route;
        private readonly int firstWait = FirstWaitTicks;

        private int length = FirstWaitTicks;
        private int next;
        private bool cameBefore;

        public GeyserClock()
        {
        }

        // Em lugares e horas fixos.
        public GeyserClock(GeyserRoute route)
        {
            this.route = route;
            firstWait = length = route.FirstWait;
        }

        public GeyserStage Stage { get; private set; }

        // Passos desde que esta etapa começou.
        public int Tick { get; private set; }

        public int X { get; private set; }

        public bool Burns => Stage >= GeyserStage.Rising;

        // Quanto da etapa já passou, de 0 a 1. Chega a 1 no último passo dela.
        public Fix Progress => (Fix)(long)(Tick + 1) / (Fix)(long)length;

        // Altura do jato, de 0 a 1: sobe com força e vai parando, e cai cada vez mais depressa.
        public Fix Height
        {
            get
            {
                switch (Stage)
                {
                    case GeyserStage.Rising:
                        Fix left = Fix.One - Progress;
                        return Fix.One - left * left;
                    case GeyserStage.Standing:
                        return Fix.One;
                    case GeyserStage.Falling:
                        return Fix.One - Progress * Progress;
                    default:
                        return Fix.Zero;
                }
            }
        }

        // Largura do jato, de 0 a 1: afina enquanto cai.
        public Fix Width => Stage == GeyserStage.Falling ? Fix.One - Progress / (Fix)3L : Fix.One;

        // Um passo da simulação. draw sorteia um número inteiro, do primeiro até antes do segundo.
        public void Step(Func<int, int, int> draw)
        {
            Tick++;
            if (Tick < length)
            {
                return;
            }

            switch (Stage)
            {
                case GeyserStage.Quiet:
                    X = route != null ? route.Places[next] : NextPlace(draw);
                    cameBefore = true;
                    Enter(GeyserStage.Warning, WarningTicks);
                    break;
                case GeyserStage.Warning:
                    Enter(GeyserStage.Rising, RisingTicks);
                    break;
                case GeyserStage.Rising:
                    Enter(GeyserStage.Standing, StandingTicks);
                    break;
                case GeyserStage.Standing:
                    Enter(GeyserStage.Falling, FallingTicks);
                    break;
                default:
                    next = route != null ? (next + 1) % route.Places.Length : 0;
                    Enter(GeyserStage.Quiet, route != null ? route.Wait : draw(ShortestWaitTicks, LongestWaitTicks + 1));
                    break;
            }
        }

        // Desiste do que estava fazendo e volta a esperar do começo.
        public void Rest()
        {
            next = 0;
            Enter(GeyserStage.Quiet, firstWait);
        }

        private void Enter(GeyserStage stage, int ticks)
        {
            Stage = stage;
            Tick = 0;
            length = ticks;
        }

        // Um sorteio só, contando apenas os lugares permitidos: os de antes e os de depois da faixa proibida em volta do último.
        private int NextPlace(Func<int, int, int> draw)
        {
            if (!cameBefore)
            {
                return draw(-Reach, Reach + 1);
            }

            int before = Math.Max(0, X - Apart + Reach + 1);
            int after = Math.Max(0, Reach - X - Apart + 1);
            int pick = draw(0, before + after);
            return pick < before ? pick - Reach : X + Apart + pick - before;
        }
    }
}
