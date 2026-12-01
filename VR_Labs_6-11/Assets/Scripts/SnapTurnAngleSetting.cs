using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

// Inspector dropdown limiting Snap Turn Provider to the lab's fixed angles.
[RequireComponent(typeof(SnapTurnProvider))]
public class SnapTurnAngleSetting : MonoBehaviour
{
    public enum Angle { Deg30 = 30, Deg45 = 45, Deg90 = 90 }

    public Angle turnAngle = Angle.Deg45;

    void Awake() => Apply();
    void OnValidate() => Apply();

    public void Apply() => GetComponent<SnapTurnProvider>().turnAmount = (int)turnAngle;
}
