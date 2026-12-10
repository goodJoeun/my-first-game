using UnityEngine;
using UnityEngine.Rendering;

// 창고 (12-10, '창고 정리' 잡무): 왼쪽 벽 창고 문 너머의 좁은 방. 좌표는 StoreLayout.Storage*. 문짝(Storage_Door)은 SceneBuilder 가 짓는다.
//  - 들어서면 맞은편(안쪽 벽)에 앵글 선반이 길게 서 있고 가운데 기둥에 재고표가 걸려 있다.
//  - 오른쪽(출입문 쪽) 끝은 가로지른 선반이 막고 있어서, 그 뒤 구석(z 2.2 ~ 3.3)은 안쪽 벽 옆 좁은 틈으로만 들어가 보인다.
//    선반 뒤에는 합판을 대어 구석이 비치지 않는다. 형광등 빛도 선반에 가려 구석은 늘 어둑하다.
//  - 왼쪽(뒷벽 쪽) 끝은 직원 사물함과 플라스틱 의자, 문 쪽 벽 왼편에 세제·휴지를 얹은 낮은 선반.
//  - 천장 가운데 형광등 하나: 아래를 비추는 스포트(그림자 있음)와 약한 채움 빛. 평소엔 꺼져 있고 문을 열면 켜진다 (StoreWorld.Storage.cs).
//    두 빛은 튀는 빛을 굽지 않는다(bounceIntensity 0): 불 꺼진 창고가 구운 빛으로 밝아 보이지 않게. 매장 등과 따로 켜고 끈다.
// 이름 규칙: Storage_Shell* 은 벽·바닥처럼 굽고(모서리 그대로), Tube_Storage 는 굽지 않는다. Storage_Door·Storage_Handle 로 시작하는 이름은
// 문짝만 쓴다 (StoreLighting 이 굽지 않는 이름, StoreWorld 가 이름으로 문을 찾는다).
public static class StoreStorage
{
    static System.Random rng;

