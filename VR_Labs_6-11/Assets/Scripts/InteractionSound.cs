using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Plays a clip when the object is grabbed or selected by a ray, and another when the trigger activates it.
[RequireComponent(typeof(XRBaseInteractable), typeof(AudioSource))]
public class InteractionSound : MonoBehaviour
{
    [SerializeField] AudioClip selectClip;
    [SerializeField] AudioClip activateClip;

    XRBaseInteractable m_Interactable;
    AudioSource m_Source;

    void Awake()
    {
        m_Interactable = GetComponent<XRBaseInteractable>();
        m_Source = GetComponent<AudioSource>();
    }

    void OnEnable()
    {
        m_Interactable.selectEntered.AddListener(OnSelectEntered);
        m_Interactable.activated.AddListener(OnActivated);
    }

    void OnDisable()
    {
        m_Interactable.selectEntered.RemoveListener(OnSelectEntered);
        m_Interactable.activated.RemoveListener(OnActivated);
    }

    void OnSelectEntered(SelectEnterEventArgs args) => Play(selectClip);

    void OnActivated(ActivateEventArgs args) => Play(activateClip);

    void Play(AudioClip clip)
    {
        if (clip != null)
            m_Source.PlayOneShot(clip);
    }
}
