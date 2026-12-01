using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ObjectSelectionManager : MonoBehaviour
{
    [Serializable]
    public class PlaceableItem
    {
        public string displayName = "Object";
        public GameObject prefab;
        public float scale = 1f;
    }

    [Header("Об'єкти для вибору")]
    [SerializeField] private PlaceableItem[] items;

    [Header("Екран вибору")]
    [SerializeField] private GameObject selectionPanel;

    [Header("Екран камери")]
    [SerializeField] private Button placeButton;
    [SerializeField] private TMP_Text selectedLabel;
    [SerializeField] private PlacementIndicator placementIndicator;
    [SerializeField] private ARObjectManipulator manipulator;
    [SerializeField] private GameObject gestureHint;

    [Header("Розміщення")]
    [SerializeField] private float spawnYawOffset = 90f;
    [SerializeField] private bool makeInteractable = true;

    private int selectedIndex = -1;

    private void Start()
    {
        CloseSelection();
        UpdateLabel();
        if (gestureHint != null) gestureHint.SetActive(false);
    }

    private void Update()
    {
        if (placeButton != null) placeButton.interactable = CanPlace();
    }

    public bool CanPlace()
    {
        bool hasSelection = selectedIndex >= 0 && selectedIndex < items.Length && items[selectedIndex].prefab != null;
        bool hasPlane = placementIndicator != null && placementIndicator.IsValid;
        bool selectionClosed = selectionPanel == null || !selectionPanel.activeSelf;
        return hasSelection && hasPlane && selectionClosed;
    }

    public void OpenSelection()
    {
        if (selectionPanel != null) selectionPanel.SetActive(true);
    }

    public void CloseSelection()
    {
        if (selectionPanel != null) selectionPanel.SetActive(false);
    }

    public void Select(int index)
    {
        if (index < 0 || index >= items.Length) return;
        selectedIndex = index;
        UpdateLabel();
        CloseSelection();
    }

    public void Place()
    {
        if (!CanPlace()) return;

        PlaceableItem item = items[selectedIndex];
        Pose pose = placementIndicator.PlacementPose;
        Quaternion rotation = pose.rotation
                              * Quaternion.Euler(0f, spawnYawOffset, 0f)
                              * item.prefab.transform.rotation;

        GameObject spawned = Instantiate(item.prefab, pose.position, rotation);
        spawned.transform.localScale = item.prefab.transform.localScale * item.scale;

        if (!makeInteractable) return;

        ARInteractable interactable = spawned.GetComponent<ARInteractable>();
        if (interactable == null) interactable = spawned.AddComponent<ARInteractable>();
        if (spawned.GetComponent<FollowCamera>() == null) spawned.AddComponent<FollowCamera>();
        if (manipulator != null) manipulator.Select(interactable);
        if (gestureHint != null) gestureHint.SetActive(true);
    }

    private void UpdateLabel()
    {
        if (selectedLabel == null) return;
        selectedLabel.text = selectedIndex >= 0
            ? $"Обрано: {items[selectedIndex].displayName}"
            : "Об'єкт не обрано";
    }
}
