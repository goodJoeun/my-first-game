using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 건너편 인도의 버스 정류장 표지판 (OutsideLayout.BusStop). 1·4·7일차 출근길이 여기서 시작한다(StoreWorld.Commute.cs).
// 바깥의 평소 모습이라 바깥 순찰 때도 서 있다(수칙 R11). 이름 BusStop_* 은 조준 이름표 '버스 정류장'.
// 판 그림: Assets/Art/Textures/Sign/BusStop_Sign.png (Tools/story/posters.py)
public static class StoreBusStop
{
    public static void Build(Transform root)
    {
        var at = OutsideLayout.BusStop;
        var set = new GameObject("BusStop").transform;
        set.SetParent(root, false);
        set.position = at;

        var metal = SceneBuilder.Mat("BusStop_Pole", new Color(0.62f, 0.64f, 0.66f), 0.5f);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Sign/BusStop_Sign.png");
        var face = SceneBuilder.Mat("BusStop_Face", Color.white, 0.35f, Color.white * 0.35f);
        if (tex != null) { face.SetTexture("_BaseMap", tex); face.SetTexture("_EmissionMap", tex); }
        face.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(face);
        var back = SceneBuilder.Mat("BusStop_Back", new Color(0.2f, 0.22f, 0.25f), 0.3f);
        var paper = SceneBuilder.Mat("BusStop_Timetable", new Color(0.88f, 0.88f, 0.84f), 0.15f);

        SceneBuilder.Prim(set, "BusStop_Pole", PrimitiveType.Cylinder, at + new Vector3(0, 1.4f, 0), new Vector3(0.08f, 1.4f, 0.08f), metal);
        SceneBuilder.Box(set, "BusStop_Plate", at + new Vector3(0, 2.55f, 0), new Vector3(0.5f, 0.66f, 0.04f), back);
        // 판은 앞뒤 두 면 (도로 쪽과 인도 쪽)
        foreach (float s in new[] { -1f, 1f })
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "BusStop_Face";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(set, false);
            q.transform.SetPositionAndRotation(at + new Vector3(0, 2.55f, s * 0.022f), Quaternion.LookRotation(new Vector3(0, 0, -s)));
            q.transform.localScale = new Vector3(0.46f, 0.62f, 1f);
            q.GetComponent<Renderer>().sharedMaterial = face;
            q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        // 시간표 (인도 쪽)
        SceneBuilder.Box(set, "BusStop_Timetable", at + new Vector3(0, 1.45f, 0.055f), new Vector3(0.28f, 0.42f, 0.02f), paper);
    }
}
