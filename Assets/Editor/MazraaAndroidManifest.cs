#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;
using UnityEngine;

/// <summary>The test APK may ask for internet only. Unity adds VIBRATE by itself when the code mentions Handheld.Vibrate; it is taken out
/// of the merged manifest here (MobileLifecycle's vibration then stays silent). To allow vibration: delete this file and add VIBRATE to
/// the allowed list in Tools/android/inspect.sh.</summary>
public class MazraaAndroidManifest : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 1000;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string file = Path.Combine(path, "src/main/AndroidManifest.xml");
        string xml = File.ReadAllText(file);
        const string Tools = "xmlns:tools=\"http://schemas.android.com/tools\"";
        if (!xml.Contains("xmlns:tools=")) xml = xml.Replace("<manifest ", "<manifest " + Tools + " ");
        xml = System.Text.RegularExpressions.Regex.Replace(xml, "\\s*<uses-permission[^>]*android\\.permission\\.VIBRATE\"[^>]*/>", "");
        xml = xml.Replace("</manifest>", "  <uses-permission android:name=\"android.permission.VIBRATE\" tools:node=\"remove\" />\n</manifest>");
        File.WriteAllText(file, xml);
        Debug.Log("[Mazraa Android] VIBRATE permission left out");
    }
}
#endif
