using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BoplFixedMath;
using BoplMorePlayers.Maps;
using UnityEngine;

namespace BoplMorePlayers.Guard
{
    // O que se vê e se ouve do escudo. Só apresentação: quem protege é o ShieldState, e nada daqui muda a partida.
    // O material é o do personagem, que troca o verde pela cor dele, e os sons e as faíscas são do próprio jogo.
    internal sealed class ShieldLook
    {
        // Em passos da partida.
        private const int SparkTicks = 20;
        private const int WarningTicks = 24;

        // O raio de um personagem no tamanho normal, e até onde o escudo dele vai, a partir do centro.
        private const float NormalRadius = 0.76f;
        private const float Reach = 2.4f;

        // Quanto a ponta de uma flecha entra nele, e o tamanho das faíscas: as do jogo são de um laser batendo no chão.
        private const float Bite = 0.5f;
        private const float SparkSize = 0.45f;

        private static readonly DetPhysics.BeamColors sparkColors = new DetPhysics.BeamColors
        {
            white = Color.white,
            yellow = new Color(1f, 0.97f, 0.65f),
            orange = new Color(1f, 0.84f, 0.28f),
            red = new Color(1f, 0.6f, 0.16f),
        };

        private static Task<Picture[]> painting;
        private static Sprite[] frames;

        private readonly List<SpriteRenderer> arrows = new List<SpriteRenderer>();
        private SlimeController slime;
        private Player player;
        private SpriteRenderer plate;
        private BeamHitAnim sparks;
        private Vector2 blow;
        private int struckAt;
        private bool closing;

        private float Size => (float)slime.playerPhysics.radius / NormalRadius;

        // Pinta os quadros fora da thread do jogo e devolve o ícone.
        public static Sprite Prepare()
        {
            painting = Task.Run(() => ShieldArt.Poses.Select(ShieldArt.Plate).ToArray());
            return Cut(ShieldArt.IconSheet(), ShieldArt.IconWidth, ShieldArt.IconHeight, new Vector2(0.5f, 0.5f), ShieldArt.IconPixelsPerUnit);
        }

        public void Open(SlimeController owner, Player holder)
        {
            slime = owner;
            player = holder;
            struckAt = int.MaxValue;
            closing = false;
            if (plate == null)
            {
                Build();
            }

            plate.enabled = true;
            AudioManager.Get().Play("transform2");
        }

        public void Draw(ShieldState state)
        {
            int left = Ticks(state.Left);
            int age = Ticks((Fix)ShieldState.Duration) - left;
            int sinceHit = struckAt == int.MaxValue ? -1 : struckAt - left;
            if (!closing && left <= ShieldArt.OpeningTicks)
            {
                closing = true;
                AudioManager.Get().Play("transform1");
            }

            // O golpe empurra o escudo contra o corpo, e ele volta como uma mola. Prestes a fechar, ele treme.
            float push = sinceHit < 0 ? 0f : Mathf.Exp(-sinceHit / 5f);
            float shiver = left < WarningTicks && left > ShieldArt.OpeningTicks ? 3f * Mathf.Sin(left * 1.9f) : 0f;
            Transform body = slime.transform;
            Vector3 scale = body.lossyScale;
            Transform place = plate.transform;
            place.SetPositionAndRotation(
                body.position + (Vector3)(blow * (-0.4f * push * Mathf.Cos(0.6f * sinceHit) * Size)) + Vector3.back * 0.05f,
                Quaternion.Euler(0f, 0f, Angle((Vector2)state.Facing) + shiver));
            place.localScale = new Vector3(Size * (1f - 0.22f * push) / scale.x, Size * (1f + 0.06f * push) / scale.y, 1f);

            int frame = ShieldArt.Frame(age, left, sinceHit);
            plate.sprite = frames[frame];
            Invisibility.SetAlphaBasedOnPlayerInvisibiltyTime(player, plate);
            foreach (SpriteRenderer arrow in arrows)
            {
                arrow.color = plate.color;
                arrow.enabled = frame > 1;
            }

            if (sparks != null)
            {
                sparks.gameObject.SetActive(sinceHit >= 0 && sinceHit < SparkTicks);
                sparks.SetFrame(Mathf.Max(0, sinceHit));
            }
        }

