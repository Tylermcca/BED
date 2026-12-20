# Changelog

Notable changes to BED are recorded here, following [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.6.0] - 2026-12-20

BED 0.6 brings sprite animation. You can watch a sprite's animations play and change them on a timeline. It also makes games lighter on small and older computers.

### Added

- **Sprite animation** panel: pick a sprite in your project and watch its clips play. You can change the speed, pause, step a frame at a time, zoom, flip it, and show its anchor and points.
- **Animation editor**: change a clip on its timeline. Choose the picture each frame shows and how long it stays, then insert, duplicate, move or remove frames. A clip can loop or play once. Add named points, such as a hand, set the pivot, and make or rename clips. Every change can be undone and redone. **Save clips** checks the sheet before it writes it, and unsaved edits ask before they're thrown away.
- A **Made with BED** launch screen games can show, with an optional layer behind and in front of the mark.
- A game can let its window sleep while it has nothing to draw (`EditorAppOptions.IdleWait`): the loop waits on input, a resize or a timer instead of drawing every frame. Drawing done in software (a Vulkan device that is the CPU, such as llvmpipe) can be capped with `EditorAppOptions.SoftwareFrameRate`, and any game can cap its frames with `EditorAppOptions.FrameRate`. All are off unless a game asks.
- An OpenGL 2.1 fallback for graphics chips with no core profile, such as the Raspberry Pi 3's. It draws and swaps on its own thread, beside the next frame's work.
- `EditorApp.Timings`: how long rendering and swapping took and what the last frames drew, for a game's own log. `EditorApp.GraphicsCard` names the card it draws with.
- A passive item can take keyboard and screen-reader focus without being pressed (`Ui.FocusOnly`).
- A game can open without screen-reader support when that library won't start (`WithoutAccessibility`), and drop a tap a touch screen sends twice (`DropEchoedClicks`).

### Changed

- Gum screens use Gum's stable release, 2026.12.2.1, instead of a preview.
- Frames that haven't changed skip the graphics card's work, and pictures let go of their memory copy once it's uploaded.
- Child programs start with a clean build environment, and BED's own tests pass on a clean Windows PC with no graphics driver.

### Fixed

- A game no longer crashes when an older graphics chip runs short of memory. It tries again next frame, and the game is told so it can free some.
- A repeating key, or a key BED doesn't know, no longer keeps a sleeping window awake. Only real input wakes it.
- Checking whether a frame changed is much faster: one quick fingerprint a frame, shared by everything that asks.
- Gum's stable release fixes the preview's rough edges; new games made by BED use it too, and the package notices match.

## [0.5.1] - 2026-11-22

Fixes from testing 0.5.0 on a fresh Windows PC. Please keep trying to break it, and tell us what goes wrong with **Help > Report a problem**.

### Changed

- Gum screens use the November 16 preview, including fixes for values linked to other parts, thin borders and saved-screen updates. New games created by BED use the matching version, and package notices reflect the included versions.

### Fixed

- When a new game needs the .NET SDK, Play says so in plain words, with a button to download it.
- The getting-started steps now match the example that opens.
- Stop now stops the 2D garden.
- The start window opens bigger, with Try the example first.
- A tour started inside the example stays in it, rather than making a second copy.
- The box asking before a game runs is in plain words; the exact command is under Show details.
- Samples show their plain names, such as 2D garden, in the title and messages.
- The long code under each object's name is hidden until you ask for it.
- A new game opens on its screens, not an empty settings table.
- "1 file", not "1 files".
- The tour's steps are worded plainly.
- The physics island shows its controls in the window, not only in its title.
- The Play console is readable when a game has no window of its own.
- The getting-started steps are up to date: what's new in 0.5, today's button and folder names, and no link to a guide missing from the download.
- The Checkers game window fits on the screen.
- A screen reader can say each Checkers board square and what stands on it.
- Routine messages leave the screen after a while, and a newer message replaces an old one; problems stay until something newer replaces them.
- The Open project page says "Game add-on", like the start page.
- Tab reaches every button on the start page.
- When a rules file can't be read, the message names the file.
- Text at the edge of the scrolling start page is no longer drawn half cut off.

