using BoplFixedMath;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // O gêiser do mapa de lava: a lava ferve em um lugar e, um segundo depois, sobe dali um jato que mata quem ele toca.
    //
    // Entra na simulação. O jato é uma explosão do jogo que fica acesa enquanto ele está de pé: além de matar, estoura granadas e
    // minas e acende fumaça, e as pedras nem o param nem se mexem com ele. O que aparece e se ouve fica em GeyserLook.
    internal sealed class LavaGeyser : MonoUpdatable
    {
        // Um pouco menor que o jato que se vê: quem só encosta na beira escapa.
        public static readonly Fix HalfWidth = LavaLayout.Hundredths(290);

        // Passa do lugar mais alto do mapa: nenhuma pedra é esconderijo.
        public static readonly Fix FullHeight = LavaLayout.Hundredths(3900);

        // A ordem de cada parte na simulação: depois do que já vem na cena e antes do que nasce durante a partida.
        private const int FirstHierarchyNumber = 50000000;

        // Longe de tudo, enquanto não há gêiser nenhum.
        private static readonly Vec2 Away = new Vec2(Fix.Zero, LavaLayout.Hundredths(-10000));

        private FixTransform place;
        private DPhysicsBox jet;

        public GeyserClock Clock { get; } = new GeyserClock();

        public static LavaGeyser Create(Transform parent)
        {
            var node = new GameObject("gêiser") { layer = LayerMask.NameToLayer("Explosion") };
            node.transform.SetParent(parent, false);

            // As outras partes procuram esta quando acordam.
            FixTransform place = node.AddComponent<FixTransform>();
            place.position = Away;
            place.rotation = Fix.Zero;

            DPhysicsBox jet = node.AddComponent<DPhysicsBox>();
            jet.HierarchyNumber = FirstHierarchyNumber;
            jet.enabled = false;

            // É por ela que o jogador sabe quem o matou: ninguém, como na queda na água.
            Explosion explosion = node.AddComponent<Explosion>();
            explosion.HierarchyNumber = FirstHierarchyNumber + 1;
            explosion.PlayerOwnerId = Constants.ENVIRONMENTAL_PLAYER_ID;
            explosion.hitBoxActiveOnlyFirstFrame = false;

            LavaGeyser geyser = node.AddComponent<LavaGeyser>();
            geyser.HierarchyNumber = FirstHierarchyNumber + 2;
            geyser.place = place;
            geyser.jet = jet;
            return geyser;
        }

        public override void Init()
        {
        }

        public override void UpdateSim(Fix SimDeltaTime)
        {
            // Com o tempo parado, o jato fica como está e continua queimando quem entrar nele.
            if (GameTime.IsTimeStopped())
            {
                return;
            }

            // Vale também antes de os jogadores nascerem.
            bool noRound = GameSessionHandler.HasGameEnded();
            if (noRound && !Clock.Burns)
            {
                Clock.Rest();
            }
            else
            {
                Clock.Step(Updater.RandomInt);
            }

            // O jato que ainda está de pé quando a rodada acaba termina de cair, mas não queima quem venceu.
            jet.enabled = Clock.Burns && !noRound;
            if (Clock.Stage == GeyserStage.Quiet)
            {
                place.position = Away;
                return;
            }

            // Todo passo de novo, porque a habilidade que muda o tamanho das coisas também alcança o jato.
            Fix half = FullHeight * Clock.Height / (Fix)2L;
            jet.SetExtents(new Vec2(HalfWidth * Clock.Width, half));
            place.position = new Vec2((Fix)(long)Clock.X, Constants.WATER_HEIGHT + half);
        }

        private void Awake()
        {
            Updater.RegisterUpdatable(this);
        }
    }
}
