using BoplFixedMath;
using HarmonyLib;
using UnityEngine;

namespace BoplMorePlayers.Guard
{
    // O último índice é novo. Não muda os IDs de habilidades salvas ou transmitidas.
    [HarmonyPatch(typeof(SteamManager), nameof(SteamManager.Awake))]
    internal static class ShieldCatalog
    {
        internal const string Key = "Great Shield";

        private static void Postfix(SteamManager __instance)
        {
            if (SteamManager.instance != __instance) return;
            var list = __instance.abilityIconsFull;
            if (list.IndexOf(Key) >= 0) return;
            var prefab = new GameObject(Key);
            prefab.SetActive(false);
            Object.DontDestroyOnLoad(prefab);
            prefab.AddComponent<FixTransform>();
            var ability = prefab.AddComponent<InstantAbility>();
            ability.SetCoolDown((Fix)ShieldState.Cooldown);
            ability.cooldownStoppedDuringTimeStop = true;
            prefab.AddComponent<ShieldMarker>();
            list.sprites.Add(new NamedSprite(Key, ShieldArt.Icon(list.GetSprite(2)), prefab, false));
            Plugin.Log.LogInfo($"Escudão registrado no índice {list.IndexOf(Key)}");
        }
    }

    internal sealed class ShieldMarker : MonoBehaviour { }

    [HarmonyPatch(typeof(LocalizationTable), nameof(LocalizationTable.GetText))]
    internal static class ShieldLabel
    {
        private static bool Prefix(string enText, Language lang, ref string __result)
        {
            if (!string.Equals(enText, ShieldCatalog.Key, System.StringComparison.OrdinalIgnoreCase)) return true;
            __result = lang == Language.PTBR ? "Escudão" : ShieldCatalog.Key;
            return false;
        }
    }

    [HarmonyPatch(typeof(SlimeController), nameof(SlimeController.EnterAbility))]
    internal static class ShieldCast
    {
        private static void Prefix(SlimeController __instance)
        {
            if (__instance.TryGetComponent<GreatShield>(out var shield)) shield.Lower();
        }
    }

    [HarmonyPatch(typeof(InstantAbility), nameof(InstantAbility.EnterAbility))]
    internal static class ShieldRaise
    {
        private static void Postfix(InstantAbility __instance, PlayerInfo playerInfo)
        {
            if (!__instance.TryGetComponent<ShieldMarker>(out _)) return;
            var slime = playerInfo.slimeController;
            if (!slime.TryGetComponent<GreatShield>(out var shield)) shield = slime.gameObject.AddComponent<GreatShield>();
            shield.Raise(slime, playerInfo);
        }
    }

    [HarmonyPatch(typeof(SlimeController), nameof(SlimeController.OldUpdate))]
    internal static class ShieldTick
    {
        private static void Prefix(SlimeController __instance, Fix simDeltaTime)
        {
            if (__instance.TryGetComponent<GreatShield>(out var shield) && shield.enabled)
                shield.Step(simDeltaTime);
        }
    }

    [HarmonyPatch(typeof(PlayerCollision), nameof(PlayerCollision.KillPlayerOnCollision))]
    internal static class ShieldHit
    {
        private static bool Prefix(PlayerCollision __instance, CollisionInformation collision)
        {
            return __instance.IsInvulnerable || !__instance.TryGetComponent<GreatShield>(out var shield)
                || !shield.isActiveAndEnabled || !shield.Block(collision);
        }
    }

    internal sealed class GreatShield : MonoBehaviour
    {
        private SlimeController slime;
        private Player player;
        private ShieldState state;
        private SpriteRenderer arc;
        private AudioSource sound;

        internal void Raise(SlimeController owner, PlayerInfo info)
        {
            slime = owner;
            player = PlayerHandler.Get().GetPlayer(info.playerId);
            state = new ShieldState(info.forwardsVector, player.AimVector());
            enabled = true;
            if (arc == null)
            {
                var node = new GameObject("Escudão");
                node.transform.SetParent(transform, false);
                arc = node.AddComponent<SpriteRenderer>();
                arc.sprite = ShieldArt.Arc;
                arc.sortingLayerName = "explosion";
                arc.sortingOrder = 21;
                sound = node.AddComponent<AudioSource>();
                sound.playOnAwake = false;
            }
            arc.enabled = true;
            Play(ShieldArt.Open);
        }

