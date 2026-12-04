using UnityEngine;
using UnityEngine.UIElements;

// Base for UI driven by a PanelRenderer (the component that replaced UIDocument).
//
// PanelRenderer has no rootVisualElement property: the tree is handed over through
// RegisterUIReloadCallback, which calls back straight away when the panel is already
// built, and again every time it is rebuilt - re-enabled, or the UXML/USS edited during
// Play. Subclasses re-query their elements in OnUIReloaded and push their state back on.
[RequireComponent(typeof(PanelRenderer))]
public abstract class PanelView : MonoBehaviour
{
    private PanelRenderer panelRenderer;
    private PanelRenderer.UIReloadCallback reloadCallback;

    // Null until the panel has built its tree.
    protected VisualElement Root { get; private set; }

    protected virtual void Awake()
    {
        panelRenderer = GetComponent<PanelRenderer>();
        reloadCallback = HandleReload;
    }

    protected virtual void OnEnable()
    {
        panelRenderer.RegisterUIReloadCallback(reloadCallback);
    }

    protected virtual void OnDisable()
    {
        panelRenderer.UnregisterUIReloadCallback(reloadCallback);
        Root = null;
    }

    protected abstract void OnUIReloaded(VisualElement root);

    void HandleReload(PanelRenderer source, VisualElement root)
    {
        Root = root;
        OnUIReloaded(root);
    }
}
