using UnityEngine;
using UnityEngine.SceneManagement;

public class UIManager : MonoBehaviour
{
    // Call this from the "Enter Studio" button (Scene 1)
    public void LoadModeSelection()
    {
        SceneManager.LoadScene("Scene2_ModeSelection");
    }

    // Call this from the "Quit" button (Scene 1)
    public void QuitApplication()
    {
        Debug.Log("Application Quitting...");
        Application.Quit();
    }

    // Call this from Mode Selection buttons (Scene 2)
    public void SelectTrainingMode(string modeName)
    {
        // modeName: "Tutorial" or "Sandbox" (Assessment is disabled for now)
        StudioSession.SetMode(modeName);
        SceneManager.LoadScene("Scene3_4_5_Workspace");
    }

    // Call this from "CAPTURE SHOT" buttons (Scenes 3, 4, 5)
    public void CaptureShot()
    {
        // Loads Scene 6/7 Preview or Evaluation Screen
        SceneManager.LoadScene("Scene6_7_PreviewEvaluation");
    }

    // Call this from "Back", "Exit", or "Main Menu" buttons
    public void ReturnToHome()
    {
        SceneManager.LoadScene("Scene1_HomeMenu");
    }

    public void ReturnToModeSelection()
    {
        SceneManager.LoadScene("Scene2_ModeSelection");
    }
}