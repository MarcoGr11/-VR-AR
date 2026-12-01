using UnityEngine;

// Main menu: the player cannot move until "Почати", and "Вихід" closes the app.
public class VRMenu : MonoBehaviour
{
    [SerializeField] GameObject mainMenu;
    [SerializeField] GameObject locomotion;

    // No walking, turning or teleporting while the menu is open.
    void Awake() => locomotion.SetActive(false);

    // "Почати": hides the menu and gives the player movement.
    public void StartTour()
    {
        mainMenu.SetActive(false);
        locomotion.SetActive(true);
    }

    // "Вихід": closes the app on Quest. In the Editor Play mode is not a standalone app, so Quit is ignored.
    public void Quit()
    {
        Debug.Log("VRMenu: Application.Quit()");
        Application.Quit();
    }
}
