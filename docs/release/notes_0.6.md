# BED 0.6.0

BED 0.6 brings sprite animation. You can watch a sprite's animations play and change them on a timeline. It also makes games lighter on small and older computers.

**Download:** BED-win-x64.zip below. Unzip it into a new folder and open **BED.exe**. Windows may say it doesn't know the publisher: click **More info**, then **Run anyway**.

## New

- **Watch your sprites move.** The **Sprite animation** panel plays a sprite's clips. Change the speed, pause, step a frame at a time, zoom in, flip it, and show its anchor and points.
- **Change an animation on its timeline.** The **Animation editor** sets which picture each frame shows and how long it stays. Insert, duplicate, move or remove frames, loop a clip or play it once, add named points such as a hand, and set the pivot. Every change can be undone. **Save clips** checks the sheet before it writes anything, and BED asks before throwing away edits you haven't saved.
- **A Made with BED screen** your game can show when it starts, with room for your own picture behind and in front of the mark.
- **Games that rest when nothing moves.** A game can let its window sleep until something happens, and cap its frame rate. It's off unless the game asks.
- **Older graphics chips.** Games now run on chips with only OpenGL 2.1, such as the Raspberry Pi 3's.

## Fixed

- A game no longer crashes when an older graphics chip runs short of memory. It tries again next frame, and the game is told so it can free some.
- A key that repeats no longer keeps a resting game awake. Only real input wakes it.
- Checking whether a frame has changed is much faster, so a game that's resting uses less of the computer.
- Gum screens use Gum's stable release instead of a preview, and new games use it too.

## Known issues

- Windows only. Gum and your AI app are installed separately.

**Please try to break it.** Tell us what goes wrong with **Help > Report a problem**.
