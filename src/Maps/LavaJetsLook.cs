using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // O vapor das chaminés. Só lê LavaVents.
    internal sealed class LavaVentsLook : MonoBehaviour
    {
        private readonly System.Random random = new System.Random();
        private LavaVents vents;
        private LavaSpray steam;
        private bool frozen;

        public static void Create(Transform parent, LavaVents vents, Material material, Texture puff)
        {
            LavaVentsLook look = new GameObject("vapor").AddComponent<LavaVentsLook>();
            look.transform.SetParent(parent, false);
            look.transform.position = Vector3.zero;
            look.vents = vents;
            var swells = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.55f, 1f), new Keyframe(1f, 0f));
            look.steam = new LavaSpray(look.transform, "nuvens", new Material(material) { mainTexture = puff }, 3, 0f, 0f, swells);
        }

        private void Update()
        {
            if (frozen != GameTime.IsTimeStopped())
            {
                frozen = !frozen;
                steam.Hold(frozen);
            }

            if (frozen)
            {
                return;
            }

            // Um pouco de vapor sai sempre: é ele que mostra onde ficam as chaminés.
            for (int i = 0; i < vents.Clocks.Length; i++)
            {
                HazardClock clock = vents.Clocks[i];
                float perSecond = clock.Burns ? 170f : clock.Stage == GeyserStage.Warning ? 50f : 9f;
                float speed = clock.Burns ? 30f : clock.Stage == GeyserStage.Warning ? 9f : 3.5f;
                float half = (float)LavaVents.HalfWidth;
                for (int side = -1; side <= 1; side += 2)
                {
                    int count = (int)(perSecond * Time.deltaTime + (float)random.NextDouble());
                    for (int puff = 0; puff < count; puff++)
                    {
                        float across = Between(-1f, 1f);
                        var from = new Vector2(side * (float)LavaVents.Places[i] + across * half * 0.8f, (float)LavaWater.Base - 0.8f);
                        steam.Throw(from, new Vector2(across * speed * 0.07f, speed * Between(0.85f, 1.1f)), Between(3f, clock.Burns ? 6.5f : 4.5f),
                            Between(0.8f, 1.05f), new Color(1f, 0.97f, 0.94f, clock.Burns ? 0.42f : 0.3f));
                    }
                }
            }
        }

        private float Between(float from, float to) => from + (to - from) * (float)random.NextDouble();
    }

    // As quedas de lava. Só lê LavaFalls.
    internal sealed class LavaFallsLook : MonoBehaviour
    {
        // Abaixo da linha da lava, na frente das pedras, como o gêiser.
        private const float Foot = -12.6f;

        private static readonly float half = ((float)LavaFalls.HalfWidth + LavaColumn.Sway) / GeyserArt.SolidEdge;

        private readonly System.Random random = new System.Random();
        private readonly LavaColumn[] flows = new LavaColumn[2];
        private readonly LavaColumn[] cores = new LavaColumn[2];
        private LavaFalls falls;
        private LavaSpray drops;
        private GeyserStage last;
        private bool frozen;
        private float time;
        private float run;

        public static void Create(Transform parent, LavaFalls falls, Material material, GeyserLook.Parts parts)
        {
            LavaFallsLook look = new GameObject("cachoeiras de lava").AddComponent<LavaFallsLook>();
            look.transform.SetParent(parent, false);
            look.transform.position = Vector3.zero;
            look.falls = falls;
            for (int i = 0; i < look.flows.Length; i++)
            {
                look.flows[i] = new LavaColumn(look.transform, "queda", material, parts.Flow, 3);
                look.cores[i] = new LavaColumn(look.transform, "miolo da queda", material, parts.Core, 4);
            }

            look.drops = new LavaSpray(look.transform, "respingos", new Material(material) { mainTexture = parts.Drop }, 6, 58f, 0.045f,
                AnimationCurve.EaseInOut(0f, 1f, 1f, 0.45f));
        }

        private void Update()
        {
            if (frozen != GameTime.IsTimeStopped())
            {
                frozen = !frozen;
                drops.Hold(frozen);
            }

            if (frozen)
            {
                return;
            }

            float seconds = Time.deltaTime;
            time += seconds;
            run += 46f * seconds;
            GeyserStage stage = falls.Clock.Stage;
            if (stage != last)
            {
                last = stage;
                if (stage == GeyserStage.Warning || stage == GeyserStage.Rising)
                {
                    LavaSounds.Play(stage == GeyserStage.Warning ? LavaSound.Warning : LavaSound.Burst);
                }
            }

            float top = (float)LavaFalls.Top + 3f;
            float level = (float)falls.Clock.Level;
            for (int i = 0; i < 2; i++)
            {
                float x = (i == 0 ? -1f : 1f) * (float)LavaFalls.Place;
                if (level <= 0.01f)
                {
                    flows[i].Hide();
                    cores[i].Hide();
                }
                else if (stage == GeyserStage.Falling)
                {
                    float height = Mathf.Lerp(Foot, top, level);
                    flows[i].Show(x, Foot, height, half, -run, time, Color.white);
                    cores[i].Show(x, Foot, height - 0.5f, half * 0.92f, -run * 1.45f, time + 0.05f, Color.white);
                }
                else
                {
                    float bottom = Mathf.Lerp(top, Foot, level);
                    flows[i].Drop(x, top, bottom, half, run, time, Color.white);
                    cores[i].Drop(x, top, bottom + 0.5f, half * 0.92f, run * 1.45f, time + 0.05f, Color.white);
                }

                // No aviso, pingos em toda a largura; depois, o respingo no pé.
                if (stage == GeyserStage.Warning)
                {
                    for (int drop = Count(45f, seconds); drop > 0; drop--)
                    {
                        drops.Throw(new Vector2(x + Between(-1f, 1f) * (float)LavaFalls.HalfWidth, 41f), new Vector2(0f, -Between(18f, 30f)),
                            Between(0.6f, 1.5f), Between(0.8f, 1.2f), Color.white);
                    }
                }
                else if (level > 0.9f)
                {
                    for (int drop = Count(100f, seconds); drop > 0; drop--)
                    {
                        float side = Between(-1f, 1f);
                        drops.Throw(new Vector2(x + side * half, Foot + 0.8f), new Vector2(side * Between(3f, 13f), Between(8f, 24f)),
                            Between(0.4f, 1.5f), Between(0.4f, 0.8f), Color.white);
                    }
                }
            }
        }

        private int Count(float perSecond, float seconds) => (int)(perSecond * seconds + (float)random.NextDouble());

        private float Between(float from, float to) => from + (to - from) * (float)random.NextDouble();
    }
}
