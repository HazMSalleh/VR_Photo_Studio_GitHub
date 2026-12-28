using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Full-screen preview shown inside the workspace after a capture, so the studio
// set-up (lights, pose, camera) is kept when the user goes back to shooting.
public class CaptureOverlay : MonoBehaviour
{
    public RawImage previewImage;
    public AspectRatioFitter previewAspect;
    public TextMeshProUGUI statusText;
    public Button saveButton;

    private Texture2D currentPhoto;

    public bool IsOpen => gameObject.activeSelf;

    public void Show(Texture2D photo)
    {
        currentPhoto = photo;

        if (previewImage != null) previewImage.texture = photo;
        if (previewAspect != null && photo != null)
            previewAspect.aspectRatio = (float)photo.width / photo.height;

        if (saveButton != null)
        {
            saveButton.interactable = photo != null;
            var label = saveButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null) label.text = WebSupport.Text(label.text);
        }
        SetStatus("Save this shot, or go back to keep adjusting the scene.");

        gameObject.SetActive(true);
    }

    // Hooked to the "Back to Studio" button
    public void Hide()
    {
        gameObject.SetActive(false);
    }

    // Hooked to the "Save to Desktop" button
    public void SaveToDesktop()
    {
        string path = PhotoSaver.SaveToDesktop(currentPhoto);
        if (path != null)
        {
            SetStatus(WebSupport.IsWeb
                ? $"Downloaded {path}. Look in your browser's Downloads folder."
                : $"Saved to Desktop/{PhotoSaver.FolderName}/{Path.GetFileName(path)}");
            if (saveButton != null) saveButton.interactable = false; // avoid duplicate files
        }
        else
        {
            SetStatus("Could not save the photo. See the Console for details.");
        }
    }

    void SetStatus(string message)
    {
        if (statusText != null) statusText.text = message;
    }
}
