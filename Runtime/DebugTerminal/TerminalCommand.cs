#if UNITY_EDITOR || ABYSS_TERMINAL_PLAYER
using System;
using System.Collections.Generic;
using System.Linq;

namespace Abyss.Terminal
{
    /// <summary>Explicit business outcome. Returning normally does not imply success.</summary>
    public readonly struct TerminalCommandResult
    {
        public bool Succeeded { get; }
        public string Message { get; }
        TerminalCommandResult(bool succeeded, string message) { Succeeded = succeeded; Message = message ?? ""; }
        public static TerminalCommandResult Success(string message = "") => new TerminalCommandResult(true, message);
        public static TerminalCommandResult Failure(string reason) => new TerminalCommandResult(false,
            string.IsNullOrWhiteSpace(reason) ? "Command did not provide a failure reason." : reason);
    }

    /// <summary>A code-defined command. Completions are suggestions, not argument validation.</summary>
    public sealed class TerminalCommand
    {
        public string Id { get; }
        public string Description { get; }
        public Func<string[], TerminalCommandResult> Execute { get; }
        public IReadOnlyList<string> Completions { get; }
        public Func<IEnumerable<string>> DynamicCompletions { get; }

        public TerminalCommand(string id, string description, Func<string[], TerminalCommandResult> execute, Func<IEnumerable<string>> completions)
            : this(id, description, execute, Array.Empty<string>()) { DynamicCompletions = completions; }

        public IEnumerable<string> GetCompletions() => Completions.Concat(DynamicCompletions?.Invoke() ?? Enumerable.Empty<string>())
            .Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase);

        public TerminalCommand(string id, string description, Func<string[], TerminalCommandResult> execute, params string[] completions)
        {
            if (string.IsNullOrWhiteSpace(id) || id.Any(char.IsWhiteSpace))
                throw new ArgumentException("Command ID must be one non-empty token.", nameof(id));
            Id = id; Description = description ?? "";
            Execute = execute ?? throw new ArgumentNullException(nameof(execute));
            Completions = Array.AsReadOnly((completions ?? Array.Empty<string>()).Where(s => !string.IsNullOrWhiteSpace(s)).ToArray());
        }
    }
}
#endif
