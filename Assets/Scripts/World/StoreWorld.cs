using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static SynthClips;

// 3D 매장 연출: 손님 입장/퇴장, 조명, 그림자, 소리(차임·발소리), CCTV(점원 포함), 벽시계.
// 손님 모델: Resources/Characters/{이벤트 ID 또는 NPC ID}.prefab 이 있으면 그 모델을 쓰고, 없으면 기본 도형으로 만든다.
//   점원(CCTV 속 나)은 Characters/clerk (프리팹이 없으면 clerk.bytes 3D 모델). Animator 에 float 파라미터 Speed(m/s, 0 = 서 있기)가 있으면 걸을 때 넣어 준다.
//   얼굴 단서(점·흉터·안경)와 신분증 사진은 모델에도 코드로 붙이고 찍는다 (StoreWorld.Faces.cs).
// 발소리 종류는 appearance.steps: plain(운동화) / shoes(뚜벅뚜벅) / heels(또각또각) / boots(저벅저벅) / slippers(질질).
// 소리: Resources/Sounds/{이름} 오디오 파일이 있으면 그것을, 없으면 합성음을 쓴다.
//   chime(입장 차임) / ring(전화벨) / alarm(정전 경보) / step_{발소리 종류}_1, step_{발소리 종류}_2 (보폭마다 번갈아)
// 판별 로직은 GameController 에 있고, 여기는 보이는 것만 담당한다.
// 이벤트 JSON 의 appearance.fx 로 연출을 켠다:
//   no_shadow      그림자를 드리우지 않음 (제1조)
//   no_door_chime  입장할 때 차임이 울리지 않음
//   no_cctv        CCTV 에 비치지 않음
//   no_footprints  걸어 들어와도 바닥에 발자국이 찍히지 않음 (제8조)
//   reversed_footprints  들어올 때 발자국이 나가는 사람처럼 거꾸로 찍힘 (위장 단골만, 제5조)
//   no_footsteps   걸어도 발소리가 나지 않음 (제8조)
//   clock_stop     손님이 있는 동안 벽시계 초침이 12에서 멈춤 (제8조)
//   light_sway     형광등이 흔들려 그림자가 흔들림
//   phone_ring     계산대 전화가 울림
// 발자국: 들어올 때는 모든 손님이 찍는다 (no_footprints 괴물만 예외 — 그 괴물의 단서).
//         나갈 때는 사람 손님만 찍는다 (선택한 뒤라 판별 단서가 아니다). 다음 손님이 오면 지운다.
public partial class StoreWorld : MonoBehaviour
{
    const int HiddenFromCctvLayer = 31;
    const int OnlyCctvLayer = 30;   // 점원(플레이어): CCTV 에만 비치고 내 시점에는 안 보인다

    [Header("위치")]
    public Transform doorOutside;
    public Transform counterSpot;
    public Transform windowSpot;
    public Transform itemsAnchor;

    [Header("조명")]
    public Light counterLight;
    public Light[] lights;
    public Renderer[] lightTubes;
    public Renderer[] otherTubes;   // 워크인 형광등 막대 (꺼진 형광등 이상현상은 고르지 않는다)

    [Header("오브젝트")]
    public Renderer windowGlass;
    public Transform phone;
    public Camera cctvCamera;
    public Renderer cctvMonitor;

    [Header("재질")]
    public Material customerMaterial;
    public Material skinMaterial;
    public Material itemMaterial;
    public Material footprintMaterial;

    public bool CustomerArrived { get; private set; }

    GameObject customer;
    readonly List<GameObject> spawned = new List<GameObject>();
    readonly List<GameObject> dayObjects = new List<GameObject>();
    readonly List<GameObject> leavers = new List<GameObject>();   // 계산을 마치고 매장 밖 길로 걸어 나가는 손님
    readonly HashSet<Transform> runners = new HashSet<Transform>();   // 뛰어 들어오는 손님
    readonly Dictionary<Transform, float> paces = new Dictionary<Transform, float>();   // 손님마다 걷는 속도 (m/s)
    readonly Dictionary<Transform, Vector3> walkOffsets = new Dictionary<Transform, Vector3>();   // 다른 손님을 피해 길에서 비켜선 만큼 (구간이 바뀌어도 이어진다)
    readonly Dictionary<Transform, float> walkPace = new Dictionary<Transform, float>();      // 지금 걷는 속도 (구간이 바뀌어도 이어진다)
    readonly Dictionary<Transform, Vector3> walkVel = new Dictionary<Transform, Vector3>();  // 걷는 중인 손님의 속도 (m/s). 서 있으면 없다
    struct Strike { public int count; public Vector3 at; public bool left; public float height; }
    readonly Dictionary<Transform, Strike> strikes = new Dictionary<Transform, Strike>();   // 손님마다 마지막으로 바닥에 닿은 발
    static readonly Dictionary<string, Material> footMats = new Dictionary<string, Material>();
    static Mesh footLeft, footRight;
    readonly HashSet<Transform> footSynced = new HashSet<Transform>();      // 발소리를 걷는 모습에 맞추는 손님
    readonly Dictionary<Transform, int> lastWalkEnd = new Dictionary<Transform, int>();
    readonly List<GameObject> footprints = new List<GameObject>();
    float[] baseIntensity;
    Quaternion counterLightRot;
    float counterDim = 1f;   // 계산대 등만 따로 낮추는 배율: 깜빡임(SetLights)이 매 프레임 세기를 다시 써도 유지된다
    bool flicker, sway, phoneRinging, blackout;
    bool flickerDark; float flickerNext;   // 깜빡임의 지금 상태와 다음에 바뀔 때 (Update)
    AudioSource audioSource;
    AudioClip chime, ring, alarm, beep, fridgeDoor;
    readonly Dictionary<string, AudioClip[]> stepClips = new Dictionary<string, AudioClip[]>();
    readonly Dictionary<Transform, string> walkerSteps = new Dictionary<Transform, string>(); // "none" = 발소리 없음
    readonly HashSet<Transform> modelWalkers = new HashSet<Transform>();   // 실제 모델(애니메이션)로 만든 손님
    static readonly Dictionary<string, GameObject> prefabCache = new Dictionary<string, GameObject>();
    const string CharacterDir = "Characters/";
    Transform clerk;
    float nextRing;

    // 벽시계 (출입문 위). 장면을 다시 만들지 않아도 되게 Awake 에서 만든다.
    Transform hourHand, minuteHand, secondHand;
    float clockMinutes;      // SetClock 으로 받은 게임 시각 (자정부터 분)
    float clockSince;        // 그 시각을 받은 실제 시간
    bool clockStopped;
    Material windowMat;      // 정면 유리 두 장(왼쪽·오른쪽)이 함께 쓰는 재질 (실행 중에 만든 사본)
    Color windowNight;
    float dawnAt = -1f;      // 날이 밝기 시작한 때 (Morning). 유리가 몇 초에 걸쳐 새벽빛으로 옅어진다
    static readonly Color WindowDawn = new Color(0.28f, 0.34f, 0.44f, 0.26f);   // 푸르스름한 새벽: 옅게 (가운데 문은 유리가 없어 진하면 그 자리만 검게 뚫려 보인다)

    void Awake()
    {
        // 그림자가 판별 단서이므로 품질 설정과 관계없이 켠다.
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowDistance = Mathf.Max(QualitySettings.shadowDistance, 20f);

        baseIntensity = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++) baseIntensity[i] = lights[i].intensity;
        counterLightRot = counterLight.transform.localRotation;
        CacheBakedLight();

        audioSource = Mix.Route(gameObject.AddComponent<AudioSource>(), Mix.Kind.Sfx);
        var listener = FindAnyObjectByType<AudioListener>();   // 마지막 소리가 찢어지지 않게 (Core/MasterLimiter.cs)
        if (listener != null && listener.GetComponent<MasterLimiter>() == null) listener.gameObject.AddComponent<MasterLimiter>();
        chime = Sound("chime") ?? Tone("chime", new[] { 880f, 660f }, 0.35f, false);
        ring = Sound("ring") ?? Tone("ring", new[] { 440f, 480f, 440f, 480f }, 0.12f, false);
        alarm = Sound("alarm") ?? Tone("alarm", new[] { 950f, 700f, 950f, 700f, 950f, 700f }, 0.15f, true);
        LoadSteps();
        beep = Sound("beep");
        fridgeDoor = Sound("fridge_door");
        // 매장에 늘 깔리는 소리: 냉장고 모터, 형광등, 환풍기
        Hum("fridge_hum", new Vector3(StoreLayout.FridgeFrontX, 0.4f, StoreLayout.FridgeCenter.z), 0.55f, 9f);
        Hum("neon_buzz", new Vector3(0, 2.8f, 4.5f), 0.10f, 7f);
        Hum("vent", new Vector3(-2f, 2.8f, -1.5f), 0.16f, 10f);
        BuildClock();
        SetupFridgeDoors();   // StoreWorld.Shopping.cs
        SetupPhone();         // StoreWorld.Phone.cs
        SetupPosScreen();     // StoreWorld.Pos.cs
        SetupWalkable();   // 순찰 (StoreWorld.Patrol.cs)
        SetupOutside();    // 바깥 순찰 (StoreWorld.Outside.cs)
        SetupMusic();      // 밤의 배경 소리 (StoreWorld.Music.cs)
        NewsEnglish();     // 영어면 잡지대 신문 표지 둘을 영어판으로 (StoreWorld.Props.cs)

