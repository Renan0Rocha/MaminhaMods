using System.Collections.Generic;
using System.Linq;
using BoplFixedMath;

namespace BoplMorePlayers.Match
{
    // Onde cada jogador nasce quando há mais gente do que os níveis preveem: mais de 4 jogadores, ou 3 ou mais no mesmo
    // time (o original empilha o 3º e o 4º companheiros quando os números dos times não são seguidos).
    // Roda dentro da simulação: tudo aqui sai igual em todas as máquinas (ver SpawnPlanner).
    internal static class SpawnPlan
    {
        private const int OriginalPlayers = 4;
        private const int OriginalTeamSize = 2;

        // Um ponto por jogador, na ordem de PlayerHandler.PlayerList(). Nulo = posições originais.
        private static Vec2[] positions;
        private static int nextPlayer;

        // Antes de GameSessionHandler.SpawnPlayers.
        public static void Prepare(GameSessionHandler session)
        {
            positions = null;
            nextPlayer = 0;

            List<Player> players = PlayerHandler.Get().PlayerList();
            bool hasLargeTeam = players.GroupBy(player => player.Team).Any(team => team.Count() > OriginalTeamSize);
            if (players.Count <= OriginalPlayers && !hasLargeTeam)
            {
                return;
            }

            int[] teams = session.DifferentTeams();
            var planner = new SpawnPlanner(ReadPlatforms(session), session.teamSpawns);
            Vec2[] teamSpawns = planner.Extend(teams.Length);
            if (teams.Length > session.teamSpawns.Length)
            {
                // SpawnPlayers lê teamSpawns[índice do time] antes de perguntar a Next.
                session.teamSpawns = teamSpawns;
                GameSessionHandler.playerSpawns_readonly = teamSpawns;
            }

            var occupied = new List<Vec2>(teamSpawns);
            var spawnedTeams = new HashSet<int>();
            positions = new Vec2[players.Count];
            for (int i = 0; i < players.Count; i++)
            {
                Vec2 teamSpawn = teamSpawns[System.Array.IndexOf(teams, players[i].Team)];
                if (spawnedTeams.Add(players[i].Team))
                {
                    positions[i] = teamSpawn;
                    continue;
                }

                positions[i] = planner.Near(teamSpawn, occupied);
                occupied.Add(positions[i]);
            }
        }

        // Chamado por SpawnPlayers uma vez por jogador, em ordem.
        public static Vec2 Next(Vec2 originalPosition)
        {
            return positions == null || nextPlayer >= positions.Length ? originalPosition : positions[nextPlayer++];
        }

        // Posições finais, e não as do momento: nesta hora as plataformas ainda estão entrando na tela.
        private static List<SpawnPlatform> ReadPlatforms(GameSessionHandler session)
        {
            var platforms = new List<SpawnPlatform>();
            for (int i = 0; i < session.grounds.Length; i++)
            {
                StickyRoundedRectangle ground = session.grounds[i];
                if (ground == null || ground.IsDestroyed)
                {
                    continue;
                }

                var rect = ground.GetComponent<DPhysicsRoundedRect>();
                var transform = ground.GetComponent<FixTransform>();
                if (rect == null || transform == null)
                {
                    continue;
                }

                Vec2 center = session.targetPositions[i] + Vec2.ComplexMul(transform.offset, transform.right);
                bool drifts = ground.GetComponent<VectorFieldPlatform>() != null || ground.GetComponent<AntiLockPlatform>() != null;
                platforms.Add(new SpawnPlatform(center, transform.right, rect.CalcExtents(), rect.radius, drifts));
            }

            return platforms;
        }
    }
}
