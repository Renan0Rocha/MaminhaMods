using System;

namespace BoplMorePlayers.Central
{
    // As vezes em que nada chegou de alguém por tempo que se nota.
    internal sealed class GapMeter
    {
        // Três quadros. Menos que isso é a variação normal da internet, que quase ninguém vê.
        private const double NoticeableSeconds = 0.045;

        private double current;

        public int Count { get; private set; }

        // Em segundos.
        public double Worst { get; private set; }

        public double Total { get; private set; }

        // Chamado a cada quadro; missing: nada chegou desde o anterior.
        public void Add(double seconds, bool missing)
        {
            double before = current;
            current = missing ? current + seconds : 0;
            if (current < NoticeableSeconds)
            {
                return;
            }

            bool isNew = before < NoticeableSeconds;
            Count += isNew ? 1 : 0;
            Total += isNew ? current : seconds;
            Worst = Math.Max(Worst, current);
        }
    }
}
