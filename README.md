# Detent

Canvas snapping for Grasshopper 1 in Rhino 9: straight wires, aligned edges, even gaps and an optional grid. Moves are always whole canvas units, so aligned layouts stay aligned however often you move them.

Grasshopper 2 has snapping built in (**Layout Alignment**), so Detent is a Grasshopper 1 plugin only. See [Grasshopper 2](#grasshopper-2).

> **Status (2026-12-07):** **snapping works in Grasshopper 1 on Rhino 9.** The plugin builds with no warnings, and the snapping engine and settings have 32 unit tests, all passing. The first Rhino test failed when swapping Grasshopper's drag (see [Assumptions to check](#assumptions-to-check), item 2). After the fix, drags snap, and Detent stands aside while Snapping Gecko is switched on and takes over when it is switched off. The rest of the [checklist](#test-in-rhino) has not been worked through yet.

## Why

[Snapping Gecko](https://www.food4rhino.com/en/app/snappinggecko) adds snapping to the Grasshopper 1 canvas. Its users report that it makes grouped components drift: move a group a few times and the components inside slowly fall out of alignment ([McNeel forum, Apr 2025](https://discourse.mcneel.com/t/snapping-gecko-alternative/203106)). A McNeel admin traced a similar drift in plain Grasshopper to positions being rounded at screen resolution ([forum, Aug 2026](https://discourse.mcneel.com/t/wire-alignment-gradually-drifts-when-moving-components/221274)).

Detent is built around one rule: **every dragged object gets the same move, and that move is a whole number of canvas units.** Whole positions stay whole, and objects that move together keep their exact spacing. There is a unit test showing how rounding each object separately (the .NET default, halves to even) changes a 1-unit gap into 2, while Detent's single rounded move keeps it at 1.

## The name

A **detent** is the spring catch that makes a dial click into fixed positions and lets go when you push past them. A snap radius should feel exactly like that.

Other names considered: **Plumb** (true and aligned, but could be confused with plumbing tools in AEC) and **Jig** (a fixture that holds work in alignment).

## What it does

| | Detent (Grasshopper 1) | Grasshopper 2's Layout Alignment |
|---|---|---|
| Straighten wires to objects that stay put | yes | yes (Straight Wires) |
| Prefer the spot that straightens the most wires | yes | not checked |
| Align left/right edges (objects above and below) | yes | yes |
| Align top/bottom edges (objects beside) | yes | yes |
| Align horizontal centres | yes, off by default | yes (Align Centre) |
| Keep a set gap to neighbours | yes | yes |
| Guide lines while dragging | BA Coral, with gap labels | yes (Draw Feedback) |
| Whole-unit moves (no drift) | yes | no |
| Grid | yes | no |
| Hold a key to snap nothing | Ctrl by default | no |
| Snap Alt-drag copies | yes | yes |
| Settings | Detent menu in the menu bar | Layout Alignment panel |

### Grasshopper 2

Grasshopper 2 ships with its own snapping engine, set in its **Layout Alignment** panel: alignment, gaps, straight wires and feedback. Use that in Grasshopper 2.

Detent 0.1.0 included a small Grasshopper 2 plugin that copied the Detent settings into that panel. It worked, but it added no snapping of its own, and it overwrote whatever you set in Layout Alignment each time Rhino started. It was removed on 2026-12-07. See [Decisions](#decisions).

## How it works

Grasshopper 1 moves objects with `GH_DragInteraction`. That class also handles Alt-drag copying, Esc to cancel, and undo. Detent keeps all of that:

1. `CanvasHook` listens to each canvas's `MouseDown`. The canvas handles the event first, so when Detent's handler runs Grasshopper has already created its drag, and nothing has moved yet.
2. Detent swaps it for `DetentDragInteraction`, a subclass of `GH_DragInteraction` built from the same mouse event.
3. On the first mouse move, before anything moves, `SceneBuilder` records the dragged objects, the objects in view that stay put, and every wire between the two groups.
4. On each move, `SnapEngine` works out the snapped move. Detent then passes Grasshopper's own drag code a mouse event **at the snapped position**. Grasshopper moves, copies and records undo as usual, and only ever sees whole-unit offsets.

Because Grasshopper does the moving, there is no "move, then correct" step and no flicker. If anything goes wrong in Detent's code, that drag falls back to plain Grasshopper and the problem is reported once on the Rhino command line.

**Snapping Gecko.** Snapping Gecko 1.1.1 hooks the canvas the same way: on mouse-down it wraps Grasshopper's drag in its own `SnapWrapper` and feeds it snapped mouse events. With both on, whichever hooks the canvas first wins, and the other either does nothing or snaps the same drag a second time. So while Snapping Gecko's own switch is on, Detent stands aside. It says so once on the Rhino command line and shows **Paused: Snapping Gecko is on** at the top of the Detent menu. Switch Snapping Gecko off in its menu and Detent takes over on the next drag, with no restart. Uninstall Snapping Gecko by removing `%APPDATA%\Grasshopper\Libraries\snappinggecko-111`. More generally, if any plugin wraps Detent's drag, Detent passes that drag straight through rather than snapping it twice.

Detent reads three private fields of `GH_DragInteraction` (`m_att` for the dragged objects, `m_mode` for copy mode, and `_guides` to turn off Grasshopper's own wire snap). Each read is optional. If a future Grasshopper renames a field, Detent falls back to the selection, assumes drag mode, or leaves Grasshopper's own wire snap on.

## Using it

A **Detent** menu appears in the Grasshopper menu bar, before Help:

- **Snapping**: the master switch.
- **Whole-unit moves (no drift)**: works even with snapping off.
- **Straighten wires**, **Align edges**, **Align centres**, **Keep gaps**, **Grid**.
- **Snap distance**, **Wire snap distance** (screen pixels, so they feel the same at any zoom), **Vertical gap**, **Horizontal gap**, **Grid size** (canvas units).
- **Show guides**, and **Hold to suspend** (Ctrl, Shift or nothing): hold the key while dragging to snap nothing.
- **Open settings file**, **Reset to defaults**.

How a snap is chosen, per axis: every candidate within reach is scored by distance. Wires pull twice as hard as edges, and harder again when one move straightens several wires, so two wires at 3 units beat one wire at 2, but one wire at 2 beats two at 6. The grid only applies on an axis where nothing else is within reach.

**Settings file:** `%APPDATA%\Detent\settings.json` (Mac: `~/.config/Detent/settings.json`). Every running Rhino reads it, and edits apply as soon as you save. Keys Detent no longer uses, such as `syncGrasshopper2` from 0.1.0, are ignored. Fields not in the menu:

- `neighbourRange` (default 300): how far, in canvas units, another object can be and still count for alignment.
- `diagnostics` (default false): report what Detent does on the Rhino command line. Turn it on for the first test.

## Build and run

Requirements: .NET SDK 8 or later (10 used here) and Rhino 9.

```powershell
dotnet build Detent.sln
```

```powershell
dotnet test Detent.sln
```

Output: `src\Detent.GH1\bin\Debug\net8.0-windows\Detent.gha` (+ `Detent.Core.dll`).

## Test in Rhino

Run these from the repository folder. **Always rebuild first:**

1. Close Rhino. A running Rhino locks the plugin files, so the build fails.
2. Rebuild:

   ```powershell
   dotnet build Detent.sln
   ```

3. Turn on diagnostics for the first run. Create `%APPDATA%\Detent\settings.json` with `{ "diagnostics": true }`, or set it with **Open settings file** later.
4. Launch Rhino 9 with Detent loaded from the build output (nothing is installed):

   ```powershell
   $env:RHINO_PACKAGE_DIRS = "$PWD\src\Detent.GH1\bin\Debug\"; & "C:\Program Files\Rhino 9\System\Rhino.exe" /netcore /runscript="_Grasshopper"
   ```

   Or in Visual Studio set `Detent.GH1` as the startup project, pick **Rhino 9 - netcore** and press F5.

Checklist:

- [x] Dragging a component prints `mouse down, Grasshopper's drag swapped for Detent's` and `drag started: …` on the Rhino command line. (2026-12-07)
- [x] With Snapping Gecko switched on, Detent stands aside and says so; switched off, Detent takes over. (2026-12-07)
- [ ] If Snapping Gecko is installed and on: the Detent menu starts with **Paused: Snapping Gecko is on**.
- [ ] A **Detent** menu sits before Help in the Grasshopper menu bar.
- [ ] Wires: drag a component whose input comes from a slider. Near level, it clicks into place, the wire goes straight, and a thick coral line shows it.
- [ ] Edges: drag a component below another; left and right edges click into line with a thin coral guide.
- [ ] Gaps: stack two components; the lower one settles 10 units below the upper, with a dashed "10" dimension.
- [ ] Hold Ctrl while dragging: nothing snaps.
- [ ] Alt-drag to copy: the copy snaps too (to the original's edges as well).
- [ ] Esc while dragging cancels, and objects go back. Ctrl+Z after a drag undoes it.
- [ ] No drift: group 3 to 4 aligned components, drag the group around 20 times at different zoom levels, then check that wires are still straight.
- [ ] Menu: switch **Snapping** off; drags are plain Grasshopper again, but still in whole units.

## Assumptions to check

Both were confirmed by reading the installed `Grasshopper.dll` and by the first Rhino test.

1. ~~Grasshopper 1 creates its drag on mouse down.~~ **Confirmed:** `GH_Canvas.MouseDown_DefaultBehaviour` creates `GH_DragInteraction` when you press on a component, parameter or group with something selected. Clicks that a widget or an object handles itself (sliders, panels, buttons) never get a drag, so Detent leaves them alone.
2. ~~`GH_DragInteraction` positions objects from the mouse event it is given.~~ **Confirmed:** it moves everything by the event's canvas position minus the mouse-down point, in both move and copy (Alt) mode, and records undo from the same event.
   - Also confirmed: the `GH_Canvas.ActiveInteraction` setter destroys the interaction it replaces, and a destroyed `GH_DragInteraction` throws if it is destroyed again. The first Rhino test of 0.1.0 hit exactly that (`NullReferenceException` on every drag, and a stuck canvas afterwards). Detent now clears Grasshopper's drag through the setter before building its own, never calls `Destroy` itself, and puts a plain Grasshopper drag back if its own cannot start.

## Project layout

```
Detent/
├─ Detent.sln
├─ Directory.Build.props            # version, company, language settings
├─ src/
│  ├─ Detent.Core/                  # net8.0, no Rhino or Grasshopper references
│  │  ├─ Box.cs                     # Box, WireEnd, Whole (half-up rounding)
│  │  ├─ SnapEngine.cs              # SnapScene, SnapResult, Guide, the solver
│  │  ├─ SnapSettings.cs            # the profile
│  │  ├─ SettingsStore.cs           # JSON load/save (atomic write)
│  │  └─ ProfileWatcher.cs          # reloads the profile when the file changes
│  └─ Detent.GH1/                   # Detent.gha, net8.0-windows + net8.0 (Mac)
│     ├─ DetentInfo.cs, DetentPriority.cs
│     ├─ Snapping/                  # CanvasHook, DetentDragInteraction, SceneBuilder, DragAccess, GuidePainter, OtherSnappers
│     ├─ UI/                        # DetentMenu, Profile, Log
│     └─ Properties/launchSettings.json   # Rhino 9 - netcore debug profile
└─ tests/Detent.Core.Tests/         # xUnit
```

## Decisions

- **Core without Rhino, thin plugin.** All snapping maths lives in `Detent.Core` with unit tests that run without Rhino. `Detent.GH1` only translates between Grasshopper and the core.
- **Feed Grasshopper's drag a snapped mouse, don't replace it.** This keeps Alt-copy, Esc, undo and future fixes from McNeel.
- **Grasshopper 1 only (2026-12-07).** Grasshopper 2's Layout Alignment already does what users need there, and its snapping is first-party and still changing. Notes for anyone revisiting this:
  - A Grasshopper 2 plugin is a `.rhp` that references `Grasshopper2.dll` and has a public `Grasshopper2.Framework.Plugin` class. Grasshopper 2 finds it in Rhino's package folders (including every folder in `RHINO_PACKAGE_DIRS`, which Rhino splits on `;`) or in its own custom-plugin list.
  - Rhino 9 leaves such a `.rhp` to Grasshopper 2 and writes a `.grasshopper-only` note beside it, so one Yak package can carry a `.gha` and a Grasshopper 2 `.rhp` side by side (LunchBox does).
  - Layout Alignment's settings live in `Grasshopper2.UI.Canvas.SnappingSettings.Current`, which is public and settable, and are saved to `%APPDATA%\Grasshopper2\Settings\CanvasSnapping.ghs`. Its out-of-the-box defaults are every rule except centres, gaps 10 and 100, and snap distances 5 and 5.
  - Whole-unit moves or a grid in Grasshopper 2 would need a hook into its drag, which is `sealed`.
- **Rhino 9 netcore only**, as for Metronome.
- **Defaults close to Grasshopper 2's Layout Alignment** (centres off, everything else on), so moving between the two Grasshoppers feels alike.

## Roadmap

| Phase | Scope |
|---|---|
| 1 (now) | Live snapping in Grasshopper 1, Snapping Gecko detection |
| 2 | Work through the Rhino checklist; icon; Yak package |
| 3 | Commands for the selection: straighten all wires, distribute evenly, repair drift in old files |
| 4 | Snap while resizing panels and sliders; snap groups to each other |

## Open questions

- Grid: should it snap the selection's top-left corner (current) or each component's own pivot?
- Should Detent offer a keyboard shortcut for the master switch?
- Default gap sizes (10 vertical, 40 horizontal) are a guess; what spacing does BA use in practice?
