#if UNITY_EDITOR || ABYSS_TERMINAL_PLAYER
using System;
using System.Linq;

namespace Abyss.Terminal
{
    public static class CameraCommands
    {
        public static void Register(TerminalManager terminal) =>
            terminal.RegisterCommand(new TerminalCommand("cam", "cam <mode>", Execute,
                Enum.GetNames(typeof(CameraMode)).Where(n => n != nameof(CameraMode.Empty)).Select(n => "cam " + n).ToArray()));

        static TerminalCommandResult Execute(string[] args)
        {
            if (args.Length != 1 || !Enum.TryParse<CameraMode>(args[0], true, out var mode)
                || mode == CameraMode.Empty || !Enum.IsDefined(typeof(CameraMode), mode))
                return TerminalCommandResult.Failure("Usage: cam <mode>");
            var manager = AllCameraManager.Instance;
            if (manager == null) return TerminalCommandResult.Failure("Camera manager is unavailable.");
            return manager.SwitchCameraMode(mode)
                ? TerminalCommandResult.Success("Switched to " + mode)
                : TerminalCommandResult.Failure("Cannot select camera mode " + mode);
        }
    }
}
#endif
