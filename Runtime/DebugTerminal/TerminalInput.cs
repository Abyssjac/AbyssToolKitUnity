#if UNITY_EDITOR || ABYSS_TERMINAL_PLAYER
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace Abyss.Terminal
{
    [RequireComponent(typeof(TerminalManager), typeof(TerminalUI)), DisallowMultipleComponent]
    public class TerminalInput : MonoBehaviour
    {
        [SerializeField] Key toggleKey = Key.Backquote;
        public Func<bool> MayOpen { get; set; }
        TerminalManager manager;
        TerminalUI view;
        GameObject temporaryEvents;

        protected virtual void OnEnable()
        {
            manager = GetComponent<TerminalManager>();
            view = GetComponent<TerminalUI>();
            manager.OpenChanged += HandleOpen;
            SceneManager.sceneLoaded += SceneLoaded;
            if (manager.IsOpen) HandleOpen(true);
        }

        void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) manager.SetOpen(false);
        }

        void HandleOpen(bool open)
        {
            if (!open)
            {
                if (temporaryEvents != null)
                {
                    temporaryEvents.SetActive(false);
                    Destroy(temporaryEvents);
                    temporaryEvents = null;
                }
                return;
            }
            if (EventSystem.current == null && temporaryEvents == null)
                temporaryEvents = new GameObject("Terminal EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        protected virtual void OnDisable()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            if (manager != null) manager.OpenChanged -= HandleOpen;
            HandleOpen(false);
        }

        protected virtual void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && toggleKey != Key.None && keyboard[toggleKey].wasPressedThisFrame)
            {
                if (manager.IsOpen || MayOpen == null || MayOpen()) manager.SetOpen(!manager.IsOpen);
                return;
            }
            if (!manager.IsOpen) return;
            if (keyboard?.escapeKey.wasPressedThisFrame == true || Gamepad.current?.buttonEast.wasPressedThisFrame == true)
            {
                manager.SetOpen(false);
                return;
            }
            if (keyboard == null || !view.CommandInputFocused) return;
            if (keyboard.upArrowKey.wasPressedThisFrame) view.MoveSelection(-1);
            else if (keyboard.downArrowKey.wasPressedThisFrame) view.MoveSelection(1);
            else if (keyboard.tabKey.wasPressedThisFrame) view.AcceptHighlightedSuggestion();
        }
    }
}
#endif
