using System.Collections.Generic;
using System.Text;
using UnityEngine;
using TMPro;
using JackyUtility;

public class DebugConsoleUI : MonoBehaviour
{
    [SerializeField] private GameObject consolePanel;
    [SerializeField] private TMP_InputField inputField;
    [Header("Suggestions")]
    [SerializeField] private GameObject suggestionsPanel;
    [SerializeField] private TextMeshProUGUI suggestionsText;
    [SerializeField, Min(1)] private int maxSuggestionCount = 5;
    //[SerializeField] private TextMeshProUGUI logText;
    //[SerializeField] private int maxLogLines = 50;
    [SerializeField] private KeyCode toggleKey = KeyCode.BackQuote; // ~ key

    private bool isOpen;
    private readonly List<DebugCommand> currentSuggestions = new();
    private int selectedSuggestionIndex = -1;

    private void Start()
    {
        consolePanel.SetActive(false);
        isOpen = false;

        if (suggestionsPanel != null)
        {
            suggestionsPanel.SetActive(false);
        }

        if (inputField != null)
        {
            inputField.onValueChanged.AddListener(RefreshSuggestions);
        }

        //Application.logMessageReceived += OnLogMessageReceived;
    }

    private void OnDestroy()
    {
        if (inputField != null)
        {
            inputField.onValueChanged.RemoveListener(RefreshSuggestions);
        }

        //Application.logMessageReceived -= OnLogMessageReceived;
    }

    private void Update()
    {
        if (AbyssKeyboardInput.GetKeyDown(toggleKey))
        {
            ToggleConsole();
        }

        if (!isOpen)
        {
            return;
        }

        if (AbyssKeyboardInput.GetKeyDown(KeyCode.UpArrow))
        {
            MoveSuggestionSelection(-1);
        }
        else if (AbyssKeyboardInput.GetKeyDown(KeyCode.DownArrow))
        {
            MoveSuggestionSelection(1);
        }
        else if (AbyssKeyboardInput.GetKeyDown(KeyCode.Return))
        {
            SubmitCommand();
        }
    }

    private void ToggleConsole()
    {
        isOpen = !isOpen;
        consolePanel.SetActive(isOpen);

        if (isOpen)
        {
            inputField.text = "";
            inputField.ActivateInputField();
        }
        else
        {
            ClearSuggestions();
        }

        DebugConsoleManager.Instance?.InvokeOnConsoleToggled(isOpen);
    }

    private void SubmitCommand()
    {
        string input = inputField.text.Trim();
        if (string.IsNullOrEmpty(input))
            return;

        //AppendLog($"> {input}");
        DebugConsoleManager.Instance?.ExecuteCommand(input);

        inputField.text = "";
        inputField.ActivateInputField();
    }

    private void RefreshSuggestions(string input)
    {
        currentSuggestions.Clear();

        DebugConsoleManager manager = DebugConsoleManager.Instance;
        if (!isOpen || manager == null || string.IsNullOrWhiteSpace(input))
        {
            selectedSuggestionIndex = -1;
            UpdateSuggestionsVisual();
            return;
        }

        IReadOnlyList<DebugCommand> suggestions = manager.GetCommandSuggestions(input, maxSuggestionCount);
        for (int index = 0; index < suggestions.Count; index++)
        {
            currentSuggestions.Add(suggestions[index]);
        }

        selectedSuggestionIndex = currentSuggestions.Count > 0 ? 0 : -1;
        UpdateSuggestionsVisual();
    }

    private void MoveSuggestionSelection(int direction)
    {
        if (currentSuggestions.Count == 0)
        {
            return;
        }

        selectedSuggestionIndex = (selectedSuggestionIndex + direction + currentSuggestions.Count) % currentSuggestions.Count;
        UpdateSuggestionsVisual();
    }

    private void ClearSuggestions()
    {
        currentSuggestions.Clear();
        selectedSuggestionIndex = -1;
        UpdateSuggestionsVisual();
    }

    private void UpdateSuggestionsVisual()
    {
        bool hasSuggestions = currentSuggestions.Count > 0;
        if (suggestionsPanel != null)
        {
            suggestionsPanel.SetActive(hasSuggestions);
        }

        if (suggestionsText == null)
        {
            return;
        }

        if (!hasSuggestions)
        {
            suggestionsText.text = string.Empty;
            return;
        }

        StringBuilder builder = new();
        for (int index = 0; index < currentSuggestions.Count; index++)
        {
            DebugCommand command = currentSuggestions[index];
            bool isSelected = index == selectedSuggestionIndex;
            builder.Append(isSelected ? "<color=#FFD36A>›</color> <b>" : "<color=#8A8A8A>·</color> ");
            builder.Append(EscapeRichText(command.CommandId));
            if (isSelected)
            {
                builder.Append("</b>");
            }

            if (!string.IsNullOrWhiteSpace(command.CommandDescription))
            {
                builder.Append("  <color=#BDBDBD>— ");
                builder.Append(EscapeRichText(command.CommandDescription));
                builder.Append("</color>");
            }

            if (index < currentSuggestions.Count - 1)
            {
                builder.AppendLine();
            }
        }

        suggestionsText.text = builder.ToString();
    }

    private static string EscapeRichText(string value)
    {
        return value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    }

    //private void OnLogMessageReceived(string condition, string stackTrace, LogType type)
    //{
    //    if (!isOpen) return;

    //    string prefix = type switch
    //    {
    //        LogType.Error => "<color=red>[ERROR]</color> ",
    //        LogType.Warning => "<color=yellow>[WARN]</color> ",
    //        _ => ""
    //    };

    //    AppendLog($"{prefix}{condition}");
    //}

    //private void AppendLog(string message)
    //{
    //    if (logText == null) return;

    //    logText.text += message + "\n";

    //    // Trim old lines if exceeding limit
    //    string[] lines = logText.text.Split('\n');
    //    if (lines.Length > maxLogLines)
    //    {
    //        logText.text = string.Join("\n", lines, lines.Length - maxLogLines, maxLogLines);
    //    }
    //}
}
