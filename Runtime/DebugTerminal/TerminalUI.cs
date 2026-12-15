#if UNITY_EDITOR || ABYSS_TERMINAL_PLAYER
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Abyss.Terminal
{
    /// <summary>uGUI view. Shortcut handling is delegated to TerminalInput.</summary>
    [DisallowMultipleComponent]
    public sealed class TerminalUI : MonoBehaviour
    {
        public TerminalManager manager;
        public GameObject consolePanel, suggestionsPanel;
        public TMP_InputField inputField;
        public TMP_Text suggestionsText;
        [Min(1)] public int maximumSuggestions = 8;
        readonly List<string> suggestions = new List<string>();
        public IReadOnlyList<string> CurrentSuggestions => suggestions;
        public int SelectedSuggestion { get; private set; } = -1;
        public bool CommandInputFocused => inputField != null && inputField.isFocused;
        Coroutine focus;
        int submittedFrame = -1;
        bool wasFocused;

        void LateUpdate()
        {
            bool focused = CommandInputFocused;
            if (focused != wasFocused) { wasFocused = focused; RenderSuggestions(); }
        }

        void Awake()
        {
            if (manager == null) manager = GetComponentInParent<TerminalManager>(true);
            if (inputField != null)
            {
                inputField.lineType = TMP_InputField.LineType.SingleLine;
                inputField.restoreOriginalTextOnEscape = false;
                inputField.resetOnDeActivation = false;
                inputField.onFocusSelectAll = false;
                inputField.navigation = new Navigation { mode = Navigation.Mode.None };
                inputField.onValidateInput += FilterShortcutCharacters;
                inputField.onValueChanged.AddListener(RefreshSuggestions);
                inputField.onSubmit.AddListener(Submitted);
            }
            if (manager != null) manager.OpenChanged += Show;
            Show(manager != null && manager.IsOpen);
        }

        static char FilterShortcutCharacters(string text, int index, char c)
            => c == '`' || c == '~' || c == '\n' || c == '\r' || c == '\t' ? '\0' : c;

        void Show(bool open)
        {
            if (focus != null) { StopCoroutine(focus); focus = null; }
            if (consolePanel != null) consolePanel.SetActive(open);
            if (inputField != null) inputField.SetTextWithoutNotify("");
            RefreshSuggestions("");
            if (open && isActiveAndEnabled) focus = StartCoroutine(FocusNextFrame());
            else if (inputField != null)
            {
                inputField.DeactivateInputField();
                var events = EventSystem.current;
                if (events != null && events.currentSelectedGameObject != null && events.currentSelectedGameObject.transform.IsChildOf(transform)) events.SetSelectedGameObject(null);
            }
        }

        IEnumerator FocusNextFrame()
        {
            yield return null;
            focus = null;
            if (manager == null || !manager.IsOpen || inputField == null) yield break;
            EventSystem.current?.SetSelectedGameObject(inputField.gameObject);
            inputField.ActivateInputField(); inputField.caretPosition = inputField.text.Length;
        }

        void Submitted(string value) { Submit(); }

        public void Submit()
        {
            if (manager == null || !manager.IsOpen || inputField == null || submittedFrame == Time.frameCount) return;
            submittedFrame = Time.frameCount;
            string input = inputField.text.Trim();
            if (input.Length > 0) manager.ExecuteCommand(input);
            if (!manager.IsOpen) return;
            inputField.SetTextWithoutNotify(""); RefreshSuggestions("");
            if (focus != null) StopCoroutine(focus);
            focus = StartCoroutine(FocusNextFrame());
        }

        public void ApplyFont(TMP_FontAsset font)
        {
            if (font == null) return;
            foreach (var field in GetComponentsInChildren<TMP_InputField>(true)) field.fontAsset = font;
            foreach (var text in GetComponentsInChildren<TMP_Text>(true)) { text.font = font; text.fontSharedMaterial = font.material; }
        }

        public void MoveSelection(int direction)
        {
            if (suggestions.Count == 0) return;
            SelectedSuggestion = (SelectedSuggestion + direction + suggestions.Count) % suggestions.Count;
            RenderSuggestions();
        }

        public void AcceptHighlightedSuggestion()
        {
            if (inputField == null || SelectedSuggestion < 0 || SelectedSuggestion >= suggestions.Count) return;
            inputField.SetTextWithoutNotify(suggestions[SelectedSuggestion]);
            inputField.caretPosition = inputField.text.Length;
            RefreshSuggestions(inputField.text);
            inputField.ActivateInputField();
        }

        public void RefreshSuggestions(string input)
        {
            suggestions.Clear();
            if (manager != null && manager.IsOpen) suggestions.AddRange(manager.GetSuggestions(input, maximumSuggestions));
            SelectedSuggestion = suggestions.Count > 0 ? 0 : -1;
            RenderSuggestions();
        }

        void RenderSuggestions()
        {
            bool show = CommandInputFocused && suggestions.Count > 0;
            if (suggestionsPanel != null) suggestionsPanel.SetActive(show);
            if (suggestionsText == null) return;
            var text = new StringBuilder();
            for (int i = 0; i < suggestions.Count; i++)
            {
                if (i > 0) text.Append('\n');
                if (i == SelectedSuggestion) text.Append("<color=#FFC759>› "); else text.Append("  ");
                text.Append(suggestions[i].Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;"));
                if (i == SelectedSuggestion) text.Append("</color>");
            }
            suggestionsText.text = text.ToString();
            if (suggestionsPanel != null && suggestionsPanel.transform is RectTransform panel)
            {
                var size = panel.sizeDelta;
                size.y = suggestions.Count * Mathf.Max(24, suggestionsText.fontSize * 1.4f) + 20;
                panel.sizeDelta = size;
            }
        }

        void OnDisable() { if (manager != null) manager.SetOpen(false); }
        void OnDestroy()
        {
            if (manager != null) manager.OpenChanged -= Show;
            if (inputField == null) return;
            inputField.onValidateInput -= FilterShortcutCharacters;
            inputField.onValueChanged.RemoveListener(RefreshSuggestions);
            inputField.onSubmit.RemoveListener(Submitted);
        }
    }
}
#endif
