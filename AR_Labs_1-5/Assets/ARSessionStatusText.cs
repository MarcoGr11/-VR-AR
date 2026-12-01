using UnityEngine;
using TMPro;
using UnityEngine.XR.ARFoundation;

public class ARSessionStatusText : MonoBehaviour
{
    public TMP_Text statusText;

    void Update()
    {
        if (statusText != null)
        {
            statusText.text = "AR Session State: " + ARSession.state.ToString();
        }
    }
}