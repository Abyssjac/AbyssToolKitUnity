using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Docs = Abyss.Toolkit.Editor.ToolkitDocumentation;

namespace Abyss.Toolkit.Editor
{
    // A local, read-only Markdown subset. Links never execute shell commands or load remote images.
    internal sealed class DocumentationView : VisualElement
    {
        readonly ScrollView toc = new(), page = new();
        readonly ToolbarSearchField search = new();
        readonly List<(string title, VisualElement heading)> headings = new();
        readonly Action<TextAsset, string> navigate;
        readonly Dictionary<TextAsset, string[]> lines = new();
        TextAsset current;
        static readonly Regex Heading = new(@"^(#{1,4})\s+(.+)$");
        static readonly Regex Link = new(@"(!?)\[([^\]]+)\]\(([^)]+)\)");
        static readonly Color Accent = EditorGUIUtility.isProSkin ? new Color(.4f,.84f,.84f) : new Color(.03f,.33f,.4f);

        public DocumentationView(Action<TextAsset, string> navigate)
        {
            this.navigate = navigate;
            style.flexGrow = 1;
            style.minWidth = 0;
            var bar = new Toolbar();
            search.tooltip = "Search all human guides";
            search.style.flexGrow = 1;
            search.RegisterValueChangedCallback(_ => Index());
            bar.Add(search);
            bar.Add(new ToolbarButton(() => EditorGUIUtility.PingObject(current)) { text = "Locate" });
            bar.Add(new ToolbarButton(() => { if (current) AssetDatabase.OpenAsset(current); }) { text = "Open External" });
            Add(bar);
            var split = new VisualElement { style = { flexDirection = FlexDirection.Row, flexGrow = 1, minHeight = 0 } };
            split.Add(toc);
            split.Add(page);
            toc.style.width = 175;
            toc.style.flexGrow = 0;
            toc.style.flexShrink = 0;
            page.style.flexGrow = 1;
            page.style.minWidth = 0;
            page.style.paddingLeft = 12;
            page.style.paddingRight = 12;
            page.contentContainer.style.paddingBottom = 60;
            Add(split);
            foreach (var guid in AssetDatabase.FindAssets("t:TextAsset", new[] { Docs.Human.TrimEnd('/') }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) continue;
                var asset = Docs.Find(path);
                if (asset) lines[asset] = asset.text.Replace("\r", "").Split('\n');
            }
        }

        static Button Jump(string title, Action click) => new Button(click)
        {
            text = title, style = { whiteSpace = WhiteSpace.Normal, unityTextAlign = TextAnchor.MiddleLeft,
                height = StyleKeyword.Auto, minHeight = 24, paddingLeft = 6, paddingTop = 4, paddingBottom = 4 }
        };

        void Index()
        {
            toc.Clear();
            var term = search.value?.Trim();
            if (string.IsNullOrEmpty(term))
            {
                toc.Add(Text("  CONTENTS", 12, true));
                foreach (var item in headings) toc.Add(Jump(item.title, () => Scroll(item.heading)));
                return;
            }
            int hits = 0;
            foreach (var pair in lines.OrderBy(p => p.Key.name))
            {
                string heading = "";
                bool code = false;
                var seen = new HashSet<string>();
                foreach (var line in pair.Value)
                {
                    if (line.StartsWith("```")) code = !code;
                    var match = Heading.Match(line);
                    if (!code && match.Success) heading = match.Groups[2].Value;
                    if (line.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0 || !seen.Add(heading)) continue;
                    string section = heading;
                    var doc = pair.Key;
                    var result = Jump(doc.name + " · " + section, () => navigate(doc, section));
                    result.tooltip = line;
                    toc.Add(result);
                    hits++;
                }
            }
            if (hits == 0) toc.Add(Text("没有匹配内容", 12));
        }

        void Scroll(VisualElement element) => page.schedule.Execute(() =>
        {
            if (element != null && element.panel != null && page.Contains(element)) page.ScrollTo(element);
        });

        static Label Text(string line, int size = 14, bool bold = false)
        {
            var label = new Label(line) { enableRichText = false };
            label.selection.isSelectable = true;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.fontSize = size;
            label.style.marginTop = bold ? 12 : 3;
            label.style.marginBottom = 5;
            if (bold) { label.style.unityFontStyleAndWeight = FontStyle.Bold; label.style.color = Accent; }
            return label;
        }

