using System;

namespace BoplMorePlayers.Maps
{
    // Um som na memória, em estéreo, e o que se faz com ele para montar outro: tocar mais devagar, filtrar, mudar o volume com o
    // tempo e somar. São só contas, para dar para medir fora do jogo.
    internal sealed class SoundMix
    {
        public const int Rate = 44100;

        public readonly float[] Left;
        public readonly float[] Right;

        public SoundMix(float seconds)
        {
            Left = new float[(int)(seconds * Rate)];
            Right = new float[Left.Length];
        }

        // Chiado puro. Cada lado tem o seu, para o som ficar em volta de quem ouve.
        public static SoundMix Noise(float seconds, int seed)
        {
            var random = new Random(seed);
            var noise = new SoundMix(seconds);
            for (int i = 0; i < noise.Left.Length; i++)
            {
                noise.Left[i] = (float)random.NextDouble() * 2f - 1f;
                noise.Right[i] = (float)random.NextDouble() * 2f - 1f;
            }

            return noise;
        }

        // Estalos soltos: a maior parte do tempo é silêncio.
        public static SoundMix Crackle(float seconds, float perSecond, int seed)
        {
            var random = new Random(seed);
            var crackle = new SoundMix(seconds);
            for (float at = 0f; at < seconds; at += -(float)Math.Log(1.0 - random.NextDouble()) / perSecond)
            {
                float strength = (float)random.NextDouble();
                float side = (float)random.NextDouble();
                float length = 0.001f + 0.004f * (float)random.NextDouble();
                int first = (int)(at * Rate);
                int count = Math.Min((int)(length * 4f * Rate), crackle.Left.Length - first);
                for (int i = 0; i < count; i++)
                {
                    float value = ((float)random.NextDouble() * 2f - 1f) * strength * strength * (float)Math.Exp(-i / (length * Rate));
                    crackle.Left[first + i] += value * (1f - 0.7f * side);
                    crackle.Right[first + i] += value * (0.3f + 0.7f * side);
                }
            }

            return crackle;
        }

        // Uma nota que escorrega de um tom ao outro: subindo depressa é uma bolha, descendo é um baque.
        public static SoundMix Slide(float seconds, float from, float to)
        {
            var slide = new SoundMix(seconds);
            double turn = 0.0;
            for (int i = 0; i < slide.Left.Length; i++)
            {
                float progress = i / (float)slide.Left.Length;
                turn += from * Math.Pow(to / from, progress) / Rate;

                // Um pouco da nota de cima, senão uma caixa de som pequena não toca nada.
                double angle = turn * Math.PI * 2.0;
                float value = (float)(Math.Sin(angle) + 0.35 * Math.Sin(angle * 2.0) + 0.12 * Math.Sin(angle * 3.0));
                slide.Left[i] = value;
                slide.Right[i] = value;
            }

            return slide;
        }

        // A partir daqui, tudo muda o próprio som e devolve ele mesmo.
        public SoundMix LowPass(float frequency) => Filter(frequency, false);

        public SoundMix HighPass(float frequency) => Filter(frequency, true);

        // volume recebe o tempo em segundos.
        public SoundMix Shape(Func<float, float> volume)
        {
            for (int i = 0; i < Left.Length; i++)
            {
                float now = volume(i / (float)Rate);
                Left[i] *= now;
                Right[i] *= now;
            }

            return this;
        }

        // Soma outro som a este. O que passar do fim fica de fora.
        public SoundMix Add(SoundMix other, float at, float volume)
        {
            int first = (int)(at * Rate);
            int count = Math.Min(other.Left.Length, Left.Length - first);
            for (int i = 0; i < count; i++)
            {
                Left[first + i] += other.Left[i] * volume;
                Right[first + i] += other.Right[i] * volume;
            }

            return this;
        }

