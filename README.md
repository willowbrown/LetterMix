# Letter Mix

A word game for Windows. Make words from a small group of letters across 12 levels of rising difficulty. Every round hides a word that uses all of the letters.

![Letter Mix](docs/screenshot.jpg)

## Features

- 12 levels from 4 to 7 letters, each with a word goal and a time limit; levels 8-12 also need the full-length word
- A pseudo-3D look drawn entirely in code (GDI+), with light and dark themes
- Combo multiplier (up to x5) for finding words quickly, and four power-ups: Freeze, +15 seconds, Reveal and Double points
- A daily challenge with one shared puzzle per day and a streak counter
- A shop to spend the points you score, prestige stars for a permanent bonus, and Easy / Normal / Hard difficulty
- Achievements, statistics, a leaderboard, tips between levels, a tutorial and three save slots
- Several players on one computer, each with their own progress, settings and stats
- Sound effects are synthesised at runtime (with a volume slider), so there are no audio files

## Play

Download **LetterMix-win-x64.zip** from the [Releases page](../../releases), unzip it and run `LetterMix.exe`. Windows 10/11, 64-bit. .NET is included, and there is nothing to install.

Windows SmartScreen may warn about an unrecognised app the first time because the game is not code-signed. Choose **More info**, then **Run anyway**.

Click the tiles or just type letters, press **Enter** to submit, **Backspace** to delete, **Space** to shuffle, **1-4** for power-ups and **Esc** to pause. Ctrl+D opens the daily challenge, Ctrl+B the shop, Ctrl+S save/load and Ctrl+P the players. **F1** shows the tutorial.

## Build from source

Requires Visual Studio 2026 (or the .NET 10 SDK) with the .NET desktop workload.

```
dotnet build LetterMix.slnx -c Release
```

Or open `LetterMix.slnx` in Visual Studio and press F5. To make the single-file release build:

```
dotnet publish LetterMix.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=none
```

## Data

Progress is stored as plain text under `%APPDATA%\LetterMix`, with a folder per player. Nothing is uploaded anywhere.

## Credits

Created by Wil Brown, written with Claude. Word lists: [dwyl/english-words](https://github.com/dwyl/english-words) (`words_alpha`) and [first20hours/google-10000-english](https://github.com/first20hours/google-10000-english) (common words).
