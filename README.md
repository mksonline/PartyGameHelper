# PartyGameHelper

A platform in .NET 10 and C# that hosts party games. Tambola is the first one.

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

    dotnet run --project src/PartyGameHelper.Server --launch-profile http

Find your computer's address on the home Wi-Fi, such as 192.168.1.20. Your firewall may ask to allow the connection.

- Phone, iPhone or Android: open `http://192.168.1.20:5168`
- TV: open `http://192.168.1.20:5168/tv` in its browser. On the phone, choose **Show on TV** and type the code.

Run the tests with `dotnet test`.

## Build the Android app

This needs the Android workload (`dotnet workload install maui-android`), the Android SDK and a JDK.
The project is left out of the solution file so that everything else builds without them.

    dotnet publish src/PartyGameHelper.Android -c Release -p:AndroidSdkDirectory=<your Android SDK>

That signs with a debug key. To update an app that is already on a phone, sign with the key it was first signed with.
Never commit a signing key.

The Android app plays on the phone, but can't reach a TV yet. The game server has to be hosted first, and its
address put into `MauiProgram.cs`.

## How it is laid out

| Project | What it holds |
| --- | --- |
| `PartyGameHelper.Core` | The rules of the platform: `IGame`, `IGameSession`, commands, saving, speaking, second screens. No game and no user interface. |
| `PartyGameHelper.Games.Tambola` | Tambola: how it picks numbers, and how its board looks. |
| `PartyGameHelper.UI` | The screens around every game: home, buttons, dialogs, full screen, sound. |
| `PartyGameHelper.Web` | The app that runs in a phone's browser. |
| `PartyGameHelper.Android` | The same app as an installable APK, with Android's own voice and always full screen. |
| `PartyGameHelper.Server` | Serves the app and the TV page, and passes the board from phone to TV. |

`PartyGameHelper.Core` never refers to a game. Reset, exit, open last session, start new session, saving,
sound and the TV come from the platform, so a new game gets them without extra work.

## Add a game

1. Create a Razor class library that refers to `PartyGameHelper.Core`.
2. Implement `IGame` and `IGameSession`, and draw the board in a Razor component that takes `State` and `Controls`.
3. Register it beside `TambolaGame` in `Program.cs` of `PartyGameHelper.Web` and `PartyGameHelper.Server`, and in `MauiProgram.cs`.

## Where voice, Matter and casting plug in

- **Voice:** pass the words that were heard to `GameHost.HearAsync`. Pause listening while `GameHost.IsSpeaking`.
- **Matter:** call `GameHost.RunAsync` with a command id, such as `pick-next`.
- Either one can get `NeedsConfirmation` back when a game in progress would be lost.
- **Another way to reach a TV:** implement `IGameScreen` and pass it to `GameHost.ConnectScreenAsync`.

## Not built yet

Voice listening, Matter, starting the TV with Google Cast, and inviting players.
The TV page has been tried in desktop Chrome only, not on a real TV.

The Baloo 2 typeface is used under the SIL Open Font License, included beside the font file.
