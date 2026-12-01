using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// A held prop must not stop the player: a Character Controller is blocked by any collider, including the one in hand.
[RequireComponent(typeof(CharacterController))]
public class BodyIgnoresGrabbables : MonoBehaviour
{
    void Start()
    {
        var body = GetComponent<CharacterController>();
        foreach (var grab in FindObjectsByType<XRGrabInteractable>())
            foreach (var c in grab.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(body, c);
    }
}
