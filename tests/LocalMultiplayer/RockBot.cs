using System.Collections.Generic;
using System.Linq;
using BoplFixedMath;
using UnityEngine;

namespace BoplLocalMultiplayer
{
    // O robô do modo jogar. Ao contrário de BotBrain, que só aperta botões, ele procura não cair: anda no topo da pedra, volta
    // para o topo quando está na lateral e, no ar, vai para a pedra que ainda alcança. Atira em quem está perto e à vista, e sai de
    // perto do gêiser da lava quando ele avisa.
    internal sealed class RockBot
    {
        private const float TickSeconds = 1f / 60f;
        private const float RockScanSeconds = 0.5f;
        private const int LongestShotTicks = 600;

        // O jato queima quem está a até 3,7 unidades do meio dele.
        private const float JetReach = 5f;

        private static readonly List<StickyRoundedRectangle> rocks = new List<StickyRoundedRectangle>();
        private static float scannedAt = float.NegativeInfinity;

        private readonly Player player;
        private readonly System.Random random;
        private SlimeController slime;

        private int walkTicks;
        private int walk;
        private int climb;
        private int jumpTicks;
        private int restTicks;
        private int scareTicks;
        private int reactionTicks;
        private int button;
        private RobotShot shot;

        public RockBot(Player player, int seed)
        {
            this.player = player;
            random = new System.Random(seed);
            restTicks = random.Next(120, 480);
            jumpTicks = random.Next(120, 300);
        }

        public InputPacket Decide()
        {
            var input = new InputPacket();
            if (!player.IsAlive || !FindSlime() || (slime.suppressInput && !slime.isInAbility))
            {
                return input;
            }

            float? jet = SeenJet();
            bool danger = jet.HasValue && Mathf.Abs((float)slime.body.position.x - jet.Value) < JetReach;
            if (danger)
            {
                shot = null;
            }

            Vector2 direction;
            if (shot != null)
            {
                direction = Shoot(ref input);
            }
            else if (slime.playerPhysics.IsGrounded())
            {
                direction = OnRock(ref input, danger ? jet : null);
            }
            else
            {
                direction = InAir(jet);
            }

            input.joystickAngle = Player.InputProfile.JoyStickAngleByteFromVector((Vec2)direction);
            return input;
        }

        // Quem volta à vida ganha outro personagem.
        private bool FindSlime()
        {
            if (slime == null || slime.IsDestroyed)
            {
                slime = GameSessionHandler.selfRef.slimeControllers.Concat(Object.FindObjectsOfType<SlimeController>())
                    .FirstOrDefault(other => other != null && !other.IsDestroyed && other.playerNumber == player.Id);
            }

            return slime != null;
        }

        // Onde o gêiser vai sair ou já saiu, depois do tempo que uma pessoa levaria para perceber no meio da briga: de 0,25 a 0,9
        // segundo. Quem percebe tarde nem sempre escapa.
        private float? SeenJet()
        {
            float? x = GeyserWatch.X;
            if (!x.HasValue)
            {
                scareTicks = 0;
                reactionTicks = random.Next(15, 55);
                return null;
            }

            return ++scareTicks > reactionTicks ? x : null;
        }

        private Vector2 OnRock(ref InputPacket input, float? jet)
        {
            PlayerBody body = slime.body;
            StickyRoundedRectangle rock = slime.playerPhysics.getAttachedGround();
            if (rock == null || rock.IsDestroyed)
            {
                return Vector2.zero;
            }

            var normal = (Vector2)rock.currentNormal(body);
            var forwards = new Vector2(normal.y, -normal.x);
            if (normal.y < 0.8f)
            {
                // De cabeça para baixo, os dois lados sobem pouco: escolhe um e segue por ele.
                if (climb == 0 || normal.y > -0.7f)
                {
                    climb = forwards.y >= 0f ? 1 : -1;
                }

                return forwards * climb;
            }

            climb = 0;
            float reach = (float)rock.extents.x * 0.85f + (float)rock.rr.radius * 0.35f;
            if (jet.HasValue)
            {
                // Corre para o lado mais perto de sair. Se a pedra acaba antes, pula, e no ar procura outra.
                int side = (float)body.position.x >= jet.Value ? 1 : -1;
                float end = (float)rock.groundBody.position.x + side * reach * Mathf.Abs((float)rock.groundBody.right.x);
                input.jump = (end - jet.Value) * side < JetReach - 1f;
                return new Vector2(side, 0f);
            }

            if (--restTicks <= 0 && !GameSessionHandler.HasGameEnded() && StartShot())
            {
                return Shoot(ref input);
            }

            float local = Vector2.Dot((Vector2)body.position - (Vector2)rock.groundBody.position, (Vector2)rock.groundBody.right);
            if (--walkTicks <= 0)
            {
                walkTicks = random.Next(25, 95);
                walk = random.Next(100) < 25 ? 0 : random.Next(2) * 2 - 1;
            }

            if (Mathf.Abs(local) > reach)
            {
                walk = local > 0f ? -1 : 1;
            }

            if (--jumpTicks <= 0 && Mathf.Abs(local) < reach * 0.6f)
            {
                jumpTicks = random.Next(120, 300);
                input.jump = true;
            }

            return forwards * walk;
        }

