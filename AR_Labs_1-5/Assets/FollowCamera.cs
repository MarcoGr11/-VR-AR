using System.Collections.Generic;
using UnityEngine;

public class FollowCamera : MonoBehaviour
{
    private static readonly List<FollowCamera> instances = new List<FollowCamera>();

    [Header("Позиція відносно камери")]
    [SerializeField] private Vector3 offset = new Vector3(0f, -0.15f, 1f);

    [Header("Плавність")]
    [SerializeField] private float positionSmoothness = 8f;
    [SerializeField] private float rotationSmoothness = 8f;

    public bool IsFollowing { get; private set; }

    private Transform arCamera;
    private Quaternion relativeRotation;
    private Vector3 localCenter;

    private void OnEnable()
    {
        instances.Add(this);
    }

    private void OnDisable()
    {
        instances.Remove(this);
    }

    private void Start()
    {
        if (Camera.main != null) arCamera = Camera.main.transform;
    }

    public static bool ToggleAll()
    {
        bool anyFollowing = false;
        foreach (FollowCamera instance in instances)
        {
            if (instance.IsFollowing) anyFollowing = true;
        }

        bool target = !anyFollowing;
        foreach (FollowCamera instance in instances)
        {
            instance.SetFollowing(target);
        }
        return target && instances.Count > 0;
    }

    public void SetFollowing(bool follow)
    {
        if (arCamera == null && Camera.main != null) arCamera = Camera.main.transform;
        if (arCamera == null) return;

        IsFollowing = follow;
        if (follow)
        {
            relativeRotation = Quaternion.Inverse(CameraYaw()) * transform.rotation;
            localCenter = CalculateLocalCenter();
        }
    }

    private Vector3 CalculateLocalCenter()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        bool hasBounds = false;
        Bounds bounds = new Bounds(transform.position, Vector3.zero);

        foreach (Renderer r in renderers)
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!hasBounds)
            {
                bounds = r.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }

        return hasBounds ? transform.InverseTransformPoint(bounds.center) : Vector3.zero;
    }

    private Quaternion CameraYaw()
    {
        return Quaternion.Euler(0f, arCamera.eulerAngles.y, 0f);
    }

    private void LateUpdate()
    {
        if (!IsFollowing || arCamera == null) return;

        Vector3 targetPosition = arCamera.position
                                 + arCamera.forward * offset.z
                                 + arCamera.right * offset.x
                                 + arCamera.up * offset.y;

        Quaternion targetRotation = CameraYaw() * relativeRotation;

        float positionT = 1f - Mathf.Exp(-positionSmoothness * Time.deltaTime);
        float rotationT = 1f - Mathf.Exp(-rotationSmoothness * Time.deltaTime);

        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationT);

        Vector3 pivotTarget = targetPosition - transform.TransformVector(localCenter);
        transform.position = Vector3.Lerp(transform.position, pivotTarget, positionT);
    }
}