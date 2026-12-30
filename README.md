# REWIND

One control: hold anywhere to rewind time, release to let it run.

**Play in the browser:** https://omarhammoud.github.io/REWIND/

**Play on a PC:** run `Builds/Windows/REWIND.exe` (mouse or space bar), or open the folder in Unity 6000.7.1f1,
load `Assets/Rewind/Game.unity`, set the Game view to a portrait size and press Play.

**The rule that makes it a game:** the orb, its trail, particles, progress and backdrop all run
backwards. Red barriers are anchored in time and keep moving. If they reversed too, every release
would replay the same future, so rewinding could never save you. The setting is
`HazardRateWhileRewinding` in `Assets/Rewind/Settings/GameConfig.asset`, next to every other tuning value.

**Energy** drains while rewinding and refills while moving. Running dry ends the streak.
**Score** is distance plus points for obstacles, shards, perfect passes (0.06 s from disaster) and
clutch saves (rewinding within 0.3 s of a crash), times the streak multiplier. Rewinding undoes points and shards.

**The course** is built from the patterns in `Assets/Rewind/Patterns`. To add one: Assets > Create > Rewind > Pattern
in that folder, fill in the steps, then run Rewind > Check Patterns and Add to Game. An expert bot plays each
pattern at full difficulty and leaves out any that cannot be beaten. Steps can be linked:
*Flow* opens in rhythm with the steps before it, *Break* is shut for anyone who does not rewind first.
Pacing rises for three patterns, then eases off, and climbs overall until 900 m.

**New obstacle:** add an `ObstacleKind`, its boxes in `Obstacle.GetBoxes`, a recipe in
`ObstacleCourse.Create`, raise `KindCount`, and add an `UnlockAt` distance. Collision, drawing and the fairness tests pick it up.

**Look and sound.** One shader and one draw call: every shape goes through `ShapeBatch`, in the layers listed in
`WorldRenderer`. Lights running up the walls mark a Flow link, amber double arrows a Break link. Effects store
only the moment they happened, so rewinding plays them backwards. Sounds are composed by `Editor/SoundSynth.cs`
into `Assets/Rewind/Audio`; replace any file there with your own and it will be kept.

**Menus and progress.** Pages are built in code in `Game/UI/Screens.cs`; behind them the game plays itself.
Progress is stored in `profile.json` (`SaveSystem`), rules for records and milestones live in `Core/Profile.cs`.
Cosmetics and worlds are lists in `Settings/GameConfig`. The daily course comes from the UTC date (`DailyMode`).
A new way to play is a class derived from `GameMode` plus a button that calls `GameManager.Play`.

**On a phone, in the browser.** Menu Rewind > Build Web Preview, then `python Tools/serve-web.py <this PC's address>`
and open `http://<address>:8080` on a phone in the same network. Browsers cannot reverse or muffle sound, so
`AudioManager` uses mirrored music clips and volume there; vibration is not available.

**Around the project.** `Builds/Windows` and `Builds/Web` hold the playable versions, `Tools` the test scripts
(`test-core.sh`, `test-scene.sh`), the phone server and `SoundPreview`, `Screenshots` the latest test pictures,
`Archive/phase1` the first prototype. Player progress is kept by Windows in `AppData/LocalLow/Rewind/REWIND`.

| Folder | Contents |
| --- | --- |
| `Core` | The whole simulation in plain C#: fixed 120 Hz ticks, history buffer, rewind, energy, obstacles, scoring, autopilot |
| `Game` | Unity side: flow, input, camera, drawing, audio, UI. Reads the simulation, never changes its state directly |
| `Editor` | `Rewind` menu: rebuild the scene from code (overwrites scene edits), build the Windows preview |
| `Tests` | Edit Mode: rules, fairness, allocations. Play Mode: the real scene with simulated touch |
