using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 엔딩마다 장면 하나 (PLAN_STEAM 6-5, 12-08). 엔딩 글 앞에 EndingSceneSec 동안 게임 안 장면을 보여 주고, 글이 뜬 뒤에도 카메라는 천천히 움직인다.
// 지금 있는 매장·바깥·인물로 만든다 (그림 방향이 같게). 화면에 덧그리는 것(휴대폰)은 GameController.DrawEnding 이 그린다.
//   suspension 아침, 닫힌 유리문에 '영업 정지' 종이. 안은 불이 꺼져 있다
//   takeover   아침 햇살, 계산대 뒤에 선 '나'. 바닥에 그림자가 없다
//   fired      (집, 휴대폰 화면: 화면 그림만) 매장은 불이 꺼져 있다
//   receiver   계산대 전화기, 수화기가 내려져 있고 그 너머 계산대 안에 내가 서 있다
//   manager    계산대 위에 수칙 노트와 '점장' 명찰
//   regulars   아침, 편의점 앞의 박 대리와 최 기사님이 유리문 옆 윤 간호사 전단을 본다
//   happy      아침 햇살이 비추는 빈 계산대, 열린 문 쪽으로 밝은 매장
//   ordinary   아침, 버스 정류장에서 돌아본 매장 (휴대폰의 급여 입금 문자는 화면 그림)
// 끝: EndEndingScene (ResetDay 가 부른다). 카메라·점원·전화기·조명을 되돌린다.
// 아침 엔딩 (receiver·fired 를 뺀 여섯, 12-09 PLAN_RELEASE): 글이 '아침'인데 바깥이 가로등 켜진 밤거리였다 → MorningLook.
//   하늘(카메라 배경)·안개를 옅은 아침 하늘빛으로, 주변광을 올리고, 가로등을 끈다. 낮게 뜬 해(방향광, 고도 15°)가 매장 앞쪽에서
//   매장 안으로 비친다: 바깥 엔딩은 매장 앞면과 인도가 햇빛을 받고, 매장 안 엔딩은 유리창으로 햇살이 들어와 바닥에 길게 진다
//   (유리는 그동안 그림자를 드리우지 않는다). 길 건너편 건물(높이 9m, 13m 떨어짐)이 낮은 해를 가려 거리 전체가 그늘이었다(12-09 봇 화면):
//   그동안 건너편 것들은 그림자를 드리우지 않는다. 바닥·벽은 밤에 구운 빛(라이트맵)을 써서 주변광으로는 밝아지지 않으니 햇빛이 직접 닿아야 한다.
//   해를 등진 건너편 건물 앞면은 어두워, 옅은 아침 안개(12~80m)로 하늘빛에 조금 묻는다.
public partial class StoreWorld
{
    public const float EndingSceneSec = 7f;

    bool endingOn;
    Vector3 endCamPos;
    Quaternion endCamRot;
    int endCullMask;
    Vector3 endClerkPos;
    Quaternion endClerkRot;
    GameObject endingRoot;
    Coroutine endingRun;

    public bool EndingSceneOn { get { return endingOn; } }

    // 아침 빛 (MorningLook). 엔딩이 끝나면 되돌린다
    // 12-16 평가: "아침인데 회색빛" → 하늘을 맑은 하늘색으로, 해를 더 밝고 따뜻하게, 주변광을 조금 더
    static readonly Color MorningSky = new Color(0.7f, 0.8f, 0.92f);
    static readonly Color MorningAmbient = new Color(0.52f, 0.52f, 0.54f);
    static readonly Color MorningSun = new Color(1f, 0.82f, 0.6f);
    static readonly Color MorningGlass = new Color(0.72f, 0.8f, 0.9f, 0.14f);   // 밤 유리보다 옅고 맑게
    const float MorningSunIntensity = 2.1f, MorningSunPitch = 17f, MorningSunYaw = 202f;   // 매장 앞(+z)에서 안쪽(−z)으로, 조금 왼쪽으로
    bool morningLook;
    Light endSun;
    Volume morningGrade;
    CameraClearFlags savedClear;
    Color savedBg, savedAmbient, savedMFogColor;
    bool savedMFog;
    FogMode savedMFogMode;
    float savedMFogStart, savedMFogEnd, savedMFogDensity;
    readonly List<float> savedStreet = new List<float>();
    readonly List<MaterialPropertyBlock> savedLamps = new List<MaterialPropertyBlock>();
    readonly List<Renderer> morningGlass = new List<Renderer>();
    readonly List<ShadowCastingMode> morningGlassWas = new List<ShadowCastingMode>();

