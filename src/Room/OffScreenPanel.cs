namespace BoplMorePlayers.Room
{
    // Os painéis de uma vaga da sala local (entrar, escolher, pronto e lista de habilidades) esperam a vez fora da tela, a
    // uma distância medida na escala da vaga. Se só a vaga encolhesse, a distância encolheria junto e eles apareceriam na
    // borda da tela.
    internal sealed class OffScreenPanel
    {
        private readonly AnimateInOutUI animation;
        private readonly float start;
        private readonly float end;

        public OffScreenPanel(AnimateInOutUI animation)
        {
            this.animation = animation;
            start = animation.startHeight;
            end = animation.endHeight;
        }

        // boxScale: 1 = tamanho original da vaga.
        public void KeepDistance(float boxScale)
        {
            animation.startHeight = start / boxScale;
            animation.endHeight = end / boxScale;

            // Durante a animação, AnimateInOutUI já usa os valores novos; quem está parado lá fora não se move sozinho.
            if (animation.animatingIn && animation.reverse && animation.timeSinceAnimateIn <= 0f)
            {
                MoveTo(animation.startHeight);
            }
            else if (!animation.animatingIn && !animation.reverse && animation.timeSinceAnimateOut >= animation.animate01.Duration())
            {
                MoveTo(animation.endHeight);
            }
        }

        private void MoveTo(float height)
        {
            for (int i = 0; i < animation.animatedTransforms.Length; i++)
            {
                animation.UpdatePos(animation.animatedTransforms[i], height);
            }
        }
    }
}
