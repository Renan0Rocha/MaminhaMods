using BoplFixedMath;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // O gêiser do mapa de lava: a lava ferve em um lugar e, um segundo depois, sobe dali um jato que mata quem ele toca.
    //
    // Entra na simulação. O jato é uma LavaBox; o que aparece e se ouve fica em GeyserLook.
    internal sealed class LavaGeyser : MonoUpdatable
    {
        // Um pouco menor que o jato que se vê: quem só encosta na beira escapa.
        public static readonly Fix HalfWidth = LavaLayout.Hundredths(290);

        // Passa do lugar mais alto do mapa: nenhuma pedra é esconderijo.
        public static readonly Fix FullHeight = LavaLayout.Hundredths(3900);

        // A ordem na simulação do gêiser sorteado: depois do que já vem na cena e antes do que nasce durante a partida.
        public const int FirstHierarchyNumber = 50000000;

        // Quantos lugares nessa ordem cada gêiser ocupa.
        public const int Numbers = LavaBox.Numbers + 1;

        private LavaBox jet;

        public GeyserClock Clock { get; private set; }

        public static LavaGeyser Create(Transform parent, GeyserClock clock, int number)
        {
            var node = new GameObject("gêiser");
            var jet = new LavaBox(node, parent, number);
            LavaGeyser geyser = node.AddComponent<LavaGeyser>();
            geyser.HierarchyNumber = number + LavaBox.Numbers;
            geyser.Clock = clock;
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

            if (Clock.Stage == GeyserStage.Quiet)
            {
                jet.Hide();
                return;
            }

            // O jato que ainda está de pé quando a rodada acaba termina de cair, mas não queima quem venceu.
            Fix half = FullHeight * Clock.Height / (Fix)2L;
            jet.Show(new Vec2((Fix)(long)Clock.X, LavaWater.Base + half), new Vec2(HalfWidth * Clock.Width, half), Clock.Burns && !noRound);
        }

        private void Awake()
        {
            Updater.RegisterUpdatable(this);
        }
    }
}