        // Aperta o que está alto demais, em vez de cortar, e põe o ponto mais forte sempre no mesmo lugar. drive: quanto apertar.
        public SoundMix Press(float drive, float peak)
        {
            float loudest = 0.0001f;
            for (int i = 0; i < Left.Length; i++)
            {
                loudest = Math.Max(loudest, Math.Max(Math.Abs(Left[i]), Math.Abs(Right[i])));
            }

            float scale = peak / (float)Math.Tanh(drive);
            for (int i = 0; i < Left.Length; i++)
            {
                Left[i] = (float)Math.Tanh(Left[i] / loudest * drive) * scale;
                Right[i] = (float)Math.Tanh(Right[i] / loudest * drive) * scale;
            }

            return this;
        }

        // Sem estalo: um som que começa ou acaba no meio de uma onda faz a caixa de som dar um pulo.
        public SoundMix FadeEnds(float opening, float closing)
        {
            float seconds = Left.Length / (float)Rate;
            return Shape(time => Math.Min(1f, time / opening) * Math.Min(1f, (seconds - time) / closing));
        }

        // Como a Unity guarda: um lado de cada vez.
        public float[] Interleave()
        {
            var samples = new float[Left.Length * 2];
            for (int i = 0; i < Left.Length; i++)
            {
                samples[i * 2] = Left[i];
                samples[i * 2 + 1] = Right[i];
            }

            return samples;
        }

        // Filtro de segunda ordem, o mais simples que não deixa sobra: tira o que está acima (ou abaixo) da frequência.
        private SoundMix Filter(float frequency, bool high)
        {
            double angle = 2.0 * Math.PI * frequency / Rate;
            double cos = Math.Cos(angle);
            double alpha = Math.Sin(angle) / Math.Sqrt(2.0);
            double all = 1.0 + alpha;
            double edge = (high ? (1.0 + cos) * 0.5 : (1.0 - cos) * 0.5) / all;
            double middle = high ? -2.0 * edge : 2.0 * edge;
            double back1 = -2.0 * cos / all;
            double back2 = (1.0 - alpha) / all;
            foreach (float[] side in new[] { Left, Right })
            {
                double in1 = 0.0, in2 = 0.0, out1 = 0.0, out2 = 0.0;
                for (int i = 0; i < side.Length; i++)
                {
                    double value = edge * side[i] + middle * in1 + edge * in2 - back1 * out1 - back2 * out2;
                    in2 = in1;
                    in1 = side[i];
                    out2 = out1;
                    out1 = value;
                    side[i] = (float)value;
                }
            }

            return this;
        }
    }

    // Um som do jogo, como a Unity o entrega: um lado de cada vez.
    internal sealed class Recording
    {
        private readonly float[] samples;
        private readonly int channels;
        private readonly int rate;

        public Recording(float[] samples, int channels, int rate)
        {
            this.samples = samples;
            this.channels = channels;
            this.rate = rate;
        }

        // Um pedaço dele, a partir de "from" segundos. Mais devagar é também mais grave.
        public SoundMix Play(float speed, float seconds, float from = 0f) => Speed(speed, speed, seconds, from);

        // A velocidade vai mudando do começo ao fim do pedaço.
        public SoundMix Speed(float first, float last, float seconds, float from = 0f)
        {
            var piece = new SoundMix(seconds);
            double place = from * rate;
            for (int i = 0; i < piece.Left.Length; i++)
            {
                piece.Left[i] = At(place, 0);
                piece.Right[i] = At(place, channels - 1);
                place += (first + (last - first) * i / piece.Left.Length) * rate / (double)SoundMix.Rate;
            }

            return piece;
        }

        // Entre duas amostras, a curva que passa pelas quatro em volta: tocado devagar, em linha reta o som ficaria áspero.
        private float At(double place, int channel)
        {
            int index = (int)place;
            float part = (float)(place - index);
            float before = Sample(index - 1, channel);
            float from = Sample(index, channel);
            float to = Sample(index + 1, channel);
            float after = Sample(index + 2, channel);
            return from + 0.5f * part * (to - before + part * (2f * before - 5f * from + 4f * to - after + part * (3f * (from - to) + after - before)));
        }

        private float Sample(int index, int channel)
        {
            int place = index * channels + channel;
            return index >= 0 && place < samples.Length ? samples[place] : 0f;
        }
    }
}
