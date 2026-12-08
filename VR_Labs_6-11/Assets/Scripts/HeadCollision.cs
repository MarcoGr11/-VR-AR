using UnityEngine;

// Keeps the camera out of walls. Leaning into a wall in the headset, or moving the HMD with WASD in the
// simulator, moves the camera without the Character Controller; when that happens the whole rig is pushed back.
public class HeadCollision : MonoBehaviour
{
    [SerializeField] Transform head;
    [SerializeField] CharacterController body;
    [SerializeField] float headRadius = 0.15f;
    [SerializeField] LayerMask walls = 1; // Default

    static readonly RaycastHit[] s_Hits = new RaycastHit[8];

    void LateUpdate()
    {
        Vector3 from = body.transform.TransformPoint(body.center);
        from.y = head.position.y;
        Vector3 toHead = head.position - from;
        float distance = toHead.magnitude;
        if (distance < 0.001f)
            return;

        Vector3 direction = toHead / distance;
        int count = Physics.SphereCastNonAlloc(from, headRadius, direction, s_Hits, distance, walls, QueryTriggerInteraction.Ignore);
        float nearest = distance;
        for (int i = 0; i < count; i++)
        {
            // Only static geometry stops the head: grabbable props and the held item have rigidbodies.
            if (s_Hits[i].rigidbody == null && s_Hits[i].distance > 0f && s_Hits[i].distance < nearest)
                nearest = s_Hits[i].distance;
        }

        if (nearest < distance)
            transform.position -= direction * (distance - nearest);
    }
}
