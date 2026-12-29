using System.Collections.Generic;
using BoplFixedMath;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    internal sealed class Storm : MonoBehaviour
    {
        private sealed class Track
        {
            public readonly StormClock Clock = new StormClock();
            public Fix X;
            public Fix Y;
            public bool Hidden;
            public int Seen;
        }

        private readonly Dictionary<SlimeController, Track> tracks = new Dictionary<SlimeController, Track>();
        private readonly Dictionary<StickyRoundedRectangle, StormDamage> damage = new Dictionary<StickyRoundedRectangle, StormDamage>();
        private readonly List<StickyRoundedRectangle> healed = new List<StickyRoundedRectangle>();
        private readonly List<SlimeController> gone = new List<SlimeController>();
        private readonly List<SlimeController> players = new List<SlimeController>();
        private readonly List<MonoUpdatable> objects = new List<MonoUpdatable>();
        private readonly StormLook look = new StormLook();
        private int time;
        private bool ended;
        private float afterRound;

        private Fix limit;
        private void Awake() => limit = StormRules.Limit(SceneBounds.Camera_YMax, SceneBounds.WaterHeight);
        private static Fix Top => SceneBounds.BlastZone_YMax + (Fix)2L;

        public void ResetSlime(SlimeController slime) => tracks.Remove(slime);

        public void Step(bool running)
        {
            if (ended) return;
            if (!running)
            {
                // O último raio pode decidir a partida no mesmo quadro em que nasceu.
                ended = true;
                tracks.Clear();
                damage.Clear();
                return;
            }
            if (++time <= 5 * StormClock.Second) return;
            healed.Clear();
            foreach (var pair in damage)
                if (pair.Key == null || pair.Key.IsDestroyed || pair.Value.Healed(time)) healed.Add(pair.Key);
            foreach (var rock in healed) damage.Remove(rock);

            // Mesma ordem que o jogo, inclusive para clones e impactos simultâneos.
            players.Clear();
            foreach (var item in Updater.updatables)
                if (item is SlimeController slime && slime != null && !slime.IsDestroyed && slime.HasSpawned)
                    players.Add(slime);

            foreach (var slime in players)
            {
                var col = slime.GetActivePlayerCollision();
                // Durante a troca de corpo de uma habilidade pode não haver alvo de colisão.
                // A mira já travada continua contando nesse intervalo.
                if (col != null && col.wasKilledThisFrame) continue;
                var pos = col != null && !col.IsDestroyed && col.body != null ? col.body.position : slime.GetPos();
                if (!tracks.TryGetValue(slime, out var track))
                    tracks.Add(slime, track = new Track());
                track.Seen = time;
                track.Hidden = PlayerHandler.Get().GetPlayer(slime.playerNumber).isInvisible;
                if (!track.Clock.Locked)
                {
                    track.X = pos.x;
                    track.Y = pos.y;
                }
                bool strike = track.Clock.Step(time, pos.y >= limit);
                if (strike) Strike(track.X, track.Y, track.Clock.Strikes);
            }
            gone.Clear();
            foreach (var pair in tracks)
                if (pair.Value.Seen != time) gone.Add(pair.Key);
            foreach (var slime in gone) tracks.Remove(slime);
        }

        private void Strike(Fix aim, Fix height, int power)
        {
            objects.Clear();
            foreach (var item in Updater.updatables)
                if ((item is StickyRoundedRectangle || item is BlackHole || item is MagnetGun ||
                     item is Grenade || item is Mine || item is FlammableSmoke || item is RocketEngine)
                    && item != null && !item.IsDestroyed && item.isActiveAndEnabled) objects.Add(item);

            Fix x = aim;
            Fix nearest = (Fix)5L;
            foreach (var obj in objects)
            {
                if (!(obj is MagnetGun gun) || gun.state != MagnetGun.MagnetState.pulling) continue;
                Fix distance = StormRules.Distance(aim, gun.body.position.x);
                if (distance < nearest)
                {
                    nearest = distance;
                    x = gun.body.position.x;
                }
            }

            Fix end = SceneBounds.WaterHeight;
            StickyRoundedRectangle rock = null;
            var origin = new Vec2(x, Top);
            foreach (var obj in objects)
            {
                if (!(obj is StickyRoundedRectangle ground) || !ground.rr.enabled || !ground.rr.initHasBeenCalled) continue;
                if (Raycast.RayCastRoundedRect(origin, Vec2.down, ground.rr.GetRoundedRect(), out Fix near, out _) &&
                    near >= Fix.Zero && Top - near > end)
                {
                    end = Top - near;
                    rock = ground;
                }
            }

            bool absorbed = false;
            foreach (var obj in objects)
            {
                if (!(obj is BlackHole hole)) continue;
                Vec2 p = hole.dCircle.position;
                if (StormRules.Absorbs(p, hole.GetMass(), x, end))
                {
                    absorbed = true;
                    end = p.y;
                    rock = null;
                }
            }

            bool lethal = StormClock.IsLethal(power);
            look.Flash(time, x, height, end, absorbed, lethal);
            Plugin.Log.LogInfo($"Raio {power} no passo {time}, x={x}, fim={end}, bloco={rock != null}, absorvido={absorbed}");
            foreach (var slime in players)
            {
                if (slime == null || slime.IsDestroyed) continue;
                var col = slime.GetActivePlayerCollision();
                if (col == null || col.IsDestroyed || col.body == null || col.IsInvulnerable || col.wasKilledThisFrame) continue;
                var pos = col.body.position;
                if (!StormRules.Touches(pos, x, end) || col.TryGetComponent(out Drill drill) && drill.isUnderground) continue;
                if (lethal)
                    col.killPlayer(Constants.ENVIRONMENTAL_PLAYER_ID, true, false, CauseOfDeath.Other);
                else if (!PlayerHandler.Get().GetPlayer(slime.playerNumber).InPlatformTransform)
                {
                    if (col.physics != null && col.physics.IsGrounded()) col.physics.UnGround(false, false);
                    col.body.externalVelocity += Vec2.down * (Fix)18L;
                }
            }

            foreach (var obj in objects)
            {
                if (obj == null || obj.IsDestroyed || !obj.TryGetComponent(out FixTransform place) ||
                    !StormRules.Touches(place.position, x, end)) continue;
                switch (obj)
                {
                    case Grenade grenade when grenade.hasBeenThrown: grenade.Detonate(); break;
                    case Mine mine: mine.Detonate(); break;
                    case FlammableSmoke smoke: smoke.Ignite(); break;
                    case RocketEngine engine:
                        engine.TurnOff();
                        Updater.DestroyFix(engine.gameObject);
                        break;
                }
            }
            if (rock != null && !rock.IsDestroyed) Crack(rock);
        }

        private void Crack(StickyRoundedRectangle rock)
        {
            // As pedras de cenário não têm necessariamente o componente das pedras criadas pela habilidade.
            if (rock.TryGetComponent(out ResizablePlatform platform) && platform.isBeingRemoved) return;
            if (!damage.TryGetValue(rock, out var state)) damage.Add(rock, state = new StormDamage());
            int resistance = StormRules.Resistance(rock.rr.Scale, rock.baseScaleForPlatform);
            if (state.Hit(time, resistance))
            {
                damage.Remove(rock);
                Plugin.Log.LogInfo($"Tempestade: {rock.name} destruída com {state.Hits} impactos.");
                if (platform != null) platform.RemovePlatform();
                else Updater.DestroyFix(rock.gameObject);
            }
            else if (rock.TryGetComponent(out ShakablePlatform shake))
                shake.AddShake(LavaLayout.Hundredths(35), LavaLayout.Hundredths(12 * state.Hits));
        }

        private void LateUpdate()
        {
            if (ended) afterRound += Time.deltaTime * StormClock.Second;
            look.Begin(transform, time + (int)afterRound);
            foreach (var pair in damage)
                if (pair.Key != null && !pair.Key.IsDestroyed) look.Cracks(pair.Key, pair.Value.Hits);
            foreach (var track in tracks.Values)
                if (track.Seen == time && track.Clock.Cloud)
                    look.Cloud(track.X, track.Y, track.Hidden, track.Clock);
            look.End(ended);
            if (ended && !look.HasFlashes) enabled = false;
        }

        private void OnDestroy() => look.Dispose();
    }
}
