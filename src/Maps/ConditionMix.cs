using System;

namespace BoplMorePlayers.Maps
{
    // As receitas dos sons das condições. São feitos só de notas e chiado, e cada um dura o que dura o que ele acompanha: o assobio do
    // meteoro acaba na batida, e o da água cresce junto com ela.
    internal static class ConditionMix
    {
        private const float TicksPerSecond = 60f;

        // A gravidade muda: uma lâmina de energia que liga ("zuum"), fica zumbindo ("ommm") e passa duas vezes de um lado ao outro.
        public static SoundMix Gravity()
        {
            const float Seconds = 3.6f;
            const int Harmonics = 22;
            var mix = new SoundMix(Seconds);
            double turn = 0.0;
            for (int i = 0; i < mix.Left.Length; i++)
            {
                float time = i / (float)SoundMix.Rate;
                float ignition = Hill(time / 0.7f);
                float first = Hill((time - 0.95f) / 0.75f);
                float second = Hill((time - 1.9f) / 0.9f);
                float swing = Math.Max(ignition, Math.Max(first, second));

                // Ao passar perto, sobe de tom, abre o agudo e fica mais forte.
                float start = Math.Min(1f, time / 0.3f);
                turn += 92.0 * (0.5 + 0.5 * start) * (1.0 + 0.55 * swing) / SoundMix.Rate;
                float bright = 4.5f + 6f * swing;
                float loud = 0.6f + 0.4f * swing;
                float side = 0.5f + 0.4f * (first - second);

                double left = 0.0;
                double right = 0.0;
                for (int k = 1; k <= Harmonics; k++)
                {
                    double volume = Math.Exp(-k / bright) / Math.Sqrt(k);
                    double angle = 2.0 * Math.PI * k * turn;

                    // Duas vozes quase iguais: a diferença entre elas é o que faz zumbir.
                    double beat = 2.0 * Math.PI * k * 1.7 * time;
                    double voice = Math.Sin(angle);
                    left += volume * (voice + 0.8 * Math.Sin(angle + beat));
                    right += volume * (voice + 0.8 * Math.Sin(angle - beat));
                }

                mix.Left[i] = (float)left * loud * (1.2f - side);
                mix.Right[i] = (float)right * loud * (0.2f + side);
            }

            mix.Add(SoundMix.Noise(0.5f, 61).HighPass(900f).LowPass(5000f).Shape(time => Hill(time / 0.5f)), 0f, 0.25f);
            return mix.Press(3f, 0.9f).FadeEnds(0.02f, 0.8f);
        }

        // O meteoro cai: longe quase não se ouve, e chega cada vez mais forte e mais grave até a batida.
        public static SoundMix MeteorFall()
        {
            float seconds = RainClock.Meteors().FallTicks / TicksPerSecond;
            var mix = new SoundMix(seconds);
            mix.Add(SoundMix.Slide(seconds, 1250f, 330f).Shape(time => Swell(time / seconds)), 0f, 0.3f);
            mix.Add(SoundMix.Noise(seconds, 71).HighPass(250f).LowPass(1800f).Shape(time => Swell(time / seconds)), 0f, 0.9f);
            mix.Add(SoundMix.Noise(seconds, 72).LowPass(260f).Shape(time => Swell(time / seconds)), 0f, 1.6f);
            return mix.Press(1.2f, 0.9f).FadeEnds(0.05f, 0.04f);
        }

        // Ele bate: um baque grave, a pedra que racha e os cacos.
        public static SoundMix MeteorHit()
        {
            var mix = new SoundMix(1.3f);
            mix.Add(SoundMix.Slide(0.5f, 130f, 40f).Shape(time => Decay(time, 7f)), 0f, 1f);
            mix.Add(SoundMix.Noise(1.2f, 81).LowPass(700f).Shape(time => Decay(time, 6f)), 0f, 1.7f);
            mix.Add(SoundMix.Noise(0.2f, 82).HighPass(700f).LowPass(4000f).Shape(time => Decay(time, 28f)), 0f, 0.5f);
            mix.Add(SoundMix.Crackle(1.2f, 45f, 83).HighPass(500f).LowPass(5000f).Shape(time => Decay(time, 3f)), 0.04f, 1.2f);
            return mix.Press(1.6f, 0.95f).FadeEnds(0.002f, 0.3f);
        }

        // A água sobe: a correnteza cresce com ela, com bolhas, e se acalma quando ela para.
        public static SoundMix FloodRise(float rising)
        {
            float seconds = rising + 1.2f;
            var mix = new SoundMix(seconds);
            Func<float, float> flow = time => Math.Min(1f, 0.15f + time / (rising * 0.5f)) * Math.Min(1f, (seconds - time) / 1.8f);
            mix.Add(SoundMix.Noise(seconds, 91).LowPass(420f).Shape(flow), 0f, 1.5f);
            mix.Add(SoundMix.Noise(seconds, 92).HighPass(400f).LowPass(1700f)
                .Shape(time => flow(time) * (0.35f + 0.9f * Noise.Fractal(time * 3f, 0.5f, 2, 93))), 0f, 0.55f);
            for (int i = 0; i * 0.17f < rising; i++)
            {
                float luck = Noise.Hash(i, 0, 94);
                float low = 230f + 330f * Noise.Hash(i, 1, 94);
                var bubble = SoundMix.Slide(0.09f, low, low * 1.9f).FadeEnds(0.015f, 0.05f);
                mix.Add(bubble, i * 0.17f + 0.13f * luck, 0.07f + 0.12f * luck);
            }

            return mix.Press(1.2f, 0.9f).FadeEnds(0.15f, 0.8f);
        }

        private static float Hill(float progress)
        {
            float wave = (float)Math.Sin(Math.PI * Math.Max(0f, Math.Min(1f, progress)));
            return wave * wave;
        }

        private static float Swell(float progress) => 0.03f + 0.97f * (float)Math.Pow(progress, 2.4);

        private static float Decay(float time, float perSecond) => (float)Math.Exp(-time * perSecond);
    }
}
