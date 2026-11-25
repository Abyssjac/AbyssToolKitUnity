using System;
using System.Collections;
using JackyUIEssential;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Abyss.Audio.Tests
{
    public sealed class UiButtonClickRelayTests
    {
        private GameObject root, eventSystemObject;
        private Button button;
        private int clicks;
        private Action<Button> callback;
        [SetUp]
        public void Setup()
        {
            clicks = 0;
            eventSystemObject = null;
            root = new GameObject("UI click test", typeof(RectTransform), typeof(Button));
            button = root.GetComponent<Button>();
            if (EventSystem.current == null) eventSystemObject = new GameObject("Test EventSystem", typeof(EventSystem));
            callback = _ => clicks++;
            UiButtonClickRelay.Clicked += callback;
        }
        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            UiButtonClickRelay.Clicked -= callback;
            UnityEngine.Object.Destroy(root);
            if (eventSystemObject != null) UnityEngine.Object.Destroy(eventSystemObject);
            yield return null;
        }
        [Test]
        public void RepeatedEnsureRegistersExactlyOnce()
        {
            UiButtonClickRelay.Ensure(button); UiButtonClickRelay.Ensure(button); UiButtonClickRelay.Ensure(button);
            button.onClick.Invoke(); Assert.AreEqual(1, clicks);
            Assert.AreEqual(1, root.GetComponents<UiButtonClickRelay>().Length);
        }
        [Test]
        public void PooledButtonReactivationDoesNotDuplicateNotifications()
        {
            UiButtonClickRelay.Ensure(button);
            for (int i = 0; i < 4; i++) { root.SetActive(false); root.SetActive(true); button.onClick.Invoke(); }
            Assert.AreEqual(4, clicks);
        }
        [Test]
        public void ClickStillReportsWhenEarlierBusinessListenerClosesPanel()
        {
            button.onClick.AddListener(() => root.SetActive(false));
            UiButtonClickRelay.Ensure(button);
            button.onClick.Invoke();
            Assert.IsFalse(root.activeSelf); Assert.AreEqual(1, clicks);
        }
        [Test]
        public void DisabledButtonAndRightClickDoNotReport()
        {
            UiButtonClickRelay.Ensure(button);
            var data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right };
            button.OnPointerClick(data); Assert.AreEqual(0, clicks);
            data.button = PointerEventData.InputButton.Left;
            button.interactable = false; button.OnPointerClick(data); button.OnSubmit(new BaseEventData(EventSystem.current));
            Assert.AreEqual(0, clicks);
        }
        [Test]
        public void MouseClickAndKeyboardSubmitEachReportOnce()
        {
            UiButtonClickRelay.Ensure(button);
            button.OnPointerClick(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left });
            button.OnSubmit(new BaseEventData(EventSystem.current));
            Assert.AreEqual(2, clicks);
        }
        [Test]
        public void InitiallyInactivePrefabButtonBindsWhenEnabled()
        {
            root.SetActive(false); UiButtonClickRelay.Ensure(button);
            root.SetActive(true); button.onClick.Invoke(); Assert.AreEqual(1, clicks);
        }
    }
}