        private void Play(AudioClip clip)
        {
            var audio = AudioManager.Get();
            sound.PlayOneShot(clip, audio.currentMasterVolume * audio.sfxVolume * .58f);
        }

        internal void Step(Fix delta)
        {
            if (!player.IsAlive || slime.currentState == SlimeController.State.ragdoll) { Lower(); return; }
            state.Step(GameTime.FixedDeltaTime(player.Id, delta), player.AimVector());
            if (state.Left <= Fix.Zero) Lower();
        }

        internal void Lower()
        {
            if (!enabled) return;
            if (arc != null) Play(ShieldArt.Close);
            enabled = false;
        }

        private void OnDisable()
        {
            if (arc != null) arc.enabled = false;
            enabled = false;
        }

        // O brilho é visual. O teste de ângulo, o relógio e a mira usam a simulação fixa.
        private void LateUpdate()
        {
            Vector2 v = (Vector2)state.Facing;
            arc.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg);
            float size = (float)slime.playerPhysics.radius * 2.15f * (state.Flashing ? 1.08f : 1);
            Vector3 scale = transform.lossyScale;
            arc.transform.localScale = new Vector3(size / scale.x, size / scale.y, 1);
            arc.color = state.Flashing ? Color.white : new Color(.55f, .94f, 1, Mathf.Clamp01((float)state.Left * 5));
        }

        internal bool Block(CollisionInformation hit)
        {
            var source = hit.colliderPP.fixTrans;
            if (source == null || source.IsDestroyed) return false;
            int layer = source.gameObject.layer;
            Vec2 incoming = source.position - slime.body.position;
            if (layer == LayerMask.NameToLayer("Projectile") || layer == LayerMask.NameToLayer("orb"))
            {
                if (source.TryGetComponent<Orb>(out var orb) && !orb.killsOnContact()) return false;
                if (source.TryGetComponent<Projectile>(out var p) && !p.canHurtOwner && p.GetPlayerId() == player.Id) return false;
                incoming = ShieldState.FromShot(incoming, hit.colliderImpactVelocity);
            }
            else if (layer == LayerMask.NameToLayer("Explosion"))
            {
                if (source.TryGetComponent<Explosion>(out var blast))
                {
                    // LavaBox usa a mesma camada de explosão das granadas e minas.
                    if (blast.PlayerOwnerId == Constants.ENVIRONMENTAL_PLAYER_ID) return false;
                    if (!blast.canHurtOwner && blast.PlayerOwnerId == player.Id) return false;
                }
                if (source.TryGetComponent<BeamObject>(out var beam)) incoming = ShieldState.FromShot(incoming, beam.hitbox.right);
            }
            else if (layer == LayerMask.NameToLayer("Player"))
            {
                var attack = source.GetComponentInParent<Ability>();
                if (attack == null || !attack.KillPlayersOnContact) return false;
            }
            else return false;

            if (!state.Block(incoming, out bool impact)) return false;
            if (impact) Play(ShieldArt.Clang);
            return true;
        }
    }

    internal struct ShieldState
    {
        internal const int Cooldown = 6;
        internal Vec2 Facing { get; private set; }
        internal Fix Left { get; private set; }
        private Fix flash;
        internal bool Flashing => flash > Fix.Zero;

        internal ShieldState(Vec2 forward, Vec2 aim)
        {
            Facing = aim == Vec2.zero ? forward : aim;
            Left = (Fix)2;
            flash = Fix.Zero;
        }

        internal void Step(Fix delta, Vec2 aim)
        {
            if (delta <= Fix.Zero) return;
            Left -= delta;
            flash -= delta;
            if (aim != Vec2.zero) Facing = aim;
        }

        internal bool Block(Vec2 incoming, out bool impact)
        {
            // Lasers podem tocar por vários passos. Cada passo é defendido, sem repetir o som a cada quadro.
            bool blocked = Left > Fix.Zero && Covers(Facing, incoming);
            impact = blocked && !Flashing;
            if (impact) flash = (Fix).16f;
            return blocked;
        }

        // O centro de uma flecha rápida pode já ter passado do jogador na hora da colisão.
        internal static Vec2 FromShot(Vec2 offset, Vec2 travel) => travel == Vec2.zero ? offset : -travel;

        internal static bool Covers(Vec2 direction, Vec2 incoming) =>
            incoming != Vec2.zero && Vec2.Dot(direction, Vec2.NormalizedSafe(incoming)) >= (Fix).5f;
    }
}
