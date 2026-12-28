using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Fagulhas que sobem da lava, atrás das pedras. O acaso delas é do sistema de partículas da Unity, que não é o da simulação.
    internal sealed class LavaSparks : MonoBehaviour
    {
        private const float HalfWidth = 62f;

        private ParticleSystem sparks;

        public static void Create(Transform parent, Material material, Texture texture)
        {
            var node = new GameObject("fagulhas");
            node.transform.SetParent(parent, false);
            node.transform.position = new Vector3(0f, -9f, 0f);
            ParticleSystem sparks = node.AddComponent<ParticleSystem>();
            node.AddComponent<LavaSparks>().sparks = sparks;

            ParticleSystem.MainModule main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.8f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.86f, 0.42f), new Color(1f, 0.42f, 0.1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 220;

            // Começa como se já estivesse subindo há um tempo.
            main.prewarm = true;
            ParticleSystem.EmissionModule emission = sparks.emission;
            emission.rateOverTime = 26f;

            // Uma caixa deitada, com a frente dela virada para cima.
            ParticleSystem.ShapeModule shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            shape.scale = new Vector3(HalfWidth * 2f, 0.1f, 8f);

            ParticleSystem.NoiseModule noise = sparks.noise;
            noise.enabled = true;
            noise.strength = 1.1f;
            noise.frequency = 0.16f;
            noise.scrollSpeed = 0.2f;

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.55f, 0.4f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = sparks.colorOverLifetime;
            color.enabled = true;
            color.color = fade;

            var renderer = node.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = new Material(material) { mainTexture = texture };
            renderer.sortingLayerName = "background";
            renderer.sortingOrder = 2;
            sparks.Clear();
            sparks.Play();
        }

        private void Update()
        {
            bool stopped = GameTime.IsTimeStopped();
            if (stopped != sparks.isPaused)
            {
                if (stopped)
                {
                    sparks.Pause();
                }
                else
                {
                    sparks.Play();
                }
            }
        }
    }
}
