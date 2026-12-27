using System;

namespace BoplMorePlayers.Central
{
    // O ritmo de quem recebe os quadros prontos. Os quadros não chegam em intervalos certinhos: usar cada um assim que chega faria
    // a tela tremer, e esperar demais atrasa os comandos. A espera aumenta sozinha quando falta um quadro (o jogo para até ele
    // chegar) e encurta aqui, quando fica claro que está sobrando.
    //
    // Os números saíram de comparar variantes na rede simulada dos testes, de internet a cabo a Wi-Fi ruim.
    internal sealed class PlayoutPace
    {
        // Os quadros de um engasgo chegam todos juntos. Com vários sobrando por este tempo, o jogo anda no dobro da velocidade
        // até alcançar os outros; quem ficou segundos para trás, mais rápido ainda.
        private const int CatchUpSteps = 8;
        private const int CatchUpSpare = 4;
        private const int StepsPerExtraSpeed = 12;
        private const int FastestCatchUp = 8;

        // Dois quadros de folga são demais; um só sai depois de um bom tempo sem ser usado. Se faltar logo depois, a próxima
        // tentativa demora o dobro: em uma internet que varia muito, a folga fica.
        private const int SettleSpare = 2;
        private const int SettleSteps = 60;
        private const int ProbesPerSettle = 4;
        private const int FirstProbeSteps = SettleSteps * ProbesPerSettle;
        private const int LongestProbeSteps = 1800;
        private const int NotProbing = int.MaxValue / 2;

        private const int LeastStartingWait = 2;
        private const int LongestStartingWait = 8;
        private const double SpareWeight = 0.05;

        private readonly SpareHistory history = new SpareHistory(LongestProbeSteps);
        private int probeSteps = FirstProbeSteps;
        private int sinceProbe = NotProbing;
        private double usualSpare;

        // Quantos passos esperar antes do primeiro quadro da rodada. O que se aprendeu em uma rodada vale para a próxima.
        public int StartingWait { get; private set; } = LeastStartingWait;

        public void BeginRound()
        {
            StartingWait = Math.Max(LeastStartingWait, Math.Min(LongestStartingWait, (int)Math.Ceiling(usualSpare) + 1));
            history.Clear();
            sinceProbe = NotProbing;
        }

        // Chamado a cada quadro da tela. available: quadros que chegaram e ainda não foram usados; due: passos que estão na hora.
        // Devolve quantos passos dar a mais agora.
        public int Advance(int available, int due)
        {
            if (due <= 0)
            {
                return 0;
            }

            if (sinceProbe != NotProbing)
            {
                sinceProbe++;
            }

            if (sinceProbe == probeSteps * 2)
            {
                probeSteps = Math.Max(FirstProbeSteps, probeSteps / 2);
                sinceProbe = NotProbing;
            }

            if (available < due)
            {
                history.Shift(due - available);
                history.Add(0);
                if (sinceProbe < probeSteps)
                {
                    probeSteps = Math.Min(probeSteps * 2, LongestProbeSteps);
                }

                sinceProbe = NotProbing;
                return 0;
            }

            int spare = available - due;
            usualSpare += (spare - usualSpare) * SpareWeight;
            history.Add(spare);
            int extra = Extra();
            if (extra > 0)
            {
                history.Shift(-extra);
            }

            return extra;
        }

        private int Extra()
        {
            int burst = history.Least(CatchUpSteps);
            if (burst >= CatchUpSpare)
            {
                return Math.Min(1 + (burst - CatchUpSpare) / StepsPerExtraSpeed, FastestCatchUp);
            }

            if (history.Least(probeSteps / ProbesPerSettle) >= SettleSpare)
            {
                return 1;
            }

            if (history.Least(probeSteps) >= 1)
            {
                sinceProbe = 0;
                return 1;
            }

            return 0;
        }
    }
}