        static Label Inline(string line)
        {
            var l = Text(line);
            l.enableRichText = true;
            l.text = Regex.Replace(line, @"`([^`]+)`|\*\*(.+?)\*\*|\*([^*]+)\*|[^*`]+|.", m =>
                m.Groups[1].Success ? "<b><noparse>" + m.Groups[1].Value + "</noparse></b>" :
                m.Groups[2].Success ? "<b><noparse>" + m.Groups[2].Value + "</noparse></b>" :
                m.Groups[3].Success ? "<i><noparse>" + m.Groups[3].Value + "</noparse></i>" :
                "<noparse>" + m.Value + "</noparse>");
            return l;
        }

        void Code(string content)
        {
            var box = new VisualElement { style = { backgroundColor = new Color(0,0,0,.16f), paddingLeft = 8, paddingRight = 8 } };
            var copy = new Button(() => EditorGUIUtility.systemCopyBuffer = content) { text = "Copy code" };
            copy.style.alignSelf = Align.FlexEnd;
            box.Add(copy);
            var horizontal = new ScrollView(ScrollViewMode.Horizontal);
            var label = Text(content, 13);
            label.style.whiteSpace = WhiteSpace.NoWrap;
            horizontal.Add(label);
            box.Add(horizontal);
            page.Add(box);
        }

        void TableRow(string line, bool header)
        {
            if (Regex.IsMatch(line, @"^\|[| :\-]+\|$")) return;
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, paddingLeft = 4,
                borderBottomWidth = 1, borderBottomColor = new Color(.5f,.5f,.5f,.25f) } };
            if (header) row.style.backgroundColor = new Color(.20f,.52f,.55f,.22f);
            foreach (var cell in line.Trim('|').Split('|'))
            {
                var label = Inline(cell.Trim());
                label.style.flexBasis = 0;
                label.style.flexGrow = 1;
                label.style.minWidth = 0;
                row.Add(label);
            }
            page.Add(row);
        }

        void Follow(string address)
        {
            var pieces = address.Split('#');
            if (!Regex.IsMatch(pieces[0], @"^([\w-]+\.md)?$")) return;
            var asset = pieces[0].Length == 0 ? current : Docs.Find(Docs.Human + pieces[0]);
            if (!asset) return;
            navigate(asset, pieces.Length > 1 ? pieces[1] : "");
        }

        public void Show(TextAsset asset, string anchor = "")
        {
            current = asset;
            headings.Clear();
            page.Clear();
            page.scrollOffset = Vector2.zero;
            if (!asset) { page.Add(Text("暂无文档，请在 Modules 中检查模块引用。")); Index(); return; }
            var source = asset.text.Replace("\r", "").Split('\n');
            for (int i = 0; i < source.Length; i++)
            {
                string line = source[i].TrimEnd();
                if (line.StartsWith("```"))
                {
                    int first = ++i;
                    while (i < source.Length && !source[i].StartsWith("```")) i++;
                    Code(string.Join("\n", source, first, i-first));
                    continue;
                }
                if (line.Length == 0) continue;
                var match = Heading.Match(line);
                if (match.Success)
                {
                    var title = match.Groups[2].Value;
                    var header = Text(title, 24 - 2 * match.Groups[1].Length, true);
                    headings.Add((title, header));
                    page.Add(header);
                    continue;
                }
                if (line.StartsWith("|")) { TableRow(line, i == 0 || !source[i-1].StartsWith("|")); continue; }
                if (line.StartsWith("- ")) line = "•   " + line.Substring(2);
                var plain = Link.Replace(line, "$2");
                if (plain == line) { page.Add(Inline(line)); continue; }
                var extra = Link.Replace(line, "").Trim(' ', '·', '•');
                if (extra.Length > 0 && !extra.StartsWith("—")) page.Add(Inline(plain));
                foreach (Match link in Link.Matches(line))
                {
                    string address = link.Groups[3].Value;
                    string title = link.Groups[2].Value;
                    if (link.Groups[1].Length > 0)
                    {
                        if (address.Contains("..") || address.Contains(":") || address.Contains("\\")) continue;
                        var image = AssetDatabase.LoadAssetAtPath<Texture2D>(Docs.Human + address);
                        if (image) page.Add(new Image { image = image, tooltip = title, scaleMode = ScaleMode.ScaleToFit,
                            style = { height = Mathf.Min(300, image.height) } });
                    }
                    else if (address.StartsWith("https://") || address.StartsWith("http://"))
                        page.Add(Jump(title + " ↗", () => Application.OpenURL(address)));
                    else page.Add(Jump(title + (extra.StartsWith("—") ? " " + extra : "") + " →", () => Follow(address)));
                }
            }
            Index();
            if (anchor.Length > 0)
                Scroll(headings.FirstOrDefault(h => h.title.Equals(anchor, StringComparison.OrdinalIgnoreCase)
                    || h.title.Replace(' ', '-').Equals(anchor, StringComparison.OrdinalIgnoreCase)).heading);
        }
    }
}
