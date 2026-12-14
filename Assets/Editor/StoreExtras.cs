using System.Collections.Generic;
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
        var white = SceneBuilder.Mat("Fixture_White", new Color(0.92f, 0.93f, 0.93f), 0.5f);
        var steel = SceneBuilder.Mat("Fixture_Steel", new Color(0.62f, 0.64f, 0.66f), 0.62f);
        var dark = SceneBuilder.Mat("Fixture_Dark", new Color(0.13f, 0.14f, 0.16f), 0.45f);

        // --- 매달린 행사 안내판: 안쪽 두 통로 위, 형광등 사이 (계산대에서 가운데 통로 양옆으로 보인다)
        foreach (float x in new[] { StoreLayout.LeftInnerAisleX, StoreLayout.RightInnerAisleX })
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

        // --- 현금인출기: 출입문 오른쪽 안 구석, 냉장고 줄이 끝난 오른쪽 벽에 등을 대고 매장 안(취식대·출입문 쪽)을 본다.
        // 12-12 (사용자: "ATM 기가 너무 계산대 안쪽에 있다"): 예전에는 계산대 뒤 뒷벽 앞(x 3.0, z -1.7)이라 점원 자리 안이었다.
        // 앞이 +z 인 채로 지은 뒤 그 자리에서 -90° 돌린다 (앞이 -x).
        var a = new GameObject("Atm").transform;
        a.SetParent(store, false);
        var at = new Vector3(StoreLayout.HalfWidth - 0.05f - 0.27f, 0, StoreLayout.FrontZ - 0.62f);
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
        Pic(a, "Atm_ScreenFace", "Screen_Atm", at + new Vector3(0, 1.10f, 0.2685f), Quaternion.Euler(0, 180f, 0), 0.30f, 0.22f, 0.6f);   // 화면 글씨 (PLAN_REVIEW O2)
        a.RotateAround(at, Vector3.up, -90f);

        // --- 창고 문 표지와 비상구 유도등에 글씨 (Tools/story/review_art.py)
        var sd = StoreLayout.StorageDoor;
        var signs = store.Find("Storage") ?? store;
        Pic(signs, "Storage_SignFace", "Sign_Staff", sd + new Vector3(0.0515f, 0.75f, 0), Quaternion.Euler(0, -90f, 0), 0.50f, 0.18f, 0f);
        var doorLeaf = signs.Find("Storage_Door");   // 문 표지 글씨도 문짝에 (열면 같이 돈다, 12-11)
        if (doorLeaf != null) signs.Find("Storage_SignFace").SetParent(doorLeaf, true);
        Pic(signs, "Storage_ExitFace", "Sign_Exit", sd + new Vector3(0.0815f, 1.3f, 0), Quaternion.Euler(0, -90f, 0), 0.36f, 0.16f, 0.9f);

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

        // --- 출입문 문짝: 뚫린 자리였다 → 바깥으로 활짝 열어 받쳐 둔 유리문 두 짝 (손님 길은 그대로, 12-09 밤)
        var doorGlass = SceneBuilder.GlassMat("Glass_Door", new Color(0.05f, 0.07f, 0.09f, 0.16f));
        foreach (float sx in new[] { -1f, 1f })
        {
            var leaf = new GameObject("Door_Leaf").transform;
            leaf.SetParent(store, false);
            leaf.position = new Vector3(sx * 0.73f, 0, StoreLayout.FrontZ + 0.12f);
            float L = 0.70f;
            SceneBuilder.Box(leaf, "Door_LeafGlass", leaf.position + new Vector3(0, 1.36f, L / 2f), new Vector3(0.012f, 2.0f, L - 0.08f), doorGlass).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            SceneBuilder.Box(leaf, "Door_LeafRail", leaf.position + new Vector3(0, 0.22f, L / 2f), new Vector3(0.035f, 0.38f, L), steel);   // 아랫단은 바닥까지 (StoreWorld.OpenDoorway 와 같은 치수)
            SceneBuilder.Box(leaf, "Door_LeafRail", leaf.position + new Vector3(0, 2.40f, L / 2f), new Vector3(0.035f, 0.08f, L), steel);
            SceneBuilder.Box(leaf, "Door_LeafRail", leaf.position + new Vector3(0, 1.38f, 0.02f), new Vector3(0.035f, 2.12f, 0.04f), steel);
            SceneBuilder.Box(leaf, "Door_LeafRail", leaf.position + new Vector3(0, 1.38f, L - 0.02f), new Vector3(0.035f, 2.12f, 0.04f), steel);
            foreach (float side in new[] { -1f, 1f })
                SceneBuilder.Box(leaf, "Door_LeafHandle", leaf.position + new Vector3(side * 0.04f, 1.12f, L - 0.10f), new Vector3(0.022f, 0.42f, 0.022f), steel);
            leaf.RotateAround(leaf.position, Vector3.up, sx * 7f);   // 살짝 더 벌어져 있다
        }

        // --- 호빵 찜기: 계산대 오른쪽 끝
        var st = new GameObject("Steamer").transform;
        st.SetParent(store, false);
        var sp = new Vector3(1.43f, 0.96f, 0.30f);
        var warm = SceneBuilder.Mat("Steamer_Glow", new Color(0.95f, 0.85f, 0.6f), 0.3f, new Color(1f, 0.72f, 0.35f) * 0.55f);
        var bun = SceneBuilder.Mat("Steamer_Bun", new Color(0.93f, 0.9f, 0.84f), 0.25f);
        SceneBuilder.Box(st, "Steamer_Base", sp + new Vector3(0, 0.05f, 0), new Vector3(0.30f, 0.10f, 0.30f), steel);
        SceneBuilder.Box(st, "Steamer_Back", sp + new Vector3(0, 0.30f, -0.135f), new Vector3(0.28f, 0.40f, 0.01f), warm);
        Pic(st, "Steamer_BackFace", "Steamer_Back", sp + new Vector3(0, 0.30f, -0.1408f), Quaternion.identity, 0.28f, 0.40f, 0f);   // 계산대 안쪽에서 보이는 뒷면: 통풍구·명판
        SceneBuilder.Box(st, "Steamer_Top", sp + new Vector3(0, 0.53f, 0), new Vector3(0.30f, 0.06f, 0.30f), SceneBuilder.Mat("Steamer_Red", new Color(0.62f, 0.1f, 0.08f), 0.45f));
        foreach (float ex in new[] { -0.14f, 0.14f }) foreach (float ez in new[] { -0.14f, 0.14f })
            SceneBuilder.Box(st, "Steamer_Post", sp + new Vector3(ex, 0.30f, ez), new Vector3(0.014f, 0.40f, 0.014f), steel);
        SceneBuilder.Box(st, "Steamer_Glass", sp + new Vector3(0, 0.30f, 0), new Vector3(0.27f, 0.40f, 0.27f), SceneBuilder.GlassMat("Glass_Case", new Color(0.8f, 0.85f, 0.9f, 0.10f))).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        for (int tier = 0; tier < 3; tier++)
        {
            SceneBuilder.Box(st, "Steamer_Rack", sp + new Vector3(0, 0.14f + tier * 0.125f, 0), new Vector3(0.25f, 0.006f, 0.25f), steel);
            for (int k = 0; k < 4; k++)
            {
                if (tier == 2 && k > 1) continue;
                var b = new Geo();
                Lathe(b, Prof(0.0f, 0.0f, 0.042f, 0.0f, 0.05f, 0.022f, 0.036f, 0.05f, 0.0f, 0.062f), 12);
                Make(st, "Steamer_Bun", b, bun, sp + new Vector3(-0.058f + (k % 2) * 0.116f, 0.144f + tier * 0.125f, -0.058f + (k / 2) * 0.116f), Quaternion.identity);
            }
        }

        // --- 원두커피 기계: 뒷벽 앞 작은 장 위 (현금인출기 오른쪽)
        var cf = new GameObject("Coffee").transform;
        cf.SetParent(store, false);
        var cp = new Vector3(3.78f, 0, StoreLayout.BackZ + 0.30f);
        SceneBuilder.Box(cf, "Coffee_Cabinet", cp + new Vector3(0, 0.43f, 0), new Vector3(0.74f, 0.86f, 0.50f), dark);
        SceneBuilder.Box(cf, "Coffee_Top", cp + new Vector3(0, 0.88f, 0), new Vector3(0.78f, 0.04f, 0.54f), white);
        SceneBuilder.Box(cf, "Coffee_Machine", cp + new Vector3(-0.12f, 1.19f, -0.03f), new Vector3(0.34f, 0.58f, 0.40f), SceneBuilder.Mat("Fixture_Black", new Color(0.045f, 0.048f, 0.055f), 0.6f));
        SceneBuilder.Box(cf, "Coffee_Front", cp + new Vector3(-0.12f, 1.30f, 0.172f), new Vector3(0.30f, 0.30f, 0.012f), steel);
        SceneBuilder.Box(cf, "Coffee_Screen", cp + new Vector3(-0.12f, 1.36f, 0.180f), new Vector3(0.14f, 0.08f, 0.004f), SceneBuilder.Mat("Atm_Screen", new Color(0.1f, 0.25f, 0.45f), 0.8f, new Color(0.12f, 0.4f, 0.75f))).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        Pic(cf, "Coffee_ScreenFace", "Screen_Coffee", cp + new Vector3(-0.12f, 1.36f, 0.1835f), Quaternion.Euler(0, 180f, 0), 0.14f, 0.08f, 0.6f);
        SceneBuilder.Box(cf, "Coffee_Spout", cp + new Vector3(-0.12f, 1.13f, 0.20f), new Vector3(0.07f, 0.05f, 0.06f), steel);
        SceneBuilder.Box(cf, "Coffee_Tray", cp + new Vector3(-0.12f, 0.915f, 0.21f), new Vector3(0.26f, 0.02f, 0.14f), steel);
        SceneBuilder.Box(cf, "Coffee_Hopper", cp + new Vector3(-0.12f, 1.54f, -0.05f), new Vector3(0.22f, 0.12f, 0.22f), SceneBuilder.Mat("Coffee_Beans", new Color(0.16f, 0.09f, 0.05f), 0.5f));
        for (int k = 0; k < 2; k++)   // 컵 더미 둘
        {
            var cup = new Geo();
            Lathe(cup, Prof(0.0f, 0.0f, 0.028f, 0.0f, 0.040f, 0.20f + k * 0.06f, 0.0f, 0.20f + k * 0.06f), 14);
            Make(cf, "Coffee_Cups", cup, SceneBuilder.Mat("Coffee_Cup", new Color(0.9f, 0.88f, 0.84f), 0.3f), cp + new Vector3(0.18f + k * 0.10f, 0.90f, 0.02f + k * 0.08f), Quaternion.identity);
        }
        Pic(cf, "Coffee_Sign", "Poster_S_Coffee", cp + new Vector3(0.20f, 1.50f, -0.285f), Quaternion.Euler(0, 180f, 0), 0.30f, 0.20f, 0f, Vector2.one, Vector2.zero);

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

        Vend(root, frame);
    }

    // 자판기: 건너편 건물 앞 (불 든 앞면이 어두운 길 건너에서 혼자 빛난다). 앞면은 -z (매장 쪽).
    // 12-12 (사용자: "자판기 이미지가 너무 평면적이다. 실제 자판기처럼 음료들이 입체적으로 안에 있게"): 예전에는 앞면 전체가 그림 한 장이었다.
    // 이제 진열창이 14cm 들어가 있고, 불 켜진 뒤판 앞 선반 네 칸에 병·캔 일곱 개씩이 서 있고, 앞에 유리가 있다.
    // 선반 앞 띠에 가격표와 빨간 버튼. 아래 판(문구·동전 넣는 곳·꺼내는 곳)만 그림 (Vend_Panel.png).
    // 불이 나갔다 들어오는 연출은 이름이 Vend_ 이고 _EMISSION 인 것을 모두 끈다 (StoreWorld.Vend.cs VendLight).
    static void Vend(Transform root, Material frame)
    {
        var v = new GameObject("Vend").transform;
        v.SetParent(root, false);
        var vp = OutsideLayout.Vend;
        var red = SceneBuilder.Mat("Vend_Body", new Color(0.55f, 0.1f, 0.09f), 0.45f);
        const float fz = -0.29f, fd = 0.14f, x0 = -0.44f, x1 = 0.44f, y0 = 0.80f, y1 = 1.74f;   // 앞틀 깊이·진열창 구멍
        SceneBuilder.Box(v, "Vend_Body", vp + new Vector3(0, 0.92f, 0.07f), new Vector3(1.0f, 1.84f, 0.58f), red);
        SceneBuilder.Box(v, "Vend_Body", vp + new Vector3(0, y0 / 2f, fz), new Vector3(1.0f, y0, fd), red);
        SceneBuilder.Box(v, "Vend_Body", vp + new Vector3(0, (y1 + 1.84f) / 2f, fz), new Vector3(1.0f, 1.84f - y1, fd), red);
        foreach (float sx in new[] { -1f, 1f })
            SceneBuilder.Box(v, "Vend_Body", vp + new Vector3(sx * (0.5f + x1) / 2f, (y0 + y1) / 2f, fz), new Vector3(0.5f - x1, y1 - y0, fd), red);
        SceneBuilder.Box(v, "Vend_Foot", vp + new Vector3(0, 0.04f, 0), new Vector3(0.96f, 0.08f, 0.68f), frame);

        // 불 켜진 뒤판 (이름 Vend_Face: 조준·연출이 찾는다)
        var back = SceneBuilder.Mat("Vend_Light", new Color(0.86f, 0.90f, 0.92f), 0.3f, new Color(0.62f, 0.68f, 0.72f));
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "Vend_Face";
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(v, false);
        q.transform.SetPositionAndRotation(vp + new Vector3(0, (y0 + y1) / 2f, fz + fd / 2f - 0.004f), Quaternion.identity);
        q.transform.localScale = new Vector3(x1 - x0, y1 - y0, 1f);
        q.GetComponent<Renderer>().sharedMaterial = back;
        q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        // 진열창 위 형광등 띠
        SceneBuilder.Box(v, "Vend_Tube", vp + new Vector3(0, y1 - 0.02f, fz - 0.03f), new Vector3(x1 - x0 - 0.04f, 0.018f, 0.03f), SceneBuilder.Mat("Vend_Tube", Color.white, 0.3f, new Color(1.6f, 1.65f, 1.7f))).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        // 선반 네 칸, 한 칸에 일곱 개 (옛 그림의 배치 그대로)
        var grey = SceneBuilder.Mat("Vend_Shelf", new Color(0.70f, 0.72f, 0.74f), 0.4f);
        var tag = SceneBuilder.Mat("Vend_Tag", new Color(0.92f, 0.93f, 0.90f), 0.2f, new Color(0.30f, 0.31f, 0.30f));
        var btn = SceneBuilder.Mat("Vend_Button", new Color(0.85f, 0.15f, 0.12f), 0.5f, new Color(0.65f, 0.08f, 0.05f));
        var cols = new Dictionary<char, Color> {
            { 'g', new Color(0.15f, 0.55f, 0.33f) }, { 'p', new Color(0.46f, 0.24f, 0.56f) }, { 'b', new Color(0.11f, 0.36f, 0.68f) },
            { 'c', new Color(0.34f, 0.19f, 0.12f) }, { 'r', new Color(0.80f, 0.16f, 0.16f) }, { 'o', new Color(0.91f, 0.47f, 0.15f) },
            { 'y', new Color(0.94f, 0.71f, 0.16f) }, { 'w', new Color(0.90f, 0.91f, 0.91f) } };
        string[] rows = { "gpbpcro", "ycrcgco", "ogwcccg", "cycrwcw" };   // 위에서부터
        string[] kinds = { "BBBBCCB", "CBCCBCB", "BCBBCCB", "CBCBBCB" };  // B 병, C 캔
        var mats = new Dictionary<string, Material>();
        System.Func<string, Color, float, Material> M = (n, c, e) =>
        {
            Material m;
            if (!mats.TryGetValue(n, out m)) mats[n] = m = SceneBuilder.Mat(n, c, 0.55f, c * e);
            return m;
        };
        var cap = M("Vend_Cap", new Color(0.93f, 0.93f, 0.92f), 0.35f);
        var canTop = M("Vend_CanTop", new Color(0.72f, 0.73f, 0.75f), 0.30f);
        float pitch = (y1 - y0) / 4f;
        for (int row = 0; row < 4; row++)
        {
            float sy = y1 - (row + 1) * pitch;   // 선반 윗면
            SceneBuilder.Box(v, "Vend_Shelf", vp + new Vector3(0, sy - 0.006f, fz + 0.005f), new Vector3(x1 - x0, 0.012f, fd - 0.01f), grey);
            SceneBuilder.Box(v, "Vend_Tag", vp + new Vector3(0, sy - 0.026f, fz - fd / 2f + 0.012f), new Vector3(x1 - x0, 0.030f, 0.006f), tag);
            for (int k = 0; k < 7; k++)
            {
                float x = x0 + 0.063f + k * 0.1257f;
                var at = vp + new Vector3(x, sy, fz + 0.012f);
                var c = cols[rows[row][k]];
                string key = rows[row][k].ToString();
                SceneBuilder.Box(v, "Vend_Button", vp + new Vector3(x, sy - 0.026f, fz - fd / 2f + 0.007f), new Vector3(0.026f, 0.014f, 0.008f), btn);
                var g = new Geo();
                var band = new Geo();
                if (kinds[row][k] == 'C')
                {
                    // 캔 (지름 6.6cm, 높이 12.2cm): 몸통 색, 가운데 밝은 띠, 은색 뚜껑
                    Lathe(g, Prof(0f, 0f, 0.029f, 0f, 0.033f, 0.008f, 0.033f, 0.112f, 0.029f, 0.121f, 0f, 0.121f), 18);
                    Lathe(band, Prof(0.0335f, 0.046f, 0.0335f, 0.074f), 18);
                    var top = new Geo();
                    Lathe(top, Prof(0.0285f, 0.1215f, 0.0285f, 0.1235f, 0f, 0.1225f), 14);
                    Make(v, "Vend_Drink", top, canTop, at, Quaternion.identity);
                }
                else
                {
                    // 페트병 (지름 6.6cm, 높이 18cm): 몸통, 상표 띠, 흰 뚜껑
                    Lathe(g, Prof(0f, 0f, 0.030f, 0f, 0.033f, 0.010f, 0.033f, 0.110f, 0.028f, 0.140f, 0.016f, 0.158f, 0.0135f, 0.163f, 0f, 0.163f), 18);
                    Lathe(band, Prof(0.0335f, 0.050f, 0.0335f, 0.092f), 18);
                    var lid = new Geo();
                    Lathe(lid, Prof(0f, 0.161f, 0.0145f, 0.161f, 0.0145f, 0.180f, 0f, 0.180f), 12);
                    Make(v, "Vend_Drink", lid, cap, at, Quaternion.identity);
                }
                Make(v, "Vend_Drink", g, M("Vend_Drink_" + key, c, 0.32f), at, Quaternion.Euler(0, k * 37f, 0));
                Make(v, "Vend_Drink", band, M("Vend_Label_" + key, Color.Lerp(c, Color.white, 0.45f), 0.38f), at, Quaternion.Euler(0, k * 37f, 0));
            }
        }
        // 앞 유리 (거리의 불빛이 비친다)
        var glass = SceneBuilder.GlassMat("Glass_Vend", new Color(0.55f, 0.62f, 0.66f, 0.10f));
        var gq = GameObject.CreatePrimitive(PrimitiveType.Quad);
        gq.name = "Vend_Glass";
        Object.DestroyImmediate(gq.GetComponent<Collider>());
        gq.transform.SetParent(v, false);
        gq.transform.SetPositionAndRotation(vp + new Vector3(0, (y0 + y1) / 2f, fz - fd / 2f + 0.002f), Quaternion.identity);
        gq.transform.localScale = new Vector3(x1 - x0, y1 - y0, 1f);
        gq.GetComponent<Renderer>().sharedMaterial = glass;
        gq.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        // 아래 판: 문구·동전 넣는 곳·꺼내는 곳 (옛 앞면 그림의 아랫부분)
        Pic(v, "Vend_Panel", "Vend_Panel", vp + new Vector3(0, 0.215f + 0.537f / 2f, fz - fd / 2f - 0.003f), Quaternion.identity, 0.92f, 0.537f, 0.9f);
    }

    // 그림 한 장 (Assets/Art/Textures/Outside). glow > 0 이면 속에서 비친다. 그림의 일부만 쓸 때 scale·offset.
    // 그림을 입힌 재질 (상자에 바로 쓴다: 신문·잡지 표지, 전봇대 띠)
    public static Material TexMat(string name, string file, Color tint, float smooth)
    {
        var m = SceneBuilder.Mat(name, tint, smooth);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Outside/" + file + ".png");
        if (tex != null) { m.SetTexture("_BaseMap", tex); EditorUtility.SetDirty(m); }
        return m;
    }

    public static void Pic(Transform parent, string name, string file, Vector3 pos, Quaternion rot, float w, float h, float glow)
    {
        Pic(parent, name, file, pos, rot, w, h, glow, Vector2.one, Vector2.zero);
    }

    static void Pic(Transform parent, string name, string file, Vector3 pos, Quaternion rot, float w, float h, float glow, Vector2 scale, Vector2 offset)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Outside/" + file + ".png");
        var m = SceneBuilder.Mat("Pic_" + file, glow > 0f ? Color.white : new Color(0.75f, 0.75f, 0.75f), 0.25f, glow > 0f ? (Color?)(Color.white * glow) : null);
        if (tex != null)
        {
            m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", scale); m.SetTextureOffset("_BaseMap", offset);
            if (glow > 0f) { m.SetTexture("_EmissionMap", tex); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.white * glow); }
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
