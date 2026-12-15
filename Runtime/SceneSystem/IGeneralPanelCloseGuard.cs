/// <summary>Optional veto used by editors to resolve unsaved drafts before the UI stack changes.</summary>
public interface IGeneralPanelCloseGuard
{
    bool CanClosePanel();
}
