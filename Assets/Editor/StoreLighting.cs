using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 매장 조명 굽기: 형광등의 직접광은 실시간(깜빡임·정전·흔들림 연출, 손님 그림자 단서)으로 두고,
// 벽·천장·바닥 사이를 튀는 간접광과 구석 어둠(AO)만 라이트맵에 굽는다 (Mixed / Baked Indirect).
// 움직이는 손님·상품은 라이트 프로브로, 반질한 바닥·유리 반사는 박스 투영 반사 프로브로 받는다.
public static class StoreLighting
{
    const string SettingsPath = "Assets/Art/Rendering/Store_Lighting.lighting";
    const string MeshPath = "Assets/Art/Meshes/StoreBoxes.asset";

    // 런타임에 숨기거나 움직이는 것(이상현상), 얇거나 투명한 것은 굽지 않고 프로브로 밝힌다.
    static readonly string[] DynamicPrefixes =
    {
        "Product", "Fridge_Bottle", "Counter_Rack_Item", "Fridge_Price", "Fridge_Sign", "Fridge_Led", "Fridge_Vent", "Fridge_Shelf", "Fridge_Handle", "Shelf_Sign", "Shelf_Post", "Shelf_Header", "Counter_Rack_Price", "Counter_Rack_Plate", "Cigarette_", "Register", "Counter_Scanner", "Counter_Card", "Counter_Mat", "Counter_Tray", "Counter_Small", "Door_Leaf", "Steamer_", "Coffee_Cups", "Coffee_Sign", "Coffee_Screen", "Coffee_Spout", "Vend_Face", "Promo_", "Atm_Key", "Atm_Sign", "Atm_Screen", "Umbrella_", "ShopSign_Face", "Eat_Stool", "Eat_Cup", "Street_Wire", "Street_Cone", "Street_UtilityPole", "Street_Transformer", "Street_WireCoil", "Street_GasPipe", "Street_CondenserFan", "Counter_Coin", "Counter_Note", "Hotwater_Bin", "Hotwater_Tap", "Hotwater_Sign", "Hotwater_Warn", "Hotwater_Microwave", "Hotwater_BinHole", "Freezer_", "Fresh_", "Magazine_", "Shelf_End_", "Store_Note", "Wall_Note", "Monitor_", "Storage_Door", "Storage_Handle", "Storage_Sign",
        "Phone", "Tube_", "Shelf_Price", "Monitor_Screen", "Glass_", "Fridge_Front",
        "Lamp", "Road_Paint", "Window_Frame",
        "WalkIn_Strip", "WalkIn_Thermo", "WalkIn_Temp", "Tube_WalkIn",
        "Vend_Drink", "Vend_Button", "Vend_Tag", "Vend_Shelf", "Vend_Tube", "Vend_Glass", "Vend_Face", "Counter_Bell",
    };

    // 장면을 저장한 뒤 부른다: 정적 표시, 프로브 배치, 굽기.
    public static void Bake(Transform store)
    {
        var settings = new LightingSettings
        {
            name = "Store_Lighting",
            bakedGI = true,
            realtimeGI = false,
            mixedBakeMode = MixedLightingMode.IndirectOnly,
            lightmapper = LightingSettings.Lightmapper.ProgressiveGPU,
            lightmapResolution = 20f,
            lightmapPadding = 4,
            lightmapMaxSize = 1024,
            directionalityMode = LightmapsMode.NonDirectional,
            lightmapCompression = LightmapCompression.HighQuality,
            ao = true,
            aoMaxDistance = 0.8f,
            aoExponentIndirect = 1f,
            maxBounces = 3,
            indirectScale = 0.45f,
            directSampleCount = 32,
            indirectSampleCount = 512,
            environmentSampleCount = 256,
            filteringMode = LightingSettings.FilterMode.Auto,
        };
        AssetDatabase.DeleteAsset(SettingsPath);
        AssetDatabase.CreateAsset(settings, SettingsPath);
        Lightmapping.lightingSettings = settings;

        MarkStatic(store);
        AddLightProbes(store);
        AddReflectionProbe(store);

        var t = System.Diagnostics.Stopwatch.StartNew();
        bool ok = Lightmapping.Bake();
        Debug.Log("STORELIGHTING bake=" + ok + " lightmaps=" + LightmapSettings.lightmaps.Length + " seconds=" + (int)t.Elapsed.TotalSeconds);
    }

