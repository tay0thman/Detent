using System;
using System.Drawing;
using System.Windows.Forms;
using Detent.Core;
using Detent.GH1.UI;
using Grasshopper.GUI;
using Grasshopper.GUI.Canvas;
using Grasshopper.GUI.Canvas.Interaction;

namespace Detent.GH1.Snapping
{
    /// <summary>
    /// Grasshopper's own drag, fed a snapped mouse position. Grasshopper still does all the moving, copying
    /// (Alt), cancelling (Esc) and undo recording; Detent only decides where the mouse "is". Every dragged object
    /// gets the same whole-unit move, so their layout never drifts.
    /// </summary>
    internal sealed class DetentDragInteraction : GH_DragInteraction
    {
        private readonly GH_Canvas _canvas;
        private (SnapScene Drag, SnapScene Copy)? _scenes;
        private bool _sceneTried;
        private SnapResult? _last;
        private bool _failed;
        private bool _painting;

        public DetentDragInteraction(GH_Canvas canvas, GH_CanvasMouseEvent down)
            : base(canvas, down)
        {
            _canvas = canvas;
            canvas.CanvasPostPaintObjects += Paint;
            _painting = true;
        }

        public override GH_ObjectResponse RespondToMouseMove(GH_Canvas sender, GH_CanvasMouseEvent e)
        {
            if (!ShouldSnap(e))
                return base.RespondToMouseMove(sender, e);

            try
            {
                // Read the scene before Grasshopper moves anything.
                EnsureScene();
                if (_scenes == null)
                    return base.RespondToMouseMove(sender, e);

                if (!IsActive)
                {
                    // Let Grasshopper decide when the mouse has moved far enough to start dragging.
                    var response = base.RespondToMouseMove(sender, e);
                    if (!IsActive)
                        return response;
                }
                return base.RespondToMouseMove(sender, Snapped(sender, e));
            }
            catch (Exception ex)
            {
                Fail(ex);
                return base.RespondToMouseMove(sender, e);
            }
        }

        public override GH_ObjectResponse RespondToMouseUp(GH_Canvas sender, GH_CanvasMouseEvent e)
        {
            if (!ShouldSnap(e) || !IsActive || _scenes == null)
                return base.RespondToMouseUp(sender, e);

            GH_CanvasMouseEvent snapped;
            try
            {
                snapped = Snapped(sender, e);
            }
            catch (Exception ex)
            {
                Fail(ex);
                return base.RespondToMouseUp(sender, e);
            }
            return base.RespondToMouseUp(sender, snapped);
        }

        public override void Destroy()
        {
            if (_painting)
            {
                _canvas.CanvasPostPaintObjects -= Paint;
                _painting = false;
            }
            _last = null;
            base.Destroy();
        }

        private bool ShouldSnap(GH_CanvasMouseEvent e) =>
            !_failed && e.Button == MouseButtons.Left && Profile.Active;

        private void EnsureScene()
        {
            if (_sceneTried)
                return;
            _sceneTried = true;
            var doc = _canvas.Document;
            if (doc == null)
                return;
            var settings = Profile.Current;
            var dragged = DragAccess.Attributes(this);
            var moving = SceneBuilder.MovingObjects(doc, dragged);
            _scenes = SceneBuilder.Build(_canvas, doc, moving, settings);
            if (_scenes != null && settings.Enabled)
                DragAccess.ClearBuiltInGuides(this);
            if (settings.Diagnostics)
            {
                var scene = _scenes?.Drag;
                Log.Info($"drag started: {moving.Count} objects ({(dragged != null ? $"{dragged.Count} from Grasshopper" : "from the selection")}), " +
                    $"{scene?.Wires.Count ?? 0} wires, {scene?.Others.Count ?? 0} objects to snap to, copy mode {DragAccess.IsCopyMode(this)}");
            }
        }

        /// <summary>The same mouse event, moved to where the snapped objects need the mouse to be.</summary>
        private GH_CanvasMouseEvent Snapped(GH_Canvas sender, GH_CanvasMouseEvent e)
        {
            var settings = Profile.Current;
            var scenes = _scenes!.Value;
            var scene = DragAccess.IsCopyMode(this) ? scenes.Copy : scenes.Drag;
            var down = CanvasPointDown;

            var result = SnapEngine.Solve(scene, e.CanvasX - down.X, e.CanvasY - down.Y, sender.Viewport.Zoom, settings, Suspended(settings));
            _last = result;

            var canvasPoint = new PointF(down.X + result.Dx, down.Y + result.Dy);
            var controlPoint = sender.Viewport.ProjectPoint(canvasPoint);
            var control = new Point((int)Math.Round(controlPoint.X), (int)Math.Round(controlPoint.Y));
            return new GH_CanvasMouseEvent(control, canvasPoint, e.Button, e.Clicks, e.Delta);
        }

        private static bool Suspended(SnapSettings settings)
        {
            var keys = Control.ModifierKeys;
            return settings.SuspendKey switch
            {
                SuspendKey.Ctrl => (keys & Keys.Control) == Keys.Control,
                SuspendKey.Shift => (keys & Keys.Shift) == Keys.Shift,
                _ => false,
            };
        }

        private void Fail(Exception ex)
        {
            // From here on this drag is plain Grasshopper.
            _failed = true;
            _last = null;
            Log.Once("snap a drag", ex);
        }

        private void Paint(GH_Canvas sender)
        {
            if (_last == null || !IsActive || !Profile.Current.ShowGuides)
                return;
            try
            {
                GuidePainter.Draw(sender, _last);
            }
            catch (Exception ex)
            {
                Log.Once("draw guides", ex);
            }
        }
    }
}
