using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 출근길 (PLAN_NEXT 5단계, 1·4·7일차, Data/story/commute.json). 브리핑 전에 건너편 인도 정류장에서 버스가 떠나고,
// 매장 앞 횡단보도를 건너 출입문까지 걷는다. 이야기 장치라 판단·급여·위험도·엔딩과 상관없다.
// - 실종 전단이 날마다 늘고(OutsideLayout.PosterSpots 앞에서부터), 불 켜진 창이 줄어든다(lit).
// - 1일차: 문 앞에서 점장이 수칙 노트를 건네고 간다. 얼굴·말투(언제나 존댓말)·그림자를 미리 보여 준다.
//   7일차 밤에 오는 '점장'(늘 가짜)은 같은 모델이다.
// - 4일차: 매장 위층 불 켜진 창에 누가 서서 내려다본다 (그날 인수인계 메모 '너 오는 거 봤어').
// - 7일차: 뒤에서 누가 따라온다. 보고 있으면 멈추고, 발소리는 내 발소리보다 조금 늦게 난다. 문 앞에서 돌아보면 없다.
// 바깥 순찰과 같은 무대·걷기(CharacterController)를 쓰지만 이상현상·조준·잡무는 없다. 끝나면 모두 치우고 계산대로 돌아간다.
public partial class StoreWorld
{
    public enum CommuteStage { Off, Walk, Meet, Arrived }

    const float CommuteWalk = 1.45f, CommuteRun = 2.6f;
    const float MeetLookY = 1.02f;
    const float MeetDistance = 2.7f;      // 점장에게 이만큼 다가가면 말을 건다
    const float ArriveDistance = 0.9f;    // 문 앞(DoorFront)에서 이만큼이면 닿았다
    const float FollowGap = 7.5f;         // 따라오는 것이 내 뒤 이만큼(지나온 길로)에 있으려 한다
    const float TrailStep = 0.4f;

    CommuteStage commuteStage;
    CommuteDay commuteDay;
    readonly List<GameObject> commuteObjects = new List<GameObject>();
    readonly List<Coroutine> commuteRoutines = new List<Coroutine>();
    readonly Dictionary<Renderer, Material> commuteWindows = new Dictionary<Renderer, Material>();
    readonly List<Vector3> commuteTrail = new List<Vector3>();
    Transform commuteManager, commuteNotebook, commuteFollower;
    Light doorLight;
    Vector3 commuteCounterPos;
    Quaternion commuteCounterRot;
    float commuteLookYaw, commuteLookPitch, followerMovedAt = -9f;
    bool commuteLookLock, managerMet, notebookTaken, clerkWasActive;
    int autoWaypoint;
    static Material posterMatBase;
    static readonly Dictionary<string, Material> posterMats = new Dictionary<string, Material>();
    static AudioClip busEngineClip, busDoorClip;

    public CommuteStage Commute { get { return commuteStage; } }
    public bool NotebookTaken { get { return notebookTaken; } }   // 1일차: 노트가 내 손에 왔다
    public bool CommuteAuto;   // 봇: 정해진 길을 저절로 걷는다
    public bool CommuteFollowerSeen { get { return commuteFollower != null && FollowerInView(); } }

    // 봇이 걷는 길: 건너편 인도 → 횡단보도 → 출입문
    static readonly Vector3[] AutoPath = { new Vector3(1.4f, 0, 21.4f), new Vector3(1.2f, 0, 14.0f), new Vector3(0.1f, 0, 11.1f), OutsideLayout.DoorFront };

    // ------------------------------------------------------------ 시작·끝

