using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    // Quanto uma pedra pende, em radianos: para o lado em que há mais gente, e tanto mais quanto mais longe do meio cada um está. Entra
    // na simulação: um passo de cada vez (60 por segundo) e nunca float, para sair igual em todos os PCs.
    internal sealed class RockTilt
    {
        // Uma pessoa na ponta. Duas na mesma ponta já dão o máximo.
        public static readonly Fix OnePerson = LavaLayout.Hundredths(20);
        public static readonly Fix Most = LavaLayout.Hundredths(35);

        // De reta ao máximo em pouco mais de 1 segundo: dá tempo de perceber e voltar.
        public static readonly Fix PerTick = (Fix)5L / (Fix)1000L;

        // Positivo levanta o lado direito, como os ângulos do jogo.
        public Fix Angle { get; private set; }

        // Onde uma pessoa está na pedra: -1 na ponta esquerda, 0 no meio e 1 na direita.
        public static Fix Place(Fix offset, Fix halfWidth) => Fix.Clamp(offset / halfWidth, -Fix.One, Fix.One);

        // load é a soma dos lugares de todos que estão nela. Devolve quanto o ângulo mudou.
        public Fix Step(Fix load)
        {
            Fix target = Fix.Clamp(-load * OnePerson, -Most, Most);
            Fix change = Fix.Clamp(target - Angle, -PerTick, PerTick);
            Angle += change;
            return change;
        }
    }
}
