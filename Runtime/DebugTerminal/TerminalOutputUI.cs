#if UNITY_EDITOR || ABYSS_TERMINAL_PLAYER
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.Terminal
{
    /// <summary>Full multiline output, independent of command completion layout.</summary>
    [DisallowMultipleComponent]
    public sealed class TerminalOutputUI : MonoBehaviour
    {
        public TerminalOutput output;
        public ScrollRect scroll;
        public TMP_Text logText, statusText;
        public TMP_InputField searchInput;
        public Toggle logToggle, warningToggle, errorToggle;
        public Button clearButton, copyButton;
        public IReadOnlyList<TerminalLogEntry> VisibleEntries => visible;
        public bool FollowingTail { get; private set; } = true;
        readonly List<TerminalLogEntry> visible = new List<TerminalLogEntry>();
        bool dirty = true, rendering, forceTail = true;
        static readonly Regex UnityTags = new Regex(@"</?(?:color|b|i|size|alpha|material)\b[^>]*>", RegexOptions.IgnoreCase);

        void Awake()
        {
            if (output == null) output = GetComponentInParent<TerminalOutput>(true);
            searchInput?.onValueChanged.AddListener(SearchChanged);
            logToggle?.onValueChanged.AddListener(FilterChanged);
            warningToggle?.onValueChanged.AddListener(FilterChanged);
            errorToggle?.onValueChanged.AddListener(FilterChanged);
            clearButton?.onClick.AddListener(Clear);
            copyButton?.onClick.AddListener(Copy);
            scroll?.onValueChanged.AddListener(Scrolled);
        }
        void OnEnable() { if (output != null) output.Changed += Invalidate; dirty = true; }
        void OnDisable() { if (output != null) output.Changed -= Invalidate; }
        void OnDestroy()
        {
            searchInput?.onValueChanged.RemoveListener(SearchChanged);
            logToggle?.onValueChanged.RemoveListener(FilterChanged);
            warningToggle?.onValueChanged.RemoveListener(FilterChanged);
            errorToggle?.onValueChanged.RemoveListener(FilterChanged);
            clearButton?.onClick.RemoveListener(Clear);
            copyButton?.onClick.RemoveListener(Copy);
            scroll?.onValueChanged.RemoveListener(Scrolled);
        }
        void Invalidate() { dirty = true; }
        void OnRectTransformDimensionsChange() { dirty = true; }
        void SearchChanged(string value) { dirty = true; forceTail = true; }
        void FilterChanged(bool value) { dirty = true; forceTail = true; }
        void Scrolled(Vector2 value)
        {
            if (!rendering) FollowingTail = scroll.content.rect.height <= scroll.viewport.rect.height + 1 || value.y <= .02f;
        }
        void LateUpdate() { if (dirty) Refresh(); }

        public void Refresh()
        {
            dirty = false;
            if (output == null || logText == null || scroll == null) return;
            FollowingTail = forceTail || scroll.content.rect.height <= scroll.viewport.rect.height + 1 || scroll.verticalNormalizedPosition <= .02f;
            forceTail = false;
            string query = searchInput != null ? searchInput.text : "";
            visible.Clear();
            visible.AddRange(output.Entries.Where(e =>
                (e.IsCommand || e.IsResult || (e.IsError ? errorToggle == null || errorToggle.isOn : e.Type == LogType.Warning ? warningToggle == null || warningToggle.isOn : logToggle == null || logToggle.isOn)) &&
                (string.IsNullOrEmpty(query) || e.Message.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 || e.StackTrace.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)));
            var text = new StringBuilder();
            foreach (var entry in visible)
            {
                string message = UnityTags.Replace(entry.Message, "").Replace("\r\n", "\n").Replace('\r', '\n');
                // Ordinary Unity errors retain their stack inline; command failures already contain the cause.
                if (entry.IsError && !string.IsNullOrEmpty(entry.StackTrace)) message += "\n" + entry.StackTrace;
                message = message.Replace('<', '‹').Replace('>', '›');
                string color = entry.IsResult ? entry.Succeeded ? "#94E6A7" : "#FF7777" : entry.IsError ? "#FF7777" : entry.Type == LogType.Warning ? "#FFD16A" : entry.IsCommand ? "#74D9ED" : "#E2E5E9";
                string label = entry.IsCommand ? ">" : entry.IsResult ? "RESULT" : entry.IsError ? "ERROR" : entry.Type == LogType.Warning ? "WARN" : "LOG";
                text.Append("<color=").Append(color).Append(">[").Append(entry.Time.ToString("HH:mm:ss")).Append("] ").Append(label).Append(' ').Append(message).Append("</color>\n");
            }
            rendering = true;
            var position = scroll.content.anchoredPosition;
            logText.text = text.ToString();
            if (statusText != null) statusText.text = visible.Count + " shown / " + output.Entries.Count + " buffered" +
                (output.DroppedMessages > 0 ? " | " + output.DroppedMessages + " overflow" : "");
            Canvas.ForceUpdateCanvases();
            if (FollowingTail) scroll.verticalNormalizedPosition = 0;
            else scroll.content.anchoredPosition = position;
            rendering = false;
        }

        public void Copy() { GUIUtility.systemCopyBuffer = string.Join("\n", visible.Select(e => e.Details)); }
        public void Clear() { FollowingTail = true; forceTail = true; output?.Clear(); }
    }
}
#endif
