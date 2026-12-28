# Cat Cursor (unofficial mod)

A mod of [Cat Cursor by brocketdesign](https://github.com/brocketdesign/cat-cursor) that adds more things to wear and a new way to play. **Windows only**, based on version 1.4.

![A cat rides a robot vacuum, jumps down and runs after the pointer](docs/mod-demo.gif)

![Halo, burning tail, cape, wizard hat, crown and sunglasses](docs/mod-extras.png)

![Six superheroes run, tap and shout, each with its own power](docs/mod-heroes.gif)

## What this mod adds

| | |
|---|---|
| **Glowing halo** | Floats above the ears and follows the head |
| **Burning tail** | Flames that fit the length and thickness of every animal's tail |
| **Trails** | Sparkles, a ribbon or paw prints behind a running cat, or prints in little patches of snow that follow its paws as it walks and runs |
| **Costumes** | Hats, glasses, a diving mask with a snorkel, a monocle, collars, scarves, a cape, a backpack, bird wings, fairy wings, and a beach set (straw hat, diving mask, swim ring, surfboard), and a Christmas set (a soft santa hat, antlers, a red nose, a wreath with poinsettias, a gift box on the back). One thing on the head, face, neck and back at the same time, each with its own colour |
| **6 superheroes** | Voltpaw, Emberfox, Frostbun, Bouldor, Duskclaw and Novahound, until now only on the Mac, with their suits and powers. Give any of the powers to your own characters too |
| **Kancil** | A mouse-deer: thin legs on small hooves, a spotted back and pale chevrons on the throat |
| **Robot vacuum** | Leave the mouse alone and the cat hops on for a ride. Move it and the cat jumps down |
| **Zoomies** | After a quiet while the cat suddenly runs in rings or a figure of eight around the pointer. The idea comes from [Edbert Chan's Mac version](https://github.com/brocketdesign/cat-cursor/pull/2) |
| **Runs off while you type** | With **Step aside while I type** on, the cat runs to one side and trots back a few seconds after you stop. The idea comes from [Kattention](https://github.com/brocketdesign/cat-cursor/pull/31) |
| **Hides in full screen** | Games, films and slide shows get the normal arrow and no cat. The idea comes from [Andrey Kiryantsev](https://github.com/brocketdesign/cat-cursor/pull/11) |
| **Quieter if you like** | Turn off the scrolling sound, or the talking when the volume changes. The ideas come from [boyan0707](https://github.com/brocketdesign/cat-cursor/pull/4) and [Ruslan Fedorov](https://github.com/brocketdesign/cat-cursor/pull/26) |
| **Steadier** | The cat keeps moving when Windows is slow to answer. The idea comes from [NeGitNeGel](https://github.com/brocketdesign/cat-cursor/pull/33) |
| **Soft light and shadow** | Coats, costumes and eyes have some depth now. One switch brings the flat sticker look back |
| **Real ears** | The inside of a cat's, fox's or bunny's ear now narrows as the head turns, and every animal flicks an ear now and then or turns one to listen |
| **Hides from recordings** | Off at first. The cat stays on your screen but not in screenshots and recordings, and it can still show up while you are in a call |
| **Volume key fix** | With **Step aside while I type** on, the cat no longer disappears when you change the volume |

The halo, flames, trails, costumes and powers are in the **Extras** tab (the bow), each with its own colour. Everything else is in the **Cursor** tab (the paw).

![Before and after: flat coats on top, soft light below](docs/mod-light.png)

## Get this mod

There is no download, so you build it yourself. You need Windows 10 or 11, [Git](https://git-scm.com/downloads) and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
git clone -b fitur-saya https://github.com/1139word/cat-cursor.git
cd cat-cursor\windows
dotnet build -c Release -o out
& "out\Cat Cursor.exe"
```

The download links further down are for the original app, without these changes.

## Bahasa Indonesia

Ini mod tidak resmi dari [Cat Cursor buatan brocketdesign](https://github.com/brocketdesign/cat-cursor), khusus Windows. Mod ini menambahkan halo bersinar, ekor api yang mengikuti bentuk ekor tiap hewan, trail, kostum (jubah, topi penyihir, mahkota, kacamata), enam pahlawan super yang sebelumnya hanya ada di Mac, robot vacuum yang bisa dinaiki, dan zoomies (hewan tiba-tiba berlarian saat suasana tenang). Hewan juga lari ke samping saat kamu mengetik dan bersembunyi saat layar penuh, dan suara scroll serta celotehan volume bisa dimatikan. Hewan kini punya cahaya dan bayangan lembut, telinga yang lebih berdimensi dan sesekali bergerak, dan bisa disembunyikan dari screenshot dan rekaman. Mod ini juga memperbaiki hewan yang menghilang saat volume diubah.

Halo, api, trail, kostum, dan kekuatan super ada di tab **Extras** (ikon pita). Robot vacuum dan zoomies ada di tab **Cursor** (ikon kaki). Cara memasangnya sama dengan perintah di atas.

## Credits

- **Idea:** the "Cat cursor" concept by [bitan paul (@bitan_builds)](https://x.com/bitan_builds/status/2136065279038029899), which inspired the original app.
- **App, characters and drawings:** [brocketdesign](https://github.com/brocketdesign/cat-cursor).
- **Ideas for some of the additions:** the people named in the table above, from their pull requests to the original project. Soft light and hiding from recordings were inspired by the announcement of bitan paul's Cat Cursor 2.0; the code here is our own.

This mod is not made or supported by any of them, so please don't report problems with these additions to the original project.

---

*Everything below is the original README.*

# Cat Cursor

Your mouse pointer, replaced by a little cat that runs after your mouse. Or a fox. Or a bunny.

![Characters running and talking](docs/demo.gif)

**[Download for Mac](https://github.com/brocketdesign/cat-cursor/releases/latest/download/Cat-Cursor.zip)** · macOS 14 or later, Apple Silicon and Intel

**[Download for Windows](https://github.com/brocketdesign/cat-cursor/releases/latest/download/Cat-Cursor-Windows.zip)** · Windows 10 or 11, new and a little less tested

[Watch the video](https://github.com/brocketdesign/cat-cursor/releases/latest/download/cat-cursor-square.mp4)

## Install on a Mac

1. Download and open the zip, then drag **Cat Cursor** to your Applications folder.
2. Open it. macOS blocks it the first time, because the app isn't registered with Apple (that needs a paid developer account).
3. Go to **System Settings > Privacy & Security**, scroll down and click **Open Anyway**. You only do this once.

## Install on Windows

1. Download the zip, right-click it and choose **Extract All**.
2. Open **Cat Cursor.exe**. Windows shows a blue warning, because the app isn't signed (that needs a paid certificate). Click **More info > Run anyway**.

There is nothing else to install. The cat's icon sits next to the clock, and Control-Alt-Shift-C turns it on or off. To remove the app, quit it from that icon and delete the file.

## Turning it off

The app asks for no permissions and never goes online. On a Mac, to turn the cat off, press Control-Option-Command-C or use its menu bar icon. Quitting brings your normal arrow back.

## What it does

![Every reaction](docs/reactions.png)

Clicks, scrolling, purring and dizzy falls have soft sound effects, and each animal has its own voice. Turn them on or off in the app's icon menu, or set the volume in the **Cursor** tab.

It also has a ball of yarn you can throw around the screen (in the same menu).

## Toys

![Batting yarn, stalking a wind-up mouse, swatting a feather, hugging a plush fish](docs/toys.png)

Leave the mouse alone for a few seconds and your cat starts to play. Pick its toy in the **Cursor** tab: a ball of yarn, a wind-up mouse, a feather, a plush fish, a surprise, or nothing.

## 12 characters

![The built-in characters](docs/characters.png)

## 6 superheroes (Mac only for now)

![Voltpaw, Emberfox, Frostbun, Bouldor, Duskclaw and Novahound](docs/heroes.png)

Move fast or click to see their powers: lightning, fire, ice, earthquakes, shadow smoke and stars. They're at the end of the **Styles** row. You can also give a cape, a hero suit or a power to your own characters.

[Watch them in action](https://www.youtube.com/shorts/15-0VEQwVsY)

## Your language

![The language picker, where every language has its own meow](docs/languages.png)

English, 简体中文, Français, 日本語 and Español. The app follows your computer, and the speech bubble at the top of its window changes it.

Yours isn't there? Click the speech bubble, then **Create a language…**. You get a small text file to translate, and **Add a language…** puts it in the app right away. To share it with everyone, see [how to translate](Languages/README.md).

## Make your own

Change the colours, pattern, eyes, ears, tail and accessories, use any emoji or your own picture, or press **Surprise me**. The app's icons change to match.

The settings come in two designs, red yarn and golden cat parts. Switch between them at the top of the window.

![The settings in both designs](docs/make-your-own.png)

## Build it yourself

`./build.sh` builds the app, zips it and installs it in `~/Applications`. It needs Xcode's command line tools and nothing else.

| File | What's in it |
|---|---|
| `Pose.swift` | The moves |
| `Rig.swift` | The bones |
| `Renderer.swift` | The GPU drawing |
| `Follower.swift` | Reactions to the mouse |
| `Style.swift` | The built-in characters |
| `Powers.swift` | The superheroes' powers |
| `Toys.swift` | The toys, and how they are played with |
| `Play.swift` | The two designs of the settings, and the Mac menu |
| `Lang.swift` | Languages, with one file each in `Languages/` |

The Windows version is in `windows/` (C#, no extra packages). `dotnet build windows` makes it on a Windows PC, and GitHub builds and tests every change.

On a Mac, your own styles are saved in `~/Library/Application Support/Cat Cursor/styles.json`. `CATCURSOR_DIR=$(mktemp -d) "build/Cat Cursor.app/Contents/MacOS/CatCursor" --logictest` runs the checks without moving your pointer. `promo/` draws the video and pictures, and `promo/sound.py` makes every sound and the music.

Inspired by the "Cat cursor" concept by [bitan paul (@bitan_builds)](https://x.com/bitan_builds/status/2136065279038029899). All code and drawings here were made from scratch.
