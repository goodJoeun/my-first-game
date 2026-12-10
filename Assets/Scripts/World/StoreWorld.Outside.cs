using System.Collections.Generic;
using UnityEngine;

// 바깥 순찰: 출입문 밖에서 시작해 손전등을 들고 인도·도로·오른쪽 골목·뒷마당을 돌며 이상현상을 찾는다.
// 무대는 OutsideBuilder 가 지은 Store/Outside, 좌표는 OutsideLayout. 이상현상 종류는 RunRules.OutsideKinds.
// 바깥에 있는 동안: 짙은 안개, 손전등(F 로 끄고 켬), 바람 소리, 골목 보안등이 가끔 깜빡임 (이건 늘 그렇다 — 이상현상 아님).
//
// 소리: Resources/Sounds/outside_ambience (바람), payphone_ring (공중전화 벨) 이 있으면 그것을 쓴다.
public partial class StoreWorld
{
    Transform outsideRoot, propsRoot;
    readonly List<Light> streetLights = new List<Light>();
    readonly List<Renderer> streetLamps = new List<Renderer>();
    readonly List<Color> streetLightColors = new List<Color>();
    readonly List<Renderer> blinkers = new List<Renderer>();   // 깜빡이는 눈 (out_eyes)
    Light alleyLight, flashlight;
    float alleyBase, alleyOffUntil, nextAlleyFlicker, nextBlink, blinkUntil;
    bool outsideMode;
    AudioSource ambience;
    AudioClip windClip, payphoneRing;
    Material glowMaterial;
    bool savedFog;
    FogMode savedFogMode;
    float savedFogStart, savedFogEnd, savedFogDensity;
    Color savedFogColor;

    const float OutsideFogDensity = 0.065f;
    const float FlashlightOn = 26f;
    // 손전등을 끌 때 Light.enabled 를 끄지 않고 세기만 거의 0 으로 낮춘다.
    // 조명을 켜고 끄면 URP Forward+ 의 조명 목록 순서가 한 칸씩 밀려, 그 프레임에 손전등이 비추던 화면 전체가
    // 다른 조명(뒷문 보안등 같은 민트색)의 색으로 칠해지는 일이 있었다. 목록이 바뀌지 않게 늘 켜 둔다.
    const float FlashlightOff = 0.001f;

