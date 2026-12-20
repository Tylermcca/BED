# BED: a game editor for BRUTAL games

[![Tests](https://github.com/Tylermcca/BED/actions/workflows/tests.yml/badge.svg)](https://github.com/Tylermcca/BED/actions/workflows/tests.yml)

BED edits a game's data, its 2D and 3D levels and its Gum screens, checks every change, plays the game and exports a copy, by hand or with your own AI assistant. It's free and open source (MIT).

It's made for games written in C# with [BRUTAL](https://github.com/ahwootech/BRUTAL), a free toolkit for making games. Its settings editor also works on any game's settings files (JSON).

**[Download BED 0.6.0](../../releases/latest)** (Windows) · **[Start here](docs/guide/start_here.md)** (ten minutes, no programming) · **[What's changed](CHANGELOG.md)**

## New in 0.6: sprite animation

- **Watch your sprites move:** the **Sprite animation** panel plays a sprite's clips. Change the speed, pause, step a frame at a time, zoom in and flip it.
- **Change an animation on its timeline:** the **Animation editor** sets which picture each frame shows and for how long. Every change can be undone, and BED asks before throwing away edits you haven't saved.
- **A Made with BED screen** your game can show when it starts.
- **Lighter on small and older computers:** games can rest when nothing moves, and they run on older graphics chips, down to the Raspberry Pi 3's.

### From 0.5: start a game, and see inside it while it runs

- **Start a game in one step:** **File > New game** makes a small game you can play straight away, with Gum screens, settings and C# code. The [first-game guide](docs/guide/first_game_with_ai.md) walks you through changing it.
- **Work with your own AI app:** **Help > Connect an AI app** connects Claude, Codex or Cursor to your project after showing you the change.
- **See and try values while the game runs:** **Live values** shows a running game's values and lets you try new ones. **Keep this value** saves one.
- **See the game without its window:** **View > Game picture** takes a picture of the running game whenever you ask, and so can your AI app.
- **Turn your code into a game:** **Tools > Build game** does it. If something in your code is wrong, BED opens it at the right line.
- **Get ready to sell:** Export adds credits, licence notices and a checklist to review.

| | |
|---|---|
| ![BED showing the live values of a character in the 2D garden while the game runs, with a new jump strength being tried](docs/images/bed-live-values.png) | ![BED's Game picture panel showing a picture of the running physics island](docs/images/bed-game-picture.png) |
| Live values: try a new jump strength while the garden runs. | Game picture: the running island, with no game window open. |

![A new game made with File > New game, showing its menu screen made in Gum and its settings](docs/images/bed-new-game.png)

Live values and game pictures work in games set up for them, such as the included garden and physics island. **Please try to break it,** and tell us what goes wrong with **Help > Report a problem**.

### From 0.4: game screens made in Gum

[Gum](https://docs.flatredball.com/gum) is a free designer for game menus and screens. BED shows your Gum screens as your game draws them, opens them in Gum with one button, and updates by itself when you save in Gum. See [Gum screens](docs/guide/gum.md).

![BED and Gum side by side: BED's Gum screens panel shows a game's title screen exactly as Gum shows it](docs/images/bed-gum-side-by-side.png)

## Try it (Windows, 2 minutes)

1. Download **BED-win-x64.zip** from the [Releases page](../../releases/latest).
2. Unzip it anywhere and double-click **BED.exe**. BED needs a free Microsoft add-on that most PCs already have. If it's missing, BED says so: install it from [Microsoft](https://aka.ms/vs/17/release/vc_redist.x64.exe) (the Visual C++ Redistributable, x64) and open BED again.

   Windows may show a blue "Windows protected your PC" box naming an unknown publisher, because BED doesn't have a paid publisher ID yet. Click **More info**, then **Run anyway**. It only asks once for each download.
3. Click **Try the example** to open your own copy of a 3D level. Take the short tour or explore on your own.
4. Select the crate. In **Inspector**, change **Position X** and press Enter. **Ctrl+Z** undoes the move and **Ctrl+S** saves.
5. To make your own game with **New game**, also install Microsoft's free [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) (Windows x64), which turns code into a program, then reopen BED. Then choose **Tools > Build and Play**.

### The samples

The start screen lists the samples that come in the download. Double-click one to open it, then choose **Tools > Build and Play** to play it.

- **A 2D garden:** walk with the arrow keys or A and D, jump with Space, collect the coins and reach the flag.
- **A 3D island:** a stack of crates with physics. Left-click to drop more crates; right-drag or A and D turn the camera.
- **A checkers game:** a game adding its own tools to BED, with its title and match screens made in Gum.
- **A 3D level to build on:** add models, move them, play it and export a copy.

Move things in BED, save, play again, and the game changes with them. [Start here](docs/guide/start_here.md#5-try-the-2d-and-physics-samples) walks through them.

## What BED does

- **A new game in one step,** with screens, settings and code ready to change.
- **The running game:** see and try its values, and take pictures of it, in games set up for it.
- **Game screens made in Gum:** see them, open them in Gum, check nothing they need is missing.
- **Levels in 2D and 3D:** place 3D models or 2D pictures, move, rotate and resize them, group them, and undo anything. The camera works like other game editors.
- **Reusable pieces:** build something once, place it many times, and change one copy without touching the others.
- **Physics:** give things weight, grip and a shape, and set the level's gravity. They fall and bump into each other when the game runs.
- **Your game's files:** browse models, look at pictures and play sounds, each with a note of where it came from and who may use it.
- **Your game's settings as tables and forms,** with mistakes shown right next to them, and links between files you can click to follow.
- **Play and Export:** run the game from your saved files, pause it and move one frame at a time, and export a copy that runs without BED.
- **Your game's own tools:** a small piece of your game's code (an adapter) can add its own checks, panels or a playable preview. See [Writing an adapter](docs/guide/writing_an_adapter.md).
- **Works with your AI app:** connect Claude, Codex or Cursor in one click, or let it use BED's command-line tool. Your assistant makes the same checked edits you make by hand. BED has no AI inside and sends nothing anywhere.
- **Keyboard and accessibility:** text follows Windows' text size, with larger sizes and high contrast in Options. See the [keyboard guide](docs/guide/keyboard.md) and [accessibility](docs/guide/accessibility.md).

### Use it on your own data

On the start screen, under **Open a project**, choose the **Data folder** with your settings files (JSON), and a **Rules folder (schema)** that says what each file may hold: one [rules file](https://json-schema.org/) per settings file, so `wares.json` follows `wares.schema.json`. Then click **Open**. If a file breaks its rules, BED still opens it and helps you fix it, and it won't save over a file another program changed.

The [guide index](docs/guide/README.md) covers everyday editing, [levels](docs/guide/levels.md), [Play](docs/guide/playing.md), [Export](docs/guide/exporting.md), [troubleshooting](docs/guide/troubleshooting.md) and [working with an AI assistant](docs/guide/using_bed_with_ai.md).

## What BED looks like

| | |
|---|---|
| ![BED editing a flat 2D level: a cartoon garden of sprites](docs/images/bed-sprite-level.png) | ![BED editing a 3D island level with a stack of crates](docs/images/bed-physics-level.png) |
| A 2D level with sprites. | A 3D level with prefabs and physics. |
| ![BED showing a recipes table in the dark theme](docs/images/bed-data-dark.png) | ![BED showing the checkers sample's board](docs/images/sample-checkers.png) |
| A data table in the dark theme. | A board game's adapter: edit the board by clicking. |

## Made with BED

I'm using BED on three or four games of my own, each a different kind of game with its own BED tools. They're why BED exists, and they keep shaping what it does next.

| | |
|---|---|
| ![A card game's table](docs/images/card-table.png) | ![BED on a card game's settings](docs/images/bed-card-settings.png) |
| A card game's table. | BED on the card game's settings. |
| ![A space sim, docked at a station](docs/images/space-station.png) | ![BED on a space sim's ship upgrades](docs/images/bed-space-augments.png) |
| A space sim, docked at a station. | BED on the space sim's ship upgrades. |

## What's next

Next, I'm fixing whatever people run into, and testing BED with a screen reader so blind players and makers can use it. After that: seeing values and pictures from any running game, not just ones set up for it; previews of materials and lighting; and the game running inside BED's own window. The full list is in [the roadmap](ROADMAP.md).

## Build from source

You need Windows and Microsoft's [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
git clone https://github.com/Tylermcca/BED.git
cd BED
dotnet run --project src/Bed.Launcher
```

The samples are in the `samples` folder: the level sample is `samples/SceneStarterProject`. To make a Windows zip of your copy: `python tools/package_release.py`. It goes in the `dist` folder.

## Made with AI help

BED was written with the help of Claude Code and Codex. There's no AI inside the app, and it sends nothing anywhere.

## Licence

Free and open source under the MIT licence: see [LICENSE.txt](LICENSE.txt). BRUTAL has its own licence; the notices for everything BRUTAL and BED use are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Contributions are welcome: see [CONTRIBUTING.md](CONTRIBUTING.md).
