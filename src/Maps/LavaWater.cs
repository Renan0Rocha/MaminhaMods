using BoplFixedMath;
using HarmonyLib;

namespace BoplMorePlayers.Maps
{
    // A altura da lava, que a maré muda. O jogo a guarda em dois lugares: Constants.WATER_HEIGHT e
    // SceneBounds.WaterHeight, que mata quem cai. O segundo é só de leitura, e a leitura é curta demais para um patch: o jogo pronto a
    // copia para dentro de quem a chama. Então quem muda é o valor guardado.
    internal static class LavaWater
    {
        // A de sempre.
        public static readonly Fix Base = Constants.WATER_HEIGHT;

        private static readonly AccessTools.FieldRef<Fix> deadly =
            AccessTools.StaticFieldRefAccess<Fix>(AccessTools.Field(typeof(SceneBounds), nameof(SceneBounds.waterHeight)));

        private static readonly Fix deadlyBase = deadly();

        // Quanto ela está acima da de sempre.
        public static Fix Raised { get; private set; }

        public static void Raise(Fix height)
        {
            Raised = height;
            Constants.WATER_HEIGHT = Base + height;
            deadly() = deadlyBase + height;
        }
    }
}
