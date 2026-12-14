using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// 기본 도형으로 3D 편의점 매장을 만든다. 실제 에셋이 생기면 도형을 교체하면 된다.
// 배치 모드: Unity -batchmode -executeMethod SceneBuilder.Build
//
// 좌표 (미터)는 StoreLayout 에 모여 있다. 플레이어는 계산대 뒤 z=-0.9 에서 +z(출입문) 쪽을 본다.
public static class SceneBuilder
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string MatDir = "Assets/Art/Materials";

    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    // 계산대 앞 등. 손님 뒤로 비껴 비춰서 그림자가 계산대에 가리지 않는 바닥(z 2.6 너머)에 떨어진다 (그림자가 판별 단서).
    static readonly Vector3 CounterLightAt = new Vector3(1.0f, 2.9f, -1.15f);

    // URP 조명 세기 보정 (계산대 시점 캡처를 보며 맞춘 값)
    const float UrpSpotScale = 2f;
    const float UrpPointScale = 4f;

    [MenuItem("Tools/Build Main Scene")]
    public static void Build()
    {
        mats.Clear();
        StoreProps.ClearCache();
        StoreGoods.Load();
        StoreShapes.Begin();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.12f, 0.12f, 0.14f);
        RenderSettings.skybox = null;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.01f, 0.01f, 0.02f);
        RenderSettings.fogStartDistance = 10f;
        RenderSettings.fogEndDistance = 26f;

        var store = new GameObject("Store").transform;

        // --- 바닥 / 벽 / 천장 (StoreLayout: 가로 12m, 깊이 12m)
        float W = StoreLayout.HalfWidth * 2f, mid = StoreLayout.MidZ, depth = StoreLayout.Depth, front = StoreLayout.FrontZ;
        // 사진 질감: 60cm 연회색 포세린 타일 바닥, 60cm 텍스 타일 천장, 흰 페인트 벽 (StoreSurfaces, 출처 Textures/CREDITS.md)
        // 12-13 개편 (Docs/PLAN_STORE_REBRAND.md): 바닥은 요즘 체인 편의점의 광택 포세린 타일 (Tools/store/floor_tiles.py). 예전 40cm 테라조는 Floor_Terrazzo 에 남겨 둔다.
        var floorMat = Mat("Floor", new Color(0.93f, 0.93f, 0.92f), 0.62f);
        StoreSurfaces.Apply(floorMat, "Floor_Porcelain", 3.6f, 0.25f, 0.95f);
        Box(store, "Floor", new Vector3(0, -0.05f, mid), new Vector3(W, 0.1f, depth), floorMat);
        var ceilingMat = Mat("Ceiling", new Color(0.9f, 0.9f, 0.88f));
        StoreSurfaces.Apply(ceilingMat, "Ceiling_Tile", 3.6f, 0.8f, 0.5f);
        Box(store, "Ceiling", new Vector3(0, StoreLayout.Height + 0.05f, mid), new Vector3(W, 0.1f, depth), ceilingMat);
        var wall = Mat("Wall", new Color(0.9f, 0.9f, 0.87f));
        StoreSurfaces.Apply(wall, "Wall_Plaster", 2f, 0.35f, 0.5f);
        Box(store, "Wall_Back", new Vector3(0, 1.5f, StoreLayout.BackZ - 0.05f), new Vector3(W, 3, 0.1f), wall);
        // 왼쪽 벽: 창고 문간을 비운다 (문 너머는 창고 방, StoreStorage)
        {
            float lxw = -StoreLayout.HalfWidth - 0.05f, sz0 = StoreLayout.StorageDoorZ0, sz1 = StoreLayout.StorageDoorZ1, sdh = StoreLayout.StorageDoorH;
            Box(store, "Wall_Left", new Vector3(lxw, 1.5f, (StoreLayout.BackZ + sz0) / 2f), new Vector3(0.1f, 3, sz0 - StoreLayout.BackZ), wall);
            Box(store, "Wall_Left", new Vector3(lxw, (sdh + 3f) / 2f, (sz0 + sz1) / 2f), new Vector3(0.1f, 3f - sdh, sz1 - sz0), wall);   // 문 위
            Box(store, "Wall_Left", new Vector3(lxw, 1.5f, (sz1 + front) / 2f), new Vector3(0.1f, 3, front - sz1), wall);
        }
        // 오른쪽 벽: 워크인 냉장고 문간과 냉장고 칸 뒤(워크인 쪽으로 열림)를 비운다 (StoreWalkIn)
        {
            float rxw = StoreLayout.HalfWidth + 0.05f, dz0 = StoreLayout.WalkInDoorZ0, dz1 = StoreLayout.WalkInDoorZ1;
            float fz0 = StoreLayout.FridgeCenter.z - StoreLayout.FridgeLength / 2f, fz1 = StoreLayout.FridgeCenter.z + StoreLayout.FridgeLength / 2f;
            Box(store, "Wall_Right", new Vector3(rxw, 1.5f, (StoreLayout.BackZ + dz0) / 2f), new Vector3(0.1f, 3, dz0 - StoreLayout.BackZ), wall);
            Box(store, "Wall_Right", new Vector3(rxw, 2.55f, (dz0 + dz1) / 2f), new Vector3(0.1f, 0.9f, dz1 - dz0), wall);          // 문 위
            Box(store, "Wall_Right", new Vector3(rxw, 1.5f, (dz1 + fz0) / 2f), new Vector3(0.1f, 3, fz0 - dz1), wall);             // 문과 냉장고 사이
            Box(store, "Wall_Right", new Vector3(rxw, 2.53f, (fz0 + fz1) / 2f), new Vector3(0.1f, 0.94f, fz1 - fz0), wall);       // 냉장고 위
            Box(store, "Wall_Right", new Vector3(rxw, 1.5f, (fz1 + front) / 2f), new Vector3(0.1f, 3, front - fz1), wall);
        }
        var frame = Mat("Frame", new Color(0.2f, 0.22f, 0.25f), 0.6f);
        Box(store, "Front_Top", new Vector3(0, 2.75f, front + 0.05f), new Vector3(W, 0.5f, 0.12f), frame);
        // 앞벽 밑단은 출입구를 비운다 (한 장이면 드나드는 사람의 다리가 30cm 턱을 뚫고 지나간다, 12-13. StoreWorld.OpenDoorway 와 같은 치수)
        float sillIn = StoreLayout.DoorSillX, sillW = StoreLayout.HalfWidth - sillIn;
        foreach (float sx in new[] { -1f, 1f })
            Box(store, "Front_Bottom", new Vector3(sx * (sillIn + sillW / 2f), 0.15f, front + 0.05f), new Vector3(sillW, 0.3f, 0.12f), frame);
        Box(store, "Door_Sill", new Vector3(0, 0.006f, front + 0.05f), new Vector3(sillIn * 2f, 0.012f, 0.12f), Mat("Steel", new Color(0.62f, 0.64f, 0.67f), 0.55f));
        Box(store, "Door_Frame_L", new Vector3(-0.75f, 1.275f, front + 0.05f), new Vector3(0.08f, 2.55f, 0.14f), frame);
        Box(store, "Door_Frame_R", new Vector3(0.75f, 1.275f, front + 0.05f), new Vector3(0.08f, 2.55f, 0.14f), frame);
        // 투명한 앞 유리: 안에서는 어두운 길과 창밖에 선 손님이, 밖에서는 환한 매장이 보인다 (아침에는 StoreWorld 가 하늘색으로 채운다)
        var glassMat = GlassMat("Glass_Night", new Color(0.05f, 0.07f, 0.09f, 0.2f));
        // 밤의 통유리는 밝은 매장을 거울처럼 비춘다: 정면 반사를 유리 두 겹만큼 올린다 (12-09)
        if (glassMat.HasProperty("_WorkflowMode")) { glassMat.SetFloat("_WorkflowMode", 0f); glassMat.SetColor("_SpecColor", new Color(0.13f, 0.13f, 0.14f)); glassMat.EnableKeyword("_SPECULAR_SETUP"); EditorUtility.SetDirty(glassMat); }
        float glassW = StoreLayout.HalfWidth - 0.75f, glassX = 0.75f + glassW / 2f;
        var glassL = Box(store, "Glass_Left", new Vector3(-glassX, 1.45f, front + 0.05f), new Vector3(glassW, 2.3f, 0.04f), glassMat);
        var glassR = Box(store, "Glass_Right", new Vector3(glassX, 1.45f, front + 0.05f), new Vector3(glassW, 2.3f, 0.04f), glassMat);
        glassL.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        glassR.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        StoreFront.Build(store, frame);   // 유리 창살·붙인 포스터 (PLAN_POLISH 4-4)
        // 바깥(인도·도로·골목·뒷마당)은 소품을 놓은 뒤 OutsideBuilder 가 짓는다.

        // --- 창고 문 (왼쪽 벽 안쪽 구석)
        var storage = new GameObject("Storage").transform;
        storage.SetParent(store);
        var storageDoor = Box(storage, "Storage_Door", StoreLayout.StorageDoor, new Vector3(0.06f, 2.1f, 1.0f), Mat("Storage_Door", new Color(0.35f, 0.3f, 0.26f), 0.3f)).transform;
        // 손잡이·표지판은 문짝에 붙인다: 문이 열려도 제자리에 떠서 문간 머리 높이를 막았다 (12-11, StoreWorld.Storage.cs 도 런타임에 붙인다)
        Box(storage, "Storage_Handle", StoreLayout.StorageDoor + new Vector3(0.05f, -0.05f, -0.38f), new Vector3(0.05f, 0.04f, 0.14f), Mat("Frame", Color.black)).transform.SetParent(storageDoor, true);
        Box(storage, "Storage_Sign", StoreLayout.StorageDoor + new Vector3(0.04f, 0.75f, 0), new Vector3(0.02f, 0.18f, 0.5f), Mat("Storage_Sign", new Color(0.9f, 0.9f, 0.85f))).transform.SetParent(storageDoor, true);
        // 문 위 초록 비상구 표시등: 어두운 구석이 보일 만큼만 밝힌다
        var exitSign = Box(storage, "Storage_ExitSign", StoreLayout.StorageDoor + new Vector3(0.06f, 1.3f, 0), new Vector3(0.04f, 0.16f, 0.36f),
            Mat("Exit_Sign", new Color(0.2f, 0.8f, 0.4f), 0.2f, new Color(0.2f, 1.2f, 0.45f)));
        exitSign.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        NewLight(storage, "ExitLight", LightType.Point, StoreLayout.StorageDoor + new Vector3(0.6f, 1.2f, 0), new Color(0.55f, 1f, 0.7f), 0.35f, 3.5f, LightShadows.None);
        StoreStorage.Build(store);   // 문 너머 창고 방 (12-10, '창고 정리' 잡무)

        // --- 계산대
        var counter = new GameObject("Counter").transform;
        counter.SetParent(store);
        // 12-13 개편: 흰 몸통에 브랜드 앞판(StoreBrand.Inside, Counter_Panel), 밝은 회색 상판 (예전: 짙은 회색 시트지 몸통·회색 상판)
        Box(counter, "Counter_Body", new Vector3(0, 0.45f, 0.15f), new Vector3(3.2f, 0.9f, 0.7f), Mat("Counter", new Color(0.88f, 0.88f, 0.86f)));
        Box(counter, "Counter_Top", new Vector3(0, 0.93f, 0.15f), new Vector3(3.3f, 0.06f, 0.78f), Mat("Counter_Top", new Color(0.72f, 0.71f, 0.68f), 0.5f));
        StoreGoods.Pos(counter);
        var phone = StorePhone.Build(counter, new Vector3(-0.77f, 0.96f, -0.03f), -23f);   // CCTV 모니터 받침 왼쪽, 점원 쪽 (12-10: 모니터가 전화기 자리로, 12-11: 모니터가 안쪽으로 오면서 발 왼쪽으로)
        var itemsAnchor = new GameObject("ItemsAnchor").transform;
        itemsAnchor.SetParent(counter);
        itemsAnchor.localPosition = new Vector3(-0.3f, 0.96f, 0.2f);
        // 담배 진열장 (플레이어 뒤)
        StoreGoods.Cigarettes(counter);
        StoreGoods.CounterSmall(counter);

        // CCTV 모니터 (계산대 위 왼쪽, 전화기 뒤 기둥 받침)
        var monitor = StoreDevices.Monitor(counter);
        var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
        screen.name = "Monitor_Screen";
        Object.DestroyImmediate(screen.GetComponent<Collider>());
        screen.transform.SetParent(monitor, false);
        screen.transform.localPosition = new Vector3(0, 0, -0.0462f);   // 테두리보다 조금 들어간 화면
        screen.transform.localScale = new Vector3(0.448f, 0.328f, 1);
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        var screenMat = SaveMat("Monitor_Screen", new Material(unlit != null ? unlit : Shader.Find("Unlit/Texture")));
        screen.GetComponent<Renderer>().sharedMaterial = screenMat;
        screen.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        // --- 집기와 상품 (StoreGoods): 진열대 5, 계산대 앞 진열대, 조리대, 아이스크림 냉동고, 도시락 쇼케이스
        var fridgeGlass = GlassMat("Fridge_Glass", new Color(0.85f, 0.93f, 1f, 0.07f));
        StoreGoods.Shelves(store);
        StoreGoods.EndCaps(store);
        StoreGoods.CounterRack(store);
        StoreGoods.Hotwater(store);
        StoreGoods.Freezer(store, fridgeGlass);
        StoreGoods.FreshCase(store);
        StoreGoods.ExportCounterItems();
        StoreGoods.Footprints();
        var rng = new System.Random(7);

        // --- 신문·잡지 진열대 (왼쪽 유리창 앞)
        var mg = StoreLayout.MagazineRack;
        var mag = new GameObject("Magazine").transform;
        mag.SetParent(store);
        Box(mag, "Magazine_Rack", new Vector3(mg.x, 0.55f, mg.z), new Vector3(0.9f, 1.1f, 0.3f), Mat("Rack", Color.white));
        for (int tier = 0; tier < 3; tier++)
        {
            Box(mag, "Magazine_Ledge", new Vector3(mg.x, 0.42f + tier * 0.30f, mg.z - 0.165f), new Vector3(0.84f, 0.02f, 0.06f), Mat("Frame", Color.black));
            for (int k = 0; k < 5; k++)
            {
                if (rng.NextDouble() < 0.12) continue;
                int copies = 1 + rng.Next(0, 3);
                var c = Color.HSVToRGB((float)rng.NextDouble(), 0.25f + 0.3f * (float)rng.NextDouble(), 0.55f + 0.35f * (float)rng.NextDouble());
                // 색종이 칸이 아니라 표지가 보이게: 맨 위 단은 신문, 아래 두 단은 잡지 (Tools/story/review_art.py). c 는 난수 순서를 지키려고 그대로 뽑는다.
                // 상자에 그림을 바로 입히면 안 된다: 굽는 상자는 UV 가 미터 단위로 바뀌어(StoreLighting) 표지의 귀퉁이만 늘어나 보였다.
                // 상자는 종이 색으로 두고, 맨 앞 권의 앞면에 표지 그림 판을 한 장 붙인다.
                string cover = tier == 2 ? "News_" + k : "Mag_" + (k + tier * 2) % 5;
                var mm = Mat("Rack_Paper", new Color(0.80f, 0.80f, 0.78f), 0.3f);
                for (int q = 0; q < copies; q++)
                {
                    var it = Box(mag, "Magazine_Item", new Vector3(mg.x - 0.33f + k * 0.165f + q * 0.006f, 0.555f + tier * 0.30f, mg.z - 0.172f - q * 0.007f), new Vector3(0.152f, 0.235f, 0.006f), mm);
                    it.transform.rotation = Quaternion.Euler(-9f + 2f * (float)rng.NextDouble(), 0, 5f * ((float)rng.NextDouble() - 0.5f));
                    if (q == copies - 1)
                        StoreExtras.Pic(mag, "Magazine_Cover", cover, it.transform.position + it.transform.rotation * new Vector3(0, 0, -0.0036f), it.transform.rotation, 0.152f, 0.235f, 0f);
                }
            }
        }

        // --- 냉장고 (오른쪽 벽 전체): 유리문 6짝, 문마다 구역. 뒤편은 워크인 냉장고 (StoreWalkIn)
        StoreGoods.Fridge(store, fridgeGlass);
        var walkInTubes = new List<Renderer>();
        var walkInLights = StoreWalkIn.Build(store, walkInTubes);

        // --- 천장 등: 통로를 따라 길게 이어지는 라인 LED (12-13 개편: 예전에는 가로로 놓인 사각 매입등). 계산대 앞 등은 그림자를 드리운다 (판별 단서).
        //     직접광은 실시간(깜빡임·정전 연출), 간접광은 라이트맵에 굽는다 (StoreLighting).
        var tubeMat = Mat("Tube", Color.white, 0.2f, Color.white * 1.4f);
        var fixtureMat = Mat("Fixture", new Color(0.92f, 0.92f, 0.9f), 0.5f);
        var counterLight = NewLight(store, "CounterLight", LightType.Spot, CounterLightAt, new Color(0.93f, 0.97f, 1f), 8.2f, 8.5f, LightShadows.Soft);
        counterLight.transform.rotation = Quaternion.LookRotation(new Vector3(0, 0.6f, 1.9f) - CounterLightAt);
        counterLight.spotAngle = 140f;
        counterLight.shadowStrength = 1f;
        counterLight.bounceIntensity = 0.3f;   // 튀는 빛이 손님 그림자를 메우지 않게 (그림자가 판별 단서)
        var lightList = new List<Light> { counterLight };
        var tubeList = new List<Renderer> { Fixture(store, "Counter", new Vector3(CounterLightAt.x, 0, CounterLightAt.z), fixtureMat, tubeMat, false) };
        for (int i = 0; i < StoreLayout.StoreLights.Length; i++)
        {
            var lp = StoreLayout.StoreLights[i];
            // 매장 등은 실시간 그림자를 끈다 (그림자 맵이 많으면 계산대 등 그림자 해상도가 떨어진다). 진열대 그늘은 구운 AO 와 SSAO 가 맡는다.
            // 12-14: 통로가 셋에서 다섯이 되어 옆 통로 등은 조금 약하게 (매장 전체 밝기를 예전과 비슷하게)
            float aisleK = Mathf.Abs(lp.x) < 0.5f ? 1f : 0.7f;
            var l = NewLight(store, "StoreLight_" + i, LightType.Point, lp, new Color(0.95f, 0.98f, 1f), (lp.z > 6f ? 0.40f : lp.z > 4f ? 0.24f : 0.16f) * aisleK, lp.z > 6f ? 5.0f : 5.2f, LightShadows.None);
            l.bounceIntensity = 0.3f;   // 흰 매장에서 튀는 빛이 너무 많으면 계산대 등 그림자가 묻힌다
            lightList.Add(l);
            tubeList.Add(Fixture(store, "Store_" + i, lp, fixtureMat, tubeMat, true));
        }
        lightList.Add(NewLight(store, "BackLight", LightType.Point, new Vector3(0, 2.6f, -1.3f), new Color(1f, 0.95f, 0.85f), 0.5f, 3.5f, LightShadows.None));

        // 손님 얼굴에 닿는 약한 빛 (계산대에 튄 빛). 바닥에는 닿지 않아 그림자 단서에는 영향이 없다.
        var faceLight = NewLight(store, "FaceLight", LightType.Point, new Vector3(-0.35f, 1.45f, -0.55f), new Color(1f, 0.97f, 0.93f), 0.07f, 2.6f, LightShadows.None);
        faceLight.bounceIntensity = 0f;
        lightList.Add(faceLight);
        lightList.AddRange(walkInLights);   // 맨 뒤: 꺼진 형광등 이상현상(매장 등)은 고르지 않고, 정전 때는 같이 어두워진다

        // --- 생활감: 바닥 때, 신발 자국, 벽·진열대 밑 때, 커피 얼룩
        StoreSurfaces.AddDecals(store);
        // --- 벽·기기에 붙은 종이 (StoreDevices)
        StoreDevices.Notes(store);
        // --- 실사 소품: 소화기, 미끄럼 주의 표지판, 우유·골판지 상자, 점원 의자 (StoreProps)
        StoreProps.Add(store);
        StoreExtras.Inside(store);   // 매달린 행사 안내판·현금인출기·우산꽂이·걸레받이 (12-09)
        StoreBrand.Inside(store);    // 벽 위 브랜드 띠·계산대 앞판 (12-13 개편)
        // --- 매장 바깥: 바깥 순찰 무대 (OutsideBuilder, 좌표는 OutsideLayout)
        OutsideBuilder.Build(store);

        // --- 위치 표식
        var points = new GameObject("Points").transform;
        points.SetParent(store);
        var doorOutside = Point(points, "DoorOutside", StoreLayout.DoorOutside);
        var counterSpot = Point(points, "CounterSpot", StoreLayout.CounterSpot);
        counterSpot.rotation = Quaternion.LookRotation(Vector3.back);
        var windowSpot = Point(points, "WindowSpot", StoreLayout.WindowSpot);

        // --- 카메라
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.01f, 0.01f, 0.02f);
        cam.fieldOfView = 60f;
        cam.nearClipPlane = 0.05f;
        camGo.transform.position = CounterCamera.Home;   // 눈높이 1.68m (PLAN_POLISH 3-2: 키 큰 손님 머리와 벽시계가 겹치지 않게)
        camGo.transform.rotation = Quaternion.LookRotation(CounterCamera.HomeLook - CounterCamera.Home);
        camGo.AddComponent<CounterCamera>();
        camGo.AddComponent<AudioListener>();
        if (RenderSetup.Active) RenderSetup.AddPostProcessing(cam, store);

        var cctvGo = new GameObject("CCTV Camera");
        cctvGo.transform.SetParent(store);
        cctvGo.transform.position = StoreLayout.CctvCamera;
        cctvGo.transform.rotation = Quaternion.LookRotation(StoreLayout.CctvLookAt - cctvGo.transform.position);
        var cctv = cctvGo.AddComponent<Camera>();
        cctv.fieldOfView = 75f;
        cctv.clearFlags = CameraClearFlags.SolidColor;
        cctv.backgroundColor = Color.black;
        StoreProps.AddCctv(store, cctvGo.transform);

        // --- 연출 컴포넌트
        var worldGo = new GameObject("StoreWorld");
        var world = worldGo.AddComponent<StoreWorld>();
        world.doorOutside = doorOutside;
        world.counterSpot = counterSpot;
        world.windowSpot = windowSpot;
        world.itemsAnchor = itemsAnchor;
        world.counterLight = counterLight;
        world.lights = lightList.ToArray();        // [0] 계산대 등, [1..] 매장 등 (StoreLayout.StoreLights), 마지막 뒤쪽 등
        world.lightTubes = tubeList.ToArray();     // [0] 계산대 등, [1..] 매장 등 확산판
        world.otherTubes = walkInTubes.ToArray();  // 워크인 형광등 막대: 정전·깜빡임 때만 같이 어두워진다
        world.windowGlass = glassL.GetComponent<Renderer>();
        world.phone = phone;
        world.cctvCamera = cctv;
        world.cctvMonitor = screen.GetComponent<Renderer>();
        world.customerMaterial = Mat("Customer", Color.white, 0.15f);
        world.skinMaterial = Mat("Skin", new Color(0.92f, 0.8f, 0.7f), 0.2f);
        world.itemMaterial = Mat("Item", Color.white, 0.4f);
        world.footprintMaterial = Mat("Footprint", new Color(0.18f, 0.2f, 0.22f), 0.95f);
        var right = store.Find("Glass_Right");
        if (right != null) right.GetComponent<Renderer>().sharedMaterial = glassMat;

        var controller = new GameObject("GameController").AddComponent<GameController>();
        controller.world = world;

        EditorSceneManager.SaveScene(scene, ScenePath);
        StoreLighting.Bake(store);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        EditorSettings.defaultBehaviorMode = EditorBehaviorMode.Mode3D;
        AssetDatabase.SaveAssets();
        Debug.Log("Main scene built: " + ScenePath);
    }

    // ------------------------------------------------------------ 도우미

    internal static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        return Prim(parent, name, PrimitiveType.Cube, pos, scale, mat);
    }

    // 천장 라인 LED: 좁고 긴 알루미늄 갓(굽는 정적 물체)과 확산판(Tube_, 연출로 밝기가 바뀌어 굽지 않음). 확산판 렌더러를 돌려준다.
    // 12-13 개편: 요즘 체인 편의점처럼 통로 방향(z)으로 길게 놓아, 2.1m 간격의 등이 거의 이어진 줄로 보인다 (꺼진 등은 줄 속의 빈칸).
    // 계산대 등은 계산대와 나란히(x). 크기가 바뀌어도 순찰 '꺼진 형광등' 표적은 확산판 크기를 따른다 (StoreWorld.Patrol.TubeBox).
    static Renderer Fixture(Transform parent, string name, Vector3 at, Material housing, Material diffuser, bool alongZ)
    {
        var hs = alongZ ? new Vector3(0.09f, 0.05f, 1.94f) : new Vector3(1.70f, 0.05f, 0.09f);
        var ds = alongZ ? new Vector3(0.062f, 0.008f, 1.90f) : new Vector3(1.66f, 0.008f, 0.062f);
        Box(parent, "Fixture_" + name, new Vector3(at.x, StoreLayout.Height - 0.025f, at.z), hs, housing)
            .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        var tube = Box(parent, "Tube_" + name, new Vector3(at.x, StoreLayout.Height - 0.054f, at.z), ds, diffuser).GetComponent<Renderer>();
        tube.shadowCastingMode = ShadowCastingMode.Off;
        return tube;
    }

    internal static GameObject Prim(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    // 반투명 유리 (URP Lit 투명). 알파는 color.a
    internal static Material GlassMat(string name, Color color)
    {
        Material m;
        if (mats.TryGetValue(name, out m)) return m;
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        m = new Material(lit != null ? lit : Shader.Find("Standard")) { color = color };
        if (lit != null)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Smoothness", 0.95f);
            m.SetFloat("_BlendModePreserveSpecular", 1f);   // 옅은 유리에도 반사는 흐려지지 않게 (12-09)
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        m = SaveMat(name, m);
        mats[name] = m;
        return m;
    }

    static Transform Point(Transform parent, string name, Vector3 pos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent);
        t.position = pos;
        return t;
    }

    internal static Light NewLight(Transform parent, string name, LightType type, Vector3 pos, Color color, float intensity, float range, LightShadows shadows)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = type;
        l.color = color;
        // URP 는 빛이 거리 제곱으로 줄어서 기본 렌더러보다 어둡다. 같은 밝기가 되게 보정한다.
        l.intensity = intensity * (RenderSetup.Active ? (type == LightType.Spot ? UrpSpotScale : UrpPointScale) : 1f);
        l.range = range;
        l.shadows = shadows;
        l.lightmapBakeType = LightmapBakeType.Mixed;   // 직접광은 실시간, 튀는 빛만 굽는다
        l.shadowBias = 0.02f;
        l.shadowNormalBias = 0.3f;
        return l;
    }

    internal static Material Mat(string name, Color color, float smoothness = 0.1f, Color? emission = null)
    {
        Material m;
        if (mats.TryGetValue(name, out m)) return m;
        // URP 가 켜져 있으면 URP Lit, 아니면 기본 Standard
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        Worn worn;
        var wornShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Rendering/NightWorn.shader");
        bool aged = WornLooks.TryGetValue(name, out worn) && wornShader != null && lit != null;
        m = new Material(aged ? wornShader : lit != null ? lit : Shader.Find("Standard")) { color = color };
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
        if (aged) worn.Apply(m);
        if (aged && emission.HasValue) m.SetColor("_EmissionColor", emission.Value);
        if (!aged && emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        m = SaveMat(name, m);
        mats[name] = m;
        return m;
    }

    // 오래 쓴 사물의 재질 (NightWorn.shader): 속 재질의 색, 모서리 닳음, 때, 먼지, 긁힘, 손때, 빛바램, 판의 굽음
    struct Worn
    {
        public Color under;
        public float wear, dirt, dust, scratch, smudge, fade, bow, tile, underSmooth, metallic;

        public void Apply(Material m)
        {
            m.SetColor("_UnderColor", under);
            m.SetFloat("_Wear", wear); m.SetFloat("_Dirt", dirt); m.SetFloat("_Dust", dust); m.SetFloat("_Scratch", scratch);
            m.SetFloat("_Smudge", smudge); m.SetFloat("_Fade", fade); m.SetFloat("_Bow", bow); m.SetFloat("_Tile", tile);
            m.SetFloat("_UnderSmooth", underSmooth); m.SetFloat("_Metallic", metallic);
            m.SetTexture("_WornMask", WornTexture("worn_mask"));
            m.SetTexture("_WornNormal", WornTexture("worn_normal"));
        }
    }

    static Worn W(float ur, float ug, float ub, float wear, float dirt, float dust, float scratch, float smudge, float fade, float bow, float tile = 0.7f, float underSmooth = 0.35f, float metallic = 0f)
    {
        return new Worn { under = new Color(ur, ug, ub), wear = wear, dirt = dirt, dust = dust, scratch = scratch, smudge = smudge, fade = fade, bow = bow, tile = tile, underSmooth = underSmooth, metallic = metallic };
    }

    static readonly Dictionary<string, Worn> WornLooks = new Dictionary<string, Worn>
    {
        //                        속 재질            닳음   때     먼지   긁힘   손때   바램   굽음
        // 12-13 개편: 요즘 체인 편의점으로 고친 매장이라 집기·계산대는 덜 닳았다 (밤 매장의 생활감은 데칼·손때로 남긴다)
        { "Fixture_White", W(0.50f, 0.49f, 0.47f, 0.30f, 0.32f, 0.22f, 0.30f, 0.35f, 0.30f, 0.35f) },        // 진열대·냉동고: 칠이 벗겨지면 철판
        { "Fixture_Dark", W(0.34f, 0.33f, 0.32f, 0.48f, 0.42f, 0.18f, 0.45f, 0.60f, 0.40f, 0.22f, 0.6f) },
        { "Fixture_Black", W(0.22f, 0.22f, 0.22f, 0.42f, 0.30f, 0.14f, 0.40f, 0.75f, 0.30f, 0.16f, 0.5f) },
        { "Fixture_Steel", W(0.80f, 0.80f, 0.80f, 0.30f, 0.35f, 0.20f, 0.85f, 0.75f, 0.35f, 0.40f, 0.5f, 0.6f, 0.55f) },
        { "Counter", W(0.46f, 0.38f, 0.29f, 0.28f, 0.40f, 0.15f, 0.35f, 0.35f, 0.25f, 0.20f) },               // 계산대 몸통: 흰 시트지 아래 합판
        { "Counter_Top", W(0.36f, 0.28f, 0.20f, 0.24f, 0.24f, 0.04f, 0.42f, 0.55f, 0.30f, 0.15f, 0.8f) },
        { "Counter_Mat", W(0.20f, 0.21f, 0.22f, 0.45f, 0.40f, 0.12f, 0.45f, 0.50f, 0.50f, 0.20f, 0.4f) },
        { "Frame", W(0.40f, 0.40f, 0.40f, 0.45f, 0.50f, 0.15f, 0.30f, 0.30f, 0.40f, 0.08f) },
        { "Rack", W(0.45f, 0.43f, 0.40f, 0.60f, 0.55f, 0.35f, 0.50f, 0.40f, 0.60f, 0.45f) },
        { "Fixture", W(0.60f, 0.59f, 0.56f, 0.30f, 0.30f, 0.05f, 0.15f, 0.25f, 0.55f, 0.35f) },              // 형광등 갓
        { "Monitor_Body", W(0.20f, 0.20f, 0.20f, 0.40f, 0.25f, 0.22f, 0.30f, 0.70f, 0.30f, 0.12f, 0.45f) },
        { "Storage_Door", W(0.50f, 0.47f, 0.43f, 0.55f, 0.75f, 0.15f, 0.60f, 0.65f, 0.60f, 0.45f, 0.9f) },
        { "Storage_Sign", W(0.5f, 0.48f, 0.42f, 0.40f, 0.40f, 0.10f, 0.35f, 0.30f, 0.60f, 0.25f, 0.4f) },
        { "Device_Key", W(0.34f, 0.34f, 0.34f, 0.30f, 0.40f, 0.10f, 0.25f, 0.90f, 0.40f, 0.10f, 0.16f) },
        { "Device_KeyBlue", W(0.3f, 0.32f, 0.36f, 0.30f, 0.40f, 0.30f, 0.30f, 0.90f, 0.50f, 0.15f, 0.16f) },
        { "Device_Tray", W(0.42f, 0.31f, 0.21f, 0.55f, 0.35f, 0.25f, 0.60f, 0.65f, 0.50f, 0.30f, 0.3f) },
        { "Device_Coin", W(0.5f, 0.46f, 0.38f, 0.0f, 0.55f, 0.10f, 0.60f, 0.70f, 0.60f, 0.50f, 0.08f, 0.4f, 0.8f) },
        { "Phone", W(0.21f, 0.21f, 0.21f, 0.30f, 0.22f, 0.10f, 0.35f, 0.80f, 0.30f, 0.10f, 0.35f) },
        { "Phone_Key", W(0.40f, 0.40f, 0.40f, 0.25f, 0.40f, 0.25f, 0.25f, 0.90f, 0.45f, 0.10f, 0.14f) },
        { "Phone_Soft", W(0.14f, 0.14f, 0.14f, 0.25f, 0.20f, 0.10f, 0.25f, 0.60f, 0.30f, 0.10f, 0.3f) },
        { "Curb", W(0.45f, 0.44f, 0.42f, 0.65f, 0.60f, 0.20f, 0.40f, 0.30f, 0.60f, 0.90f, 1.4f) },
        { "Pole_Metal", W(0.36f, 0.22f, 0.13f, 0.60f, 0.65f, 0.20f, 0.50f, 0.40f, 0.60f, 0.60f, 0.8f, 0.15f) },   // 녹
        { "Back_Door", W(0.34f, 0.20f, 0.12f, 0.65f, 0.75f, 0.15f, 0.65f, 0.50f, 0.65f, 0.70f, 1.0f, 0.15f) },
        { "Sign_Body", W(0.40f, 0.36f, 0.32f, 0.50f, 0.50f, 0.40f, 0.40f, 0.30f, 0.50f, 0.45f, 0.9f) },
    };

    static Texture2D WornTexture(string name)
    {
        string path = "Assets/Art/Textures/Worn/" + name + ".png";
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null && (imp.sRGBTexture || imp.anisoLevel != 4 || imp.textureCompression != TextureImporterCompression.CompressedHQ))
        {
            imp.sRGBTexture = false;                      // 색이 아니라 값이다
            imp.anisoLevel = 4;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material SaveMat(string name, Material m)
    {
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Art", "Materials");
        string path = MatDir + "/" + name + ".mat";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
