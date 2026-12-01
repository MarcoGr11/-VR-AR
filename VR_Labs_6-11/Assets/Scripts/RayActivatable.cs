using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Highlights on ray hover; toggles a material and optional lights when the ray selects (grip) or activates (trigger) it.
[RequireComponent(typeof(XRSimpleInteractable))]
public class RayActivatable : MonoBehaviour
{
    public Renderer targetRenderer;
    public Material idleMaterial;
    public Material activeMaterial;
    public Material hoverMaterial;
    public Light[] lights;
    public bool isActive;

    XRSimpleInteractable m_Interactable;

    void Awake() => m_Interactable = GetComponent<XRSimpleInteractable>();

    void OnEnable()
    {
        m_Interactable.hoverEntered.AddListener(OnHoverEntered);
        m_Interactable.hoverExited.AddListener(OnHoverExited);
        m_Interactable.selectEntered.AddListener(OnSelectEntered);
        m_Interactable.activated.AddListener(OnActivated);
    }

    // Removes only this script's listeners, so other components on the object keep theirs.
    void OnDisable()
    {
        m_Interactable.hoverEntered.RemoveListener(OnHoverEntered);
        m_Interactable.hoverExited.RemoveListener(OnHoverExited);
        m_Interactable.selectEntered.RemoveListener(OnSelectEntered);
        m_Interactable.activated.RemoveListener(OnActivated);
    }

    void OnHoverEntered(HoverEnterEventArgs args) => Highlight(true);

    void OnHoverExited(HoverExitEventArgs args) => Highlight(m_Interactable.isHovered);

    void OnSelectEntered(SelectEnterEventArgs args) => Toggle();

    void OnActivated(ActivateEventArgs args) => Toggle();

    public void Highlight(bool on)
    {
        targetRenderer.sharedMaterial = on && hoverMaterial != null ? hoverMaterial : isActive ? activeMaterial : idleMaterial;
    }

    public void Toggle()
    {
        isActive = !isActive;
        targetRenderer.sharedMaterial = isActive ? activeMaterial : idleMaterial;
        foreach (var l in lights)
            l.enabled = !l.enabled;
    }
}
