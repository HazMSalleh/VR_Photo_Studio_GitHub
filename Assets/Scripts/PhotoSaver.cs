using System;
using System.IO;
using UnityEngine;

// Writes captured photos as PNG files into a folder on the user's Desktop.
public static class PhotoSaver
{
    public const string FolderName = "VR Photo Studio";

    public static string OutputFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), FolderName);

    // Returns the full path of the saved file (just the file name on web), or null if saving failed.
    public static string SaveToDesktop(Texture2D photo)
    {
        if (photo == null)
        {
            Debug.LogError("PhotoSaver: no photo to save.");
            return null;
        }

        try
        {
            string fileName = $"Photo_{DateTime.Now:yyyyMMdd_HHmmss}.png";
#if UNITY_WEBGL
            WebSupport.DownloadPng(photo.EncodeToPNG(), fileName);
            return fileName;
#else
            Directory.CreateDirectory(OutputFolder);
            string path = Path.Combine(OutputFolder, fileName);
            File.WriteAllBytes(path, photo.EncodeToPNG());
            Debug.Log($"Photo saved to {path}");
            return path;
#endif
        }
        catch (Exception e)
        {
            Debug.LogError($"PhotoSaver: could not save photo. {e.Message}");
            return null;
        }
    }
}
