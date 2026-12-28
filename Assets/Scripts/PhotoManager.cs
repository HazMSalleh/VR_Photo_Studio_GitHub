using UnityEngine;

public class PhotoManager : MonoBehaviour
{
    public static PhotoManager Instance;
    public Texture2D capturedPhoto;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject); // Keeps this alive across scene transitions
        }
        else
        {
            Destroy(gameObject);
        }
    }
}