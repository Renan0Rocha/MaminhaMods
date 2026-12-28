using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // O respingo de quem cai, com as cores e o som da lava. O do jogo é uma mancha de uma cor só: ela fica laranja e outra igual,
    // menor e mais clara, vai por cima, copiando o quadro da animação.
    internal sealed class LavaSplash : MonoBehaviour
    {
        // O círculo que ele abre na superfície, meio transparente como o da água.
        public static readonly Color Ring = new Color(1f, 0.88f, 0.54f, 0.57f);

        private static readonly Color Outside = new Color(1f, 0.34f, 0.07f);
        private static readonly Color Inside = new Color(1f, 0.89f, 0.48f);

        private SpriteRenderer splash;
        private SpriteRenderer core;

        public static void Show(SpriteRenderer splash)
        {
            splash.color = Outside;
            SpriteRenderer core = new GameObject("miolo") { layer = splash.gameObject.layer }.AddComponent<SpriteRenderer>();
            core.transform.SetParent(splash.transform, false);
            core.transform.localScale = new Vector3(0.66f, 0.8f, 1f);
            core.sharedMaterial = splash.sharedMaterial;
            core.sortingLayerID = splash.sortingLayerID;
            core.sortingOrder = splash.sortingOrder + 1;
            core.color = Inside;

            LavaSplash both = splash.gameObject.AddComponent<LavaSplash>();
            both.splash = splash;
            both.core = core;

            // O respingo só toca o som dele no quadro seguinte.
            if (LavaSounds.AreReady())
            {
                splash.GetComponent<PlaySound>().soundName = LavaSound.Splash.Name;
            }
        }

        private void LateUpdate()
        {
            core.sprite = splash.sprite;
            core.flipX = splash.flipX;
            core.enabled = splash.enabled;
        }
    }
}
