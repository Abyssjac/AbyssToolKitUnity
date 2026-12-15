using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Module = Abyss.Toolkit.Editor.ToolkitModuleProperty;

namespace Abyss.Toolkit.Editor
{
    internal sealed class ModuleGraph : VisualElement
    {
        const float Width = 165, Height = 46;
        const string Prefix = "Abyss.Toolkit.Graph.";
        static readonly Color Required = new(.38f, .76f, .99f);
        static readonly Color Optional = new(.46f, .86f, .59f);
        readonly Dictionary<string, VisualElement> nodes = new();
        readonly Dictionary<string, Vector2> positions = new();
        readonly Action<Module> select, open;
        readonly VisualElement canvas = new();
        List<Module> modules = new();
        Module selected, dragging;
        Vector2 pan, start, origin;
        float zoom = 1;
        bool fitPending = true;
        int pointer = -1;

        internal ModuleGraph(Action<Module> select, Action<Module> open)
        {
            this.select = select;
            this.open = open;
            style.flexGrow = 1;
            style.minWidth = 0;
            style.backgroundColor = new Color(.105f, .12f, .14f);
            style.overflow = Overflow.Hidden;
            canvas.style.flexGrow = 1;
            Add(canvas);
            canvas.generateVisualContent += DrawEdges;
            canvas.RegisterCallback<GeometryChangedEvent>(_ => { if (fitPending) Fit(); });
            canvas.RegisterCallback<WheelEvent>(e =>
            {
                float next = Mathf.Clamp(zoom * Mathf.Pow(1.12f, -e.delta.y), .3f, 2f);
                pan = e.localMousePosition - (e.localMousePosition - pan) * next / zoom;
                zoom = next;
                LayoutNodes();
                e.StopPropagation();
            });
            canvas.RegisterCallback<PointerDownEvent>(BeginDrag);
            canvas.RegisterCallback<PointerMoveEvent>(Drag);
            canvas.RegisterCallback<PointerUpEvent>(EndDrag);
            canvas.RegisterCallback<PointerCaptureOutEvent>(_ => pointer = -1);
            var legend = new VisualElement { style = { flexDirection = FlexDirection.Row, paddingBottom = 4 } };
            legend.Add(new Label(" ━ Required") { style = { color = Required } });
            legend.Add(new Label(" ┄ Optional") { style = { color = Optional } });
            legend.tooltip = "Arrow points to the dependency. Drag nodes to move, middle-drag to pan, wheel to zoom. Double-click for details.";
            Add(legend);
        }

        internal void Show(List<Module> visible, Module current)
        {
            modules = visible;
            selected = current;
            canvas.Clear();
            nodes.Clear();
            var rows = new Dictionary<int,int>();
            // Lay out required dependencies in columns. Break cycles at the active path.
            var byId = visible.GroupBy(m => m.FixedId).ToDictionary(g => g.Key, g => g.First());
            int Depth(Module m, HashSet<string> path)
            {
                if (!path.Add(m.FixedId)) return 0;
                int depth = 0;
                foreach (var id in m.dependencies)
                    if (byId.TryGetValue(id, out var target)) depth = Mathf.Max(depth, 1 + Depth(target, path));
                path.Remove(m.FixedId);
                return depth;
            }
            foreach (var m in byId.Values)
            {
                string id = m.FixedId;
                int col = Depth(m, new HashSet<string>());
                rows.TryGetValue(col, out int row);
                rows[col] = row + 1;
                if (!positions.ContainsKey(id))
                    positions[id] = new Vector2(EditorPrefs.GetFloat(Prefix + id + ".x", 20 + col * 245),
                        EditorPrefs.GetFloat(Prefix + id + ".y", 20 + row * 72));
                var node = new Label(m.StringKey) { userData = m, tooltip = m.description };
                node.style.position = Position.Absolute;
                node.style.unityTextAlign = TextAnchor.MiddleCenter;
                node.style.color = Color.white;
                node.style.backgroundColor = m == current ? new Color(.1f,.43f,.47f) : new Color(.21f,.27f,.33f);
                node.style.borderTopLeftRadius = node.style.borderTopRightRadius =
                    node.style.borderBottomLeftRadius = node.style.borderBottomRightRadius = 6;
                nodes[id] = node;
                canvas.Add(node);
            }
            LayoutNodes();
        }

        internal void Fit()
        {
            if (nodes.Count == 0 || canvas.contentRect.width <= 1 || canvas.contentRect.height <= 1) return;
            fitPending = false;
            var points = nodes.Keys.Select(id => positions[id]).ToArray();
            var top = points.Aggregate(Vector2.Min);
            var bottom = points.Aggregate(Vector2.Max) + new Vector2(Width, Height);
            Vector2 extent = bottom - top;
            zoom = Mathf.Clamp(Mathf.Min((canvas.contentRect.width - 24) / extent.x,
                (canvas.contentRect.height - 24) / extent.y), .3f, 1.2f);
            pan = canvas.contentRect.center - (top + bottom) * (.5f * zoom);
            LayoutNodes();
        }

