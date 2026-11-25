using System;
using System.Collections.Generic;
using Abyss.Audio;
using JackyUIEssential;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.Audio.Tests
{
    public sealed class UiFeedbackTests
    {
        private GameObject root;
        private Button button;
        private readonly List<UiFeedbackRequest> received = new();
        private Action<UiFeedbackRequest> listener;
        [SetUp] public void Setup()
        {
            received.Clear(); root = new GameObject("Semantic UI test",typeof(RectTransform),typeof(Button));
            button=root.GetComponent<Button>(); listener=request=>received.Add(request); UiFeedback.Requested+=listener;
        }
        [TearDown] public void Cleanup()
        {
            UiFeedback.Requested-=listener; UnityEngine.Object.DestroyImmediate(root);
        }
        [Test] public void UnconfiguredButtonIsSilent()
        {
            UiButtonClickRelay.Ensure(button); button.onClick.Invoke(); Assert.IsEmpty(received);
        }
        [Test] public void AuthoredOrdinaryClickReportsItsRoleAndSource()
        {
            UiButtonClickRelay.Configure(button,UiFeedbackKind.Click,UiFeedbackTrigger.OnClick);
            button.onClick.Invoke(); Assert.AreEqual(1,received.Count);
            Assert.AreEqual(UiFeedbackKind.Click,received[0].Kind); Assert.AreSame(button,received[0].Source);
        }
        [Test] public void BusinessButtonDoesNotReportUnsuccessfulOrRepeatedSelection()
        {
            UiButtonClickRelay.Configure(button,UiFeedbackKind.Select,UiFeedbackTrigger.BusinessEvent);
            button.onClick.AddListener(()=>UiButtonClickRelay.InvokeAction(button,()=>{}));
            button.onClick.Invoke(); Assert.IsEmpty(received);
        }
        [Test] public void NestedSelectionAndPanelCloseProduceOneSelection()
        {
            using(UiFeedback.BeginOperation(button))
            {
                using(UiFeedback.BeginOperation()) UiFeedback.Emit(UiFeedbackKind.PanelClose);
                UiFeedback.Emit(UiFeedbackKind.Select); Assert.IsEmpty(received);
            }
            Assert.AreEqual(1,received.Count); Assert.AreEqual(UiFeedbackKind.Select,received[0].Kind);
        }
        [Test] public void WarningWinsOverConfirmAndAutomaticClick()
        {
            UiButtonClickRelay.Configure(button,UiFeedbackKind.Click,UiFeedbackTrigger.AfterAction);
            UiButtonClickRelay.InvokeAction(button,()=>{UiFeedback.Emit(UiFeedbackKind.Warning);UiFeedback.Emit(UiFeedbackKind.Confirm);});
            Assert.AreEqual(1,received.Count); Assert.AreEqual(UiFeedbackKind.Warning,received[0].Kind);
        }
        [Test] public void SavedAndClosedProduceOnlySuccessfulSaveFeedback()
        {
            using(UiFeedback.BeginOperation())
            {UiFeedback.Emit(UiFeedbackKind.SaveComplete);UiFeedback.Emit(UiFeedbackKind.PanelClose);UiFeedback.Emit(UiFeedbackKind.Confirm);}
            Assert.AreEqual(1,received.Count);Assert.AreEqual(UiFeedbackKind.SaveComplete,received[0].Kind);
        }
        [Test] public void CancelReplacesPopupCloseFeedback()
        {
            using(UiFeedback.BeginOperation()){UiFeedback.Emit(UiFeedbackKind.Cancel);UiFeedback.Emit(UiFeedbackKind.PanelClose);}
            Assert.AreEqual(1,received.Count);Assert.AreEqual(UiFeedbackKind.Cancel,received[0].Kind);
        }
        [Test] public void OverrideAppliesOnlyToMatchingBusinessRole()
        {
            var cue=ScriptableObject.CreateInstance<SfxCue>();
            try
            {
                var relay=UiButtonClickRelay.Configure(button,UiFeedbackKind.Confirm,UiFeedbackTrigger.BusinessEvent);
                typeof(UiButtonClickRelay).GetField("overrideCue",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(relay,cue);
                UiButtonClickRelay.InvokeAction(button,()=>UiFeedback.Emit(UiFeedbackKind.Confirm));
                UiButtonClickRelay.InvokeAction(button,()=>UiFeedback.Emit(UiFeedbackKind.Warning));
                Assert.AreSame(cue,received[0].OverrideCue);Assert.IsNull(received[1].OverrideCue);
            }
            finally{UnityEngine.Object.DestroyImmediate(cue);}
        }
        [Test] public void InnerSourceRestoresOuterSource()
        {
            var other=new GameObject("Other",typeof(RectTransform),typeof(Button));
            try
            {
                using(UiFeedback.BeginOperation(button))
                {
                    using(UiFeedback.BeginOperation(other.GetComponent<Button>())) UiFeedback.Emit(UiFeedbackKind.Click);
                    UiFeedback.Emit(UiFeedbackKind.Confirm);
                }
                Assert.AreSame(button,received[0].Source);
            }finally{UnityEngine.Object.DestroyImmediate(other);}
        }
        [Test] public void IndependentActionsInSameFrameEachProduceFeedback()
        {
            using(UiFeedback.BeginOperation())UiFeedback.Emit(UiFeedbackKind.Select);
            using(UiFeedback.BeginOperation())UiFeedback.Emit(UiFeedbackKind.Select);
            Assert.AreEqual(2,received.Count);
        }
        [Test] public void ButtonOptOutAlsoSuppressesBusinessFeedback()
        {
            var relay=UiButtonClickRelay.Configure(button,UiFeedbackKind.Confirm,UiFeedbackTrigger.BusinessEvent);
            typeof(UiButtonClickRelay).GetField("emitClicks",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(relay,false);
            UiButtonClickRelay.InvokeAction(button,()=>UiFeedback.Emit(UiFeedbackKind.Confirm));
            Assert.IsEmpty(received);
        }
        [Test] public void ExceptionDoesNotLeakOperationScope()
        {
            Assert.Throws<InvalidOperationException>(()=>{using(UiFeedback.BeginOperation())throw new InvalidOperationException();});
            UiFeedback.Emit(UiFeedbackKind.Click); Assert.AreEqual(1,received.Count);
        }
    }
}
