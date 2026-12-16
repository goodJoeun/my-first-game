using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 워크인 냉장고 (PLAN_NEXT 4단계 잡무): 오른쪽 벽 냉장고 뒤편의 좁은 냉장실. 좌표는 StoreLayout.WalkIn*.
//  - 냉장고 칸 뒤가 열려 있어서 안에서 상품 사이로 매장이 보인다 (StoreGoods.Fridge 는 뒤판 대신 앵글 기둥만 둔다).
//  - 문은 냉장고 줄이 시작하는 곳 앞의 오른쪽 벽 (z 0.8 ~ 1.75). 단열문은 매장 쪽 벽에 붙도록 활짝 열려 있고,
//    문간에는 비닐 커튼이 늘어져 있다 (WalkIn_Strip: 충돌체 없음, 지나가면 StoreWorld 가 젖힌다).
//  - 바깥쪽 벽에는 음료 상자를 쌓은 앵글 선반, 문 옆 벽에 온도 기록표. 차가운 형광등 둘.
//  - 바깥(골목)에서 보면 매장 옆에 붙은 낮은 별채와 지붕 위 실외기 (Exterior, OutsideBuilder 가 부른다).
// 이름 규칙: WalkIn_Shell* 은 벽·바닥처럼 굽고(모서리 그대로), WalkIn_Strip 은 굽지 않는다 (StoreLighting).
public static class StoreWalkIn
{
    static System.Random rng;

