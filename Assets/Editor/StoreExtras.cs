using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static StoreShapes;

// 한국 편의점에 으레 있는 것 둘째 묶음 (12-09 밤, Docs/PLAN_SCENE.md): 통로 위에 매달린 행사 안내판, 현금인출기, 문 옆 우산꽂이,
// 벽 걸레받이, 옆 가게의 불 꺼진 간판. 이름 Promo_* / Atm_* / Umbrella_* / Wall_Base / ShopSign_* (조준 이름표는 StoreWorld.Patrol·Outside).
// 가리지 않는 것: 계산대에서 출입문 위 시계와 창밖을 보는 시선(안내판은 양쪽 통로 위 2.25m 위), 출입문 앞 젖은 발자국 자리(x ±0.75).
public static class StoreExtras
{
    public static void Inside(Transform store)
    {
        var white = SceneBuilder.Mat("Fixture_White", new Color(0.86f, 0.87f, 0.87f), 0.5f);
        var steel = SceneBuilder.Mat("Fixture_Steel", new Color(0.62f, 0.64f, 0.66f), 0.62f);
        var dark = SceneBuilder.Mat("Fixture_Dark", new Color(0.13f, 0.14f, 0.16f), 0.45f);

        // --- 매달린 행사 안내판: 양쪽 통로 위, 형광등 사이
        foreach (float x in new[] { StoreLayout.LeftAisleX, StoreLayout.RightAisleX })
        {
            var t = new GameObject("Promo_Hang").transform;
            t.SetParent(store, false);
            var c = new Vector3(x, 2.42f, 5.45f);
            SceneBuilder.Box(t, "Promo_Board", c, new Vector3(0.94f, 0.26f, 0.012f), white);
            StoreGoods.SignOn(t, "Promo_FaceA", c + new Vector3(0, 0, 0.008f), Vector3.left, Vector3.up, 0.90f, 0.225f, 1792, 1920, 0.5f, 1f);
            StoreGoods.SignOn(t, "Promo_FaceB", c + new Vector3(0, 0, -0.008f), Vector3.right, Vector3.up, 0.90f, 0.225f, 1792, 1920, 0.5f, 1f);
            foreach (float e in new[] { -0.4f, 0.4f })
                SceneBuilder.Box(t, "Promo_Wire", c + new Vector3(e, (StoreLayout.Height - 2.55f) / 2f + 0.13f, 0), new Vector3(0.004f, StoreLayout.Height - 2.55f, 0.004f), steel).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            t.RotateAround(c, Vector3.up, x < 0 ? 2.5f : -1.5f);   // 조금 틀어져 매달려 있다
        }

        // --- 현금인출기: 계산대 오른쪽 뒤, 뒷벽 앞 (소화기와 조리대 사이)
        var a = new GameObject("Atm").transform;
        a.SetParent(store, false);
        var at = new Vector3(3.0f, 0, StoreLayout.BackZ + 0.30f);
        var body = SceneBuilder.Mat("Atm_Body", new Color(0.78f, 0.79f, 0.80f), 0.45f);
        SceneBuilder.Box(a, "Atm_Body", at + new Vector3(0, 0.72f, 0), new Vector3(0.56f, 1.44f, 0.50f), body);
        SceneBuilder.Box(a, "Atm_Hood", at + new Vector3(0, 1.52f, 0.02f), new Vector3(0.60f, 0.16f, 0.54f), dark);
        SceneBuilder.Box(a, "Atm_Panel", at + new Vector3(0, 1.02f, 0.252f), new Vector3(0.46f, 0.52f, 0.02f), dark);
        var screen = SceneBuilder.Mat("Atm_Screen", new Color(0.1f, 0.25f, 0.45f), 0.8f, new Color(0.12f, 0.4f, 0.75f));
        SceneBuilder.Box(a, "Atm_Screen", at + new Vector3(0, 1.10f, 0.264f), new Vector3(0.30f, 0.22f, 0.006f), screen).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        for (int r = 0; r < 4; r++)
            for (int k = 0; k < 3; k++)
                SceneBuilder.Box(a, "Atm_Key", at + new Vector3(-0.045f + k * 0.045f, 0.80f + r * 0.035f - 0.0f, 0.266f), new Vector3(0.032f, 0.024f, 0.008f), steel);
        SceneBuilder.Box(a, "Atm_Slot", at + new Vector3(0.15f, 0.86f, 0.264f), new Vector3(0.09f, 0.012f, 0.006f), SceneBuilder.Mat("Fixture_Black", new Color(0.045f, 0.048f, 0.055f), 0.6f));
        SceneBuilder.Box(a, "Atm_Slot", at + new Vector3(0, 0.66f, 0.255f), new Vector3(0.34f, 0.03f, 0.012f), SceneBuilder.Mat("Fixture_Black", new Color(0.045f, 0.048f, 0.055f), 0.6f));
        Pic(a, "Atm_Sign", "Poster_S_Atm", at + new Vector3(0, 1.52f, 0.292f), Quaternion.Euler(0, 180f, 0), 0.44f, 0.13f, 0.35f, new Vector2(1f, 0.56f), new Vector2(0f, 0.42f));

        // --- 우산꽂이: 문 오른쪽 안 (유리 밑)
        var u = new GameObject("Umbrella_Stand").transform;
        u.SetParent(store, false);
        var up = new Vector3(1.02f, 0, StoreLayout.FrontZ - 0.24f);
        var bucket = new Geo();
        Lathe(bucket, Prof(0.0f, 0.0f, 0.12f, 0.0f, 0.14f, 0.44f, 0.13f, 0.44f, 0.11f, 0.02f, 0.0f, 0.02f), 18);
        Make(u, "Umbrella_Bucket", bucket, SceneBuilder.Mat("Umbrella_Bucket", new Color(0.16f, 0.2f, 0.3f), 0.4f), up, Quaternion.identity);
        var cols = new[] { new Color(0.05f, 0.05f, 0.06f), new Color(0.1f, 0.2f, 0.45f), new Color(0.85f, 0.85f, 0.88f) };
        for (int i = 0; i < 3; i++)
        {
            var um = new Geo();
            Lathe(um, Prof(0.0f, 0.03f, 0.012f, 0.05f, 0.028f, 0.22f, 0.022f, 0.66f, 0.008f, 0.70f, 0.008f, 0.84f, 0.014f, 0.85f, 0.014f, 0.93f, 0.0f, 0.935f), 10);
            Make(u, "Umbrella_Item", um, SceneBuilder.Mat("Umbrella_Cloth" + i, cols[i], i == 2 ? 0.6f : 0.3f), up + new Vector3(-0.05f + i * 0.05f, 0, (i - 1) * 0.04f), Quaternion.Euler(7f - i * 6f, i * 70f, 5f - i * 5f));
        }

        // --- 걸레받이: 뒷벽과 양옆 벽의 빈 구간
        var basem = SceneBuilder.Mat("Wall_Base", new Color(0.2f, 0.21f, 0.22f), 0.35f);
        float hw = StoreLayout.HalfWidth, bz = StoreLayout.BackZ;
        SceneBuilder.Box(store, "Wall_Base", new Vector3(0, 0.05f, bz + 0.008f), new Vector3(hw * 2f, 0.10f, 0.016f), basem);
        SceneBuilder.Box(store, "Wall_Base", new Vector3(-hw + 0.008f, 0.05f, (bz + 0.38f) / 2f), new Vector3(0.016f, 0.10f, 0.38f - bz), basem);
        SceneBuilder.Box(store, "Wall_Base", new Vector3(-hw + 0.008f, 0.05f, 1.95f), new Vector3(0.016f, 0.10f, 1.0f), basem);
        SceneBuilder.Box(store, "Wall_Base", new Vector3(hw - 0.008f, 0.05f, (bz + StoreLayout.WalkInDoorZ0) / 2f), new Vector3(0.016f, 0.10f, StoreLayout.WalkInDoorZ0 - bz), basem);
    }

