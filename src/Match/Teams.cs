using System;

namespace BoplMorePlayers.Match
{
    internal static class Teams
    {
        // O n-ésimo time livre (n = 1 é o primeiro), ou -1 se não houver tantos.
        public static int NthFree(int n, int teamCount, Func<int, bool> isTaken)
        {
            for (int team = 0; team < teamCount; team++)
            {
                if (!isTaken(team) && --n == 0)
                {
                    return team;
                }
            }

            return -1;
        }
    }
}