        private Vector2 InAir(float? jet)
        {
            var position = (Vector2)slime.body.position;
            var velocity = (Vector2)slime.body.Velocity;
            float best = float.MaxValue;
            float side = 0f;
            foreach (StickyRoundedRectangle rock in Rocks())
            {
                var center = (Vector2)rock.groundBody.position;
                var right = (Vector2)rock.groundBody.right;
                float half = (float)rock.extents.x + (float)rock.rr.radius * 0.5f;
                Vector2 top = center + (Vector2)rock.groundBody.up * ((float)rock.extents.y + (float)rock.rr.radius + (float)slime.playerPhysics.radius);

                // O ponto mais perto da pedra e, com um gêiser à vista, também os de um lado e do outro dele.
                foreach (float x in jet.HasValue ? new[] { position.x, jet.Value - JetReach, jet.Value + JetReach } : new[] { position.x })
                {
                    float along = Mathf.Clamp((x - center.x) * right.x + (position.y - center.y) * right.y, -half, half);
                    Vector2 landing = top + right * along;
                    int ticks = TicksToFall(position.y, landing.y, velocity.y);
                    float distance = landing.x - position.x;
                    bool reachable = ticks > 0 && Mathf.Abs(distance) < ticks * TickSeconds * (float)slime.playerPhysics.Speed * 0.9f;
                    bool burns = jet.HasValue && Mathf.Abs(landing.x - jet.Value) < JetReach - 1f;
                    float cost = Mathf.Abs(distance) + (reachable ? 0f : 1000f) + (burns ? 500f : 0f);
                    if (cost < best)
                    {
                        best = cost;
                        side = distance;
                    }
                }
            }

            return Mathf.Abs(side) < 0.3f ? Vector2.zero : new Vector2(Mathf.Sign(side), 0f);
        }

        // Passos da simulação até descer à altura pedida; 0 = não chega lá, porque está mais alta do que o pulo.
        private int TicksToFall(float height, float landing, float speed)
        {
            var gravity = (float)slime.playerPhysics.gravity_accel;
            float drag = gravity / (float)slime.playerPhysics.gravity_maxFallSpeed;
            bool above = height >= landing;
            for (int ticks = 1; ticks <= 300; ticks++)
            {
                speed -= gravity + drag * speed;
                height += speed * TickSeconds;
                if (above && height < landing)
                {
                    return ticks;
                }

                above |= height >= landing;
            }

            return 0;
        }

        private bool StartShot()
        {
            restTicks = random.Next(15, 40);
            Player target = ChooseTarget();
            if (target == null)
            {
                return false;
            }

            var from = (Vector2)player.Position;
            var to = (Vector2)target.Position;
            List<int> useful = Enumerable.Range(0, slime.abilities.Count).Where(i => slime.isAbilityReady(i) && slime.isAbilityCastable(i)
                && RobotShot.IsUseful(RobotShot.NameOf(slime.abilities[i]), from, to)).ToList();
            if (useful.Count == 0)
            {
                return false;
            }

            button = useful[random.Next(useful.Count)];
            shot = new RobotShot(slime.abilities[button], player, target, random);
            return true;
        }

        private Vector2 Shoot(ref InputPacket input)
        {
            Vector2 aim = shot.Step();
            input.ab1 = shot.Holding && button == 0;
            input.ab2 = shot.Holding && button == 1;
            input.ab3 = shot.Holding && button == 2;
            if (shot.Ticks > 3 && !slime.isInAbility || shot.Ticks > LongestShotTicks)
            {
                shot = null;
                restTicks = random.Next(90, 240);
            }

            return aim;
        }

        private Player ChooseTarget()
        {
            var from = (Vector2)player.Position;
            return PlayerHandler.Get().PlayerList()
                .Where(other => other.IsAlive && other.Team != player.Team && !other.isInvisible && Sees(from, (Vector2)other.Position))
                .OrderBy(other => Vector2.Distance(from, (Vector2)other.Position) * (0.7f + 0.6f * (float)random.NextDouble()))
                .FirstOrDefault();
        }

        internal static bool Sees(Vector2 from, Vector2 to)
        {
            Vector2 way = to - from;
            return !DetPhysics.Get().RaycastToClosestRoundedRect((Vec2)from, (Vec2)way.normalized, (Fix)Mathf.Max(0f, way.magnitude - 1f));
        }

        internal static bool IsOnRock(Vector2 position)
        {
            return Rocks().Any(rock => Vector2.Distance((Vector2)rock.GetClosestPoint((Vec2)position), position) < 1.5f);
        }

        // As pedras mudam durante a rodada (duplicadas, quebradas, encolhidas), mas não a cada passo.
        private static List<StickyRoundedRectangle> Rocks()
        {
            if (Mathf.Abs(Time.time - scannedAt) > RockScanSeconds)
            {
                scannedAt = Time.time;
                rocks.Clear();
                rocks.AddRange(Object.FindObjectsOfType<StickyRoundedRectangle>());
            }

            rocks.RemoveAll(rock => rock == null || rock.IsDestroyed);
            return rocks;
        }
    }
}
