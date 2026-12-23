using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Detent.Core;
using Detent.GH1.Snapping;
using Grasshopper;
using Grasshopper.GUI.Canvas;
using Rhino;

namespace Detent.GH1.UI
{
    /// <summary>
    /// A Detent menu in the Grasshopper menu bar, before Help. It is rebuilt each time it opens, so it always shows
    /// the current profile, including edits made in the settings file or in another Rhino.
    /// </summary>
    internal static class DetentMenu
    {
        private static ToolStripMenuItem? _root;
        private static bool _waiting;

        public static void Start()
        {
            Instances.CanvasCreated += OnCanvasCreated;
            if (Instances.IsDocumentEditor)
                AddWhenIdle();
        }

        private static void OnCanvasCreated(GH_Canvas canvas) => AddWhenIdle();

        /// <summary>The editor builds its menu bar around the time it creates the canvas; add ours once it is done.</summary>
        private static void AddWhenIdle()
        {
            if (_root != null || _waiting)
                return;
            _waiting = true;
            RhinoApp.Idle += OnIdle;
        }

        private static void OnIdle(object? sender, EventArgs e)
        {
            RhinoApp.Idle -= OnIdle;
            _waiting = false;
            try
            {
                Add();
            }
            catch (Exception ex)
            {
                Log.Once("add the Detent menu", ex);
            }
        }

        private static void Add()
        {
            if (_root != null || Instances.DocumentEditor is not Form editor)
                return;

            var strip = editor.MainMenuStrip ?? Find(editor);
            if (strip == null)
            {
                Log.Info("could not find the Grasshopper menu bar. Snapping still works; settings are in " + SettingsStore.DefaultPath);
                return;
            }

            _root = new ToolStripMenuItem("Detent") { ToolTipText = "Canvas snapping" };
            Build(_root);
            _root.DropDownOpening += (s, e) => Build(_root);

            var items = strip.Items.Cast<ToolStripItem>().ToList();
            var help = items.FindIndex(i => (i.Text ?? "").Replace("&", "") == "Help");
            if (help >= 0)
                strip.Items.Insert(help, _root);
            else
                strip.Items.Add(_root);
        }

        private static MenuStrip? Find(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                if (child is MenuStrip strip)
                    return strip;
                if (Find(child) is MenuStrip nested)
                    return nested;
            }
            return null;
        }

        private static void Build(ToolStripMenuItem root)
        {
            var s = Profile.Current;
            var items = root.DropDownItems;
            items.Clear();

            if (OtherSnappers.GeckoActive)
            {
                var paused = new ToolStripMenuItem("Paused: Snapping Gecko is on")
                {
                    ForeColor = Color.FromArgb(0xC0, 0x30, 0x10),
                    ToolTipText = "Two snappers on one drag fight each other, so Detent stands aside while Snapping Gecko is on. " +
                        "Switch it off in its menu and Detent takes over straight away. Click for details on the Rhino command line.",
                };
                paused.Click += (s2, e2) => OtherSnappers.ExplainGecko();
                items.Add(paused);
                items.Add(new ToolStripSeparator());
            }

            items.Add(Toggle("Snapping", s.Enabled, (p, v) => p.Enabled = v,
                "Snap dragged objects to wires, edges, gaps and the grid, sideways and up or down in the same drag. " +
                "Drag with Shift to move along one axis only (Grasshopper's own lock); Detent then snaps along that axis." +
                (s.SuspendKey == SuspendKey.None ? "" : $" Hold {KeyName(s.SuspendKey)} while dragging to snap nothing.")));
            items.Add(Toggle("Whole-unit moves (no drift)", s.WholeUnits, (p, v) => p.WholeUnits = v,
                "Move by whole canvas units only, so objects that move together keep their exact spacing. Works with snapping off too."));
            items.Add(new ToolStripSeparator());

            var snapping = new ToolStripItem[]
            {
                Toggle("Straighten wires", s.Wires, (p, v) => p.Wires = v,
                    "Move up or down so wires to objects that stay put become horizontal. Prefers spots that straighten several wires at once."),
                Toggle("Align edges", s.Edges, (p, v) => p.Edges = v,
                    "Line up left and right edges with objects above and below, and top and bottom edges with objects beside."),
                Toggle("Align centres", s.Centres, (p, v) => p.Centres = v,
                    "Line up horizontal centres with objects above and below."),
                Toggle("Keep gaps", s.Gaps, (p, v) => p.Gaps = v,
                    $"Leave {s.VerticalGap} units between stacked objects and {s.HorizontalGap} between objects side by side."),
                Toggle("Grid", s.Grid, (p, v) => p.Grid = v,
                    $"Snap the top-left corner to a {s.GridSize}-unit grid when nothing else is within reach."),
                new ToolStripSeparator(),
                RangeMenu(s.NeighbourRange),
                Choice("Snap distance", new[] { 4, 6, 8, 12, 16, 24, 32, 48 }, s.RadiusPixels, (p, v) => p.RadiusPixels = v, "{0} px",
                    "How close to lining up a drag must be before it snaps, in screen pixels."),
                Choice("Wire snap distance", new[] { 6, 8, 12, 16, 24, 32, 48 }, s.WireRadiusPixels, (p, v) => p.WireRadiusPixels = v, "{0} px",
                    "How close to straight a wire must be before it snaps, in screen pixels."),
                Choice("Vertical gap", new[] { 0, 4, 6, 8, 10, 12, 16, 20, 24 }, s.VerticalGap, (p, v) => p.VerticalGap = v, "{0}"),
                Choice("Horizontal gap", new[] { 10, 20, 30, 40, 50, 60, 80, 100 }, s.HorizontalGap, (p, v) => p.HorizontalGap = v, "{0}"),
                Choice("Grid size", new[] { 5, 10, 20, 25, 50 }, s.GridSize, (p, v) => p.GridSize = v, "{0}"),
                new ToolStripSeparator(),
                Toggle("Show guides", s.ShowGuides, (p, v) => p.ShowGuides = v, "Draw guide lines while dragging."),
                SuspendMenu(s.SuspendKey),
            };
            foreach (var item in snapping)
            {
                item.Enabled = s.Enabled;
                items.Add(item);
            }

            items.Add(new ToolStripSeparator());
            items.Add(Action("Open settings file", "Edit the profile by hand. Changes apply as soon as you save.", OpenSettingsFile));
            items.Add(Action("Reset to defaults", null, Profile.Reset));
            var version = typeof(DetentMenu).Assembly.GetName().Version?.ToString(3) ?? "";
            items.Add(new ToolStripMenuItem($"Detent {version}") { Enabled = false });
        }