        void LayoutNodes()
        {
            foreach (var pair in nodes)
            {
                var p = positions[pair.Key] * zoom + pan;
                var s = pair.Value.style;
                s.left = p.x;
                s.top = p.y;
                s.width = Width * zoom;
                s.height = Height * zoom;
                s.fontSize = 12 * zoom;
            }
            canvas.MarkDirtyRepaint();
        }

        internal void FocusNode(Module m)
        {
            if (!nodes.ContainsKey(m.FixedId)) return;
            pan = canvas.contentRect.center - (positions[m.FixedId] + new Vector2(Width, Height) * .5f) * zoom;
            LayoutNodes();
        }

        internal void ResetLayout()
        {
            foreach (var id in positions.Keys)
            {
                EditorPrefs.DeleteKey(Prefix + id + ".x");
                EditorPrefs.DeleteKey(Prefix + id + ".y");
            }
            positions.Clear();
            pan = Vector2.zero;
            zoom = 1;
            Show(modules, selected);
            Fit();
        }

        void BeginDrag(PointerDownEvent e)
        {
            if (pointer >= 0 || (e.button != 0 && e.button != 2)) return;
            dragging = e.button == 0 ? (e.target as VisualElement)?.userData as Module : null;
            start = e.position;
            origin = dragging ? positions[dragging.FixedId] : pan;
            pointer = e.pointerId;
            canvas.CapturePointer(pointer);
        }

        void Drag(PointerMoveEvent e)
        {
            if (pointer != e.pointerId) return;
            Vector2 delta = (Vector2)e.position - start;
            if (dragging) positions[dragging.FixedId] = origin + delta / zoom;
            else pan = origin + delta;
            LayoutNodes();
        }

        void EndDrag(PointerUpEvent e)
        {
            if (pointer != e.pointerId) return;
            canvas.ReleasePointer(pointer);
            pointer = -1;
            if (!dragging) return;
            if (Vector2.Distance(start, e.position) < 4)
            {
                if (e.clickCount >= 2) open(dragging);
                else select(dragging);
                return;
            }
            string id = dragging.FixedId;
            EditorPrefs.SetFloat(Prefix + id + ".x", positions[id].x);
            EditorPrefs.SetFloat(Prefix + id + ".y", positions[id].y);
        }

        void DrawEdges(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            foreach (var m in modules)
            {
                foreach (var id in m.dependencies) Edge(m, id, false);
                foreach (var id in m.optionalDependencies) Edge(m, id, true);
            }
            void Edge(Module from, string id, bool optional)
            {
                if (from.FixedId == id || !nodes.ContainsKey(id)) return;
                bool active = selected == from || selected.FixedId == id;
                Color color = optional ? Optional : Required;
                if (!active) color.a = .32f;
                painter.strokeColor = painter.fillColor = color;
                painter.lineWidth = active ? 2.4f : 1.4f;
                Vector2 a = positions[from.FixedId], b = positions[id];
                float side = a.x > b.x ? -1 : 1;
                bool same = Mathf.Abs(a.x - b.x) < Width;
                Vector2 p = pan + zoom * (a + new Vector2(side > 0 ? Width : 0, Height / 2));
                Vector2 q = pan + zoom * (b + new Vector2(same ? Width : side > 0 ? 0 : Width, Height / 2));
                Vector2 u = p + Vector2.right * (side * 62 * zoom);
                Vector2 v = q + Vector2.right * (same ? 62 : -side * 62) * zoom;
                painter.BeginPath();
                painter.MoveTo(p);
                if (!optional) painter.BezierCurveTo(u, v, q);
                else
                {
                    int steps = Mathf.Clamp((int)((Vector2.Distance(p, q) + 80) / 7), 6, 400) | 1;
                    for (int i = 1; i <= steps; i++)
                    {
                        float t = (float)i / steps, s = 1 - t;
                        var point = s*s*s*p + 3*s*s*t*u + 3*s*t*t*v + t*t*t*q;
                        if (i % 2 == 0) painter.MoveTo(point); else painter.LineTo(point);
                    }
                }
                painter.Stroke();
                Vector2 tail = q + (v - q).normalized * 9;
                painter.BeginPath();
                painter.MoveTo(q);
                painter.LineTo(tail + Vector2.up * 4);
                painter.LineTo(tail - Vector2.up * 4);
                painter.ClosePath();
                painter.Fill();
            }
        }
    }
}