    public static void Build(Transform store)
    {
        rng = new System.Random(53);
        var root = new GameObject("StorageRoom").transform;
        root.SetParent(store);
        float xw = StoreLayout.StorageWallX, xi = StoreLayout.StorageInnerX, z0 = StoreLayout.StorageZ0, z1 = StoreLayout.StorageZ1, h = StoreLayout.StorageHeight;
        float cx = (xw + xi) / 2f, cz = (z0 + z1) / 2f, w = xw - xi, len = z1 - z0;

        var wall = SceneBuilder.Mat("Storage_Wall", new Color(0.72f, 0.71f, 0.67f), 0.2f);
        StoreSurfaces.Apply(wall, "Wall_Plaster", 1.6f, 0.45f, 0.25f);
        var floor = SceneBuilder.Mat("Storage_Floor", new Color(0.52f, 0.51f, 0.49f), 0.3f);
        StoreSurfaces.Apply(floor, "Concrete_Rough", 2.4f, 0.5f, 0.3f);
        var angle = SceneBuilder.Mat("Storage_Angle", new Color(0.66f, 0.68f, 0.68f), 0.35f);
        var shelfMat = SceneBuilder.Mat("Storage_ShelfPlate", new Color(0.58f, 0.6f, 0.61f), 0.4f);
        var steel = SceneBuilder.Mat("Fixture_Steel", new Color(0.78f, 0.79f, 0.8f), 0.6f);
        var dark = SceneBuilder.Mat("Fixture_Dark", new Color(0.18f, 0.19f, 0.2f), 0.4f);
        var paper = SceneBuilder.Mat("WalkIn_Paper", new Color(0.93f, 0.92f, 0.86f), 0.15f);
        var ply = SceneBuilder.Mat("Storage_Plywood", new Color(0.62f, 0.5f, 0.36f), 0.15f);

        // --- 껍데기: 바닥, 천장, 안쪽 벽, 양 끝 벽 (문 쪽 벽은 매장 왼쪽 벽 Wall_Left 의 뒷면)
        SceneBuilder.Box(root, "Storage_ShellFloor", new Vector3(cx, -0.05f, cz), new Vector3(w, 0.1f, len), floor);
        SceneBuilder.Box(root, "Storage_ShellCeiling", new Vector3(cx, h + 0.05f, cz), new Vector3(w, 0.1f, len), wall);
        SceneBuilder.Box(root, "Storage_ShellWall", new Vector3(xi - 0.05f, h / 2f, cz), new Vector3(0.1f, h + 0.2f, len + 0.2f), wall);
        foreach (float z in new[] { z0 - 0.05f, z1 + 0.05f })
            SceneBuilder.Box(root, "Storage_ShellWall", new Vector3(cx - 0.05f, h / 2f, z), new Vector3(w + 0.1f, h + 0.2f, 0.1f), wall);
        // 문 쪽 벽 안쪽 면 (매장 벽의 뒷면을 창고 벽 재질로 덮는다)
        float dz0 = StoreLayout.StorageDoorZ0, dz1 = StoreLayout.StorageDoorZ1, dh = StoreLayout.StorageDoorH;
        SceneBuilder.Box(root, "Storage_ShellLining", new Vector3(xw - 0.006f, h / 2f, (z0 + dz0) / 2f), new Vector3(0.012f, h, dz0 - z0), wall);
        SceneBuilder.Box(root, "Storage_ShellLining", new Vector3(xw - 0.006f, h / 2f, (dz1 + z1) / 2f), new Vector3(0.012f, h, z1 - dz1), wall);
        SceneBuilder.Box(root, "Storage_ShellLining", new Vector3(xw - 0.006f, (dh + h) / 2f, (dz0 + dz1) / 2f), new Vector3(0.012f, h - dh, dz1 - dz0), wall);
        // 문틀 (창고 쪽), 문턱 철판
        foreach (float z in new[] { dz0 - 0.03f, dz1 + 0.03f })
            SceneBuilder.Box(root, "Storage_Jamb", new Vector3(xw - 0.03f, dh / 2f, z), new Vector3(0.06f, dh, 0.06f), dark);
        SceneBuilder.Box(root, "Storage_Jamb", new Vector3(xw - 0.03f, dh + 0.03f, (dz0 + dz1) / 2f), new Vector3(0.06f, 0.06f, dz1 - dz0 + 0.12f), dark);
        SceneBuilder.Box(root, "Storage_Sill", new Vector3(xw + 0.04f, 0.005f, (dz0 + dz1) / 2f), new Vector3(0.26f, 0.01f, dz1 - dz0), steel);
        // 바닥 때: 문에서 안쪽으로 닳은 자리 (어두운 얼룩 판)
        var worn = SceneBuilder.Mat("Storage_FloorWorn", new Color(0.38f, 0.37f, 0.35f), 0.25f);
        SceneBuilder.Box(root, "Storage_ShellWorn", new Vector3(cx + 0.2f, 0.002f, (dz0 + dz1) / 2f), new Vector3(w - 0.5f, 0.004f, 0.8f), worn).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        // --- 안쪽 벽 앵글 선반 (z -1.05 ~ 1.6): 상자를 층층이, 가운데 기둥에 재고표
        float[] levels = { 0.10f, 0.56f, 1.02f, 1.48f, 1.94f };
        Rack(root, xi + 0.02f, xi + 0.54f, -1.05f, 1.6f, levels, 2.0f, angle, shelfMat, 4);
        var board = new Vector3(xi + 0.56f, 1.3f, 0.9f);
        SceneBuilder.Box(root, "Storage_Clipboard", board, new Vector3(0.012f, 0.32f, 0.23f), SceneBuilder.Mat("WalkIn_Clip", new Color(0.36f, 0.27f, 0.17f), 0.3f));
        SceneBuilder.Box(root, "Storage_Sheet", board + new Vector3(0.008f, -0.02f, 0), new Vector3(0.004f, 0.27f, 0.2f), paper).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        for (int r = 0; r < 8; r++)
            SceneBuilder.Box(root, "Storage_SheetLine", board + new Vector3(0.011f, 0.09f - r * 0.028f, 0), new Vector3(0.002f, 0.003f, 0.17f), dark).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        SceneBuilder.Box(root, "Storage_ClipMetal", board + new Vector3(0.01f, 0.15f, 0), new Vector3(0.02f, 0.03f, 0.09f), steel);

        // --- 가로지른 선반 (z 1.75 ~ 2.2): 구석을 가린다. 뒤(구석 쪽)에 합판.
        // 12-11: 안쪽 끝이 x -7.6 이면 안쪽 벽 선반 모서리(x -7.86, z 1.6)와 30cm 라 사람(지름 50cm)이 구석에 못 들어갔다
        // (봇은 순간이동이라 몰랐다). -7.2 로 줄여 68cm 틈을 낸다. 문간에서는 여전히 이 선반과 합판이 구석을 가린다.
        const float crossX0 = -7.2f;
        Rack(root, crossX0, xw - 0.04f, 1.75f, 2.2f, levels, 2.0f, angle, shelfMat, 4);
        SceneBuilder.Box(root, "Storage_RackBoard", new Vector3((crossX0 + xw - 0.04f) / 2f, 1.0f, 2.215f), new Vector3(xw - 0.04f - crossX0, 1.98f, 0.012f), ply);

        // --- 문 쪽 벽 왼편 낮은 선반 (z -1.0 ~ 0.25): 세제통·화장지 묶음
        float[] low = { 0.10f, 0.55f, 1.0f, 1.45f };
        Rack(root, xw - 0.46f, xw - 0.04f, -1.0f, 0.25f, low, 1.55f, angle, shelfMat, 0);
        var jug = new[] { new Color(0.15f, 0.42f, 0.75f), new Color(0.95f, 0.6f, 0.15f), new Color(0.2f, 0.62f, 0.32f) };
        for (int lv = 0; lv < 3; lv++)
            for (float z = -0.92f; z < 0.2f; z += 0.16f)
            {
                if (rng.NextDouble() < 0.25) continue;
                var y = low[lv] + 0.01f;
                if (lv == 1)   // 두루마리 화장지 묶음 (하얀 덩어리)
                {
                    if (z > 0.0f) continue;
                    SceneBuilder.Box(root, "Storage_Tissue", new Vector3(xw - 0.25f, y + 0.17f, z + 0.12f), new Vector3(0.3f, 0.34f, 0.3f), SceneBuilder.Mat("Storage_Tissue", new Color(0.93f, 0.93f, 0.9f), 0.1f));
                    z += 0.2f;
                    continue;
                }
                int c = rng.Next(jug.Length);
                SceneBuilder.Box(root, "Storage_Jug", new Vector3(xw - 0.2f + (float)(rng.NextDouble() - 0.5) * 0.06f, y + 0.15f, z), new Vector3(0.11f, 0.3f, 0.13f), SceneBuilder.Mat("Storage_Jug" + c, jug[c], 0.45f));
            }

        // --- 왼쪽 끝 (뒷벽 쪽): 직원 사물함 (두 칸), 의자, 상자
        var lockerMat = SceneBuilder.Mat("Storage_Locker", new Color(0.5f, 0.56f, 0.6f), 0.4f);
        float lx0 = xi + 0.05f, lx1 = xi + 0.85f, lzb = z0 + 0.02f, lzf = z0 + 0.5f, lh = 1.86f;
        SceneBuilder.Box(root, "Storage_Locker", new Vector3((lx0 + lx1) / 2f, lh / 2f, (lzb + lzf) / 2f), new Vector3(lx1 - lx0, lh, lzf - lzb), lockerMat);
        SceneBuilder.Box(root, "Storage_LockerSeam", new Vector3((lx0 + lx1) / 2f, lh / 2f + 0.04f, lzf + 0.002f), new Vector3(0.008f, lh - 0.16f, 0.006f), dark).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        foreach (float sx in new[] { -1f, 1f })
        {
            float dx = (lx0 + lx1) / 2f + sx * (lx1 - lx0) / 4f;
            SceneBuilder.Box(root, "Storage_LockerHandle", new Vector3((lx0 + lx1) / 2f + sx * 0.06f, 1.05f, lzf + 0.015f), new Vector3(0.02f, 0.12f, 0.025f), steel);
            for (int v = 0; v < 4; v++)
                SceneBuilder.Box(root, "Storage_LockerVent", new Vector3(dx, lh - 0.22f - v * 0.035f, lzf + 0.002f), new Vector3(0.2f, 0.012f, 0.006f), dark).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            SceneBuilder.Box(root, "Storage_LockerTag", new Vector3(dx, lh - 0.42f, lzf + 0.003f), new Vector3(0.09f, 0.035f, 0.004f), paper).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        var props = new GameObject("Props_Storage").transform;
        props.SetParent(root);
        StoreProps.Place(props, "plastic_monobloc_chair_01", "StorageChair", new Vector3(xw - 0.62f, 0, z0 + 0.42f), 205f);
        StoreProps.Place(props, "cardboard_box_01", "StorageBox", new Vector3(xw - 0.3f, 0, z0 + 0.3f), 8f);
        var crate = StoreProps.Place(props, "plastic_crate_01", "StorageCrate", new Vector3(lx1 + 0.3f, 0, z0 + 0.25f), -4f);
        StoreProps.Place(props, "plastic_crate_01", "StorageCrate", new Vector3(lx1 + 0.31f, Top(crate), z0 + 0.26f), 5f);
        // 뒷벽 위 근무 안내문 (빛바랜 종이 둘)
        foreach (var at in new[] { new Vector3(xw - 0.55f, 1.55f, z0 + 0.004f), new Vector3(xw - 0.9f, 1.45f, z0 + 0.004f) })
            SceneBuilder.Box(root, "Storage_Notice", at, new Vector3(0.21f, 0.3f, 0.004f), SceneBuilder.Mat("Storage_Notice", new Color(0.86f, 0.84f, 0.76f), 0.1f)).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        // --- 구석 (선반 뒤): 플라스틱 상자 더미와 골판지 상자. 컵라면 상자는 잡무가 있는 날 StoreWorld 가 쌓는다.
        var nook = StoreProps.Place(props, "plastic_crate_01", "StorageCrate", new Vector3(xw - 0.3f, 0, z1 - 0.28f), 3f);
        StoreProps.Place(props, "plastic_crate_01", "StorageCrate", new Vector3(xw - 0.31f, Top(nook), z1 - 0.27f), -6f);
        StoreProps.Place(props, "cardboard_box_01", "StorageBox", new Vector3(xi + 0.3f, 0, z1 - 0.3f), -20f);

        // --- 형광등: 천장 가운데 (문 앞), 아래를 비추는 스포트와 채움 빛. 둘 다 튀는 빛을 굽지 않는다.
        var tubeMat = SceneBuilder.Mat("Storage_Tube", Color.white, 0.2f, new Color(1f, 0.96f, 0.88f) * 1.2f);
        float lz = 0.65f;
        SceneBuilder.Box(root, "Storage_Fixture", new Vector3(cx, h - 0.03f, lz), new Vector3(0.14f, 0.05f, 1.22f), steel).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        var tube = SceneBuilder.Box(root, "Tube_Storage", new Vector3(cx, h - 0.065f, lz), new Vector3(0.05f, 0.03f, 1.16f), tubeMat).GetComponent<Renderer>();
        tube.shadowCastingMode = ShadowCastingMode.Off;
        var spot = SceneBuilder.NewLight(root, "StorageLight", LightType.Spot, new Vector3(cx, h - 0.1f, lz), new Color(1f, 0.95f, 0.86f), 1.6f, 5.5f, LightShadows.Soft);
        spot.transform.rotation = Quaternion.Euler(90f, 0, 0);
        spot.spotAngle = 160f;
        spot.innerSpotAngle = 90f;
        spot.bounceIntensity = 0f;
        spot.shadowStrength = 0.92f;
        var fill = SceneBuilder.NewLight(root, "StorageFill", LightType.Point, new Vector3(cx + 0.2f, 1.7f, 1.2f), new Color(0.95f, 0.92f, 0.86f), 0.06f, 4.6f, LightShadows.None);
        fill.bounceIntensity = 0f;
    }

    // 앵글 선반: x0~x1, z0~z1 (긴 쪽을 따라 상자를 놓는다). fill: 아래부터 몇 단에 상자를 채우는가 (0 이면 비워 둔다)
    static void Rack(Transform root, float x0, float x1, float z0, float z1, float[] levels, float postH, Material angle, Material plate, int fill)
    {
        bool alongZ = (z1 - z0) >= (x1 - x0);
        float lenA = alongZ ? z1 - z0 : x1 - x0;
        int bays = Mathf.Max(1, Mathf.RoundToInt(lenA / 0.9f));
        for (int b = 0; b <= bays; b++)
        {
            float t = (float)b / bays;
            foreach (float s in new[] { 0f, 1f })
            {
                var p = alongZ ? new Vector3(Mathf.Lerp(x0 + 0.02f, x1 - 0.02f, s), postH / 2f, Mathf.Lerp(z0 + 0.02f, z1 - 0.02f, t))
                               : new Vector3(Mathf.Lerp(x0 + 0.02f, x1 - 0.02f, t), postH / 2f, Mathf.Lerp(z0 + 0.02f, z1 - 0.02f, s));
                SceneBuilder.Box(root, "Storage_RackPost", p, new Vector3(0.035f, postH, 0.035f), angle);
            }
        }
        foreach (float y in levels)
            if (y < postH)
                SceneBuilder.Box(root, "Storage_RackShelf", new Vector3((x0 + x1) / 2f, y, (z0 + z1) / 2f), new Vector3(x1 - x0, 0.02f, z1 - z0), plate);
        for (int lv = 0; lv < fill && lv < levels.Length; lv++)
        {
            float y = levels[lv] + 0.01f, room = (lv + 1 < levels.Length ? levels[lv + 1] : postH + 0.4f) - y - 0.04f;
            float depth = (alongZ ? x1 - x0 : z1 - z0) - 0.06f;
            for (float a = 0.04f; a < lenA - 0.2f;)
            {
                float bw = new[] { 0.3f, 0.36f, 0.44f }[rng.Next(3)];
                if (a + bw > lenA - 0.02f) break;
                if (rng.NextDouble() < 0.14) { a += bw * 0.5f; continue; }   // 빈 자리
                float bh = Mathf.Min(room, rng.NextDouble() < 0.5 ? 0.22f : 0.3f);
                int stack = room > bh * 2f + 0.02f && rng.NextDouble() < 0.4 ? 2 : 1;
                float yy = y, jit = (float)(rng.NextDouble() - 0.5) * 0.04f;
                for (int s = 0; s < stack; s++)
                {
                    var center = alongZ ? new Vector3((x0 + x1) / 2f + jit, yy, z0 + a + bw / 2f) : new Vector3(x0 + a + bw / 2f, yy, (z0 + z1) / 2f + jit);
                    var size = alongZ ? new Vector3(depth, bh, bw - 0.02f) : new Vector3(bw - 0.02f, bh, depth);
                    Case(root, center, size, (float)(rng.NextDouble() - 0.5) * 5f);
                    yy += bh;
                }
                a += bw;
            }
        }
    }

    // 골판지 상자: 몸통과 인쇄 띠 (컵라면·과자·생수 상자처럼 몇 가지 색)
    static void Case(Transform root, Vector3 bottom, Vector3 size, float yaw)
    {
        var tones = new[] { new Color(0.62f, 0.48f, 0.32f), new Color(0.7f, 0.56f, 0.38f), new Color(0.82f, 0.8f, 0.74f), new Color(0.55f, 0.42f, 0.29f) };
        var bands = new[] { new Color(0.72f, 0.12f, 0.1f), new Color(0.12f, 0.32f, 0.62f), new Color(0.85f, 0.7f, 0.12f), new Color(0.1f, 0.45f, 0.22f), new Color(0.9f, 0.45f, 0.1f) };
        int t = rng.Next(tones.Length), b = rng.Next(bands.Length);
        var body = SceneBuilder.Box(root, "Storage_Case", bottom + Vector3.up * size.y / 2f, size, SceneBuilder.Mat("Storage_Case" + t, tones[t], 0.15f));
        body.transform.rotation = Quaternion.Euler(0, yaw, 0);
        var band = SceneBuilder.Box(root, "Storage_CaseBand", Vector3.zero, new Vector3(size.x + 0.004f, size.y * 0.26f, size.z + 0.004f), SceneBuilder.Mat("Storage_Band" + b, bands[b], 0.25f));
        band.transform.SetPositionAndRotation(bottom + Vector3.up * size.y * 0.62f, body.transform.rotation);
        band.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    static float Top(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return go.transform.position.y;
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b.max.y;
    }
}
