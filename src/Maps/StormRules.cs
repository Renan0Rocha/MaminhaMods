using BoplFixedMath;

namespace BoplMorePlayers.Maps
{
    // Geometria em ponto fixo, independente do zoom e da resolução de cada PC.
    internal static class StormRules
    {
        // No espaço a gravidade é baixa e todos se movem muito mais, também no alto: lá não há de que punir ninguém.
        public static bool FallsIn(LevelType level) => level != LevelType.space;

        public static Fix Limit(Fix top, Fix water) => top - (top - water) / (Fix)4L;
        public static Fix Distance(Fix x, Fix other) => x > other ? x - other : other - x;

        public static bool Touches(Vec2 p, Fix x, Fix end) =>
            p.y >= end && Distance(p.x, x) <= (Fix)1L;

        public static bool Absorbs(Vec2 center, Fix mass, Fix x, Fix end) =>
            mass > Fix.Zero && center.y > end && Distance(x, center.x) <= (Fix)4L;

        public static int Resistance(Fix scale, Fix original)
        {
            Fix ratio = original > Fix.Zero ? scale / original : scale;
            if (ratio > LavaLayout.Hundredths(110)) return 4;
            if (ratio < LavaLayout.Hundredths(90)) return 2;
            return 3;
        }
    }
}
