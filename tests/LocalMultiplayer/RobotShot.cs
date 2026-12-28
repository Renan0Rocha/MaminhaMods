using BoplFixedMath;
using UnityEngine;

namespace BoplLocalMultiplayer
{
    // Um uso de habilidade do robô (RockBot): se vale a pena, por quanto tempo segurar o botão e para onde mirar. As velocidades
    // e os tempos são os dos prefabs do jogo, que o código dele não mostra.
    internal sealed class RobotShot
    {
        // As que o robô usa sem se jogar na lava nem mexer nas pedras: com sete deles, o mapa viveria aos pedaços.
        internal static readonly string[] KnownAbilities = { "Bow", "Grenade", "Missile", "Beam", "Mine", "Gust" };

        private const int TicksPerSecond = 60;
        private const float ArrowSpeed = 75f;
        private const int LoadedBow = 4;
        private const float GrenadeSpeed = 160f / 3f;
        private const int GrenadeFuseTicks = 3 * TicksPerSecond;
        private const int MissileGuideTicks = 3 * TicksPerSecond;
        private const float LinedUpDegrees = 6f;
        private const float MaxErrorDegrees = 14f;
        private const int MaxTicksInAir = 6;

        private readonly string ability;
        private readonly BowTransform bow;
        private readonly Player shooter;
        private readonly Player target;
        private readonly int patience;
        private readonly float errorDegrees;
        private Vector2 targetBefore;
        private Vector2 targetVelocity;
        private Vector2 missileBefore;
        private int ticksInAir;

        public RobotShot(AbilityMonoBehaviour ability, Player shooter, Player target, System.Random random)
        {
            this.ability = NameOf(ability);
            this.shooter = shooter;
            this.target = target;
            bow = ability.GetComponent<BowTransform>();
            patience = random.Next(10, 40);

            // A soma de dois sorteios erra pouco quase sempre, e muito às vezes.
            errorDegrees = (float)(random.NextDouble() + random.NextDouble() - 1.0) * MaxErrorDegrees;
            targetBefore = missileBefore = (Vector2)target.Position;
        }

        public int Ticks { get; private set; }

        // Soltou, soltou: apertar de novo já seria outro uso.
        public bool Holding { get; private set; } = true;

        internal static string NameOf(AbilityMonoBehaviour ability) => ability == null ? "" : ability.name.Replace("(Clone)", "");

        public static bool IsUseful(string ability, Vector2 from, Vector2 to)
        {
            Vector2 way = to - from;
            switch (ability)
            {
                // Mais perto, a explosão pega os dois.
                case "Grenade":
                case "Missile":
                    return way.magnitude > 10f;

                // Em pé na pedra, o raio quase não aponta para baixo.
                case "Beam":
                    return way.y > -0.6f * Mathf.Abs(way.x);

                case "Mine":
                    return way.magnitude < 15f;

                case "Gust":
                    return way.magnitude < 9f;

                default:
                    return true;
            }
        }

        // Um passo da simulação: decide se continua segurando e devolve a direção da mira.
        public Vector2 Step()
        {
            Ticks++;
            var to = (Vector2)target.Position;
            targetVelocity = Vector2.Lerp(targetVelocity, (to - targetBefore) * TicksPerSecond, 0.2f);
            targetBefore = to;

            // O míssil é guiado de onde ele está, e não de onde está quem atirou.
            Vector2 way = to - (Vector2)(shooter.InSparkShot ? shooter.CustomAimAbilityPosition : shooter.Position);
            int holdTicks = patience;
            switch (ability)
            {
                case "Bow":
                    way = Arc(way, ArrowSpeed);
                    holdTicks = bow != null && bow.loadingFrame < LoadedBow ? int.MaxValue : patience;
                    break;

                // Segura a granada acesa, para ela estourar quando chegar.
                case "Grenade":
                    way = Arc(way, GrenadeSpeed);
                    holdTicks = GrenadeFuseTicks - (int)(way.magnitude / GrenadeSpeed * TicksPerSecond) - patience;
                    break;

                // Solto, o míssil acelera reto.
                case "Missile":
                    holdTicks = IsMissileLinedUp(way) ? 0 : MissileGuideTicks;
                    break;

                // O raio vira devagar atrás do alvo.
                case "Beam":
                    holdTicks = TicksPerSecond + patience * 3;
                    break;
            }

            // Jogado para fora da pedra, solta logo: só sem a habilidade ele consegue voltar para uma.
            ticksInAir = RockBot.IsOnRock((Vector2)shooter.Position) ? 0 : ticksInAir + 1;
            Holding &= target.IsAlive && Ticks < holdTicks && ticksInAir < MaxTicksInAir;
            return Quaternion.Euler(0f, 0f, errorDegrees) * way.normalized;
        }

        // Mira adiante do alvo o quanto ele anda até o projétil chegar, e acima dele o quanto o projétil cai no caminho.
        private Vector2 Arc(Vector2 way, float speed)
        {
            float gravity = -(float)DetPhysics.Get().gravityAccel;
            Vector2 aim = way;
            for (int i = 0; i < 4; i++)
            {
                float seconds = aim.magnitude / speed;
                aim = way + new Vector2(targetVelocity.x * seconds, gravity * seconds * seconds / 2f);
            }

            return aim;
        }

        private bool IsMissileLinedUp(Vector2 way)
        {
            var missile = (Vector2)shooter.CustomAimAbilityPosition;
            Vector2 moved = missile - missileBefore;
            missileBefore = missile;
            return Ticks > 1 && moved.sqrMagnitude > 0.01f && Vector2.Angle(moved, way) < LinedUpDegrees && RockBot.Sees(missile, missile + way);
        }
    }
}
