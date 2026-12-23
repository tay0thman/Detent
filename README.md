# Detent

Canvas snapping for Grasshopper 1 in Rhino 8 and Rhino 9 (Windows, running on .NET): straight wires, aligned edges, even gaps and an optional grid. Moves are always whole canvas units, so aligned layouts stay aligned however often you move them.

Install it from Rhino's Package Manager (search for **Detent**), or with `_PackageManager` on the command line.

Grasshopper 2 has snapping built in (**Layout Alignment**), so Detent is a Grasshopper 1 plugin only. See [Grasshopper 2](#grasshopper-2).

> **Status (2026-12-23): version 1.0.2**, for Rhino 8 and Rhino 9 on Windows (.NET only, not .NET Framework). 1.0.2 lines up with everything in view instead of only objects within 300 units ([Decisions](#decisions)); 1.0.1 made Shift-drags snap along the one axis Grasshopper keeps ([item 4](#assumptions-to-check)); 1.0.0 was the first release. Snapping works in Grasshopper 1 on Rhino 9; Rhino 8's Grasshopper has the same drag code (checked in Rhino 8.35's `Grasshopper.dll`) and the Rhino 8 build compiles against Rhino 8.0's Grasshopper, but it has not been tried in Rhino 8. Builds have no warnings, and 57 unit tests pass, including ones that replay Grasshopper's drag arithmetic to show groups do not drift ([item 3](#assumptions-to-check)). The rest of the [checklist](#test-in-rhino) has not been worked through yet.

## Why

[Snapping Gecko](https://www.food4rhino.com/en/app/snappinggecko) adds snapping to the Grasshopper 1 canvas. Its users report that it makes grouped components drift: move a group a few times and the components inside slowly fall out of alignment ([McNeel forum, Apr 2025](https://discourse.mcneel.com/t/snapping-gecko-alternative/203106)). A McNeel admin traced a similar drift in plain Grasshopper to positions being rounded at screen resolution ([forum, Aug 2026](https://discourse.mcneel.com/t/wire-alignment-gradually-drifts-when-moving-components/221274)).

Detent is built around one rule: **every dragged object gets the same move, and that move is a whole number of canvas units.** Whole positions stay whole, and objects that move together keep their exact spacing.

Where the drift comes from (read from the installed `Grasshopper.dll`, see [item 3](#assumptions-to-check)): Grasshopper turns mouse pixels into canvas units by dividing by the zoom, works out the move in 32-bit floats, adds it to each object's position, and then rounds each position **down** to a whole unit. At most zoom levels the move is a fraction, and float error can leave it a hair under a whole number for some objects and not others, so one object moves a unit less than its neighbours. Zoom levels of exactly 0.5, 1 and 2 never drift; in a simulation of Grasshopper's arithmetic, 1.5% of drags at zoom 0.75 split a group by a unit. Each split is permanent, so they add up.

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
- **Align with**: how far away another object can be and still be lined up with. **Everything in view** by default, or objects within 300, 600, 1000 or 2000 canvas units.
- **Snap distance**, **Wire snap distance**: how close to lining up a drag must be before it snaps (screen pixels, so they feel the same at any zoom).
- **Vertical gap**, **Horizontal gap**, **Grid size** (canvas units).
- **Show guides**, and **Hold to suspend** (Ctrl, Shift or nothing): hold the key while dragging to snap nothing.
- **Open settings file**, **Reset to defaults**.

How a snap is chosen, per axis: every candidate within reach is scored by distance. Wires pull twice as hard as edges, and harder again when one move straightens several wires, so two wires at 3 units beat one wire at 2, but one wire at 2 beats two at 6. The grid only applies on an axis where nothing else is within reach. Objects up to 300 units away count the same; beyond that, an object counts for less the further away it is, so one close by wins over a distant one that is about as close to lining up.

Each axis snaps on its own, so one drag can line up a left edge with the component above and straighten a wire at the same time.

**Shift-drag** is Grasshopper's own one-axis drag: it keeps the larger of the sideways and up-down moves and drops the other. Detent locks the same axis first and snaps only along it, so it never shows a guide for a snap that Grasshopper would drop. With **Hold to suspend** set to Shift, a Shift-drag snaps nothing but still keeps to one axis.

**Settings file:** `%APPDATA%\Detent\settings.json`, shared by Rhino 8 and Rhino 9. Every running Rhino reads it, and edits apply as soon as you save. Keys Detent no longer uses, such as `syncGrasshopper2` from 0.1.0, are ignored. Fields not in the menu:

- `diagnostics` (default false): report what Detent does on the Rhino command line. Turn it on for the first test.

## Build and run

Requirements: Windows, .NET SDK 8 or later (10 used here), and Rhino 8 and/or Rhino 9 for testing. The build fetches Grasshopper for both Rhinos from NuGet; nothing is read from the Rhino installs.

```powershell
dotnet build Detent.sln
```

```powershell
dotnet test Detent.sln
```

One build per Rhino, each compiled against that Rhino's first Grasshopper, so it loads in every later service release:

| Rhino | Folder | Built against |
|---|---|---|
| Rhino 8 (runs on .NET 7 or .NET 8) | `src\Detent.GH1\bin\Debug\net7.0-windows\` | Grasshopper 8.0.23304.9001 |
| Rhino 9 | `src\Detent.GH1\bin\Debug\net8.0-windows\` | Grasshopper 9.0.26300.9401 |

Each folder holds `Detent.gha` and `Detent.Core.dll`. `Detent.Core` targets .NET 7, so both Rhinos can load it.

### Yak packages

A Release build also makes one Yak package per Rhino in `src\Detent.GH1\bin\Release\`:

```powershell
dotnet build src\Detent.GH1\Detent.GH1.csproj -c Release
```

- `detent-<version>-rh8_0-win.yak`: installs in Rhino 8.0 and later 8.x.
- `detent-<version>-rh9_0-win.yak`: installs in Rhino 9.0 and later 9.x.

Yak reads the `rh8_0`/`rh9_0` part from the Grasshopper version each build references. Each package holds only `Detent.gha`, `Detent.Core.dll` and [`manifest.yml`](src/Detent.GH1/Yak/manifest.yml), at the package root. The version comes from `Directory.Build.props`. Release builds map the repository folder to `/_/` (`PathMap`), and the packages leave out `.pdb` files, so no local paths are published.

Why two packages rather than one: Yak only offers a package to a newer Rhino (an `rh8` package in Rhino 9) in its non-strict mode, and a folder holding both builds would load the Rhino 9 build in a Rhino 8 that runs on .NET 8, because Rhino picks the `netN.0-windows` folder that matches the .NET it runs on.

To publish (Rhino 9's `Yak.exe`; log in once per machine with your Rhino account):

```powershell
& "C:\Program Files\Rhino 9\System\Yak.exe" login
```

```powershell
& "C:\Program Files\Rhino 9\System\Yak.exe" push src\Detent.GH1\bin\Release\detent-1.0.2-rh8_0-win.yak
```

```powershell
& "C:\Program Files\Rhino 9\System\Yak.exe" push src\Detent.GH1\bin\Release\detent-1.0.2-rh9_0-win.yak
```

A pushed version cannot be replaced, only hidden with `yak yank`; bump the version in `Directory.Build.props` for every release.

## Test in Rhino

Run these from the repository folder. **Always rebuild first:**

1. Close Rhino. A running Rhino locks the plugin files, so the build fails.
2. Rebuild:

   ```powershell
   dotnet build Detent.sln
   ```

3. Turn on diagnostics for the first run. Create `%APPDATA%\Detent\settings.json` with `{ "diagnostics": true }`, or set it with **Open settings file** later.
4. Launch Rhino with Detent loaded from the build output (nothing is installed). If Detent is also installed from the Package Manager, uninstall it first, or Rhino may load that copy instead. Point each Rhino at its own build folder, not at `bin\Debug\` (see [Yak packages](#yak-packages) for why):

   Rhino 9:

   ```powershell
   $env:RHINO_PACKAGE_DIRS = "$PWD\src\Detent.GH1\bin\Debug\net8.0-windows\"; & "C:\Program Files\Rhino 9\System\Rhino.exe" /netcore /runscript="_Grasshopper"
   ```

   Rhino 8:

   ```powershell
   $env:RHINO_PACKAGE_DIRS = "$PWD\src\Detent.GH1\bin\Debug\net7.0-windows\"; & "C:\Program Files\Rhino 8\System\Rhino.exe" /netcore /runscript="_Grasshopper"
   ```

   Or in Visual Studio set `Detent.GH1` as the startup project, pick **Rhino 9 - netcore** or **Rhino 8 - netcore** and press F5.

Checklist:

- [x] Dragging a component prints `mouse down, Grasshopper's drag swapped for Detent's` and `drag started: …` on the Rhino command line. (2026-12-07)
- [x] With Snapping Gecko switched on, Detent stands aside and says so; switched off, Detent takes over. (2026-12-07)
- [ ] Rhino 8: Grasshopper loads Detent, the Detent menu appears, and a drag prints `swapped for Detent's`.
- [ ] Installed from the Package Manager (not `RHINO_PACKAGE_DIRS`), in both Rhino 8 and Rhino 9.
- [ ] If Snapping Gecko is installed and on: the Detent menu starts with **Paused: Snapping Gecko is on**.
- [ ] A **Detent** menu sits before Help in the Grasshopper menu bar.
- [ ] Wires: drag a component whose input comes from a slider. Near level, it clicks into place, the wire goes straight, and a thick coral line shows it.
- [ ] Edges: drag a component below another; left and right edges click into line with a thin coral guide.
- [ ] Gaps: stack two components; the lower one settles 10 units below the upper, with a dashed "10" dimension.
- [ ] Both axes: drag a wired component below and to the right of another. In one drag its left edge lines up with the component above and its wire goes straight, with both guides showing.
- [ ] Across the canvas: put one component far to the right (over 300 units) and one far below, then drag a third to the corner. It lines up with both.
- [ ] Menu: **Align with** shows **everything in view**, also with a settings file from 1.0.1; picking **objects within 300 units** stops the far ones from snapping.
- [ ] Shift-drag: the component moves along one axis only, snaps along that axis, and shows no guide for the other.
- [ ] Hold Ctrl while dragging: nothing snaps.
- [ ] Alt-drag to copy: the copy snaps too (to the original's edges as well).
- [ ] Esc while dragging cancels, and objects go back. Ctrl+Z after a drag undoes it.
- [ ] No drift: group 3 to 4 aligned components, drag the group around 20 times at different zoom levels, then check that wires are still straight.
- [ ] Menu: switch **Snapping** off; drags are plain Grasshopper again, but still in whole units.

## Assumptions to check

Items 1 and 2 were confirmed by reading the installed `Grasshopper.dll` and by the first Rhino test. Items 3 and 4 were found by reading it and are covered by unit tests. All four hold for Rhino 8.35's `Grasshopper.dll` too: same drag arithmetic, same round-down, same Shift lock, same clean-up, same three private fields.

1. ~~Grasshopper 1 creates its drag on mouse down.~~ **Confirmed:** `GH_Canvas.MouseDown_DefaultBehaviour` creates `GH_DragInteraction` when you press on a component, parameter or group with something selected. Clicks that a widget or an object handles itself (sliders, panels, buttons) never get a drag, so Detent leaves them alone.
2. ~~`GH_DragInteraction` positions objects from the mouse event it is given.~~ **Confirmed:** it moves everything by the event's canvas position minus the mouse-down point, in both move and copy (Alt) mode, and records undo from the same event.
   - Also confirmed: the `GH_Canvas.ActiveInteraction` setter destroys the interaction it replaces, and a destroyed `GH_DragInteraction` throws if it is destroyed again. The first Rhino test of 0.1.0 hit exactly that (`NullReferenceException` on every drag, and a stuck canvas afterwards). Detent now clears Grasshopper's drag through the setter before building its own, never calls `Destroy` itself, and puts a plain Grasshopper drag back if its own cannot start.
3. **Grasshopper rounds positions down, in 32-bit floats.** `GH_DragInteraction.DragObjects` (and the Alt-copy path) computes `offset = mouse - mouseDown` and sets each object to `start + offset`, both as 32-bit floats. `GH_ComponentAttributes.Layout` then sets `Pivot = GH_Convert.ToPoint(Pivot)`, which uses `Math.Floor`. The mouse comes from `GH_Viewport.UnprojectX`, `(pixel - panX) * (1 / zoom)`.
   - Detent 0.1.0 handed Grasshopper a mouse at `mouseDown + move`. In floats that sum can lose its last bit, so the offset Grasshopper computed was sometimes a hair under the whole move. Objects at small coordinates then rounded down a unit short while others did not: about 3% of drags split a group, as often as or more often than plain Grasshopper at most zoom levels.
   - Fixed in `Whole.MouseFor`: it picks the float mouse coordinate whose distance from `mouseDown`, as Grasshopper computes it, is at least the move and less than half a unit over, so every object lands exactly on its start plus the move. `GrasshopperDragTests` replays Grasshopper's arithmetic near every power of two and over 200,000 random viewports, and finds no drift.
4. **Shift-drag keeps one axis, after Detent snaps.** When Shift alone is held (`Control.ModifierKeys == Keys.Shift`), `DragObjects` keeps the larger of the two offsets it is given, sideways on a tie, sets the other to zero, and skips its own wire snap.
   - Detent 1.0.0 snapped both axes regardless. On a Shift-drag one axis's snap was thrown away, but Detent still drew its guide.
   - Fixed in 1.0.1: on a Shift-drag Detent locks the same axis first (`SnapEngine.ShiftLockedAxes`) and snaps only along it. A unit test applies Grasshopper's rule to every move Detent hands over and checks that it changes nothing.

## Project layout

```
Detent/
├─ Detent.sln
├─ Directory.Build.props            # version, company, language settings, Release PathMap
├─ src/
│  ├─ Detent.Core/                  # net7.0, no Rhino or Grasshopper references
│  │  ├─ Box.cs                     # Box, WireEnd, Whole (half-up rounding, MouseFor)
│  │  ├─ SnapEngine.cs              # SnapScene, SnapResult, Guide, the solver
│  │  ├─ SnapSettings.cs            # the profile
│  │  ├─ SettingsStore.cs           # JSON load/save (atomic write)
│  │  └─ ProfileWatcher.cs          # reloads the profile when the file changes
│  └─ Detent.GH1/                   # Detent.gha: net7.0-windows (Rhino 8) + net8.0-windows (Rhino 9)
│     ├─ DetentInfo.cs, DetentPriority.cs
│     ├─ Snapping/                  # CanvasHook, DetentDragInteraction, SceneBuilder, DragAccess, GuidePainter, OtherSnappers
│     ├─ UI/                        # DetentMenu, Profile, Log
│     ├─ Yak/manifest.yml           # Yak package manifest (version set by the build)
│     └─ Properties/launchSettings.json   # Rhino 9 and Rhino 8 netcore debug profiles
└─ tests/Detent.Core.Tests/         # xUnit; GrasshopperDragTests replays Grasshopper's drag arithmetic
```

## Decisions

- **Core without Rhino, thin plugin.** All snapping maths lives in `Detent.Core` with unit tests that run without Rhino. `Detent.GH1` only translates between Grasshopper and the core.
- **Feed Grasshopper's drag a snapped mouse, don't replace it.** This keeps Alt-copy, Esc, undo and future fixes from McNeel.
- **Grasshopper 1 only (2026-12-07).** Grasshopper 2's Layout Alignment already does what users need there, and its snapping is first-party and still changing. Notes for anyone revisiting this:
  - A Grasshopper 2 plugin is a `.rhp` that references `Grasshopper2.dll` and has a public `Grasshopper2.Framework.Plugin` class. Grasshopper 2 finds it in Rhino's package folders (including every folder in `RHINO_PACKAGE_DIRS`, which Rhino splits on `;`) or in its own custom-plugin list.
  - Rhino 9 leaves such a `.rhp` to Grasshopper 2 and writes a `.grasshopper-only` note beside it, so one Yak package can carry a `.gha` and a Grasshopper 2 `.rhp` side by side (LunchBox does).
  - Layout Alignment's settings live in `Grasshopper2.UI.Canvas.SnappingSettings.Current`, which is public and settable, and are saved to `%APPDATA%\Grasshopper2\Settings\CanvasSnapping.ghs`. Its out-of-the-box defaults are every rule except centres, gaps 10 and 100, and snap distances 5 and 5.
  - Whole-unit moves or a grid in Grasshopper 2 would need a hook into its drag, which is `sealed`.
- **Rhino 8 and Rhino 9, .NET only, Windows only (1.0.0).** No .NET Framework (`net48`) build for Rhino 8 started that way. No Mac build: it was never tested, and the canvas hooks and menu are Windows Forms.
- **Line up with everything in view (1.0.2).** Up to 1.0.1 only objects within 300 canvas units counted, and that limit was only in the settings file. On a large screen it covers a small part of the canvas, so a component between two distant groups often snapped one way or not at all, and a user reported it as not being able to snap both ways at once. Now the view is the limit (plus 300 units around it, measured when the drag starts), nearer objects are preferred, and **Align with** in the menu shortens the range for busy canvases. Settings files from 1.0.1 and older hold the old default of 300 whether or not anyone chose it, so Detent replaces exactly that value once (`version` 1 to 2) and keeps any other.
- **Defaults close to Grasshopper 2's Layout Alignment** (centres off, everything else on), so moving between the two Grasshoppers feels alike.

## Roadmap

| Phase | Scope |
|---|---|
| 1 (1.0.0 to 1.0.2) | Live snapping in Grasshopper 1 for Rhino 8 and 9, Snapping Gecko detection, Yak packages; 1.0.1: Shift-drags snap along the axis Grasshopper keeps; 1.0.2: line up with everything in view |
| 2 | Work through the Rhino checklist; icon |
| 3 | Commands for the selection: straighten all wires, distribute evenly, repair drift in old files |
| 4 | Snap while resizing panels and sliders; snap groups to each other |

## Open questions

- Grid: should it snap the selection's top-left corner (current) or each component's own pivot?
- Should Detent offer a keyboard shortcut for the master switch?
- Default gap sizes (10 vertical, 40 horizontal) are a guess; what spacing does BA use in practice?
