# S2 visual and feedback integration

Scope: first-release built-in renderer. URP migration is not a release prerequisite and requires S3 approval.

## Ownership and lifecycle

- S1 owns the gameplay controller, audio source, settings, timing and scene integration.
- Create one FeedbackClips instance per game. Warmup during loading; use Play at actual successful contact, not at preview. Keep existing sound/volume preferences. Stop the owning AudioSource before Dispose. Do not run the old sound bank alongside this bank.
- Cache BrickoraFinish.Plastic(Ink), Board() and Stud() once per existing material slot. Destroy owned materials at teardown. Keep transparent previews separate.
- For optional contact and completion effects, call ContactPulse.CreateMaterial() once. If null, skip both effects; gameplay must still work. Otherwise share this owned material across ContactPulse and CompletionHalo, initialize on a unit-scale root with the build camera layer, trigger using world-space center and footprint radius, and cancel on level changes, resets and undo. Destroy the material on teardown. Both effects respect reduced motion.
- Optional HapticFeedback calls must honor the player's setting. The platform may suppress unsupported effects.

## Acceptance gates (not yet verified in Unity)

1. Compile all scripts and shaders in the pinned Unity editor; run the existing geometry validator.
2. Exercise all part types and rotations; inspect upper and underside surfaces, highlights, joins and silhouette.
3. Compare reference/build colors, contact effect depth and transparency. Confirm no pink materials and no effects on rejected placements or stale levels.
4. Listen on headphones and a phone speaker. Check all part sizes, volume zero, mute, rapid commands and delayed completion. Check haptics on supported devices.
5. Check reduced motion, repeated level changes and resource teardown.
6. Profile on a low-end and mid-range Android device; record device, resolution, scene, frame time and memory. Do not infer FPS from core CI.
7. Export branding SVG masters to raster and review at small launcher sizes. S3 owns launcher assignment and store build.

The contact shader targets the built-in pipeline only. In URP, use an approved transparent unlit material or skip effects. No package or project settings changes are required for this PR.