        if (windowGlass != null)
        {
            // 왼쪽 유리의 사본만 바꾸면 아침에 그 한 장만 불투명한 하늘색 판이 됐다: 같은 재질을 쓰는 유리를 모두 한 사본으로 묶는다
            var shared = windowGlass.sharedMaterial;
            windowMat = new Material(shared);
            windowNight = windowMat.color;
            var root = windowGlass.transform.parent != null ? windowGlass.transform.parent : windowGlass.transform;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial == shared) r.sharedMaterial = windowMat;
        }

        if (cctvCamera != null && cctvMonitor != null)
        {
            // 들어오는 손님 발자국까지 보이게. 12-08: 512x384 → 768x576·MSAA 2 (계산대에서 C 로 당겨 볼 때 뭉개지지 않게),
            // 화면 판은 조금 더 밝게 (밤 매장·화면 질감 B 아래에서 어둡게 가라앉았다)
            var rt = new RenderTexture(768, 576, 24) { antiAliasing = 2, filterMode = FilterMode.Bilinear, anisoLevel = 2 };
            cctvCamera.targetTexture = rt;
            cctvCamera.cullingMask = ~(1 << HiddenFromCctvLayer);
            var screenMat = cctvMonitor.material;
            screenMat.mainTexture = rt;
            if (screenMat.HasProperty("_BaseColor")) screenMat.SetColor("_BaseColor", new Color(1.3f, 1.3f, 1.3f, 1f));
            BuildClerk();
        }
    }

    // ------------------------------------------------------------ 하루

    public void ResetDay()
    {
        EndEndingScene();   // 엔딩 장면: 카메라·점원·전화기 (StoreWorld.Endings.cs)
        EndCommute();
        HideSenior();   // 전 타임 알바 (StoreWorld.Senior.cs)
        if (patrolling) EndPatrol();
        StopAllCoroutines();
        ClearQueue();
        ClearCustomer();
        ClearLeavers();
        ClearPacking();        // 담다 만 봉투 (StoreWorld.Bag.cs)
        packingNow = false;
        CounterHandsReset();
        foreach (var o in dayObjects) Destroy(o);
        dayObjects.Clear();
        ClearFootprints();
        walkerSteps.Clear();
        paces.Clear();
        runners.Clear();
        walkOffsets.Clear();
        walkPace.Clear();
        lastWalkEnd.Clear();
        footSynced.Clear();
        strikes.Clear();
        modelWalkers.Clear();
        if (clerk != null) modelWalkers.Add(clerk);   // CCTV 속 점원은 날이 바뀌어도 남는다
        ClearDelivery(true);   // 입고 상자·수레 (StoreWorld.Delivery.cs)
        ClearWatchers();       // 창밖에 선 사람 (StoreWorld.Watchers.cs)
        ResetRiskSigns();      // 유리의 김·화면·심장 소리 (StoreWorld.RiskSigns.cs)
        ResetShopping();
        clockStopped = false;
        flicker = sway = blackout = false;
        foreach (var h in hums) if (h != null && !h.isPlaying) h.Play();
        RingPhone(false);
        SetLights(1f);
        dawnAt = -1f;
        if (windowMat != null) windowMat.color = windowNight;
        RenderSettings.ambientLight = new Color(0.12f, 0.12f, 0.14f);
    }

    public void Morning()
    {
        ClearWatchers();   // 날이 밝으면 창밖의 것들도 없다
        ClearQueue();
        ClearCustomer();
        ClearLeavers();
        flicker = sway = false;
        RingPhone(false);
        dawnAt = Time.time;   // 유리 두 장이 함께 천천히 (Update)
        RenderSettings.ambientLight = new Color(0.3f, 0.3f, 0.32f);
        SetMood("morning_birds");
    }

    public void Blackout()
    {
        blackout = true;
        ClearWatchers();
        ResetRiskSigns();
        foreach (var h in hums) if (h != null) h.Stop();   // 정전: 모터 소리까지 끊긴다
        StopMusic();
        StopAllCoroutines();
        flicker = false;
        SetLights(0f);
        PlayOnce(alarm);
        StartCoroutine(BadEndScene());   // StoreWorld.Aftermath.cs
    }

    // ------------------------------------------------------------ 이벤트

    public void BeginEvent(EventData e)
    {
        StowDelivery();                 // 서명한 입고 상자는 계산대 뒤 바닥으로 (StoreWorld.Delivery.cs)
        if (PromoteQueued(e)) return;   // 줄 서 있던 손님이 계산대로 온다 (StoreWorld.Queue.cs)
        ClearQueue();
        ClearCustomer();
        ClearFootprints(); // 이전 손님의 발자국은 남기지 않는다
        CustomerArrived = false;
        flicker = false;
        sway = HasFx(e, "light_sway");

        bool isCustomer = e.truth == "human" || e.truth == "mimic";
        if (!isCustomer)
        {
            Remove(ref lurker);
            if (HasFx(e, "phone_ring")) RingPhone(true);
            CustomerArrived = true;
            return;
        }

        customer = BuildCustomer(e);
        if (RunRules.IsDelivery(e)) AttachHandTruck(e, customer);   // 물류 기사: 상자를 실은 손수레 (StoreWorld.Delivery.cs)
        paces[customer.transform] = PaceOf(e);
        habits[customer.transform] = HabitOf(e);   // 손버릇 (StoreWorld.Shopping.cs)
        if (RunsIn(e)) runners.Add(customer.transform);
        walkerSteps[customer.transform] = HasFx(e, "no_footsteps") ? "none"
            : StepRole(e);
        if (HasFx(e, "clock_stop")) { SetClock(null); clockStopped = true; } // 지금 시각에서 멈춘다
        StartCoroutine(Enter(e, customer, false));
        BeginLurk();   // 어제 계산해 준 괴물이 있으면 (StoreWorld.Aftermath.cs)
    }

    public void Resolve(EventData e, string choice)
    {
        if (clockStopped) { clockStopped = false; clockSince = Time.time; } // 멈춘 시각에서 다시 간다
        TickStayers();   // 머무는 손님은 다음 손님 몇 명 뒤에 간다 (StoreWorld.Stay.cs)
        RingPhone(false);
        sway = false;
        flicker = false;
        if (!blackout) SetLights(1f);
        bool bag = BagWanted;   // 봉투를 산 손님은 담아서 들고 간다 (StoreWorld.Bag.cs)
        BagWanted = false;
        if (RunRules.IsDelivery(e) && customer != null) { ResolveDelivery(e, choice); return; }   // 물류 입고 (StoreWorld.Delivery.cs)
        if (RunRules.IsPolice(e) && customer != null) { ResolvePolice(); return; }               // 5일차 경찰: 실종 전단을 붙이고 간다 (StoreWorld.Police.cs)
        if (choice == "sell" && beep != null) audioSource.PlayOneShot(beep, 0.35f);   // 바코드
        if (customer == null) { ClearItems(); return; }
        bool takes = choice == "sell" && onCounter.Count > 0;   // 산 물건을 챙겨 나간다. 거절하면 계산대에 두고 간다 (다음 손님 때 치운다).
        if (takes && bag) { bagFor.Add(customer.transform); packSince = Time.time; }
        var body = customer.GetComponentInChildren<ProceduralWalk>();
        if (body != null) { body.lookAt = null; body.lookTarget = null; }

        bool mimic = e.truth == "mimic";
        var prints = mimic ? null : StartCoroutine(LeaveFootprints(customer.transform, false));
        if (choice == "alarm")
        {
            PlayOnce(alarm);
            if (mimic) Run(AlarmReveal());   // 정체를 드러내고 사라진다 (StoreWorld.AlarmReveal.cs, 12-10)
            else StartCoroutine(Leave(Mathf.Max(3.3f, Pace(customer.transform) * 1.9f), prints, false));   // 비상벨에 놀라 뛰어 나간다
        }
        else if (choice == "refuse" && mimic)
        {
            StartCoroutine(LeaveAndWatch());
        }
        else if (choice == "sell" && mimic)
        {
            StartCoroutine(LeaveLookingBack(Pace(customer.transform) * 0.9f, takes));   // 나가다 돌아본다 (StoreWorld.Aftermath.cs)
        }
        else
        {
            if (choice == "sell" && TryStay(e, takes, prints)) return;   // 컵라면을 먹고 가는 손님, 파라솔 탁자의 취객 (StoreWorld.Stay.cs)
            StartCoroutine(Leave(Pace(customer.transform) * Random.Range(0.95f, 1.05f), prints, takes));
        }
    }

    // CCTV 모니터 화면 가운데 (계산대에서 C 로 당겨 볼 때 그쪽을 본다)
    public bool CctvScreenCenter(out Vector3 c)
    {
        c = cctvMonitor != null ? cctvMonitor.bounds.center : Vector3.zero;
        return cctvMonitor != null && cctvCamera != null;
    }

    public void SetFlicker(bool on) { flicker = on; if (!on && !blackout) SetLights(1f); }

    // 3D 로 직접 보이거나 들리는 단서는 관찰 패널에 글로 쓰지 않는다.
    // cctv_feed: 계산대 CCTV 모니터 화면 (no_cctv 손님은 거기 비치지 않는다)
    // footprints: 바닥의 발자국 (no_footprints 손님은 찍히지 않는다)
    public bool Renders(string clueTarget)
    {
        return clueTarget == "floor_shadow" || clueTarget == "door_chime"
            || clueTarget == "footprints" || clueTarget == "footsteps"
            || (clueTarget == "clock" && secondHand != null)
            || (clueTarget == "cctv_feed" && cctvCamera != null && cctvMonitor != null)
            || ((clueTarget == "delivery_boxes" || clueTarget == "box_knock") && storeRoot != null);   // 계산대 위 상자를 직접 센다
    }

    // ------------------------------------------------------------ 손님

    GameObject BuildCustomer(EventData e)
    {
        var root = new GameObject("Customer_" + e.id);
        root.transform.position = doorOutside.position;

        // 실제 모델이 있으면 그것을 쓴다. 이벤트 ID 전용 모델이 먼저, 없으면 NPC 모델, 그다음 신분증 사진으로 만든 3D 모델(얼굴 ID).
        // 위장 단골은 진짜와 같은 NPC 모델을 쓰므로 똑같이 보인다 (위장 이벤트 ID 로 따로 만들지 말 것).
        var prefab = ModelFor(e);
        if (prefab != null)
        {
            var model = AttachModel(root.transform, prefab);
            Gait(e, model.GetComponentInChildren<ProceduralWalk>(), root.transform);
            AddModelFace(model.transform, ModelBounds(model), e.appearance != null ? e.appearance.marks : null, IdCards.Glasses(e));   // StoreWorld.Faces.cs
            Dress(e, model);   // 얼룩·피·분장·젖은 머리·흰 천 (StoreWorld.Dress.cs)
        }
        else
        {
            // 같은 NPC 는 대사 변형이 달라도(위장한 단골 포함) 똑같이 보여야 한다.
            var rng = new System.Random((string.IsNullOrEmpty(e.npc) ? e.id : e.npc).GetHashCode());
            var clothes = Color.HSVToRGB((float)rng.NextDouble(), 0.35f + (float)rng.NextDouble() * 0.3f, 0.35f + (float)rng.NextDouble() * 0.35f);

            var body = Part(PrimitiveType.Capsule, root.transform, new Vector3(0, 0.82f, 0), new Vector3(0.5f, 0.62f, 0.32f), customerMaterial, clothes);
            Part(PrimitiveType.Cube, body.transform.parent, new Vector3(0, 0.4f, 0), new Vector3(0.36f, 0.8f, 0.24f), customerMaterial, clothes * 0.6f);
            var head = Part(PrimitiveType.Sphere, root.transform, new Vector3(0, 1.6f, 0), new Vector3(0.26f, 0.3f, 0.26f), skinMaterial, Color.white);
            Part(PrimitiveType.Cube, head.transform, new Vector3(-0.22f, 0.08f, 0.45f), new Vector3(0.14f, 0.06f, 0.05f), customerMaterial, Color.black);
            Part(PrimitiveType.Cube, head.transform, new Vector3(0.22f, 0.08f, 0.45f), new Vector3(0.14f, 0.06f, 0.05f), customerMaterial, Color.black);
            AddFace(head.transform, e);
        }

        bool noShadow = HasFx(e, "no_shadow");
        bool noCctv = HasFx(e, "no_cctv");
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = noShadow ? ShadowCastingMode.Off : ShadowCastingMode.On;
            if (noCctv) r.gameObject.layer = HiddenFromCctvLayer;
        }
        return root;
    }

    // 얼굴의 점·흉터·안경 (신분증 사진과 대조하는 단서). 머리는 +z 를 보고, 손님의 오른쪽이 +x 다.
    void AddFace(Transform head, EventData e)
    {
        var ap = e.appearance;
        if (ap == null) return;
        var mole = MoleColor;
        var scar = ScarColor;
        if (ap.marks != null)
            foreach (var m in ap.marks)
            {
                switch (m)
                {
                    case "mole_left_cheek": Part(PrimitiveType.Sphere, head, new Vector3(-0.3f, -0.12f, 0.4f), Vector3.one * 0.09f, customerMaterial, mole); break;
                    case "mole_right_cheek": Part(PrimitiveType.Sphere, head, new Vector3(0.3f, -0.12f, 0.4f), Vector3.one * 0.09f, customerMaterial, mole); break;
                    case "mole_left_brow": Part(PrimitiveType.Sphere, head, new Vector3(-0.2f, 0.24f, 0.43f), Vector3.one * 0.09f, customerMaterial, mole); break;
                    case "mole_right_brow": Part(PrimitiveType.Sphere, head, new Vector3(0.2f, 0.24f, 0.43f), Vector3.one * 0.09f, customerMaterial, mole); break;
                    case "mole_chin": Part(PrimitiveType.Sphere, head, new Vector3(0f, -0.42f, 0.27f), Vector3.one * 0.09f, customerMaterial, mole); break;
                    case "scar_left_brow":
                        Part(PrimitiveType.Cube, head, new Vector3(-0.22f, 0.18f, 0.46f), new Vector3(0.05f, 0.22f, 0.03f), customerMaterial, scar).transform.localRotation = Quaternion.Euler(0, 0, -30f);
                        break;
                    case "scar_right_brow":
                        Part(PrimitiveType.Cube, head, new Vector3(0.22f, 0.18f, 0.46f), new Vector3(0.05f, 0.22f, 0.03f), customerMaterial, scar).transform.localRotation = Quaternion.Euler(0, 0, 30f);
                        break;
                }
            }
        if (ap.glasses || ap.prop == "glasses")
        {
            var frame = new Color(0.08f, 0.08f, 0.09f);
            Part(PrimitiveType.Cube, head, new Vector3(-0.22f, 0.08f, 0.49f), new Vector3(0.26f, 0.17f, 0.02f), customerMaterial, frame * 1.5f);
            Part(PrimitiveType.Cube, head, new Vector3(0.22f, 0.08f, 0.49f), new Vector3(0.26f, 0.17f, 0.02f), customerMaterial, frame * 1.5f);
            Part(PrimitiveType.Cube, head, new Vector3(0f, 0.1f, 0.5f), new Vector3(0.2f, 0.03f, 0.02f), customerMaterial, frame);
        }
    }

    // ------------------------------------------------------------ 실제 사람 모델

    // 하루를 시작할 때 오늘 올 사람들의 모델을 미리 만들어 둔다 (12-12, 사용자: "다음 손님이 올 때 화면이 잠깐 멈춘다").
    // 처음 보는 얼굴은 들어오는 순간 만드느라 그 프레임이 늘어졌다 (얼굴 하나 20ms 안팎).
    // 12-17: 한꺼번에 만들면 하루 시작마다 화면이 100~180ms(첫날 28명 560ms) 멈췄다. 이제 줄을 세워 프레임마다 하나씩 만든다
    // (출근 메모 화면·출근길 첫 장면 동안, UpdatePreload). 출근을 누르면(GameController.StartWork) 남은 것을 마저 만든다.
    // 순찰 연출의 사람(FigureFaces)도 같이 세운다: 무서운 순간에 처음 만드느라 멈칫했다. 한 번 만든 모델은 회차 내내 남는다.
    readonly List<EventData> preloadQueue = new List<EventData>();
    readonly List<string> preloadFaces = new List<string>();
    int preloadBuilt;
    float preloadMs;

    public void PreloadModels(IEnumerable<EventData> list)
    {
        preloadQueue.Clear(); preloadFaces.Clear();
        preloadBuilt = 0; preloadMs = 0f;
        foreach (var e in list) if (e != null) preloadQueue.Add(e);
        preloadFaces.AddRange(FigureFaces);
    }

    // 이번 프레임에 하나 (이미 만든 것은 건너뛰어 2ms 안에서 다음 것을 본다)
    void UpdatePreload()
    {
        if (preloadQueue.Count == 0 && preloadFaces.Count == 0) return;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while ((preloadQueue.Count > 0 || preloadFaces.Count > 0) && sw.Elapsed.TotalMilliseconds < 2.0) PreloadOne();
        preloadMs += (float)sw.Elapsed.TotalMilliseconds;
        if (preloadQueue.Count == 0 && preloadFaces.Count == 0) Debug.Log("모델 미리 만듦: " + preloadBuilt + "명, " + preloadMs.ToString("F0") + "ms (프레임마다 하나씩)");
    }

    void PreloadOne()
    {
        if (preloadQueue.Count > 0)
        {
            var e = preloadQueue[0]; preloadQueue.RemoveAt(0);
            if (ModelFor(e) != null) preloadBuilt++;
        }
        else if (preloadFaces.Count > 0)
        {
            var f = preloadFaces[0]; preloadFaces.RemoveAt(0);
            if (CharacterModels.Template(f, customerMaterial) != null) preloadBuilt++;
        }
    }

    // 출근을 누를 때: 손님이 오기 전에 남은 것을 마저 (메모를 바로 넘긴 경우)
    public void FlushPreload()
    {
        if (preloadQueue.Count == 0 && preloadFaces.Count == 0) return;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int left = preloadQueue.Count + preloadFaces.Count;
        while (preloadQueue.Count > 0 || preloadFaces.Count > 0) PreloadOne();
        preloadMs += (float)sw.Elapsed.TotalMilliseconds;
        Debug.Log("모델 미리 만듦: " + preloadBuilt + "명, " + preloadMs.ToString("F0") + "ms (출근 때 남은 " + left + "개를 한꺼번에 " + sw.ElapsedMilliseconds + "ms)");
    }

    GameObject ModelFor(EventData e)
    {
        return CharacterPrefab(e.id, e.npc) ?? CharacterModels.Template(e.appearance != null ? e.appearance.face : null, customerMaterial);
    }

    static GameObject CharacterPrefab(params string[] keys)
    {
        foreach (var k in keys)
        {
            if (string.IsNullOrEmpty(k)) continue;
            GameObject p;
            if (!prefabCache.TryGetValue(k, out p))
            {
                p = Resources.Load<GameObject>(CharacterDir + k);
                prefabCache[k] = p;   // 없는 것도 기억해 매번 찾지 않는다
            }
            if (p != null) return p;
        }
        return null;
    }

    // 모델을 루트 밑에 붙여 걷게 한다.
    GameObject AttachModel(Transform root, GameObject prefab)
    {
        var model = SpawnModel(prefab, root);
        modelWalkers.Add(root);
        SetSpeed(root, 0f);
        return model;
    }

    // 모델을 parent 밑에 세운다. 발이 원점, 앞이 +z 인 모델을 기준으로 한다.
    // 단위가 잘못된 모델(cm 로 들어와 100배 등)은 키 1.7m 로 맞춘다.
    static GameObject SpawnModel(GameObject prefab, Transform parent)
    {
        var model = Instantiate(prefab, parent, false);
        model.SetActive(true);   // CharacterModels 의 본보기는 꺼 둔 채 보관한다
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;

        float height = ModelBounds(model).size.y;
        if (height > 3f || (height > 0.01f && height < 0.8f))
            model.transform.localScale *= AdultHeight / height;
        foreach (var c in model.GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (var a in model.GetComponentsInChildren<Animator>())
        {
            a.applyRootMotion = false;                          // 위치는 Walk 가 움직인다
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate; // CCTV 화면에서도 움직이게
        }
        return model;
    }

    // 모델 전체를 감싸는 상자 (렌더러가 없으면 발밑의 1.7m 상자)
    static Bounds ModelBounds(GameObject model)
    {
        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(model.transform.position + Vector3.up * AdultHeight / 2, new Vector3(0.5f, AdultHeight, 0.3f));
        var b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    // Animator 의 Speed 파라미터(m/s)를 맞춘다. 0 이면 서 있기.
    void SetSpeed(Transform t, float speed)
    {
        if (t == null || !modelWalkers.Contains(t)) return;
        SetSpeedParam(t, speed);
    }

    static void SetSpeedParam(Transform t, float speed)
    {
        foreach (var w in t.GetComponentsInChildren<ProceduralWalk>()) w.speed = speed;
        foreach (var a in t.GetComponentsInChildren<Animator>())
        {
            if (a.runtimeAnimatorController == null) continue;
            foreach (var p in a.parameters)
                if (p.name == "Speed" && p.type == AnimatorControllerParameterType.Float) a.SetFloat("Speed", speed);
        }
    }

    // 그림자를 드리우지 않는 쿼드 하나 (충돌체 없이). 자리·크기는 부르는 쪽이 정한다
    static GameObject FlatQuad(string name, Transform parent, Material mat)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Destroy(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        var r = q.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return q;
    }

    GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, Color color)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        var block = new MaterialPropertyBlock();
        block.SetColor("_Color", mat.color * color);       // 기본 렌더러
        block.SetColor("_BaseColor", mat.color * color);   // URP
        r.SetPropertyBlock(block);
        return go;
    }

    // 들어오는 길: 사람마다 머뭇거림, 걷는 속도, 둘러보는 곳이 다르다.
    // 사람과 괴물이 똑같이 고르므로 들어오는 모습은 판별 단서가 아니다.
    // 매장 밖 길(왼쪽·오른쪽 인도 끝, 길 건너편 횡단보도)에서 걸어와 문 앞에서 잠깐 멈췄다가 들어온다.
    // toQueue: 앞 손님이 계산대에 있는 동안 들어와 그 뒤(QueueSpot)에 줄을 선다 (StoreWorld.Queue.cs).
    //          걸어오는 사이에 차례가 되면(BeginEvent 가 줄 손님을 계산대 손님으로 올리면) 그대로 계산대로 온다.
    IEnumerator Enter(EventData e, GameObject c, bool toQueue)
    {
        bool hauling = RunRules.IsDelivery(e);   // 손수레를 민 물류 기사 (StoreWorld.Delivery.cs)
        var approach = ApproachRoute(hauling);
        c.transform.position = approach[0];
        if (hauling)
        {
            // 수레가 처음부터 가는 쪽 앞에 있게 (처음 돌아서며 1m 앞의 수레가 둘레를 쓸지 않게)
            var way0 = approach[1] - approach[0];
            way0.y = 0;
            if (way0.sqrMagnitude > 0.01f) c.transform.rotation = Quaternion.LookRotation(way0);
        }
        var carryIn = e.items != null && System.Array.Exists(e.items, i => i.id == "parcel") ? MakeGoods(e.items) : null;
        if (carryIn != null) BringIn(c, carryIn);   // 택배는 밖에서 들고 온다
        GiveProp(e, c);                             // 헬멧·우산·동물 상자 (StoreWorld.Props.cs)
        float pace = Pace(c.transform);
        bool runs = runners.Contains(c.transform);
        float walkOutside = runs ? Random.Range(3.1f, 3.7f) * (pace < 1.4f ? 0.9f : 1f)   // 뛰어온다
            : pace * Random.Range(1.0f, 1.08f) * (QuickShopping ? 1.25f : 1f);              // 바깥에서는 조금 더 서두른다 (1~4일차는 더, PLAN_POLISH 3-4)
        bool straight = QuickShopping && !runs && Random.value < 0.65f;                      // 1~4일차: 대개 문 옆에 멈추지 않고 곧장 돌아 들어온다
        var door = approach[approach.Count - 1];
        // 문 바로 앞이 아니라 문 옆(걸어온 쪽)에서 잠깐 멈춘다. 나가는 사람이 있으면 먼저 지나가게 기다린다.
        float side = approach[approach.Count - 2].x - door.x;
        side = Mathf.Abs(side) > 0.2f ? Mathf.Sign(side) : (Random.value < 0.5f ? -1f : 1f);
        var beside = door + new Vector3(side * 0.95f, 0, 0.45f);
        // 수레를 민 기사는 문 옆이 아니라 문 한가운데 앞에 줄을 맞춘 다음 곧장 들어온다. 옆에서 돌아 들어오면 1m 앞의 수레가
        // 바깥으로 열어 둔 문짝을 뚫고 지나갔다 (12-16 사용자: "수레 끌 때 매대를 통과", 봇 deliv -truckprobe)
        if (hauling) beside = door + new Vector3(0, 0, 1.25f);
        for (int i = 1; i < approach.Count - 1; i++)
        {
            yield return Walk(c.transform, approach[i], walkOutside, false, i < approach.Count - 2 ? approach[i + 1] : beside);
            if (Gone(c)) yield break;
        }
        yield return Walk(c.transform, beside, walkOutside, false, straight ? (Vector3?)door : null);
        if (Gone(c)) yield break;
        if (!straight || LeaverNear(door, 2.6f))
        {
            yield return FaceSlow(c.transform, counterSpot.position);
            yield return new WaitForSeconds(runs ? Random.Range(0.05f, 0.25f) : QuickShopping ? Random.Range(0.1f, 0.45f) : Random.Range(0.2f, 1.0f));   // 문 앞에서 잠깐 (뛰어온 사람은 곧장 들어온다)
        }
        for (float waited = 0; waited < 8f && LeaverNear(door, 2.6f); waited += Time.deltaTime) yield return null;
        // 손수레를 밀고 나갈 기사가 매장 안에 있으면 나갈 때까지 문 밖에서 기다린다 (문간에서 마주치면 수레가 문틀을 뚫었다, 12-16).
        // 기사는 문을 나가 왼쪽으로 돈다 (ApproachRoute leftOnly): 왼쪽에서 온 사람은 그 길에서 비켜 유리 앞에서 기다린다
        if (HaulerInside() && side < 0f)
        {
            yield return Walk(c.transform, door + new Vector3(-1.6f, 0, 0.2f), Mathf.Min(walkOutside, 1.3f), false);
            if (Gone(c)) yield break;
            yield return FaceSlow(c.transform, door);
        }
        for (float waited = 0; waited < 16f && HaulerInside(); waited += Time.deltaTime) yield return null;
        if (Gone(c)) yield break;
        yield return Walk(c.transform, door, runs ? 2.8f : walkOutside, false, door + Vector3.back * 2f);   // 문으로 돌아 들어간다
        if (Gone(c)) yield break;
        if (!HasFx(e, "no_door_chime")) PlayOnce(chime);
        float speed = Mathf.Min(2.2f, pace * Random.Range(0.93f, 1.03f) * (runs ? 1.12f : 1f));   // 뛰어온 사람은 걸음이 빠르고 숨이 차다
        var prints = HasFx(e, "no_footprints") ? null : StartCoroutine(LeaveFootprints(c.transform, HasFx(e, "reversed_footprints")));
        // 물건을 고른다 (StoreWorld.Shopping.cs). 사는 것이 없는 손님과 손 없는 기본 도형은 예전처럼 둘러보기만 한다.
        var body = c.GetComponentInChildren<ProceduralWalk>();
        var goods = body != null && body.HasHands ? carryIn ?? MakeGoods(e.items) : new List<Goods>();
        float jog = runs ? Random.Range(2.6f, 3.0f) : 0f;   // 뛰어온 손님은 문을 지나서도 첫 구간은 뛴다 (계산대에서 보인다). 그 뒤로는 걷는다.
        bool shops = goods.Exists(g => g.spot.zone != 3);
        bool delivery = RunRules.IsDelivery(e);   // 물류 기사: 둘러보지 않고 수레를 세울 자리로 (StoreWorld.Delivery.cs)
        if (shops) yield return Shop(c, goods, speed, jog);
        if (Gone(c)) yield break;
        var steps = shops ? new List<RouteStep>() : delivery ? DeliveryRoute() : RunRules.IsPolice(e) ? PoliceRoute() : EntryRoute();   // 경찰은 곧장 (StoreWorld.Police.cs)
        for (int i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            bool looks = step.pause > 0 && (!runs || Random.value < 0.4f);   // 급한 손님은 거의 둘러보지 않는다
            // 멈춰 서지 않는 곳은 모퉁이를 둥글게 돌아 지나간다
            yield return Walk(c.transform, step.point, jog > 0f ? jog : speed, false, looks ? (Vector3?)null : (i + 1 < steps.Count ? steps[i + 1].point : counterSpot.position));
            jog = jog > 0f && Random.value < 0.35f ? 2.5f : 0f;
            if (Gone(c)) break;
            if (looks)
            {
                yield return FaceSlow(c.transform, step.look);
                if (step.point.x > 3f && step.look.x > step.point.x && fridgeDoor != null)
                    Mix.At(fridgeDoor, new Vector3(StoreLayout.FridgeFrontX, 1.2f, step.point.z), 0.5f);   // 냉장고를 열어 본다
                yield return new WaitForSeconds(step.pause);
            }
        }
        if (!Gone(c) && c == queued)
        {
            // 줄 선다: 앞 손님 뒤 조금 오른쪽에서 계산대를 보고 선다. 물건은 든 채로.
            yield return Walk(c.transform, QueueSpot, speed, false);
            if (Gone(c)) yield break;
            if (c == queued)
            {
                if (prints != null) StopCoroutine(prints);
                prints = null;
                yield return FaceSlow(c.transform, counterSpot.position);
                if (Gone(c)) yield break;
                if (c == queued)
                {
                    queuedGoods = goods;
                    QueueReady = true;
                    QueueSince = Time.time;
                    yield break;
                }
                // 돌아서는 사이에 차례가 됐다: 계산대로 가며 발자국을 다시 찍는다
                prints = HasFx(e, "no_footprints") ? null : StartCoroutine(LeaveFootprints(c.transform, HasFx(e, "reversed_footprints")));
            }
            // 줄에 서기 전에 차례가 됐으면 찍던 발자국을 그대로 이어서 계산대로 온다
        }
        if (delivery && !Gone(c))
        {
            yield return FaceSlow(c.transform, c.transform.position + TruckParkLook);
            if (!Gone(c)) yield return ParkTruck(c);
        }
        if (!Gone(c)) yield return Walk(c.transform, counterSpot.position, speed, false);
        if (prints != null) StopCoroutine(prints);
        if (Gone(c)) yield break;
        yield return FaceSlow(c.transform, counterSpot.position + counterSpot.forward);
        if (Gone(c)) yield break;
        if (goods.Count > 0) yield return PutDown(c, goods);   // 손으로 내려놓아야 계산대에 물건이 놓인다
        else if (delivery) yield return UnloadBoxes(c);       // 입고 상자를 계산대에 올린다
        else if (body == null || !body.HasHands) ShowItems(e.items);
        if (Gone(c)) yield break;
        yield return SetPropDown(c);                          // 든 소품은 계산대 왼쪽 끝에 (StoreWorld.Props.cs)
        if (Gone(c)) yield break;
        var eye = Camera.main;
        if (body != null && eye != null) { body.lookAt = null; body.lookTarget = eye.transform; }   // 점원을 본다: 말하는 내내 눈을 따라온다 (손이 물건으로 갈 때만 잠깐 그쪽)
        CustomerArrived = true;
    }

    const float CornerRadius = 0.75f;   // 모퉁이를 이만큼 앞에서부터 둥글게 돈다 (구간이 짧으면 그 45%까지)
    const float SwayWidth = 0.09f;      // 걷는 줄이 자를 댄 듯 곧지 않게 좌우로 흔들리는 폭 (m)

    // 다른 손님을 피해 가며 걷는다 (Avoid). 빨리 걷는 사람은 보폭도 넓다.
    // next: 이어서 갈 곳. 주면 target 에서 멈춰 직각으로 꺾지 않고 모퉁이를 둥글게 돌아 다음 구간 위에서 끝낸다
    // (target 에서 서거나 무언가를 할 때는 주지 않는다). 사람·괴물이 같은 규칙이라 판별 단서가 아니다.
    IEnumerator Walk(Transform t, Vector3 target, float speed, bool destroyAtEnd, Vector3? next = null)
    {
        var start = t.position;
        float pace;
        if (!walkPace.TryGetValue(t, out pace)) pace = speed * 0.4f;
        Vector3 offset;
        walkOffsets.TryGetValue(t, out offset);
        start -= offset;   // 길 위의 점 (지금 비켜서 있는 만큼을 뺀다)
        float cornerFrom, cornerSlow;
        var path = WalkPath(start, target, next, out cornerFrom, out cornerSlow);
        int n = path.Count, seg = 0;
        var along = new float[n];
        for (int i = 1; i < n; i++) along[i] = along[i - 1] + Vector3.Distance(path[i - 1], path[i]);
        float dist = along[n - 1], d = 0;
        var dir = path[1] - path[0];
        dir.y = 0;
        dir = dir.sqrMagnitude > 0.000001f ? dir.normalized : t.forward;
        float stride = Mathf.Clamp(0.3f + speed * 0.15f, 0.4f, 0.8f);
        float swaySeed = Random.value * 100f;
        int stepIndex = 0;
        var aside = Vector3.zero;   // 옆으로 비켜 가는 빠르기 (m/s)
        bool hauling = truckHauler != null && truckHauler == t;   // 손수레를 민 기사 (StoreWorld.Delivery.cs)
        while (d < dist)
        {
            if (t == null) yield break;
            float want, slow;
            var right = Vector3.Cross(Vector3.up, dir);
            Avoid(t, t.position, dir, right, Vector3.Dot(offset, right), pace, out want, out slow);
            // 비켜 가는 것은 걸으면서 조금씩 비스듬히: 옆으로 가는 빠르기는 걷는 빠르기의 40% 남짓까지 (미끄러지듯 순간이동하지 않게)
            offset = Vector3.SmoothDamp(offset, right * want, ref aside, 0.45f, Mathf.Max(0.2f, pace * 0.42f));
            if (d >= cornerFrom) slow *= cornerSlow;   // 모퉁이에서는 조금 늦춘다
            // 막혀서 늦춰지면 걸음(애니메이션)도 같이 늦춘다: 제자리에서 발이 미끄러지지 않게. 속도는 부드럽게 바뀐다.
            pace = Mathf.MoveTowards(pace, speed * slow, (pace > 2.3f ? 5.5f : 3.5f) * Time.deltaTime);
            SetSpeed(t, pace);
            d = Mathf.Min(dist, d + pace * Time.deltaTime);
            // 보폭마다 신발에 맞는 발소리 (no_footsteps 손님은 소리가 없다)
            int s = (int)(d / stride);
            if (s != stepIndex)
            {
                stepIndex = s;
                if (!footSynced.Contains(t)) PlayStep(t, s % 2 == 0);   // 3D 손님은 발이 닿는 순간 소리가 난다 (Gait)
            }
            while (seg < n - 2 && along[seg + 1] < d) seg++;
            float span = along[seg + 1] - along[seg];
            var p = span > 0.00001f ? Vector3.Lerp(path[seg], path[seg + 1], (d - along[seg]) / span) : path[seg + 1];
            var step = path[seg + 1] - path[seg];
            step.y = 0;
            if (step.sqrMagnitude > 0.000001f) dir = step.normalized;
            // 비켜 가는 쪽으로 몸을 돌린다. 수레를 민 기사는 길 쪽을 본 채 옆으로만 비킨다: 몸을 틀면 1m 앞의 수레가
            // 크게 돌아 문틀·유리를 뚫었다 (12-16, 서명하자마자 들어오는 다음 손님을 비키다가)
            Turn(t, hauling ? dir : dir * Mathf.Max(0.3f, pace) + aside);
            walkVel[t] = dir * pace + aside;                 // 다른 손님이 마주 오는지 보고 미리 비키게 (Avoid)
            // 좌우 흔들림: 구간 처음과 끝에서는 0 이라 서는 자리는 그대로다
            float sway = (Mathf.PerlinNoise(swaySeed, d * 0.45f) - 0.5f) * 2f * SwayWidth * Mathf.Clamp01(Mathf.Min(d, dist - d) / 0.9f);
            p += Vector3.Cross(Vector3.up, dir) * sway + offset;
            // 비켜 가거나 흔들리다가 진열대·의자에 닿으면 그 옆으로 미끄러진다
            var off = KeepOff(p, Vector3.Cross(Vector3.up, dir), path[0], path[n - 1]);
            offset += off;
            p += off;
            float door = DoorSqueeze(p);   // 문간에서는 어깨가 문틀에 닿지 않게 가운데로
            if (hauling)
            {
                float lead = DoorSqueeze(p + t.forward * TruckHold.z);   // 앞의 수레가 먼저 문을 지난다: 수레도 가운데로
                if (Mathf.Abs(lead) > Mathf.Abs(door)) door = lead;
            }
            offset.x += door;
            p.x += door;
            // 기본 도형은 위아래로 살짝 흔들어 걷는 느낌을 낸다 (모델은 애니메이션이 한다)
            if (!modelWalkers.Contains(t)) p.y += Mathf.Abs(Mathf.Sin(d * 5f)) * 0.04f;
            t.position = p;
            yield return null;
        }
        walkVel.Remove(t);
        if (t == null) yield break;
        t.position = path[n - 1] + offset;
        walkOffsets[t] = offset;
        walkPace[t] = pace;
        StartCoroutine(StopIfIdle(t, Time.frameCount));
        if (destroyAtEnd && t.gameObject == customer) ClearCustomer();
    }

    const float BodyRadius = 0.25f;
    static readonly Collider[] bodyHits = new Collider[32];
    CapsuleCollider bodyProbe;

    // 문간을 지나는 몸은 문틀(x ±DoorSillX)에서 어깨 너비만큼 떨어진다. 두 사람이 스쳐도 ±31cm 면 서로 닿지 않는다 (PassGap 0.62)
    static float DoorSqueeze(Vector3 p)
    {
        float away = Mathf.Abs(p.z - StoreLayout.FrontZ);
        if (away > 0.45f || Mathf.Abs(p.x) > 0.9f) return 0f;
        float room = StoreLayout.DoorSillX - 0.405f + Mathf.Max(0f, away - 0.15f) * 1.5f;   // 문에 다가갈수록 좁아진다
        return Mathf.Clamp(p.x, -room, room) - p.x;
    }

    // 걷는 몸이 가구나 벽에 닿았으면 길의 옆쪽(right)으로 얼마나 밀려나야 하는지 (12-13: 비켜 가던 손님이 냉동고·의자를 뚫고 지나갔다).
    // 가는 곳이나 떠난 곳을 품고 있는 것은 빼고 본다 (파라솔 의자에 앉으러 가는 손님).
    Vector3 KeepOff(Vector3 at, Vector3 right, Vector3 from, Vector3 to)
    {
        if (storeRoot == null) return Vector3.zero;
        if (bodyProbe == null)
        {
            var go = new GameObject("Body_Probe") { layer = 2 };
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, -60f, 0f);
            bodyProbe = go.AddComponent<CapsuleCollider>();
            bodyProbe.isTrigger = true;
            bodyProbe.radius = BodyRadius;
            bodyProbe.height = 1.44f;
        }
        var mid = at + Vector3.up * 0.90f;   // 바닥 18cm 위부터 (무릎 높이 상자도 비킨다)
        int n = Physics.OverlapCapsuleNonAlloc(mid - Vector3.up * 0.50f, mid + Vector3.up * 0.50f, BodyRadius, bodyHits, ~(1 << 2), QueryTriggerInteraction.Ignore);
        float left = 0f, rightward = 0f;
        for (int i = 0; i < n; i++)
        {
            var c = bodyHits[i];
            if (c == null || c.name == "Door_Blocker" || !c.transform.IsChildOf(storeRoot)) continue;
            var b = c.bounds;
            b.Expand(new Vector3(0.1f, 10f, 0.1f));
            if (b.Contains(from) || b.Contains(to)) continue;
            Vector3 way;
            float deep;
            if (!Physics.ComputePenetration(bodyProbe, mid, Quaternion.identity, c, c.transform.position, c.transform.rotation, out way, out deep)) continue;
            float side = Vector3.Dot(way, right);
            if (Mathf.Abs(side) < 0.25f) continue;   // 길이 똑바로 들어가는 쪽: 옆으로 밀어서 될 일이 아니다
            float push = deep / Mathf.Abs(side);
            if (side > 0f) rightward = Mathf.Max(rightward, push); else left = Mathf.Max(left, push);
        }
        return right * Mathf.Clamp(rightward - left, -1.2f * Time.deltaTime, 1.2f * Time.deltaTime);
    }

    // 걷는 길: start → target 직선. next 가 있고 꺾이는 곳이면 target 앞뒤를 곡선(2차 베지어)으로 이어
    // 다음 구간 위의 점에서 끝난다. cornerFrom: 곡선에 들어서기 조금 전의 거리, cornerSlow: 거기서부터의 속도 비율.
    static List<Vector3> WalkPath(Vector3 start, Vector3 target, Vector3? next, out float cornerFrom, out float cornerSlow)
    {
        var path = new List<Vector3> { start };
        cornerFrom = float.MaxValue;
        cornerSlow = 1f;
        if (next.HasValue)
        {
            Vector3 a = target - start, b = next.Value - target;
            a.y = 0;
            b.y = 0;
            float la = a.magnitude, lb = b.magnitude;
            float angle = la > 0.3f && lb > 0.3f ? Vector3.Angle(a, b) : 0f;
            if (angle > 12f && angle < 150f)   // 거의 곧은 길과 되돌아가는 길은 그대로
            {
                float r = Mathf.Min(CornerRadius, la * 0.45f, lb * 0.45f);
                var from = Vector3.Lerp(target, start, r / la);
                var to = Vector3.Lerp(target, next.Value, r / lb);
                cornerFrom = Vector3.Distance(start, from) - 0.3f;
                cornerSlow = Mathf.Lerp(1f, 0.8f, Mathf.InverseLerp(30f, 110f, angle));
                const int Cuts = 12;
                for (int k = 0; k <= Cuts; k++)
                {
                    float u = k / (float)Cuts;
                    path.Add(Vector3.Lerp(Vector3.Lerp(from, target, u), Vector3.Lerp(target, to, u), u));
                }
                return path;
            }
        }
        path.Add(target);
        return path;
    }

    // 걸음새: 나이와 신발에 따라 보폭·굽은 등·팔 흔들기가 다르다. 위장한 괴물도 같은 규칙이라 판별 단서가 아니다.
    void Gait(EventData e, ProceduralWalk w, Transform t)
    {
        if (w == null) return;
        var ap = e.appearance;
        int age = ap != null ? ap.age : 35;
        string steps = ap != null ? ap.steps : null;
        if (age >= 70) { w.strideScale = 0.68f; w.stoop = 11f; w.armScale = 0.5f; }
        else if (age >= 55) { w.strideScale = 0.86f; w.stoop = 4f; w.armScale = 0.8f; }
        Stance(e, w, age);
        if (steps == "slippers") w.strideScale *= 0.82f;
        else if (steps == "heels") { w.strideScale *= 0.85f; w.armScale *= 0.8f; }
        else if (steps == "boots") w.strideScale *= 1.04f;
        footSynced.Add(t);
        w.FootDown += left => { PlayStep(t, left); strikes[t] = new Strike { count = (strikes.ContainsKey(t) ? strikes[t].count : 0) + 1, at = w.StrikePoint(left), left = left, height = w.height }; };
    }

    // 서 있는 버릇 (12-16 평가: 쉰 명이 넘는 손님이 모두 같은 꼿꼿한 자세). 얼굴 모델(없으면 NPC)로 정해
    // 같은 사람은 늘 같게 선다: 위장한 단골도 진짜와 같은 버릇이라 판별 단서가 되지 않는다.
    // 넷에 하나는 두 다리에 고르게, 나머지는 한 다리에 무게를 싣고 다른 발을 3~11cm 앞에. 젊은 사람은 어깨가 조금 굽기도 한다.
    static void Stance(EventData e, ProceduralWalk w, int age)
    {
        var ap = e.appearance;
        string key = ap != null && !string.IsNullOrEmpty(ap.face) ? ap.face : !string.IsNullOrEmpty(e.npc) ? e.npc : e.id;
        uint h = 2166136261u;
        foreach (char c in key ?? "") h = (h ^ c) * 16777619u;   // 실행마다 같은 값 (string.GetHashCode 를 믿지 않는다)
        float U(int i) { uint x = h ^ (uint)(i * 0x9E3779B9u); x ^= x >> 15; x *= 0x2C1B3C6Du; x ^= x >> 12; return (x & 0xFFFF) / 65535f; }
        if (U(1) > 0.25f)
        {
            w.stance = (U(2) < 0.5f ? -1f : 1f) * Mathf.Lerp(0.55f, 1f, U(3));
            w.restFoot = Mathf.Lerp(0.03f, 0.11f, U(4));
        }
        w.headTilt = Mathf.Lerp(-3.5f, 3.5f, U(5));
        if (age < 55) w.stoop += Mathf.Lerp(0f, 4.5f, U(6) * U(6));
    }

    void PlayStep(Transform t, bool left)
    {
        if (t == null) return;
        string kind;
        if (!walkerSteps.TryGetValue(t, out kind)) kind = "plain";
        if (kind == "none") return;
        bool cane = kind == "cane";
        PlayFoot(cane ? "elder" : kind, t.position, 1f);
        if (cane && left) PlayFoot("canetap", t.position + t.right * 0.25f, 0.8f);   // 지팡이는 두 걸음에 한 번
    }

    // 이어서 걷지 않으면(다음 프레임까지 새 걸음이 없으면) 멈춘다. 이어 걸을 때는 멈칫하지 않는다.
    IEnumerator StopIfIdle(Transform t, int frame)
    {
        lastWalkEnd[t] = frame;
        yield return null;
        yield return null;
        int f;
        if (t == null || !lastWalkEnd.TryGetValue(t, out f) || f != frame) yield break;
        Vector3 at = t.position;
        yield return null;
        if (t == null) yield break;
        if (Vector3.Distance(t.position, at) < 0.0005f) { SetSpeed(t, 0f); walkPace.Remove(t); walkVel.Remove(t); }
    }

    // 걷는 쪽으로 부드럽게 돈다 (한 프레임에 홱 돌지 않게)
    static void Turn(Transform t, Vector3 dir)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(dir), 300f * Time.deltaTime);
    }

    // 걸음 속도 (m/s): 손님마다 다르고 같은 사람(NPC)은 늘 같다. 빠른 사람 20%, 보통 60%, 느린 사람 20%.
    // 나이 많은 사람과 슬리퍼는 느리고 젊은 사람은 조금 빠르다. 사람과 괴물(위장 단골 포함)이 같은 규칙이라 판별 단서가 아니다.
    static float PaceOf(EventData e)
    {
        if (RunRules.IsPolice(e)) return 2.05f;   // 바쁜 걸음: 여느 손님의 빠른 축. 나이 감점 없이 (12-12 사용자: "경찰 걸음속도 좀 더 빠르게")
        var rng = new System.Random(((string.IsNullOrEmpty(e.npc) ? e.id : e.npc) + "/pace").GetHashCode());
        double roll = rng.NextDouble();
        float k = (float)rng.NextDouble();
        float pace = roll < 0.2 ? Mathf.Lerp(1.8f, 2.05f, k) : roll < 0.8 ? Mathf.Lerp(1.35f, 1.7f, k) : Mathf.Lerp(1.0f, 1.25f, k);
        var ap = e.appearance;
        if (ap != null)
        {
            if (ap.age >= 60) pace *= 0.8f;
            else if (ap.age > 0 && ap.age < 25) pace *= 1.08f;
            if (ap.steps == "slippers") pace *= 0.85f;
            else if (ap.steps == "heels") pace *= 0.95f;
        }
        return Mathf.Clamp(pace, 0.85f, 2.15f);   // 2.3 을 넘으면 뛰는 모습이 된다 (ProceduralWalk)
    }

    // 뛰어 들어오는 손님인지. 사람마다 뛸 만한 정도가 다르다: 배달 기사·학생·젊은 사람은 자주, 어르신·구두굽·슬리퍼·술 취한 사람은 뛰지 않는다.
    // 들를 때마다 새로 정하고 사람과 괴물(위장 단골 포함)이 같은 규칙이라 판별 단서가 아니다.
    static bool RunsIn(EventData e) { return Random.value < RunChance(e); }

    static float RunChance(EventData e)
    {
        if (RunRules.IsPolice(e)) return 0f;
        var ap = e.appearance;
        if (ap == null || ap.age >= 55 || ap.prop == "umbrella_cane" || ap.steps == "heels" || ap.steps == "slippers") return 0f;
        switch (e.npc)
        {
            case "drunk": case "gosi": case "driver": return 0f;   // 물류 기사는 수레를 밀고 걷는다
            case "rider": return 0.65f;
            case "student": case "highschooler": case "collegian": return 0.45f;
            case "parcel": case "park": return 0.35f;
            case "yoon": return 0.3f;
            case "choi": return 0.15f;
        }
        return ap.age < 30 ? 0.35f : 0.22f;
    }

    float Pace(Transform t)
    {
        float p;
        return t != null && paces.TryGetValue(t, out p) ? p : 1.6f;
    }

    // 지금 걷거나 서 있는 손님들 (계산대 손님, 나가는 손님, 창밖에서 지켜보는 것)
    IEnumerable<Transform> Crowd()
    {
        if (customer != null) yield return customer.transform;
        if (queued != null) yield return queued.transform;
        foreach (var o in leavers) if (o != null) yield return o.transform;
        foreach (var st in stayers) if (st.body != null) yield return st.body.transform;
        // 사람만: 실종 전단과 계산대 뒤에 쌓아 둔 납품 상자도 dayObjects 에 있다. 상자 더미를 길을 막은 사람으로 알고 비켜서, 다음 손님이 껌 진열대 속에 섰다 (12-13 봇)
        foreach (var o in dayObjects) if (o != null && o.activeInHierarchy && modelWalkers.Contains(o.transform)) yield return o.transform;
        if (PlayerBody != null) yield return PlayerBody;   // 걸어 다니는 나 (StoreWorld.Bodies.cs)
    }

    const float PassGap = 0.62f;    // 비켜 지나갈 때 두 사람 몸 가운데 사이
    const float MaxAside = 0.85f;   // 길에서 이보다 더 비키지는 않는다

    const float SeeAhead = 1.6f;    // 이만큼(초) 뒤에 마주칠 사람부터 미리 비키기 시작한다

    // 겹치지 않게: 앞에서 길을 막는 사람이 있으면 지나갈 만큼만 옆으로 비킨다. 처음에는 그 사람의 반대쪽
    // (가운데면 오른쪽 — 마주 오면 둘 다 자기 오른쪽으로 지나간다)으로 가고, 한번 비켜 가기 시작한 쪽은 바꾸지 않는다.
    // 마주 오는 사람은 만날 때까지 남은 시간으로 더 멀리서부터 본다 (옆으로 천천히 비켜도 늦지 않게).
    // 비켜서 지나갈 틈이 있으면 걸음은 그대로다 (사람은 스칠 때 속도를 줄이지 않는다). 비켜도 틈이 없을 때만
    // (좁은 데 서 있는 사람 등) 다가가며 차츰 늦춰 멈춘다. 들어오는 손님이 문에서 나가는 손님을 기다리는 것은 Enter 가 한다.
    // now 는 지금 길에서 비켜 있는 거리, want 는 비킬 거리 (둘 다 오른쪽 +), pace 는 지금 걷는 빠르기, slow 는 속도 배율.
    void Avoid(Transform self, Vector3 here, Vector3 dir, Vector3 right, float now, float pace, out float want, out float slow)
    {
        want = 0;
        slow = 1f;
        float nearest = float.MaxValue;
        foreach (var o in Crowd())
        {
            if (o == self) continue;
            var to = o.position - here;
            to.y = 0;
            float ahead = Vector3.Dot(to, dir), lateral = Vector3.Dot(to, right);
            Vector3 v;
            walkVel.TryGetValue(o, out v);
            float closing = Mathf.Max(0f, pace - Vector3.Dot(v, dir));   // 둘 사이가 줄어드는 빠르기
            float look = Mathf.Clamp(0.8f + closing * SeeAhead, 2.0f, 4.2f);
            if (ahead < -0.3f || ahead > look || Mathf.Abs(lateral) > 1.0f) continue;
            float onPath = lateral + now;   // 길에서 본 그 사람의 자리
            float gap = PassGap + (Bulky(o) || Bulky(self) ? 0.16f : 0f);   // 상자를 늘어뜨리고 지나가는 사람은 조금 더 비킨다 (상자가 스쳐 가는 사람 다리를 뚫었다)
            float side = Mathf.Abs(now) > 0.08f ? Mathf.Sign(now) : lateral > 0.15f ? -1f : 1f;
            float need = side > 0f ? Mathf.Max(0f, onPath + gap) : Mathf.Min(0f, onPath - gap);
            if (Mathf.Abs(need) > MaxAside)
            {
                // 그쪽으로는 너무 멀다: 반대쪽으로 지나간다
                side = -side;
                need = side > 0f ? Mathf.Max(0f, onPath + gap) : Mathf.Min(0f, onPath - gap);
            }
            need = Mathf.Clamp(need, -MaxAside, MaxAside);
            if (want == 0f || want * need > 0f) want = need > 0f ? Mathf.Max(want, need) : Mathf.Min(want, need);   // 같은 쪽이면 가장 많이
            else if (ahead < nearest) want = need;                                                                 // 엇갈리면 가까운 사람
            nearest = Mathf.Min(nearest, ahead);
            if (ahead <= 0f) continue;
            float room = Mathf.Abs(onPath - need);   // 이 사람만큼 비킨 뒤 둘 사이
            if (room < gap - 0.08f) slow = Mathf.Min(slow, Mathf.Clamp01((ahead - 0.5f) / 1.3f));       // 비켜도 틈이 없다: 차츰 늦춰 앞 0.5m 에서 선다
            else if (ahead < 0.6f && Mathf.Abs(lateral) < 0.35f) slow = Mathf.Min(slow, 0.65f);         // 아직 다 비키지 못했는데 코앞이면 조금만
        }
    }

    // 헬멧이나 숨구멍 상자처럼 옆으로 나오는 소품을 늘어뜨리고 걷는지. 수레를 끄는 납품 기사도
    bool Bulky(Transform t)
    {
        if (truckHauler != null && truckHauler == t) return true;
        HeldProp p;
        return props.TryGetValue(t, out p) && !p.down && p.t != null && p.clear >= 0.2f;
    }

    // 서명이 끝나 수레를 가지러 가거나 밀고 나가는 기사가 아직 문 안쪽에 있는지
    bool HaulerInside()
    {
        if (truckDriver != null && leavers.Contains(truckDriver)) return true;
        return truckHauler != null && leavers.Contains(truckHauler.gameObject) && truckHauler.position.z < StoreLayout.FrontZ + 2.4f;
    }

    // 나가는 손님이 이 근처에 있는지 (들어오는 손님이 문 옆에서 기다릴 때)
    bool LeaverNear(Vector3 p, float r)
    {
        foreach (var o in leavers)
            if (o != null && Vector3.Distance(new Vector3(o.transform.position.x, 0, o.transform.position.z), new Vector3(p.x, 0, p.z)) < r) return true;
        return false;
    }

    // 매장 밖에서 문 앞(doorOutside)까지 오는 길. 첫 점은 계산대에서 유리 너머로 보이지 않는 곳이다 (인도 양 끝 x ±9 밖, 길 건너편 어둠).
    // hauling: 손수레를 민 물류 기사. 수레(폭 52cm)가 기사 앞 1m 에 있어 걷는 줄을 고깔(z 12.98~)과 파라솔 둘레(~11.9) 사이로 좁히고,
    //          길을 건너지 않는다 (차도에 내려선 기사 앞의 수레가 연석을 뚫는다). leftOnly: 왼쪽 인도 끝으로만
    //          (나가는 길: 오른쪽 끝은 골목 어귀 상자 더미 x 9.5~ 앞에서 멈춰 수레가 더미에 박혔다).
    List<Vector3> ApproachRoute(bool hauling = false, bool leftOnly = false)
    {
        var route = new List<Vector3>();
        var door = doorOutside.position;
        float lane = hauling ? Random.Range(12.3f, 12.45f) : Random.Range(12.2f, 12.85f);   // 인도 위 걷는 줄 (유리 쪽은 파라솔 탁자와 의자, 길 쪽은 가로등)
        float roll = Random.value;
        // 1~4일차는 길을 건너오지 않고, 유리 끝(계산대에서 보이는 끝은 x 7.6 안팎)을 막 벗어난 곳에서 걸어온다 (PLAN_POLISH 3-4)
        float from0 = QuickShopping ? 7.95f : 9f, from1 = QuickShopping ? 8.6f : 10.5f;
        if (QuickShopping) roll *= 0.8f;
        if (hauling) roll = Random.value * (leftOnly ? 0.4f : 0.8f);
        const float Pile = 9.15f;   // 오른쪽은 골목 어귀에 쌓인 상자·봉투(x 9.5 ~ 11.1) 앞까지만
        if (roll < 0.4f)
        {
            route.Add(new Vector3(-Random.Range(from0, from1), 0, lane));
            route.Add(new Vector3(door.x - Random.Range(0.8f, 1.6f), 0, lane));
        }
        else if (roll < 0.8f)
        {
            route.Add(new Vector3(Random.Range(Mathf.Min(from0, 8.8f), Mathf.Min(from1, Pile)), 0, lane));
            route.Add(new Vector3(door.x + Random.Range(0.8f, 1.6f), 0, lane));
        }
        else
        {
            // 길 건너편에서 횡단보도를 건너온다 (도로는 인도보다 낮다)
            float x = Random.Range(-1.0f, 1.0f), ry = OutsideLayout.RoadY;
            route.Add(new Vector3(Mathf.Max(OutsideLayout.Vend.x + 1.1f, x + Random.Range(-2.5f, 2.5f)), 0, OutsideLayout.FarFacade - 0.8f));   // 자판기 속에서 걸어 나오지 않게
            route.Add(new Vector3(x, 0, OutsideLayout.RoadFar + 0.3f));
            route.Add(new Vector3(x, ry, OutsideLayout.RoadFar - 0.2f));
            route.Add(new Vector3(x, ry, OutsideLayout.SidewalkFar + 0.2f));
            route.Add(new Vector3(x, 0, OutsideLayout.SidewalkFar - 0.3f));
        }
        route.Add(door);
        return route;
    }

    // 문 앞에서 길로 사라지는 길 (ApproachRoute 를 거꾸로 고른다)
    List<Vector3> ExitRoute(bool hauling = false)
    {
        var route = ApproachRoute(hauling, hauling);
        route.RemoveAt(route.Count - 1);
        route.Reverse();
        return route;
    }

    // 문을 나가 길을 따라 멀어진 다음 지운다. viaDoor 가 아니면 문 앞을 거치지 않고 바로 길로. 젖은 발자국(prints)은 문을 나서면 멈춘다
    IEnumerator WalkOut(GameObject c, float speed, Coroutine prints = null, bool viaDoor = true)
    {
        var exit = ExitRoute(c != null && truckHauler == c.transform);   // 수레를 민 기사는 왼쪽 끝으로 (ApproachRoute)
        if (viaDoor && c != null) yield return Walk(c.transform, doorOutside.position, speed, false, exit.Count > 0 ? exit[0] : (Vector3?)null);
        if (prints != null) StopCoroutine(prints);   // 젖은 발자국은 매장 안에만
        for (int i = 0; i < exit.Count && c != null; i++)
            yield return Walk(c.transform, exit[i], speed, false, i + 1 < exit.Count ? exit[i + 1] : (Vector3?)null);
        leavers.Remove(c);
        if (c != null) { modelWalkers.Remove(c.transform); Destroy(c); }
    }

    // 계산을 마친 손님이 문을 나가 길을 따라 멀어진다. 다음 손님을 기다리게 하지 않도록 계산대 손님 자리는 바로 비운다.
    IEnumerator Leave(float speed, Coroutine prints, bool takes)
    {
        var c = customer;
        customer = null;
        if (c == null) yield break;
        leavers.Add(c);
        var leaving = c.GetComponentInChildren<ProceduralWalk>();
        if (leaving != null) leaving.lookTarget = null;   // 나가는 길에는 점원을 따라 보지 않는다
        yield return TakeAll(c, takes);   // 산 물건과 계산대에 내려놓은 소품 (StoreWorld.Props.cs)
        if (c == null) yield break;
        yield return FaceSlow(c.transform, doorOutside.position);   // 돌아선 다음 걷는다
        if (c == null) yield break;
        yield return WalkOut(c, speed, prints);
    }

    // 길을 걸어 나가던 손님을 지운다 (하루가 끝날 때, 순찰을 나갈 때 — 바깥에 사람이 보이면 이상현상과 헷갈린다)
    void ClearLeavers()
    {
        foreach (var o in leavers) if (o != null) Destroy(o);
        leavers.Clear();
        ClearStayers();   // 머무는 손님도 (StoreWorld.Stay.cs)
    }

    struct RouteStep
    {
        public Vector3 point;
        public float pause;
        public Vector3 look;
    }

    // 곧장 계산대로(50%), 가운데 통로에서 진열대를 잠깐 보고(25%), 옆 통로를 한 바퀴 돌고(25%).
    // 경로점은 통로 위에만 둬서 진열대를 뚫고 지나가지 않는다.
    List<RouteStep> EntryRoute()
    {
        var route = new List<RouteStep>();
        float roll = Random.value;
        if (roll < 0.5f)
        {
            // 똑바로 오면 자기 몸이 발자국을 가린다 (R05·R08 단서). 사람·괴물 모두 통로 옆으로 살짝 휘어 온다.
            // 오른쪽은 관찰 패널이 가리므로 주로 왼쪽으로.
            float bow = Random.value < 0.7f ? -1f : 1f;
            route.Add(new RouteStep { point = new Vector3(bow * Random.Range(0.62f, 0.82f), 0, Random.Range(3.6f, 5.0f)) });   // 가운데 통로 반 너비 1.1m (12-14)
            return route;
        }
        if (roll < 0.75f)
        {
            float side = Random.value < 0.5f ? -1f : 1f;
            var p = new Vector3(side * 0.72f, 0, Random.Range(3.4f, 7.6f));   // 곤돌라 면에서 0.38m
            route.Add(new RouteStep { point = p, pause = Random.Range(0.8f, 2.2f) * (QuickShopping ? 0.5f : 1f), look = p + new Vector3(side, 0, 0) });
            return route;
        }
        // 옆 통로 넷 중 하나 (왼쪽이 더 잦다: 오른쪽은 관찰 패널이 가린다). 12-14 곤돌라 4줄: 유리 앞 길(FrontLane)로 돌면
        // 신문 진열대·아이스크림 냉동고에 걸려서, 곤돌라 줄 위(ShelfTopLaneZ)를 가로질러 들어간다.
        bool leftSide = roll < 0.875f, outer = Random.value < 0.5f;
        float ax = leftSide ? (outer ? StoreLayout.LeftAisleX : StoreLayout.LeftInnerAisleX) : (outer ? StoreLayout.RightAisleX : StoreLayout.RightInnerAisleX);
        float sx = ax < 0 ? -1f : 1f;
        route.Add(new RouteStep { point = new Vector3(sx * 0.6f, 0, StoreLayout.ShelfTopLaneZ) });
        route.Add(new RouteStep { point = new Vector3(ax, 0, StoreLayout.ShelfTopLaneZ) });
        var b = new Vector3(ax + Random.Range(-0.2f, 0.2f), 0, Random.Range(3.2f, 6.9f));   // 통로 한가운데만 걷지 않는다
        float toShelf = sx * (Random.value < 0.5f ? 1f : -1f);   // 바깥쪽 또는 가운데 쪽 진열대
        route.Add(new RouteStep { point = b, pause = Random.Range(1.0f, 2.5f) * (QuickShopping ? 0.5f : 1f), look = b + new Vector3(toShelf, 0, 0) });
        route.Add(new RouteStep { point = new Vector3(ax + Random.Range(-0.15f, 0.15f), 0, 2.1f) });
        if (ax > 0f) route.Add(new RouteStep { point = new Vector3(0.6f, 0, 2.5f) });
        route.Add(new RouteStep { point = new Vector3(-0.75f, 0, 2.42f) });   // 마지막 발자국이 계산대나 관찰 패널에 가리지 않게 (곤돌라 끝 행사 매대 앞)
        return route;
    }

    // 비상벨에 괴물이 사라지는 예전 모습: 암전 / 여러 번 깜빡이다 암전 / 눈을 떼지 않고 뒷걸음질 치다 암전.
    // 이제는 AlarmReveal(StoreWorld.AlarmReveal.cs)이 하고, 이것은 머리뼈가 없는 모델일 때만 쓴다.
    IEnumerator Vanish()
    {
        var c = customer;
        int style = Random.Range(0, 3);
        if (style == 1)
        {
            for (int i = 0; i < 3; i++)
            {
                SetLights(0.1f);
                yield return new WaitForSeconds(0.08f);
                SetLights(1f);
                yield return new WaitForSeconds(Random.Range(0.08f, 0.2f));
            }
        }
        else if (style == 2 && c != null)
        {
            var start = c.transform.position;
            var back = start + new Vector3(0, 0, 1.6f);
            for (float t = 0; t < 0.9f && c != null; t += Time.deltaTime)
            {
                c.transform.position = Vector3.Lerp(start, back, t / 0.9f);
                yield return null;
            }
        }
        SetLights(0f);
        yield return new WaitForSeconds(0.5f);
        if (customer == c) ClearCustomer();
        // 불이 꺼진 사이 들어올 때 찍힌 발자국까지 사라진다: 다시 켜지면 바닥이 말라 있다.
        ClearFootprints();
        yield return new WaitForSeconds(0.25f);
        SetLights(1f);
    }

    const float StepLength = 0.45f;

    // 손님이 걷는 동안 일정 간격으로 젖은 발자국을 찍는다. 다음 손님이 오면 지운다.
    // reversed: 걸어 들어왔는데 자국은 걸어 나간 것처럼 찍힌다 (발끝이 문 쪽, 왼발·오른발도 나가는 사람 기준)
    IEnumerator LeaveFootprints(Transform t, bool reversed)
    {
        const float Stride = StepLength;
        var last = t.position;
        bool left = true;
        string shoe = ShoePrint(t);
        Strike s0;
        int seen = strikes.TryGetValue(t, out s0) ? s0.count : 0;
        while (t != null)
        {
            if (footSynced.Contains(t))
            {
                // 3D 손님: 발이 닿은 바로 그 자리에, 발끝을 조금 바깥으로
                Strike s;
                if (strikes.TryGetValue(t, out s) && s.count != seen)
                {
                    seen = s.count;
                    bool leftPrint = s.left != reversed;
                    var fwd = Quaternion.Euler(0, leftPrint ? -6f : 6f, 0) * (reversed ? -t.forward : t.forward);
                    AddPrint(t, Print(null, shoe, new Vector3(s.at.x, t.position.y + 0.005f, s.at.z), fwd, leftPrint, s.height / 1.7f));
                }
                yield return null;
                continue;
            }
            var p = t.position;
            var step = p - last;
            step.y = 0;
            if (step.magnitude >= Stride)
            {
                var dir = step.normalized;
                var side = Vector3.Cross(Vector3.up, dir) * (left ? -0.12f : 0.12f);
                AddPrint(t, Print(null, shoe, new Vector3(p.x, 0.005f, p.z) + side, reversed ? -dir : dir, left != reversed, 1f));
                last = p;
                left = !left;
            }
            yield return null;
        }
    }

    // 손님의 신발에 맞는 밑창 무늬. 발소리 묶음(StepRole)에서 정한다 (위장한 괴물도 무늬는 진짜와 같고 방향만 거꾸로다: reversed_footprints).
    string ShoePrint(Transform t)
    {
        string role;
        if (!walkerSteps.TryGetValue(t, out role)) role = "casual";
        switch (role)
        {
            case "office": case "drunk": case "elder": case "cane": return "shoe";
            case "heels": case "heels2": return "heel";
            case "hiker": case "labor": case "courier": case "rider": case "rubber": return "boot";
            case "slipper": case "shuffle": return "slipper";
            default: return "sneaker";
        }
    }

    // 발자국 하나. forward 가 발끝 쪽, 왼발·오른발은 거울상.
    GameObject Print(Transform parent, string kind, Vector3 at, Vector3 forward, bool left, float size)
    {
        if (footLeft == null) { footLeft = FootMesh(false); footRight = FootMesh(true); }
        Material m;
        if (!footMats.TryGetValue(kind, out m)) footMats[kind] = m = Resources.Load<Material>("Footprints/" + kind);
        var go = new GameObject("Footprint");
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = at;
        go.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        float w = kind == "heel" ? 0.172f : kind == "boot" ? 0.185f : kind == "slipper" ? 0.175f : 0.175f, l = kind == "heel" ? 0.370f : kind == "boot" ? 0.420f : 0.405f;   // 판은 무늬보다 1/0.8 크고, 계산대에서도 보이게 실제보다 조금 크다 (판별 단서)
        go.transform.localScale = new Vector3(w, 1f, l) * size;
        go.AddComponent<MeshFilter>().sharedMesh = left ? footLeft : footRight;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = m != null ? m : footprintMaterial;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    // 바닥에 누운 1×1 판. 무늬는 왼발(안쪽이 +x)이라 오른발은 좌우를 뒤집는다.
    static Mesh FootMesh(bool mirror)
    {
        float a = mirror ? 1f : 0f, b = 1f - a;
        var m = new Mesh { name = mirror ? "Foot_R" : "Foot_L", hideFlags = HideFlags.HideAndDontSave };
        m.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f) };
        m.uv = new[] { new Vector2(a, 0), new Vector2(b, 0), new Vector2(b, 1), new Vector2(a, 1) };
        m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateBounds();
        return m;
    }

    void ClearFootprints()
    {
        foreach (var o in footprints) if (o != null) Destroy(o);
        footprints.Clear();
    }

    IEnumerator LeaveAndWatch()
    {
        var c = customer;
        customer = null; // 더 이상 계산대 손님이 아님
        dayObjects.Add(c);
        float pace = Pace(c.transform) * 0.85f;   // 천천히
        yield return TakePropBack(c);   // 계산대에 내려놓은 우산은 챙겨 간다 (StoreWorld.Props.cs)
        if (c == null) yield break;
        yield return FaceSlow(c.transform, doorOutside.position);
        if (c == null) yield break;
        // 창밖에 서는 자리도 매번 다르다 (왼쪽·오른쪽 유리창 앞). 먼저 서 있는 것과 1m 넘게 떨어진 자리.
        var spot = Vector3.zero;
        for (int tries = 0; tries < 12; tries++)
        {
            float side = Random.value < 0.5f ? -1f : 1f;
            // 오른쪽은 파라솔 탁자와 의자(x 1.5 ~ 3.1)를 지나서, 왼쪽은 쌓인 상자(x -5.1 ~) 앞까지 (12-13: 탁자 속에 서고 유리까지 뚫고 걸었다)
            spot = new Vector3(side < 0f ? -Random.Range(1.6f, 4.7f) : Random.Range(3.6f, StoreLayout.HalfWidth - 0.8f), 0, windowSpot.position.z);
            bool free = true;
            foreach (var o in dayObjects) if (o != null && o != c && Vector3.Distance(o.transform.position, spot) < 1.0f) free = false;
            if (free) break;
        }
        var way = new List<Vector3> { doorOutside.position };
        if (spot.x > 1f) { way.Add(new Vector3(1.9f, 0, 12.25f)); way.Add(new Vector3(3.3f, 0, 12.1f)); }   // 파라솔 바깥으로 돌아서
        way.Add(spot);
        for (int i = 0; i < way.Count; i++)
        {
            yield return Walk(c.transform, way[i], pace, false, i + 1 < way.Count ? way[i + 1] : (Vector3?)null);
            if (c == null) yield break;
        }
        Face(c.transform, counterSpot.position);
        var body = c.GetComponentInChildren<ProceduralWalk>();
        if (body != null && Camera.main != null) body.lookAt = Camera.main.transform.position;
    }

    // 제자리에서 몸을 돌린다
    IEnumerator FaceSlow(Transform t, Vector3 target)
    {
        // 손수레를 민 기사는 수레가 덜 걸리는 쪽으로 돈다: 짧은 쪽이 아닐 수 있다 (StoreWorld.Delivery.cs FaceHauling)
        var hauled = HauledTruck(t);
        if (hauled != null) { yield return FaceHauling(t, hauled, target); yield break; }
        // 발을 조금씩 떼며 돈다 (선 채로 팽이처럼 돌지 않게). 처음과 끝은 천천히.
        float turned = 0f;
        for (float left = 1.8f; left > 0f && t != null; left -= Time.deltaTime)
        {
            var dir = target - t.position;
            dir.y = 0;
            if (dir.sqrMagnitude < 0.0001f) break;
            var want = Quaternion.LookRotation(dir);
            float rest = Quaternion.Angle(t.rotation, want);
            if (rest < 1f) break;
            turned += Time.deltaTime;
            SetSpeed(t, rest > 28f ? 0.42f : 0f);
            float rate = Mathf.Min(300f, 60f + turned * 1200f) * Mathf.Clamp(rest / 32f, 0.2f, 1f);
            t.rotation = Quaternion.RotateTowards(t.rotation, want, rate * Time.deltaTime);
            yield return null;
        }
        if (t != null) { SetSpeed(t, 0f); walkPace.Remove(t); walkVel.Remove(t); }
    }

    static void Face(Transform t, Vector3 target)
    {
        var dir = target - t.position;
        dir.y = 0;
        if (dir.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(dir);
    }

    void ClearCustomer()
    {
        if (customer != null) Destroy(customer);
        customer = null;
        if (counterDim < 1f) { counterDim = 1f; ApplyLights(lightK); }   // 엿보는 도중에 손님이 치워져도 계산대 등은 되돌린다
        ClearItems();
        TidyProps();
    }

    // ------------------------------------------------------------ 물건

    void ShowItems(Item[] items)
    {
        ClearItems();
        if (items == null || itemsAnchor == null) return;
        int n = 0;
        foreach (var it in items)
        {
            if (it.id == "cigarette") continue;   // 점원이 꺼내 준다
            for (int q = 0; q < Mathf.Min(it.qty, 3); q++, n++)
            {
                var g = new Goods { id = it.id, name = it.name, key = GoodsKey(it.id, it.name) };
                Spawn(g, itemsAnchor, null);
                g.t.position = LaySpot(g, n, items.Length, false, Down.Plain);
                g.t.localRotation = Quaternion.Euler(0, g.yaw, 0);   // 점원 쪽을 본다
                LayFlat(g, true, 0f);
                spawned.Add(g.t.gameObject);
                onCounter.Add(g);
            }
        }
    }

    // 손님이 고른 물건의 모델 (Resources/Goods, StoreGoods 가 만든다). 없는 물건은 민무늬 상자.
    static string GoodsKey(string id, string name)
    {
        string k = null;
        switch (id)
        {
            case "water": k = "pt_wat"; break;
            case "kimbap": k = name != null && Lang.Ko(name).StartsWith("삼각") ? "tr_kim" : "gb_rol"; break;
            case "energy": case "bacchus": case "hangover": k = "cn_gra"; break;
            case "cupramen": case "cupsoup": k = "cup_fire"; break;
            case "beer": k = "cn_be1"; break;
            case "soymilk": case "coffee": k = id == "coffee" ? "cn_cof" : "cn_lat"; break;
            case "icecoffee": k = "cn_cof"; break;
            case "gum": case "mint": k = "gm_min"; break;
            case "soju": k = "bt_soj"; break;
            case "snack": k = Lang.Ko(name) == "오징어땅콩" ? "bg_squ" : "sn_shr"; break;
            case "babysnack": k = "sn_corn"; break;
            case "chocobar": k = "bx_cho"; break;
            case "cola": k = "pt_col"; break;
            case "hotbar": k = "bg_sau"; break;
            case "tissue": case "wetwipe": k = "bx_tis"; break;
            case "candy": k = "bg_can"; break;
            case "jelly": k = "bg_jel"; break;
            case "makgeolli": k = "bt_mak"; break;
            case "milk": k = "ct_mil"; break;
            case "bananamilk": case "yogurt": k = id == "yogurt" ? "ct_str" : "ct_ban"; break;
            case "lunchbox": k = "lb_bul"; break;
            case "tomatojuice": k = "cn_ora"; break;
            case "isotonic": k = "pt_bar"; break;
            case "seeds": k = "sn_pea"; break;
            case "bread": k = "br_red"; break;
            case "wine": k = "bt_soj"; break;   // 놓인 곳만 소주 옆. 모양은 따로 (OwnShape)
        }
        return k;
    }

    void ClearItems()
    {
        foreach (var o in spawned) if (o != null) Destroy(o);
        spawned.Clear();
        onCounter.Clear();
        scannedCount = 0;
        laid.Clear();
    }

    // ------------------------------------------------------------ 조명 / 소리

    // 번쩍임 줄이기 (설정, PLAN_STEAM 6-3): 켜 두면 조명이 한 번에 바뀌지 않고 0.3초쯤에 걸쳐 따라간다.
    // 형광등 깜빡임·잡히는 장면의 번쩍임·정전이 부드러운 어두워짐이 된다. 끄면 예전 그대로 바로 바뀐다.
    float lightTarget = 1f;
    bool lightFromOutside;   // 마지막으로 준 것이 StoreLightsFromOutside 인가 (StoreWorld.Frights.cs)

    void SetLights(float k)
    {
        lightTarget = k; lightFromOutside = false;
        if (!GameSettings.ReduceFlash) ApplyLights(k);
    }

    void UpdateSoftLights()
    {
        if (Mathf.Approximately(lightK, lightTarget)) return;
        float k = GameSettings.ReduceFlash ? Mathf.MoveTowards(lightK, lightTarget, Time.deltaTime * 3.2f) : lightTarget;
        if (lightFromOutside) ApplyOutsideLights(k); else ApplyLights(k);
    }

    void ApplyLights(float k)
    {
        lightK = k;
        for (int i = 0; i < lights.Length; i++) lights[i].intensity = baseIntensity[i] * k;
        if (counterDim < 1f && counterLight != null) counterLight.intensity *= counterDim;   // 계산대 안쪽 엿보기 (StoreWorld.Errand.cs)
        SetBakedLight(k > 0.5f);
        for (int i = 0; i < lightTubes.Length; i++)
            TubeGlow(lightTubes[i], k);
        if (otherTubes != null)
            foreach (var r in otherTubes) TubeGlow(r, k);
        // 이상현상: 매장 형광등 하나가 꺼져 있다 (offLight 번 조명과 형광등 막대)
        if (offLight > 0 && offLight < lights.Length && offLight < lightTubes.Length)
        {
            lights[offLight].intensity = 0f;
            TubeGlow(lightTubes[offLight], 0f);
        }
        ApplyStalkerDim();   // 등 뒤의 형체가 서 있는 통로 (StoreWorld.StalkerDim.cs)
    }

    // 형광등 확산판. 저장된 재질은 빌드에서 _EMISSION 이 꺼져 있어 방출색을 바꿔도 보이지 않았고,
    // 흰 바탕이 바로 아래 냉장고 불빛(FridgeLight)에 비쳐 꺼진 뒤에도 켜진 것처럼 보였다.
    // 방출은 조명 세기 k 만큼, 바탕은 k 가 0 이면 거의 검은 회색이 된다. 처음 방출색(워크인은 푸른빛)을 기억해 둔다.
    static readonly Color TubeOffBase = new Color(0.035f, 0.035f, 0.04f);
    readonly Dictionary<Renderer, Color> tubeEmission = new Dictionary<Renderer, Color>();
    void TubeGlow(Renderer r, float k)
    {
        if (r == null) return;
        var m = r.material;
        Color emis;
        if (!tubeEmission.TryGetValue(r, out emis)) tubeEmission[r] = emis = m.GetColor("_EmissionColor");
        k = Mathf.Clamp01(k);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        m.SetColor("_EmissionColor", emis * k);
        m.SetColor("_BaseColor", Color.Lerp(TubeOffBase, Color.white, k));
    }

    // 형광등의 간접광(라이트맵·라이트 프로브)과 반사는 구워져 있어서 실시간 조명을 꺼도 남는다.
    // 정전·깜빡임 때는 검은 라이트맵, 거의 꺼진 프로브, 반사 0 으로 바꿔 매장이 실제로 어두워지게 한다.
    LightmapData[] litMaps, darkMaps;
    SphericalHarmonicsL2[] litProbes, darkProbes;
    ReflectionProbe[] reflectionProbes;
    bool bakedLightOn = true;

    void CacheBakedLight()
    {
        litMaps = LightmapSettings.lightmaps;
        darkMaps = new LightmapData[litMaps.Length];
        for (int i = 0; i < litMaps.Length; i++)
            darkMaps[i] = new LightmapData { lightmapColor = Texture2D.blackTexture, lightmapDir = litMaps[i].lightmapDir, shadowMask = litMaps[i].shadowMask };
        var probes = LightmapSettings.lightProbes;
        if (probes != null)
        {
            litProbes = probes.bakedProbes;
            darkProbes = new SphericalHarmonicsL2[litProbes.Length];
            for (int i = 0; i < litProbes.Length; i++) darkProbes[i] = litProbes[i] * 0.05f;
        }
        reflectionProbes = FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
    }

    void SetBakedLight(bool on)
    {
        if (on == bakedLightOn || litMaps == null) return;
        bakedLightOn = on;
        LightmapSettings.lightmaps = on ? litMaps : darkMaps;
        var probes = LightmapSettings.lightProbes;
        if (probes != null && litProbes != null && probes.count == litProbes.Length) probes.bakedProbes = on ? litProbes : darkProbes;
        foreach (var rp in reflectionProbes) if (rp != null) rp.intensity = on ? 1f : 0.05f;
    }

    void RingPhone(bool on)
    {
        phoneRinging = on;
        nextRing = 0;
        UpdatePhone();
    }

    void Update()
    {
        UpdateCctvFeed();   // CCTV 카메라는 모니터가 보일 때만 초당 15번 (StoreWorld.CctvFeed.cs). 일시정지 중엔 끈다
        if (GameTime.Paused) return;   // 일시정지: 마우스로 고개를 돌리는 것까지 멈춘다 (UI/GameController.PauseScreen.cs)
        UpdatePreload();               // 오늘 올 사람들의 모델을 프레임마다 하나씩 (위 PreloadModels)
        UpdateSoftLights();            // 번쩍임 줄이기 (아래 SetLights)
        UpdateClock();
        UpdatePosScreen();   // StoreWorld.Pos.cs
        UpdatePatrol();
        UpdateCommute();    // 출근길 (StoreWorld.Commute.cs)
        UpdateFridgeDoors();
        UpdateDelivery();   // 송장에 없는 상자가 두드린다 (StoreWorld.Delivery.cs)
        UpdateMusic();      // 밤의 배경 소리 (StoreWorld.Music.cs)
        GuardCctvFeed();    // 남은 모래 화면 (StoreWorld.BellTrace.cs)
        if (dawnAt >= 0f && windowMat != null)
            windowMat.color = Color.Lerp(windowNight, WindowDawn, Mathf.SmoothStep(0f, 1f, (Time.time - dawnAt) / 2.5f));
        // CCTV 속 점원은 내가 보는 방향으로 몸을 돌린다 (공포 연출 cctv_me 동안은 아니다, StoreWorld.SetPieceMore.cs).
        var main = Camera.main;
        if (clerk != null && main != null && !clerkHeld)
            clerk.rotation = Quaternion.Slerp(Quaternion.Euler(0, main.transform.eulerAngles.y, 0), Quaternion.identity, clerkWork);   // 봉투에 담는 동안은 계산대를 본다 (StoreWorld.CounterHands.cs)
        if (blackout) return;
        UpdateRiskAmbience();   // 위험도: 창밖에 선 사람, 냉장고 소리 (StoreWorld.Watchers.cs), 유리의 김 등 (StoreWorld.RiskSigns.cs)

        // 형광등 깜빡임: 예전에는 프레임마다 20% 로 어두워져 프레임률이 높을수록 빨리 깜빡였다(144Hz 면 초당 20번 넘게, 그때마다 라이트맵을
        // 바꿔 끼웠다). 12-17: 시간으로 잡는다. 어두운 순간 20~50ms, 밝은 사이 40~160ms (60fps 에서 예전과 비슷한 초당 7번쯤)
        if (flicker && Time.time >= flickerNext)
        {
            flickerDark = !flickerDark;
            flickerNext = Time.time + (flickerDark ? Random.Range(0.02f, 0.05f) : Random.Range(0.04f, 0.16f));
            SetLights(flickerDark ? 0.15f : 1f);
        }

        counterLight.transform.localRotation = sway
            ? counterLightRot * Quaternion.Euler(Mathf.Sin(Time.time * 2.1f) * 9f, 0, Mathf.Sin(Time.time * 1.3f) * 6f)
            : counterLightRot;

        if (phoneRinging)
        {
            if (Time.time >= nextRing) { PlayOnce(ring); nextRing = Time.time + 1.6f; }
        }
        UpdatePhone();
    }

    void PlayOnce(AudioClip clip) { if (clip != null) audioSource.PlayOneShot(clip, 0.5f); }

    static bool HasFx(EventData e, string fx)
    {
        if (e.appearance == null || e.appearance.fx == null) return false;
        foreach (var f in e.appearance.fx) if (f == fx) return true;
        return false;
    }

    // ------------------------------------------------------------ 벽시계

    // 게임 시각("02:40")을 맞춘다. null 이면 지금 가리키는 시각에서 다시 간다.
    public void SetClock(string time)
    {
        if (time == null) clockMinutes = CurrentClockMinutes();
        else
        {
            var parts = time.Split(':');
            int h, m;
            if (parts.Length == 2 && int.TryParse(parts[0], out h) && int.TryParse(parts[1], out m)) clockMinutes = h * 60 + m;
        }
        clockSince = Time.time;
    }

    float CurrentClockMinutes() { return clockStopped ? clockMinutes : clockMinutes + (Time.time - clockSince) / 60f; }

    void UpdateClock()
    {
        if (secondHand == null) return;
        if (clockStopped)
        {
            secondHand.localRotation = Quaternion.identity; // 12 에서 멈춤
            return;
        }
        float minutes = CurrentClockMinutes();
        float seconds = Mathf.Floor((Time.time - clockSince) % 60f);  // 초침은 한 칸씩 똑딱 움직인다
        if (clockReverse) seconds = -seconds;                           // 이상현상: 거꾸로 도는 초침
        // 바라보는 사람 기준 시계 방향 = z 축 음의 회전
        secondHand.localRotation = Quaternion.Euler(0, 0, -seconds * 6f);
        minuteHand.localRotation = Quaternion.Euler(0, 0, -(minutes % 60f) * 6f);
        hourHand.localRotation = Quaternion.Euler(0, 0, -((minutes / 60f) % 12f) * 30f);
    }

    // 출입문 위 벽에 둥근 벽시계를 만든다 (계산대 시점에서 보인다).
    void BuildClock()
    {
        if (itemMaterial == null) return;
        var root = new GameObject("Wall_Clock").transform;
        root.SetParent(transform, false);
        root.position = StoreLayout.Clock;   // 출입문 위, 앞면이 계산대(-z)를 향한다
        root.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.62f, 0.62f, 0.08f);   // 순찰 때 겨눌 수 있게

        var rim = Part(PrimitiveType.Cylinder, root, new Vector3(0, 0, 0.02f), new Vector3(0.62f, 0.02f, 0.62f), itemMaterial, new Color(0.12f, 0.12f, 0.13f));
        rim.transform.localRotation = Quaternion.Euler(90, 0, 0);
        var face = Part(PrimitiveType.Cylinder, root, Vector3.zero, new Vector3(0.56f, 0.02f, 0.56f), itemMaterial, new Color(0.95f, 0.94f, 0.9f));
        face.transform.localRotation = Quaternion.Euler(90, 0, 0);
        for (int i = 0; i < 12; i++)
        {
            var tick = new GameObject("Tick").transform;
            tick.SetParent(root, false);
            tick.localPosition = new Vector3(0, 0, -0.025f);
            tick.localRotation = Quaternion.Euler(0, 0, -i * 30f);
            Part(PrimitiveType.Cube, tick, new Vector3(0, 0.235f, 0), i % 3 == 0 ? new Vector3(0.025f, 0.06f, 0.01f) : new Vector3(0.015f, 0.035f, 0.01f), itemMaterial, Color.black);
        }
        hourHand = Hand(root, "Hour", 0.13f, 0.024f, -0.03f, Color.black);
        minuteHand = Hand(root, "Minute", 0.2f, 0.016f, -0.035f, Color.black);
        secondHand = Hand(root, "Second", 0.22f, 0.007f, -0.04f, new Color(0.85f, 0.1f, 0.1f));
        Part(PrimitiveType.Cylinder, root, new Vector3(0, 0, -0.045f), new Vector3(0.03f, 0.01f, 0.03f), itemMaterial, Color.black)
            .transform.localRotation = Quaternion.Euler(90, 0, 0);

        foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        SetClock("00:00");
    }

    Transform Hand(Transform root, string name, float length, float width, float z, Color color)
    {
        var pivot = new GameObject(name + "_Hand").transform;
        pivot.SetParent(root, false);
        pivot.localPosition = new Vector3(0, 0, z);
        Part(PrimitiveType.Cube, pivot, new Vector3(0, length * 0.4f, 0), new Vector3(width, length, 0.008f), itemMaterial, color);
        return pivot;
    }

    // ------------------------------------------------------------ 발소리 (실제 녹음, Resources/Sounds/CREDITS.md)

    // 직업·차림마다 다른 발소리 묶음. 묶음 파일(step_{묶음}_1~6)이 없으면 신발 종류의 합성음.
    static readonly Dictionary<string, string> StepFallback = new Dictionary<string, string>
    {
        { "office", "shoes" }, { "drunk", "shoes" }, { "elder", "shoes" }, { "nurse", "plain" }, { "driver", "plain" }, { "student", "plain" }, { "college", "plain" },
        { "sport", "plain" }, { "heavy", "plain" }, { "heels", "heels" }, { "heels2", "heels" }, { "hiker", "boots" }, { "labor", "boots" }, { "courier", "boots" },
        { "rider", "boots" }, { "rubber", "boots" }, { "slipper", "slippers" }, { "shuffle", "slippers" }, { "casual", "plain" }, { "mother", "plain" },
    };
    readonly Dictionary<string, int> lastStep = new Dictionary<string, int>();

    void LoadSteps()
    {
        foreach (var kv in StepFallback)
        {
            var list = new List<AudioClip>();
            for (int i = 1; i <= 8; i++) { var c = Sound("step_" + kv.Key + "_" + i); if (c != null) list.Add(c); }
            if (list.Count == 0) { list.Add(Step(kv.Value, 1)); list.Add(Step(kv.Value, 2)); }
            stepClips[kv.Key] = list.ToArray();
        }
        stepClips["plain"] = stepClips["casual"];
        var cane = new List<AudioClip>();
        for (int i = 1; i <= 3; i++) { var c = Sound("cane_" + i); if (c != null) cane.Add(c); }
        if (cane.Count > 0) stepClips["canetap"] = cane.ToArray();
    }

    // 손님의 발소리 묶음. 신발(appearance.steps)이 먼저고, 같은 신발이면 직업(npc)·나이로 나눈다.
    // 위장한 괴물도 같은 NPC 라 똑같은 소리가 난다 (판별 단서가 아니다). 소리가 없는 것은 no_footsteps 뿐이다.
    static string StepRole(EventData e)
    {
        var ap = e.appearance;
        if (ap == null) return "casual";
        string npc = e.npc ?? "", face = ap.face ?? "";
        int age = ap.age;
        switch (ap.steps)
        {
            case "shoes":
                if (ap.prop == "umbrella_cane") return "cane";
                if (npc == "drunk") return "drunk";
                return age >= 65 ? "elder" : "office";
            case "heels": return age >= 33 ? "heels" : "heels2";
            case "slippers": return age >= 60 ? "shuffle" : "slipper";
            case "boots":
                if (npc == "rider") return "rider";
                if (npc == "hiker") return "hiker";
                if (face == "f_42" || face == "f_33") return "courier";
                return face == "f_44" ? "rubber" : "labor";
        }
        switch (npc)
        {
            case "yoon": return "nurse";
            case "choi": return "driver";
            case "student": case "highschooler": return "student";
            case "collegian": case "halloween": return "college";
            case "parcel": return "heavy";
            case "rider": return "rider";
        }
        if (face == "f_40") return "sport";
        if (face == "f_32" || face == "f_28" || face == "f_35") return "heavy";
        if (face == "f_43" || face == "f_31") return "mother";
        return "casual";
    }

    // 발소리 하나: 바로 앞과 다른 녹음을 골라 조금씩 다른 크기·높이로 (같은 소리가 되풀이되지 않게)
    void PlayFoot(string kind, Vector3 at, float volume)
    {
        AudioClip[] clips;
        if (!stepClips.TryGetValue(kind, out clips) || clips.Length == 0) return;
        int last;
        if (!lastStep.TryGetValue(kind, out last)) last = -1;
        int i = Random.Range(0, clips.Length);
        if (i == last) i = (i + 1) % clips.Length;
        lastStep[kind] = i;
        var go = new GameObject("Step");
        go.transform.position = new Vector3(at.x, 0.1f, at.z);
        var s = Mix.Route(go.AddComponent<AudioSource>(), Mix.Kind.Sfx);
        s.clip = clips[i];
        s.spatialBlend = 0.9f;
        s.minDistance = 1.6f;
        s.maxDistance = 18f;
        s.rolloffMode = AudioRolloffMode.Logarithmic;
        s.pitch = Random.Range(0.96f, 1.04f);
        s.volume = volume * Random.Range(0.82f, 1f);
        s.Play();
        Destroy(go, clips[i].length / 0.9f + 0.1f);
    }

    // 되풀이되는 배경 소리 (녹음 파일이 있을 때만)
    readonly List<AudioSource> hums = new List<AudioSource>();

    void Hum(string file, Vector3 at, float volume, float range)
    {
        var clip = Sound(file);
        if (clip == null) return;
        var s = Mix.Route(new GameObject("Hum_" + file).AddComponent<AudioSource>(), Mix.Kind.Amb);
        s.transform.SetParent(transform, false);
        s.transform.position = at;
        s.clip = clip;
        s.loop = true;
        s.volume = volume;
        s.spatialBlend = 1f;
        s.minDistance = 1.2f;
        s.maxDistance = range;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.Play();
        hums.Add(s);
    }

    // ------------------------------------------------------------ CCTV 속 점원

    // 계산대 뒤 내 자리에 점원을 세운다. CCTV 에만 비치고 메인 카메라에는 그리지 않는다.
    // 그림자는 남긴다 (CCTV 속 내가 그림자가 없으면 제1조처럼 보인다).
    void BuildClerk()
    {
        var main = Camera.main;
        if (main == null || customerMaterial == null) return;
        main.cullingMask &= ~(1 << OnlyCctvLayer);

        clerk = new GameObject("Clerk_CCTV_Only").transform;
        clerk.SetParent(transform, false);
        clerk.position = new Vector3(main.transform.position.x, 0, main.transform.position.z);

        var model = CharacterPrefab("clerk") ?? CharacterModels.Template("clerk", customerMaterial);   // 편의점 조끼를 입은 알바생
        if (model != null) AttachModel(clerk, model);
        else BuildClerkPrimitive();

        foreach (var r in clerk.GetComponentsInChildren<Renderer>())
        {
            r.gameObject.layer = OnlyCctvLayer;
            r.shadowCastingMode = ShadowCastingMode.On;
        }
    }

    void BuildClerkPrimitive()
    {
        var shirt = new Color(0.82f, 0.82f, 0.8f);
        var vest = new Color(0.16f, 0.5f, 0.32f);       // 편의점 조끼
        Part(PrimitiveType.Capsule, clerk, new Vector3(0, 0.82f, 0), new Vector3(0.5f, 0.62f, 0.32f), customerMaterial, shirt);
        Part(PrimitiveType.Cube, clerk, new Vector3(0, 0.95f, 0), new Vector3(0.52f, 0.5f, 0.34f), customerMaterial, vest);
        Part(PrimitiveType.Cube, clerk, new Vector3(0, 0.4f, 0), new Vector3(0.36f, 0.8f, 0.24f), customerMaterial, new Color(0.15f, 0.15f, 0.18f));
        var head = Part(PrimitiveType.Sphere, clerk, new Vector3(0, 1.6f, 0), new Vector3(0.26f, 0.3f, 0.26f), skinMaterial, Color.white);
        Part(PrimitiveType.Cube, head.transform, new Vector3(-0.22f, 0.08f, 0.45f), new Vector3(0.14f, 0.06f, 0.05f), customerMaterial, Color.black);
        Part(PrimitiveType.Cube, head.transform, new Vector3(0.22f, 0.08f, 0.45f), new Vector3(0.14f, 0.06f, 0.05f), customerMaterial, Color.black);
        Part(PrimitiveType.Cube, clerk, new Vector3(0.12f, 1.12f, 0.175f), new Vector3(0.1f, 0.05f, 0.01f), customerMaterial, Color.white); // 명찰
    }
}
