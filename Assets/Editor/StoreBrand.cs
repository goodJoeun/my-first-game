using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 요즘 체인 편의점의 브랜드 판 (12-13 개편, Docs/PLAN_STORE_REBRAND.md). 그림은 Tools/story/store_sign.py, 이름·색은 Tools/store/brand.py.
//  - 왼쪽 벽 진열대 위 초록 띠, 오른쪽 벽 냉장고 위 남보라 띠 (Wall_Band_*, 조준 이름표 '벽'): 벽에 붙은 얇은 판, 머리 위 2.3m 넘어서라 걸음을 막지 않는다.
//  - 계산대 손님 쪽 앞판 (Counter_Panel, '계산대'): 앞면이라 계산대 위 자리 계산(StoreWorld.CounterSpace)에 끼지 않는다.
//    앞판에 붙은 결제 안내(Counter_Note, x 0.55)·봉투 표지(x -0.55) 와 껌·사탕 진열대(x -1.4~-0.5)를 피해 로고는 손님이 볼 때 왼쪽 끝(x 1.1)에 둔다.
//  - 매장 밖 돌출 간판 (Sign_Blade_*, '간판'): 정면 간판 오른쪽 위, 골목 어귀. 길 건너 출근길에서 보인다.
// 판은 굽지 않는 사각형이다 (상자로 만들면 굽는 단계에서 UV 가 미터 단위로 바뀌어 그림이 늘어난다, StoreLighting).
public static class StoreBrand
{
    public static void Inside(Transform store)
    {
        float hw = StoreLayout.HalfWidth;
        // 왼쪽 벽: 도시락 냉장고(z 1.5~2.4)·라면 진열대(z 2.5~8.5)·신문 진열대 위. 창고 문 위 비상구 표시등(z 0.9)은 비운다.
        StoreExtras.Pic(store, "Wall_Band_L", "Brand_BandLeft", new Vector3(-hw + 0.006f, 2.55f, 5.55f), Quaternion.Euler(0, -90f, 0), 8.0f, 0.46f, 0.1f);
        // 오른쪽 벽: 냉장고 위 간판 상자(위 끝 2.34m) 너머로 보이는 벽
        var fc = StoreLayout.FridgeCenter;
        StoreExtras.Pic(store, "Wall_Band_R", "Brand_BandRight", new Vector3(hw - 0.006f, 2.66f, fc.z), Quaternion.Euler(0, 90f, 0), StoreLayout.FridgeLength, 0.40f, 0.1f);
        // 계산대 앞판 (계산대 몸통 앞면 z 0.5 바로 앞, 결제 안내 종이·봉투 표지(z 0.5065)보다 안쪽)
        var counter = store.Find("Counter") ?? store;
        StoreExtras.Pic(counter, "Counter_Panel", "Brand_Counter", new Vector3(0, 0.47f, 0.503f), Quaternion.Euler(0, 180f, 0), 3.2f, 0.84f, 0.06f);
    }

    // 돌출 간판: 앞이 ±x 인 양면 라이트박스. OutsideBuilder 가 정면 간판을 지은 뒤 부른다.
    public static void Blade(Transform root, Material metal)
    {
        float front = StoreLayout.FrontZ;
        var at = new Vector3(StoreLayout.HalfWidth - 0.45f, 4.35f, front + 0.50f);
        var body = SceneBuilder.Mat("Sign_BladeBody", new Color(0.9f, 0.91f, 0.9f), 0.4f);
        SceneBuilder.Box(root, "Sign_Blade_Body", at, new Vector3(0.12f, 0.74f, 0.74f), body);
        SceneBuilder.Box(root, "Sign_Blade_Arm", new Vector3(at.x, at.y + 0.30f, front + 0.06f), new Vector3(0.05f, 0.05f, 0.14f), metal);
        SceneBuilder.Box(root, "Sign_Blade_Arm", new Vector3(at.x, at.y - 0.30f, front + 0.06f), new Vector3(0.05f, 0.05f, 0.14f), metal);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Sign/Store_Blade.png");
        var face = SceneBuilder.Mat("Sign_BladeFace", Color.white, 0.3f, Color.white * 1.2f);
        if (tex != null)
        {
            face.SetTexture("_BaseMap", tex);
            face.SetTexture("_EmissionMap", tex);
        }
        face.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;   // 정면 간판(Sign_Face)과 같게
        EditorUtility.SetDirty(face);
        foreach (float s in new[] { -1f, 1f })
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Sign_Blade_Face";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(root, false);
            // 사각형은 -z 쪽에서 보인다: 앞이 +x 면 -90°, -x 면 +90° 돌린다
            q.transform.SetPositionAndRotation(at + new Vector3(s * 0.0605f, 0, 0), Quaternion.Euler(0, s > 0 ? -90f : 90f, 0));
            q.transform.localScale = new Vector3(0.70f, 0.70f, 1f);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = face;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
