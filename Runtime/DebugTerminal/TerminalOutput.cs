#if UNITY_EDITOR || ABYSS_TERMINAL_PLAYER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Abyss.Terminal
{
    public sealed class TerminalLogEntry
    {
        public long Id { get; }
        public DateTime Time { get; }
        public LogType Type { get; }
        public string Message { get; }
        public string StackTrace { get; }
        public bool IsCommand { get; }
        public bool IsResult { get; }
        public bool Succeeded { get; }
        public bool IsError => Type == LogType.Error || Type == LogType.Exception || Type == LogType.Assert;
        internal TerminalLogEntry(long id, DateTime time, LogType type, string message, string stack, bool command, bool result = false, bool succeeded = false)
        { Id = id; Time = time; Type = type; Message = message; StackTrace = stack; IsCommand = command; IsResult = result; Succeeded = succeeded; }
        public string Details => Time.ToString("HH:mm:ss.fff") + " [" + (IsCommand ? "Command" : IsResult ? "Result" : Type.ToString()) + "] " + Message +
            (string.IsNullOrEmpty(StackTrace) ? "" : "\n" + StackTrace);
    }

    /// <summary>Bounded in-memory Unity log capture. Threaded callbacks only enqueue; events run on the main thread.</summary>
    [DefaultExecutionOrder(-600), DisallowMultipleComponent]
    public sealed class TerminalOutput : MonoBehaviour
    {
        [Range(1, 2000)] public int maximumEntries = 500;
        [Range(256, 32768)] public int maximumMessageCharacters = 8192;
        public IReadOnlyList<TerminalLogEntry> Entries => entries;
        public int DroppedMessages { get { lock (gate) return dropped; } }
        public event Action Changed;
        readonly object gate = new object();
        readonly Queue<Pending> incoming = new Queue<Pending>();
        readonly List<TerminalLogEntry> entries = new List<TerminalLogEntry>();
        int dropped; long sequence;
        sealed class Pending { public DateTime time; public LogType type; public string message, stack; public bool command, result, succeeded; }

        void OnEnable() { Application.logMessageReceivedThreaded += Capture; }
        void OnDisable() { Application.logMessageReceivedThreaded -= Capture; }
        void OnDestroy() { Changed = null; }
        void Update() { Flush(); }
        [ThreadStatic] static bool mirroringResult;
        void Capture(string message, string stack, LogType type) { if (!mirroringResult) Enqueue(message, stack, type, false); }
        public void WriteResult(string message, bool succeeded)
        {
            Enqueue(message, "", succeeded ? LogType.Log : LogType.Warning, false, true, succeeded);
            // Mirror to Unity Console once, without capturing the same result twice.
            mirroringResult = true;
            try { if (succeeded) Debug.Log(message); else Debug.LogWarning(message); }
            finally { mirroringResult = false; }
        }
        public void WriteCommand(string command) { Enqueue(command, "", LogType.Log, true); }

        void Enqueue(string message, string stack, LogType type, bool command, bool result = false, bool succeeded = false)
        {
            int limit = Math.Max(256, Math.Min(32768, maximumMessageCharacters));
            message = message ?? ""; stack = stack ?? "";
            if (!command && !result && message.Length > limit) message = message.Substring(0, limit) + " [truncated]";
            if (stack.Length > limit) stack = stack.Substring(0, limit) + " [truncated]";
            var item = new Pending { time = DateTime.Now, message = message, stack = stack, type = type, command = command, result = result, succeeded = succeeded };
            lock (gate)
            {
                int capacity = Math.Max(2, Math.Min(4000, maximumEntries * 2));
                while (incoming.Count >= capacity) { incoming.Dequeue(); dropped++; }
                incoming.Enqueue(item);
            }
        }

        /// <summary>Call on the main thread only, including from deterministic verification tools.</summary>
        public void Flush()
        {
            bool changed = false;
            lock (gate)
            {
                while (incoming.Count > 0)
                {
                    var item = incoming.Dequeue();
                    entries.Add(new TerminalLogEntry(++sequence, item.time, item.type, item.message, item.stack, item.command, item.result, item.succeeded));
                    changed = true;
                }
            }
            int limit = Math.Max(1, Math.Min(2000, maximumEntries));
            if (entries.Count > limit) { entries.RemoveRange(0, entries.Count - limit); changed = true; }
            if (changed) Changed?.Invoke();
        }

        public void Clear()
        {
            lock (gate) { incoming.Clear(); dropped = 0; }
            entries.Clear(); Changed?.Invoke();
        }
    }
}
#endif