## [0.5.0] - 2026-11-16

The 0.5 preview is now the main download, unchanged. BED now helps you start a game, work on it with your own AI app, and see inside it while it runs. Everything new since 0.4.0 is listed under 0.5.0-preview.1 below. **Please try to break it**, and tell us what goes wrong with **Help > Report a problem**.

### Highlights

- **File > New game** makes a small playable game, with Gum screens, settings and C# code.
- **Help > Connect an AI app** connects Claude, Codex or Cursor to your project, after showing you the change.
- **Live values** and **View > Game picture** let you see and try values in a running game that supports them.
- **Tools > Build game** and **Tools > Open game code** build your code and take you to the line of a build error.
- **Export** adds the credits, notices and checklist you need before selling a game.

### Known issues

- Live values and game pictures work only in games set up for them, such as the included garden and physics island.
- A full check with a real screen reader hasn't been done yet.
- The OpenGL fallback view shows sprite outlines, not images.

## [0.5.0-preview.1] - 2026-11-15

A preview to try. The stable download remains 0.4.0.

### Added

- **File > New game** creates a small playable game with editable data, a Gum menu and play screen, and its C# source. The Windows player is included. Saving data or a screen updates the running game. A [first-game guide](docs/guide/first_game_with_ai.md) walks from a new folder to changing a rule and rebuilding it.
- AI tools refuse requests for data, files, game pictures and live values when an asset is forbidden for AI use, or its permission is unknown or cannot be checked. The reply asks the owner to review the [asset record in BED](docs/guide/content_rights.md).
- The bundled checkers sample has a standalone player that loads its saved board without BED's editor libraries.
- The physics island's **jump** input lifts a crate upward: press **Space** in its player, or use **jump** in AI picture requests and **Live values**.
- A [future-ideas register](docs/future.md) records later requests, their origins, what support they need and their current status.
- Each new game includes rules for an AI assistant: use BED's checked data tools, preview changes, make one undoable edit and save explicitly. The [AI guide](docs/guide/using_bed_with_ai.md) also has a copyable rules file for existing projects.
- **Help > Connect an AI app** adds the open project to your chosen assistant after you review the change. Existing settings are backed up; the connection can be removed.
- **Tools > Build game** builds saved files without starting Play. Its errors include a source line when supplied and something to try.
- **View > Game picture** shows pictures from games that share them with BED, including games made with **File > New game**. Stop ordinary Play, choose **Start picture run**, then **Take picture** or **Stop picture run**. The game runs without a window and pauses between requests. See [game pictures](docs/guide/see_the_game.md).
- An AI assistant can receive pictures from the running garden and physics island without opening a game window. It can try short key holds, see what changed and move the island's camera.
- **Live values** shows values from games that choose to share them: position, speed and jump strength in the garden; body height, vertical speed, gravity and mass on the physics island. Trial changes affect the current run; **Keep this value** writes a confirmed setting to saved data.
- **Tools > Open game code** uses your own editor, remembered in **Options > Locations**. Build error links open the reported source line in a named editor.
- Export adds asset credits, BRUTAL notices, licence and logo files, a release checklist and an AI-content disclosure worksheet for the person to review before selling.
- [New guide pages](docs/guide/README.md) cover connecting an assistant, building, seeing the game, live values, opening code and preparing an export.

### Changed

- Panel tabs and edges are easier to see in every theme, with clearer selected tabs, drag grips and drop targets.
- A game can ask for a large preview in a middle tab. A person's saved panel layout still takes priority.
- Pick lists and table cells show friendly choice labels supplied by a game's maker while saving the same underlying values. Checks and undo text use those labels too.