    // regulars: 박 대리·최 기사님 겉모습 (GameController 가 이벤트에서 고른다). 없으면 그 사람 없이.
    public void BeginEndingScene(string id, EventData parkLook, EventData choiLook)
    {
        var main = Camera.main;
        if (main == null) return;
        if (!endingOn)
        {
            if (patrolling) EndPatrol();
            endCamPos = main.transform.position;
            endCamRot = main.transform.rotation;
            endCullMask = main.cullingMask;
            if (clerk != null) { endClerkPos = clerk.position; endClerkRot = clerk.rotation; }
        }
        else ClearEndingProps();
        endingOn = true;
        var look = main.GetComponent<CounterCamera>();
        if (look != null) look.enabled = false;
        if (walker != null) walker.enabled = false;
        ClearQueue();
        ClearCustomer();
        ClearLeavers();
        ClearWatchers();
        flicker = sway = false;
        RingPhone(false);
        endingRoot = new GameObject("EndingScene");
        endingRoot.transform.SetParent(transform, false);
        if (endingRun != null) StopCoroutine(endingRun);
        endingRun = StartCoroutine(EndingScene(id, main.transform, parkLook, choiLook));
    }

    public void EndEndingScene()
    {
        if (!endingOn) return;
        endingOn = false;
        if (endingRun != null) { StopCoroutine(endingRun); endingRun = null; }
        ClearEndingProps();
        var main = Camera.main;
        if (main != null)
        {
            main.transform.SetPositionAndRotation(endCamPos, endCamRot);
            main.cullingMask = endCullMask;
            var look = main.GetComponent<CounterCamera>();
            if (look != null) look.enabled = true;
        }
        if (clerk != null && clerkHeld)
        {
            clerk.SetPositionAndRotation(endClerkPos, endClerkRot);
            clerkHeld = false;
        }
        ClerkShadow(true);
        HandsetOff(false);
        MorningLook(false);
        CloseDoorLeaves(false);
    }

    // 출입문 문짝 둘 (StoreExtras: 경첩 x ±0.73, 바깥으로 활짝 열어 받쳐 둔 채 짓는다). 닫으면 문간을 가로질러 가운데서 만난다
    const float DoorLeafZ = 0.12f;
    readonly List<Transform> closedLeaves = new List<Transform>();
    readonly List<Quaternion> closedLeavesWas = new List<Quaternion>();

    void CloseDoorLeaves(bool close)
    {
        if (!close)
        {
            for (int i = 0; i < closedLeaves.Count; i++) if (closedLeaves[i] != null) closedLeaves[i].rotation = closedLeavesWas[i];
            closedLeaves.Clear(); closedLeavesWas.Clear();
            return;
        }
        if (storeRoot == null || closedLeaves.Count > 0) return;
        foreach (Transform t in storeRoot)
        {
            if (t.name != "Door_Leaf") continue;
            float sx = Mathf.Sign(t.position.x);
            closedLeaves.Add(t); closedLeavesWas.Add(t.rotation);
            t.rotation = Quaternion.Euler(0f, -sx * 90f, 0f);   // 문짝은 경첩에서 +z(바깥)로 뻗어 있다: 가운데(−sx) 쪽으로 돌린다
        }
    }

