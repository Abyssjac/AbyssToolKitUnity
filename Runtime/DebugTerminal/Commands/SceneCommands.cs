#if UNITY_EDITOR || ABYSS_TERMINAL_PLAYER
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Abyss.Terminal
{
    public static class SceneCommands
    {
        public static void Register(TerminalManager terminal) =>
            terminal.RegisterCommand(new TerminalCommand("scene", "scene ls | scene <name>", Execute, Suggestions));

        static IEnumerable<string> Suggestions()
        {
            yield return "scene ls";
            var manager = MySceneManager.Instance;
            if (manager == null) yield break;
            foreach (var entry in manager.SceneEntries)
                if (entry != null && !string.IsNullOrWhiteSpace(entry.sceneName)) yield return "scene " + entry.sceneName;
        }

        static TerminalCommandResult Execute(string[] args)
        {
            var manager = MySceneManager.Instance;
            if (manager == null) return TerminalCommandResult.Failure("Scene manager is unavailable.");
            if (args.Length == 0) return TerminalCommandResult.Failure("Usage: scene ls | scene <name>");
            string name = string.Join(" ", args);
            if (name.Equals("ls", StringComparison.OrdinalIgnoreCase))
                return TerminalCommandResult.Success(string.Join("\n", manager.SceneEntries.Where(e => e != null)
                    .Select(e => $"{e.displayName} → {e.sceneName}")));
            if (!Application.CanStreamedLevelBeLoaded(name))
                return TerminalCommandResult.Failure("Scene is unavailable: " + name);
            manager.LoadScene(name);
            return TerminalCommandResult.Success("Loading " + name);
        }
    }
}
#endif
