using UnityEngine;

// A panel opened by a button and hidden by its close button; every press plays a click.
public class InfoPanel : MonoBehaviour
{
    [SerializeField] GameObject panel;
    [SerializeField] AudioSource clickSound;

    public void Open() => panel.SetActive(true);

    public void Close() => panel.SetActive(false);

    public void PlayClick() => clickSound.PlayOneShot(clickSound.clip);
}
