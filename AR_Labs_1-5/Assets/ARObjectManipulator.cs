using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using ETouchPhase = UnityEngine.InputSystem.TouchPhase;

[RequireComponent(typeof(ARRaycastManager))]
public class ARObjectManipulator : MonoBehaviour
{
    [Header("Посилання")]
    [SerializeField] private Camera arCamera;
    [SerializeField] private GameObject objectPrefab;
    [SerializeField] private float spawnYawOffset = 90f;

    [Header("Переміщення")]
    [SerializeField] private float dragThresholdPixels = 15f;

    [Header("Масштабування")]
    [SerializeField] private float minScaleMultiplier = 0.2f;
    [SerializeField] private float maxScaleMultiplier = 5f;

    [Header("Обертання")]
    [SerializeField] private float rotationSpeed = 0.2f;
    [SerializeField, Range(0f, 1f)] private float sameDirectionThreshold = 0.9f;

    [Header("Тап")]
    [SerializeField] private float maxTapDuration = 0.3f;

    [Header("Діагностика")]
    [SerializeField] private bool showDebug = true;

    private ARRaycastManager raycastManager;
    private static readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();
    private static readonly List<RaycastResult> uiHits = new List<RaycastResult>();

    private ARInteractable currentObject;
    private ARInteractable touchedObject;
    private Vector3 dragOffset;
    private bool isDragging;

    private Vector2 touchStartPos;
    private float touchStartTime;
    private bool touchStartedOverUI;
    private bool wasMultiTouch;

    private float previousPinchDistance;

    private int debugTouchCount;
    private string debugLastAction = "-";
    private bool debugPlaneHit;
    private GUIStyle debugStyle;

    private void Awake()
    {
        raycastManager = GetComponent<ARRaycastManager>();
        if (arCamera == null) arCamera = Camera.main;
    }

    private void OnEnable()
    {
        EnhancedTouchSupport.Enable();
    }

    private void OnDisable()
    {
        EnhancedTouchSupport.Disable();
    }

    private void Update()
    {
        var touches = ETouch.activeTouches;
        int count = touches.Count;
        debugTouchCount = count;

        if (count == 0)
        {
            wasMultiTouch = false;
            return;
        }

        if (count == 1 && !wasMultiTouch)
        {
            HandleSingleTouch(touches[0]);
        }
        else if (count >= 2)
        {
            wasMultiTouch = true;
            isDragging = false;
            touchedObject = null;
            HandleTwoFingers(touches[0], touches[1]);
        }
    }

    private void HandleSingleTouch(ETouch touch)
    {
        Vector2 position = touch.screenPosition;

        switch (touch.phase)
        {
            case ETouchPhase.Began:
                touchStartPos = position;
                touchStartTime = Time.time;
                isDragging = false;
                touchedObject = null;

                touchStartedOverUI = IsPointerOverButton(position);
                if (touchStartedOverUI)
                {
                    debugLastAction = "UI button";
                    return;
                }

                touchedObject = RaycastObject(position);
                if (touchedObject != null)
                {
                    currentObject = touchedObject;
                    debugLastAction = "Touched object";

                    dragOffset = Vector3.zero;
                    if (RaycastPlane(position, out Pose startPose))
                    {
                        dragOffset = touchedObject.transform.position - startPose.position;
                        dragOffset.y = 0f;
                    }
                }
                break;

            case ETouchPhase.Moved:
            case ETouchPhase.Stationary:
                if (touchedObject == null) break;

                if (!isDragging && (position - touchStartPos).magnitude > dragThresholdPixels)
                {
                    isDragging = true;
                }

                if (isDragging && RaycastPlane(position, out Pose pose))
                {
                    touchedObject.transform.position = pose.position + dragOffset;
                    debugLastAction = "Dragging";
                }
                break;

            case ETouchPhase.Ended:
                bool isTap = !isDragging
                             && !touchStartedOverUI
                             && Time.time - touchStartTime <= maxTapDuration
                             && (position - touchStartPos).magnitude <= dragThresholdPixels;

                if (isTap)
                {
                    if (touchedObject != null)
                    {
                        touchedObject.RegisterTap();
                        debugLastAction = "Tap on object";
                    }
                    else
                    {
                        PlaceOrMoveObject(position);
                    }
                }

                touchedObject = null;
                isDragging = false;
                break;

            case ETouchPhase.Canceled:
                touchedObject = null;
                isDragging = false;
                break;
        }
    }

    private void PlaceOrMoveObject(Vector2 screenPosition)
    {
        debugPlaneHit = RaycastPlane(screenPosition, out Pose pose);
        if (!debugPlaneHit)
        {
            debugLastAction = "Tap: no plane";
            return;
        }

        if (currentObject == null)
        {
            if (objectPrefab == null)
            {
                debugLastAction = "No prefab assigned";
                return;
            }

            Vector3 toCamera = arCamera.transform.position - pose.position;
            toCamera.y = 0f;
            Quaternion rotation = toCamera.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(toCamera)
                : pose.rotation;
            rotation *= Quaternion.Euler(0f, spawnYawOffset, 0f) * objectPrefab.transform.rotation;

            GameObject spawned = Instantiate(objectPrefab, pose.position, rotation);
            currentObject = spawned.GetComponent<ARInteractable>();
            if (currentObject == null) currentObject = spawned.AddComponent<ARInteractable>();
            debugLastAction = "Spawned";
        }
        else
        {
            currentObject.transform.position = pose.position;
            debugLastAction = "Moved by tap";
        }
    }

