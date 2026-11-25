using System;
using Abyss.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace JackyUIEssential
{
    // Interaction roles, not project content IDs.
    public enum UiFeedbackKind { None, Click, Select, Confirm, Cancel, PanelOpen, PanelClose, SaveComplete, Warning }
    public enum UiFeedbackTrigger { OnClick, AfterAction, BusinessEvent }
    public readonly struct UiFeedbackRequest
    {
        public readonly UiFeedbackKind Kind;
        public readonly Button Source;
        public readonly SfxCue OverrideCue;
        internal UiFeedbackRequest(UiFeedbackKind kind, Button source)
        {
            Kind = kind; Source = source;
            var relay = source != null ? source.GetComponent<UiButtonClickRelay>() : null;
            OverrideCue = relay != null && relay.Feedback == kind ? relay.OverrideCue : null;
        }
    }
    /// <summary>Synchronous interaction scopes coalesce nested feedback. No scene scanning or frame-based deduplication.</summary>
    public static class UiFeedback
    {
        public static event Action<UiFeedbackRequest> Requested;
        private sealed class Context
        {
            internal Button source;
            internal UiFeedbackRequest pending;
            internal int priority;
        }
        private static Context current;
        private sealed class Scope : IDisposable
        {
            private readonly Context context;
            private readonly Button previous;
            private readonly bool owner;
            private bool disposed;
            internal Scope(Button source)
            {
                owner = current == null;
                context = current ?? (current = new Context());
                previous = context.source;
                if (source != null) context.source = source;
            }
            public void Dispose()
            {
                if (disposed) return; disposed = true;
                context.source = previous;
                if (!owner) return;
                current = null;
                if (context.priority > 0) Requested?.Invoke(context.pending);
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Requested = null; current = null; }
        public static IDisposable BeginOperation(Button source = null) => new Scope(source);
        public static void Emit(UiFeedbackKind kind, Button source = null)
        {
            if (kind == UiFeedbackKind.None) return;
            source = source != null ? source : current?.source;
            var relay = source != null ? source.GetComponent<UiButtonClickRelay>() : null;
            if (relay != null && !relay.EmitFeedback) return;
            var request = new UiFeedbackRequest(kind, source);
            if (current == null) { Requested?.Invoke(request); return; }
            int priority = Priority(kind);
            if (priority >= current.priority) { current.priority = priority; current.pending = request; }
        }
        private static int Priority(UiFeedbackKind kind) => kind switch
        {
            UiFeedbackKind.Warning => 100, UiFeedbackKind.SaveComplete => 90,
            UiFeedbackKind.Confirm or UiFeedbackKind.Cancel => 80, UiFeedbackKind.Select => 60,
            UiFeedbackKind.PanelOpen or UiFeedbackKind.PanelClose => 40, UiFeedbackKind.Click => 10, _ => 0
        };
    }
}