    public void BeginCommute(CommuteDay d, EventData managerLook, EventData strangerLook, EventData seniorLook)
    {
        EndCommute();
        var main = Camera.main;
        if (main == null || d == null) return;
        commuteDay = d;
        commuteCounterPos = main.transform.position;
        commuteCounterRot = main.transform.rotation;
        var look = main.GetComponent<CounterCamera>();
        if (look != null) look.enabled = false;
        EnsureWalker(main);
        walker.enabled = false;
        main.transform.position = OutsideLayout.CommuteStart;
        patrolYaw = OutsideLayout.CommuteYaw;
        patrolPitch = -3f;   // 길 건너 간판을 올려다본다
        main.transform.rotation = Quaternion.Euler(patrolPitch, patrolYaw, 0);
        walker.enabled = true;
        fallSpeed = walked = 0;
        commuteTrail.Clear();
        commuteTrail.Add(Flat(main.transform.position));
        autoWaypoint = 0;
        commuteLookLock = managerMet = notebookTaken = false;
        followerMovedAt = -9f;

        // 안개·바람: 바깥 순찰과 같은 값을 저장했다가 되돌린다
        savedFog = RenderSettings.fog;
        savedFogMode = RenderSettings.fogMode;
        savedFogStart = RenderSettings.fogStartDistance;
        savedFogEnd = RenderSettings.fogEndDistance;
        savedFogDensity = RenderSettings.fogDensity;
        savedFogColor = RenderSettings.fogColor;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = OutsideFogDensity * (d.fog > 0f ? d.fog : 1f);
        RenderSettings.fogColor = new Color(0.012f, 0.014f, 0.02f);
        foreach (var o in dayObjects) if (o != null) o.SetActive(false);
        SetFlashlight(false);
        if (ambience != null && windClip != null) { ambience.clip = windClip; ambience.Play(); }
        clerkWasActive = clerk != null && clerk.gameObject.activeSelf;
        if (clerk != null) clerk.gameObject.SetActive(false);   // 계산대의 나는 아직 출근 전

        SetCommuteWindows(d.lit);
        PlacePosters(d);
        DoorLight(true);
        commuteRoutines.Add(StartCoroutine(BusLeaves()));
        if (d.manager && managerLook != null) PlaceManager(managerLook);
        if (d.passerby && strangerLook != null) commuteRoutines.Add(StartCoroutine(Passerby(strangerLook)));
        if (d.watcher) PlaceWatcher();
        if (d.senior) PlaceSeniorBehindCounter(seniorLook);   // StoreWorld.Senior.cs
        commuteStage = CommuteStage.Walk;
        patrolInput = true;
    }

    public void EndCommute()
    {
        if (commuteStage == CommuteStage.Off) return;
        commuteStage = CommuteStage.Off;
        patrolInput = false;
        commuteLookLock = false;
        foreach (var r in commuteRoutines) if (r != null) StopCoroutine(r);
        commuteRoutines.Clear();
        foreach (var o in commuteObjects)
            if (o != null) { modelWalkers.Remove(o.transform); Destroy(o); }
        commuteObjects.Clear();
        commuteManager = commuteNotebook = commuteFollower = null;
        foreach (var kv in commuteWindows) if (kv.Key != null) kv.Key.sharedMaterial = kv.Value;
        commuteWindows.Clear();
        DoorLight(false);
        RenderSettings.fog = savedFog;
        RenderSettings.fogMode = savedFogMode;
        RenderSettings.fogStartDistance = savedFogStart;
        RenderSettings.fogEndDistance = savedFogEnd;
        RenderSettings.fogDensity = savedFogDensity;
        RenderSettings.fogColor = savedFogColor;
        foreach (var o in dayObjects) if (o != null) o.SetActive(true);
        if (ambience != null) ambience.Stop();
        if (clerk != null && clerkWasActive) clerk.gameObject.SetActive(true);
        if (walker != null) walker.enabled = false;
        var main = Camera.main;
        if (main != null)
        {
            main.transform.SetPositionAndRotation(commuteCounterPos, commuteCounterRot);
            var look = main.GetComponent<CounterCamera>();
            if (look != null) look.enabled = true;
        }
    }

    static Vector3 Flat(Vector3 p) { return new Vector3(p.x, 0, p.z); }

    // ------------------------------------------------------------ 걷기

    void UpdateCommute()
    {
        if (commuteStage == CommuteStage.Off || walker == null || !walker.enabled) return;
        var t = walker.transform;
        bool free = commuteStage == CommuteStage.Walk && patrolInput;
        if (commuteLookLock)   // 말을 걸거나 돌아볼 때는 그쪽으로 고개가 돌아간다
        {
            patrolYaw = Mathf.MoveTowardsAngle(patrolYaw, commuteLookYaw, 110f * Time.deltaTime);
            patrolPitch = Mathf.MoveTowards(patrolPitch, commuteLookPitch, 45f * Time.deltaTime);
        }
        else if (patrolInput && !CommuteAuto && (MouseLook || Input.GetMouseButton(1)))
        {
            patrolYaw += Input.GetAxis("Mouse X") * LookSpeed;
            patrolPitch = Mathf.Clamp(patrolPitch - Input.GetAxis("Mouse Y") * LookSpeed, -60f, 60f);
        }

        var move = Vector3.zero;
        bool run = free && !CommuteAuto && Input.GetKey(KeyCode.LeftShift);
        if (free)
        {
            Vector3 dir;
            if (CommuteAuto) dir = AutoDirection(t.position);
            else
            {
                var input = new Vector3(Input.GetAxisRaw("Horizontal"), 0, Input.GetAxisRaw("Vertical"));
                if (input.sqrMagnitude > 1f) input.Normalize();
                dir = Quaternion.Euler(0, patrolYaw, 0) * input;
            }
            move = dir * (run ? CommuteRun : CommuteWalk);
        }
        t.rotation = Quaternion.Euler(patrolPitch, patrolYaw, 0);
        fallSpeed = walker.isGrounded ? -1f : fallSpeed - 9.8f * Time.deltaTime;
        var before = t.position;
        walker.Move((move + Vector3.up * fallSpeed) * Time.deltaTime);
        var d = t.position - before;
        d.y = 0;
        walked += d.magnitude;
        if (walked >= (run ? StepLength * 1.7f : StepLength))
        {
            walked = 0;
            playerStep ^= 1;
            PlayFoot("casual", t.position, run ? 0.6f : 0.42f);
            // 따라오는 것의 발소리는 내 발소리보다 조금 늦게, 움직였을 때만
            if (commuteFollower != null && Time.time - followerMovedAt < 0.5f) StartCoroutine(FollowerStep(0.26f + Random.value * 0.08f));
        }
        var here = Flat(t.position);
        if ((here - commuteTrail[commuteTrail.Count - 1]).magnitude >= TrailStep) commuteTrail.Add(here);

        UpdateFollower(t);
        if (commuteStage != CommuteStage.Walk) return;
        if (commuteManager != null && !managerMet && (Flat(commuteManager.position) - here).magnitude < MeetDistance) StartMeet(t);
        else if ((commuteManager == null || managerMet) && (OutsideLayout.DoorFront - here).magnitude < ArriveDistance) Arrive(t);
    }

