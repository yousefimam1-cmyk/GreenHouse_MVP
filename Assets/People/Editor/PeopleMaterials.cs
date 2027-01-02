using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace UnityRoom
{
    /// <summary>Makes the base materials of the people in Resources right before a build, so their shader variants are in it.</summary>
    class PeopleMaterials : IPreprocessBuildWithReport
    {
        public int callbackOrder => -50;
        public void OnPreprocessBuild(BuildReport report) => Make();

        [MenuItem("UnityRoom/People materials")]
        public static void Make()
        {
            One("skin", "UnityRoom/Skin"); One("cloth", "UnityRoom/Cloth"); One("lit", null); One("hair", null); AssetDatabase.SaveAssets();
        }

        static void One(string name, string shader)
        {
            const string dir = "Assets/People/Resources/People/"; System.IO.Directory.CreateDirectory(dir); var s = shader == null ? null : Shader.Find(shader); if (!s) s = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(dir + name + ".mat"); if (!m) { m = new Material(s); AssetDatabase.CreateAsset(m, dir + name + ".mat"); } else m.shader = s;
            if (name == "hair")
            {
                m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", .35f); m.SetFloat("_Cull", 0); m.SetFloat("_AlphaToMask", 1); m.EnableKeyword("_ALPHATEST_ON");
                m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = 2450; m.doubleSidedGI = true;
            }
            m.EnableKeyword("_NORMALMAP"); EditorUtility.SetDirty(m);
        }
    }
}
