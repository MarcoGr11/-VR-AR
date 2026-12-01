using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class PlacementIndicator : MonoBehaviour
{
    [SerializeField] private ARRaycastManager raycastManager;
    [SerializeField] private Camera arCamera;
    [SerializeField] private GameObject indicatorPrefab;

    private static readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();
    private GameObject indicator;

    public bool IsValid { get; private set; }
    public Pose PlacementPose { get; private set; }

    private void Awake()
    {
        if (raycastManager == null) raycastManager = GetComponent<ARRaycastManager>();
        if (arCamera == null) arCamera = Camera.main;

        if (indicatorPrefab != null)
        {
            indicator = Instantiate(indicatorPrefab);
            indicator.SetActive(false);
        }
    }

    private void Update()
    {
        Vector2 screenCenter = new Vector2(Screen.width / 2f, Screen.height / 2f);
        IsValid = raycastManager != null
                  && raycastManager.Raycast(screenCenter, hits, TrackableType.PlaneWithinPolygon);

        if (IsValid)
        {
            Pose hitPose = hits[0].pose;
            Vector3 forward = arCamera.transform.forward;
            forward.y = 0f;
            Quaternion rotation = forward.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(forward)
                : hitPose.rotation;
            PlacementPose = new Pose(hitPose.position, rotation);
        }

        if (indicator != null)
        {
            indicator.SetActive(IsValid);
            if (IsValid)
                indicator.transform.SetPositionAndRotation(PlacementPose.position, PlacementPose.rotation);
        }
    }
}
