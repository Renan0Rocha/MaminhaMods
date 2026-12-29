using System;
using System.Collections.Generic;
using BoplFixedMath;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // As condições raras que mudam uma rodada nos mapas do jogo: gravidade baixa, chuva de meteoros e água subindo. Os mapas de lava já
    // têm os próprios perigos e ficam de fora. Aqui só há o que entra na simulação; quem mostra é ConditionLook.
    internal static class MapConditions
    {
        // Depois dos perigos da lava, e antes do que nasce durante a partida.
        private const int First = 50000200;

        public static MapCondition Now { get; private set; }

        // Chamado quando uma fase abre.
        public static void Open(GameSessionHandler session)
        {
            Now = MapCondition.None;

            // O replay é de uma rodada sem condição (SaveReplayPatch).
            if (GameLobby.isPlayingAReplay || LavaLevel.Map != null)
            {
                return;
            }

            Now = (MapCondition)Draw(session.levelType != LevelType.space);
            if (Now == MapCondition.None)
            {
                return;
            }

            Plugin.Log.LogInfo($"Condição da rodada: {Now}.");
            var node = new GameObject("condição");
            node.transform.SetParent(session.Level.transform.root, false);
            MonoUpdatable rule = Add(node, Now);
            rule.HierarchyNumber = First;
        }

        // Os nomes da aparência ficam com quem a cria, para um erro nela não tirar a regra (que tem de ser igual em todos).
        public static void Show(GameSessionHandler session)
        {
            if (Now != MapCondition.None)
            {
                ConditionLook.Create(session, Now);
            }
        }

        private static MonoUpdatable Add(GameObject node, MapCondition condition)
        {
            switch (condition)
            {
                case MapCondition.LowGravity:
                    return node.AddComponent<LowGravity>();
                case MapCondition.Meteors:
                    return node.AddComponent<MeteorRain>();
                case MapCondition.Flood:
                    return node.AddComponent<Flood>();
                default:
                    throw new ArgumentOutOfRangeException(nameof(condition));
            }
        }

        // Um número, e não a condição, para o ambiente de teste poder escolher outra. Só online a semente precisa ser a mesma para todos.
        private static int Draw(bool hasWater)
        {
            uint seed = GameLobby.isOnlineGame ? SteamManager.startParameters.seed : (uint)UnityEngine.Random.Range(0, int.MaxValue);
            return (int)ConditionDraw.From(seed, hasWater);
        }

        // As plataformas que existem agora, na ordem da simulação.
        internal static void FindRocks(List<StickyRoundedRectangle> rocks)
        {
            rocks.Clear();
            foreach (MonoUpdatable item in Updater.updatables)
            {
                if (item is StickyRoundedRectangle rock && rock != null && !rock.IsDestroyed && rock.isActiveAndEnabled && rock.rr.enabled && rock.rr.initHasBeenCalled)
                {
                    rocks.Add(rock);
                }
            }
        }

        internal static void Sides(StickyRoundedRectangle rock, out Fix left, out Fix right, out Fix top)
        {
            StickyRoundedRectangle.Corners box = rock.GetBoundingRect();
            left = Fix.Min(Fix.Min(box.tl.x, box.tr.x), Fix.Min(box.bl.x, box.br.x));
            right = Fix.Max(Fix.Max(box.tl.x, box.tr.x), Fix.Max(box.bl.x, box.br.x));
            top = Fix.Max(Fix.Max(box.tl.y, box.tr.y), Fix.Max(box.bl.y, box.br.y));
        }
    }

    // Cinco segundos depois do começo, os pulos vão mais alto e as quedas são lentas, para as pessoas (GravityPatch) e para o que elas jogam.
    internal sealed class LowGravity : MonoUpdatable
    {
        private static readonly Fix ground = LavaLayout.Hundredths(45);

        // Lá a do jogo já é a metade.
        private static readonly Fix space = LavaLayout.Hundredths(65);

        private const int StartTicks = 300;
        private const int WarningTicks = 120;

        private int tick;
        private DetPhysics physics;
        private Fix bodies;
        private Fix swinging;
        private Fix ropes;

        // Quem lê é GravityPatch, para cada pessoa.
        public static bool On { get; private set; }

        public bool Warns => !On && tick >= StartTicks - WarningTicks;

        public static Fix Share => Constants.isSpaceLevel ? space : ground;

        public override void Init()
        {
            physics = DetPhysics.Get();
            bodies = physics.gravityAccel;
            swinging = physics.playerGravity;
            ropes = physics.ropeGravity;
        }

        public override void UpdateSim(Fix SimDeltaTime)
        {
            if (On || GameTime.IsTimeStopped() || GameSessionHandler.HasGameEnded() || ++tick < StartTicks)
            {
                return;
            }

            On = true;
            physics.gravityAccel = bodies * Share;
            physics.playerGravity = swinging * Share;
            physics.ropeGravity = ropes * Share;
        }

        private void Awake()
        {
            On = false;
            Updater.RegisterUpdatable(this);
        }

        private void OnDestroy()
        {
            On = false;
            if (physics != null)
            {
                physics.gravityAccel = bodies;
                physics.playerGravity = swinging;
                physics.ropeGravity = ropes;
            }
        }
    }

    // A água sobe até engolir as plataformas de baixo, espera e desce.
    internal sealed class Flood : MonoUpdatable
    {
        public const int RisingTicks = 300;

        private readonly List<StickyRoundedRectangle> rocks = new List<StickyRoundedRectangle>();

        public HazardClock Clock { get; } = new HazardClock(first: 480, warning: 150, rising: RisingTicks, standing: 300, falling: 300, wait: 480);

        // Quanto ela sobe desta vez: cada subida tem a própria altura.
        public Fix Height { get; private set; }

        public override void Init()
        {
        }

        public override void UpdateSim(Fix SimDeltaTime)
        {
            if (GameTime.IsTimeStopped())
            {
                return;
            }

            GeyserStage before = Clock.Stage;
            Clock.Step(GameSessionHandler.HasGameEnded());
            if (Clock.Stage == GeyserStage.Warning && before != GeyserStage.Warning)
            {
                Height = Measure();
            }

            LavaWater.Raise(Height * Clock.Level);
        }

        private Fix Measure()
        {
            MapConditions.FindRocks(rocks);
            var shelves = new List<Shelf>();
            foreach (StickyRoundedRectangle rock in rocks)
            {
                MapConditions.Sides(rock, out Fix left, out Fix right, out Fix top);
                shelves.Add(new Shelf(top, right - left));
            }

            return FloodPlan.Level(shelves, LavaWater.Base, Updater.RandomInt(0, FloodPlan.Draws)) - LavaWater.Base;
        }

        private void Awake()
        {
            Updater.RegisterUpdatable(this);
        }

        // A próxima fase tem água na altura de sempre.
        private void OnDestroy() => LavaWater.Raise(Fix.Zero);
    }

    // Como a chuva do mapa de lava, mas cada meteoro mira em uma plataforma e a empurra para baixo.
    internal sealed class MeteorRain : LavaRain
    {
        private static readonly Fix push = (Fix)14L;

        protected override RainClock NewClock() => RainClock.Meteors();

        // O número sorteado vira um lugar na largura somada de todas: as maiores recebem mais.
        protected override Fix Aim(int drawn)
        {
            Fix total = Fix.Zero;
            foreach (StickyRoundedRectangle rock in Rocks)
            {
                MapConditions.Sides(rock, out Fix left, out Fix right, out _);
                total += right - left;
            }

            Fix along = total * (Fix)(long)(drawn + GeyserClock.Reach) / (Fix)(long)(2 * GeyserClock.Reach);
            foreach (StickyRoundedRectangle rock in Rocks)
            {
                MapConditions.Sides(rock, out Fix left, out Fix right, out _);
                if (along <= right - left)
                {
                    return left + along;
                }

                along -= right - left;
            }

            return (Fix)(long)drawn;
        }

        protected override void Land(StickyRoundedRectangle rock)
        {
            if (rock != null && rock.TryGetComponent(out BoplBody body))
            {
                body.velocity += Vec2.down * push;
            }
        }
    }
}
