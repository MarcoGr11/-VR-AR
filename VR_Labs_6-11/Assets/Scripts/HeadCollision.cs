using UnityEngine;

// Keeps the camera out of walls. Leaning into a wall in the headset, or moving the HMD with WASD in the simulator,
// moves the camera without the Character Controller, and the body transformer then puts the body under the head,
// on the other side of the wall. Here the head's own movement inside the rig is swept against static geometry,
// and the rig is pushed back by the part that went into a wall. Locomotion and turning move the rig itself and
// are left to the Character Controller.
public class HeadCollision : MonoBehaviour
{
    [SerializeField] Transform head;
    [SerializeField] float headRadius = 0.15f;
    [SerializeField] LayerMask walls = 1; // Default

    const float k_Skin = 0.01f;
    static readonly RaycastHit[] s_Hits = new RaycastHit[8];
    Vector3 m_LastHeadLocal;

    void OnEnable() => m_LastHeadLocal = transform.InverseTransformPoint(head.position);

    void LateUpdate()
    {
        Vector3 from = transform.TransformPoint(m_LastHeadLocal);
        Vector3 move = head.position - from;
        float distance = move.magnitude;
        if (distance > 0.0001f)
        {
            Vector3 direction = move / distance;
            int count = Physics.SphereCastNonAlloc(from, headRadius, direction, s_Hits, distance + k_Skin, walls, QueryTriggerInteraction.Ignore);
            float allowed = distance;
            for (int i = 0; i < count; i++)
            {
                // Only static geometry stops the head: grabbable props and the held item have rigidbodies.
                if (s_Hits[i].rigidbody == null && s_Hits[i].distance > 0f)
                    allowed = Mathf.Min(allowed, Mathf.Max(0f, s_Hits[i].distance - k_Skin));
            }
            if (allowed < distance)
            {
                Vector3 push = direction * (distance - allowed);
                push.y = 0f; // never lift or sink the rig, only slide it back
                transform.position -= push;
            }
        }
        m_LastHeadLocal = transform.InverseTransformPoint(head.position);
    }
}
