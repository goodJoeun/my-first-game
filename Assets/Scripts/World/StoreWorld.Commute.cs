using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static SynthClips;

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

    public CommuteStage Commute { get { return commuteStage; } }
    public float CommuteIntroSec { get; private set; }   // 정류장 전단 앞에 서 있는 시간 (0 이면 없다). GameController 가 그동안 intro 를 보여 준다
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
        WanderReset();   // 매장으로 오지 않고 배회할 때 (StoreWorld.CommuteWander.cs)
        BodiesNewWalk();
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
        CommuteIntroSec = 0f;
        if (d.board > 0 && !string.IsNullOrEmpty(d.intro))
        {
            CommuteIntroSec = d.introSec > 0f ? d.introSec : 5.5f;
            CommuteIntroOn = true;
            PlaceBoard(d);
            commuteRoutines.Add(StartCoroutine(CommuteIntro(d, CommuteIntroSec)));
        }
    }

    // ------------------------------------------------------------ 정류장 벽의 실종 전단 (12-12)
    // 사용자: "게임 처음에 실종 전단을 먼저 보면서 이 마을에 이상한 게 있다는 분위기를 먼저 조성하고, 4일차에 '실종 전단이 늘었다' 하며 더 무겁게".
    // 버스에서 내리면 바로 뒤 벽의 전단을 보고 서 있다 (걷지 못한다, 버스가 등 뒤로 떠난다). 1일차는 셋(둘은 이 정류장에서 사라졌다),
    // 4일차는 일곱: 새로 붙은 둘(편의점 앞에서 사라진 사람)이 위에 겹쳐 하얗고, 정류장 불이 가끔 떨린다. 시선이 전단 쪽으로 조금 다가간다.
    // 그다음 고개가 길 건너 편의점 쪽으로 돌아가고 걷기 시작한다.

    static readonly string[] BoardNames = { "missing_0", "missing_1", "missing_2", "missing_3", "missing_4", "missing_2", "missing_0" };

    void PlaceBoard(CommuteDay d)
    {
        int n = Mathf.Min(d.board, OutsideLayout.BoardSpots.Length);
        var rng = new System.Random(d.day * 977 + 5);
        var nrm = Vector3.back;   // 벽이 길 쪽을 본다
        var mb = new MaterialPropertyBlock();
        for (int i = 0; i < n; i++)
        {
            var mat = PosterMaterial(BoardNames[i]);
            if (mat == null) continue;
            var s = OutsideLayout.BoardSpots[i];
            var q = FlatQuad("Commute_Board", transform, mat);
            q.transform.SetPositionAndRotation(new Vector3(s.x, s.y, OutsideLayout.FarFacade) + nrm * (0.004f + 0.0016f * i),
                Quaternion.LookRotation(-nrm) * Quaternion.Euler(0, 0, (float)(rng.NextDouble() * 2 - 1) * 5f));
            q.transform.localScale = new Vector3(0.297f, 0.42f, 1f);
            // 오래 붙어 있던 것은 누렇게 바래고, 4일차의 새 전단(3·4번)은 하얗다
            bool fresh = d.day >= 4 && (i == 3 || i == 4);
            var r = q.GetComponent<Renderer>();
            r.GetPropertyBlock(mb);
            var c = fresh ? new Color(0.97f, 0.97f, 0.95f) : new Color(0.80f, 0.77f, 0.68f) * (1f - 0.04f * (i % 3));
            mb.SetColor("_BaseColor", c);
            r.SetPropertyBlock(mb);
            commuteObjects.Add(q);
        }
        // 떼어 낸 전단의 찢긴 자국 (예전에도 있었다): 흰 종이 조각
        var scrap = PosterMaterial("flyer_back");
        if (scrap != null)
            for (int i = 0; i < 3; i++)
            {
                var q = FlatQuad("Commute_BoardScrap", transform, scrap);
                q.transform.SetPositionAndRotation(new Vector3(12.55f + i * 0.72f + (float)rng.NextDouble() * 0.1f, 1.86f - (i % 2) * 0.62f, OutsideLayout.FarFacade) + nrm * 0.003f,
                    Quaternion.LookRotation(-nrm) * Quaternion.Euler(0, 0, (float)(rng.NextDouble() * 2 - 1) * 25f));
                q.transform.localScale = new Vector3(0.07f + 0.05f * (float)rng.NextDouble(), 0.05f + 0.04f * (float)rng.NextDouble(), 1f);
                commuteObjects.Add(q);
            }
        // 정류장 표지판의 흐린 불빛이 벽을 비춘다 (없으면 전단이 어둠에 묻힌다)
        var lgo = new GameObject("Commute_BoardLight");
        lgo.transform.SetParent(transform, false);
        lgo.transform.position = new Vector3(13.5f, 2.55f, OutsideLayout.FarFacade - 0.9f);
        var l = lgo.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 3.2f;
        l.color = new Color(0.86f, 0.9f, 1f);
        l.intensity = d.day >= 4 ? 0.9f : 1.15f;
        l.shadows = LightShadows.None;
        boardLight = l;
        commuteObjects.Add(lgo);
    }

    Light boardLight;

    IEnumerator CommuteIntro(CommuteDay d, float sec)
    {
        var cam = Camera.main;
        if (cam == null) yield break;
        var start = cam.transform.position;
        // 처음부터 전단을 보고 서 있다
        var to = OutsideLayout.BoardLook - start;
        patrolYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        patrolPitch = -Mathf.Asin(Mathf.Clamp(to.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        commuteLookYaw = patrolYaw;
        commuteLookPitch = patrolPitch;
        commuteLookLock = true;
        patrolInput = false;
        bool heavy = d.day >= 4;
        float baseI = boardLight != null ? boardLight.intensity : 0f, flickAt = 0f;
        for (float t = 0f; t < sec; t += Time.deltaTime)
        {
            if (cam == null || walker == null) yield break;
            // 시선이 전단 쪽으로 천천히 다가간다 (4일차는 조금 더)
            float k = Mathf.SmoothStep(0f, 1f, t / sec);
            var want = start + (OutsideLayout.BoardLook - start).normalized * k * (heavy ? 0.32f : 0.18f);
            var step = want - cam.transform.position; step.y = 0f;
            if (walker.enabled) MoveWalker(step);
            // 전단 하나하나로 눈이 옮겨 간다 (아주 조금)
            var look = OutsideLayout.BoardLook + new Vector3(Mathf.Sin(t * 0.55f) * 0.32f, Mathf.Sin(t * 0.37f + 1f) * 0.06f, 0f);
            var dir = look - cam.transform.position;
            commuteLookYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            commuteLookPitch = -Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
            // 4일차: 정류장 불이 가끔 떨린다
            if (heavy && boardLight != null && Time.time > flickAt)
            {
                bool dip = Random.value < 0.3f;
                boardLight.intensity = dip ? baseI * Random.Range(0.15f, 0.5f) : baseI * Random.Range(0.9f, 1.05f);
                flickAt = Time.time + (dip ? Random.Range(0.05f, 0.12f) : Random.Range(0.4f, 1.6f));
            }
            yield return null;
        }
        if (boardLight != null) boardLight.intensity = baseI;
        // 고개가 길 건너 편의점 쪽으로 돌아간다. 돌아가면 걷는다
        commuteLookYaw = OutsideLayout.CommuteYaw;
        commuteLookPitch = -3f;
        while (Mathf.Abs(Mathf.DeltaAngle(patrolYaw, commuteLookYaw)) > 2f || Mathf.Abs(patrolPitch - commuteLookPitch) > 1f) yield return null;
        yield return new WaitForSeconds(0.3f);
        commuteLookLock = false;
        if (commuteStage == CommuteStage.Walk) patrolInput = true;
        CommuteIntroOn = false;
    }

    public bool CommuteIntroOn { get; private set; }   // 전단 앞에 서 있다 (고개가 편의점 쪽으로 다 돌 때까지)

    public void EndCommute()
    {
        if (commuteStage == CommuteStage.Off) return;
        commuteStage = CommuteStage.Off;
        CommuteIntroOn = false;
        WanderEnd();
        boardLight = null;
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
            patrolYaw += Input.GetAxis("Mouse X") * LookSpeed * GameSettings.LookSens;
            patrolPitch = Mathf.Clamp(patrolPitch - Input.GetAxis("Mouse Y") * LookSpeed * GameSettings.LookSens, -60f, 60f);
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
        MoveWalker((move + Vector3.up * fallSpeed) * Time.deltaTime);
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
        else UpdateWander(here);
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
        var w = commuteManager != null ? commuteManager.GetComponentInChildren<ProceduralWalk>() : null;
        while (commuteManager != null && !managerMet)
        {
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
        if (wanderStage >= 3) ManagerArrived(cam);   // 내 앞까지 걸어왔다 (StoreWorld.CommuteWander.cs)
        LookAtPoint(cam, commuteManager.position + Vector3.up * MeetLookY);   // 얼굴과 손(노트)이 아래 말 칸 위로 함께 보이게 허리께를 본다
        commuteRoutines.Add(StartCoroutine(FaceSlow(commuteManager, Flat(cam.position))));
        var w = commuteManager.GetComponentInChildren<ProceduralWalk>();
        if (w != null) w.lookAt = cam.position;
        CommuteMeetLine = 0;
        if (w != null && w.HasHands && !ManagerCame) commuteRoutines.Add(StartCoroutine(RaiseHand(w)));   // 내 앞까지 온 날은 손을 들지 않는다
    }

    public int CommuteMeetLine;   // 점장의 몇 번째 말이 떠 있나 (GameController.CommuteEnter 가 넘길 때마다 올린다)

    // 첫 말 "(문 앞에 서 있던 중년 남자가 손을 든다)" 에 맞춰 노트를 쥐지 않은 왼손을 얼굴 옆으로 든다 (PLAN_POLISH 4-6).
    // 처음 1.6초는 살짝 흔들고, 그 말이 떠 있는 동안(길어도 8초)은 든 채로 있다가 다음 말로 넘어가면 내린다.
    IEnumerator RaiseHand(ProceduralWalk w)
    {
        var m = commuteManager;
        float tall = w.height > 0.5f ? w.height : 1.7f;
        for (float s = 0f; s < 8f && m != null && commuteStage == CommuteStage.Meet && CommuteMeetLine == 0; s += Time.deltaTime)
        {
            float wave = Mathf.Sin(s * 9f) * 0.035f * Mathf.Clamp01(s / 0.3f) * (1f - Mathf.Clamp01((s - 1.3f) / 0.3f));   // 손을 살짝 흔든다
            float rest = Mathf.Clamp01((s - 1.6f) / 0.6f) * 0.06f;                                                           // 흔든 뒤에는 조금 내려 든 채로
            // 손바닥이 머리 위·바깥에 오게 (관자놀이 높이면 머리를 긁는 것처럼 보였다)
            w.Reach(true, m.position + Vector3.up * (tall * 1.07f - rest) - m.right * (0.33f + wave) + m.forward * 0.13f, 0.11f);
            yield return null;
        }
        if (m != null) FreeHand(w, true, 0.25f);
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
        if (m.position.z > OutsideLayout.SidewalkFar - 0.4f) yield return BackToSidewalk(m);   // 내 앞까지 길을 건너왔었다
        if (m == null) yield break;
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
        AddVehicle(bus, BusL / 2f, BusW / 2f);   // 뚫고 지나가지 못한다 (StoreWorld.Bodies.cs)
        float honkAt = 0f;
        var src = Mix.Route(bus.gameObject.AddComponent<AudioSource>(), Mix.Kind.Amb);
        src.clip = BusEngine();
        src.loop = true;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 4f;
        src.maxDistance = 70f;
        src.volume = 0.75f;
        src.Play();
        yield return new WaitForSeconds(0.7f);
        PlayAt(BusDoor(), bus.position + new Vector3(1.5f, 1.2f, 1.2f), 0.7f);
        yield return new WaitForSeconds(1.1f);
        float v = 0f;
        while (bus != null && bus.position.x > -48f)
        {
            float room = RoadAhead(bus.position, -1f, BusL / 2f, BusW / 2f);   // 앞을 막아서면 선다
            v = Mathf.Min(BrakeFor(room, v, 9.5f), v + 1.7f * Time.deltaTime);
            if (room < 12f && Time.time > honkAt) { honkAt = Time.time + 5f; ScareSound(bus.position + new Vector3(-5f, 1f, 0f), HornClip(), 0.9f, 5f, 60f, false, false).pitch = 0.78f; }
            bus.position += Vector3.left * Mathf.Min(v * Time.deltaTime, Mathf.Max(0f, room - 0.35f));
            src.pitch = 0.8f + v * 0.045f;
            foreach (Transform wheel in bus)   // 굴러가는 쪽으로 (윗부분이 앞으로)
                if (wheel.name == "Bus_Wheel") wheel.Rotate(Vector3.forward, v / BusWheelR * Mathf.Rad2Deg * Time.deltaTime, Space.World);
            yield return null;
        }
        if (bus != null) Destroy(bus.gameObject);
    }

    // 버스 창: 불 켜진 실내 (천장 등, 의자 등받이, 손잡이 봉). 한 칸이 그림 한 장이고 panes 칸을 잇는다.
    static Texture2D busWindowTex;
    Material BusWindowMaterial(float panes)
    {
        if (busWindowTex == null)
        {
            const int w = 256, h = 128;
            busWindowTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, name = "Commute_BusWindow" };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // 2x2 로 나눠 찍어 평균 (의자 윤곽이 계단지지 않게)
                    var sum = Color.black;
                    for (int sy = 0; sy < 2; sy++)
                        for (int sx = 0; sx < 2; sx++)
                            sum += BusWindowPixel((x + 0.25f + 0.5f * sx) / w, (y + 0.25f + 0.5f * sy) / h);
                    px[y * w + x] = sum * 0.25f;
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
        m.SetFloat("_Smoothness", 0.9f);   // 유리: 가로등이 비친다
        return m;
    }

    // 버스 창 안쪽 한 점: 맞은편 벽과 창(밖은 깜깜), 천장 등, 노란 손잡이 봉, 짙은 남색 천 의자 등받이 둘(위에 은색 손잡이).
    // 한국 시내버스 창: 위 1/3 은 옆으로 여는 미닫이 창 (가로 틀, 가운데 세로 틀), 둘레는 검은 고무
    static Color BusWindowPixel(float u, float v)
    {
        float g = Mathf.Lerp(0.1f, 0.27f, v);                                      // 맞은편 벽: 위로 갈수록 밝다
        var c = new Color(g, g * 0.95f, g * 0.82f);
        if (v > 0.5f && v < 0.8f && Mathf.Repeat(u * 2f, 1f) > 0.12f) c = new Color(0.035f, 0.04f, 0.05f);   // 맞은편 창 (밖은 밤)
        if (v > 0.86f) c = new Color(0.4f, 0.39f, 0.35f);                          // 천장
        if (v > 0.9f && v < 0.95f) c = new Color(1f, 0.97f, 0.9f);                  // 천장 등
        if (Mathf.Abs(v - 0.8f) < 0.014f) c = new Color(0.46f, 0.46f, 0.44f);       // 가로 손잡이 봉
        if (Mathf.Abs(u - 0.5f) < 0.011f && v < 0.86f) c = new Color(0.62f, 0.47f, 0.1f);   // 세로 봉 (노랗게 칠한)
        foreach (float s0 in new[] { 0.08f, 0.55f })                                 // 의자 등받이 둘
        {
            float su = (u - s0) / 0.36f;
            if (su < 0f || su > 1f) continue;
            float a = Mathf.Abs(su * 2f - 1f);
            float top = 0.43f - 0.06f * a * a * a * a;
            if (v < top)
            {
                float k = Mathf.Clamp01((v - (top - 0.12f)) / 0.12f);               // 위쪽 둥근 어깨만 조금 밝게
                float side = 1f - 0.35f * a * a;
                c = new Color(0.05f, 0.075f, 0.12f) * side + new Color(0.06f, 0.07f, 0.08f) * k * side;
            }
            else if (v < top + 0.035f && a < 0.45f && v > top + 0.018f) c = new Color(0.36f, 0.37f, 0.38f);   // 등받이 위 손잡이
        }
        float edge = Mathf.Min(Mathf.Min(u, 1f - u) * 6f, 1f) * Mathf.Min(Mathf.Min(v, 1f - v) * 8f, 1f);
        c *= Mathf.Lerp(0.55f, 1f, edge);                                            // 칸 가장자리는 조금 어둡다
        if (Mathf.Abs(v - 0.69f) < 0.02f) c = new Color(0.025f, 0.025f, 0.025f);
        if (v > 0.69f && Mathf.Abs(u - 0.5f) < 0.011f) c = new Color(0.025f, 0.025f, 0.025f);
        if (u < 0.016f || u > 0.984f || v < 0.028f || v > 0.972f) c = new Color(0.02f, 0.02f, 0.02f);
        c.a = 1f;
        return c;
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
        t.SetPositionAndRotation(new Vector3(13.5f, 0, 11.55f), Quaternion.Euler(0, -90f, 0));   // 골목 어귀의 상자·봉투(z 12.2 ~) 안쪽으로
        yield return Walk(t, new Vector3(7.5f, 0, 11.75f), 1.15f, false, new Vector3(3.6f, 0, 12.3f));
        if (t != null) yield return Walk(t, new Vector3(3.6f, 0, 12.3f), 1.15f, false, new Vector3(-12.5f, 0, 12.5f));
        if (t != null) yield return Walk(t, new Vector3(-12.5f, 0, 12.5f), 1.15f, false);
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
            // 0번(편의점 앞 전봇대)은 전 야간 알바 한동욱(missing_4, 1일차 전날 밤 실종, 3일차 브리핑 '내 것과 같은 조끼'). 4번 자리와 바꾼다 (12-19)
            int k = i % RunRules.MissingPosters;
            if (k == 0) k = 4; else if (k == 4) k = 0;
            // 1일차 출근길(10월 26일 밤)엔 그가 사라진 지 하루도 안 됐다: 0번 자리엔 김유나(missing_3, 편의점 앞 횡단보도)가 붙어 있고,
            // 한동욱 전단은 그 뒤에 붙는다 (2일차 정산 '전단이 하나 늘었다', 3일차 브리핑 '새 실종 전단', 12-20)
            if (i == 0 && d.day < 2) k = 3;
            string name = d.posterSenior && i < 2 ? "missing_senior" : "missing_" + k;
            if ((i == 2 || i == 6) && d.day > RunRules.PoliceDay && !string.IsNullOrEmpty(YoonPoster)) name = YoonPoster;   // 7일차: 윤 간호사 (StoreWorld.Police.cs)
            var mat = PosterMaterial(name);
            if (mat == null) continue;
            var nrm = OutsideLayout.PosterNormals[i];
            bool pole = Mathf.Abs(OutsideLayout.PosterSpots[i].z - 13.25f) < 0.2f;   // 가로등 기둥에 붙인 것은 좁다
            var q = FlatQuad("Commute_Poster", transform, mat);
            q.transform.SetPositionAndRotation(OutsideLayout.PosterSpots[i] + nrm * 0.004f,
                Quaternion.LookRotation(-nrm) * Quaternion.Euler(0, 0, (float)(rng.NextDouble() * 2 - 1) * 4f));
            q.transform.localScale = pole ? new Vector3(0.2f, 0.283f, 1f) : new Vector3(0.297f, 0.42f, 1f);
            commuteObjects.Add(q);
        }
    }

    Material PosterMaterial(string name)
    {
        Material m;
        string path = Lang.Res("Posters/" + name);   // 영어면 <이름>_en 전단 (PLAN_RELEASE 4-4)
        if (posterMats.TryGetValue(path, out m) && m != null) return m;
        var tex = Resources.Load<Texture2D>(path);
        if (tex == null) return null;
        m = new Material(LitBase());
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        m.mainTexture = tex;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.9f));
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.12f);
        posterMats[path] = m;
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
    // 12-10 사용자: "창문에 보이는 실루엣이 현실감 없다" — 코드로 그린 머리·어깨 모양(검은 스티커)이었다. 얇은 커튼 뒤에 선 사람을
    // 찍은 실사 그림(Resources/Anomaly/window_watcher, Tools/story/anomaly_art.py)을 창 크기 그대로 덮는다. 그림이 없으면 예전 모양.
    static Texture2D artWatcher;
    const float WatcherGlow = 0.9f;
    static readonly Color WatcherBase = new Color(0.55f, 0.55f, 0.55f);

    void PlaceWatcher()
    {
        int i = OutsideLayout.LitWindows[0];
        var at = OutsideLayout.Windows[i];
        var n = OutsideLayout.WindowNormals[i];
        if (artWatcher == null) artWatcher = Resources.Load<Texture2D>("Anomaly/window_watcher");
        if (artWatcher != null)
        {
            artWatcher.wrapMode = TextureWrapMode.Clamp;
            var size = new Vector2(1.5f, 1.2f);
            var c = at;
            float front = 0.033f;
            var pane = outsideRoot != null ? outsideRoot.Find("Window_" + i) : null;
            if (pane != null)
            {
                var b = BoundsOf(pane);
                var right = Vector3.Cross(Vector3.up, n);
                size = new Vector2((Mathf.Abs(right.x) > 0.5f ? b.size.x : b.size.z) * 0.98f, b.size.y * 0.98f);
                c = b.center;
                front = Mathf.Abs(n.x) * b.extents.x + Mathf.Abs(n.z) * b.extents.z + 0.006f;
            }
            var m = ArtLit(artWatcher, WatcherGlow);
            m.SetColor("_BaseColor", WatcherBase);
            m.color = WatcherBase;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.5f);   // 불 켜진 창(Window_Lit)과 같게
            var card = Card(transform, c + n * front, Quaternion.LookRotation(-n), size, m);
            card.name = "Commute_Watcher";
            commuteObjects.Add(card);
            return;
        }
        var mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = Silhouette() };
        mat.color = new Color(0.02f, 0.015f, 0.01f, 0.96f);
        var q = FlatQuad("Commute_Watcher", transform, mat);
        q.transform.SetPositionAndRotation(at + n * 0.036f + Vector3.down * 0.06f, Quaternion.LookRotation(-n));
        q.transform.localScale = new Vector3(0.95f, 1.08f, 1f);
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
            body.position = new Vector3(next.x, GroundAt(next), next.z);   // 도로는 인도보다 낮다
            followerMovedAt = Time.time;
        }
        var face = Flat(cam.position) - Flat(body.position);
        if (face.sqrMagnitude > 0.01f) body.rotation = Quaternion.LookRotation(face);
    }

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
}