    // 봇: 다음 길목 쪽으로 걷고, 고개도 그쪽으로 천천히 돌린다
    Vector3 AutoDirection(Vector3 at)
    {
        var p = Flat(at);
        while (autoWaypoint < AutoPath.Length - 1 && (AutoPath[autoWaypoint] - p).magnitude < 0.45f) autoWaypoint++;
        var dir = AutoPath[autoWaypoint] - p;
        if (dir.magnitude < 0.05f) return Vector3.zero;
        dir.Normalize();
        float want = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        patrolYaw = Mathf.MoveTowardsAngle(patrolYaw, want, 70f * Time.deltaTime);
        patrolPitch = Mathf.MoveTowards(patrolPitch, 0f, 20f * Time.deltaTime);
        return dir;
    }

    // 봇이 잠깐 고개를 돌린다 (그동안 멈춰 선다). yaw 가 NaN 이면 놓는다.
    public void CommuteLook(float yaw, float pitch)
    {
        if (float.IsNaN(yaw)) { commuteLookLock = false; patrolInput = commuteStage == CommuteStage.Walk; return; }
        commuteLookLock = true;
        commuteLookYaw = yaw;
        commuteLookPitch = pitch;
        patrolInput = false;
    }

    void LookAtPoint(Transform cam, Vector3 at)
    {
        var dir = at - cam.position;
        commuteLookYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        commuteLookPitch = -Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        commuteLookLock = true;
    }

    void Arrive(Transform cam)
    {
        commuteStage = CommuteStage.Arrived;
        patrolInput = false;
        if (commuteDay.follower)
        {
            // 돌아본다: 아무도 없다
            if (commuteFollower != null) { Destroy(commuteFollower.gameObject); commuteFollower = null; }
            LookAtPoint(cam, new Vector3(cam.position.x + 1.5f, 1.5f, OutsideLayout.RoadFar));
        }
        else LookAtPoint(cam, new Vector3(0, 1.3f, StoreLayout.FrontZ - 3f));   // 유리문 너머 계산대
    }

    // ------------------------------------------------------------ 1일차: 점장

    void PlaceManager(EventData look)
    {
        var root = BuildCustomer(look);
        root.name = "Commute_Manager";
        root.transform.SetPositionAndRotation(OutsideLayout.ManagerWait, Quaternion.Euler(0, 160f, 0));
        commuteObjects.Add(root);
        commuteManager = root.transform;
        foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;   // 그림자를 보여 준다

        // 손때 묻은 수칙 노트 (오른손에 쥐고 있다)
        var book = new GameObject("Commute_Notebook").transform;
        book.SetParent(transform, false);
        var cover = Part(PrimitiveType.Cube, book, Vector3.zero, new Vector3(0.155f, 0.215f, 0.018f), LitBase(), new Color(0.16f, 0.24f, 0.2f));
        cover.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
        Part(PrimitiveType.Cube, book, new Vector3(0.004f, 0, 0), new Vector3(0.15f, 0.208f, 0.02f), LitBase(), new Color(0.86f, 0.83f, 0.74f));   // 종이 단면
        Part(PrimitiveType.Cube, book, new Vector3(-0.072f, 0, 0), new Vector3(0.014f, 0.217f, 0.021f), LitBase(), new Color(0.1f, 0.12f, 0.11f));   // 책등
        commuteObjects.Add(book.gameObject);
        commuteNotebook = book;
        var w = root.GetComponentInChildren<ProceduralWalk>();
        if (w != null) w.Grip(false, book, 0.215f, 0.01f, Quaternion.identity);
        else book.position = root.transform.position + new Vector3(0.25f, 0.9f, 0.05f);
        commuteRoutines.Add(StartCoroutine(ManagerWatches()));
    }