    // 매장 안쪽. 형광등 둘(빛)을 돌려주고 막대는 tubes 에 담는다 (정전·깜빡임 때 매장 등과 같이 어두워진다).
    public static List<Light> Build(Transform store, List<Renderer> tubes)
    {
        rng = new System.Random(41);
        var root = new GameObject("WalkIn").transform;
        root.SetParent(store);
        float x0 = StoreLayout.HalfWidth, x1 = StoreLayout.WalkInInnerX, z0 = StoreLayout.WalkInZ0, z1 = StoreLayout.WalkInZ1, h = StoreLayout.WalkInHeight;
        float cx = (x0 + x1) / 2f, cz = (z0 + z1) / 2f, w = x1 - x0, len = z1 - z0;

        var panel = SceneBuilder.Mat("WalkIn_Panel", new Color(0.83f, 0.87f, 0.89f), 0.45f);
        var floor = SceneBuilder.Mat("WalkIn_Floor", new Color(0.34f, 0.36f, 0.37f), 0.32f);
        var seam = SceneBuilder.Mat("WalkIn_Seam", new Color(0.55f, 0.58f, 0.6f), 0.5f);
        var steel = SceneBuilder.Mat("Fixture_Steel", new Color(0.78f, 0.79f, 0.8f), 0.6f);
        var dark = SceneBuilder.Mat("Fixture_Dark", new Color(0.18f, 0.19f, 0.2f), 0.4f);

        // --- 껍데기: 바닥, 천장, 바깥쪽 벽, 양 끝 벽
        // 12-16 z-fighting: 매장 쪽 끝(x0)은 매장 오른쪽 벽 안쪽 면과 같은 평면이라 벽에 판넬 띠가 번쩍였다 → 4mm 벽 속으로.
        // 바닥 윗면은 골목 바닥(Alley_Ground, 윗면 y 0)과 겹쳐 워크인 바닥이 번쩍였다 → 2mm 위로.
        const float into = 0.004f;
        SceneBuilder.Box(root, "WalkIn_ShellFloor", new Vector3(cx + into / 2f, -0.048f, cz), new Vector3(w - into, 0.1f, len), floor);
        SceneBuilder.Box(root, "WalkIn_ShellCeiling", new Vector3(cx + into / 2f, h + 0.05f, cz), new Vector3(w - into, 0.1f, len), panel);
        SceneBuilder.Box(root, "WalkIn_ShellWall", new Vector3(x1 + 0.05f, h / 2f, cz), new Vector3(0.1f, h + 0.2f, len + 0.2f), panel);
        foreach (float z in new[] { z0 - 0.05f, z1 + 0.05f })
            SceneBuilder.Box(root, "WalkIn_ShellWall", new Vector3(cx + 0.05f + into / 2f, h / 2f, z), new Vector3(w + 0.1f - into, h + 0.2f, 0.1f), panel);
        // 단열 판넬 이음매 (세로로 1m 마다, 천장은 가로로)
        for (float z = z0 + 1.0f; z < z1 - 0.3f; z += 1.0f)
        {
            SceneBuilder.Box(root, "WalkIn_Seam", new Vector3(x1 - 0.004f, h / 2f, z), new Vector3(0.008f, h, 0.014f), seam).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            SceneBuilder.Box(root, "WalkIn_Seam", new Vector3(cx, h - 0.004f, z), new Vector3(w, 0.008f, 0.014f), seam).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        // 바닥 배수구와 문턱 철판
        SceneBuilder.Box(root, "WalkIn_Drain", new Vector3(x0 + 0.45f, 0.003f, z0 + 2.6f), new Vector3(0.22f, 0.006f, 0.22f), dark).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        SceneBuilder.Box(root, "WalkIn_Threshold", new Vector3(x0 + 0.02f, 0.006f, (StoreLayout.WalkInDoorZ0 + StoreLayout.WalkInDoorZ1) / 2f), new Vector3(0.24f, 0.012f, StoreLayout.WalkInDoorZ1 - StoreLayout.WalkInDoorZ0), steel);

        // --- 앵글 선반 (바깥쪽 벽): 음료 상자를 층층이
        float rx0 = x1 - 0.38f, rz0 = StoreLayout.FridgeCenter.z - StoreLayout.FridgeLength / 2f, rz1 = z1 - 0.9f;
        float[] levels = { 0.10f, 0.58f, 1.06f, 1.54f };
        for (float z = rz0; z <= rz1 + 0.01f; z += (rz1 - rz0) / 4f)
            foreach (float x in new[] { rx0 + 0.02f, x1 - 0.03f })
                SceneBuilder.Box(root, "WalkIn_RackPost", new Vector3(x, 1.0f, z), new Vector3(0.035f, 2.0f, 0.035f), steel);
        foreach (float y in levels)
        {
            SceneBuilder.Box(root, "WalkIn_RackShelf", new Vector3((rx0 + x1) / 2f, y, (rz0 + rz1) / 2f), new Vector3(x1 - rx0, 0.02f, rz1 - rz0 + 0.04f), steel);
            for (float z = rz0 + 0.05f; z < rz1 - 0.2f;)
            {
                float bw = new[] { 0.30f, 0.36f, 0.42f }[rng.Next(3)];   // 몇 가지 규격 상자 (같은 크기는 메시를 같이 쓴다)
                if (rng.NextDouble() < 0.18) { z += bw * 0.6f; continue; }   // 빈 자리
                int stack = y > 1.4f ? 1 : 1 + rng.Next(0, 2);
                float bh = rng.NextDouble() < 0.5 ? 0.20f : 0.26f, yy = y + 0.01f;
                for (int s = 0; s < stack; s++)
                {
                    Case(root, new Vector3(rx0 + 0.19f + (float)(rng.NextDouble() - 0.5) * 0.04f, yy, z + bw / 2f), new Vector3(0.32f, bh, bw - 0.02f), (float)(rng.NextDouble() - 0.5) * 6f);
                    yy += bh;
                }
                z += bw;
            }
        }
        // 안쪽 끝: 바닥에 쌓인 우유 상자와 골판지 상자 (실사 소품)
        var props = new GameObject("Props_WalkIn").transform;
        props.SetParent(root);
        var crate = StoreProps.Place(props, "plastic_crate_01", "WalkInCrate", new Vector3(x1 - 0.32f, 0, z1 - 0.42f), 6f);
        StoreProps.Place(props, "plastic_crate_01", "WalkInCrate", new Vector3(x1 - 0.3f, StorePropsTop(crate), z1 - 0.4f), -3f);
        StoreProps.Place(props, "cardboard_box_01", "WalkInBox", new Vector3(x0 + 0.42f, 0, z1 - 0.35f), 18f);

        // --- 냉장고 칸 뒤 (상품을 뒤에서 채우는 쪽): 문마다 세로 앵글과 칸 표지 띠
        for (int k = 0; k <= 6; k++)
        {
            float z = StoreLayout.FridgeCenter.z - StoreLayout.FridgeLength / 2f + 0.1f + 1.1f * k;
            SceneBuilder.Box(root, "WalkIn_BackPost", new Vector3(x0 - 0.015f, 1.1f, z), new Vector3(0.03f, 1.9f, 0.045f), steel);
        }

        // 채워 둔 칸: 아래 두 단 뒤쪽에 뜯지 않은 음료 상자 (채울 맥주·우유 문은 비워 둔다)
        foreach (int k in new[] { 1, 3, 4, 5 })
            for (int lv = 0; lv < 2; lv++)
            {
                if (rng.NextDouble() < 0.3) continue;
                float y = 0.215f + lv * 0.292f;
                Case(root, new Vector3(x0 - 0.13f, y, StoreLayout.FridgeDoorZ(k) + (float)(rng.NextDouble() - 0.5) * 0.1f), new Vector3(0.2f, 0.20f, 0.84f), (float)(rng.NextDouble() - 0.5) * 3f);
            }

        // --- 문간: 철 문틀, 활짝 열린 단열문(매장 쪽 벽에 붙음), 비닐 커튼
        float dz0 = StoreLayout.WalkInDoorZ0, dz1 = StoreLayout.WalkInDoorZ1, dh = 2.08f;
        // 문틀 기둥은 문간 쪽으로 3mm 더 나와 매장 벽의 문간 면을 덮는다 (같은 평면이면 z-fighting, 12-16)
        foreach (float z in new[] { dz0 - 0.0285f, dz1 + 0.0285f })
            SceneBuilder.Box(root, "WalkIn_DoorFrame", new Vector3(x0 + 0.05f, dh / 2f, z), new Vector3(0.16f, dh, 0.063f), steel);
        SceneBuilder.Box(root, "WalkIn_DoorFrame", new Vector3(x0 + 0.05f, dh + 0.03f, (dz0 + dz1) / 2f), new Vector3(0.16f, 0.06f, dz1 - dz0 + 0.12f), steel);
        var leaf = new GameObject("WalkIn_Door").transform;
        leaf.SetParent(root, false);
        leaf.position = new Vector3(x0 - 0.15f, 0, dz0 - 0.03f);
        leaf.rotation = Quaternion.Euler(0, 180f, 0);   // 경첩(앞쪽 문틀)을 축으로 매장 쪽으로 활짝: 문짝이 벽에 붙는다 (바깥면·손잡이가 벽 쪽, 안쪽 면이 매장 쪽)
        float lw = dz1 - dz0;
        Child(leaf, "WalkIn_DoorLeaf", new Vector3(0, 1.02f, lw / 2f), new Vector3(0.09f, 2.02f, lw), panel);
        Child(leaf, "WalkIn_DoorEdge", new Vector3(0, 1.02f, lw - 0.01f), new Vector3(0.1f, 2.02f, 0.025f), steel);
        Child(leaf, "WalkIn_DoorHandle", new Vector3(-0.08f, 1.05f, lw - 0.12f), new Vector3(0.05f, 0.05f, 0.26f), steel);
        Child(leaf, "WalkIn_DoorHandle", new Vector3(-0.06f, 1.05f, lw - 0.24f), new Vector3(0.05f, 0.09f, 0.05f), steel);
        Child(leaf, "WalkIn_DoorHinge", new Vector3(0.0f, 0.35f, 0.01f), new Vector3(0.12f, 0.16f, 0.04f), steel);
        Child(leaf, "WalkIn_DoorHinge", new Vector3(0.0f, 1.7f, 0.01f), new Vector3(0.12f, 0.16f, 0.04f), steel);
        Child(leaf, "WalkIn_DoorKick", new Vector3(0.047f, 0.15f, lw / 2f), new Vector3(0.006f, 0.28f, lw - 0.06f), steel);
        // 비닐 커튼: 위 봉에 매달린 반투명 띠. 띠마다 위쪽 끝이 축이다.
        var strip = SceneBuilder.GlassMat("WalkIn_Strip", new Color(0.78f, 0.88f, 0.92f, 0.32f));
        SceneBuilder.Box(root, "WalkIn_StripRail", new Vector3(x0 + 0.1f, dh - 0.02f, (dz0 + dz1) / 2f), new Vector3(0.03f, 0.03f, dz1 - dz0), steel);
        int strips = 7;
        float sw = (dz1 - dz0) / strips;
        for (int i = 0; i < strips; i++)
        {
            var pivot = new GameObject("WalkIn_StripPivot").transform;
            pivot.SetParent(root, false);
            pivot.position = new Vector3(x0 + 0.1f, dh - 0.03f, dz0 + sw * (i + 0.5f));
            var s = Child(pivot, "WalkIn_Strip", new Vector3(0, -(dh - 0.05f) / 2f, 0), new Vector3(0.003f, dh - 0.05f, sw + 0.02f), strip);
            s.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // --- 온도 기록표 (문 옆 바깥쪽 벽), 온도계
        var paper = SceneBuilder.Mat("WalkIn_Paper", new Color(0.93f, 0.92f, 0.86f), 0.15f);
        var clip = SceneBuilder.Mat("WalkIn_Clip", new Color(0.36f, 0.27f, 0.17f), 0.3f);
        var tp = new Vector3(x1 - 0.012f, 1.42f, StoreLayout.WalkInDoorZ0 + 0.55f);
        SceneBuilder.Box(root, "WalkIn_TempBoard", tp, new Vector3(0.012f, 0.34f, 0.24f), clip);
        SceneBuilder.Box(root, "WalkIn_TempSheet", tp + new Vector3(-0.008f, -0.02f, 0), new Vector3(0.004f, 0.28f, 0.21f), paper).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        for (int r = 0; r < 7; r++)
            SceneBuilder.Box(root, "WalkIn_TempLine", tp + new Vector3(-0.011f, 0.09f - r * 0.032f, 0), new Vector3(0.002f, 0.004f, 0.18f), dark).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        SceneBuilder.Box(root, "WalkIn_TempClip", tp + new Vector3(-0.01f, 0.15f, 0), new Vector3(0.02f, 0.03f, 0.09f), steel);
        var meter = new Vector3(x1 - 0.03f, 1.62f, StoreLayout.WalkInDoorZ0 + 0.18f);
        SceneBuilder.Box(root, "WalkIn_Thermo", meter, new Vector3(0.05f, 0.11f, 0.08f), dark);
        SceneBuilder.Box(root, "WalkIn_ThermoFace", meter + new Vector3(-0.026f, 0.01f, 0), new Vector3(0.004f, 0.04f, 0.06f),
            SceneBuilder.Mat("WalkIn_ThermoLcd", new Color(0.55f, 0.75f, 0.6f), 0.4f, new Color(0.2f, 0.45f, 0.3f))).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        // --- 형광등: 차가운 빛 둘 (문 쪽, 안쪽). 그림자 없음.
        var tubeMat = SceneBuilder.Mat("WalkIn_Tube", Color.white, 0.2f, new Color(0.8f, 0.92f, 1f) * 1.2f);
        var lights = new List<Light>();
        foreach (float z in new[] { z0 + 1.9f, z0 + 5.6f })
        {
            SceneBuilder.Box(root, "WalkIn_Fixture", new Vector3(cx + 0.15f, h - 0.03f, z), new Vector3(0.14f, 0.05f, 1.22f), steel).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var tube = SceneBuilder.Box(root, "Tube_WalkIn", new Vector3(cx + 0.15f, h - 0.065f, z), new Vector3(0.05f, 0.03f, 1.16f), tubeMat).GetComponent<Renderer>();
            tube.shadowCastingMode = ShadowCastingMode.Off;
            tubes.Add(tube);
            var l = SceneBuilder.NewLight(root, "WalkInLight", LightType.Point, new Vector3(cx + 0.1f, h - 0.25f, z), new Color(0.78f, 0.9f, 1f), 0.30f, 3.6f, LightShadows.None);
            l.bounceIntensity = 0.5f;
            lights.Add(l);
        }
        return lights;
    }

    // 바깥 별채의 앞뒤 끝 (매장 오른쪽 외벽은 이 사이가 별채에 덮인다)
    public const float ExteriorZ0 = StoreLayout.WalkInZ0 - 0.26f, ExteriorZ1 = StoreLayout.WalkInZ1 + 0.26f;

    // 바깥: 골목 쪽으로 튀어나온 별채 (외벽·지붕·실외기). OutsideBuilder 가 매장 오른쪽 외벽을 이 앞뒤로 나눈다.
    public static void Exterior(Transform root, Material facade, Material metal)
    {
        float x0 = StoreLayout.HalfWidth + 0.1f, xo = StoreLayout.WalkInOuterX, z0 = ExteriorZ0, z1 = ExteriorZ1, top = StoreLayout.WalkInHeight + 0.35f;
        float cz = (z0 + z1) / 2f;
        SceneBuilder.Box(root, "Building_WalkIn", new Vector3(xo - 0.08f, top / 2f, cz), new Vector3(0.16f, top, z1 - z0), facade);
        foreach (float z in new[] { z0 + 0.08f, z1 - 0.08f })
            SceneBuilder.Box(root, "Building_WalkIn", new Vector3((x0 + xo) / 2f, top / 2f, z), new Vector3(xo - x0, top, 0.16f), facade);
        SceneBuilder.Box(root, "Building_WalkInRoof", new Vector3((x0 + xo) / 2f + 0.04f, top + 0.04f, cz), new Vector3(xo - x0 + 0.12f, 0.08f, z1 - z0 + 0.12f), metal);
        // 지붕 위 실외기 (팬 망) — 골목에서 올려다보인다
        var unit = new Vector3((x0 + xo) / 2f + 0.1f, top + 0.08f, cz + 1.2f);
        var grey = SceneBuilder.Mat("WalkIn_Condenser", new Color(0.72f, 0.73f, 0.72f), 0.35f);
        SceneBuilder.Box(root, "Alley_Condenser", unit + new Vector3(0, 0.34f, 0), new Vector3(0.62f, 0.68f, 0.86f), grey);
        SceneBuilder.Prim(root, "Alley_CondenserFan", PrimitiveType.Cylinder, unit + new Vector3(0.315f, 0.36f, 0), new Vector3(0.5f, 0.006f, 0.5f), metal).transform.rotation = Quaternion.Euler(0, 0, 90f);
        SceneBuilder.Box(root, "Alley_CondenserPipe", new Vector3(xo + 0.03f, top * 0.6f, cz + 1.6f), new Vector3(0.05f, top * 0.8f, 0.05f), metal);
    }

    // 음료 상자: 골판지 몸통과 인쇄 띠, 위에 병뚜껑이 보이는 것도 있다
    static void Case(Transform root, Vector3 bottom, Vector3 size, float yaw)
    {
        var tones = new[] { new Color(0.62f, 0.48f, 0.32f), new Color(0.7f, 0.56f, 0.38f), new Color(0.55f, 0.42f, 0.29f) };
        var bands = new[] { new Color(0.12f, 0.32f, 0.62f), new Color(0.72f, 0.12f, 0.1f), new Color(0.1f, 0.45f, 0.22f), new Color(0.85f, 0.7f, 0.12f) };
        int t = rng.Next(tones.Length), b = rng.Next(bands.Length);
        var body = SceneBuilder.Box(root, "WalkIn_Case", bottom + Vector3.up * size.y / 2f, size, SceneBuilder.Mat("WalkIn_Case" + t, tones[t], 0.15f));
        body.transform.rotation = Quaternion.Euler(0, yaw, 0);
        var band = SceneBuilder.Box(root, "WalkIn_CaseBand", Vector3.zero, new Vector3(size.x + 0.004f, size.y * 0.28f, size.z + 0.004f), SceneBuilder.Mat("WalkIn_Band" + b, bands[b], 0.25f));
        band.transform.SetPositionAndRotation(bottom + Vector3.up * size.y * 0.6f, body.transform.rotation);
        band.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    static GameObject Child(Transform parent, string name, Vector3 local, Vector3 scale, Material mat)
    {
        var go = SceneBuilder.Box(parent, name, Vector3.zero, scale, mat);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.identity;
        return go;
    }

    static float StorePropsTop(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return go.transform.position.y;
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b.max.y;
    }
}
