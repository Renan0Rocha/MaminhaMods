# BoplMorePlayers

Bopl Battle with up to **8 players**, online through Steam invites or on the same PC. The original game stops at 4.

![Eight players in one match](https://raw.githubusercontent.com/Renan0Rocha/MaminhaMods/main/docs/partida.jpg)

- **8 teams.** Play free-for-all, or pick the same color to be on the same team.
- **Less freezing with 5 or more players online.** In the original game, one connection hiccup freezes everyone's screen. Here,
  a guest's hiccup only freezes that guest's screen.
- **Room for everyone.** Spawn points for 8 on every map of the game, and lobby, score and draw screens that fit them.
- **The group stays together** when someone closes the game after a match.
- **26 lava maps.** On most of them, a geyser bubbles for one second and then kills anyone above it. On many, the rocks sink, slide,
  spin or crack, and on a few the lava rises or falls from above. They are drawn along with the
  game's 124 maps.
- **Rare round conditions** on the game's own maps, one at most per round: low gravity, a meteor shower or rising water.

- **Lightning storms.** Starting five seconds into the round, spending ten seconds in the top quarter of the arena attracts
  lightning. Clouds roll in across the top of the screen and light up above the target: blue warns of a downward push, and
  red warns of a lethal strike, starting with the second bolt in the sequence. Dodge in the last second or drop below the
  danger zone for three seconds to reset. Platforms block the bolt but break after repeated hits. Space maps have no storms.

Made for Bopl Battle 2.5.1.

## How to play

**Everyone in the lobby needs this mod, in the same version.** The bottom right corner of the main menu shows yours, for example
`2.5.1 + BoplMorePlayers 0.12.0`.

- **Online:** start the game from the mod manager first, then invite your friends or accept an invite through Steam. If you accept an
  invite with the game closed, Steam opens it without mods.
- **Same PC:** press A on each controller (X on PlayStation). One person can use the keyboard and mouse. When the 4 slots are taken,
  another one appears, up to 8.

## Good to know

- Public matchmaking stays off, because the game blocks it when it finds mods.
- Online matches, matches with more than 4 players, and rounds on the lava maps don't save replays.
- Don't combine it with other mods that change the number of players or teams. Maps from other mods haven't been tested.
- With 5 or more players online, one of the games gathers everyone's inputs: at first, the host's. If that connection hiccups,
  everyone still freezes, and someone with a steadier connection takes over in the next round.
- That network mode is new, and so far it has only been tested with simulated players.

## Settings

In `BepInEx/config/com.renanrocha.boplmoreplayers.cfg`, created the first time the game opens with the mod:

| Setting | Default | What it does |
|---|---|---|
| `MaxPlayers` | 8 | Online lobby size when you are the host |
| `IgnoreMembersWithoutMod` | true | Ignores people in the lobby without the mod, who would otherwise block the start |
| `CentralFrom` | 5 | From this many players on, one of the games gathers everyone's inputs; 9 = never |

## Problems?

[Open an issue on GitHub](https://github.com/Renan0Rocha/MaminhaMods/issues) and attach `BepInEx/LogOutput.log` from your profile
folder, copied before you open the game again. The log is in Portuguese, and it includes the Steam names and IDs of the people in your
lobby.

This project is not affiliated with the makers of Bopl Battle.
