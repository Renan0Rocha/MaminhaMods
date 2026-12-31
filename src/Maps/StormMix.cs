using System;

namespace BoplMorePlayers.Maps
{
    // Um som da tempestade: o volume e a receita. Os volumes foram medidos contra os sons do jogo: o primeiro raio fica na altura do raio
    // da bobina de Tesla, e o que mata, na de uma explosão.
    internal sealed class StormSound
    {
        public static readonly StormSound Gather = new StormSound("stormGather", 0.22f, StormMix.Gather);
        public static readonly StormSound Charge = new StormSound("stormCharge", 0.28f, StormMix.Charge);
        public static readonly StormSound Bolt = new StormSound("stormBolt", 0.42f, StormMix.Bolt);
        public static readonly StormSound Deadly = new StormSound("stormDeadly", 0.46f, StormMix.Deadly);
        public static readonly StormSound[] All = { Gather, Charge, Bolt, Deadly };

        public readonly string Name;
        public readonly float Volume;
        public readonly Func<Func<string, Recording>, SoundMix> Mix;

        private StormSound(string name, float volume, Func<Func<string, Recording>, SoundMix> mix)
        {
            Name = name;
            Volume = volume;
            Mix = mix;
        }
    }

    // As receitas, feitas de pedaços dos sons do jogo, como as da lava. O raio e a carga são os da bobina de Tesla, que também dão o
    // desenho dele.
    internal static class StormMix
    {
        // As nuvens chegam quatro segundos antes do raio, e a carga começa dois segundos antes dele (StormClock).
        public const float WarningSeconds = 2f;

        // Um segundo antes do raio a mira trava.
        private const float Lock = WarningSeconds - 1f;

        // Os sons do jogo que as receitas pedem.
        public static readonly string[] Ingredients =
        {
            "lightning", "loadLightning", "CreepyAmbientElectrical", "beamSparks1", "beamSparks2", "beamSparks3", "airWave", "explosion", "mineExplosion",
        };

        // As nuvens se juntam: um trovão longe, que rola devagar, e o vento que vem com elas.
        public static SoundMix Gather(Func<string, Recording> game)
        {
            var mix = new SoundMix(WarningSeconds);
            mix.Add(game("lightning").Play(0.4f, 2f).LowPass(900f), 0f, 1.6f);
            mix.Add(game("mineExplosion").Play(0.75f, 2f, 0.1f).LowPass(500f).Shape(Roll), 0f, 0.9f);
            mix.Add(game("airWave").Play(0.75f, 2f, 0.25f).LowPass(2500f), 0f, 1.6f);
            return mix.Press(1.3f, 0.95f).FadeEnds(0.12f, 0.45f);
        }

        // A carga: um zumbido que sobe e estalos cada vez mais fortes. Quando a mira trava, entra a carga da bobina, que chega ao máximo
        // bem na hora do raio.
        public static SoundMix Charge(Func<string, Recording> game)
        {
            var mix = new SoundMix(WarningSeconds);
            mix.Add(game("CreepyAmbientElectrical").Speed(1f, 2.2f, 2f, 1f).Shape(time => 0.2f + 0.2f * time * time), 0f, 9f);
            mix.Add(game("beamSparks3").Play(0.8f, 1.2f).Shape(time => 0.4f + 0.3f * time), 0f, 1f);
            mix.Add(game("beamSparks2").Play(0.9f, 1.1f), Lock, 1.6f);
            mix.Add(game("beamSparks1").Play(0.8f, 0.6f).Shape(time => 1f + time), Lock + 0.5f, 1.8f);
            mix.Add(game("loadLightning").Play(1f, 1f, 0.05f), Lock, 0.8f);
            return mix.Press(1.4f, 0.95f).FadeEnds(0.03f, 0.02f);
        }

        // O raio que empurra: o estalo da bobina, com o corpo dele mais devagar por baixo, e o baque onde ele bate.
        public static SoundMix Bolt(Func<string, Recording> game)
        {
            var mix = new SoundMix(2.2f);
            mix.Add(game("lightning").Play(1f, 2.2f), 0f, 1.5f);
            mix.Add(game("lightning").Play(0.6f, 2.2f).LowPass(2200f), 0.01f, 1.4f);
            mix.Add(game("explosion").Play(1.1f, 1f, 0.09f).LowPass(1200f).Shape(time => Decay(time, 5f)), 0f, 0.6f);
            return mix.Press(1.6f, 0.95f).FadeEnds(0.002f, 0.5f);
        }

        // O raio que mata: mais grave e mais comprido, com um segundo estalo e o trovão que fica rolando.
        public static SoundMix Deadly(Func<string, Recording> game)
        {
            var mix = new SoundMix(3.4f);
            mix.Add(game("lightning").Play(0.85f, 3f), 0f, 1.7f);
            mix.Add(game("lightning").Play(0.95f, 2f), 0.2f, 0.9f);
            mix.Add(game("lightning").Play(0.5f, 3.2f).LowPass(1800f), 0.01f, 1.6f);
            mix.Add(game("explosion").Play(0.8f, 2f, 0.09f).Shape(time => Decay(time, 2.5f)), 0f, 0.9f);
            mix.Add(game("mineExplosion").Play(0.9f, 3.4f).Shape(time => Decay(time, 0.7f)), 0f, 1f);
            return mix.Press(1.7f, 0.95f).FadeEnds(0.002f, 0.8f);
        }

        // Um trovão que vem e vai duas vezes.
        private static float Roll(float time) => 0.55f + 0.45f * (float)Math.Cos(2.0 * Math.PI * time / 0.9);

        // Quanto sobra depois de um tempo: some depressa no começo e devagar no fim.
        private static float Decay(float time, float perSecond) => (float)Math.Exp(-time * perSecond);
    }
}
