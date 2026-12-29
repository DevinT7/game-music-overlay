# Game Music Overlay

Control your music on Windows without leaving your game. Skip, pause and change the music volume with shortcuts, and see what's playing in a small popup that lets clicks pass through to the game.

It works with the Spotify desktop app and other players that show up in Windows' media controls. There is no Spotify login and nothing to install.

![The small song popup in its Forza look, over Forza Horizon 5](images/forza-popup.jpg)

## Download

1. Download [GameMusicOverlay.zip](https://github.com/DevinT7/game-music-overlay/releases/latest/download/GameMusicOverlay.zip) and unzip it anywhere.
2. Double-click `GameMusicOverlay.exe`. It sits next to the clock.

Windows may show a warning the first time because the app isn't signed. It needs .NET Framework 4.8, which is included in Windows 11 and up-to-date Windows 10.

## Shortcuts

| Keys | What it does |
| --- | --- |
| `Alt` + `[` | Previous song |
| `Alt` + `]` | Next song |
| `Alt` + `\` | Play or pause |
| `Alt` + `;` | Music quieter |
| `Alt` + `'` | Music louder |
| `Alt` + `/` | Open the mouse panel; press again for the small popup |

You can change all of them in Settings. To close the app completely, click Quit on the General tab of Settings, or choose Exit from the icon by the clock. The volume shortcuts change only the music, not the game.

### On a controller

This works with Xbox controllers and others that Windows sees as one.

| Buttons | What it does |
| --- | --- |
| D-pad right / left | Next / previous song (Forza Horizon only) |
| Hold `LB`, right stick up / down | Music louder / quieter |
| Hold `LB`, click the right stick | Play or pause |
| Hold `LB`, click and hold the right stick | Open the panel; again for the small popup |
| Hold `LB`, right stick right / left | Next / previous song (other games) |

Controller shortcuts work only in Forza Horizon until you pick "All games" in Settings.

The game sees these buttons too. In Forza Horizon, clear D-pad left and right first, under Settings > Controls: Radio, Telemetry and Forza Link can use them. `LB` is the clutch and clicking the right stick sounds the horn.

The D-pad also moves through menus, and the app can't see when one is open. So after you press Menu, View or D-pad up, it ignores the D-pad until you accelerate again. In menus that open another way, such as after a race, the D-pad can still change the song.

## Features

- **Song popup:** appears when the song changes, then fades after 3 seconds. Turn on "Keep it on screen" to pin it. Names too long to fit run past in a loop, and the popup waits until you can read them.
- **Pill outside games:** a small black pill rests at the top center of the screen, like the Dynamic Island on an iPhone. Point at it for the song and all the controls, or scroll on it for the volume. It names each new song for a moment. You can turn it off in Settings.
- **Mouse panel:** seek, skip, shuffle, repeat, and change or mute the music volume.
- **Put them where you like:** drag the mouse panel by any empty part. To move the popup, open your game's menu so you can use the mouse, open the panel, click the arrows at its bottom right, then drag the popup. Both snap into place near a corner of the screen and otherwise stay where you drop them. Each game remembers its own spots. The pill outside games stays at the top center.
- **Looks that follow the game:** Forza Horizon, Fortnite, Minecraft, F1 25 and Marvel's Spider-Man Remastered (the look called Swing) have their own look. Other full-screen games get a standard one colored from the album art. You can also pick one look in Settings. In the Fortnite lobby the popup gets smaller and sits next to your profile picture, clear of the tabs and cards.

## Updates

The app checks GitHub for a new version when it starts and every four hours, and tells you when there is one. Click the message, or the button in Settings, to install it. The app restarts itself and keeps your settings. If the new version doesn't start, the old one is put back.

The check sends nothing about you or your music. To turn it off, switch off "Tell me about new versions" in Settings.

## If you don't see it over a game

Set the game's display mode to Windowed Fullscreen (or Borderless). True exclusive fullscreen hides every normal window. The shortcuts still work.

## Does it touch the game?

No. It is a normal always-on-top window with standard Windows shortcuts. It checks the name of the app in front (and, for Java programs, the title of its window, to recognize Minecraft), to choose a look, and whether the mouse pointer is visible. In the Fortnite lobby it also looks at a small patch of the screen, like a screenshot, to see if the panel behind your profile picture is open. It does not open, read or change the game itself. That said, no one can promise how a particular anti-cheat treats any overlay.

## Build it yourself

You need the [.NET SDK](https://dotnet.microsoft.com/download) 8 or later.

```
cd src
dotnet build -c Release
```

The app ends up in `src/bin/Release/net48`.

### Release a new version

Raise `<Version>` in `src/GameMusicOverlay.csproj` in your pull request. Once it is merged into `main`, GitHub builds, tests and publishes that version. Merges that leave the number alone publish nothing.

## Remove it

Turn off "Start when I sign in" in Settings, click Quit on the General tab of Settings, then delete the folder. Settings are kept in `%APPDATA%\GameMusicOverlay`.

## License

The code is under the [MIT License](LICENSE). The bundled fonts keep their own license, listed below.

## Credits

The Forza, Fortnite, Swing, Minecraft and F1 looks use modified versions of [Barlow Condensed](https://github.com/jpt/barlow), [Archivo](https://github.com/Omnibus-Type/Archivo), [Big Shoulders](https://github.com/xotypeco/big_shoulders), [Monocraft](https://github.com/IdreesInc/Monocraft) and [Saira](https://github.com/Omnibus-Type/Saira), under the SIL Open Font License 1.1. The license texts are in [`src/fonts`](src/fonts).

This is a fan-made project. It is not affiliated with Spotify, Microsoft, Playground Games, Epic Games, Sony, Insomniac Games, Marvel, Mojang, Electronic Arts or Formula 1.
