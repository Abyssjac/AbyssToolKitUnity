using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Singleton UI manager that centralises all panel open/close logic and keyboard input routing.
/// Place on a DontDestroyOnLoad GameObject alongside other persistent managers.
///
/// Responsibilities:
///   - Maintain a stack of currently open <see cref="IGeneralPanelOwner"/> panels.
///   - Route Escape key to the correct panel (close top of stack, or open fallback if stack is empty).
///   - Allow external systems (e.g. BuildManager) to temporarily block UI input during
///     non-interruptible operations such as active placement or move actions.
/// </summary>
public class AllUIManager : MonoBehaviour
{
    public static AllUIManager Instance { get; private set; }

    [Header("Input")]
    [SerializeField] private KeyCode escapeKey = KeyCode.Escape;

    [Header("Debug")]
    [SerializeField] private bool debugEnabled;

    /// <summary>Raised immediately before a panel owner's open callback is invoked.</summary>
    public event Action<IGeneralPanelOwner, PanelOpenType> OnPanelOpenRequested;

    /// <summary>Raised immediately after a panel owner's open callback is invoked.</summary>
    public event Action<IGeneralPanelOwner, PanelOpenType> OnPanelOpened;

    /// <summary>Raised immediately before a panel owner's close callback is invoked.</summary>
    public event Action<IGeneralPanelOwner> OnPanelCloseRequested;

    /// <summary>Raised immediately after a panel owner's close callback is invoked.</summary>
    public event Action<IGeneralPanelOwner> OnPanelClosed;

    /// <summary>
    /// When false, Escape key input is suppressed.
    /// Set to false by systems such as BuildManager during Placing / Moving states.
    /// </summary>
    public bool IsUIInputEnabled { get; private set; } = true;

    private readonly Stack<PanelStackEntry> _panelStack = new Stack<PanelStackEntry>();

    /// <summary>
    /// Panel that opens when Escape is pressed and the stack is empty (e.g. UISettingPanel).
    /// Register with <see cref="RegisterFallbackPanel"/>.
    /// </summary>
    private IGeneralPanelOwner _fallbackPanel;

    private sealed class PanelStackEntry
    {
        public PanelStackEntry(IGeneralPanelOwner owner, PanelOpenType openType)
        {
            Owner = owner;
            OpenType = openType;
        }