    // Awake 에서 부른다 (SetupWalkable 다음).
    void SetupOutside()
    {
        if (storeRoot == null) return;
        outsideRoot = storeRoot.Find("Outside");
        propsRoot = storeRoot.Find("Props");
        if (outsideRoot == null) return;
        BuildParkedCar();   // 뒷마당 차 (StoreWorld.Car.cs)
        BuildAlleyCam();    // 골목 벽 방범 카메라 (StoreWorld.SetPieceOutside.cs)
        for (int i = 0; ; i++)
        {
            var sl = outsideRoot.Find("Streetlight_" + i);
            if (sl == null) break;
            var l = sl.Find("Light");
            var lamp = sl.Find("Lamp");
            streetLights.Add(l != null ? l.GetComponent<Light>() : null);
            streetLightColors.Add(l != null ? l.GetComponent<Light>().color : Color.white);
            streetLamps.Add(lamp != null ? lamp.GetComponent<Renderer>() : null);
        }
        var al = outsideRoot.Find("AlleyLight");
        if (al != null) { alleyLight = al.GetComponent<Light>(); alleyBase = alleyLight.intensity; }

        var cam = Camera.main;
        if (cam != null)
        {
            var go = new GameObject("Flashlight");
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0.18f, -0.2f, 0.1f);
            flashlight = go.AddComponent<Light>();
            flashlight.type = LightType.Spot;
            flashlight.color = new Color(1f, 0.95f, 0.85f);
            flashlight.intensity = FlashlightOff;
            flashlight.range = 20f;
            flashlight.spotAngle = 55f;
            flashlight.innerSpotAngle = 22f;
            flashlight.shadows = LightShadows.Soft;
            flashlight.shadowStrength = 0.9f;
        }
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        glowMaterial = new Material(unlit != null ? unlit : Shader.Find("Unlit/Color"));
        ambience = Mix.Route(gameObject.AddComponent<AudioSource>(), Mix.Kind.Amb);
        ambience.loop = true;
        ambience.playOnAwake = false;
        ambience.volume = 0.35f;
        windClip = Sound("outside_ambience") ?? Wind();
        payphoneRing = Sound("payphone_ring") ?? RingLoop();
    }

    void EnterOutside(Transform cam)
    {
        outsideMode = true;
        walker.enabled = false;
        cam.position = OutsideLayout.Start;
        patrolYaw = OutsideLayout.StartYaw;
        cam.rotation = Quaternion.Euler(0, patrolYaw, 0);
        walker.enabled = true;

        savedFog = RenderSettings.fog;
        savedFogMode = RenderSettings.fogMode;
        savedFogStart = RenderSettings.fogStartDistance;
        savedFogEnd = RenderSettings.fogEndDistance;
        savedFogDensity = RenderSettings.fogDensity;
        savedFogColor = RenderSettings.fogColor;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = OutsideFogDensity;
        RenderSettings.fogColor = new Color(0.012f, 0.014f, 0.02f);

        // 창밖에 서서 지켜보던 손님(거절당한 괴물)은 바깥 순찰 동안 숨긴다 — 바깥엔 원래 아무도 없다 (R11)
        foreach (var o in dayObjects) if (o != null) o.SetActive(false);
        SetFlashlight(true);
        if (ambience != null && windClip != null) { ambience.clip = windClip; ambience.Play(); }
        nextAlleyFlicker = Time.time + Random.Range(2f, 6f);
        nextBlink = Time.time + Random.Range(2f, 4f);
        EndFears();   // 이번 순찰의 바깥 이상현상 움직임 (Activate 가 다시 채운다)
    }

    void ExitOutside()
    {
        outsideMode = false;
        RenderSettings.fog = savedFog;
        RenderSettings.fogMode = savedFogMode;
        RenderSettings.fogStartDistance = savedFogStart;
        RenderSettings.fogEndDistance = savedFogEnd;
        RenderSettings.fogDensity = savedFogDensity;
        RenderSettings.fogColor = savedFogColor;
        SetFlashlight(false);
        foreach (var o in dayObjects) if (o != null) o.SetActive(true);
        if (ambience != null) ambience.Stop();
        if (alleyLight != null) alleyLight.intensity = alleyBase;
        blinkers.Clear();
        EndFears();
    }

    void UpdateOutside()
    {
        if (patrolInput && flashlight != null && Input.GetKeyDown(KeyCode.F)) SetFlashlight(!FlashlightLit);
        DimFlashlightNear();

        // 골목 보안등은 늘 가끔 깜빡인다 (이상현상 아님)
        if (alleyLight != null)
        {
            if (Time.time >= nextAlleyFlicker)
            {
                alleyOffUntil = Time.time + Random.Range(0.05f, 0.35f);
                nextAlleyFlicker = Time.time + Random.Range(1.5f, 7f);
            }
            alleyLight.intensity = Time.time < alleyOffUntil ? alleyBase * 0.08f : alleyBase;
        }

        // 어둠 속 눈이 가끔 깜빡인다
        if (blinkers.Count > 0)
        {
            if (Time.time >= nextBlink) { blinkUntil = Time.time + 0.15f; nextBlink = Time.time + Random.Range(2f, 5f); }
            bool open = Time.time >= blinkUntil;
            foreach (var r in blinkers) if (r != null) r.enabled = open;
        }

        UpdateFears();   // 다가가면 움직이는 바깥 이상현상 (StoreWorld.OutsideFear.cs)
    }

    bool flashlightOn;
    float flashlightNear = 1f;
    const float FlashlightNearDist = 3.2f;   // 이보다 가까운 면을 비추면 세기를 줄인다

    bool FlashlightLit { get { return flashlight != null && flashlightOn; } }

    void SetFlashlight(bool on)
    {
        flashlightOn = on;
        if (flashlight != null) flashlight.intensity = on ? FlashlightOn * flashlightNear : FlashlightOff;
    }

    // 가까운 면을 비추면 빛이 거리 제곱으로 세져 전봇대 띠·셔터가 하얗게 날아갔다 (PLAN_REVIEW O1).
    // 눈이 밝기에 적응하듯, 화면 한가운데에 맞는 면까지의 거리에 맞춰 세기를 낮춘다 (가장 가까울 때 1/7 쯤).
    void DimFlashlightNear()
    {
        if (flashlight == null || !flashlightOn) return;
        var t = flashlight.transform;
        float want = 1f;
        RaycastHit hit;
        if (Physics.SphereCast(new Ray(t.position, t.forward), 0.12f, out hit, FlashlightNearDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            float d = Mathf.Max(0.55f, hit.distance + 0.12f) / FlashlightNearDist;
            want = Mathf.Clamp(d * d * 1.15f, 0.14f, 1f);
        }
        flashlightNear = Mathf.MoveTowards(flashlightNear, want, Time.deltaTime * (want < flashlightNear ? 3.5f : 1.6f));
        flashlight.intensity = FlashlightOn * flashlightNear;
    }

    // 바깥 이상현상. kind 가 바깥 종류가 아니면 false.
    bool ActivateOutside(string kind, Anomaly a, Transform root)
    {
        if (outsideRoot == null || System.Array.IndexOf(RunRules.OutsideKinds, kind) < 0) return false;
        switch (kind)
        {
            case "out_figure":          // 아무도 없어야 할 곳에 누군가 서서 이쪽을 보고 있다
            {
                var car = CarBounds();
                var spots = new[]
                {
                    new KeyValuePair<Vector3, string>(new Vector3(8.6f, 0, -1.6f), Lang.T("매장 오른쪽 골목 안쪽")),
                    new KeyValuePair<Vector3, string>(new Vector3(-5.2f, 0, -7.3f), Lang.T("뒷마당 왼쪽 구석")),
                    new KeyValuePair<Vector3, string>(new Vector3(Random.Range(-6f, 14f), 0, OutsideLayout.FarFacade - 0.7f), Lang.T("길 건너편 건물 앞")),
                    new KeyValuePair<Vector3, string>(new Vector3(car.max.x + 0.55f, 0, car.center.z - 0.3f), Lang.T("뒷마당에 세워 둔 차 옆")),
                    new KeyValuePair<Vector3, string>(new Vector3(-9.2f, 0, 12.9f), Lang.T("매장 왼쪽 인도 끝")),
                };
                var s = spots[PickSpot(kind, spots.Length, j => spots[j].Key)];
                var look = OutsideLayout.Start - s.Key;
                look.y = 0;
                FearRunner(kind, a, root, s.Key, Quaternion.LookRotation(look).eulerAngles.y);   // 나를 보면 달려온다 (StoreWorld.OutsideFear.cs)
                where[kind] = s.Value;
                break;
            }

            case "out_payphone_ring":   // 아무도 없는 공중전화가 울린다
            {
                var phoneBox = propsRoot != null ? propsRoot.Find("Prop_Payphone") : null;
                if (phoneBox == null) return true;
                var b = BoundsOf(phoneBox);
                var src = Mix.Route(new GameObject("Ring").AddComponent<AudioSource>(), Mix.Kind.Sfx);
                src.transform.SetParent(root, false);
                src.transform.position = b.center + Vector3.up * 0.3f;
                src.clip = payphoneRing;
                src.loop = true;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 1.5f;
                src.maxDistance = 22f;
                src.volume = 0.9f;
                src.Play();
                Target(kind, a, root, b.center, b.size + new Vector3(0.4f, 0.2f, 0.4f), Lang.T("공중전화"));
                where[kind] = Lang.T("매장 왼쪽 인도 공중전화 (벨이 울렸다)");
                break;
            }

            case "out_red_streetlight": // 가로등 하나가 붉은 빛이다
            {
                if (streetLights.Count == 0) return true;
                int i = PickSpot(kind, Mathf.Min(streetLights.Count, OutsideLayout.Streetlights.Length), j => OutsideLayout.Streetlights[j]);
                var red = new Color(1f, 0.08f, 0.05f);
                var l = streetLights[i];
                var lamp = streetLamps[i];
                if (l != null) l.color = red;
                if (lamp != null)
                {
                    var block = new MaterialPropertyBlock();
                    block.SetColor("_BaseColor", red);
                    block.SetColor("_EmissionColor", red * 3f);
                    lamp.SetPropertyBlock(block);
                }
                var baseColor = streetLightColors[i];
                a.undo = () => { if (l != null) l.color = baseColor; if (lamp != null) lamp.SetPropertyBlock(new MaterialPropertyBlock()); };
                var p = OutsideLayout.Streetlights[i];
                Target(kind, a, root, new Vector3(p.x, OutsideLayout.StreetlightHeight / 2f, p.z + 0.6f), new Vector3(1.0f, OutsideLayout.StreetlightHeight + 0.2f, 2.2f), Lang.T("가로등"));
                where[kind] = Lang.F("{0} 가로등", OutsideLayout.Area(p));
                break;
            }

            case "out_manhole_open":    // 맨홀 뚜껑이 옆으로 밀려나 있고 구멍이 새카맣다
            {
                int k = PickSpot(kind, OutsideLayout.Manholes.Length, j => OutsideLayout.Manholes[j]);
                var cover = propsRoot != null ? propsRoot.Find("Prop_Manhole_" + k) : null;
                if (cover == null) return true;
                var b = BoundsOf(cover);
                var pos = cover.position;
                var rot = cover.rotation;
                cover.position = pos + new Vector3(0.75f, 0.02f, 0.35f);
                cover.rotation = Quaternion.AngleAxis(Random.Range(20f, 80f), Vector3.up) * rot;
                float d = Mathf.Max(b.size.x, b.size.z) * 0.92f;
                var hole = Part(PrimitiveType.Cylinder, root, new Vector3(b.center.x, b.min.y + 0.004f, b.center.z), new Vector3(d, 0.002f, d), glowMaterial, Color.black);
                hole.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                a.undo = () => { cover.SetPositionAndRotation(pos, rot); };
                Target(kind, a, root, new Vector3(b.center.x, b.min.y + 0.15f, b.center.z), new Vector3(1.9f, 0.4f, 1.9f), Lang.T("맨홀"));
                where[kind] = Lang.T(OutsideLayout.ManholeWhere[k]);
                break;
            }

            case "out_road_footprints": // 길 건너편에서 맨발 자국이 이어지다 도로 한가운데에서 끊긴다
            {
                bool back = Returning(kind);   // 어제 놓쳤으면 도로를 다 건너 매장 앞 연석까지 온다
                float x = back ? Random.Range(2.6f, 3.4f) : Random.Range(-7f, 13f);
                if (Mathf.Abs(x) < 2.2f) x += 4.5f;   // 횡단보도 줄무늬와 겹치지 않게
                var from = new Vector3(x + Random.Range(-1f, 1f), 0, OutsideLayout.FarFacade - 0.6f);
                var to = back ? new Vector3(x + Random.Range(-0.4f, 0.4f), 0, OutsideLayout.SidewalkFar + 0.35f)
                              : new Vector3(x + Random.Range(-1.5f, 1.5f), 0, Random.Range(15.2f, 18.2f));
                int n = Mathf.Max(6, Mathf.RoundToInt(Vector3.Distance(from, to) / 0.42f));
                var dir = (to - from).normalized;
                for (int i = 0; i < n; i++)
                {
                    var p = Vector3.Lerp(from, to, i / (float)(n - 1)) + Vector3.Cross(Vector3.up, dir) * (i % 2 == 0 ? -0.11f : 0.11f);
                    float y = p.z > OutsideLayout.RoadFar ? 0.006f : OutsideLayout.RoadY + 0.006f;
                    Print(root, "bare_pale", new Vector3(p.x, y, p.z), Quaternion.Euler(0, i % 2 == 0 ? -7f : 7f, 0) * dir, i % 2 == 0, 0.95f);
                }
                var mid = (from + to) / 2f;
                var tgt = Target(kind, a, root, new Vector3(mid.x, OutsideLayout.RoadY + 0.12f, mid.z), new Vector3(0.7f, 0.35f, Vector3.Distance(from, to) + 0.6f), Lang.T("도로"));
                tgt.transform.rotation = Quaternion.LookRotation(dir);
                where[kind] = Lang.T("도로 위 (길 건너편에서 이어지다 끊긴 맨발 자국)");
                break;
            }

            case "out_shutter_open":    // 내려져 있어야 할 셔터가 반쯤 올라가 있고, 밑으로 얼굴이 내다본다 (StoreWorld.OutsideFear.cs)
            {
                int k = PickSpot(kind, OutsideLayout.Shutters.Length, j => OutsideLayout.Shutters[j]);
                FearShutter(kind, a, root, k);
                where[kind] = Lang.F("{0} (반쯤 열려 있었다)", Lang.T(OutsideLayout.ShutterWhere[k]));
                break;
            }

            case "out_lying_figure":    // 쓰레기 더미 옆에 사람이 반듯이 누워 있다 (StoreWorld.OutsideFear.cs)
            {
                int k = PickSpot(kind, OutsideLayout.TrashPiles.Length, j => OutsideLayout.TrashPiles[j]);
                var p = OutsideLayout.TrashPiles[k] + (k == 0 ? new Vector3(-0.95f, 0, -0.7f) : new Vector3(-0.7f, 0, 1.0f));
                float yaw = k == 0 ? Random.Range(-15f, 15f) : 90f + Random.Range(-15f, 15f);
                FearLying(kind, a, root, p, yaw);
                where[kind] = Lang.F("{0} 옆", Lang.T(OutsideLayout.TrashWhere[k]));
                break;
            }

            case "out_window_face":     // 불 꺼진 창 안쪽에 하얀 사람이 서 있다 (StoreWorld.OutsideFear.cs)
            {
                var dark = new List<int>();
                for (int i = 0; i < OutsideLayout.Windows.Length; i++)
                    if (System.Array.IndexOf(OutsideLayout.LitWindows, i) < 0) dark.Add(i);
                int w = dark[PickSpot(kind, dark.Count, j => OutsideLayout.Windows[dark[j]])];
                FearWindow(kind, a, root, w);
                where[kind] = Lang.F("{0} 창문", WindowWhere(w));
                break;
            }

            case "out_vend_cans":       // 길 건너 자판기 앞에서 캔이 한 줄로 서서 도로를 건너온다 (StoreWorld.Vend.cs)
            {
                bool back = Returning(kind);   // 어제 놓쳤으면 매장 앞 연석까지
                VendCans(kind, a, root, back);
                where[kind] = back ? Lang.T("길 건너 자판기에서 매장 앞 연석까지 (한 줄로 선 캔)") : Lang.T("길 건너 자판기 앞에서 도로 한가운데까지 (한 줄로 선 캔)");
                break;
            }

            case "out_eyes":            // 어둠 속에서 눈 한 쌍이 이쪽을 본다 (가끔 깜빡인다)
            {
                var car = CarBounds();
                var spots = new[]
                {
                    new KeyValuePair<Vector3, string>(new Vector3(9.3f, 1.15f, -1.0f), Lang.T("매장 오른쪽 골목 안쪽 어둠")),
                    new KeyValuePair<Vector3, string>(new Vector3(-5.95f, 0.45f, -7.75f), Lang.T("뒷마당 왼쪽 구석 바닥")),
                    new KeyValuePair<Vector3, string>(new Vector3(car.min.x + 0.02f, 0.28f, car.center.z + 0.3f), Lang.T("뒷마당에 세워 둔 차 밑")),
                    new KeyValuePair<Vector3, string>(new Vector3(9.35f, 0.5f, 7.9f), Lang.T("골목 입구 전기함 옆")),
                };
                var s = spots[PickSpot(kind, spots.Length, j => spots[j].Key)];
                FearEyes(kind, a, root, s.Key);   // 비추면 감았다가 더 가까이에서 뜬다 (StoreWorld.OutsideFear.cs)
                where[kind] = s.Value;
                break;
            }
        }
        return true;
    }

    static string WindowWhere(int i)
    {
        if (i < 4) return i < 2 ? Lang.T("매장 위 건물 2층") : Lang.T("매장 위 건물 3층");
        if (i < 6) return Lang.T("오른쪽 옆 건물 2층");
        if (i < 8) return Lang.T("골목 쪽 옆 건물 2층");
        return OutsideLayout.Windows[i].y > 6f ? Lang.T("길 건너편 건물 3층") : Lang.T("길 건너편 건물 2층");
    }

    // 바깥 물체 이름 (조준 보조). 바깥 것이 아니면 null.
    static string OutsideLabel(string n)
    {
        if (n.StartsWith("Streetlight") || n == "Lamp") return Lang.T("가로등");
        if (n.StartsWith("Vend")) return Lang.T("자판기");
        if (n.StartsWith("ShopSign")) return Lang.T("옆 가게 간판");
        if (n.StartsWith("Street_Condenser")) return Lang.T("실외기");
        if (n.StartsWith("Street_Gas")) return Lang.T("가스 배관");
        if (n.StartsWith("Street_Cone")) return Lang.T("주차 금지 고깔");
        if (n.StartsWith("Street_")) return Lang.T("전봇대");
        if (n == "Prop_AlleyLamp" || n == "Prop_BackLamp") return Lang.T("보안등");
        if (n == "Prop_Payphone") return Lang.T("공중전화");
        if (n.StartsWith("Prop_Shutter")) return Lang.T("셔터");
        if (n.StartsWith("Prop_Manhole")) return Lang.T("맨홀");
        if (n.StartsWith("Prop_Trash")) return Lang.T("쓰레기봉투");
        if (n == "Prop_Tyre") return Lang.T("폐타이어");
        if (n == "Prop_Car") return Lang.T("세워 둔 차");
        if (n == "Prop_UtilityBox") return Lang.T("전기함");
        if (n == "Prop_Crate") return Lang.T("우유 상자");
        if (n == "Prop_Box") return Lang.T("골판지 상자");
        if (n == "Prop_Chair") return Lang.T("의자");
        if (n.StartsWith("Parasol") || n == "Prop_ParasolChair") return Lang.T("파라솔 탁자");
        if (n.StartsWith("BusStop")) return Lang.T("버스 정류장");
        if (n == "Prop_Extinguisher") return Lang.T("소화기");
        if (n == "Prop_WetFloorSign") return Lang.T("미끄럼 주의 표지판");
        if (n == "Prop_Cctv") return Lang.T("CCTV 카메라");
        if (n.StartsWith("Window")) return Lang.T("창문");
        if (n.StartsWith("Sign")) return Lang.T("간판");
        if (n.StartsWith("Back_Door")) return Lang.T("뒷문");
        if (n.StartsWith("Building") || n.StartsWith("Facade")) return Lang.T("건물 벽");
        if (n == "Road" || n == "Road_Paint" || n == "Curb") return Lang.T("도로");
        if (n.StartsWith("Sidewalk")) return Lang.T("인도");
        if (n == "Alley_Ground" || n == "Backlot_Ground") return Lang.T("바닥");
        return null;
    }

    // 뒷마당 차가 차지하는 곳 (그 옆·밑에 이상현상을 둘 때)
    Bounds CarBounds()
    {
        var car = propsRoot != null ? propsRoot.Find("Prop_Car") : null;
        return car != null ? BoundsOf(car) : new Bounds(OutsideLayout.CoveredCar + Vector3.up * 0.7f, new Vector3(4.5f, 1.4f, 1.9f));
    }

    static Bounds BoundsOf(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        var b = rs.Length > 0 ? rs[0].bounds : new Bounds(t.position, Vector3.zero);
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // 바람 소리: 낮게 깔린 잡음이 천천히 커졌다 작아진다 (끝과 처음을 겹쳐 이음매 없이 돈다)
    static AudioClip Wind()
    {
        const int rate = 22050, len = rate * 8, fade = rate / 2;
        var raw = new float[len];
        var rng = new System.Random(5);
        float brown = 0, low = 0, peak = 0.0001f;
        for (int i = 0; i < len; i++)
        {
            float white = (float)rng.NextDouble() * 2f - 1f;
            brown = (brown + 0.02f * white) / 1.02f;
            low += (brown - low) * 0.06f;
            float t = i / (float)len;
            float mod = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * (t * 2f + 0.15f * Mathf.Sin(2f * Mathf.PI * t * 3f)));
            raw[i] = low * mod;
            peak = Mathf.Max(peak, Mathf.Abs(raw[i]));
        }
        var data = new float[len - fade];
        for (int i = 0; i < data.Length; i++)
        {
            float v = raw[i];
            if (i < fade) { float k = i / (float)fade; v = raw[i] * k + raw[len - fade + i] * (1f - k); }
            data[i] = v / peak * 0.5f;
        }
        var clip = AudioClip.Create("outside_ambience", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 공중전화 벨: 1초 울리고 2초 쉰다
    static AudioClip RingLoop()
    {
        const int rate = 22050;
        var data = new float[rate * 3];
        for (int i = 0; i < rate; i++)
        {
            float t = i / (float)rate;
            float trill = Mathf.Sin(2f * Mathf.PI * 20f * t) > 0 ? 1f : 0.2f;
            float env = Mathf.Min(1f, i / 300f) * Mathf.Min(1f, (rate - i) / 300f);
            data[i] = (Mathf.Sin(2f * Mathf.PI * 440f * t) + Mathf.Sin(2f * Mathf.PI * 480f * t)) * 0.3f * trill * env;
        }
        var clip = AudioClip.Create("payphone_ring", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
