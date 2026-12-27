using System.Collections.Generic;

namespace BoplMorePlayers.Central
{
    // A fila dos comandos de um jogador no PC central: sai um por passo, chegando ou não um novo.
    internal sealed class CommandLane
    {
        // Sem comando novo, vale o último. Depois de um quarto de segundo o boneco para de andar, para não cair do mapa sozinho;
        // os botões só soltam bem depois, porque soltar dispara a habilidade que a pessoa está segurando.
        private const int StandStillAfter = 15;
        private const int ReleaseAfter = 120;

        // Só acontece com alguém apertando e soltando sem parar durante um engasgo.
        private const int TooMany = 60;

        private const double StepSeconds = 1.0 / 60.0;

        private readonly Queue<KeyValuePair<uint, PlayerCommand>> waiting = new Queue<KeyValuePair<uint, PlayerCommand>>();
        private PlayerCommand current;
        private int missing;

        public bool UsesKeyboard { get; set; }

        // Os comandos são numerados por quem os manda, a partir de 1.
        public uint LastReceived { get; private set; }

        public uint LastUsed { get; private set; }

        public int Waiting => waiting.Count;

        public GapMeter Gaps { get; } = new GapMeter();

        public void Add(uint number, PlayerCommand command)
        {
            if (number <= LastReceived)
            {
                return;
            }

            LastReceived = number;
            waiting.Enqueue(new KeyValuePair<uint, PlayerCommand>(number, command));
        }

        // O comando do próximo passo. keep é quantos deixar na fila de propósito.
        //
        // Usa sempre o mais novo que der: guardar comandos para cobrir a variação da internet só atrasaria todos eles, e valer um
        // passo antes ou depois não se nota. Mas nenhum botão pode sumir por isso, nem o toque mais rápido.
        public PlayerCommand Next(int keep)
        {
            if (waiting.Count <= keep)
            {
                return waiting.Count == 0 && keep == 0 ? Repeat() : current;
            }

            missing = 0;
            Gaps.Add(StepSeconds, false);
            Use();
            for (int skipped = 0; waiting.Count > keep && CanSkip(skipped); skipped++)
            {
                Use();
            }

            return current;
        }

        private PlayerCommand Repeat()
        {
            // No começo da rodada, os primeiros comandos ainda estão a caminho.
            if (LastReceived == 0)
            {
                return current;
            }

            missing++;
            Gaps.Add(StepSeconds, true);
            if (missing > ReleaseAfter)
            {
                current = default;
            }
            else if (missing > StandStillAfter)
            {
                current = current.StandingStill(UsesKeyboard);
            }

            return current;
        }

        // Com um botão apertado, pula no máximo um por passo: depois de um engasgo, o tempo segurando uma habilidade encurta pela
        // metade, em vez de virar um toque.
        private bool CanSkip(int skipped)
        {
            if (waiting.Count > TooMany)
            {
                return true;
            }

            return waiting.Peek().Value.Buttons == current.Buttons && (skipped == 0 || !current.HoldsAction);
        }

        private void Use()
        {
            KeyValuePair<uint, PlayerCommand> command = waiting.Dequeue();
            LastUsed = command.Key;
            current = command.Value;
        }
    }
}
