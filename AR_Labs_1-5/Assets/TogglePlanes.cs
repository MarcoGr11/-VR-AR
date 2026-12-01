using UnityEngine;
using UnityEngine.XR.ARFoundation;

public class TogglePlanes : MonoBehaviour
{
    public ARPlaneManager planeManager;
    private bool planesVisible = true;

    public void OnToggleButtonPressed()
    {
        planesVisible = !planesVisible;

        planeManager.enabled = planesVisible;

        foreach (var plane in planeManager.trackables)
        {
            plane.gameObject.SetActive(planesVisible);
        }
    }
}
