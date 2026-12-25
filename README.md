# PartyGameHelper

A platform in .NET 10 and C# that hosts party games. It has Tambola, and a Score Board for any game played in rounds.

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

    dotnet run --project src/PartyGameHelper.Server --launch-profile http

The window shows the addresses to open, on this computer and on the home Wi-Fi, such as 192.168.1.20. Your firewall may
ask to allow the connection.

- Phone, iPhone or Android: open `http://192.168.1.20:5168`
- TV: open `http://192.168.1.20:5168/tv` in its browser. On the phone, choose **Show on TV** and type the code.
  The TV's buttons work with the arrow keys and OK on a remote. The phone runs every press, so keep the game open on it.
  If the phone's page is loaded again, choose **Show on TV** again. It remembers the code.

The phone's back button or gesture closes a dialog, asks to leave a game, or goes back to all games.

Run the tests with `dotnet test`.

## Build the Android app

This needs the Android workload (`dotnet workload install maui-android`), the Android SDK and a JDK.
The project is left out of the solution file so that everything else builds without them.

    dotnet publish src/PartyGameHelper.Android -c Release -p:AndroidSdkDirectory=<your Android SDK>

That signs with a debug key. To update an app that is already on a phone, sign with the key it was first signed with.
Never commit a signing key.

To use a TV with the Android app, run the game server on a computer on the same Wi-Fi, as above. In the app, choose
**Show on TV** and type the computer's address, such as 192.168.1.20. The app remembers it. That connection isn't
encrypted, so the app only accepts home network addresses.

## How it is laid out

| Project | What it holds |
| --- | --- |
| `PartyGameHelper.Core` | The rules of the platform: `IGame`, `IGameSession`, commands, saving, speaking, second screens. No game and no user interface. |
| `PartyGameHelper.Games.Tambola` | Tambola: how it picks numbers, and how its board looks. |
| `PartyGameHelper.Games.ScoreBoard` | Score Board: players, rounds, totals, and its answers. |
| `PartyGameHelper.UI` | The screens around every game: home, buttons, dialogs, full screen, sound, voice, and the cartoon theme. |
| `PartyGameHelper.Web` | The app that runs in a phone's browser. |
| `PartyGameHelper.Android` | The same app as an installable APK, with Android's own voice and always full screen. |
| `PartyGameHelper.Server` | Serves the app and the TV page, passes the board from phone to TV, and button presses back. |

`PartyGameHelper.Core` never refers to a game. Reset, exit, open last session, start new session, saving,
sound and the TV come from the platform, so a new game gets them without extra work.

## Add a game

1. Create a Razor class library that refers to `PartyGameHelper.Core`.
2. Implement `IGame` and `IGameSession`, and draw the board in a Razor component that takes `State` and `Controls`.
   A board that people tap to fill in also implements `IEditableBoard`.
3. Draw the picture for its card in a second component, `IGame.Thumbnail`. Without one, the card shows only the name.
4. Register it beside `TambolaGame` in `Program.cs` of `PartyGameHelper.Web` and `PartyGameHelper.Server`, and in `MauiProgram.cs`.

## Cartoon theme

All games share one sense of humor: a sound, a short word such as "Great!" or "Ouch!" in a cartoon voice, and a face
that jumps up over the board. Then the game's own words follow in the normal voice, so names and numbers stay clear.

- **A game only says what happened.** Its session returns a `Moment` from `TakeMoment()`, such as `new(MomentKind.Good)`,
  or null for no reaction. `MomentKind.Tick` is a small sound without a word, for what happens many times in a game.
  `new(MomentKind.BigWin, 3)` lets character 3 react, and without a number anybody may.
- **The platform does the rest**, on the phone and on the TV: it follows the sound button, pauses voice listening, and
  a newer action cuts the reaction off. It already reacts to starting, opening, resetting and leaving a session.
- **Words, voices and characters** are in `CartoonCast` in Core. Words must suit every game, so nothing from one game or sport.
- **Faces** are drawn by `<Face Mood="..." Character="..." />`, which any board can use.
- **Sounds** are in `voice.js`, made up from plain tones, so there are no recordings.

## Where voice, Matter and casting plug in

- **Voice:** `VoiceControl` listens through an `IVoiceInput`, one for browsers and one for Android. See below.
- **Matter:** call `GameHost.RunAsync` with a command id, such as `pick-next`.
- Either one can get `NeedsConfirmation` back. Run `yes` or `no` to answer `GameHost.Asking`.
- **Another way to reach a TV:** implement `IGameScreen` and pass it to `GameHost.ConnectScreenAsync`.

## Voice commands

