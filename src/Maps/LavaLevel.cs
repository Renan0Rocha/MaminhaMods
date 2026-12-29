using System;
using System.Linq;
using BoplFixedMath;
using UnityEngine.SceneManagement;

namespace BoplMorePlayers.Maps
{
    // Os mapas de lava (LavaLayout.Maps) são fases a mais, depois das do jogo. Não dá para acrescentar uma cena a um jogo pronto, então
    // eles abrem a cena de uma fase do jogo e, antes de a partida ler as plataformas, mudam o lugar, o tamanho e o peso de cada uma.
    //
    // Cair na lava mata sem nenhuma regra nova: ela fica exatamente onde era a água. As novidades são o gêiser
    // (LavaGeyser), os perigos de cada mapa (LavaHazards) e as pedras que se mexem (LavaMover). Aqui só há o que entra na simulação; a
    // aparência fica em LavaLook, que não pode mudar nada daqui.
    public static class LavaLevel
    {
        private const int FirstLevelScene = 6;

        // A fase "e 21": 8 plataformas soltas sobre a água, sem caminho nem órbita.
        private const byte BaseLevel = 84;

        // O número da primeira fase de lava; as outras vêm logo depois dela.
        internal static int First => SceneManager.sceneCountInBuildSettings - FirstLevelScene;

        // Quantas fases há com as do mod.
        internal static int Count => First + LavaLayout.Maps.Length;

        internal static bool IsCurrent => IsLava(GameSession.CurrentLevel());

        // O mapa da rodada em andamento, ou nulo se ela não é na lava.
        internal static LavaMap Map { get; private set; }

        // A rodada em andamento é na lava. Não é o mesmo que IsCurrent: quando a rodada acaba, o número já é o da próxima fase. E o
        // tutorial, que não é uma fase, também tem água.
        internal static bool IsOpen => Map != null && SceneManager.GetActiveScene().buildIndex == FirstLevelScene + BaseLevel;

        // Chamado quando qualquer fase abre.
        internal static bool Open()
        {
            LavaWater.Raise(Fix.Zero);
            Map = IsCurrent ? LavaLayout.Maps[GameSession.CurrentLevel() - First] : null;
            return Map != null;
        }

        internal static bool IsLava(int level) => level >= First && level < Count;

        // Chamado quando se sabe qual é a próxima fase.
        internal static void PrepareLook(int nextLevel)
        {
            if (IsLava(nextLevel))
            {
                LavaLook.PrepareRocks(LavaLayout.Maps[nextLevel - First]);
            }
        }

        // Público porque o IL do jogo passa a chamar este método no lugar de GameSession.CurrentLevel (LevelScenePatch).
        public static byte SceneLevel() => IsCurrent ? BaseLevel : GameSession.CurrentLevel();

        internal static void Build(GameSessionHandler session)
        {
            StickyRoundedRectangle[] grounds = session.Level.transform.root.GetComponentsInChildren<StickyRoundedRectangle>();
            string[] expected = LavaLayout.ScenePlatforms;
            string[] found = grounds.Select(ground => ground.name).ToArray();
            if (!found.SequenceEqual(expected))
            {
                // Só acontece se uma atualização do jogo trocar as cenas de lugar. A versão do jogo é a mesma para todos na sala,
                // então a fase abre igual, sem a lava, em todos os PCs.
                throw new InvalidOperationException($"A cena do mapa de lava mudou: esperava {string.Join(", ", expected)} e achei {string.Join(", ", found)}.");
            }

            for (int i = 0; i < grounds.Length; i++)
            {
                Place(grounds[i], Map.Rocks[i]);
            }

            session.teamSpawns = (Vec2[])Map.Spawns.Clone();
            LavaHazards.Create(session.Level.transform.root, Map, grounds);
            foreach (LavaMotion motion in Map.Motions)
            {
                LavaMover.Create(session.Level.transform.root, grounds[motion.Rock], Map.Rocks[motion.Rock], motion);
            }
        }

        // A Unity não garante a ordem em que os componentes acordam: muda o valor guardado na cena e o que já foi lido dela.
        private static void Place(StickyRoundedRectangle ground, LavaRock rock)
        {
            FixTransform place = ground.GetComponent<FixTransform>();
            Vec2 right = new Vec2(rock.Angle);
            place._position = rock.Position;
            place._rotation = rock.Angle;
            place._right = right;
            place._up = Vec2.MulByI(right);
            place.position = rock.Position;
            place.rotation = rock.Angle;
            place.SyncTransform();

            DPhysicsRoundedRect shape = ground.GetComponent<DPhysicsRoundedRect>();
            shape.startExtents = new Vec2(rock.HalfWidth, rock.HalfHeight);
            shape.startRadius = rock.Radius;

            BoplBody body = ground.GetComponent<BoplBody>();
            body.mass = rock.Mass;
            body.momentOfInertia = rock.MomentOfInertia;
            ground.GetComponent<AnimateVelocity>().rotationSpeed = rock.RotationSpeed;
        }
    }
}