### Fixed

- Pressing **Edit in Gum** while the Gum instance BED started is still opening no longer starts another copy. BED says that Gum is still opening.
- AI read tools say **couldn't check** and name the missing input when they cannot read a file or complete a reference check, instead of implying there are no findings.
- Automated read checks now match the **couldn't check** wording used for missing or unreadable inputs.
- **New game...** on the start screen opens the chooser before any project is open. Sample rows show plain names such as **2D garden** and **Physics island**, including when reached by keyboard or a screen reader.
- **Start live values** fits in a narrower window, with the explanation that no game window opens beside it.
- **Live values** stays out of the standard layout for games that do not share values.
- Build and live-value controls are available as soon as a file opens, including through the command palette.
- Windows app and test builds can run in either order without losing the libraries' documentation files.

### Known issues

- This is a preview for Windows x64; the stable download remains 0.4.0.
- Your assistant app and Gum are installed separately. Changing the starter's C# code needs the .NET 10 SDK; trying its included player does not.
- Live values and AI game pictures need support from the game. They do not attach to arbitrary running games.
- Export's checklist and notices still need a person's review before release.
- The OpenGL fallback view shows sprite outlines, not images. A full walkthrough with a real screen reader has not been done yet.

## [0.4.0] - 2026-11-13

Game screens made in [Gum](https://docs.flatredball.com/gum), the free menu and screen designer, are now part of the main download. BED shows your Gum screens as your game will draw them, opens them in Gum with one button, and updates by itself when you save in Gum. Coming from 0.3.1? The two 0.3.9 previews below list everything Gum brings. **Please try to break it**, and tell us what goes wrong with **Help > Report a problem**.

### Added

- **Pick a part of a Gum screen:** click it in the picture, or choose it from the list (for the keyboard and screen readers). BED outlines it and shows its name and size, and Edit in Gum tells you which part to pick there.
- **Names for copies** in **Options**: choose how a duplicated or pasted item is named: `Cube (1)`, `Cube.001`, `Cube_1`, `Cube2` or `Cube copy`, with a live example. Copies take the next free number and never stack: copying `Cube (1)` gives `Cube (2)`. AI assistants and the command line use the same rule.
- Prefab copies can carry their own name.

### Changed

- **Preferences is now called Options**, as in other Windows programs.
- BED uses Gum preview 7 (2026.11.13.2-preview.7).
- BED's own test run is faster.

### Fixed

- The Gum screens check said "warnings" when every screen was fine but BED couldn't tell how your game draws text. It now says the check passed, with that note under it.
- Everything fixed in the 0.3.9 previews below, including **Edit in Gum** opening the screen you were looking at.

### Known issues

- BED doesn't make a new Gum project for you yet. Make it in Gum, inside your project's folder.
- Gum can't yet be told to select a part inside a screen, so Edit in Gum opens the screen and names the part for you to pick.
- Builds and the download are Windows only.
- Physics uses a Windows-only native library, and a game must opt in to it.
- The OpenGL fallback view shows sprite outlines, not images.
- A full walkthrough with a real screen reader has not been done yet.

## [0.3.9-preview.2] - 2026-11-13

An update to the Gum preview. BED now uses Gum's own fixes for the problems we reported, and Edit in Gum opens the screen you were looking at.

### Changed

- BED uses Gum preview 6 (2026.11.12.1-preview.6), which carries Gum's fixes for the problems BED reported. Several of BED's own workarounds are gone.
- Games that use BED's window no longer carry BED's sound preview, model import or picture import. Only BED itself has them, so a game's download is smaller and its licence list shorter.

### Fixed

- **Edit in Gum** opened the whole project even when the Gum screens panel showed one screen. It now opens Gum on that screen. If Gum already has your screens open, BED brings it to the front and tells you which screen to pick there.
- A Gum screen whose parts contain each other now shows the rest of the screen and says which parts form the loop. It keeps following saves while you fix the loop in Gum.
- Live Gum pictures now use Gum preview 6's own reload setup, so saving in Gum updates the picture without BED arranging a separate watcher.
- The Gum screens check now takes supported picture file types from Gum, keeping the check in step with the Gum version included in BED.

## [0.3.9-preview] - 2026-11-12

A preview to try. Game screens made in [Gum](https://docs.flatredball.com/gum), the free menu and screen designer: BED checks them, shows them, and opens them in Gum for you. The checkers sample now has its title and match screens made in Gum. See the [Gum screens guide](docs/guide/gum.md).

### Added

- **Gum screens panel** (**File > Show Gum screens**): each screen drawn by Gum itself, as your game will show it. When you save a screen in Gum, the picture updates by itself.
- **Edit in Gum**: opens your screens in Gum. BED finds Gum on its own, brings it to the front if it's already open, and asks you to pick it only when it can't find it.
- **Gum screens check** in the Checks panel: Gum's own checker looks at every screen and lists anything missing, such as a picture or a font, with what to do about it. It knows which fonts your game needs from how the game draws its text, and an AI assistant can run the same check.
- **Options > Locations**: where Gum is, the folder new projects go in, and a folder of extra adapters, each with **Browse...** and **Back to normal**.
- The checkers sample's title and match screens are made in Gum. They grow with the text size and fit the window, and a running game updates when you save them in Gum.

### Fixed

- The Checks panel called findings that are only for your information **Warning**. They are now labelled **Note**.

### Known issues

- BED doesn't make a new Gum project for you yet. Make it in Gum, inside your project's folder.
- Builds and the download are Windows only.
- Physics uses a Windows-only native library, and a game must opt in to it.
- The OpenGL fallback view shows sprite outlines, not images.
- A full walkthrough with a real screen reader has not been done yet.

## [0.3.1] - 2026-11-12

Two fixes for the checkers sample in the download.

### Fixed

- The checkers game closed as soon as it opened when started from the download. It now opens.
- **Play in its own window** on the checkers board said it couldn't find the game. It now finds the game in the sample's folder and opens it.

## [0.3.0] - 2026-11-12

BED 0.3: prefabs, 2D levels, physics, levels in games and builds, a big usability pass, and samples to try them. It is the same as 0.3.0-rc.7 apart from its version number and one guide picture; the release candidates below list every change and fix since 0.2.1-rc.1.

### Fixed

- The first steps guide showed an old picture of the start screen with the samples in a separate list. It now shows the samples in the project list, as BED does.
- Everything fixed while 0.3 was a release candidate is listed under each candidate below: among them the 3D view's flicker, levels that wouldn't close or save with **Save all**, files changed by an AI assistant not loading until the project was reopened, and samples missing from the start screen.

### Known issues

- Builds and the download are Windows only.
- Physics uses a Windows-only native library, and a game must opt in to it.
- The OpenGL fallback view shows sprite outlines, not images.
- A full walkthrough with a real screen reader has not been done yet.

## [0.3.0-rc.7]

Seventh release candidate for 0.3: the samples are in the start screen's project list.

### Changed

- The start screen's project list shows every folder in BED's **samples** folder, marked **Sample**, so you no longer have to find the folder. Anything you put in that folder shows up too, and an empty folder shows none. **Remove from list** hides a sample for good; its files stay.

### Fixed

- The samples were in a separate list beside the projects, with fixed names, so a folder you added to **samples** never showed and a sample couldn't be removed. They're now ordinary rows in the project list, read from the **samples** folder next to BED.

## [0.3.0-rc.6]

Sixth release candidate for 0.3: files another program changes, such as an AI assistant, load in BED by themselves.

### Fixed

- When another program changed an open file, such as an AI assistant adding to a level, BED stopped Play and you had to close and reopen the project to see the change. Now a file with no unsaved changes in BED loads the new version by itself within a second, and Play runs it. If you have unsaved changes, a **Changed outside BED** box offers **Use the saved version** or **Keep my changes**. **Refresh** in the Files panel also picks up the change.

## [0.3.0-rc.5]

Fifth release candidate for 0.3: the samples are on the start screen, and the first steps explain the Windows unknown-publisher box.

### Added

- The start screen lists the samples that come with BED under **Samples**: the 2D garden game, the 3D crate island, a 3D level to build on and checkers. One click opens one; you no longer have to find the samples folder.

### Fixed

- The first steps now say what to do when Windows shows a blue "Windows protected your PC" box naming an unknown publisher: click **More info**, then **Run anyway**.

## [0.3.0-rc.4]

Fourth release candidate for 0.3: the 2D and physics samples are now small games you can play, and the 3D view no longer flickers.

### Added

- The 2D garden sample is now a small game you play in a window. The round friend walks with the arrow keys or A and D, jumps with Space, collects the coins and finishes at a flag; R starts again and Esc quits. It plays the saved level, so moving things in BED changes the game, and exported copies play too.
- The 3D physics sample now plays in a window. Build and Play shows the island with its models, colours and textures, lit by the sun with soft shadows over a calm sea. The crates fall and settle, the paddle pushes them, and you can click to drop more crates, turn and zoom the camera, and press R to start again from the saved level. Headless runs with `--seconds` or `--frames` still print the same summary.
- Every change to BED now builds and runs all its tests on a clean Windows machine on GitHub, and the README shows whether they pass.

### Fixed

- The 3D view no longer flickers while you move the camera. Holding the right mouse button to look around, flying with W A S D, panning and zooming used to make the objects blink out on every frame the mouse moved; zooming with + and -, turning with Ctrl and the arrow keys, and framing with F or Enter each made them blink once. They now stay on screen.
- The third-party notices in the download name BED.exe and bed-cli.exe, the programs you actually run, instead of older program names.

## [0.3.0-rc.3]

Third release candidate for 0.3: plain words throughout the editor.

### Changed

- Editor text uses plain words instead of programming terms: the prefab, physics, assets, Play and problem messages now say "prefab copy", "changed in this copy", "rules folder" and "file" instead of words like instance, override, schema and document. The Motion field explains static, dynamic and kinematic, a finished game says "Finished normally" instead of "exit code 0", and hidden or locked objects show "(hidden)" or "(locked)" in the Outliner.
- The Outliner no longer adds bracketed words such as "[instance]" to prefab rows. A prefab copy shows its name in a prefab colour with a small box icon, parts that still match the prefab are slightly dimmer, and a part changed in that copy gets a small dot after its name. Hovering a row says what it is in plain words, and screen readers hear the same, such as "crate_1, copy of crate". The high contrast theme has its own prefab colour.

### Fixed

- The level Outliner labelled prefab rows with programming words: "[instance]", "[inherited]" and "[local changes]". It now shows a box icon, a prefab colour and a dot on changed parts, with plain-words explanations on hover.
- About 150 messages, buttons and hints used programming terms such as "admitted", "override", "node", "schema" and "document". They now say what they mean in plain words.
- A game that ended normally was reported with "exit code 0". It now says "Finished normally", and a crash says "Stopped with error code" and the number.
- "Add empty" didn't say what it adds. It now reads "Add empty object".
- Status messages from saving, checking and Play used words like "stale" and "resolve the disk conflict". They now say, for example, "Those results are out of date; run the check again" and "choose which version to keep".

### Known issues

- Messages about a broken data file can still use technical terms.
- Everything listed under 0.3.0-rc.2's known issues still applies.

## [0.3.0-rc.2]

Second release candidate for 0.3: samples for the new features, and fixes to boxes and panels covering the level view.

### Added

- **A flat sprite sample.** The download's `samples/sprite-2d` is a small, original cartoon 2D level: a sky with clouds, rolling hills, grassy ground, wooden crates, coins, flowers, pennant flags and a round lilac friend, in seventeen sprites on four drawing layers. A flag-and-block prefab is placed twice with one copy's size changed. Open it, move things, revert the changed copy, then Play it and export a build.
- **A prefab and physics sample.** The download's `samples/prefab-physics` is a small cartoon island in 3D: a grass floor, a striped paddle the game slides from side to side, a fence, trees and a beach ball, and a wooden crate prefab placed three times as a stack, each crate with a dynamic body and the top one heavier. Play builds the saved level, runs the simulation and reports what happened. Export build copies a game that runs the same physics without BED.
- The [Start here](docs/guide/start_here.md) guide walks through both samples, and the prefab, flat level and level guides point to them.
- Starting BED with `--settings <folder>` now keeps the window layout in that folder too, so a trial run doesn't change your own layout.

### Changed

- The physics sample game now moves kinematic bodies: the paddle slides 1.5 m each way along X every 4 seconds. When it ends it reports the simulated time, where the top crate came to rest and how far each kinematic body travelled.

### Fixed

- When a level opened, the welcome box and the guided tour's box could cover the Outliner, the Files panel and **Used by**. They now stay in a corner of the level view, sized to fit it, and move only when the view changes size.
- When a level opened after another file, the **Prefab and images** panel floated over the Inspector and the level view. It now docks beside the Files panel, and a layout saved by an earlier version with that panel floating is corrected once.
- Text was drawn with a small pixel font stretched to size, which looked blurry. BED now uses Windows' own interface font, so text stays sharp at every size.
- A very long message cut short in a data panel ended in a run of garbled characters. It now ends in an ellipsis.

### Known issues

- Neither new sample's game opens a window yet. Play shows their results as text in **Play console**; the physics sample reports where things ended up rather than showing them move.
- The 3D view doesn't light models yet, and each prefab copy copy also draws a grey marker cube, which the physics sample's crates are sized to hide.
- Physics runs only through the physics sample game, which uses a Windows-only native library. A game must opt in to physics.
- Builds and the download are Windows only.
- The download's original 3D level sample, `samples/scene-starter`, is still an older-format level, and BED doesn't convert it.
- The OpenGL fallback view shows sprite outlines, not images.
- This is a release candidate. A full walkthrough with a real screen reader has not been done for this release.

## [0.3.0-rc.1]

Release candidate for 0.3: everything since 0.2.1-rc.1.

### Added

- **Prefabs.** Place a reusable piece more than once and point its named slots at objects in the level. Change one copy: each changed field is marked and has a **Revert** button. When the original changes, **Review update** shows every change before you accept it. Your local changes are kept, and an update that would break one is refused as a whole. Duplicate a copy, unlink it with **Break Link**, or delete it.
- **2D levels.** Edit flat levels in X and Y. Place sprites from imported PNG images by picker or by dragging, and set their size, pivot, drawing order and sampling. Move, rotate and scale them with handles or the keyboard. The flat view remembers its camera for each level.
- **Levels in games and builds.** A game that opts in can read saved prefab and sprite levels, and Export build carries them with their checked assets. The copied game runs without BED, the original prefab files or the source images.
- **Physics.** Set a level's gravity and fixed time step in **View > Physics**. Give objects static, dynamic or kinematic bodies with a box, sphere, capsule or a box fitted to the model's bounds, plus mass and friction, in the Inspector. **Bounds** shows collision shapes in the view. A separate physics sample runs the saved bodies in a game, in Play and in an exported build. Flat levels keep bodies in X and Y. Simulation never changes your saved level.
- **Sound preview.** Play and stop WAV and Ogg sounds in Assets, with their format and length, and a plain reason when a sound can't play.
- **Pause and Step.** A game that supports it can pause, advance exactly one tick and resume from Play (F9, F10 and F11), while its window keeps drawing.
- **Go to the problem.** A check finding, or a message the game prints in a set format, can take you to the saved field it names. **Back** returns you to where you were.
- **Recent projects.** Pin projects to the top of the list. A project that has moved stays listed until you remove it.
- **Engine-style layout.** The Outliner sits on the left, the view in the centre, the Inspector on the right and Files and Assets at the bottom. Play, Pause, Step and Stop sit in the middle of the toolbar.
- **Camera controls like other game editors.** Alt and the left button orbit, the middle button pans, Alt and the right button dolly, and holding the right button with W, A, S, D, Q and E flies. F frames the selection. An optional W/E/R keymap for move, rotate and scale is in Options.
- **A guided tour.** The first time you open a project, BED offers a short tour of a working example. You can skip it and reopen it from **Help > Take the tour**.
- **Report a problem.** **Help > Report a problem** shows exactly what a report contains, with personal paths removed. Copy it, save it, or open the public new-issue page in your browser to submit it yourself. Nothing is sent automatically. `bed-cli report` prints the same report.
- **Readability.** Choose 100%, 150% or 200% text and a high-contrast theme in Options; both are remembered. With the Windows theme setting, BED follows Windows high contrast.
- **Assistive tools.** Screen readers and other assistive tools can press buttons, tick boxes, choose items and set or step numbers, using the same checks as the keyboard and mouse.
- Search the Outliner by property names and values, edit a transform value across several selected objects at once, and have tables remember column widths, order and sort for each file.

### Changed

- **Renamed code.** BED's own libraries, projects and namespaces are now `Bed.*` instead of `Brutal.Authoring.*`. Rebuild game adapters, plug-ins and games that read levels against the renamed libraries. The programs are still `BED.exe` and `bed-cli.exe`, and BRUTAL's own package names are unchanged.
- **Settings folder.** Personal settings move to a new BED folder. The first start copies your old settings once and leaves the old folder alone. Saved project, data, level and prefab files are unchanged.
- **Plug-in API 0.2.** Plug-ins and adapters declare API 0.2; the 0.1 line is no longer accepted. The [compatibility notes](docs/api/compatibility_changes.md) list what changed and how to update.
- Text is larger by default and follows Windows' text size.
- The start screen fills the window.
- Tables size their columns to their content.
- Errors appear next to the field you edited, as well as in the status bar.
- Opening a level project shows its level straight away.
- In the 3D view, hold Shift while dragging to turn snapping off or on for that drag. Alt now orbits the camera. Alt still reverses snapping for arrow-key nudges.
- Large projects, big levels and saves do less repeated work, so the editor stays responsive.

### Fixed

- The 3D and 2D views could not be closed. They now close from their tab, their own window, the menu or the keyboard, and ask to save a changed level first.
- **Save all** and **Close project** refused in level projects. They now save or close levels and data files together, in one decision.
- Levels were listed in Files as files BED can't open. They now open.
- Play and **Save as** in levels showed leftover "not connected yet" messages. Play now runs the saved level. Save as explains that a level keeps its place in the project, and Save updates it.
- Copy, Paste and the other Edit menu commands now work in prefab and 2D levels.
- **Save all** with data and level files together needed extra clicks while checks ran. It now finishes in one click, and the editor stays responsive.
- Jumping to a search result or a new item in a long list didn't scroll to it. It now scrolls the item into view.
- The keyboard couldn't reach every control in the asset picker. It now can.
- `bed-cli --help` printed to the error stream. It now prints to standard output and exits successfully.
- Closing a project with several changed files now lists each file with its own Save and Don't Save choice.
- Undoing back to the saved state left the file marked as changed. It is now marked as saved.
- The prefab picker showed its "no prefabs" note even when prefabs were listed. It now shows the note only when there are none.
- A game that took a while to start could miss the Pause and Step connection. BED now waits for it.
- A broken sound file showed a decoder error. It now shows a plain reason.
- Move and rotate handles ignored the high-contrast theme. They now use its colours.
- With a command-line adapter file that holds several adapters, the wrong one could be picked. The one that recognises the project is now used.
- In the Inspector's long lists, the **Go to** box could shrink so a click missed it. It now moves to its own line when space is short.
- In Files, a row's **Repair** button could hang past the panel edge after pressing End. The whole row now scrolls into view.
- Choosing a disabled command in the command palette with the keyboard now says why it is unavailable.
- At larger text sizes, menus, links in Play messages and fix-it hints could be cut off. They now wrap or stay visible.

### Known issues

- Physics runs only through the separate physics sample, which uses a Windows-only native library. A game must opt in to physics.
- Builds and the download are Windows only.
- No sample level for prefabs, 2D or physics ships yet. The download's level sample is an older-format 3D level, and BED doesn't convert it. To try these features, your game's adapter must provide a new-format level.
- The OpenGL fallback view shows sprite outlines, not images.
- This is a release candidate. A full walkthrough with a real screen reader has not been done for this release.

## [0.2.1-rc.1] - 2026-11-09

Release candidate for 0.2: everything since 0.2.0-preview.

### Highlights

- Edit data projects whose files sit in folders and subfolders, with a game deciding which files belong to the project.
- A game can check a file in the background before it saves, and react once it has saved (for example, to rebuild a model from the saved design and refresh its preview).
- Edit long text, such as paragraphs of story, in multi-line text fields.
- See everything in the project that refers to the selected item, and jump to each one by keyboard.
- Replace a value across data files with a preview first, or apply one field to all selected table rows as one undoable edit.
- In levels: copy and paste objects between levels, group and ungroup them, rename them with every reference updated, and search the Outliner.
- `bed-cli scene` makes the same checked level edits from the command line.
- Open the 3D level sample, place a model, move it and save the level. The sample includes a textured crate.
- See models with multiple material parts, colours and textures in the 3D view. Browse texture thumbnails and model part counts in Assets.
- Press **F5** to Play your saved files with the game's own program, **Ctrl+F5** to Build and Play, and **Shift+F5** to Stop. Review the resolved commands in Play settings and read or copy the game's output in the Play console.
- Export a build from saved files, wait for its checks to pass, then copy it to a new or empty folder. The level sample's build includes its saved level and prepared assets and runs with BED closed. Export shows the file count, size and copied folder, and remembers the last destination for each project.
- Open the latest eight recent projects from the keyboard and change shortcuts in Keys. Follow the [keyboard guide](docs/guide/keyboard.md) for shortcuts and dialog controls.
- Read game output, labelled asset details and Export progress in the UI tree. Navigate Play settings and Export dialogs by keyboard.
- Enter supported check options in the Checks panel, with invalid choices blocking Run and changed choices marking old results stale.
- Find assistant connection examples in Help with a data file open. The start screen has a Getting started guide; the AI guide covers finding data, previewing edits and running checks.
- Open project folders using an adapter-recognised layout as well as the standard data and schema folders.

### Added

- Duplicate selected objects with **Ctrl+D**. When deleting an object, review the objects that refer to it before confirming; undo restores the change.
- Nudge number fields with **Up/Down**, **Shift** for larger steps and **Ctrl** for smaller steps.
- `bed-cli ai-setup` prints the same connection examples as the editor, with optional JSON output.
- The release check verifies the packaged AI guide and its setup examples alongside the level's Play and Export journeys.

### Changed

- A selected adapter's folder layout takes precedence over the standard layout; if the adapter returns no layout, the standard layout is used.

### Fixed

- BED no longer closes when a saved layout opens a panel in its own window.
- Saving a file you didn't change leaves its bytes, line endings and final newline exactly as they were.
- Keep Help visible on narrow menu bars by shortening optional heading and status text.
- Escape closes the start screen's Getting started guide and returns focus to its opener.
