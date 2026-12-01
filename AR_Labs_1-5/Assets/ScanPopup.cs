using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

[RequireComponent(typeof(CanvasGroup))]
public class ScanPopup : MonoBehaviour
{
    [SerializeField] private ARPlaneManager planeManager;
    [SerializeField] private float fadeSpeed = 4f;
    [SerializeField] private float showAgainDelay = 1.5f;

    private CanvasGroup canvasGroup;
    private bool hadPlanes;
    private bool closedByUser;
    private float noPlanesTime;

    public bool HasPlanes { get; private set; }

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        canvasGroup.alpha = 1f;
    }

    private void Update()
    {
        HasPlanes = CountTrackedPlanes() > 0;

        if (HasPlanes)
        {
            noPlanesTime = 0f;
            hadPlanes = true;
        }
        else
        {
            noPlanesTime += Time.deltaTime;
            if (hadPlanes && noPlanesTime >= showAgainDelay)
            {
                hadPlanes = false;
                closedByUser = false;
            }
        }

        bool shouldShow = !HasPlanes && !hadPlanes && !closedByUser;
        float targetAlpha = shouldShow ? 1f : 0f;

        canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, targetAlpha, fadeSpeed * Time.deltaTime);
        canvasGroup.blocksRaycasts = shouldShow;
        canvasGroup.interactable = shouldShow;
    }

    public void Close()
    {
        closedByUser = true;
    }

    private int CountTrackedPlanes()
    {
        if (planeManager == null) return 0;

        int count = 0;
        foreach (ARPlane plane in planeManager.trackables)
        {
            if (plane.trackingState == TrackingState.Tracking) count++;
        }
        return count;
    }
}