    // Newly placed objects become the target of tap-to-move and two-finger gestures.
    public void Select(ARInteractable interactable)
    {
        currentObject = interactable;
    }

    public void DeleteCurrent()
    {
        if (currentObject == null) return;
        Destroy(currentObject.gameObject);
        currentObject = null;
        debugLastAction = "Deleted";
    }

    private void HandleTwoFingers(ETouch touchZero, ETouch touchOne)
    {
        if (currentObject == null) return;

        Vector2 pos0 = touchZero.screenPosition;
        Vector2 pos1 = touchOne.screenPosition;
        float currentDistance = Vector2.Distance(pos0, pos1);

        if (touchZero.phase == ETouchPhase.Began || touchOne.phase == ETouchPhase.Began || previousPinchDistance < 1f)
        {
            previousPinchDistance = currentDistance;
            return;
        }

        if (touchZero.phase != ETouchPhase.Moved && touchOne.phase != ETouchPhase.Moved) return;

        Vector2 delta1 = touchZero.delta;
        Vector2 delta2 = touchOne.delta;
        bool bothMoving = delta1.sqrMagnitude > 0.01f && delta2.sqrMagnitude > 0.01f;

        if (bothMoving && Vector2.Dot(delta1.normalized, delta2.normalized) > sameDirectionThreshold)
        {
            RotateObject((delta1 + delta2) / 2f);
            debugLastAction = "Rotating";
        }
        else
        {
            ScaleObject(currentDistance);
            debugLastAction = "Scaling";
        }

        previousPinchDistance = currentDistance;
    }

    private void ScaleObject(float currentDistance)
    {
        if (previousPinchDistance < 1f) return;

        float scaleFactor = currentDistance / previousPinchDistance;

        Vector3 original = currentObject.OriginalScale;
        float multiplier = currentObject.BaseScale.x / original.x * scaleFactor;
        multiplier = Mathf.Clamp(multiplier, minScaleMultiplier, maxScaleMultiplier);

        currentObject.BaseScale = original * multiplier;
    }

    private void RotateObject(Vector2 averageDelta)
    {
        Transform t = currentObject.transform;

        if (Mathf.Abs(averageDelta.x) >= Mathf.Abs(averageDelta.y))
        {
            t.Rotate(Vector3.up, -averageDelta.x * rotationSpeed, Space.World);
        }
        else
        {
            t.Rotate(arCamera.transform.right, averageDelta.y * rotationSpeed, Space.World);
        }
    }

    private bool RaycastPlane(Vector2 screenPosition, out Pose pose)
    {
        if (raycastManager.Raycast(screenPosition, hits, TrackableType.PlaneWithinPolygon))
        {
            pose = hits[0].pose;
            return true;
        }
        pose = default;
        return false;
    }

    private ARInteractable RaycastObject(Vector2 screenPosition)
    {
        Ray ray = arCamera.ScreenPointToRay(screenPosition);
        RaycastHit[] physicsHits = Physics.RaycastAll(ray, 100f);

        ARInteractable closest = null;
        float closestDistance = float.MaxValue;

        foreach (RaycastHit hit in physicsHits)
        {
            ARInteractable interactable = hit.collider.GetComponentInParent<ARInteractable>();
            if (interactable != null && hit.distance < closestDistance)
            {
                closest = interactable;
                closestDistance = hit.distance;
            }
        }
        return closest;
    }

    private static bool IsPointerOverButton(Vector2 screenPosition)
    {
        if (EventSystem.current == null) return false;

        var data = new PointerEventData(EventSystem.current) { position = screenPosition };
        uiHits.Clear();
        EventSystem.current.RaycastAll(data, uiHits);

        foreach (RaycastResult result in uiHits)
        {
            if (result.gameObject.GetComponentInParent<Selectable>() != null) return true;
            if (result.gameObject.GetComponentInParent<Canvas>() != null) return true;
        }
        return false;
    }

    private void OnGUI()
    {
        if (!showDebug) return;

        if (debugStyle == null)
        {
            debugStyle = new GUIStyle(GUI.skin.label) { fontSize = 36 };
            debugStyle.normal.textColor = Color.yellow;
        }

        string objectName = currentObject != null ? currentObject.name : "none";
        string text =
            $"Touches: {debugTouchCount}\n" +
            $"Object: {objectName}\n" +
            $"Plane under tap: {debugPlaneHit}\n" +
            $"Last action: {debugLastAction}";

        GUI.Label(new Rect(40, 200, Screen.width - 80, 400), text, debugStyle);
    }
}