# Detent

Canvas snapping for Grasshopper 1 and Grasshopper 2: straight wires, aligned edges, even gaps and an optional grid. Moves are always whole canvas units, so aligned layouts stay aligned however often you move them.

> **Status (2026-12-07):** scaffolded. Every project builds for Rhino 9 with no warnings. The snapping engine and settings have 32 unit tests, all passing. **Nothing has been tried in Rhino yet**: the Grasshopper 1 drag hook and the Grasshopper 2 settings bridge both rely on behaviour that can only be checked in a running Rhino (see [Assumptions to check](#assumptions-to-check)).

## Why

[Snapping Gecko](https://www.food4rhino.com/en/app/snappinggecko) adds snapping to the Grasshopper 1 canvas. Its users report that it makes grouped components drift: move a group a few times and the components inside slowly fall out of alignment ([McNeel forum, Apr 2025](https://discourse.mcneel.com/t/snapping-gecko-alternative/203106)). A McNeel admin traced a similar drift in plain Grasshopper to positions being rounded at screen resolution ([forum, Aug 2026](https://discourse.mcneel.com/t/wire-alignment-gradually-drifts-when-moving-components/221274)).

Detent is built around one rule: **every dragged object gets the same move, and that move is a whole number of canvas units.** Whole positions stay whole, and objects that move together keep their exact spacing. There is a unit test showing how rounding each object separately (the .NET default, halves to even) changes a 1-unit gap into 2, while Detent's single rounded move keeps it at 1.

## The name

A **detent** is the spring catch that makes a dial click into fixed positions and lets go when you push past them. A snap radius should feel exactly like that.

Other names considered: **Plumb** (true and aligned, but could be confused with plumbing tools in AEC) and **Jig** (a fixture that holds work in alignment).

## What it does

| | Grasshopper 1 | Grasshopper 2 |
|---|---|---|
| Straighten wires to objects that stay put | Detent | GH2's own (AlignWires) |
| Prefer the spot that straightens the most wires | Detent | GH2's own behaviour |
| Align left/right edges (objects above and below) | Detent | GH2's own |
| Align top/bottom edges (objects beside) | Detent | GH2's own |
| Align horizontal centres (off by default) | Detent | GH2's own (AlignMiddles) |
| Keep a set gap to neighbours | Detent | GH2's own, same gap sizes |
| Guide lines while dragging | Detent (BA Coral) | GH2's own feedback |
| Whole-unit moves (no drift) | Detent | not yet |
| Grid | Detent | not yet |
| Hold a key to snap nothing | Detent (Ctrl by default) | not yet |
| Snap Alt-drag copies | Detent | GH2's own |
| Settings | Detent menu in the menu bar | the same profile, applied on load and whenever it changes |

**Grasshopper 2 already has a full snapping engine** (`Grasshopper2.UI.Canvas.SnappingConstraints`), with alignment, gap and wire rules, and a public, settable `SnappingSettings.Current`. Rather than fight it, Detent for Grasshopper 2 sets those rules from the shared Detent profile. Tune snapping once, in either Grasshopper, and both behave the same.

## How it works

### Grasshopper 1

Grasshopper 1 moves objects with `GH_DragInteraction`. That class also handles Alt-drag copying, Esc to cancel, and undo. Detent keeps all of that:

1. `CanvasHook` listens to each canvas's `MouseDown`. The canvas handles the event first, so when Detent's handler runs Grasshopper has already created its drag, and nothing has moved yet.
2. Detent swaps it for `DetentDragInteraction`, a subclass of `GH_DragInteraction` built from the same mouse event.
3. On the first mouse move, before anything moves, `SceneBuilder` records the dragged objects, the objects in view that stay put, and every wire between the two groups.
4. On each move, `SnapEngine` works out the snapped move. Detent then passes Grasshopper's own drag code a mouse event **at the snapped position**. Grasshopper moves, copies and records undo as usual, and only ever sees whole-unit offsets.

Because Grasshopper does the moving, there is no "move, then correct" step and no flicker. If anything goes wrong in Detent's code, that drag falls back to plain Grasshopper and the problem is reported once on the Rhino command line.

Detent reads three private fields of `GH_DragInteraction` (`m_att` for the dragged objects, `m_mode` for copy mode, and `_guides` to turn off Grasshopper's own wire snap). Each read is optional. If a future Grasshopper renames a field, Detent falls back to the selection, assumes drag mode, or leaves Grasshopper's own wire snap on.

### Grasshopper 2

`DetentPlugin` (a `Grasshopper2.Framework.Plugin`) runs at load and replaces `SnappingSettings.Current` with one built from the profile:

| Detent | Grasshopper 2 |
|---|---|
| Snapping off | no rules |
| Align edges | AlignLeftEdges, AlignRightEdges, AlignTopEdges, AlignBottomEdges |
| Align centres | AlignMiddles |
| Keep gaps | SpaceVerticalGaps, SpaceHorizontalGaps, vertical and horizontal gap sizes |
| Straighten wires | AlignWires |
| Snap distance | EdgeRadius |
| Wire snap distance | WireRadius |
| Show guides | Feedback |

Rules are mapped by name, so renumbering in a later Grasshopper 2 does not break them. The feedback colour stays as Grasshopper 2 has it. A file watcher reapplies the profile whenever it changes, including when you change it from Grasshopper 1's Detent menu in the same Rhino session. Turn off **Apply to Grasshopper 2** to leave Grasshopper 2's own settings alone.

## Using it

**Grasshopper 1:** a **Detent** menu appears in the menu bar, before Help:

- **Snapping**: the master switch.
- **Whole-unit moves (no drift)**: works even with snapping off.
- **Straighten wires**, **Align edges**, **Align centres**, **Keep gaps**, **Grid**.
- **Snap distance**, **Wire snap distance** (screen pixels, so they feel the same at any zoom), **Vertical gap**, **Horizontal gap**, **Grid size** (canvas units).
- **Show guides**, and **Hold to suspend** (Ctrl, Shift or nothing): hold the key while dragging to snap nothing.
- **Apply to Grasshopper 2**, **Open settings file**, **Reset to defaults**.

How a snap is chosen, per axis: every candidate within reach is scored by distance. Wires pull twice as hard as edges, and harder again when one move straightens several wires, so two wires at 3 units beat one wire at 2, but one wire at 2 beats two at 6. The grid only applies on an axis where nothing else is within reach.

**Settings file:** `%APPDATA%\Detent\settings.json` (Mac: `~/.config/Detent/settings.json`). Both Grasshoppers read it, and edits apply as soon as you save. Fields not in the menu:

- `neighbourRange` (default 300): how far, in canvas units, another object can be and still count for alignment.
- `diagnostics` (default false): report what Detent does on the Rhino command line. Turn it on for the first test.

## Build and run

Requirements: .NET SDK 8 or later (10 used here) and Rhino 9. The Grasshopper 2 project builds against the Grasshopper 2 that ships with Rhino 9 (`C:\Program Files\Rhino 9\Plug-ins\Grasshopper2\net8.0`), because there is no NuGet package. Pass `-p:RhinoDir=<folder>` for a different install.

```powershell
dotnet build Detent.sln
```

```powershell
dotnet test Detent.sln
```

Outputs:

- `src\Detent.GH1\bin\Debug\net8.0-windows\Detent.gha` (+ `Detent.Core.dll`)
- `src\Detent.GH2\bin\Debug\net8.0\Detent.GH2.rhp` (one self-contained file)

## Test in Rhino

Run these from the repository folder. **Always rebuild first:**

1. Close Rhino. A running Rhino locks the plugin files, so the build fails.
2. Rebuild:

   ```powershell
   dotnet build Detent.sln
   ```

3. Turn on diagnostics for the first run. Create `%APPDATA%\Detent\settings.json` with `{ "diagnostics": true }`, or set it with **Open settings file** later.

### Grasshopper 1

Launch Rhino 9 with Detent loaded from the build output (nothing is installed):

```powershell
$env:RHINO_PACKAGE_DIRS = "$PWD\src\Detent.GH1\bin\Debug\"; & "C:\Program Files\Rhino 9\System\Rhino.exe" /netcore /runscript="_Grasshopper"
```

Or in Visual Studio set `Detent.GH1` as the startup project, pick **Rhino 9 - netcore** and press F5.

Checklist:

- [ ] A **Detent** menu sits before Help in the Grasshopper menu bar.
- [ ] Dragging a component prints `mouse down, Grasshopper's drag swapped for Detent's` and `drag started: …` on the Rhino command line. If it prints `(not swapped)` instead, the drag hook needs a different approach; send me the line.
- [ ] Wires: drag a component whose input comes from a slider. Near level, it clicks into place, the wire goes straight, and a thick coral line shows it.
- [ ] Edges: drag a component below another; left and right edges click into line with a thin coral guide.
- [ ] Gaps: stack two components; the lower one settles 10 units below the upper, with a dashed "10" dimension.
- [ ] Hold Ctrl while dragging: nothing snaps.
- [ ] Alt-drag to copy: the copy snaps too (to the original's edges as well).
- [ ] Esc while dragging cancels, and objects go back. Ctrl+Z after a drag undoes it.
- [ ] No drift: group 3 to 4 aligned components, drag the group around 20 times at different zoom levels, then check that wires are still straight.
- [ ] Menu: switch **Snapping** off; drags are plain Grasshopper again, but still in whole units.

### Grasshopper 2

- [ ] In Grasshopper 2's plugin store, install `src\Detent.GH2\bin\Debug\net8.0\Detent.GH2.rhp` as a custom plugin (Grasshopper 2's term for a locally built plugin; the exact button label is unverified), then restart Rhino.
- [ ] With diagnostics on, loading Grasshopper 2 prints `Detent: Grasshopper 2 snapping set to …`.
- [ ] Grasshopper 2's own snapping settings show Detent's values (for example, gaps 10 and 40).
- [ ] With both Grasshoppers open, change **Vertical gap** in Grasshopper 1's Detent menu; Grasshopper 2's snapping follows without a restart.

## Assumptions to check

These could not be verified without running Rhino; the checklist above covers each one.

1. **Grasshopper 1 creates its drag on mouse down**, before any movement, and handles `MouseDown` before plugins do. If it creates the drag later, Detent never swaps it: snapping silently does not happen, but nothing breaks.
2. **`GH_DragInteraction` positions objects from the mouse event it is given.** Detent's whole approach rests on this.
3. **Grasshopper 2 loads a plugin with no components** and calls `Plugin.OnLoaded`.
4. **Grasshopper 2's `EdgeRadius` and `WireRadius` are screen pixels**, like Detent's distances. If they are canvas units, snapping in Grasshopper 2 will feel stronger or weaker with zoom.
5. **Loading the Grasshopper 2 `.rhp` from a Yak package.** Rhino tries to load any `.rhp` in a package as a Rhino plugin, and this one has no Rhino plugin class. For now the Yak package (Release build) contains only the Grasshopper 1 plugin.

## Project layout

```
Detent/
├─ Detent.sln
├─ Directory.Build.props            # version, company, language settings
├─ src/
│  ├─ Detent.Core/                  # net8.0, no Rhino or Grasshopper references
│  │  ├─ Box.cs                     # Box, WireEnd, Whole (half-up rounding)
│  │  ├─ SnapEngine.cs              # SnapScene, SnapResult, Guide, the solver
│  │  ├─ SnapSettings.cs            # the profile, plus its Grasshopper 2 rule names
│  │  ├─ SettingsStore.cs           # JSON load/save (atomic write)
│  │  └─ ProfileWatcher.cs          # file watcher shared by both plugins
│  ├─ Detent.GH1/                   # Detent.gha, net8.0-windows + net8.0 (Mac)
│  │  ├─ DetentInfo.cs, DetentPriority.cs
│  │  ├─ Snapping/                  # CanvasHook, DetentDragInteraction, SceneBuilder, DragAccess, GuidePainter
│  │  ├─ UI/                        # DetentMenu, Profile, Log
│  │  └─ Properties/launchSettings.json   # Rhino 9 - netcore debug profile
│  └─ Detent.GH2/                   # Detent.GH2.rhp, net8.0; compiles Detent.Core in
│     ├─ DetentPlugin.cs
│     └─ NativeSnapping.cs
└─ tests/Detent.Core.Tests/         # xUnit
```

## Decisions

- **Shared core, thin adapters.** All snapping maths lives in `Detent.Core` with unit tests. The Grasshopper projects only translate between Grasshopper and the core.
- **Grasshopper 1: feed Grasshopper's drag a snapped mouse, don't replace it.** This keeps Alt-copy, Esc, undo and future fixes from McNeel.
- **Grasshopper 2: configure the native engine, don't replace it.** Grasshopper 2's snapping is first-party and still changing; a second engine on top would fight it.
- **Separate assembly names** (`Detent.gha`, `Detent.GH2.rhp`), because Rhino 9 can run both Grasshoppers in one process and .NET loads only one assembly per name. The Grasshopper 2 plugin compiles the core in, so it can never pick up a mismatched `Detent.Core.dll`.
- **Rhino 9 netcore only**, as for Metronome.
- **Defaults follow Grasshopper 2 where it has an opinion**: centres off, everything else on.

## Roadmap

| Phase | Scope |
|---|---|
| 1 (now) | Live snapping in Grasshopper 1, Grasshopper 2 settings bridge, shared profile |
| 2 | Fix what the first Rhino test finds; icon; Yak package for Grasshopper 2 |
| 3 | Grasshopper 2 extras: grid and whole-unit moves (needs a hook into its drag, which is `sealed`) |
| 4 | Commands for the selection: straighten all wires, distribute evenly, repair drift in old files |
| 5 | Snap while resizing panels and sliders; snap groups to each other |

## Open questions

- Grid: should it snap the selection's top-left corner (current) or each component's own pivot?
- Should Detent offer a keyboard shortcut for the master switch?
- Default gap sizes (10 vertical, 40 horizontal) are a guess; what spacing does BA use in practice?
