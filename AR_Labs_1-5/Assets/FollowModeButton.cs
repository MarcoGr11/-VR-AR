using TMPro;
using UnityEngine;

public class FollowModeButton : MonoBehaviour
{
    [SerializeField] private TMP_Text label;
    [SerializeField] private string followText = "Слідувати за камерою";
    [SerializeField] private string stopText = "Зупинити слідування";

    private void Start()
    {
        UpdateLabel(false);
    }

    public void Toggle()
    {
        bool following = FollowCamera.ToggleAll();
        UpdateLabel(following);
    }

    private void UpdateLabel(bool following)
    {
        if (label != null) label.text = following ? stopText : followText;
    }
}