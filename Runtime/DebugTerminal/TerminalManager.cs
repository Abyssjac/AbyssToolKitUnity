#if UNITY_EDITOR || ABYSS_TERMINAL_PLAYER
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Abyss.Terminal
{
    /// <summary>Reusable command registry. Gameplay locks belong to the project.</summary>
    [DefaultExecutionOrder(-500), DisallowMultipleComponent, RequireComponent(typeof(TerminalOutput))]
    public class TerminalManager : MonoBehaviour
    {
        public static TerminalManager Instance { get; private set; }
        public bool IsOpen { get; private set; }
        public int CommandCount => commands.Count;
        public TerminalOutput Output { get; private set; }
        public event Action<bool> OpenChanged;
        readonly Dictionary<string, TerminalCommand> commands = new Dictionary<string, TerminalCommand>(StringComparer.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetInstance() { Instance = null; }

        [SerializeField] bool enableSceneCommands = true;
        [SerializeField] bool enableCameraCommands = true;

        protected virtual void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Output = GetComponent<TerminalOutput>();
            if (transform.parent == null) DontDestroyOnLoad(gameObject);
            RegisterCommands();
        }

        protected virtual void RegisterCommands()
        {
            if (enableSceneCommands) SceneCommands.Register(this);
            if (enableCameraCommands) CameraCommands.Register(this);
            RegisterCommand(new TerminalCommand("help", "help [command]: list commands or describe one command", Help));
            RegisterCommand(new TerminalCommand("ls", "List all registered commands", Help));
        }

        public bool HasCommand(string id) => !string.IsNullOrWhiteSpace(id) && commands.ContainsKey(id);

        public bool RegisterCommand(TerminalCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (commands.ContainsKey(command.Id))
            {
                Debug.LogWarning("[Terminal] Command already registered: " + command.Id, this);
                return false;
            }
            commands.Add(command.Id, command);
            return true;
        }

        public virtual bool CanOpen() => true;
        protected virtual void OnTerminalOpened() { }
        protected virtual void OnTerminalClosed() { }

        public void SetOpen(bool open)
        {
            if (IsOpen == open || (open && !CanOpen())) return;
            IsOpen = open;
            if (open) OnTerminalOpened(); else OnTerminalClosed();
            OpenChanged?.Invoke(open);
        }

        public bool ExecuteCommand(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return false;
            var tokens = input.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            string invocation = string.Join(" ", tokens);
            Output?.WriteCommand(invocation);
            TerminalCommandResult result;
            if (!commands.TryGetValue(tokens[0], out var command))
                result = TerminalCommandResult.Failure("Unknown command: " + tokens[0] + ". Use ls to list commands.");
            else
            {
                try { result = command.Execute(tokens.Skip(1).ToArray()); }
                catch (Exception exception)
                {
                    result = TerminalCommandResult.Failure(exception.GetType().Name + ": " + exception.Message + "\n" + exception.StackTrace);
                }
            }
            string message = invocation + (result.Succeeded ? " succeed" : " failed");
            string reason = result.Message;
            if (!result.Succeeded && string.IsNullOrWhiteSpace(reason)) reason = "Command did not report a failure reason.";
            if (!string.IsNullOrEmpty(reason)) message += reason.Contains("\n") ? "\n" + reason : ": " + reason;
            if (Output != null) Output.WriteResult(message, result.Succeeded);
            else if (result.Succeeded) Debug.Log(message, this);
            else Debug.LogWarning(message, this);
            return result.Succeeded;
        }
        public IReadOnlyList<string> GetSuggestions(string input, int maximum = 8)
        {
            if (maximum <= 0) return Array.Empty<string>();
            string raw = input ?? "";
            string query = string.Join(" ", raw.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            if (query.Length > 0 && raw.Length > 0 && char.IsWhiteSpace(raw[raw.Length - 1])) query += " ";
            var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var command in commands.Values)
            {
                candidates.Add(command.Id);
                if (query.Length > 0) foreach (var completion in command.GetCompletions()) candidates.Add(completion);
                if (query.StartsWith("help ", StringComparison.OrdinalIgnoreCase)) candidates.Add("help " + command.Id);
            }
            return candidates.Select(s => new { text = s, rank = MatchRank(s, query) })
                .Where(s => s.rank >= 0 && !s.text.Equals(query, StringComparison.OrdinalIgnoreCase))
                .OrderBy(s => s.rank).ThenBy(s => s.text.Length).ThenBy(s => s.text, StringComparer.OrdinalIgnoreCase)
                .Take(maximum).Select(s => s.text).ToArray();
        }

        static int MatchRank(string candidate, string query)
        {
            if (candidate.StartsWith(query, StringComparison.OrdinalIgnoreCase)) return 0;
            if (query.Any(char.IsWhiteSpace)) return -1;
            // Abbreviations and ordered letters apply to command IDs; argument templates use prefixes.
            if (candidate.Any(char.IsWhiteSpace)) return -1;
            var initials = new StringBuilder(); bool boundary = true;
            foreach (char c in candidate) { if (char.IsLetterOrDigit(c)) { if (boundary) initials.Append(c); boundary = false; } else boundary = true; }
            if (initials.ToString().StartsWith(query, StringComparison.OrdinalIgnoreCase)) return 1;
            int matched = 0;
            foreach (char c in candidate) if (matched < query.Length && char.ToLowerInvariant(c) == char.ToLowerInvariant(query[matched])) matched++;
            return matched == query.Length ? 2 : -1;
        }

        TerminalCommandResult Help(string[] args)
        {
            if (args.Length > 1) return TerminalCommandResult.Failure("Usage: help [command]");
            if (args.Length == 1)
            {
                if (!commands.TryGetValue(args[0], out var command)) return TerminalCommandResult.Failure("Unknown command: " + args[0]);
                var completions = command.GetCompletions().ToArray();
                return TerminalCommandResult.Success(command.Id + " — " + command.Description + (completions.Length > 0 ? "\n" + string.Join("\n", completions) : ""));
            }
            return TerminalCommandResult.Success(string.Join("\n", commands.Values.OrderBy(c => c.Id, StringComparer.OrdinalIgnoreCase).Select(c => c.Id + " — " + c.Description)));
        }
        protected virtual void OnDisable() { SetOpen(false); }
        protected virtual void OnDestroy() { SetOpen(false); OpenChanged = null; if (Instance == this) Instance = null; }
    }
}
#endif
