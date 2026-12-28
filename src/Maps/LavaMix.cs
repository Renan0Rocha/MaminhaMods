using System;

namespace BoplMorePlayers.Maps
{
    // Um som da lava: o nome que o jogo dá a ele, o volume e a receita. Os volumes foram medidos contra os sons do jogo: a queda e o
    // aviso ficam na altura de um motor de foguete ligando, e o jato, na de uma mina estourando.
    internal sealed class LavaSound
    {
        public static readonly LavaSound Splash = new LavaSound("lavaSplash", 0.24f, LavaMix.Splash);
        public static readonly LavaSound Warning = new LavaSound("lavaWarning", 0.24f, LavaMix.Warning);
        public static readonly LavaSound Burst = new LavaSound("lavaBurst", 0.56f, LavaMix.Burst);
        public static readonly LavaSound[] All = { Splash, Warning, Burst };

        public readonly string Name;
        public readonly float Volume;
        public readonly Func<Func<string, Recording>, SoundMix> Mix;

        private LavaSound(string name, float volume, Func<Func<string, Recording>, SoundMix> mix)
        {
            Name = name;
            Volume = volume;
            Mix = mix;
        }
    }

    // As receitas. O mod não leva nenhum arquivo de som: cada um nasce de pedaços dos sons que o jogo já tem, tocados mais devagar e
    // filtrados, com chiado e notas feitos por conta.
    internal static class LavaMix
    {
        private const float TicksPerSecond = 60f;

        // Os sons do jogo que as receitas pedem.
        public static readonly string[] Ingredients =
        {
            "waterSplash", "startEngine", "transform2", "drill_underground_loop", "loopEngine", "explosion", "waterExplosion", "smokeExplosion1",
        };

        // Alguém cai na lava: um baque grosso, o fogo que pega, o chiado que vai sumindo e umas bolhas depois.
        public static SoundMix Splash(Func<string, Recording> game)
        {
            var mix = new SoundMix(2.4f);

            // O respingo da água pela metade da velocidade e sem o agudo já parece uma coisa bem mais pesada. Entra no meio dele, bem
            // na batida mais forte.
            mix.Add(game("waterSplash").Play(0.5f, 1.6f, 0.115f).LowPass(1600f).Shape(time => Decay(time, 1.8f)), 0f, 2.4f);
            mix.Add(SoundMix.Slide(0.3f, 150f, 48f).Shape(time => Decay(time, 11f)), 0f, 0.4f);
            mix.Add(game("startEngine").Play(0.9f, 1.8f, 0.15f).Shape(time => Decay(time, 2.4f)), 0.02f, 0.26f);
            mix.Add(Sizzle(2.35f, 31).Shape(time => Math.Min(1f, time / 0.05f) * Decay(time, 1.7f)), 0.05f, 0.5f);
            AddBubble(mix, game, 0.52f, 0.62f, 0.36f);
            AddBubble(mix, game, 0.8f, 0.78f, 0.24f);
            AddBubble(mix, game, 0.95f, 0.55f, 0.26f);
            AddBubble(mix, game, 1.42f, 0.68f, 0.14f);
            return mix.Press(1.5f, 0.95f).FadeEnds(0.002f, 0.4f);
        }

        // O aviso do gêiser, do tamanho exato dele: o chão ronca cada vez mais agudo e mais alto, e as bolhas se atropelam.
        public static SoundMix Warning(Func<string, Recording> game)
        {
            const float Seconds = GeyserClock.WarningTicks / TicksPerSecond;
            var mix = new SoundMix(Seconds);
            mix.Add(game("drill_underground_loop").Speed(0.6f, 1.35f, Seconds).Shape(time => 0.3f + 0.7f * time * time), 0f, 1f);
            mix.Add(game("loopEngine").Speed(0.6f, 1.9f, Seconds).Shape(time => 0.1f + 0.9f * time * time), 0f, 1.5f);

            // A pressão que escapa: o chiado entra do grave para o agudo.
            mix.Add(SoundMix.Noise(Seconds, 41).HighPass(350f).LowPass(900f).Shape(time => time), 0f, 0.3f);
            mix.Add(SoundMix.Noise(Seconds, 42).HighPass(900f).LowPass(2600f).Shape(time => time * time * time), 0f, 0.2f);
            mix.Add(SoundMix.Noise(Seconds, 43).HighPass(2600f).Shape(time => (float)Math.Pow(time, 6f)), 0f, 0.16f);

            float at = 0f;
            for (int i = 0; at < Seconds - 0.1f; i++)
            {
                float luck = Noise.Hash(i, 0, 44);
                AddBubble(mix, game, at, 0.55f + 0.4f * at + 0.25f * luck, 0.35f + 0.25f * at);
                at += (0.16f - 0.1f * at) * (0.7f + 0.6f * luck);
            }

            return mix.Press(1.4f, 0.95f).FadeEnds(0.03f, 0.03f);
        }

