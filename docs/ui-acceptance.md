# Mobile UI acceptance

Scope: S1 gameplay and UI. Run against the exact main commit under test. Hosted core CI is not a Unity or Android UI test.

## Setup

- Record commit SHA, Unity version, device, OS, screen resolution and graphics configuration.
- Use Unity 6000.6.8f1. Open the prototype using the Brickora editor menu.
- Test fresh progress with a disposable checkout and isolated OS test account; do not clear personal saves.
- Optional existing startup check: `powershell -ExecutionPolicy Bypass -File Tools/Build/Test-UnityPlayMode.ps1 -IsolatedCheckout`. Inspect `Builds/Android/unity-startup-smoke.log`.
- Check the Console and Player log for compilation errors, runtime exceptions and any "Brickora retained ... unavailable" warnings. A legacy fallback is a failed retained UI acceptance case, even if the game remains usable.

## Required manual cases

| ID | Action | Expected |
| --- | --- | --- |
| UI-01 | Open home at 9:16 and 9:20 | Readable title, actual model thumbnail, all navigation visible |
| UI-02 | Open Levels; scroll to bottom | 50 cards, no clipped text or unwanted horizontal scrolling; locked levels cannot open |
| UI-03 | Start first fresh level | Finished model appears before empty board |
| UI-04 | Rotate and pinch model; change layers | Correct view, no inadvertent navigation |
| UI-05 | Start building; select part and connection | Preview appears; only explicit Connect commits |
| UI-06 | Drag scene; pinch; release over toolbar | No accidental placement or removal |
| UI-07 | Rotate, connect, undo, redo, remove | Inventory and progress remain consistent |
| UI-08 | Peek repeatedly and return | Assembly and previous build camera unchanged |
| UI-09 | Hint, cancel preview, restart confirmation | No unintended reset; confirmed restart returns to introduction |
| UI-10 | Open settings during assembly | Sound, volume, haptics and reduced motion work; return preserves build |
| UI-11 | Background and resume mid-gesture | No stuck pointer; saved state intact |
| UI-12 | Android Back from each screen | Appropriate previous screen; no unintended data loss |
| UI-13 | Complete a level | Collection grows once, next level unlocks, completion feedback occurs |
| UI-14 | Inspect completed model; return | Orbit, zoom and reset work; original camera restored |
| UI-15 | Open collected model, return to collection | Active puzzle and progress unchanged |
| UI-16 | Restart application | Active level, progress and settings restored |
| UI-17 | Reduced motion enabled | No decorative orbit, press scale or completion animation |
| UI-18 | Editor landscape and portrait safe areas | Controls remain within bounds; scene usable |

## Evidence

Capture actual screenshots of home, gallery, intro, build with preview, completion and collection. Use lossless PNG without editor chrome for store candidates. Record an actual phone screen recording for gestures and feedback; review readable controls, brick contrast and frame pacing. Log device performance separately rather than assuming a frame rate from the target setting.

For each case record PASS / FAIL / NOT RUN, commit, device, evidence path and defect details. Do not publish or claim visual acceptance until required cases pass on a real Android device and screenshots are reviewed. Privacy link requires an approved public URL from the owner.