        private static ToolStripMenuItem Toggle(string text, bool value, Action<SnapSettings, bool> set, string tip)
        {
            var item = new ToolStripMenuItem(text) { Checked = value, ToolTipText = tip };
            item.Click += (s, e) => Profile.Update(p => set(p, !value));
            return item;
        }

        private static ToolStripMenuItem RangeMenu(int current)
        {
            var item = new ToolStripMenuItem($"Align with: {RangeName(current)}")
            {
                ToolTipText = "How far away another object can be and still be lined up with. Nearer objects are preferred. " +
                    "Pick a shorter range if a busy canvas snaps to too much.",
            };
            var ranges = new[] { 300, 600, 1000, 2000, SnapSettings.EverythingInView };
            foreach (var range in ranges.Append(current).Distinct().OrderBy(r => r))
            {
                var option = new ToolStripMenuItem(RangeName(range)) { Checked = range == current };
                option.Click += (s, e) => Profile.Update(p => p.NeighbourRange = range);
                item.DropDownItems.Add(option);
            }
            return item;
        }

        private static string RangeName(int range) =>
            range >= SnapSettings.EverythingInView ? "everything in view" : $"objects within {range} units";

        private static ToolStripMenuItem Choice(string text, int[] values, int current, Action<SnapSettings, int> set, string format, string? tip = null)
        {
            var label = string.Format(format, current);
            var item = new ToolStripMenuItem($"{text}: {label}") { ToolTipText = tip };
            var options = values.Contains(current) ? values : values.Append(current).OrderBy(v => v).ToArray();
            foreach (var value in options)
            {
                var option = new ToolStripMenuItem(string.Format(format, value)) { Checked = value == current };
                option.Click += (s, e) => Profile.Update(p => set(p, value));
                item.DropDownItems.Add(option);
            }
            return item;
        }

        private static ToolStripMenuItem SuspendMenu(SuspendKey current)
        {
            var item = new ToolStripMenuItem($"Hold to suspend: {KeyName(current)}")
            {
                ToolTipText = "While this key is held during a drag nothing snaps. Shift also keeps Grasshopper's one-axis drag.",
            };
            foreach (var key in new[] { SuspendKey.Ctrl, SuspendKey.Shift, SuspendKey.None })
            {
                var option = new ToolStripMenuItem(KeyName(key)) { Checked = key == current };
                option.Click += (s, e) => Profile.Update(p => p.SuspendKey = key);
                item.DropDownItems.Add(option);
            }
            return item;
        }

        private static ToolStripMenuItem Action(string text, string? tip, Action run)
        {
            var item = new ToolStripMenuItem(text) { ToolTipText = tip };
            item.Click += (s, e) =>
            {
                try
                {
                    run();
                }
                catch (Exception ex)
                {
                    Log.Once(text.ToLowerInvariant(), ex);
                }
            };
            return item;
        }

        private static string KeyName(SuspendKey key) => key == SuspendKey.None ? "nothing" : key.ToString();

        private static void OpenSettingsFile()
        {
            var path = SettingsStore.DefaultPath;
            if (!System.IO.File.Exists(path))
                SettingsStore.Save(Profile.Current, path);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
    }
}
