using UnityEngine;
using UnityEngine.SceneManagement;


public class SceneChnaging : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created

    public void SwitchScenes(string sceneName)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }
    public void QuitGame()
    {
        Application.Quit();
        
    }

     public void ReloadCurrentScene()
    {
        // Reload using the build index (fastest and avoids string typos)
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        
        // Alternative: Reload using the scene name
        // SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
