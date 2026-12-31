# Prototype — run and validate

This is an initial Unity source prototype, not a validated release or APK.

1. Open this repository in Unity 6 (the project version file uses 6000.0.23f1; a compatible Unity 6 editor may upgrade it).
2. Wait for scripts to import.
3. Select **Brickora > Create or open prototype**. Press Play.
4. Drag a brick from the tray into the 3D scene and release it on a green preview to connect it; red previews never commit. When two fits share the finger's spot on screen (often one brick nearer the camera), the spot the model still needs wins: a gentle pull of about 30 points, only while the build follows the model, never in free build. Bricks may also stand side by side on the floor (the level of the lowest brick) before a later brick bridges them; a brick floating in the air with no connection is still rejected. Drag a placed brick to move it, drag empty space to orbit, pinch or scroll to zoom. Tap a placed brick to pick it: it lightens and a bar above it offers **Turn** (spin about the vertical axis), **Tip** (tip over the floor axis that runs across the screen) and **Box** (put it back when nothing rests on it). Tapping the picked brick again also turns it. Turns snap in the rules at once and ease on screen over about 0.2 s (off with reduced motion). Tap empty space to drop the selection. The model is always visible in a small window at the top left that spins slowly; tap it to open a card over the build where a finger spins the model; close it with the cross, by tapping outside or with Back. Undo and redo sit bottom right. The game opens on the home screen; Play goes into the current level. A new or restarted level starts on the model card in a start variant (level number, name, the spinning model, brick and step counts, three stars to earn) with one big **Let's build!** button. Pause opens a small card over the build with Keep building, Levels, Start over (asks twice), Settings, How to play and Main menu; Back opens it too. Finishing a model shows a card with three stars, the finished model, **Next level** (which opens the next level's start card), Look at it and Levels. Keyboard: R turn, T tilt, H hint, Ctrl/Cmd+Z undo, Shift+Ctrl/Cmd+Z redo. Custom legacy levels that cannot be converted keep the marker/board interaction with Turn, Remove and BUILD!.
5. Complete the models. Whole-model translation and all 24 proper lattice orientations are allowed in spatial levels. Each level's in-progress assembly, the active level, unlocked levels and collected models are persisted locally. Spatial saves use a separate V2 key and the previous validated save as backup; a valid empty primary means an intentional restart. Connected V1 saves can migrate, while incompatible V1 saves remain untouched. Use Levels to replay any unlocked level.

Run license-free core checks with `dotnet run --project Tools/CoreChecks/CoreChecks.csproj --configuration Release`.

Current limitations: procedural hollow brick shells, molded studs and clutch tubes; visual fidelity and mesh audit are not yet verified in Unity; built-in rendering pipeline used for initial bring-up (URP conversion pending); three size-specific banks of synthesized plastic clicks (18 variants, not listening-tested), optional Android system touch haptics, not yet device-validated; IMGUI prototype UI; basic layer-based editor (not a full 3D editor), no monetization, asset packs or store build. Unity compilation, Android touch, audio quality, frame rates and visuals require real editor/device verification. The first ten models are basic fixtures, not final art.

Run **Brickora > Validate brick geometry** in Unity to check footprint bounds, normals and winding for every current shape and rotation. This is separate from the license-free CI; it has not yet been run.

## Add a level
Open **Brickora > Level designer**. Select shape, color, rotation and base layer. Green cells are legal insertions. Build the target from bottom to top, then save. The editor exports a validated versioned text asset under `Assets/Brickora/Resources/BrickoraLevels`; the runtime discovers it on the next launch. Names must be unique and should stay stable after release. Twenty standard brick/plate geometries are available. Editor and game integration still require Unity validation.

## Staged figures (V2 levels)
Large models are free-space levels with named build steps, like pages of an instruction booklet. They live next to board levels in `Assets/Brickora/Resources/BrickoraLevels` and start with the header `BRICKORA-LEVEL-2` (format documented in `Assets/Brickora/Core/SpatialLevelFile.cs`). Limits: up to 1024 parts, 32 steps, any of the 24 orientations. Each step must attach to the steps before it, so following the steps never needs a floating part.

In game: the step path under the header shows finished steps (check), the current step with its progress, and locked steps; finishing a step opens a reward screen with stars and the parts of the next step; Peek shows the model up to the current step (the level start card shows the finished figure); the tray lists the parts the current step needs first. Hint places a ghost of the next brick of the step, or points out the bricks that do not match the model: they blink in a pale glow of their own colour, hop now and then and wear a yellow "!" pin for nine seconds or until the next edit, and the words name them ("The yellow round plate and the white round brick don't match the model"), so a red brick of the model itself never reads as a warning. This costs no hint, and when the last brick goes in while the model still differs, the bricks are pointed out at once. Home counts only bricks that sit where the model has them, so a misplaced brick still counts as to go. Steps complete in any whole-model rotation or position. On level 1, while the hand teaches, Bricko's words sit at the top beside the model window, out of the hand's way from the tray into the scene.

Authoring: draw a voxel sketch in `Tools/LevelForge/Models` (one brick-high slice per `bricks` block, rows are Z, columns are X, one letter per colour, see `Tools/LevelForge/Program.cs`), then run `dotnet run --project Tools/LevelForge -c Release`. The forge tiles every slice with catalog bricks so the courses interlock and every step attaches, and writes the level asset with a stable `.meta`. CI runs it with `--check` so assets cannot drift from their sketches. `Tools/LevelForge/make_sketches.py` regenerates the procedural sketches.

## Look, screens and motion

- **Design system** (`BrickoraGame.Kit.cs`): colours, moulded buttons, sheets, switches. Yellow is only for the main action, coral only for "careful", green only for progress. Headings use Fredoka, text uses Nunito (both OFL).
- **Bricks**: the `Brickora/Toy` shader with studio key, sky, bounce and rim light. Vertex data carries the outline of each brick and the wheel spin; every brick mesh must write both UV sets.
- **Worlds** (`BrickoraGame.World.cs`, `ToyScenery.cs`): 168 levels form fourteen worlds of twelve (`Core/LevelProgress.cs`), each with its own palette, light and scenery, drawn as one mesh behind the model. The newest four have scenery of their own: Underwater Reef (seaweed, coral, shell houses, rising bubbles, fish and jellyfish instead of clouds and planes), Candy Land (ice creams, lollipops, cupcake houses, layer-cake hills, pink clouds), Dino Valley (cycads, horsetails, stone huts and caves, volcanoes, pterosaurs) and Spooky Night (crooked trees, haunted houses, pumpkins, friendly ghosts, bats, stars and a moon). The model stands free on a soft contact shadow.
- **A world is one scene** (`Core/WorldPlan.cs`, `BrickoraGame.Scene.cs`): the twelve figures of a world have their places in a shared scene (a park, a farm, the seaside...). Built figures stand there in colour, the rest as grey outlines; every new figure lands there on the way to the next level (a figure built again goes straight on), and the scene also opens from the result and from the world's card in Levels.
- **Daily figure** (`Core/Specials.cs`, `BrickoraGame.Specials.cs`): one figure a day from the catalog (8 to 60 bricks), the same for everyone on that date, no repeats within a round. It is built as a copy named "Today's ..." with its own save keys, so the level's own progress is untouched. Finishing it gives one bonus star (`Brickora.Daily.v1.Stars`) and counts a streak of days in a row; every seventh day in a row adds three more stars, and the best streak is kept. Home shows the streak ("Make it 3 days", "5-day streak").
- **Daily reminder** (`Core/Specials.cs` DailyReminder, `BrickoraGame.Reminder.cs`): after the first daily figure, Home asks once whether to send a short note in the evening ("Remind me" / "Not now"); Settings has a switch. On Android it uses Unity Mobile Notifications, local only, no server: up to three notes at 18:00 on the next days, none for a day already built, planned again on every launch, pause and quit, and kept across a phone restart. Android 13 and later ask for the notification permission; if the player refuses or has notifications blocked, the switch turns off (blocked: the system's notification settings open).
- **Stars** (`Core/LevelProgress.cs` StarRating): three for a figure built without a hint; one hint leaves two (two hints for a figure of 16 bricks or more), more hints leave one. It never moves the active or unlocked level; a new day drops the old day's unfinished copy.
- **Free build** (`BrickoraGame.Builds.cs`, `BrickoraGame.Specials.cs`): every one of the 54 brick kinds in every colour, 99 of each, nothing to finish. **Stands**: clear stands, three or six bricks tall with one stud on top, hold bricks up in the air for birds, planes and anything that flies; they come in Clear only. **Special colours**: Gold (50 stars), Clear (100) and Glitter (150) open with the stars the player has earned; until then their swatches carry a lock, and a tap says how many stars are still needed. Gold is metallic, Clear is see-through, Glitter sparkles (`BrickoraFinish.cs`, `BrickoraToy.shader`); the first time one opens, the result card says so. **My builds**: Home's Free build button opens a list of the player's builds (up to 20), each with a picture drawn from its save, its name and its brick count: New build (named first, its number offered), open and edit, rename (the pencil), Copy (named "... copy"), Delete (asked first). A name is up to 20 letters, Latin or Cyrillic (Nunito draws both; a Cyrillic name in a heading is set in Nunito, as Fredoka has none); left empty, the build keeps its number "Build N", and a deleted build's number is used again. Each build is a sandbox under its own name ("Free build", "Free build #2", ...), so its save is kept apart; the single free build saved before the list became Build 1 untouched. In a build, the pause menu's Levels button becomes My builds. The free-build extras (1×8 brick and plate, 4×4 and 6×8 plates, 1×4 and 2×4 tiles, 2×4 slope, 1×6 arch) are appended to the shape list, so saves and levels keep their meaning. The colour button in the header opens a palette; the tray shows one colour at a time. The "All bricks" button at the tray's right end opens a sheet with every kind at once, under headings (Bricks, Plates, Tiles, Slopes, Round, Special); a tap takes that brick and closes the sheet, the tray turns to it, the sheet reopens where it was left, and the last brick taken is in hand next time. Saved like any level under the name "Free build". Home returns to the level the player was on.
- **Finished models come to life** (`BrickoraGame.Victory.cs`): to add a performance, write one method that moves the model as a function of time and name the levels in `NamePerformances`.
- **Screens**: `Home`, `Levels`, `Menus` (settings, help, quality levels), `Progress` (result), `Bricko` (the mascot). Reduced motion skips every performance.
- **Redrawn levels** live in `Resources/BrickoraRemakes` and replace the shipped level of the same name, so order, stars and saved progress stay. Sketches: `Tools/LevelForge/Models/R*.txt`.

Sound: files in `Assets/Brickora/Resources/Audio` replace the synthesized sound of the same name (`Snap-0`, `Complete-0`...); anything without a file is still synthesized. All are CC0, no credit needed: the snaps are "Lego Bricks" by zq (https://opengameart.org/content/lego-bricks), `Complete-0` is "Cozy Puzzle Clear" by MintoDog (https://opengameart.org/content/cozy-puzzle-jingle-result). `Music-1` and `Music-2` in the same folder take turns in the background, with their own switch in Settings (`Brickora.Music`). They are "Cozy Puzzle In-Game 2" and "Cozy Puzzle In-Game 1", CC0, no credit needed: https://opengameart.org/content/cozy-puzzle-in-game-2 and https://opengameart.org/content/cozy-puzzle-in-game-1 (downloaded 2026-12-21).

### Ads

Google AdMob on Android (see `docs/ADS.md`), plus a one-time "Remove ads" purchase through Google Play. The rules are in `Core/AdPolicy.cs` and are tested by CoreChecks:

- a rewarded video, only when the player asks: one more star when a hint has cost one, once per result;
- a full-screen ad only on the way to the next level: never in the first world, at most every third finished level and every four minutes, not soon after launch or after a rewarded video, five per session;
- in free build, once the player keeps two builds or more, a full-screen ad may come on the way into a build (opening one or making a new one), at most every 90 seconds and not soon after a rewarded video; these do not count against the five level breaks, but keep the next level break four minutes away;
- no banners.

- "Remove ads" stops the breaks for good; videos for a star stay, as the player asks for them.

### Rating card

Google Play's own rating card (Play In-App Review, `com.google.android.play:review:2.0.2`, bridge in `Monetization/PlayReview.cs`). The rules are in `Core/ReviewPolicy.cs` and are tested by CoreChecks: only on a level newly finished with two stars or more, a moment after the result card appears; first at the 6th finished level, then at the 25th and the 60th, at least 15 levels and 7 days apart, three times at most. No full-screen ad comes on the way on after it. The game asks no question of its own first and never learns the rating. Google decides whether the card shows: it does not for a player who already rated, keeps its own limit, and shows only in a game installed from Play (an internal or closed testing track works; a side-loaded APK shows nothing).

Screenshots of every screen: `powershell -ExecutionPolicy Bypass -File Tools/Build/Capture-Screens.ps1` with `-WorkDirectory` and `-OutputDirectory`. It makes a separate Windows build with its own save data and also checks dragging, hints, stars, ads and frame times.

## Part styles and colours

Free-space (V2) levels can use more than studded bricks and plates: tiles (1×1, 1×2, 2×2, smooth top, nothing attaches on top), slopes (1×2, 2×2, 2×3; studs only on the back row, the face slopes down to the front) and round parts (1×1 brick and plate). There are six extra colours: Tan, Gray, Azure, Lime, Brown and Pink, and three special colours for free build, opened with stars: Gold, Clear and Glitter (`U`, `X` and `S` in sketches). The classic 20 shapes and 8 colours keep their numeric identities, and the V1 board, V1 saves and the board designer accept only those. In a Level Forge sketch, place these parts with `part <Shape> <colour> <x> <z> @<layer> [N|S|E|W]` lines (see `Tools/LevelForge/Program.cs`); `Z56_AlpineChalet` is the example.

Part meshes are built in `Assets/Brickora/Core/BrickMeshes.cs` (engine-free), so the game, the core checks (winding, footprint, studs matching connectors, mesh budget) and the preview renderer use the same geometry. Each brick has one seamless rounded outer shell with an open bottom.

## Previews without Unity

`Tools/BrickPreview` renders the game's own meshes to PNG on the CPU, at the in-game thumbnail angle:

    dotnet run --project Tools/BrickPreview -c Release -- parts previews/parts
    dotnet run --project Tools/BrickPreview -c Release -- palette previews/palette
    dotnet run --project Tools/BrickPreview -c Release -- level "Alpine Chalet" previews/chalet.png 800
    dotnet run --project Tools/BrickPreview -c Release -- levels previews/levels

CI uploads the parts sheet and the Alpine Chalet render as the `brickora-previews` artifact.

Shipped figures: Brick Robot (37 parts, 4 steps), Star Rocket (93, 4), Harbor Lighthouse (143, 4), Garden Cottage (139, 4), Royal Fortress (646, 6), Alpine Chalet (104, 5; slopes, tiles and round parts). Figures over 120 parts use lighter stud meshes; zoom range and camera distance scale with the model.

Core performance (CI machine, diagnostic only): drag preview over the 645-part fortress takes about 0.05 ms per ask, and a whole finger move (the game asks five times: the drag plane, the surface, the magnet, the last pose, the final pick) about 0.13 ms placing and 0.14 ms moving a part (previously 2.7, 13.9 and 3.3 ms: every candidate rebuilt the connections of the whole figure). `SpatialAssembly` keeps, per snapshot and drag, where the other connectors are and which are taken, the figure's pieces and which stand on the floor, and its volumes sorted along X; a candidate only checks its own connectors against that. `DragPreviewChecks` compares this quick check with the full rebuild on about 59,000 poses over every level (placing and moving, prefixes and random subsets that only stand side by side, hand-made corner cases). The drag session also remembers its last eight answers, since one finger move asks for the same pose twice. The guide evaluates a 645-part build in under 1 ms. Device frame rates still need measurement.

## Android development APK
Install Unity 6 with Android Build Support, Android SDK & NDK Tools and OpenJDK via Unity Hub. Switch the active build profile to Android. Choose **Brickora > Build Android development APK**. The script generates the scene, validates all geometry and builds an ARM64 + ARMv7 development APK at `Builds/Android/Brickora-development.apk` (32-bit ARM for tablets such as the Galaxy Tab A 10.1 2019, which run a 32-bit Android; Unity 6.6 no longer builds x86-64). Unity 6.6 itself needs Android 8.0 (API 26) and OpenGL ES 3.1, so those are the floor. The manifest allows free rotation, so Play does not hide the game from devices that cannot stand upright; at run time phones stay upright and devices whose smaller side is 600 dp or more may also turn sideways (`Runtime/BrickoraGame.Orientation.cs`). This uses debug signing and is for device tests, not Play Store distribution.

Size: Android builds strip unused managed code at High, generate size-optimised IL2CPP code, and the release links with the Master configuration. `Assets/Brickora/link.xml` keeps the game assembly and the ad, purchase and notification plugins whole (they find types by name); only engine modules and .NET libraries are trimmed to what is reachable. The capture tour strips at the same level (on Mono), so it runs the same trimmed code. Measured on the development APK: 106 MB before, 80 MB after (ARM64 `libil2cpp.so` 48.6 MB to 27.7 MB). Java code is not minified (R8): the plugins call Java classes by name, and that needs a device and a Play track to verify.

Batch mode: `Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod Brickora.Editor.AndroidBuild.Build -logFile build.log`. Set `BRICKORA_APK_PATH` to override the output location. The command requires an installed, activated Unity editor. No successful Unity build has been verified yet.

Settings include effects volume, mute, optional haptics and reduced motion. These settings persist locally. The UI uses the screen safe area and includes explicit zoom buttons.

## Rendering and performance
The original procedural studio cubemap supplies plastic reflections. Board studs are batched, unchanged bricks are reused between commands, and placement markers are cached until the camera or assembly changes. Both gameplay cameras stop rendering while a full-screen menu is open. The core CI includes a dense 216-brick workload; this does not measure Unity FPS. Runtime changes, appearance and audio still require Unity and physical-device checks.

## Onboarding and inspection
The first launch shows a short tutorial, which can be reopened through Help. Reference layer controls reveal the model from bottom to top. Hint explicitly chooses a reachable next part consistent with the existing partial assembly, including whole-model rotations and translations. If the partial build does not match, it suggests undo/removal rather than altering the model. Completed models can be opened in a full-screen showcase with optional automatic orbit; reduced motion disables automatic orbit.

## Unity verification
Run **Brickora > Verify project** or use `Unity -batchmode -quit -projectPath . -executeMethod Brickora.Editor.ProjectVerification.Verify -logFile verify.log` on an activated Unity editor with graphics support. This verifies scene setup, the plastic shader, generated mesh geometry and solvability of built-in and imported level assets. The APK build also invokes this gate. The gate does not replace Play Mode, screenshot, audio or device testing.

## Spatial integration acceptance (PR #27)

Run **Brickora > Verify project** first. The Unity audit covers camera coordinate projection, depth assistance, quarter turns, view reuse, geometry and save round trips. It does not simulate phone input.

On a development APK, verify these scenarios with a fresh install and one upgrade that preserves data:

- From a new level, the scene contains no insertion board. Drag a tray piece into free space, connect another at a different height, then rotate and tilt a selected part.
- Drag an exposed placed piece; release at a valid connection. Try an invalid connection, release outside the scene, switch focus or begin a two-finger pinch mid-drag; the original piece must return without losing stock.
- Use Orbit view, zoom and Peek. In portrait and landscape, check that the tray, tools and scene do not overlap and remain reachable through the safe area.
- Undo/redo placement, movement and removal. Restart and reopen: the empty state should remain empty.
- Place one or more pieces, close/relaunch the app, and reopen the same level. Confirm exact pose, color, count and the next unlocked/collected level.
- Finish a model; check celebration, collection preview, next level and resumed progress after switching levels.

Record actual device model, Android version, pass/fail, screenshot and logs for failures. These are manual acceptance criteria, not passed results.

## Release gate
- [ ] Unity compilation and Play Mode smoke check
- [ ] Android APK installation and touch usability
- [ ] Premium mesh library and URP lighting/materials
- [ ] Responsive polished UI and per-part removal/selection
- [ ] Curated sound design, short native haptic patterns, accessibility
- [ ] Final levels and device persistence verification
- [ ] Device performance benchmarks
- [ ] Store name clearance and release build

## Windows build runner (optional, manual)
From the repository root run `powershell -ExecutionPolicy Bypass -File Tools/Build/Build-Android.ps1`. Use `-VerifyOnly` to check Unity compilation and project setup without producing an APK. The script locates the pinned Unity Hub editor or accepts `UNITY_EDITOR_PATH`/`-UnityEditor`; Android Build Support, SDK, NDK, OpenJDK and an activated Unity installation are prerequisites. Close any editor using the same project before running. It requires both Unity's successful exit and the expected completion marker in its log; for APK builds it checks the archive manifest and ARM64 IL2CPP library and prints SHA-256. `check_android_artifact.py` requires both the ARM64 and the 32-bit ARMv7 IL2CPP library; 64-bit libraries must be 16 KiB aligned, 32-bit ones (4 KiB-page devices only) are checked as ARM ELF32. Output: `Builds/Android/Brickora-development.apk` and `unity.log`.

After merging, optionally register a **dedicated, trusted** Windows x64 self-hosted GitHub Actions runner with the `brickora-unity` label and an activated Unity editor under the runner account. Run `Unity Android build (manual)` from `main` using workflow_dispatch. Do not run untrusted pull-request code on this machine; no automatic PR build is configured. No Unity credentials are stored in this repository. For a public repository, prefer the local script or an isolated runner rather than exposing a personal machine. This workflow has not yet been executed; an activated editor/runner is still required. A successful build is not device validation.

The license-free .NET suite now also discovers all `.txt` assets under `Assets/Brickora/Resources/BrickoraLevels`, checks unique names/resource filenames, legal authored sequence, hint solvability and save round trips. It does not require Unity.

## Signed Android App Bundle (local release only)

After validating a development APK, use `Tools/Build/Build-Android.ps1 -ReleaseBundle` with the following environment variables supplied securely to the local process:

| Variable | Purpose |
|---|---|
| BRICKORA_KEYSTORE | Absolute path to the upload keystore, stored outside the repository |
| BRICKORA_KEY_ALIAS | Upload key alias |
| BRICKORA_KEYSTORE_PASSWORD | Keystore password |
| BRICKORA_KEY_PASSWORD | Key password |
| BRICKORA_VERSION_NAME | Explicit MAJOR.MINOR.PATCH |
| BRICKORA_VERSION_CODE | Positive, increasing Android version code |

No actual keys or passwords are included. Do not paste credentials into chats, commits, commands saved in shell history, or shared logs. Clear process environment variables after use; keep a secure offline backup of the upload key. The build temporarily applies signing settings and restores them in a finally block. The output is `Builds/Android/Brickora-release.aab`; the script checks expected archive entries and the presence of a signature block (not cryptographic signature validity). Verify the actual signature and expected upload certificate using the JDK jarsigner and validate the bundle with Android bundletool before uploading. Review local logs for sensitive material before sharing. The manual GitHub Actions workflow remains development APK/verification only. Release build, target SDK compliance and Play Console acceptance are not yet tested.

## Device launch smoke and persistence checks
After building the development APK, connect an authorized ARM64 Android test device, run `adb devices`, then `powershell -File Tools/Build/Test-AndroidDevice.ps1 -Serial YOUR_TEST_DEVICE_SERIAL`. It installs or updates the APK without wiping app data, restarts the package, checks that the process survives the observation interval, scans app-process logs, and captures a local screenshot. Inspect the screenshot and log before sharing (they may contain device information). This is a launch smoke only, not a gameplay, crash-free duration, frame-rate or touch test. The script has not yet been executed against a device.

The .NET compatibility gate checks literal V1 save payloads, fixed numeric part identifiers, legacy built-in names/order, four locale settings and named lookup after catalog insertion. PlayerPrefs migration and real update installation remain runtime checks owned by S1 and device QA respectively.

## Optional AdMob developer probe (not a production ad integration)
The game itself now shows AdMob ads; see [ADS.md](ADS.md). The probe below is a separate, older engineering sandbox. `Assets/Brickora/Monetization/AdMobTestProbe.cs` is disabled unless the developer explicitly installs the official Google Mobile Ads Unity plugin, configures its sample/test app ID, and sets `BRICKORA_ADMOB_TEST` for Android development builds. The release bundle entry point rejects this define. Do not add the probe to a production scene. No ad is requested at startup; in an isolated test scene attach one probe and invoke `RequestTestAd()` deliberately, wait for `Current == Ready`, then invoke `TryShowTest(callback)`. If `PrivacyOptionsRequired` is true, expose `ShowPrivacyOptions()` in that test scene. The callback is diagnostic only. Failed consent or network requests leave gameplay unaffected; retry is manual. Test only with Google's sample rewarded unit. No reward economy or live ad units have been selected. Before enabling production ads, confirm target audience, applicable Families requirements, consent/privacy disclosures, ad placement, approved SDK configuration and actual device verification. Keep the first playable release free of mandatory ads.

Official references: https://developers.google.com/admob/unity/quick-start , https://developers.google.com/admob/unity/privacy , https://developers.google.com/admob/unity/rewarded , https://developers.google.com/admob/unity/test-ads . SDK-enabled compilation and device behavior remain unverified.

## Level designer update
Auto landing height shows each legal anchor with its landing layer; turn it off to author a specific layer. Select a brick in the assembly order to remove it if its extraction path is clear. Undo/redo covers geometry edits, clear and import (not the editable name). Existing exported geometry is immutable under its original name; use a new name for a changed construction. The editor remains a grid-based authoring tool, not a 3D scene editor. License-free tests exercise the draft model; the actual Unity editor window still needs a smoke test.

## Unity startup smoke (isolated test process)

Use an activated Unity editor in a disposable checkout and isolated OS test account. Run `powershell -File Tools/Build/Test-UnityPlayMode.ps1 -IsolatedCheckout` with a graphics device available. The script starts a separate batch-mode editor without -quit/-nographics, verifies the project, uses a temporary unique product identity for PlayerPrefs, enters Play Mode with normal reload, observes at least 30 frames and two seconds, checks the game controller, model roots, cameras and audio scene, and fails on logged errors/exceptions/assertions. It exits with a status and a pass marker, with a launcher timeout. Do not use an existing player's profile or production checkout. Discard the checkout if a timeout interrupts cleanup. This is source-level preparation, not a verified Play Mode result until executed. The hosted .NET job also parses the PowerShell scripts; parsing is not execution.

Manual device acceptance after an APK is available (requested by S1/S2):
- Cold start and resume offline; complete Tiny Tower without hints; undo/redo, remove, rotate, reset, invalid placement.
- Complete a level, restart the app, open a collected model preview, return to the active puzzle; compare active puzzle, part inventory and progress before/after.
- Install an update over an earlier APK with the same signing key; check level names, unlocked progress, per-level partial saves and settings after catalog changes.
- Check Android Back on settings, help, library, collection preview, active puzzle and home; check pause/resume and interruptions during placement.
- Check click timing, variant playback, mute/volume, haptics off/on, reduced motion and no stuck effects when changing levels.
- Review all 20 shapes, rotations, transparent preview and shadow/reflection quality on both mid-range and lower-end devices. Measure frame time and memory during dense models; core benchmark is not FPS.
- Check launch smoke log and screenshot; review actual visual/audio quality manually before calling the release ready.

## Android release policy gate (December 2026)

Google Play requires target API 36 for new mobile submissions from August 31, 2026. Native-code submissions must support 16 KiB memory pages. The consolidated project is pinned to Unity 6000.6.8f1 (Unity 6.6). The release guard accepts this reviewed editor baseline and requires the API 36 enum; verify Android SDK platform 36, NDK and JDK installation. Review the guard whenever changing the pinned editor. The earlier Unity 6.0 release policy no longer applies. A newer editor alone does not prove compatibility.

The signed release launcher now requires Python 3, Java and an official bundletool JAR (set BUNDLETOOL_JAR). It checks native ELF64 PT_LOAD alignment, archive structure, bundletool validation, manifest target API >=36 and requested PAGE_ALIGNMENT_16K. Synthetic fixture tests run in hosted CI. The actual signed artifact, cryptographic signature, generated APK zip alignment and 16 KiB device behavior remain mandatory independent release checks; do not upload an artifact if any gate fails. Use Android's zipalign -c -P 16 -v 4 on generated APKs, and check adb shell getconf PAGE_SIZE on the 16 KiB test device. No actual APK/AAB has been produced by this change.

Official references:
- https://support.google.com/googleplay/android-developer/answer/11926878
- https://developer.android.com/guide/practices/page-sizes
- https://docs.unity.com/en-us/engine/6000.6/manual/get-started/install-and-upgrade/getting-started-installing-unity/system-requirements
- https://github.com/google/bundletool/releases

### Signed release identity and ad policy

Before `Build-Android.ps1 -ReleaseBundle`, set `BRICKORA_UPLOAD_CERT_SHA256` to the SHA-256 fingerprint of the expected **upload** certificate (not the Google Play distribution signing certificate). Obtain it independently from the registered upload certificate or the locally approved upload key; never commit a keystore or passwords. Java 11+ is required for the source-mode verifier. The launcher verifies every signed bundle payload entry with the JDK JAR verifier and checks the pinned leaf certificate. It also checks manifest package, requested version, debug/test flags and that exactly one real AdMob app ID is present (Google's sample ID is refused). Complete the audience and privacy review in [ADS.md](ADS.md) before release. These checks are not a general SDK inventory or privacy audit. Synthetic signed, unsigned, altered and wrong-certificate fixtures execute in CI; actual release AAB and Play-generated APK/device checks remain required.

### Launcher branding

Use the S2-approved SVG masters without modifying them. Run `python Branding/export.py` (requires free Inkscape) from the repository root, or place the two approved exports in `Builds/Branding`: opaque 512x512 store icon and transparent 432x432 adaptive foreground. Switch to Android; choose **Brickora > Apply Android launcher branding** or use the Android build launcher, which applies the exports automatically. The editor generates the solid #203C48 background, imports local textures, and sets adaptive background and foreground slots (Unity 6.6 removed Legacy and Round icon APIs); the store PNG is validated separately. Missing exports are allowed for development but block signed release builds. Generated launcher textures are ignored; do not commit local PlayerSettings references to them without also deliberately promoting the corresponding assets. Check circular/squircle adaptive launcher masks and actual icon in the installed APK. This is an unverified Unity editor integration until the menu/build is executed.

### Device launch smoke evidence

Use an authorized, unlocked engineering phone and a development APK. Run `powershell -File Tools/Build/Test-AndroidDevice.ps1 -Serial <device-serial>` (find serial locally with `adb devices`). The launcher preserves existing app data, checks ARM64, observes a stable main PID, confirms the resumed game activity, checks process-scoped fatal logs and records APK SHA-256, Android API, memory page size and run result in a unique local folder. It fails closed if foreground activity cannot be confirmed on the device's Android version. Screenshots are optional with `-CaptureScreenshot`; use only on a test device and review screenshots/logs locally before sharing, as they may contain personal information. This is not gameplay, FPS or comprehensive crash/ANR certification. Hosted CI runs the actual PowerShell script against a fake adb for success and failure cases, not a real device.
