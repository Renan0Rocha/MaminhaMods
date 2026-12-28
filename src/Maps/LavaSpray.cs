using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Partículas soltas uma a uma por quem usa: gotas, bolhas ou fagulhas.
    internal sealed class LavaSpray
    {
        private readonly ParticleSystem system;
        private float owed;

        // fall: quanto a velocidade delas para baixo cresce por segundo. stretch: quanto se esticam para o lado em que voam; com zero,
        // ficam sempre em pé. size: o tamanho ao longo da vida, de 0 a 1.
        public LavaSpray(Transform parent, string name, Material material, int order, float fall, float stretch, AnimationCurve size)
        {
            var node = new GameObject(name);
            node.transform.SetParent(parent, false);
            system = node.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;

            // Não usa a gravidade da Unity: o jogo tem a dele e pode ter desligado a outra.
            ParticleSystem.ForceOverLifetimeModule force = system.forceOverLifetime;
            force.enabled = fall > 0f;
            force.space = ParticleSystemSimulationSpace.World;
            force.y = -fall;

            ParticleSystem.SizeOverLifetimeModule growth = system.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1f, size);

            // Só o que voa esfria: a bolha estoura no lugar, ainda quente.
            var cooling = new Gradient();
            cooling.SetKeys(
                new[] { new GradientColorKey(Color.white, 0.35f), new GradientColorKey(new Color(0.85f, 0.42f, 0.3f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = stretch > 0f;
            color.color = cooling;

            var renderer = node.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingLayerName = "explosion";
            renderer.sortingOrder = order;

            renderer.renderMode = stretch > 0f ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            renderer.velocityScale = stretch;
            renderer.lengthScale = 1f;
            system.Play();
        }

        // Quantas soltar neste quadro para sair essa média por segundo.
        public int Due(float perSecond, float seconds)
        {
            owed += perSecond * seconds;
            int count = (int)owed;
            owed -= count;
            return count;
        }

        public void Throw(Vector2 from, Vector2 speed, float size, float seconds, Color color)
        {
            system.Emit(new ParticleSystem.EmitParams { position = from, velocity = speed, startSize = size, startLifetime = seconds, startColor = color }, 1);
        }

        public void Clear() => system.Clear();

        public void Hold(bool stopped)
        {
            if (stopped)
            {
                system.Pause();
            }
            else
            {
                system.Play();
            }
        }
    }
}
