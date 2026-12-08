using System;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Detent.GH1.UI;
using Grasshopper;
using Grasshopper.GUI;
using Grasshopper.GUI.Canvas;
using Grasshopper.GUI.Canvas.Interaction;

namespace Detent.GH1.Snapping
{
    /// <summary>
    /// Watches each canvas for the start of an object drag and swaps Grasshopper's drag for
    /// <see cref="DetentDragInteraction"/>. The canvas handles MouseDown first, so by the time this handler runs
    /// Grasshopper has already created its drag; nothing has moved yet.
    /// </summary>
    internal static class CanvasHook
    {
        private static readonly ConditionalWeakTable<GH_Canvas, object> Hooked = new ConditionalWeakTable<GH_Canvas, object>();
        private static bool _listening;

        public static void Start()
        {
            if (!_listening)
            {
                Instances.CanvasCreated += Attach;
                Profile.Changed += Redraw;
                _listening = true;
            }
            if (Instances.ActiveCanvas is GH_Canvas canvas)
                Attach(canvas);
        }

        private static void Attach(GH_Canvas canvas)
        {
            if (Hooked.TryGetValue(canvas, out _))
                return;
            Hooked.Add(canvas, new object());
            canvas.MouseDown += OnMouseDown;
        }

        private static void Redraw() => Instances.ActiveCanvas?.Invalidate();

        private static void OnMouseDown(object? sender, MouseEventArgs e)
        {
            if (sender is not GH_Canvas canvas || e.Button != MouseButtons.Left || !Profile.Active)
                return;

            if (OtherSnappers.GeckoActive)
            {
                OtherSnappers.WarnGeckoOnce();
                if (Profile.Current.Diagnostics)
                    Log.Info($"mouse down, Snapping Gecko is on, Detent stands aside (interaction: {canvas.ActiveInteraction?.GetType().FullName ?? "none"})");
                return;
            }

            // Only Grasshopper's own drag; leave other plugins' drags (and ours) alone.
            if (canvas.ActiveInteraction is not GH_DragInteraction original || original.GetType() != typeof(GH_DragInteraction))
            {
                if (Profile.Current.Diagnostics)
                    Log.Info($"mouse down, interaction: {canvas.ActiveInteraction?.GetType().FullName ?? "none"} (not swapped)");
                return;
            }

            // Built from the same Windows Forms event Grasshopper used, so the drag starts at the same point.
            GH_CanvasMouseEvent down;
            try
            {
                down = new GH_CanvasMouseEvent(canvas.Viewport, e);
            }
            catch (Exception ex)
            {
                Log.Once("start a snapping drag", ex);
                return;
            }

            // The ActiveInteraction setter destroys the interaction it replaces, so never call Destroy on
            // either drag here. Clear Grasshopper's drag first: its Destroy stops auto-pan, and doing that
            // before building ours means our drag's constructor turns auto-pan back on.
            canvas.ActiveInteraction = null;
            try
            {
                canvas.ActiveInteraction = new DetentDragInteraction(canvas, down);
                if (Profile.Current.Diagnostics)
                    Log.Info("mouse down, Grasshopper's drag swapped for Detent's");
            }
            catch (Exception ex)
            {
                Log.Once("start a snapping drag", ex);
                Restore(canvas, down);
            }
        }

        /// <summary>Puts a plain Grasshopper drag back so the canvas keeps working when ours could not start.</summary>
        private static void Restore(GH_Canvas canvas, GH_CanvasMouseEvent down)
        {
            try
            {
                canvas.ActiveInteraction = new GH_DragInteraction(canvas, down);
            }
            catch (Exception ex)
            {
                Log.Once("restore Grasshopper's drag", ex);
                canvas.ActiveInteraction = null;
            }
        }
    }
}
