# Crownless

A medieval village and kingdom builder in pixel art, made with Godot and C#. Start with four people around a campfire, bring them through the winter, trade with your neighbours, and become the ruler of a realm or the vassal of another one.

![A village in Crownless](docs/screenshot.png)

**Status:** Version 0.6, playable but unfinished. Single player against the AI, entirely offline.

## What is in the game

- **Village:** 15 kinds of buildings to place, residents with names, traits and needs, jobs with priorities, short production chains
- **Seasons:** sowing in spring, harvest in autumn and winters in which people freeze without coal
- **People:** persuade wanderers with offers and promises, lose the game without an heir
- **Families:** weddings, births, children who grow up and inherit the leadership, old age
- **Dangers:** wolves, bears and bandits, fought with militia and professional soldiers in squads
- **Disasters:** epidemics, fires, droughts and snowstorms, with healers and wells against them, or switched off
- **World:** a homeland in grassland, snow or desert, four biomes and five to ten villages that grow, starve, trade and send out settlers without you
- **Trade:** travelling merchants, caravans with escorts, prices that follow supply
- **Politics:** campaigns, vassals, daughter villages, tribute, loyalty and revolts, foreign kingdoms with rulers, envoys, armies and wars against each other, alliances with a duty to help on both sides

## Getting started

You need:

- [Godot 4.8](https://godotengine.org/download), the **.NET** edition
- [.NET SDK 10](https://dotnet.microsoft.com/download)

Build the game and import the assets once, then start it. `godot` stands for the path of your Godot executable:

```
dotnet build
godot --headless --path . --import
godot --path .
```

You can also open the folder in the Godot editor and press F5.

The game starts in English. The **DE** button at the top left switches to German, **EN** back to English.

## Controls

| Input | Effect |
|---|---|
| Left click | Inspect or select |
| Right click | Send the leader or squad, or attack |
| WASD, drag with the right mouse button | Move the camera |
| Mouse wheel | Zoom |
| Space | Pause |
| 1, 2, 3 | Speed 1x, 2x, 5x |
| H | Jump to the village |
| M | Alarm: call the militia or give the all-clear |
| K | Overview map |
| Esc | Cancel or close |
| F5, F9 | Save, load |
| N | Found a new village: homeland, disasters and world number (discards the current game unless you saved it) |

## Project structure

| Folder | Content |
|---|---|
| `src/Simulation` | All rules of the game in plain C#, without Godot |
| `game` | Presentation and input in Godot |
| `locale` | German translation, the English texts in the code are the keys |
| `assets` | Graphics, listed in [docs/ASSETS.md](docs/ASSETS.md) |
| `tests/Simulation.Tests` | Tests of the rules, the performance and the translation |
| `tests/Game` | Checks that play the real game with simulated input |
| `docs` | [Design document and roadmap](docs/GAME_DESIGN.md), [development log](docs/DEVLOG.md), [asset list](docs/ASSETS.md), [prompts for graphics](docs/ASSET_PROMPTS.md) |

The simulation runs in fixed ticks with reproducible random numbers. The same seed and the same input always lead to the same game.

## Tests

```
dotnet test tests/Simulation.Tests
godot --path . --script tests/Game/controls.gd -- --seed=42 --save=C:/Temp/test.json
```

Every file in `tests/Game` names its own call at the top. The checks overwrite the save game given with `--save`, so do not use your own.

Useful options after `--`: `--seed=42` for a certain world, `--home=snow` or `desert`, `--tick=9000` to simulate ahead, `--zoom=0` to `7`, `--map=1`, `--language=de`, `--screenshot=picture.png`.

## Translation

Texts in the code go through `L.T("...")`, or `L.F($"...")` if they contain values. Add the German text to `locale/de.po`. A test reports missing and unused entries.

## Privacy

Crownless collects no data. There is no account, no tracking and no network connection. Save games and settings stay on your computer.

## Licence

No licence has been chosen for the source code yet, so all rights are reserved for now. The graphics were created with PixelLab, see [docs/ASSETS.md](docs/ASSETS.md) for the terms.
