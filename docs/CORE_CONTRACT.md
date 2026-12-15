# Assembly core — v1 contract

The core is independent of Unity. The fixed first-release scope is a 6×6 stud board, 18 plate-height units, upright rectangular bricks and plates, 20 shape identities and eight colours. Bricks use half-turn symmetric rectangular footprints; square shapes have a single canonical orientation. This is not a general articulated or side-stud CAD/physics engine.

## Guarantees
- Integer-grid placement; bounds, valid part identity, stock count, upward insertion clearance and at least one supporting stud (or board) are enforced.
- Every horizontal footprint has at most one legal landing height. Candidates preserve deterministic height/Z/X order. Indexed column tops and inventory counts are rebuilt after removal or history restore.
- Only exposed parts can be removed; blocked overhangs prevent extraction. Rejected operations do not change model, stock or history.
- Undo/redo retains the most recent 256 successful commands; new commands clear redo. Reset is undoable. Successful restore replaces the model atomically and clears transient history.
- Exact colour, shape and relative geometry are required; order of construction, horizontal translation and quarter-turn rotation are irrelevant. Reflections and different colour distributions are not generally equivalent.
- Saves and level assets use existing versioned text formats; malformed/unsupported data is rejected. Saved order must represent legal insertion order.
- Explicit hints select a reachable next brick for compatible partial models, including rotations and translations. No automatic correction.
- Public runtime API remains compatible; no changes to Unity gameplay, graphics, UI, audio or level data in this core hardening pass.

## Regression gate
Run `dotnet run --project Tools/CoreChecks/CoreChecks.csproj --configuration Release`.
The existing suite covers 30 built-in levels, 20 shape dimensions, saves, level files, hint paths, and a 216-brick fixture. The additional differential suite compares indexed candidates and removal against a separate scan oracle over 3,000 seeded commands, verifies history limits, extreme coordinates, invalid identities, and every in-bounds rotation and translation of all built-in models with alternate legal assembly orders. Unity integration, device performance, actual geometry clearance and visual fidelity are separate release gates.

Future mechanics (side-facing or inverted studs, hinges, wheels, arbitrary rotations, larger board or free building) require an explicit expanded core contract and are not claimed as implemented.