        public IGeneralPanelOwner Owner { get; }
        public PanelOpenType OpenType { get; }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(MyGameSystem.Owns(this) ? (UnityEngine.Object)this : gameObject);
            return;
        }
        Instance = this;
        if (!MyGameSystem.Owns(this)) DontDestroyOnLoad(gameObject);
    }

    private void Update()
    {
        if (!IsUIInputEnabled) return;

        if (AbyssKeyboardInput.GetKeyDown(escapeKey))
            HandleEscape();
    }

    /// <summary>
    /// Register a panel as the fallback. The fallback opens when Escape is pressed
    /// and the panel stack is empty. Typically used by UISettingPanel.
    /// </summary>
    public void RegisterFallbackPanel(IGeneralPanelOwner panel)
    {
        _fallbackPanel = panel;

        if (debugEnabled)
            Debug.Log($"[AllUIManager] Fallback panel registered: {panel}");
    }

    /// <summary>
    /// Request to open a panel. The <paramref name="openType"/> determines how existing
    /// open panels are handled.
    /// </summary>
    /// <param name="requester">The panel owner requesting to open.</param>
    /// <param name="openType">
    /// <see cref="PanelOpenType.Stack"/>: suspends the current top panel and restores it on close.
    /// <see cref="PanelOpenType.Override"/>: closes all open panels before opening this one.
    /// <see cref="PanelOpenType.Overlay"/>: opens above the current panel without closing it.
    /// </param>
    public void RequestOpen(IGeneralPanelOwner requester, PanelOpenType openType)
    {
        if (requester == null) return;

        // If this panel is already the active top of the stack, do nothing.
        if (_panelStack.Count > 0 && _panelStack.Peek().Owner == requester) return;

        if (openType == PanelOpenType.Override)
        {
            foreach (var panel in _panelStack) if (!CanClose(panel.Owner)) return;
        }
        else if (openType == PanelOpenType.Stack && _panelStack.Count > 0 && !CanClose(_panelStack.Peek().Owner)) return;
        if (openType == PanelOpenType.Override)
        {
            CloseAllPanels();
        }
        else if (openType == PanelOpenType.Stack)
        {
            if (_panelStack.Count > 0)
                InvokeClose(_panelStack.Peek().Owner);
        }
        // Overlay intentionally keeps the current top panel open.

        _panelStack.Push(new PanelStackEntry(requester, openType));
        InvokeOpen(requester, openType);

        if (debugEnabled)
            Debug.Log($"[AllUIManager] Opened ({openType}): {requester}. Stack depth: {_panelStack.Count}");
    }

    /// <summary>
    /// Request to close a specific panel. Only acts if the panel is the current top of stack.
    /// Use this for programmatic closes (e.g. a Close button), not for Escape handling.
    /// </summary>
    public void RequestClose(IGeneralPanelOwner requester)
    {
        if (requester == null) return;
        if (_panelStack.Count == 0 || _panelStack.Peek().Owner != requester) return;

        CloseTopPanel();
    }

    /// <summary>Returns whether the given owner exists anywhere in the UI stack.</summary>
    public bool IsPanelOpen(IGeneralPanelOwner owner)
    {
        if (owner == null) return false;

        foreach (PanelStackEntry entry in _panelStack)
        {
            if (entry.Owner == owner)
                return true;
        }

        return false;
    }

    /// <summary>Returns whether the given owner is the current top panel.</summary>
    public bool IsTopPanel(IGeneralPanelOwner owner)
    {
        return owner != null && _panelStack.Count > 0 && _panelStack.Peek().Owner == owner;
    }

    /// <summary>
    /// Enable or disable UI keyboard input processing.
    /// Pass false during non-interruptible states (e.g. BuildManager Placing/Moving).
    /// Pass true when returning to an interruptible state.
    /// </summary>
    public void SetUIInputEnabled(bool enabled)
    {
        IsUIInputEnabled = enabled;

        if (debugEnabled)
            Debug.Log($"[AllUIManager] UI input enabled: {enabled}");
    }

    private void HandleEscape()
    {
        if (_panelStack.Count > 0)
        {
            CloseTopPanel();
        }
        else if (_fallbackPanel != null)
        {
            RequestOpen(_fallbackPanel, PanelOpenType.Override);

            if (debugEnabled)
                Debug.Log($"[AllUIManager] Stack empty - opening fallback: {_fallbackPanel}");
        }
    }

    /// <summary>
    /// Pops the top panel and closes it. Stack-opened panels restore the panel underneath;
    /// overlay-opened panels leave the panel underneath untouched.
    /// </summary>
    private void CloseTopPanel()
    {
        if (_panelStack.Count == 0) return;

        if (!CanClose(_panelStack.Peek().Owner)) return;
        PanelStackEntry top = _panelStack.Pop();
        InvokeClose(top.Owner);

        if (debugEnabled)
            Debug.Log($"[AllUIManager] Closed: {top.Owner}. Stack depth: {_panelStack.Count}");

        if (top.OpenType == PanelOpenType.Stack && _panelStack.Count > 0)
        {
            PanelStackEntry restored = _panelStack.Peek();
            InvokeOpen(restored.Owner, restored.OpenType);

            if (debugEnabled)
                Debug.Log($"[AllUIManager] Restored: {restored.Owner}");
        }
    }

    /// <summary>Close every panel in the stack without restoring any previous panel.</summary>
    private void CloseAllPanels()
    {
        while (_panelStack.Count > 0)
        {
            PanelStackEntry panel = _panelStack.Pop();
            InvokeClose(panel.Owner);

            if (debugEnabled)
                Debug.Log($"[AllUIManager] Override - closed: {panel.Owner}");
        }
    }

    private void InvokeOpen(IGeneralPanelOwner owner, PanelOpenType openType)
    {
        OnPanelOpenRequested?.Invoke(owner, openType);
        owner.OnPanelOpenRequested();
        OnPanelOpened?.Invoke(owner, openType);
    }

    private static bool CanClose(IGeneralPanelOwner owner) => !(owner is IGeneralPanelCloseGuard guard) || guard.CanClosePanel();

    private void InvokeClose(IGeneralPanelOwner owner)
    {
        OnPanelCloseRequested?.Invoke(owner);
        owner.OnPanelCloseRequested();
        OnPanelClosed?.Invoke(owner);
    }
}