    // 기다리는 동안 오는 쪽을 본다
    IEnumerator ManagerWatches()
    {
        while (commuteManager != null && !managerMet)
        {
            var w = commuteManager.GetComponentInChildren<ProceduralWalk>();
            var cam = Camera.main;
            if (w != null && cam != null)
                w.lookAt = (Flat(cam.transform.position) - Flat(commuteManager.position)).magnitude < 9f ? cam.transform.position : (Vector3?)null;
            yield return null;
        }
    }

    void StartMeet(Transform cam)
    {
        managerMet = true;
        commuteStage = CommuteStage.Meet;
        patrolInput = false;
        LookAtPoint(cam, commuteManager.position + Vector3.up * MeetLookY);   // 얼굴과 손(노트)이 아래 말 칸 위로 함께 보이게 허리께를 본다
        commuteRoutines.Add(StartCoroutine(FaceSlow(commuteManager, Flat(cam.position))));
        var w = commuteManager.GetComponentInChildren<ProceduralWalk>();
        if (w != null) w.lookAt = cam.position;
    }

    // 노트를 내민다: 손을 뻗고, 노트가 내 손(화면 아래)으로 온다
    public void CommuteGiveNotebook()
    {
        if (commuteManager == null || commuteNotebook == null) { notebookTaken = true; return; }
        commuteRoutines.Add(StartCoroutine(GiveNotebook()));
    }

