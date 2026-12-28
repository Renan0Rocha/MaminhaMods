using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    // O passeio de uma pedra: até onde ela vai, a partir de onde nasce, e em quantos passos da simulação (60 por segundo) chega lá.
    internal sealed class DriftPlan
    {
        public readonly Vec2 Way;
        public readonly int Ticks;

        // Em centésimos.
        public DriftPlan(int x, int y, int ticks)
        {
            Way = LavaLayout.Point(x, y);
            Ticks = ticks;
        }
    }

    // Onde uma pedra que passeia está: vai e volta sem parar, devagar nas pontas. Entra na simulação: conta os passos dela e nunca usa
    // float, para sair igual em todos os PCs.
    internal sealed class RockDrift
    {
        private readonly DriftPlan plan;
        private int tick;

        public RockDrift(DriftPlan plan)
        {
            this.plan = plan;
        }

        // Quanto ela está longe de onde nasceu.
        public Vec2 Offset
        {
            get
            {
                int along = tick <= plan.Ticks ? tick : 2 * plan.Ticks - tick;
                return plan.Way * RockDive.Smooth((Fix)(long)along / (Fix)(long)plan.Ticks);
            }
        }

        // Um passo da simulação. Sem rodada, fica onde está: antes dela, os jogadores ainda vão nascer em cima das pedras.
        public void Step(bool noRound)
        {
            if (!noRound)
            {
                tick = (tick + 1) % (2 * plan.Ticks);
            }
        }
    }
}
