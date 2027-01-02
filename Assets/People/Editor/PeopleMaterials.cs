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
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_BlendModePreserveSpecular", 0); m.SetFloat("_Cull", 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_AlphaClip", 0);
                m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", 10); m.DisableKeyword("_ALPHATEST_ON"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 2900; m.SetShaderPassEnabled("ShadowCaster", false); m.SetShaderPassEnabled("DepthOnly", false);
            }
            if (name != "hair") m.EnableKeyword("_NORMALMAP"); EditorUtility.SetDirty(m);
        }
    }
}
