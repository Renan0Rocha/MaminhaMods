namespace BoplMorePlayers.Maps
{
    internal enum MapCondition
    {
        None,
        LowGravity,
        Meteors,
        Flood,
    }

    // Que condição a rodada tem: no máximo uma, e quase sempre nenhuma. Sai da semente da rodada, que todos na sala já recebem, sem gastar
    // nenhum sorteio da simulação.
    internal static class ConditionDraw
    {
        // Em mil rodadas.
        public const int LowGravity = 80;
        public const int Meteors = 50;
        public const int Flood = 20;

        // O espaço não tem água para subir.
        public static MapCondition From(uint seed, bool hasWater)
        {
            int roll = Roll(seed);
            if (roll < LowGravity)
            {
                return MapCondition.LowGravity;
            }

            if (roll < LowGravity + Meteors)
            {
                return MapCondition.Meteors;
            }

            return roll < LowGravity + Meteors + Flood && hasWater ? MapCondition.Flood : MapCondition.None;
        }

        // De 0 a 999. A semente é o relógio do PC: é preciso misturar, para duas parecidas darem números diferentes (SplitMix64).
        private static int Roll(uint seed)
        {
            ulong mixed = seed + 0x9E3779B97F4A7C15UL;
            mixed = (mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9UL;
            mixed = (mixed ^ (mixed >> 27)) * 0x94D049BB133111EBUL;
            return (int)((mixed ^ (mixed >> 31)) % 1000);
        }
    }
}
