using System.Collections.Generic;
using HarmonyLib;

namespace BoplMorePlayers.Patches
{
    // Alguns sons têm uma versão por jogador, com o número no nome, e só existem de 1 a 4. Sem o som, o original só avisa
    // no log, menos no raio: Beam.ExitAbility lê timesSoundPlayed[-1], a exceção cai no meio da simulação e a rodada
    // acaba em empate para todos. Os jogadores 5 a 8 usam os sons dos jogadores 1 a 4.
    internal static class PlayerSounds
    {
        private const int VanillaPlayers = 4;
        private static readonly string[] perPlayerSounds = { "slimeWalk", "slimeJump", "slimeLand", "beamCharge" };
        private static readonly Dictionary<string, string> substitutes = BuildSubstitutes();

        public static string Existing(string name)
        {
            return name != null && substitutes.TryGetValue(name, out string substitute) ? substitute : name;
        }

        private static Dictionary<string, string> BuildSubstitutes()
        {
            var names = new Dictionary<string, string>();
            foreach (string sound in perPlayerSounds)
            {
                for (int id = VanillaPlayers + 1; id <= Network.Protocol.MaxPlayers; id++)
                {
                    names[sound + id] = sound + ((id - 1) % VanillaPlayers + 1);
                }
            }

            return names;
        }
    }

    [HarmonyPatch(typeof(AudioManager), nameof(AudioManager.Play), typeof(string), typeof(float))]
    internal static class PlaySoundPatch
    {
        private static void Prefix(ref string name)
        {
            name = PlayerSounds.Existing(name);
        }
    }

    [HarmonyPatch(typeof(AudioManager), nameof(AudioManager.Play), typeof(string), typeof(float), typeof(float))]
    internal static class PlaySoundWithPitchPatch
    {
        private static void Prefix(ref string name)
        {
            name = PlayerSounds.Existing(name);
        }
    }

    [HarmonyPatch(typeof(AudioManager), nameof(AudioManager.PlayInterruptable))]
    internal static class PlayInterruptablePatch
    {
        private static void Prefix(ref string name)
        {
            name = PlayerSounds.Existing(name);
        }
    }
}
