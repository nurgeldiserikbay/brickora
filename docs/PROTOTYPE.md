# Prototype — run and validate

This is an initial Unity source prototype, not a validated release or APK.

1. Open this repository in Unity 6 (the project version file uses 6000.0.23f1; a compatible Unity 6 editor may upgrade it).
2. Wait for scripts to import.
3. Select **Brickora > Create or open prototype**. Press Play.
4. Select a brick from the tray, tap a blue placement marker, then press Place. Drag either scene to orbit both models; scroll or pinch to zoom. Rotate changes the selected rectangular footprint. Undo, redo, remove and restart are available. Tap Remove, select an exposed brick, then Confirm. The tray contains rendered 3D part thumbnails.
5. Complete the thirty models. Whole-model translation and quarter-turn are allowed. Each level's in-progress assembly, the active level, unlocked levels and collected models are persisted locally. Use Collection to revisit any unlocked level.

Run license-free core checks with `dotnet run --project Tools/CoreChecks/CoreChecks.csproj --configuration Release`.

Current limitations: procedural hollow brick shells, molded studs and clutch tubes; visual fidelity and mesh audit are not yet verified in Unity; built-in rendering pipeline used for initial bring-up (URP conversion pending); synthesized placeholder clicks, optional system vibration, no calibrated short haptics; IMGUI prototype UI; basic layer-based editor (not a full 3D editor), no monetization, asset packs or store build. Unity compilation, Android touch, audio quality, frame rates and visuals require real editor/device verification. The first ten models are basic fixtures, not final art.

Run **Brickora > Validate brick geometry** in Unity to check footprint bounds, normals and winding for every current shape and rotation. This is separate from the license-free CI; it has not yet been run.

## Add a level
Open **Brickora > Level designer**. Select shape, color, rotation and base layer. Green cells are legal insertions. Build the target from bottom to top, then save. The editor exports a validated versioned text asset under `Assets/Brickora/Resources/BrickoraLevels`; the runtime discovers it on the next launch. Names must be unique and should stay stable after release. Twenty standard brick/plate geometries are available. Editor and game integration still require Unity validation.

## Release gate
- [ ] Unity compilation and Play Mode smoke check
- [ ] Android APK installation and touch usability
- [ ] Premium mesh library and URP lighting/materials
- [ ] Responsive polished UI and per-part removal/selection
- [ ] Curated sound design, short native haptic patterns, accessibility
- [ ] Final levels and device persistence verification
- [ ] Device performance benchmarks
- [ ] Store name clearance and release build
