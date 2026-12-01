using UnityEditor;
using UnityEngine;

// 손님 모델(Assets/Resources/Characters/*.prefab) 손보기.
// 얼굴 단서 자리 만들기: 고른 프리팹의 머리 뼈 밑에 FaceAnchor 와 단서 자리(mole_left_cheek …) 빈 오브젝트를 어림한 자리에 만든다.
//   프리팹을 열어 얼굴 표면에 맞게 옮기면 게임 속 손님과 신분증 사진이 그 자리를 쓴다 (StoreWorld.Faces.cs).
public static class CharacterTools
{
    const string MenuPath = "Tools/손님 모델/얼굴 단서 자리 만들기";

    [MenuItem(MenuPath)]
    static void MakeFaceSpots()
    {
        foreach (var go in Selection.gameObjects)
        {
            string path = AssetDatabase.GetAssetPath(go);
            if (!path.EndsWith(".prefab")) { Debug.LogWarning("프리팹 에셋이 아님: " + go.name); continue; }
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int made = StoreWorld.MakeFaceSpots(root.transform);
                if (made > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("얼굴 단서 자리 " + made + "개 만듦: " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    [MenuItem(MenuPath, true)]
    static bool CanMakeFaceSpots()
    {
        foreach (var go in Selection.gameObjects)
            if (AssetDatabase.GetAssetPath(go).EndsWith(".prefab")) return true;
        return false;
    }
}
