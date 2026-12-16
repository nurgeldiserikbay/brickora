# Prototype — run and validate

This is an initial Unity source prototype, not a validated release or APK.

1. Open this repository in Unity 6 (the project version file uses 6000.0.23f1; a compatible Unity 6 editor may upgrade it).
2. Wait for scripts to import.
3. Select **Brickora > Create or open prototype**. Press Play.
4. Select a brick from the tray, tap a blue placement marker, then press Place. Drag either scene to orbit both models; scroll or pinch to zoom. Rotate changes the selected rectangular footprint. Undo, redo, remove and restart are available. Tap Remove, select an exposed brick, then Confirm. The tray contains rendered 3D part thumbnails.
5. Complete the thirty models. Whole-model translation and quarter-turn are allowed. Each level's in-progress assembly, the active level, unlocked levels and collected models are persisted locally. Use Collection to revisit any unlocked level.

Run license-free core checks with `dotnet run --project Tools/CoreChecks/CoreChecks.csproj --configuration Release`.

Current limitations: procedural hollow brick shells, molded studs and clutch tubes; visual fidelity and mesh audit are not yet verified in Unity; built-in rendering pipeline used for initial bring-up (URP conversion pending); three size-specific banks of synthesized plastic clicks (18 variants, not listening-tested), optional Android system touch haptics, not yet device-validated; IMGUI prototype UI; basic layer-based editor (not a full 3D editor), no monetization, asset packs or store build. Unity compilation, Android touch, audio quality, frame rates and visuals require real editor/device verification. The first ten models are basic fixtures, not final art.

Run **Brickora > Validate brick geometry** in Unity to check footprint bounds, normals and winding for every current shape and rotation. This is separate from the license-free CI; it has not yet been run.

## Add a level
Open **Brickora > Level designer**. Select shape, color, rotation and base layer. Green cells are legal insertions. Build the target from bottom to top, then save. The editor exports a validated versioned text asset under `Assets/Brickora/Resources/BrickoraLevels`; the runtime discovers it on the next launch. Names must be unique and should stay stable after release. Twenty standard brick/plate geometries are available. Editor and game integration still require Unity validation.

## Android development APK
Install Unity 6 with Android Build Support, Android SDK & NDK Tools and OpenJDK via Unity Hub. Switch the active build profile to Android. Choose **Brickora > Build Android development APK**. The script generates the scene, validates all geometry and builds an ARM64 development APK at `Builds/Android/Brickora-development.apk`. This uses debug signing and is for device tests, not Play Store distribution.

Batch mode: `Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod Brickora.Editor.AndroidBuild.Build -logFile build.log`. Set `BRICKORA_APK_PATH` to override the output location. The command requires an installed, activated Unity editor. No successful Unity build has been verified yet.

Settings include effects volume, mute, optional haptics and reduced motion. These settings persist locally. The UI uses the screen safe area and includes explicit zoom buttons.

## Rendering and performance
The original procedural studio cubemap supplies plastic reflections. Board studs are batched, unchanged bricks are reused between commands, and placement markers are cached until the camera or assembly changes. Both gameplay cameras stop rendering while a full-screen menu is open. The core CI includes a dense 216-brick workload; this does not measure Unity FPS. Runtime changes, appearance and audio still require Unity and physical-device checks.

## Onboarding and inspection
The first launch shows a short tutorial, which can be reopened through Help. Reference layer controls reveal the model from bottom to top. Hint explicitly chooses a reachable next part consistent with the existing partial assembly, including whole-model rotations and translations. If the partial build does not match, it suggests undo/removal rather than altering the model. Completed models can be opened in a full-screen showcase with optional automatic orbit; reduced motion disables automatic orbit.

## Unity verification
Run **Brickora > Verify project** or use `Unity -batchmode -quit -projectPath . -executeMethod Brickora.Editor.ProjectVerification.Verify -logFile verify.log` on an activated Unity editor with graphics support. This verifies scene setup, the plastic shader, generated mesh geometry and solvability of built-in and imported level assets. The APK build also invokes this gate. The gate does not replace Play Mode, screenshot, audio or device testing.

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
From the repository root run `powershell -ExecutionPolicy Bypass -File Tools/Build/Build-Android.ps1`. Use `-VerifyOnly` to check Unity compilation and project setup without producing an APK. The script locates the pinned Unity Hub editor or accepts `UNITY_EDITOR_PATH`/`-UnityEditor`; Android Build Support, SDK, NDK, OpenJDK and an activated Unity installation are prerequisites. Close any editor using the same project before running. It requires both Unity's successful exit and the expected completion marker in its log; for APK builds it checks the archive manifest and ARM64 IL2CPP library and prints SHA-256. Output: `Builds/Android/Brickora-development.apk` and `unity.log`.

After merging, optionally register a **dedicated, trusted** Windows x64 self-hosted GitHub Actions runner with the `brickora-unity` label and an activated Unity editor under the runner account. Run `Unity Android build (manual)` from `main` using workflow_dispatch. Do not run untrusted pull-request code on this machine; no automatic PR build is configured. No Unity credentials are stored in this repository. For a public repository, prefer the local script or an isolated runner rather than exposing a personal machine. This workflow has not yet been executed; an activated editor/runner is still required. A successful build is not device validation.

The license-free .NET suite now also discovers all `.txt` assets under `Assets/Brickora/Resources/BrickoraLevels`, checks unique names/resource filenames, legal authored sequence, hint solvability and save round trips. It does not require Unity.
