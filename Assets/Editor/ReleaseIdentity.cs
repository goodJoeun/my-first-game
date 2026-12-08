using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

// 이름·아이콘 (PLAN_RELEASE 4-2, 12-08).
// 회사·제품 이름은 ProjectSettings 에 바로 적었다: Wee Hours Studio / 3 AM Convenience Store (데모는 BuildGame 이 뒤에 ' Demo').
// 저장 폴더가 %USERPROFILE%/AppData/LocalLow/<회사>/<제품> 이라, 첫 출시 뒤에는 바꾸지 않는다.
// 아이콘: Tools/icon/make_icon.py 가 크기마다 따로 그린 Assets/Art/Icon/icon_<크기>.png 를 플레이어 아이콘으로 넣는다.
//   Unity.exe -batchmode -nographics -projectPath D:/game -executeMethod ReleaseIdentity.Icons -quit -logFile icons.log
public static class ReleaseIdentity
{
    const string Dir = "Assets/Art/Icon";

    [MenuItem("Tools/Build/Set Icons")]
    public static void Icons()
    {
        foreach (var path in AssetDatabase.FindAssets("t:Texture2D", new[] { Dir }).Select(AssetDatabase.GUIDToAssetPath))
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.alphaIsTransparency = true;
            ti.sRGBTexture = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = 2048;
            ti.SaveAndReimport();
        }
        var have = AssetDatabase.FindAssets("t:Texture2D", new[] { Dir }).Select(AssetDatabase.GUIDToAssetPath)
            .Select(p => AssetDatabase.LoadAssetAtPath<Texture2D>(p)).Where(t => t != null).OrderBy(t => t.width).ToArray();
        Texture2D Pick(int s) { return have.FirstOrDefault(t => t.width >= s) ?? have.LastOrDefault(); }

        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { Pick(1024) }, IconKind.Any);   // 기본 아이콘
        var sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Any);
        var texs = sizes.Select(Pick).ToArray();
        PlayerSettings.SetIcons(NamedBuildTarget.Standalone, texs, IconKind.Any);
        AssetDatabase.SaveAssets();
        Debug.Log("ICONS sizes=" + string.Join(",", sizes) + " set=" + string.Join(",", texs.Select(t => t == null ? "-" : t.width.ToString())) +
                  " company=" + PlayerSettings.companyName + " product=" + PlayerSettings.productName +
                  " defines=" + PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone));
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