    IEnumerator GiveNotebook()
    {
        var cam = Camera.main;
        var w = commuteManager != null ? commuteManager.GetComponentInChildren<ProceduralWalk>() : null;
        if (cam == null) { notebookTaken = true; yield break; }
        var toCam = Flat(cam.transform.position) - Flat(commuteManager.position);
        var hand = commuteManager.position + toCam.normalized * Mathf.Min(0.55f, toCam.magnitude * 0.45f) + Vector3.up * 1.12f;
        LookAtPoint(cam.transform, hand + Vector3.up * 0.12f);   // 내미는 노트로 눈이 간다
        if (w != null) yield return Reach(w, false, hand, 0.9f, 0.1f);
        else yield return new WaitForSeconds(0.6f);
        if (commuteNotebook == null) { notebookTaken = true; yield break; }
        if (w != null) w.Release(false);
        commuteNotebook.SetParent(transform, true);
        var from = commuteNotebook.position;
        var fromRot = commuteNotebook.rotation;
        for (float t = 0; t < 0.55f && commuteNotebook != null; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.55f);
            var to = cam.transform.position + cam.transform.forward * 0.32f - cam.transform.up * 0.3f;
            commuteNotebook.SetPositionAndRotation(Vector3.Lerp(from, to, k), Quaternion.Slerp(fromRot, cam.transform.rotation * Quaternion.Euler(70f, 0, 0), k));
            yield return null;
        }
        if (commuteNotebook != null) commuteNotebook.gameObject.SetActive(false);
        notebookTaken = true;
        if (w != null) w.SetPose(false, ProceduralWalk.Pose.Free, 0.4f);
        if (commuteManager != null && commuteStage == CommuteStage.Meet) LookAtPoint(cam.transform, commuteManager.position + Vector3.up * MeetLookY);
    }

    // 말이 끝났다: 점장은 손목시계를 보고 인도를 따라 왼쪽으로 간다
    public void CommuteMeetDone()
    {
        if (commuteStage != CommuteStage.Meet) return;
        if (!notebookTaken && commuteNotebook != null) commuteNotebook.gameObject.SetActive(false);
        notebookTaken = true;
        commuteStage = CommuteStage.Walk;
        commuteLookLock = false;
        patrolInput = true;
        if (commuteManager != null) commuteRoutines.Add(StartCoroutine(ManagerLeaves(commuteManager)));
    }

    IEnumerator ManagerLeaves(Transform m)
    {
        var w = m.GetComponentInChildren<ProceduralWalk>();
        if (w != null) w.lookAt = null;
        float speed = 1.25f;
        var a = new Vector3(-3.2f, 0, 12.35f);
        var b = new Vector3(-12.5f, 0, 12.7f);
        yield return Walk(m, a, speed, false, b);
        if (m == null) yield break;
        yield return Walk(m, b, speed, false);
        if (m != null) { modelWalkers.Remove(m); Destroy(m.gameObject); }
    }

    // 출입문 위 등: 문 앞 사람의 그림자가 인도에 똑똑히 진다
    void DoorLight(bool on)
    {
        if (!on) { if (doorLight != null) Destroy(doorLight.gameObject); doorLight = null; return; }
        if (doorLight != null) return;
        doorLight = new GameObject("Commute_DoorLight").AddComponent<Light>();
        doorLight.transform.SetParent(transform, false);
        doorLight.transform.SetPositionAndRotation(new Vector3(0, 2.95f, StoreLayout.FrontZ + 0.35f), Quaternion.Euler(64f, 0, 0));
        doorLight.type = LightType.Spot;
        doorLight.spotAngle = 105f;
        doorLight.innerSpotAngle = 60f;
        doorLight.range = 8f;
        doorLight.intensity = 5f;
        doorLight.color = new Color(1f, 0.95f, 0.86f);
        doorLight.shadows = LightShadows.Soft;
        doorLight.shadowStrength = 0.85f;
    }

    // ------------------------------------------------------------ 버스·지나가는 사람

    IEnumerator BusLeaves()
    {
        var bus = BuildBus();
        commuteObjects.Add(bus.gameObject);
        var src = bus.gameObject.AddComponent<AudioSource>();
        src.clip = busEngineClip ?? (busEngineClip = BusEngine());
        src.loop = true;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 4f;
        src.maxDistance = 70f;
        src.volume = 0.75f;
        src.Play();
        yield return new WaitForSeconds(0.7f);
        PlayAt(busDoorClip ?? (busDoorClip = BusDoor()), bus.position + new Vector3(1.5f, 1.2f, 1.2f), 0.7f);
        yield return new WaitForSeconds(1.1f);
        float v = 0f;
        while (bus != null && bus.position.x > -48f)
        {
            v = Mathf.Min(9.5f, v + 1.7f * Time.deltaTime);
            bus.position += Vector3.left * v * Time.deltaTime;
            src.pitch = 0.8f + v * 0.045f;
            foreach (Transform wheel in bus)
                if (wheel.name == "Bus_Wheel") wheel.Rotate(Vector3.up, -v / 0.48f * Mathf.Rad2Deg * Time.deltaTime, Space.Self);
            yield return null;
        }
        if (bus != null) Destroy(bus.gameObject);
    }

    // 초록 지선 버스 (앞이 -x: 건너편 차로를 따라 왼쪽으로 간다)
    Transform BuildBus()
    {
        var bus = new GameObject("Commute_Bus").transform;
        bus.SetParent(transform, false);
        bus.position = new Vector3(OutsideLayout.CommuteStart.x - 2.0f, OutsideLayout.RoadY, OutsideLayout.BusLaneZ + 0.55f);   // 막 내린 버스가 눈앞에 서 있다가 떠나며 길 건너 매장이 드러난다
        var green = new Color(0.16f, 0.5f, 0.27f);
        Part(PrimitiveType.Cube, bus, new Vector3(0, 1.75f, 0), new Vector3(10.6f, 2.3f, 2.48f), LitBase(), green);
        Part(PrimitiveType.Cube, bus, new Vector3(0, 3.0f, 0), new Vector3(10.4f, 0.22f, 2.38f), LitBase(), new Color(0.82f, 0.84f, 0.82f));
        Part(PrimitiveType.Cube, bus, new Vector3(0, 0.55f, 0), new Vector3(10.5f, 0.32f, 2.46f), LitBase(), new Color(0.12f, 0.13f, 0.14f));
        // 창은 실내등 빛이 비치는 정도로만 밝다 (너무 밝으면 흰 판으로 보인다). 창틀 기둥으로 칸을 나눈다.
        var glass = BusWindowMaterial(7f);
        var frame = new Color(0.08f, 0.09f, 0.1f);
        foreach (float s in new[] { -1f, 1f })
        {
            var band = Part(PrimitiveType.Cube, bus, new Vector3(0.35f, 2.05f, s * 1.245f), new Vector3(8.6f, 1.0f, 0.02f), glass, Color.white);
            band.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (int k = 0; k <= 7; k++)
                Part(PrimitiveType.Cube, bus, new Vector3(-3.95f + k * 1.228f, 2.05f, s * 1.258f), new Vector3(0.09f, 1.04f, 0.02f), LitBase(), frame);
            Part(PrimitiveType.Cube, bus, new Vector3(0.35f, 2.57f, s * 1.258f), new Vector3(8.7f, 0.06f, 0.02f), LitBase(), frame);
            Part(PrimitiveType.Cube, bus, new Vector3(0.35f, 1.53f, s * 1.258f), new Vector3(8.7f, 0.06f, 0.02f), LitBase(), frame);
        }
        Part(PrimitiveType.Cube, bus, new Vector3(-5.31f, 2.0f, 0), new Vector3(0.02f, 1.5f, 2.2f), Glow(new Color(0.5f, 0.55f, 0.5f), 0.4f), Color.white);   // 앞 유리
        Part(PrimitiveType.Cube, bus, new Vector3(-5.32f, 2.86f, 0), new Vector3(0.03f, 0.22f, 1.5f), Glow(new Color(1f, 0.55f, 0.1f), 2.2f), Color.white);  // 행선지 판
        Part(PrimitiveType.Cube, bus, new Vector3(5.31f, 2.15f, 0), new Vector3(0.02f, 0.8f, 1.7f), BusWindowMaterial(1.4f), Color.white);   // 뒷유리
        Part(PrimitiveType.Cube, bus, new Vector3(5.32f, 2.15f, 0), new Vector3(0.02f, 0.84f, 0.07f), LitBase(), frame);
        foreach (float s in new[] { -1f, 1f })
        {
            Part(PrimitiveType.Cube, bus, new Vector3(-5.31f, 0.9f, s * 0.95f), new Vector3(0.03f, 0.16f, 0.32f), Glow(new Color(1f, 0.97f, 0.85f), 3f), Color.white);   // 전조등
            Part(PrimitiveType.Cube, bus, new Vector3(5.31f, 1.0f, s * 1.0f), new Vector3(0.03f, 0.32f, 0.14f), Glow(new Color(1f, 0.08f, 0.05f), 3.5f), Color.white);  // 미등
            foreach (float x in new[] { -3.3f, 3.4f })
            {
                var wheel = Part(PrimitiveType.Cylinder, bus, new Vector3(x, 0.48f, s * 1.08f), new Vector3(0.96f, 0.16f, 0.96f), LitBase(), new Color(0.06f, 0.06f, 0.07f));
                wheel.name = "Bus_Wheel";
                wheel.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            }
        }
        var inside = new GameObject("Bus_Inside").AddComponent<Light>();
        inside.transform.SetParent(bus, false);
        inside.transform.localPosition = new Vector3(0, 2.2f, 0);
        inside.type = LightType.Point;
        inside.range = 6f;
        inside.intensity = 1.6f;
        inside.color = new Color(1f, 0.92f, 0.75f);
        inside.shadows = LightShadows.None;
        var head = new GameObject("Bus_Headlight").AddComponent<Light>();
        head.transform.SetParent(bus, false);
        head.transform.localPosition = new Vector3(-5.5f, 1.0f, 0);
        head.transform.localRotation = Quaternion.Euler(8f, -90f, 0);
        head.type = LightType.Spot;
        head.spotAngle = 70f;
        head.range = 22f;
        head.intensity = 5f;
        head.shadows = LightShadows.None;
        return bus;
    }

    // 버스 창: 불 켜진 실내 (천장 등, 의자 등받이, 손잡이 봉). 한 칸이 그림 한 장이고 panes 칸을 잇는다.
    static Texture2D busWindowTex;
    Material BusWindowMaterial(float panes)
    {
        if (busWindowTex == null)
        {
            const int w = 128, h = 64;
            busWindowTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, name = "Commute_BusWindow" };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                    float c = Mathf.Lerp(0.1f, 0.3f, v);                                    // 맞은편 벽·창: 위로 갈수록 밝다
                    if (v > 0.86f) c = 0.42f;                                                // 천장
                    if (v > 0.9f && v < 0.95f) c = 1f;                                       // 천장 등
                    if (Mathf.Abs(v - 0.76f) < 0.018f) c = 0.5f;                             // 가로 손잡이 봉
                    if (Mathf.Abs(u - 0.5f) < 0.012f && v < 0.86f) c = 0.45f;                // 세로 봉
                    foreach (float s0 in new[] { 0.1f, 0.56f })                              // 의자 등받이 둘
                    {
                        float su = (u - s0) / 0.34f, top = 0.44f - 0.05f * Mathf.Pow(Mathf.Abs(su * 2f - 1f), 3f);
                        if (su >= 0f && su <= 1f && v < top) c = v > top - 0.035f ? 0.26f : 0.045f;
                    }
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u) * 6f, 1f) * Mathf.Min(Mathf.Min(v, 1f - v) * 8f, 1f);
                    c *= Mathf.Lerp(0.55f, 1f, edge);                                        // 칸 가장자리는 조금 어둡다
                    px[y * w + x] = new Color(c, c * 0.95f, c * 0.8f, 1f);
                }
            busWindowTex.SetPixels(px);
            busWindowTex.Apply(false, true);
        }
        var m = Glow(Color.white, 0.85f);
        m.SetColor("_BaseColor", new Color(0.15f, 0.15f, 0.15f));
        m.SetTexture("_BaseMap", busWindowTex);
        m.SetTexture("_EmissionMap", busWindowTex);
        m.SetTextureScale("_BaseMap", new Vector2(panes, 1f));
        m.SetColor("_EmissionColor", new Color(1f, 0.93f, 0.8f) * 0.85f);
        return m;
    }

    Material Glow(Color c, float power)
    {
        var m = new Material(LitBase());
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * power);
        return m;
    }

    // 1일차: 건너편(매장 쪽) 인도를 사람이 하나 지나간다
    IEnumerator Passerby(EventData look)
    {
        yield return new WaitForSeconds(1.5f);
        var root = BuildCustomer(look);
        root.name = "Commute_Passerby";
        commuteObjects.Add(root);
        var t = root.transform;
        t.SetPositionAndRotation(new Vector3(13.5f, 0, 12.75f), Quaternion.Euler(0, -90f, 0));
        yield return Walk(t, new Vector3(-12.5f, 0, 12.55f), 1.15f, false);
        if (t != null) { modelWalkers.Remove(t); Destroy(t.gameObject); }
    }

    // ------------------------------------------------------------ 창·전단

    void SetCommuteWindows(int[] lit)
    {
        if (outsideRoot == null) return;
        Material litMat = null, darkMat = null;
        var rends = new Renderer[OutsideLayout.Windows.Length];
        for (int i = 0; i < rends.Length; i++)
        {
            var w = outsideRoot.Find("Window_" + i);
            rends[i] = w != null ? w.GetComponent<Renderer>() : null;
            if (rends[i] == null) continue;
            bool normal = System.Array.IndexOf(OutsideLayout.LitWindows, i) >= 0;
            if (normal && litMat == null) litMat = rends[i].sharedMaterial;
            if (!normal && darkMat == null) darkMat = rends[i].sharedMaterial;
        }
        if (litMat == null || darkMat == null) return;
        for (int i = 0; i < rends.Length; i++)
        {
            if (rends[i] == null) continue;
            commuteWindows[rends[i]] = rends[i].sharedMaterial;
            rends[i].sharedMaterial = lit != null && System.Array.IndexOf(lit, i) >= 0 ? litMat : darkMat;
        }
    }

    // 실종 전단: 날마다 OutsideLayout.PosterSpots 앞에서부터 늘어난다. 7일차엔 앞의 두 장이 하은의 것.
    void PlacePosters(CommuteDay d)
    {
        int n = Mathf.Min(d.posters, OutsideLayout.PosterSpots.Length);
        var rng = new System.Random(d.day * 131);
        for (int i = 0; i < n; i++)
        {
            string name = d.posterSenior && i < 2 ? "missing_senior" : "missing_" + (i % RunRules.MissingPosters);
            var mat = PosterMaterial(name);
            if (mat == null) continue;
            var nrm = OutsideLayout.PosterNormals[i];
            bool pole = Mathf.Abs(OutsideLayout.PosterSpots[i].z - 13.25f) < 0.2f;   // 가로등 기둥에 붙인 것은 좁다
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "Commute_Poster";
            q.transform.SetParent(transform, false);
            q.transform.SetPositionAndRotation(OutsideLayout.PosterSpots[i] + nrm * 0.004f,
                Quaternion.LookRotation(-nrm) * Quaternion.Euler(0, 0, (float)(rng.NextDouble() * 2 - 1) * 4f));
            q.transform.localScale = pole ? new Vector3(0.2f, 0.283f, 1f) : new Vector3(0.297f, 0.42f, 1f);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            commuteObjects.Add(q);
        }
    }

    Material PosterMaterial(string name)
    {
        Material m;
        if (posterMats.TryGetValue(name, out m) && m != null) return m;
        var tex = Resources.Load<Texture2D>("Posters/" + name);
        if (tex == null) return null;
        m = new Material(LitBase());
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        m.mainTexture = tex;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.9f));
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.12f);
        posterMats[name] = m;
        return m;
    }

    // 바깥 물체와 같은 URP Lit (손님 재질은 머리카락 층이 있는 전용 셰이더라 쓰지 않는다)
    Material LitBase()
    {
        if (posterMatBase == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            posterMatBase = sh != null ? new Material(sh) : new Material(customerMaterial);
        }
        return posterMatBase;
    }

    // 4일차: 매장 위층의 불 켜진 창(늘 켜진 3번)에 사람 그림자가 서서 내려다본다
    void PlaceWatcher()
    {
        int i = OutsideLayout.LitWindows[0];
        var at = OutsideLayout.Windows[i];
        var n = OutsideLayout.WindowNormals[i];
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(q.GetComponent<Collider>());
        q.name = "Commute_Watcher";
        q.transform.SetParent(transform, false);
        q.transform.SetPositionAndRotation(at + n * 0.036f + Vector3.down * 0.06f, Quaternion.LookRotation(-n));
        q.transform.localScale = new Vector3(0.95f, 1.08f, 1f);
        var mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = Silhouette() };
        mat.color = new Color(0.02f, 0.015f, 0.01f, 0.96f);
        var r = q.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        commuteObjects.Add(q);
    }

    // 창에 선 사람의 윗몸 (머리·어깨) 모양
    static Texture2D Silhouette()
    {
        const int w = 96, h = 112;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x - w * 0.5f) / w, v = y / (float)h;   // v: 아래 0
                float head = new Vector2(u / 0.15f, (v - 0.62f) / 0.17f).magnitude;
                float neck = Mathf.Abs(u) < 0.07f && v > 0.4f && v < 0.52f ? 0f : 9f;
                float sh = v < 0.46f ? Mathf.Abs(u) / (0.42f - Mathf.Max(0f, v - 0.3f) * 1.4f) : 9f;
                float d = Mathf.Min(head, Mathf.Min(neck, sh));
                px[y * w + x] = new Color(1, 1, 1, Mathf.Clamp01((1.04f - d) / 0.08f));
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // ------------------------------------------------------------ 7일차: 따라오는 것

    void UpdateFollower(Transform cam)
    {
        if (commuteDay == null || !commuteDay.follower || commuteStage != CommuteStage.Walk) return;
        int back = Mathf.RoundToInt(FollowGap / TrailStep);
        if (commuteFollower == null)
        {
            // 길을 건너기 시작하면 내가 보지 않을 때 뒤에 나타난다
            if (cam.position.z > OutsideLayout.RoadFar - 0.3f || commuteTrail.Count <= back + 2) return;
            var spawn = commuteTrail[commuteTrail.Count - 1 - back - 2];
            if (InView(cam, spawn + Vector3.up * 1.2f)) return;
            var f = new GameObject("Commute_Follower").transform;
            f.SetParent(transform, false);
            Figure(f, spawn, 0f, new Color(0.035f, 0.035f, 0.04f), 0);
            commuteObjects.Add(f.gameObject);
            commuteFollower = f;
            return;
        }
        var target = commuteTrail[Mathf.Max(0, commuteTrail.Count - 1 - back)];
        var body = commuteFollower.GetChild(0);
        var pos = Flat(body.position);
        if (!FollowerInView() && (target - pos).magnitude > 0.05f)
        {
            var next = Vector3.MoveTowards(pos, target, 2.3f * Time.deltaTime);
            body.position = new Vector3(next.x, PlaceY(next), next.z);
            followerMovedAt = Time.time;
        }
        var face = Flat(cam.position) - Flat(body.position);
        if (face.sqrMagnitude > 0.01f) body.rotation = Quaternion.LookRotation(face);
    }

    // 도로는 인도보다 낮다
    static float PlaceY(Vector3 p) { return p.z > OutsideLayout.SidewalkFar && p.z < OutsideLayout.RoadFar ? OutsideLayout.RoadY : 0f; }

    bool FollowerInView()
    {
        var cam = Camera.main;
        return cam != null && commuteFollower != null && commuteFollower.childCount > 0 && InView(cam.transform, commuteFollower.GetChild(0).position + Vector3.up * 1.2f);
    }

    static bool InView(Transform cam, Vector3 p)
    {
        return Vector3.Angle(cam.forward, p - cam.position) < 52f && (p - cam.position).magnitude < 30f;
    }

    IEnumerator FollowerStep(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (commuteFollower != null && commuteFollower.childCount > 0) PlayFoot("office", commuteFollower.GetChild(0).position, 0.5f);
    }

    // ------------------------------------------------------------ 소리 (합성)

    static AudioClip BusEngine()
    {
        const int rate = 22050;
        int n = rate * 2;
        var d = new float[n];
        var rng = new System.Random(11);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            lp += ((float)(rng.NextDouble() * 2 - 1) - lp) * 0.04f;
            float throb = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 12f * t);
            d[i] = (0.3f * Mathf.Sin(2f * Mathf.PI * 41f * t) + 0.18f * Mathf.Sin(2f * Mathf.PI * 82f * t) + 0.08f * Mathf.Sin(2f * Mathf.PI * 123f * t)) * throb + lp * 0.9f;
        }
        var clip = AudioClip.Create("bus_engine", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    // 문 닫히는 공기 소리 (치익)
    static AudioClip BusDoor()
    {
        const int rate = 22050;
        int n = (int)(rate * 0.9f);
        var d = new float[n];
        var rng = new System.Random(5);
        float hp = 0f, prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float x = (float)(rng.NextDouble() * 2 - 1);
            hp = 0.85f * (hp + x - prev);
            prev = x;
            float env = Mathf.Min(1f, t * 25f) * Mathf.Pow(1f - t, 1.6f);
            d[i] = hp * env * 0.5f + (t > 0.82f ? Mathf.Sin(2f * Mathf.PI * 70f * t) * (1f - t) * 3f : 0f);
        }
        var clip = AudioClip.Create("bus_door", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }
}
