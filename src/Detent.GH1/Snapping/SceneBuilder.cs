using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Detent.Core;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;

namespace Detent.GH1.Snapping
{
    /// <summary>Turns the Grasshopper document into a <see cref="SnapScene"/> when a drag starts.</summary>
    internal static class SceneBuilder
    {
        /// <summary>How far outside the view, in canvas units, an object can be and still be snapped to.</summary>
        private const int OffScreenMargin = 300;

        /// <summary>
        /// The objects being dragged: what Grasshopper says it is dragging, or else the selection, plus the contents
        /// of any dragged group.
        /// </summary>
        public static HashSet<IGH_DocumentObject> MovingObjects(GH_Document doc, IReadOnlyList<IGH_Attributes>? dragged)
        {
            var set = new HashSet<IGH_DocumentObject>(ReferenceEqualityComparer.Instance);
            if (dragged != null)
            {
                foreach (var att in dragged)
                {
                    if (att?.GetTopLevel?.DocObject is IGH_DocumentObject obj)
                        set.Add(obj);
                }
            }
            if (set.Count == 0)
            {
                foreach (var obj in doc.SelectedObjects())
                    set.Add(obj);
            }
            foreach (var group in set.OfType<GH_Group>().ToList())
            {
                foreach (var member in group.ObjectsRecursive())
                    set.Add(member);
            }
            return set;
        }

        /// <summary>
        /// Two scenes: one for a normal drag, and one for Alt-drag copying, where the originals stay put and become
        /// snap targets and wires do not apply.
        /// </summary>
        public static (SnapScene Drag, SnapScene Copy)? Build(GH_Canvas canvas, GH_Document doc, HashSet<IGH_DocumentObject> moving, SnapSettings settings)
        {
            // Objects in view, plus those just outside it. A long range must not reach further off screen than this,
            // or drags would snap to objects nobody can see.
            var visible = canvas.Viewport.VisibleRegion;
            var margin = Math.Min(settings.NeighbourRange, OffScreenMargin);
            visible.Inflate(margin, margin);

            Box? union = null;
            Box? groupUnion = null;
            var others = new List<Box>();
            var originals = new List<Box>();

            foreach (var obj in doc.Objects)
            {
                var att = obj.Attributes;
                if (att == null)
                    continue;
                var bounds = att.Bounds;
                if (bounds.Width <= 0 || bounds.Height <= 0)
                    continue;
                var box = ToBox(bounds);

                if (obj is GH_Group)
                {
                    // Groups follow their contents; their padded outlines only add noise as snap targets.
                    if (moving.Contains(obj))
                        groupUnion = groupUnion is Box g ? Box.Union(g, box) : box;
                    continue;
                }

                if (moving.Contains(obj))
                {
                    union = union is Box u ? Box.Union(u, box) : box;
                    originals.Add(box);
                }
                else if (visible.IntersectsWith(bounds))
                {
                    others.Add(box);
                }
            }

            var movingBox = union ?? groupUnion;
            if (movingBox == null)
                return null;

            var drag = new SnapScene(movingBox.Value, others, Wires(moving));
            var copy = new SnapScene(movingBox.Value, others.Concat(originals).ToList(), Array.Empty<WireEnd>());
            return (drag, copy);
        }

        /// <summary>Every wire between a dragged object and one that stays put, as grip points.</summary>
        private static List<WireEnd> Wires(HashSet<IGH_DocumentObject> moving)
        {
            var wires = new List<WireEnd>();

            void Inputs(IGH_Param param)
            {
                var att = param.Attributes;
                if (att == null)
                    return;
                var grip = att.InputGrip;
                foreach (var source in param.Sources)
                {
                    var sourceAtt = source.Attributes;
                    var top = sourceAtt?.GetTopLevel?.DocObject;
                    if (sourceAtt == null || top == null || moving.Contains(top))
                        continue;
                    var fixedGrip = sourceAtt.OutputGrip;
                    wires.Add(new WireEnd(grip.X, grip.Y, fixedGrip.X, fixedGrip.Y));
                }
            }

            void Outputs(IGH_Param param)
            {
                var att = param.Attributes;
                if (att == null)
                    return;
                var grip = att.OutputGrip;
                foreach (var recipient in param.Recipients)
                {
                    var recipientAtt = recipient.Attributes;
                    var top = recipientAtt?.GetTopLevel?.DocObject;
                    if (recipientAtt == null || top == null || moving.Contains(top))
                        continue;
                    var fixedGrip = recipientAtt.InputGrip;
                    wires.Add(new WireEnd(grip.X, grip.Y, fixedGrip.X, fixedGrip.Y));
                }
            }

            foreach (var obj in moving)
            {
                switch (obj)
                {
                    case IGH_Component component:
                        foreach (var param in component.Params.Input)
                            Inputs(param);
                        foreach (var param in component.Params.Output)
                            Outputs(param);
                        break;
                    case IGH_Param param:
                        Inputs(param);
                        Outputs(param);
                        break;
                }
            }
            return wires;
        }

        private static Box ToBox(RectangleF r) => new Box(r.X, r.Y, r.Width, r.Height);
    }
}
