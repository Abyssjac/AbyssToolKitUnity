using System;
using Abyss.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace JackyUIEssential
{
    /// <summary>Explicit button feedback. BusinessEvent actions emit only after a real outcome.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class UiButtonClickRelay : MonoBehaviour
    {
        public static event Action<Button> Clicked;
        [Tooltip("Disable all feedback originating from this button.")]
        [SerializeField] private bool emitClicks = true;
        [Tooltip("None keeps an unconfigured button silent. Use a semantic role for authored buttons.")]
        [SerializeField] private UiFeedbackKind feedback = UiFeedbackKind.None;
        [Tooltip("OnClick: simple authored button. AfterAction: InvokeAction emits after success. BusinessEvent: owner emits the actual outcome.")]
        [SerializeField] private UiFeedbackTrigger trigger = UiFeedbackTrigger.OnClick;
        [Tooltip("Optional sound for this button's configured role; warnings and other outcomes still use the project profile.")]
        [SerializeField] private SfxCue overrideCue;
        public bool EmitFeedback => emitClicks;
        public UiFeedbackKind Feedback => feedback;
        public UiFeedbackTrigger Trigger => trigger;
        public SfxCue OverrideCue => overrideCue;
        public static UiButtonClickRelay Configure(Button button, UiFeedbackKind kind, UiFeedbackTrigger mode)
        {
            var relay = Ensure(button);
            if (relay != null) { relay.feedback = kind; relay.trigger = mode; }
            return relay;
        }
        public static void InvokeAction(Button button, Action action)
        {
            using (UiFeedback.BeginOperation(button))
            {
                action?.Invoke();
                var relay = button != null ? button.GetComponent<UiButtonClickRelay>() : null;
                if (relay != null && relay.emitClicks && relay.trigger == UiFeedbackTrigger.AfterAction)
                    UiFeedback.Emit(relay.feedback, button);
            }
        }
        private Button button;
        private bool bound;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Clicked = null;

        public static UiButtonClickRelay Ensure(Button button)
        {
            if (button == null) return null;
            var relay = button.GetComponent<UiButtonClickRelay>();
            if (relay == null) relay = button.gameObject.AddComponent<UiButtonClickRelay>();
            if (relay.isActiveAndEnabled) relay.Bind();
            return relay;
        }
        private void OnEnable() => Bind();
        private void Bind()
        {
            if (bound) return;
            button = GetComponent<Button>();
            if (button == null) return;
            button.onClick.AddListener(ReportClick); bound = true;
        }
        private void ReportClick()
        {
            // Do not recheck active/interactable here: an earlier listener may have just closed
            // the panel. The Button has already accepted this activation before invoking onClick.
            if (!emitClicks) return;
            Clicked?.Invoke(button);
            if (trigger == UiFeedbackTrigger.OnClick) UiFeedback.Emit(feedback, button);
        }
        private void Unbind()
        {
            if (bound && button != null) button.onClick.RemoveListener(ReportClick);
            bound = false;
        }
        private void OnDisable() => Unbind();
        private void OnDestroy() => Unbind();
    }
}