        // incoming: do personagem para o lado de onde veio o golpe.
        public void Hit(ShieldState state, Vector2 incoming)
        {
            blow = incoming.normalized;
            struckAt = Ticks(state.Left);
            AudioManager.Get().Play("rockBounce");
            if (sparks == null)
            {
                sparks = UnityEngine.Object.Instantiate(DetPhysics.Get().hitEffectPrefab, slime.transform);
                sparks.SetColors(sparkColors);
                foreach (SpriteRenderer layer in sparks.GetComponentsInChildren<SpriteRenderer>())
                {
                    // Na frente do escudo e também do chão, que esconderia metade delas.
                    layer.sortingLayerID = plate.sortingLayerID;
                    layer.maskInteraction = SpriteMaskInteraction.None;
                }
            }

            Vector3 scale = slime.transform.lossyScale;
            sparks.transform.localScale = new Vector3(SparkSize * Size / scale.x, SparkSize * Size / scale.y, 1f);

            // As pontas saem para o lado contrário ao do zero do desenho.
            sparks.transform.SetPositionAndRotation(slime.transform.position + (Vector3)(blow * (Reach * Size)), Quaternion.Euler(0f, 0f, Angle(blow) + 180f));
        }

        // A flecha fica presa no escudo até ele fechar. É só uma figura igual: a de verdade já saiu da partida.
        public void Stick(Arrow arrow, Vector2 travel)
        {
            SpriteRenderer model = arrow.GetComponentInChildren<SpriteRenderer>();
            Vector2 way = travel.normalized;
            Vector2 center = slime.transform.position;
            Vector2 aside = (Vector2)arrow.transform.position - center;
            aside -= way * Vector2.Dot(aside, way);
            float tip = model.sprite.vertices.Max(point => point.y) * model.transform.lossyScale.y;

            SpriteRenderer copy = Figure("flecha no escudo", plate.sortingOrder - 1);
            copy.sprite = model.sprite;
            copy.sharedMaterial = model.sharedMaterial;
            copy.transform.localScale = model.transform.lossyScale;
            copy.transform.SetPositionAndRotation(center + aside - way * (Reach * Size - Bite + tip), Quaternion.Euler(0f, 0f, Angle(way) - 90f));
            copy.transform.SetParent(plate.transform, true);
            arrows.Add(copy);
            AudioManager.Get().Play("arrowHit");
        }

        public void Hide()
        {
            if (plate != null)
            {
                plate.enabled = false;
            }

            if (sparks != null)
            {
                sparks.gameObject.SetActive(false);
            }

            foreach (SpriteRenderer arrow in arrows)
            {
                if (arrow != null)
                {
                    UnityEngine.Object.Destroy(arrow.gameObject);
                }
            }

            arrows.Clear();
        }

        private void Build()
        {
            if (frames == null)
            {
                // O centro do personagem fica fora do desenho, à esquerda.
                var center = new Vector2(-ShieldArt.Left / ShieldArt.Width, 0.5f);
                frames = painting.GetAwaiter().GetResult()
                    .Select(picture => Cut(picture, picture.Width, picture.Height, center, ShieldArt.PixelsPerUnit))
                    .ToArray();
                painting = null;
            }

            plate = Figure("escudo", slime.GetPlayerSprite().sortingOrder);
            plate.sharedMaterial = slime.GetPlayerMaterial();
            plate.transform.SetParent(slime.transform, false);
        }

        private SpriteRenderer Figure(string name, int order)
        {
            SpriteRenderer character = slime.GetPlayerSprite();
            var node = new GameObject(name) { layer = character.gameObject.layer };
            SpriteRenderer figure = node.AddComponent<SpriteRenderer>();
            figure.sortingLayerID = character.sortingLayerID;
            figure.sortingOrder = order;
            return figure;
        }

        // Fica guardado entre as fases: sem o hideFlags, a Unity o apagaria na troca de cena.
        private static Sprite Cut(Picture picture, int width, int height, Vector2 pivot, float pixelsPerUnit)
        {
            Texture2D texture = StormCanvas.Upload(picture, TextureWrapMode.Clamp);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static int Ticks(Fix seconds) => Mathf.RoundToInt((float)seconds * 60f);

        private static float Angle(Vector2 way) => Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg;
    }
}
