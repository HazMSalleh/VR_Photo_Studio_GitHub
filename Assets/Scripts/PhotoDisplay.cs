using UnityEngine;
using UnityEngine.UI;

public class PhotoDisplay : MonoBehaviour
{
    void Start()
    {
        RawImage rawImage = GetComponent<RawImage>();
        
        if (PhotoManager.Instance == null)
        {
            Debug.LogError("PhotoManager instance is NULL! Make sure you start playing from the studio scene (Scene 3/4/5) so PhotoManager carries over.");
            return;
        }

        if (PhotoManager.Instance.capturedPhoto == null)
        {
            Debug.LogError("capturedPhoto is NULL! The photo was not captured properly before switching scenes.");
            return;
        }

        if (rawImage != null)
        {
            rawImage.texture = PhotoManager.Instance.capturedPhoto;
            Debug.Log("Captured photo successfully assigned to RawImage!");
        }
    }
}