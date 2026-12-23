#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.IO;
using UnityEngine;

/// <summary>Robot playtester (first version: only looks). See PlaytestBoot.</summary>
public class SladePlaytest : MonoBehaviour
{
    private string dir;

    private IEnumerator Start()
    {
        Application.runInBackground = true;
        string[] a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-mazraa-out");
        dir = i >= 0 && i + 1 < a.Length ? a[i + 1] : Path.Combine(Application.persistentDataPath, "playtest");
        Directory.CreateDirectory(dir);
        Debug.Log("[Playtest] GPU " + SystemInfo.graphicsDeviceName + " " + SystemInfo.graphicsDeviceType + " " + Screen.width + "x" + Screen.height);
        for (int n = 0; n < 6; n++)
        {
            yield return new WaitForSecondsRealtime(20f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "look_" + n + ".png"));
            Debug.Log("[Playtest] shot " + n + " frame " + Time.frameCount);
        }
        yield return new WaitForSecondsRealtime(5f);
        Application.Quit();
    }
}
#endif
