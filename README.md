# Brickora

Working store title: **Brickora: 3D Brick Builder** (subject to trademark and store-name clearance).

A premium, relaxing 3D construction puzzle where players reproduce a reference model using interlocking toy bricks. The challenge is choosing parts, connections and assembly order, not manipulating imprecise controls.

## Product requirements
- English only: menus, tutorials, level names, hints, accessibility labels, settings and store copy. No language selector for v1. Use centralized English strings.
- Mobile-first Android; iOS and Web are secondary targets subject to device testing.
- Offline core gameplay, no mandatory account or backend.
- Interactive reference and build views with synchronized orbit, zoom, optional layer inspection and independent camera controls.
- Select a part, select a compatible connection, preview and snap. Rotation, detach, undo/redo and recovery must be effortless.
- Show physically legal placements, not the solution unless hints are requested. Accept equivalent assemblies and valid alternative assembly orders.
- Premium original brick meshes: beveled edges, detailed studs and underside sockets, realistic plastic materials, consistent dimensions, soft lighting and contact shadows.
- Synchronized plastic clicks, subtle haptics and non-blocking microanimations; independent volume and feedback controls, optional ASMR mode.
- Progressive levels, completed-model collection, optional animated celebrations; no mandatory timer or lives.
- Original branding and licensed or original assets; no implied LEGO affiliation.

## Technical direction
Unity 6 LTS, C#, URP, Blender and Addressables. Keep deterministic assembly rules independent of Unity APIs. Use discrete positions and typed connectors, collision and connectivity checks, command-based undo/redo, versioned data-driven levels and catalog entries. Build an editor and validator for new puzzles. Download optional asset packs on demand; preserve offline access after download.

## Initial milestone
Prototype 20 brick types and 3–5 puzzles with premium visuals, usable snapping, reference inspection, audio and haptics. Test on real Android devices before expanding to 30 levels. Benchmark 100/500/1000-part scenes; target 30 FPS on low-end supported devices and 60 FPS on mid-range devices. Targets are not verified performance claims.

## Repository
Single repository for Unity project, source assets, tools, documentation and CI. Proposed package ID: com.thelightcome.brickora.

## Status
Initial Unity source prototype and engine checks are committed. Thirty starter puzzles, discrete assembly rules, synchronized cameras, twenty procedural brick/plate geometries, placeholder audio, undo/redo, validated per-level saves and local collection/unlocks, and a layer-based level designer with validated asset import/export are implemented in source. Unity compilation and device validation have not yet been performed. Staged free-space figures (up to 1024 parts, built step by step with a guided hint) and the Level Forge sketch-to-level tool are described in [staged figures](docs/PROTOTYPE.md#staged-figures-v2-levels). See [prototype setup and limitations](docs/PROTOTYPE.md).