    // 옆 가게 간판 (불 꺼짐): 오른쪽 옆 건물 셔터 위, 건너편 건물 셔터 위
    public static void Outside(Transform root)
    {
        var frame = SceneBuilder.Mat("Sign_Body", new Color(0.12f, 0.13f, 0.14f), 0.4f);
        var s0 = OutsideLayout.Shutters[0]; var s1 = OutsideLayout.Shutters[1];
        SceneBuilder.Box(root, "ShopSign_Body", new Vector3(s0.x, 3.05f, s0.z + 0.10f), new Vector3(3.3f, 0.66f, 0.2f), frame);
        Pic(root, "ShopSign_Face", "ShopSign_Laundry", new Vector3(s0.x, 3.05f, s0.z + 0.205f), Quaternion.Euler(0, 180f, 0), 3.2f, 0.6f, 0f, Vector2.one, Vector2.zero);
        SceneBuilder.Box(root, "ShopSign_Body", new Vector3(s1.x, 3.05f, s1.z - 0.10f), new Vector3(3.3f, 0.66f, 0.2f), frame);
        Pic(root, "ShopSign_Face", "ShopSign_Snack", new Vector3(s1.x, 3.05f, s1.z - 0.205f), Quaternion.identity, 3.2f, 0.6f, 0f, Vector2.one, Vector2.zero);
    }

    // 그림 한 장 (Assets/Art/Textures/Outside). glow > 0 이면 속에서 비친다. 그림의 일부만 쓸 때 scale·offset.
    static void Pic(Transform parent, string name, string file, Vector3 pos, Quaternion rot, float w, float h, float glow, Vector2 scale, Vector2 offset)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Outside/" + file + ".png");
        var m = SceneBuilder.Mat("Pic_" + file, glow > 0f ? Color.white : new Color(0.75f, 0.75f, 0.75f), 0.25f, glow > 0f ? (Color?)(Color.white * glow) : null);
        if (tex != null)
        {
            m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", scale); m.SetTextureOffset("_BaseMap", offset);
            if (glow > 0f) { m.SetTexture("_EmissionMap", tex); }
            EditorUtility.SetDirty(m);
        }
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        q.transform.SetPositionAndRotation(pos, rot);
        q.transform.localScale = new Vector3(w, h, 1f);
        var r = q.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }
}
