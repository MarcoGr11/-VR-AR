using UnityEngine;
using UnityEngine.XR.ARFoundation;

// Shows or hides detected planes. Detection keeps running, so placement still works with planes hidden.
public class TogglePlanes : MonoBehaviour
{
    public ARPlaneManager planeManager;
    private bool planesVisible = true;

    private void OnEnable() => planeManager.trackablesChanged.AddListener(OnPlanesChanged);

    private void OnDisable() => planeManager.trackablesChanged.RemoveListener(OnPlanesChanged);

    public void OnToggleButtonPressed()
    {
        planesVisible = !planesVisible;
        foreach (var plane in planeManager.trackables)
            plane.gameObject.SetActive(planesVisible);
    }

    private void OnPlanesChanged(ARTrackablesChangedEventArgs<ARPlane> args)
    {
        foreach (var plane in args.added)
            plane.gameObject.SetActive(planesVisible);
    }
}
