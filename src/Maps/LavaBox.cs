using BoplFixedMath;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Uma caixa que mata quem ela toca: o jato do gêiser, uma queda ou uma bola de lava. É uma explosão do jogo que fica acesa enquanto
    // está ligada: além de matar, estoura granadas e minas e acende fumaça, e as pedras nem a param nem se mexem com ela.
    internal sealed class LavaBox
    {
        // Quantos lugares na ordem da simulação cada uma ocupa.
        public const int Numbers = 2;

        // Longe de tudo.
        private static readonly Vec2 away = new Vec2(Fix.Zero, LavaLayout.Hundredths(-10000));

        private readonly FixTransform place;
        private readonly DPhysicsBox box;

        // number: a ordem dela na simulação, depois do que já vem na cena e antes do que nasce durante a partida.
        public LavaBox(GameObject node, Transform parent, int number)
        {
            node.layer = LayerMask.NameToLayer("Explosion");
            node.transform.SetParent(parent, false);

            // As outras partes procuram esta quando acordam.
            place = node.AddComponent<FixTransform>();
            place.position = away;
            place.rotation = Fix.Zero;

            box = node.AddComponent<DPhysicsBox>();
            box.HierarchyNumber = number;
            box.enabled = false;

            // É por ela que o jogador sabe quem o matou: ninguém, como na queda na água.
            Explosion explosion = node.AddComponent<Explosion>();
            explosion.HierarchyNumber = number + 1;
            explosion.PlayerOwnerId = Constants.ENVIRONMENTAL_PLAYER_ID;
            explosion.hitBoxActiveOnlyFirstFrame = false;
        }

        // A cada passo, porque a habilidade que muda o tamanho das coisas também a alcança.
        public void Show(Vec2 center, Vec2 half, bool burns)
        {
            box.enabled = burns;
            box.SetExtents(half);
            place.position = center;
        }

        public void Hide()
        {
            box.enabled = false;
            place.position = away;
        }
    }
}