Tap the microphone and say what you want, such as "Next please", "Pick next number", "Open last session",
"Start new session", "Reset" or "Exit Tambola". The whole sentence has to be a command, so that chatter does nothing.
Every action is spoken, such as "Ok! The next number is 47". Exit, Reset and starting over a game in progress
ask first, and "Yes", "No" or a tap answers. A command asks by having a `Question`. Each command lists its phrases in C#
(`PlatformCommands` and the game's own session), and a game lists how its name gets misheard in `NameMishearings`.

It also answers questions, such as "what was the last number", "say last 4 numbers", "say all numbers",
"how many numbers are left", "which numbers are left" and "was 47 picked". A long answer stops at "Stop", which is heard in the pause after
every ten numbers, or at a tap. A game answers questions in `IGameSession.Answer`.

People word the same thing in many ways, and `Speech` in Core handles what is common to every game:

- **Politeness and names:** "Hey Tambola, can you please tell me the last 5 digits" is read without the opening, the
  closing and the game's name. A sentence such as "I didn't hear the next number" can only ask, never pick.
- **Mishearings:** "las t5 numbers" becomes "last 5 numbers", and "nest round" becomes "next round".
- **Yes and no** in someone's own words, such as "yeah, go ahead" and "of course not".
- **Patterns:** `Speech.Phrases("start|begin a|- new_game")` lists every wording of a command.

Questions and scores are understood by the words in them, and one unknown word means that it was chatter.
`WaysToSayItTests` holds the sentences that have been tried, and the chatter that must do nothing. When a sentence isn't
understood, add it there first.

- The microphone is closed until it is turned on, and while the app is speaking.
- Sentences that arrive together, such as "Prasun 5" and "Seema 6", are answered one after the other. The same command
  repeated runs once.
- A spoken score shows at once, but its reply waits about a second, so that the next score can follow after a pause.
- The phone's or browser's own speech service turns speech into words, and may send the sound over the internet to do it.
- Browsers only open the microphone on an `https` address or on `localhost`, so voice does not work on a phone that
  opens the `http://192.168...` address above.

## Score Board

| Say | What happens |
| --- | --- |
| "Add player Manish", "Remove Prasun" | A player joins or leaves. "Add players Manish, Seema and Prasun" adds three. |
| "Everyone gets 5", "Seema and Prasun got 5 each" | Gives several players the same score. |
| "Rename Seema to Sima" | Corrects a name. |
| "Prasun 5, Seema 6, Manish 7" | Fills in several scores of the current round. "Round 2, Prasun 5, Seema 6" names the round. One undo takes them all back. |
| "Give Seema 7 points", "Take 3 points from Manish" | Adds to or takes from the score of that round. |
| "Next round" | The next number follows by itself. Only the last round can be removed ("Remove last round"). |
| "Prasun, round 1, 5" | Fills in or corrects that score. "Round 1, Prasun, 5" works too. "Prasun scored 5" fills in the current round. |
| "Undo" | Takes back the last change, up to 50 of them, until the app is closed. |
| "What is Prasun's score", "Who is winning", "Who is losing", "Stats" | Answers out loud. Who is winning or losing also shows both of them: the winner blushes and the loser cries. |

Everything also works by touch: a cell opens a number pad, and a name can be corrected or removed. A name that is heard
a little differently still finds its player. The highest total leads. Reset clears the scores and keeps the players.
A cell that nobody has filled in shows and counts as 0. Tapping the moon asks who is winning.
Each player gets a cartoon character that is saved with the session. Its face follows how the player is doing.
There is room for 20 players and 60 rounds.

The first page shows a card for every game. "Open Score Board" or a tap on its card opens its start screen, and "All games"
goes back. Both also work on the TV.

## Winners

Tap **Winners** to see and hear who won what. Hold it for 3 seconds, keep holding while you say "Seema completed first row", then let go, and the
win is saved as text with the session. No sound is kept. The usual prizes get one standard wording, so "2nd line" is
saved as "second row". A box opens at the same time. It fills with what the app hears, and
you can let go and type instead. A win is saved only when both
the name and the prize are clear. Otherwise the words stay in the box to correct, and the app asks for the missing part. The
next announcement can be just that.
`TambolaScore` lists the prizes. "Change" beside a
saved win corrects its name or prize. "Who won what", "who completed first row"
and "what did Seema win" are answered out loud.

Any game gets the button when its session implements `IScoreKeeper`.

## Not built yet

Matter, starting the TV with Google Cast, and inviting players.
The TV page has been tried in desktop Chrome only, not on a real TV.

The Laila typeface is used under the SIL Open Font License, included beside the font files.