    void MorningLook(bool on)
    {
        var main = Camera.main;
        if (on == morningLook) return;
        morningLook = on;
        if (on)
        {
            dawnAt = -1f;   // Update 가 유리 색을 밤에서 새벽으로 옮기지 않게
            if (windowMat != null) windowMat.color = MorningGlass;
            savedAmbient = RenderSettings.ambientLight;
            RenderSettings.ambientLight = MorningAmbient;
            savedMFog = RenderSettings.fog; savedMFogMode = RenderSettings.fogMode; savedMFogColor = RenderSettings.fogColor;
            savedMFogStart = RenderSettings.fogStartDistance; savedMFogEnd = RenderSettings.fogEndDistance; savedMFogDensity = RenderSettings.fogDensity;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 12f;
            RenderSettings.fogEndDistance = 80f;
            RenderSettings.fogColor = MorningSky;
            if (main != null)
            {
                savedClear = main.clearFlags; savedBg = main.backgroundColor;
                main.clearFlags = CameraClearFlags.SolidColor;
                main.backgroundColor = MorningSky;
            }
            savedStreet.Clear();
            foreach (var l in streetLights) { savedStreet.Add(l != null ? l.intensity : 0f); if (l != null) l.intensity = 0f; }
            // 빛나던 등 면은 빛을 끈 흰 유리로 (붉은 가로등 이상현상도 같은 방법을 쓰니 그 값을 두었다가 되돌린다)
            savedLamps.Clear();
            var offLamp = new MaterialPropertyBlock();
            offLamp.SetColor("_BaseColor", new Color(0.72f, 0.72f, 0.7f));
            offLamp.SetColor("_EmissionColor", Color.black);
            foreach (var r in streetLamps)
            {
                var was = new MaterialPropertyBlock();
                if (r != null) { r.GetPropertyBlock(was); r.SetPropertyBlock(offLamp); }
                savedLamps.Add(was);
            }
            // 햇빛이 유리를 지나 들어오게
            // 햇빛이 유리를 지나 들어오게, 길 건너편 건물이 해를 가리지 않게 (그림자만 끈다. 되돌릴 값을 둔다)
            morningGlass.Clear(); morningGlassWas.Clear();
            if (storeRoot != null)
                foreach (var r in storeRoot.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.shadowCastingMode == ShadowCastingMode.Off) continue;
                    bool glass = windowMat != null && r.sharedMaterial == windowMat;
                    bool across = r.bounds.min.z > OutsideLayout.RoadFar - 0.3f;
                    if (!glass && !across) continue;
                    morningGlass.Add(r); morningGlassWas.Add(r.shadowCastingMode); r.shadowCastingMode = ShadowCastingMode.Off;
                }
            // 밤 화면 색(채도 −30·푸른 그림자, NightLook)이 아침 해까지 잿빛으로 눌렀다: 엔딩 동안만 따뜻하고 조금 밝게 되돌린다
            if (morningGrade == null)
                morningGrade = RiskVolume("MorningGrade", pf =>
                {
                    var ca = pf.Add<ColorAdjustments>(true);
                    ca.saturation.Override(28f);
                    ca.postExposure.Override(0.35f);
                    ca.colorFilter.Override(new Color(1f, 0.96f, 0.9f));
                    pf.Add<Vignette>(true).intensity.Override(0.12f);
                });
            morningGrade.weight = 1f;
            var go = new GameObject("Ending_Sun");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(MorningSunPitch, MorningSunYaw, 0f);
            endSun = go.AddComponent<Light>();
            endSun.type = LightType.Directional;
            endSun.color = MorningSun;
            endSun.intensity = MorningSunIntensity;
            endSun.shadows = LightShadows.Soft;
            endSun.shadowStrength = 0.85f;
            endSun.shadowBias = 0.05f;
            endSun.shadowNormalBias = 0.4f;
            return;
        }
        if (endSun != null) Destroy(endSun.gameObject);
        endSun = null;
        if (morningGrade != null) morningGrade.weight = 0f;
        RenderSettings.ambientLight = savedAmbient;
        RenderSettings.fog = savedMFog; RenderSettings.fogMode = savedMFogMode; RenderSettings.fogColor = savedMFogColor;
        RenderSettings.fogStartDistance = savedMFogStart; RenderSettings.fogEndDistance = savedMFogEnd; RenderSettings.fogDensity = savedMFogDensity;
        if (main != null) { main.clearFlags = savedClear; main.backgroundColor = savedBg; }
        for (int i = 0; i < streetLights.Count && i < savedStreet.Count; i++) if (streetLights[i] != null) streetLights[i].intensity = savedStreet[i];
        for (int i = 0; i < streetLamps.Count && i < savedLamps.Count; i++) if (streetLamps[i] != null) streetLamps[i].SetPropertyBlock(savedLamps[i]);
        for (int i = 0; i < morningGlass.Count; i++) if (morningGlass[i] != null) morningGlass[i].shadowCastingMode = morningGlassWas[i];
        morningGlass.Clear(); morningGlassWas.Clear();
    }

    void ClearEndingProps()
    {
        if (endingRoot != null) Destroy(endingRoot);
        endingRoot = null;
    }

    IEnumerator EndingScene(string id, Transform cam, EventData parkLook, EventData choiLook)
    {
        // 카메라 길: from → to 를 EndingSceneSec 동안 (부드럽게 출발·도착), 그 뒤로는 같은 방향으로 아주 천천히 더 간다
        Vector3 from, to, at;
        bool morning = id != "receiver" && id != "fired";
        var clerkAt = new Vector3(0f, 0f, CounterCamera.Home.z);
        switch (id)
        {
            case "suspension":
                StoreLightsFromOutside(0f);
                // 문을 닫고 닫힌 왼쪽 문짝 유리에 종이를 붙인다 (12-16 평가: 늘 열려 있는 문 사이 빈 곳에 종이가 떠 있었다)
                CloseDoorLeaves(true);
                PaperSign(new Vector3(-0.36f, 1.42f, StoreLayout.FrontZ + DoorLeafZ + 0.012f), Lang.T("영업 정지"), Lang.T("구청 처분에 따라 당분간 영업을 정지합니다."));
                from = new Vector3(0.9f, 1.62f, StoreLayout.FrontZ + 3.6f); to = new Vector3(0.35f, 1.58f, StoreLayout.FrontZ + 2.1f);
                at = new Vector3(-0.3f, 1.35f, StoreLayout.FrontZ);
                break;
            case "takeover":
                ShowClerk(clerkAt, false);   // 그림자 없는 나
                from = new Vector3(0.7f, 1.6f, 4.6f); to = new Vector3(0.45f, 1.55f, 2.9f);   // 12-14: 오른쪽 안쪽 곤돌라(면 x 1.1) 앞
                at = new Vector3(0f, 1.35f, clerkAt.z);
                break;
            case "receiver":
                SetLights(0.35f);
                HandsetOff(true);
                ShowClerk(clerkAt, true);
                var ph = phone != null ? phone.position : new Vector3(0.6f, 1f, 0.2f);
                from = ph + new Vector3(0.55f, 0.32f, 1.25f); to = ph + new Vector3(0.28f, 0.2f, 0.72f);
                at = Vector3.Lerp(ph, new Vector3(clerkAt.x, 1.4f, clerkAt.z), 0.55f);
                break;
            case "manager":
                ManagerProps();
                // 12-16 재평가: 계산대 구석을 멀리서 비스듬히 내려다봐 노트와 명찰이 작고(글이 안 읽혔다) 화면이 어두운 구석 같았다.
                // 노트와 명찰을 가까이, 거의 위에서 (손님 쪽에서 계산대 위를 내려다본다)
                from = new Vector3(0.42f, 1.42f, 0.98f); to = new Vector3(0.2f, 1.27f, 0.72f);
                at = new Vector3(0.05f, 0.97f, 0.16f);
                break;
            case "regulars":
                ShowYoonPoster();
                var poster = YoonPosterAt;
                if (parkLook != null) EndingStand(parkLook, new Vector3(1.75f, 0f, StoreLayout.FrontZ + 0.95f), poster);
                if (choiLook != null) EndingStand(choiLook, new Vector3(0.55f, 0f, StoreLayout.FrontZ + 1.05f), poster);
                from = new Vector3(3.9f, 1.62f, StoreLayout.FrontZ + 4.6f); to = new Vector3(3.0f, 1.6f, StoreLayout.FrontZ + 3.5f);
                at = new Vector3(1.1f, 1.3f, StoreLayout.FrontZ + 0.4f);
                break;
            case "happy":
                SetLights(1f);
                from = new Vector3(-3.6f, 2.15f, -1.55f); to = new Vector3(-2.3f, 2.0f, -1.5f);
                at = new Vector3(0.6f, 0.95f, 4.0f);
                break;
            case "ordinary":
                var stop = OutsideLayout.BusStop;
                from = new Vector3(stop.x - 3.2f, 1.62f, stop.z + 0.6f); to = new Vector3(stop.x - 1.6f, 1.6f, stop.z + 0.3f);
                at = new Vector3(0.6f, 2.0f, StoreLayout.FrontZ);   // 정류장에서 돌아본 불 켜진 매장 (도로 쪽은 어둡다)
                break;
            default:   // fired: 화면은 휴대폰 그림이 덮는다. 뒤는 불 꺼진 매장
                SetLights(0.05f);
                from = new Vector3(0f, CounterCamera.EyeY, CounterCamera.Home.z); to = from + new Vector3(0f, 0f, 0.4f);
                at = new Vector3(0f, 1.1f, StoreLayout.FrontZ);
                break;
        }
        if (morning) MorningLook(true);

        float t = 0f;
        var drift = (to - from) / EndingSceneSec;
        while (endingOn)
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / EndingSceneSec));
            var p = Vector3.Lerp(from, to, k) + (t > EndingSceneSec ? drift * 0.12f * (t - EndingSceneSec) : Vector3.zero);   // 글이 뜬 뒤에도 아주 조금씩
            cam.SetPositionAndRotation(p, Quaternion.LookRotation(at - p));
            t += GameTime.Delta;   // 글이 뜨는 때(GameTime.Now)와 맞춘다
            yield return null;
        }
    }

    // 계산대 뒤의 '나' (평소엔 CCTV 에만 비친다): 메인 카메라에도 보이게. shadow=false 면 그림자가 없다
    void ShowClerk(Vector3 at, bool shadow)
    {
        if (clerk == null) return;
        var main = Camera.main;
        if (main != null) main.cullingMask |= 1 << OnlyCctvLayer;
        clerkHeld = true;   // 카메라 방향을 따라 돌지 않는다 (StoreWorld.cs Update)
        clerk.position = at;
        clerk.rotation = Quaternion.LookRotation(Vector3.forward);
        SetSpeed(clerk, 0f);
        ClerkShadow(shadow);
    }

    void ClerkShadow(bool on)
    {
        if (clerk == null) return;
        foreach (var r in clerk.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = on ? ShadowCastingMode.On : ShadowCastingMode.Off;
    }

    void EndingStand(EventData look, Vector3 pos, Vector3 lookAt)
    {
        var go = BuildCustomer(look);
        go.name = "Ending_" + look.id;
        go.transform.SetParent(endingRoot.transform, true);
        go.transform.position = pos;
        var dir = lookAt - pos; dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f) go.transform.rotation = Quaternion.LookRotation(dir);
        SetSpeed(go.transform, 0f);
        var body = go.GetComponentInChildren<ProceduralWalk>();
        if (body != null) body.lookAt = lookAt;
    }

    // 유리문 바깥에 붙인 종이: 흰 종이 + 큰 제목 + 작은 글 (바깥 +z 에서 읽힌다)
    void PaperSign(Vector3 pos, string title, string line)
    {
        var rot = Quaternion.Euler(0f, 180f, -1.5f);
        var paper = FlatQuad("Ending_Sign", endingRoot.transform, Flat(new Color(0.93f, 0.92f, 0.88f)));
        paper.transform.SetPositionAndRotation(pos, rot);
        paper.transform.localScale = new Vector3(0.42f, 0.594f, 1f);
        var front = rot * new Vector3(0f, 0f, -0.004f);   // 종이 앞면 쪽으로 조금
        WorldText(pos + rot * new Vector3(0f, 0.15f, 0f) + front, rot, title, 0.075f, new Color(0.62f, 0.06f, 0.05f), 0.36f, true);
        WorldText(pos + rot * new Vector3(0f, -0.06f, 0f) + front, rot, line, 0.026f, new Color(0.12f, 0.12f, 0.12f), 0.34f, false);
    }

    Material Flat(Color c)
    {
        var m = new Material(customerMaterial != null ? customerMaterial : new Material(Shader.Find("Universal Render Pipeline/Lit")));
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        return m;
    }

    // 계산대 위: 수칙 노트(검은 표지, 흰 이름표)와 '점장' 명찰. 손님 쪽(+z)에서 내려다볼 때 읽힌다
    void ManagerProps()
    {
        var flatUp = Quaternion.Euler(90f, 180f, 0f);   // 누운 글: 위를 보고, 글의 위쪽이 계산대 안(-z)
        var top = new Vector3(-0.05f, 0.965f, 0.18f);
        var book = GameObject.CreatePrimitive(PrimitiveType.Cube);
        book.name = "Ending_Notebook";
        Destroy(book.GetComponent<Collider>());
        book.transform.SetParent(endingRoot.transform, false);
        book.transform.SetPositionAndRotation(top + new Vector3(0f, 0.008f, 0f), Quaternion.Euler(0f, -8f, 0f));
        book.transform.localScale = new Vector3(0.2f, 0.016f, 0.27f);
        book.GetComponent<Renderer>().sharedMaterial = Flat(new Color(0.08f, 0.08f, 0.09f));
        var bookRot = Quaternion.Euler(0f, -8f, 0f);
        var labelAt = top + new Vector3(0f, 0.0165f, 0f) + bookRot * new Vector3(0f, 0f, -0.03f);
        var label = GameObject.CreatePrimitive(PrimitiveType.Quad);
        label.name = "Ending_NotebookLabel";
        Destroy(label.GetComponent<Collider>());
        label.transform.SetParent(endingRoot.transform, false);
        label.transform.SetPositionAndRotation(labelAt, bookRot * flatUp);
        label.transform.localScale = new Vector3(0.13f, 0.045f, 1f);
        label.GetComponent<Renderer>().sharedMaterial = Flat(new Color(0.9f, 0.88f, 0.8f));
        WorldText(labelAt + Vector3.up * 0.002f, bookRot * flatUp, Lang.T("야간 수칙"), 0.022f, new Color(0.1f, 0.1f, 0.1f), 0f, true);

        var tagRot = Quaternion.Euler(0f, 12f, 0f);
        var tagAt = top + new Vector3(0.175f, 0.004f, 0.03f);
        var tag = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tag.name = "Ending_NameTag";
        Destroy(tag.GetComponent<Collider>());
        tag.transform.SetParent(endingRoot.transform, false);
        tag.transform.SetPositionAndRotation(tagAt, tagRot);
        tag.transform.localScale = new Vector3(0.1f, 0.008f, 0.032f);
        tag.GetComponent<Renderer>().sharedMaterial = Flat(new Color(0.95f, 0.95f, 0.93f));
        WorldText(tagAt + Vector3.up * 0.0045f, tagRot * flatUp, Lang.T("점장"), 0.02f, new Color(0.12f, 0.12f, 0.14f), 0f, true);
    }

    // 3D 글자 (TextMesh, 게임 글꼴). 세계 좌표에 놓는다. size = 한 줄 높이(m). width > 0 이면 그 폭(m)에서 줄을 바꾼다
    void WorldText(Vector3 pos, Quaternion rot, string text, float size, Color c, float width, bool bold)
    {
        var go = new GameObject("Ending_Text");
        go.transform.SetParent(endingRoot.transform, false);
        go.transform.SetPositionAndRotation(pos, rot);
        var tm = go.AddComponent<TextMesh>();
        var font = Ui.Sans != null ? Ui.Sans : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.font = font;
        tm.fontSize = 64;
        tm.characterSize = size / 6.4f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        tm.color = c;
        tm.text = width > 0f ? Wrap(text, font, tm, width) : text;
        if (font.material != null) go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
    }

    // 낱말(공백) 단위로 width 에 맞춰 줄을 바꾼다 (한 낱말이 길면 글자 단위)
    static string Wrap(string text, Font font, TextMesh tm, float width)
    {
        font.RequestCharactersInTexture(text, tm.fontSize, tm.fontStyle);
        float scale = tm.characterSize * 0.1f;   // TextMesh: 글자 크기 1, fontSize 64 의 한 단위 = 0.1 × characterSize
        var sb = new System.Text.StringBuilder();
        float line = 0f;
        foreach (var word in text.Split(' '))
        {
            float w = 0f;
            foreach (char ch in word) { CharacterInfo ci; if (font.GetCharacterInfo(ch, out ci, tm.fontSize, tm.fontStyle)) w += ci.advance * scale; }
            float space = 0f;
            CharacterInfo sp; if (font.GetCharacterInfo(' ', out sp, tm.fontSize, tm.fontStyle)) space = sp.advance * scale;
            if (line > 0f && line + space + w > width) { sb.Append('\n'); line = 0f; }
            else if (line > 0f) { sb.Append(' '); line += space; }
            sb.Append(word);
            line += w;
        }
        return sb.ToString();
    }
}