        // O jato: o estouro, o ronco enquanto ele está de pé, a lava que cai de volta e o chiado que sobra.
        public static SoundMix Burst(Func<string, Recording> game)
        {
            const float Falls = (GeyserClock.RisingTicks + GeyserClock.StandingTicks) / TicksPerSecond;
            const float Over = Falls + GeyserClock.FallingTicks / TicksPerSecond;
            var mix = new SoundMix(3f);

            // O som da explosão do jogo começa com um pedacinho de silêncio.
            mix.Add(game("explosion").Play(0.8f, 2f, 0.07f).Shape(time => Decay(time, 2.2f)), 0f, 1.5f);
            mix.Add(game("waterExplosion").Play(0.9f, 2.6f).Shape(time => Decay(time, 1f)), 0f, 0.5f);
            mix.Add(game("smokeExplosion1").Play(1f, 1.2f, 0.13f).Shape(time => Decay(time, 3f)), 0f, 0.35f);
            mix.Add(game("waterSplash").Play(0.7f, 1.2f, 0.115f).LowPass(4000f), 0f, 2.5f);

            Func<float, float> jet = time => Math.Min(1f, time / 0.1f) * Math.Min(1f, Math.Max(0f, (Over + 0.1f - time) / (Over + 0.1f - Falls)));
            mix.Add(game("loopEngine").Speed(1.5f, 0.8f, Over + 0.1f).Shape(jet), 0f, 1.2f);
            mix.Add(SoundMix.Noise(Over + 0.1f, 51).HighPass(400f).LowPass(3000f)
                .Shape(time => jet(time) * (0.4f + 0.8f * Noise.Fractal(time * 26f, 0.5f, 2, 52))), 0f, 0.3f);

            mix.Add(game("waterSplash").Play(0.55f, 1.6f, 0.115f).LowPass(1800f).Shape(time => Decay(time, 1f)), Over - 0.06f, 1.7f);
            mix.Add(Sizzle(2.9f, 53).Shape(time => Math.Min(1f, time / 0.1f) * Decay(time, 0.9f)), 0.05f, 0.42f);
            AddBubble(mix, game, Over + 0.4f, 0.62f, 0.34f);
            AddBubble(mix, game, Over + 0.6f, 0.75f, 0.22f);
            AddBubble(mix, game, Over + 0.95f, 0.55f, 0.2f);
            return mix.Press(1.6f, 0.95f).FadeEnds(0.002f, 0.5f);
        }

        // A bolha de quando o jogador muda de forma, só a metade final dela e mais devagar: inteira, vira um assobio.
        private static void AddBubble(SoundMix mix, Func<string, Recording> game, float at, float speed, float volume)
        {
            float seconds = 0.12f / speed;
            mix.Add(game("transform2").Play(speed, seconds, 0.06f).FadeEnds(0.012f, 0.03f), at, volume);
        }

        // Um chiado que não para quieto, com estalos de brasa.
        private static SoundMix Sizzle(float seconds, int seed)
        {
            return SoundMix.Noise(seconds, seed).HighPass(2600f).LowPass(8500f)
                .Shape(time => 0.3f + 1.1f * Noise.Fractal(time * 24f, 0.5f, 3, seed + 1))
                .Add(SoundMix.Crackle(seconds, 40f, seed + 2).HighPass(1500f), 0f, 2.4f);
        }

        // Quanto sobra depois de um tempo: some depressa no começo e devagar no fim.
        private static float Decay(float time, float perSecond) => (float)Math.Exp(-time * perSecond);
    }
}
