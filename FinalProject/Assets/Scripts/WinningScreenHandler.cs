using UnityEngine;
using UnityEngine.SceneManagement;

public class WinningScreenHandler : MonoBehaviour
{
    public string victoryScene;

    public void VictoryScreen()
    {
        Time.timeScale = 1f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SceneManager.LoadScene(victoryScene);
    }
}