    // 굽는 상자는 크기를 메시에 넣고 라이트맵 UV 를 새로 편다.
    // (기본 큐브를 늘리면 넓은 바닥 면과 1cm 모서리가 라이트맵에서 같은 넓이를 차지해 바닥이 뭉개진다.)
    // 텍스처 UV 는 면마다 미터 단위로 다시 매겨서, 상자 크기와 관계없이 타일 크기가 같게 보인다 (StoreSurfaces).
    static void MarkStatic(Transform store)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Art/Meshes")) AssetDatabase.CreateFolder("Assets/Art", "Meshes");
        AssetDatabase.DeleteAsset(MeshPath);
        Object container = null;
        var cache = new Dictionary<string, Mesh>();
        var props = store.Find("Props");   // 실사 소품은 프로브로 밝힌다 (StoreProps)
        var outside = store.Find("Outside");

        int beveled = 0, tris = 0;
        foreach (var mf in store.GetComponentsInChildren<MeshFilter>())
        {
            var r = mf.GetComponent<MeshRenderer>();
            if (r == null || mf.sharedMesh == null) continue;
            if (props != null && mf.transform.IsChildOf(props)) continue;
            bool dynamic = IsDynamic(mf.name);
            // 형광등 확산판은 굽지 않지만 반사 프로브에는 찍혀야 바닥·유리에 불빛이 길게 비친다 (12-09)
            if (mf.name.StartsWith("Tube_")) GameObjectUtility.SetStaticEditorFlags(mf.gameObject, StaticEditorFlags.ReflectionProbeStatic);

            if (mf.sharedMesh.name == "Cube" && !KeepCube(mf.name))
            {
                var s = mf.transform.lossyScale;
                bool structure = IsStructure(mf.name) || (outside != null && mf.transform.IsChildOf(outside) && Mathf.Min(s.x, Mathf.Min(s.y, s.z)) > 0.6f);
                float radius = structure ? 0f : Radius(mf.name, s);
                string key = s.x.ToString("0.###") + "x" + s.y.ToString("0.###") + "x" + s.z.ToString("0.###") + "r" + radius.ToString("0.####");
                Mesh mesh;
                if (!cache.TryGetValue(key, out mesh))
                {
                    if (radius > 0f)
                    {
                        float min = Mathf.Min(s.x, Mathf.Min(s.y, s.z));
                        mesh = StoreShapes.Bevel(s, radius, radius > min * 0.4f ? 4 : radius > 0.008f ? 3 : 2, min > 0.05f ? Mathf.Min(0.028f, min * 0.22f) : 0f);
                    }
                    else
                    {
                        mesh = Object.Instantiate(mf.sharedMesh);
                        var v = mesh.vertices;
                        for (int i = 0; i < v.Length; i++) v[i] = Vector3.Scale(v[i], s);
                        mesh.vertices = v;
                        var n = mesh.normals;
                        var uv = new Vector2[v.Length];
                        for (int i = 0; i < v.Length; i++)
                            uv[i] = Mathf.Abs(n[i].y) > 0.5f ? new Vector2(v[i].x, v[i].z)
                                  : Mathf.Abs(n[i].x) > 0.5f ? new Vector2(v[i].z, v[i].y)
                                  : new Vector2(v[i].x, v[i].y);
                        mesh.uv = uv;
                        mesh.RecalculateBounds();
                        mesh.RecalculateTangents();
                        Unwrapping.GenerateSecondaryUVSet(mesh);
                    }
                    mesh.name = "Box_" + key;
                    if (container == null) { AssetDatabase.CreateAsset(mesh, MeshPath); container = mesh; }
                    else AssetDatabase.AddObjectToAsset(mesh, container);
                    cache[key] = mesh;
                }
                mf.sharedMesh = mesh;
                // 크기를 메시에 구웠으니 배율은 1. 자식(문짝에 붙인 손잡이·표지판 등)은 세계 자리·크기를 그대로 둔다:
                // 그냥 1로 두면 자식의 지역 값이 옛 배율(0.06×2.1×1) 기준이라 문 앞으로 0.8m 튀어나오고 납작하게 구워졌다 (12-11).
                var kids = new List<Transform>(); var kidPos = new List<Vector3>(); var kidRot = new List<Quaternion>(); var kidScale = new List<Vector3>();
                foreach (Transform c in mf.transform) { kids.Add(c); kidPos.Add(c.position); kidRot.Add(c.rotation); kidScale.Add(c.lossyScale); }
                mf.transform.localScale = Vector3.one;
                for (int k = 0; k < kids.Count; k++)
                {
                    kids[k].SetPositionAndRotation(kidPos[k], kidRot[k]);
                    var ps = mf.transform.lossyScale;   // 문짝 위 배율 (보통 1)
                    kids[k].localScale = new Vector3(kidScale[k].x / ps.x, kidScale[k].y / ps.y, kidScale[k].z / ps.z);
                }
                beveled++;
                tris += mesh.triangles.Length / 3;
            }
            // 굽지 않는 것, 라이트맵 자리(uv2)가 없는 모델은 프로브로 밝힌다
            if (dynamic || mf.sharedMesh.uv2.Length == 0 || mf.sharedMesh.name == "Cube") continue;

            GameObjectUtility.SetStaticEditorFlags(mf.gameObject, StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
            r.receiveGI = ReceiveGI.Lightmaps;
            // 바깥은 어둡고 넓어서 해상도를 아낀다 (건물 덩어리는 더).
            if (outside != null && mf.transform.IsChildOf(outside)) r.scaleInLightmap = mf.name.StartsWith("Building") ? 0.12f : 0.3f;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("STORELIGHTING boxes=" + beveled + " tris=" + tris + " meshes=" + cache.Count);
    }

    // 크기를 나중에 바꾸거나 투명한 것: 그대로 둔다
    static bool KeepCube(string n) { return n.StartsWith("Tube_") || n.StartsWith("WalkIn_Strip") || n.StartsWith("Glass") || n == "Fridge_Front" || n == "Freezer_Lid" || n.StartsWith("Window") || n.StartsWith("Lamp") || n.StartsWith("Road_Paint") || n.StartsWith("Monitor_Screen"); }

    // 벽·바닥·건물: 모서리를 둥글리지 않는다
    static bool IsStructure(string n) { return n == "Floor" || n.StartsWith("WalkIn_Shell") || n.StartsWith("Storage_Shell") || n == "Ceiling" || n.StartsWith("Wall_") || n.StartsWith("Building") || n.StartsWith("Sidewalk") || n == "Road" || n.StartsWith("Alley") || n.StartsWith("Backlot") || n.StartsWith("Front_"); }

    // 모서리를 둥글릴 반지름 (m). 손잡이·봉은 관처럼, 큰 집기는 손에 잡힐 만큼, 얇은 판은 빛이 걸릴 만큼.
    static float Radius(string n, Vector3 s)
    {
        float min = Mathf.Min(s.x, Mathf.Min(s.y, s.z));
        if (n.Contains("Handle") || n.Contains("Tap") || n.Contains("LidBar") || n.Contains("_Vent")) return min * 0.49f;
        if (n.StartsWith("Freezer_Body")) return 0.045f;
        if (n.StartsWith("Hotwater_Dispenser")) return 0.030f;
        if (n == "Hotwater_Microwave") return 0.016f;
        if (n.StartsWith("Counter_Top")) return 0.016f;
        if (n.StartsWith("Counter_Body")) return 0.010f;
        if (n.StartsWith("Fridge_Canopy") || n.StartsWith("Fresh_Top")) return 0.018f;
        if (n.StartsWith("Fixture_")) return 0.009f;
        if (n.StartsWith("Curb")) return 0.030f;
        if (n.StartsWith("WalkIn_CaseBand") || n.StartsWith("WalkIn_Seam")) return 0f;   // 상자에 감긴 인쇄 띠, 판넬 이음매: 납작한 띠라 둥글리지 않는다
        if (n.StartsWith("Storage_CaseBand") || n.StartsWith("Storage_SheetLine") || n.StartsWith("Storage_LockerSeam") || n.StartsWith("Storage_LockerVent")) return 0f;   // 창고: 띠·줄·틈
        return Mathf.Clamp(min * 0.22f, 0.0009f, 0.009f);
    }

    static bool IsDynamic(string name)
    {
        foreach (var p in DynamicPrefixes) if (name.StartsWith(p)) return true;
        return false;
    }

    // 매장 안 1m 간격 격자 (진열대·계산대 속은 빼서 어두운 프로브가 손님을 물들이지 않게) + 창밖 손님 자리.
    static void AddLightProbes(Transform store)
    {
        var positions = new List<Vector3>();
        float[] ys = { 0.3f, 1.2f, 2.3f };
        for (float x = -5.5f; x <= 5.51f; x += 1f)
            for (float z = StoreLayout.BackZ + 0.3f; z <= StoreLayout.FrontZ + 2.5f; z += 1f)
                foreach (float y in ys)
                {
                    var p = new Vector3(x, y, z);
                    if (!InsideFurniture(p)) positions.Add(p);
                }
        // 창고 (StoreStorage): 통로와 선반 뒤 구석. 불을 끈 채로 구워서 거의 검다 (문간으로 새어 든 매장 빛만)
        foreach (float x in new[] { -7.7f, -6.8f })
            foreach (float z in new[] { -0.9f, 0.0f, 0.9f, 1.55f, 2.7f })
                foreach (float y in new[] { 0.3f, 1.2f, 2.2f })
                    positions.Add(new Vector3(x, y, z));
        // 바깥: 걸어 다니는 곳에 2m 간격 (바깥 순찰의 이상현상·손님이 주변 빛을 받게)
        for (float x = OutsideLayout.LeftEnd + 0.5f; x < OutsideLayout.RightEnd; x += 2f)
            for (float z = OutsideLayout.BackFence + 0.5f; z < OutsideLayout.FarFacade; z += 2f)
                foreach (float y in new[] { 0.4f, 1.6f, 3.2f })
                {
                    var p = new Vector3(x, y, z);
                    if (OutsideLayout.Walkable(p)) positions.Add(p);
                }
        var go = new GameObject("LightProbes");
        go.transform.SetParent(store);
        go.AddComponent<LightProbeGroup>().probePositions = positions.ToArray();
    }

    static bool InsideFurniture(Vector3 p)
    {
        for (int i = 0; i < StoreLayout.ShelfNames.Length; i++)
        {
            var c = StoreLayout.ShelfCenters[i];
            if (p.y < StoreLayout.ShelfHeights[i] && Mathf.Abs(p.x - c.x) < StoreLayout.ShelfDepths[i] / 2f + 0.1f
                && Mathf.Abs(p.z - c.z) < StoreLayout.ShelfLengths[i] / 2f + 0.1f) return true;
        }
        if (p.y < 1.5f && StoreLayout.InGondola(p, 0.05f)) return true;   // 곤돌라 끝 행사 매대
        if (p.y < 1f && Mathf.Abs(p.x) < 1.7f && p.z > -0.25f && p.z < 0.6f) return true;   // 계산대
        if (p.x > StoreLayout.FridgeFrontX && Mathf.Abs(p.z - StoreLayout.FridgeCenter.z) < StoreLayout.FridgeLength / 2f) return true;
        return false;
    }

    static void AddReflectionProbe(Transform store)
    {
        var go = new GameObject("ReflectionProbe");
        go.transform.SetParent(store);
        go.transform.position = new Vector3(0, 1.6f, StoreLayout.MidZ);
        var rp = go.AddComponent<ReflectionProbe>();
        rp.mode = ReflectionProbeMode.Baked;
        rp.boxProjection = true;
        rp.size = new Vector3(StoreLayout.HalfWidth * 2f, StoreLayout.Height + 0.2f, StoreLayout.Depth);
        rp.center = new Vector3(0, StoreLayout.Height / 2f - 1.6f, 0);
        rp.blendDistance = 0.5f;
        rp.resolution = 512;
        rp.hdr = true;
        rp.importance = 2;

        // 거리: 젖은 아스팔트에 간판·매장 불빛이 번지게 (12-09 밤). 매장 안은 위 프로브가 우선한다.
        var so = new GameObject("ReflectionProbe_Street");
        so.transform.SetParent(store);
        so.transform.position = new Vector3(2f, 1.5f, 15.5f);
        var sr = so.AddComponent<ReflectionProbe>();
        sr.mode = ReflectionProbeMode.Baked;
        sr.boxProjection = true;
        sr.size = new Vector3(30f, 9.4f, 13f);
        sr.center = new Vector3(2f, 3.05f, 1f);
        sr.blendDistance = 0.5f;
        sr.resolution = 256;
        sr.hdr = true;
        sr.importance = 1;
    }
}
