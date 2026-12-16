using System.Collections.Generic;
using UnityEngine;

// 순찰: 계산대를 떠나 매장을 걸으며 평소와 다른 것(이상현상)을 찾아 신고한다.
// 이상현상 종류(kind)는 RunRules.AnomalyKinds 와 같고, 어느 날 무엇이 나올지는 RunPlanner 가 정한다.
// 위치는 StoreLayout 을 따른다.
//
// 조준 보조: 화면 가운데에서 조금 굵게(구) 쏴서 가장 가까운 물체를 잡고 그 이름을 보여 준다.
// 이름은 이상현상이든 아니든 같다(멀쩡한 냉장고도, 문이 열린 냉장고도 '냉장고') — 정답을 알려 주지 않는다.
public partial class StoreWorld
{
    const float WalkSpeed = 1.8f;
    const float RunSpeed = 3.6f;   // 왼쪽 Shift 를 누르고 있으면
    const float ReportRange = 7f;
    const float AimRadius = 0.12f;

    class Anomaly
    {
        public readonly List<GameObject> spawned = new List<GameObject>();
        public readonly List<Collider> targets = new List<Collider>();
        public System.Action undo;
    }

    struct Aimed
    {
        public string label;   // 겨눈 물체 이름 (없으면 null)
        public string kind;    // 겨눈 이상현상 (없으면 null)
        public bool solid;     // 매장 물체를 겨눴는지
        public Vector3 point;  // 겨눈 매장 물체에 닿은 곳 (대략)
    }

    readonly Dictionary<string, Anomaly> anomalies = new Dictionary<string, Anomaly>();
    readonly Dictionary<Collider, KeyValuePair<string, string>> targetInfo = new Dictionary<Collider, KeyValuePair<string, string>>(); // 판정 영역 → (종류, 이름)
    readonly Dictionary<string, List<Renderer>> shelfFaces = new Dictionary<string, List<Renderer>>();  // "Shelf_L2/P" → 상품
    Transform storeRoot, storageDoor;
    CharacterController walker;
    float clerkPace;
    bool patrolling, patrolInput, clockReverse;
    int offLight = -1;                                                            // 꺼진 형광등 번호 (lights / lightTubes)
    readonly Dictionary<string, string> where = new Dictionary<string, string>(); // 이상현상 → 위치 설명 (정산용)
    readonly HashSet<string> usedFaces = new HashSet<string>();
    float patrolYaw, patrolPitch, fallSpeed, walked;
    int playerStep;
    Vector3 counterPos;
    Quaternion counterRot;
    string aimLabel;

    public bool Patrolling { get { return patrolling; } }

    // ------------------------------------------------------------ 다시 나오는 이상현상 (어제 놓친 것)
    readonly HashSet<string> returningKinds = new HashSet<string>();
    bool Returning(string kind) { return returningKinds.Contains(kind); }
    // 순찰을 시작하는 곳 (매장: 계산대 안 점원 자리, 바깥: 출입문 앞)
    Vector3 PatrolStart { get { return outsideMode ? OutsideLayout.Start : counterPos; } }

    // 자리 n 개 중 하나를 고른다. 어제 놓친 것이면 순찰을 시작하는 곳에서 가장 가까운 자리, 아니면 아무 자리나.
    int PickSpot(string kind, int n, System.Func<int, Vector3> at)
    {
        if (n <= 1) return 0;
        if (!Returning(kind)) return Random.Range(0, n);
        var s = PatrolStart;
        int best = 0;
        float bd = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var p = at(i);
            float d = (p.x - s.x) * (p.x - s.x) + (p.z - s.z) * (p.z - s.z);
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    // 순찰을 시작하는 곳을 바라보는 방향 (어제 놓친 사람 형체는 이쪽을 보고 서 있다)
    float YawToStart(Vector3 p)
    {
        var d = PatrolStart - p;
        return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    // 지금 겨누고 있는 물체 이름 (순찰 중이 아니거나 아무것도 없으면 null)
    public string AimLabel { get { return patrolling ? aimLabel : null; } }

    // 수칙 노트를 보는 동안에는 걷지 않는다.
    public void SetPatrolInput(bool on) { patrolInput = on; }

    // 걸어 다니는 동안(순찰·창고 심부름·출근길)은 마우스를 움직이기만 해도 고개가 돈다 (커서는 GameController 가 숨긴다).
    public bool MouseLook;
    const float LookSpeed = 2.4f;
    public bool FreeWalking { get { return patrolInput && (patrolling || (commuteStage == CommuteStage.Walk && !CommuteAuto && !commuteLookLock)); } }

    public static readonly Vector3 WetSignAt = new Vector3(3.5f, 0f, 1.42f);

    // Awake 에서 부른다: 매장 도형에 충돌체를 붙여 걸어 다닐 수 있게 하고, 이상현상에 쓸 물체를 찾아 둔다.
    void SetupWalkable()
    {
        var go = GameObject.Find("Store");
        storeRoot = go != null ? go.transform : null;
        if (storeRoot == null) return;
        OpenDoorway();
        // 미끄럼 주의 표지판: 예전 자리(3.3, 0.95)는 쓰레기통에 바싹 붙어 컵라면 손님이 뚫고 지나갔다 → 통로 쪽으로 (StoreProps 와 같은 자리)
        foreach (var t in storeRoot.GetComponentsInChildren<Transform>())
            if (t.name == "Prop_WetFloorSign" && t.position.z < 1.2f) { t.position += WetSignAt - new Vector3(3.3f, 0f, 0.95f); break; }
        foreach (var mf in storeRoot.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.name == "WalkIn_Strip") continue;   // 워크인 냉장고 문간의 비닐 커튼: 지나간다 (StoreWorld.WalkIn.cs 가 젖힌다)
            // 창고 문짝에 붙은 손잡이·표지판: 문짝 충돌체로 충분하다. 예전 장면에서는 문짝의 자식이 아니라 문이 열려도 제자리에 남아
            // 문간 머리 높이(1.7~1.9m)를 막았다: 사람이 창고에 못 들어갔다 (12-11, 봇은 순간이동이라 몰랐다)
            if (mf.name.StartsWith("Storage_Sign") || mf.name == "Storage_Handle") continue;
            if (mf.GetComponent<Collider>() == null) mf.gameObject.AddComponent<BoxCollider>();
            LowProp(mf);
            if (mf.name == "Counter_Top")
            {
                var top = mf.GetComponent<Renderer>().bounds;
                top.Encapsulate(new Vector3(top.center.x, 0f, top.center.z));
                ProceduralWalk.Ground = FootGround;
                ProceduralWalk.Table = top;   // 손이 계산대를 뚫지 않게 (ProceduralWalk.Hands.cs 의 Guard)
            }
            if (mf.name == "Storage_Door") storageDoor = mf.transform;
            // 속에서 비치는 판: 저장된 재질은 빌드에서 _EMISSION 이 꺼져 있다 (형광등 TubeGlow 와 같은 까닭) → 여기서 켠다
            if (mf.name == "Vend_Face" || mf.name == "Atm_Sign" || mf.name == "Atm_Screen" || mf.name == "Coffee_Screen" || mf.name == "Steamer_Back"
                || mf.name == "Atm_ScreenFace" || mf.name == "Coffee_ScreenFace" || mf.name == "Storage_ExitFace"
                || mf.name == "Vend_Panel" || mf.name == "Vend_Tube" || mf.name == "Vend_Drink" || mf.name == "Vend_Tag" || mf.name == "Vend_Button")   // 자판기 진열창 (12-12)
            {
                var glow = mf.GetComponent<Renderer>();
                if (glow != null && glow.sharedMaterial != null) { glow.sharedMaterial.EnableKeyword("_EMISSION"); glow.sharedMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            }
            if (!mf.name.StartsWith("Product")) continue;
            string key = mf.transform.parent.name + "/" + (mf.name == "Product_N" ? "N" : "P");
            List<Renderer> list;
            if (!shelfFaces.TryGetValue(key, out list)) shelfFaces[key] = list = new List<Renderer>();
            list.Add(mf.GetComponent<Renderer>());
        }
        // 출입문 자리는 비어 있어서 밖으로 나가지 않게 막는다.
        var door = new GameObject("Door_Blocker");
        door.transform.SetParent(storeRoot, false);
        door.transform.position = new Vector3(0, 1.2f, StoreLayout.FrontZ);
        door.AddComponent<BoxCollider>().size = new Vector3(1.6f, 2.4f, 0.3f);
        SetupWalkIn();   // StoreWorld.WalkIn.cs
        SetupStorage();  // StoreWorld.Storage.cs
    }

    // 앞벽 밑단(높이 30cm)이 한 장으로 출입구까지 가로질러 있었다: 드나드는 사람마다 다리가 그 턱을 뚫고 지나갔다 (12-13 봇).
    // SceneBuilder·StoreExtras 는 이제 문 자리를 비우고 짓는다. 그 전에 지은 장면이면 여기서 같은 치수로 고친다.
    // 장면 상자의 크기는 메시에 구워져 있어(localScale 은 1) bounds 로 재고, 줄이는 대신 감추고 새 상자를 세운다.
    void OpenDoorway()
    {
        Renderer sill = null, steel = null;
        var feet = new List<Renderer>();
        foreach (var r in storeRoot.GetComponentsInChildren<MeshRenderer>())
        {
            if (r.name == "Front_Bottom" && r.bounds.size.x > StoreLayout.HalfWidth * 1.5f) sill = r;
            if (r.name == "Door_LeafRail" && r.bounds.size.y < 0.2f && r.bounds.center.y < 1f) feet.Add(r);
            if (r.name == "Door_Frame_L" || r.name == "Door_Frame_R") feet.Add(r);
            if (r.name == "Door_LeafRail") steel = r;
        }
        if (sill == null) return;
        float inner = StoreLayout.DoorSillX, w = StoreLayout.HalfWidth - inner;
        var at = sill.bounds.center;
        var size = sill.bounds.size;
        foreach (float sx in new[] { -1f, 1f }) WallBox("Front_Bottom", new Vector3(sx * (inner + w / 2f), at.y, at.z), new Vector3(w, size.y, size.z), sill);
        WallBox("Door_Sill", new Vector3(0f, 0.006f, at.z), new Vector3(inner * 2f, 0.012f, size.z), steel != null ? steel : sill);   // 문지방: 바닥에 붙은 쇠판
        sill.gameObject.SetActive(false);
        // 턱에 맞춰 떠 있던 문설주와 문짝 아랫단을 바닥까지
        foreach (var r in feet)
        {
            var box = r.bounds;
            WallBox(r.name, new Vector3(box.center.x, (box.min.y + 0.03f) / 2f, box.center.z), new Vector3(box.size.x, box.min.y - 0.03f, box.size.z), r);
        }
    }

    // 바닥에 놓인 무릎 높이 소품(골판지 상자, 우유 상자, 쓰레기봉투) 위로 올라서지 않게 (BodyWall, StoreWorld.Chores.cs)
    static void LowProp(MeshFilter mf)
    {
        var r = mf.GetComponent<Renderer>();
        if (r == null || !mf.transform.root.name.StartsWith("Store") || !mf.name.StartsWith("Prop_") && (mf.transform.parent == null || !mf.transform.parent.name.StartsWith("Prop_"))) return;
        var b = r.bounds;
        if (b.min.y > 0.1f || b.max.y < 0.16f || b.max.y > 0.75f) return;
        var go = new GameObject("Body_Wall") { layer = 2 };
        go.transform.SetParent(mf.transform.parent, false);
        go.transform.SetPositionAndRotation(new Vector3(b.center.x, b.min.y + 0.4f, b.center.z), Quaternion.identity);
        var size = go.transform.lossyScale;
        go.AddComponent<BoxCollider>().size = new Vector3(b.size.x * 0.86f / size.x, 0.8f / size.y, b.size.z * 0.86f / size.z);   // 비스듬히 놓인 것의 네모난 둘레보다 조금 작게
    }

    void WallBox(string name, Vector3 at, Vector3 size, Renderer like)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.layer = like.gameObject.layer;
        go.transform.SetParent(storeRoot, false);
        go.transform.position = at;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = like.sharedMaterial;
    }

    // ------------------------------------------------------------ 순찰 시작·끝

    // outside: 매장 밖 바깥 순찰 (출입문 밖에서 시작, 손전등, 짙은 안개 — StoreWorld.Outside)
    // returning: 어제 놓친 이상현상 종류. 순찰을 시작하는 곳에서 가장 가까운 자리에, 조금 더 심하게 나온다 (PickSpot, Docs/RULES.md 10-1).
    public void BeginPatrol(IList<string> kinds, bool outside = false, ICollection<string> returning = null)
    {
        returningKinds.Clear();
        if (returning != null) returningKinds.UnionWith(returning);
        ClearQueue();
        ClearCustomer();
        ClearLeavers();
        StowDelivery();       // 서명한 입고 상자는 계산대 뒤 바닥으로. 나가던 기사를 치운 뒤에 (수레도 같이 치운다)
        OpenSignedExtra();    // 받아 둔 '송장에 없는 상자'는 뜯겨 비어 있다 (StoreWorld.Delivery.cs)
        ClearFootprints();
        Remove(ref lurker);   // 순찰의 '통로에 선 사람'과 헷갈리지 않게
        var main = Camera.main;
        if (main == null) return;
        counterPos = main.transform.position;
        counterRot = main.transform.rotation;
        var look = main.GetComponent<CounterCamera>();
        if (look != null) look.enabled = false;

        EnsureWalker(main);
        walker.enabled = true;
        patrolYaw = main.transform.eulerAngles.y;
        patrolPitch = 0;
        fallSpeed = walked = 0;
        aimLabel = null;
        where.Clear();
        usedFaces.Clear();
        BodiesNewWalk();
        if (outside) EnterOutside(main.transform);
        foreach (var k in kinds) Activate(k);
        patrolling = patrolInput = true;
    }

    // 걷기용 충돌체 (순찰과 손님 부탁의 창고 왕복이 같이 쓴다)
    void EnsureWalker(Camera main)
    {
        walker = main.GetComponent<CharacterController>();
        if (walker != null) return;
        walker = main.gameObject.AddComponent<CharacterController>();
        walker.height = 1.7f;
        walker.radius = 0.25f;
        walker.stepOffset = 0.16f;   // 연석(14cm)까지만 넘는다: 바닥의 상자·담배 상자 위로 올라서지 않게
        WalkerUpright();   // 눈높이 1.62m, 발이 바닥
    }

    // 걷기 충돌체는 고개와 상관없이 늘 눈 바로 아래에 곧게 선다. 카메라에 붙어 있어 가운데(center)도 고개를 따라 돌았다:
    // 아래를 내려다보면 충돌체가 눈보다 최대 67cm 뒤로 밀려, 그만큼 벽·계산대·진열대 속으로 눈이 들어갔다 (12-13 "관통").
    void WalkerUpright()
    {
        if (walker == null) return;
        var c = Quaternion.Inverse(walker.transform.rotation) * new Vector3(0f, -0.77f + fpCrouch * 0.5f, 0f);
        if ((walker.center - c).sqrMagnitude > 1e-10f) walker.center = c;
    }

    // 걷기 충돌체를 움직인다 (벽·물건에 막힌다)
    void MoveWalker(Vector3 d)
    {
        WalkerUpright();
        walker.Move(KeepOffBodies(d));   // 사람·형체·차를 뚫고 지나가지 않는다 (StoreWorld.Bodies.cs)
    }

    // 순찰을 끝낸다. 찾지 못한 이상현상 종류를 돌려준다.
    public List<string> EndPatrol()
    {
        EndCatchScene();   // 붙잡혀 끝났으면 그 모습을 치운다 (StoreWorld.Catch.cs)
        EndFadingFigures();   // 신고해 사라지던 사람 형체 (StoreWorld.FigureFade.cs)
        var missed = new List<string>(anomalies.Keys);
        foreach (var k in missed) Deactivate(k);
        EndChores();
        EndScares();
        patrolling = false;
        aimLabel = null;
        if (outsideMode) ExitOutside();
        if (walker != null) walker.enabled = false;
        var main = Camera.main;
        if (main != null)
        {
            main.transform.SetPositionAndRotation(counterPos, counterRot);
            var look = main.GetComponent<CounterCamera>();
            if (look != null) look.enabled = true;
        }
        if (clerk != null) clerk.position = new Vector3(counterPos.x, 0, counterPos.z);
        SetSpeed(clerk, 0f);
        return missed;
    }

    // 겨눈 곳을 신고한다. 이상현상이면 그 종류, 멀쩡한 물체면 "", 가까이 아무것도 없으면 null.
    public string Report(out string label)
    {
        string spot;
        return Report(out label, out spot, false);
    }

    // keep: 맞게 신고해도 이상현상을 그대로 둔다 (4일차부터 신고는 기록만 된다, RunRules.BlindReports).
    //       맞서는 것(RunRules.VanishOnReport: 등 뒤의 형체·뛰어오는 사람·워크인 너머 사람)은 그래도 사라진다.
    // spot: 같은 곳을 두 번 신고했는지 알아보는 열쇠 (이상현상은 그 종류, 멀쩡한 물체는 이름과 1.2m 칸)
    public string Report(out string label, out string spot, bool keep)
    {
        label = null; spot = null;
        if (!patrolling) return null;
        var aim = Aim();
        label = aim.label;
        if (aim.kind != null)
        {
            spot = aim.kind;
            if (!keep || RunRules.VanishOnReport(aim.kind))
            {
                if (FadesOnReport(aim.kind)) DeactivateFading(aim.kind);   // 사람 형체는 다가오다 서서히 사라진다 (StoreWorld.FigureFade.cs)
                else Deactivate(aim.kind);
            }
            return aim.kind;
        }
        if (!aim.solid) return null;
        spot = aim.label + "@" + Mathf.RoundToInt(aim.point.x / 1.2f) + "," + Mathf.RoundToInt(aim.point.y / 1.2f) + "," + Mathf.RoundToInt(aim.point.z / 1.2f);
        return "";
    }

    // 조준 보조: 굵은 광선으로 가장 가까운 매장 물체를 잡는다.
    // 이상현상 판정 영역이 그 물체와 거의 같은 거리(0.35m 안)에 있으면 그 이상현상을 겨눈 것으로 본다.
    Aimed Aim()
    {
        var result = new Aimed();
        var main = Camera.main;
        if (main == null) return result;
        // Ignore Raycast 층(바깥의 보이지 않는 벽)은 겨누지 않는다
        var hits = Physics.SphereCastAll(new Ray(main.transform.position, main.transform.forward), AimRadius, ReportRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        float solid = float.MaxValue;
        Collider solidCol = null;
        foreach (var h in hits)
            if (!h.collider.isTrigger && h.collider != walker && h.distance < solid) { solid = h.distance; solidCol = h.collider; }
        float best = float.MaxValue;
        foreach (var h in hits)
        {
            KeyValuePair<string, string> info;
            if (!h.collider.isTrigger || !targetInfo.TryGetValue(h.collider, out info)) continue;
            if (h.distance <= solid + 0.35f && h.distance < best)
            {
                best = h.distance;
                result.kind = info.Key;
                result.label = info.Value;
            }
        }
        if (solidCol != null) result.point = main.transform.position + main.transform.forward * solid;
        if (result.kind == null && solidCol != null)
        {
            result.solid = true;
            result.label = ObjectLabel(solidCol.transform);
        }
        else if (result.kind != null && HiddenLabel(result.label))
            result.label = solidCol != null ? ObjectLabel(solidCol.transform) : null;   // 사람 형체는 이름으로 알려 주지 않는다: 뒤에 있는 물체 이름을 보여 준다
        return result;
    }

    // 조준 보조가 그대로 보여 주면 정답을 알려 주는 이름 (어두운 곳의 사람 형체·어둠 속 눈). 12-06 평가
    static bool HiddenLabel(string label)
    {
        label = Lang.Ko(label);
        return label == "사람" || label == "냉장고 너머 사람" || label == "어둠 속";   // lang:ko
    }

    // 매장 물체 이름 (조준 보조에 보여 준다)
    static string ObjectLabel(Transform t)
    {
        for (; t != null; t = t.parent)
        {
            string n = t.name;
            if (n.StartsWith("Tube")) return Lang.T("형광등");
            if (n.StartsWith("Fridge")) return Lang.T("냉장고");
            if (n.StartsWith("Counter_Rack")) return Lang.T("껌·사탕 진열대");
            if (n.StartsWith("Hotwater")) return Lang.T("온수기·전자레인지");
            if (n.StartsWith("Freezer")) return Lang.T("아이스크림 냉동고");
            if (n.StartsWith("Fresh")) return Lang.T("도시락 냉장고");
            if (n.StartsWith("Magazine")) return Lang.T("신문 진열대");
            if (n.StartsWith("Eat_")) return Lang.T("취식대");
            if (n.StartsWith("Steamer")) return Lang.T("호빵 찜기");
            if (n.StartsWith("Coffee")) return Lang.T("원두커피 기계");
            if (n.StartsWith("Promo_")) return Lang.T("행사 안내판");
            if (n.StartsWith("Atm")) return Lang.T("현금인출기");
            if (n.StartsWith("Umbrella_")) return Lang.T("우산꽂이");
            if (n.StartsWith("Shelf") || n.StartsWith("Product")) return Lang.T("진열대");
            if (n.StartsWith("Counter_Bell")) return Lang.T("호출벨");
            if (n.StartsWith("Counter") || n == "Register") return Lang.T("계산대");
            if (n == "Phone") return Lang.T("전화기");
            if (n.StartsWith("Monitor")) return Lang.T("CCTV 모니터");
            if (n.StartsWith("Glass") || n.StartsWith("Front")) return Lang.T("유리창");
            if (n.StartsWith("Door")) return Lang.T("출입문");
            if (n.StartsWith("WalkIn") || n.StartsWith("Props_WalkIn") || n.StartsWith("Prop_WalkIn")) return Lang.T("워크인 냉장고");
            if (n.StartsWith("Building_WalkIn") || n.StartsWith("Alley_Condenser")) return Lang.T("냉장실 별채");
            if (n == "Ceiling") return Lang.T("천장");
            if (n == "Floor") return Lang.T("바닥");
            if (n.StartsWith("Storage_Door") || n.StartsWith("Storage_Handle") || n.StartsWith("Storage_Sign") || n.StartsWith("Storage_Exit") || n == "Storage_Blocker") return Lang.T("창고 문");
            if (n.StartsWith("Storage") || n.StartsWith("Prop_Storage") || n.StartsWith("Chore_CupCase") || n.StartsWith("Chore_WaterPack")) return Lang.T("창고");
            if (n.StartsWith("Cigarette")) return Lang.T("담배 진열장");
            if (n == "Wall_Clock") return Lang.T("벽시계");
            if (n.StartsWith("CCTV")) return Lang.T("CCTV 카메라");
            if (n.StartsWith("Wall")) return Lang.T("벽");
            string outside = OutsideLabel(n);
            if (outside != null) return outside;
        }
        return Lang.T("물건");
    }

    void UpdatePatrol()
    {
        if (!patrolling || walker == null || !walker.enabled) return;
        var t = walker.transform;
        if (patrolInput && (MouseLook || Input.GetMouseButton(1)))
        {
            patrolYaw += Input.GetAxis("Mouse X") * LookSpeed * GameSettings.LookSens;
            patrolPitch = Mathf.Clamp(patrolPitch - Input.GetAxis("Mouse Y") * LookSpeed * GameSettings.LookSens, -60f, 60f);
        }
        UpdateGaze(t.position);   // 일어나는 일 쪽으로 (StoreWorld.Gaze.cs)
        t.rotation = Quaternion.Euler(patrolPitch, patrolYaw, 0);

        var move = Vector3.zero;
        bool run = patrolInput && Input.GetKey(KeyCode.LeftShift);
        if (patrolInput)
        {
            var input = new Vector3(Input.GetAxisRaw("Horizontal"), 0, Input.GetAxisRaw("Vertical"));
            if (input.sqrMagnitude > 1f) input.Normalize();
            move = Quaternion.Euler(0, patrolYaw, 0) * input * (run ? RunSpeed : WalkSpeed);
        }
        fallSpeed = walker.isGrounded ? -1f : fallSpeed - 9.8f * Time.deltaTime;
        var before = t.position;
        MoveWalker((move + Vector3.up * fallSpeed) * Time.deltaTime);
        var d = t.position - before;
        d.y = 0;
        walked += d.magnitude;
        if (walked >= (run ? StepLength * 1.7f : StepLength))   // 뛸 때는 보폭이 넓다
        {
            walked = 0;
            playerStep ^= 1;
            PlayFoot("casual", t.position, run ? 0.6f : 0.42f);   // 점원의 운동화
            if (outsideMode) ScarePlayerStep(t.position);         // 따라오는 발소리 (StoreWorld.Scares.cs)
        }
        if (outsideMode) UpdateOutside();
        // CCTV 속 점원도 나를 따라 걷고 뛴다 (공포 연출 cctv_me 동안은 아니다, StoreWorld.SetPieceMore.cs).
        if (clerk != null && !clerkHeld)
        {
            clerk.position = new Vector3(t.position.x, 0, t.position.z);
            clerkPace = Mathf.MoveTowards(clerkPace, Time.deltaTime > 0f ? d.magnitude / Time.deltaTime : 0f, 9f * Time.deltaTime);
            SetSpeed(clerk, clerkPace < 0.1f ? 0f : clerkPace);
        }
        aimLabel = Aim().label;
        UpdateChoreAim();   // 잡무 자리 (StoreWorld.Chores.cs)
        UpdateWalkIn(t.position);   // 비닐 커튼 (StoreWorld.WalkIn.cs)
        UpdateWalkInWatcher(t.position);   // 들여다보는 사람이 안 보는 사이 옮긴다 (StoreWorld.WalkIn.cs)
        UpdateStorage(t.position);         // 창고 형광등, 구석의 사람 (StoreWorld.Storage.cs)
        UpdateStalker();            // 등 뒤의 형체 (StoreWorld.Stalker.cs)
        UpdateCreeper();            // 일하는 동안 다가오는 것 (StoreWorld.Creeper.cs)
        UpdateStalkerDim();         // 형체가 서 있는 통로의 형광등 (StoreWorld.StalkerDim.cs)
        UpdateScares(t.position);   // 가끔 놀라는 일 (StoreWorld.Scares.cs)
    }

    // ------------------------------------------------------------ 이상현상

    // 이상현상마다 위치·모습을 매번 무작위로 고른다. where 는 정산에 보여 줄 위치 설명.
    void Activate(string kind)
    {
        if (anomalies.ContainsKey(kind) || storeRoot == null) return;
        var a = new Anomaly();
        anomalies[kind] = a;
        var root = new GameObject("Anomaly_" + kind).transform;
        a.spawned.Add(root.gameObject);
        float lx = StoreLayout.LeftAisleX, rx = StoreLayout.RightAisleX, front = StoreLayout.FrontZ;

        switch (kind)
        {
            case "light_off":       // 매장 형광등 하나가 꺼짐
            {
                int nl = Mathf.Min(lights.Length, lightTubes.Length);
                int i = 1 + PickSpot(kind, nl - 1, j => lightTubes[j + 1] != null ? lightTubes[j + 1].bounds.center : Vector3.one * 999f);   // [0] 계산대 등은 빼고 매장 등 중 하나
                offLight = i;
                SetLights(1f);
                a.undo = () => { offLight = -1; SetLights(1f); };
                if (lightTubes[i] != null)
                {
                    Target(kind, a, root, lightTubes[i].bounds.center, TubeBox(lightTubes[i]), Lang.T("형광등"));
                    where[kind] = Lang.F("{0} 천장", Area(lightTubes[i].bounds.center));
                }
                break;
            }

            case "fridge_open":     // 냉장고 문 하나가 열려 있음 (여섯 칸 중 하나)
            {
                float fx = StoreLayout.FridgeFrontX;
                System.Func<int, float> hinge = j => StoreLayout.FridgeCenter.z - StoreLayout.FridgeLength / 2f + 0.1f + 1.1f * j;
                int k = PickSpot(kind, 6, j => new Vector3(fx, 0, hinge(j)));
                float hz = hinge(k);   // 경첩
                SetFridgeDoor(k, Returning(kind) ? 88f : Random.Range(58f, 78f));   // 어제 놓쳤으면 활짝
                a.undo = () => SetFridgeDoor(k, 0f);
                var cold = new GameObject("ColdLight").AddComponent<Light>();
                cold.transform.SetParent(root, false);
                cold.transform.position = new Vector3(fx - 0.4f, 0.8f, hz + 0.4f);
                cold.type = LightType.Point;
                cold.color = new Color(0.6f, 0.85f, 1f);
                cold.intensity = 3f;
                cold.range = 2.5f;
                Target(kind, a, root, new Vector3(fx - 0.35f, 1.1f, hz + 0.4f), new Vector3(1.3f, 2.0f, 1.4f), Lang.T("냉장고"));
                where[kind] = Lang.F("냉장고 {0}번째 칸 (계산대 쪽부터)", (k + 1));
                break;
            }

            case "counter_object":  // 계산대 위에 낯선 물건 (우산 / 검은 장갑 / 낡은 인형 / 젖은 모자)
            {
                // 12-12 (사용자: "계산대에 수상한 물건이 놓일 때 다른 물건과 겹친다"): 자리·각도를 아무렇게나 고르니 60cm 우산이 카드 단말기·동전 받침을
                // 가로질렀다. 이제 놓아 본 뒤 계산대 위 물건(단말기·받침·스캐너·포스기·모니터 기둥·라이터·모금함·전선…)과 겹치면 다시 고른다.
                // 우산은 계산대 손님 쪽 모서리를 따라 눕힌다 (비스듬하면 어디에도 안 들어간다).
                int pick = Random.Range(0, 4);
                var blockers = CounterBlockers();
                Vector3 pos = Vector3.zero;
                string thing = null;
                for (int tryN = 0; ; tryN++)
                {
                    bool leftEnd = tryN >= 30 || Random.value < 0.35f;   // 계산대 왼쪽 끝 (CCTV 모니터·전화기 왼쪽) 또는 손님 물건 자리
                    pos = leftEnd ? new Vector3(Random.Range(-1.15f, -0.98f), 0.98f, Random.Range(0.02f, 0.30f)) : new Vector3(Random.Range(-0.28f, 0.42f), 0.98f, Random.Range(0.05f, 0.35f));
                    float yaw = Random.Range(0f, 180f);
                    if (pick == 0) { yaw = (Random.value < 0.5f ? 0f : 180f) + Random.Range(-8f, 8f); pos.z = Random.Range(0.30f, 0.44f); if (leftEnd) pos.x = Random.Range(-1.0f, -0.88f); }
                    var holder = new GameObject("CounterThing").transform;
                    holder.SetParent(root, false);
                    switch (pick)
                    {
                        case 0:
                            thing = Lang.T("검은 우산");
                            Thing(holder, pos, Quaternion.Euler(0, yaw, 90f), new Color(0.06f, 0.06f, 0.07f), 0.004f, -0.30f, 0.004f, -0.24f, 0.012f, -0.22f, 0.020f, -0.05f, 0.026f, 0.12f, 0.020f, 0.24f, 0.007f, 0.27f, 0.005f, 0.31f, 0.0f, 0.315f);   // 접은 천
                            Thing(holder, pos + Quaternion.Euler(0, yaw, 0) * new Vector3(0.28f, 0.0f, 0.0f), Quaternion.Euler(0, yaw, 90f), new Color(0.24f, 0.13f, 0.07f), 0f, -0.055f, 0.013f, -0.05f, 0.014f, 0.0f, 0.011f, 0.05f, 0f, 0.052f);                          // 손잡이
                            break;
                        case 1:
                            thing = Lang.T("검은 장갑 한 짝");
                            var glove = new Color(0.05f, 0.05f, 0.05f);
                            var gr = Quaternion.Euler(0, yaw, 0);
                            Thing(holder, pos + gr * new Vector3(0, 0, -0.09f), gr * Quaternion.Euler(90f, 0, 0), glove, 0f, 0f, 0.030f, 0.004f, 0.034f, 0.03f, 0.038f, 0.08f, 0.041f, 0.12f, 0.034f, 0.15f, 0f, 0.16f).localScale = new Vector3(1f, 1f, 0.42f);
                            for (int f = 0; f < 4; f++)
                                Thing(holder, pos + gr * new Vector3(-0.030f + f * 0.020f, -0.002f, 0.045f - Mathf.Abs(f - 1.4f) * 0.006f), gr * Quaternion.Euler(86f, (f - 1.5f) * 7f, 0), glove, 0f, 0f, 0.0095f, 0.003f, 0.0098f, 0.03f, 0.0088f, 0.058f, 0.005f, 0.068f, 0f, 0.070f);
                            Thing(holder, pos + gr * new Vector3(0.036f, -0.002f, -0.005f), gr * Quaternion.Euler(86f, 48f, 0), glove, 0f, 0f, 0.011f, 0.004f, 0.0112f, 0.03f, 0.0095f, 0.052f, 0f, 0.060f);
                            break;
                        case 2:
                            thing = Lang.T("낡은 인형");
                            var dr = Quaternion.Euler(0, yaw, 0);
                            var cloth = new Color(0.46f, 0.13f, 0.11f); var skin = new Color(0.74f, 0.66f, 0.56f);
                            Thing(holder, pos - Vector3.up * 0.02f, dr, cloth, 0f, 0f, 0.052f, 0.002f, 0.056f, 0.010f, 0.046f, 0.045f, 0.034f, 0.085f, 0.024f, 0.108f, 0.016f, 0.116f, 0f, 0.118f);                                   // 치마·몸
                            Thing(holder, pos + Vector3.up * 0.090f, dr * Quaternion.Euler(0, 0, 7f), skin, 0f, 0f, 0.016f, 0.004f, 0.030f, 0.020f, 0.036f, 0.042f, 0.034f, 0.062f, 0.022f, 0.080f, 0f, 0.086f);                          // 머리 (기울었다)
                            Thing(holder, pos + Vector3.up * 0.118f + dr * Vector3.back * 0.004f, dr * Quaternion.Euler(-10f, 0, 7f), new Color(0.10f, 0.07f, 0.05f), 0.034f, 0.0f, 0.040f, 0.018f, 0.039f, 0.036f, 0.028f, 0.056f, 0f, 0.064f);   // 머리카락
                            foreach (float sd in new[] { -1f, 1f })
                            {
                                Thing(holder, pos + Vector3.up * 0.078f + dr * new Vector3(sd * 0.026f, 0, 0), dr * Quaternion.Euler(0, 0, sd * -138f), cloth, 0f, 0f, 0.010f, 0.003f, 0.011f, 0.03f, 0.009f, 0.058f, 0f, 0.064f);
                                Thing(holder, pos + Vector3.up * 0.133f + dr * new Vector3(sd * 0.012f, 0, 0.0335f), dr, Color.black, 0f, -0.004f, 0.0035f, -0.002f, 0.0035f, 0.002f, 0f, 0.004f);
                            }
                            break;
                        default:
                            thing = Lang.T("젖은 모자");
                            Thing(holder, pos - Vector3.up * 0.018f, Quaternion.Euler(1.5f, yaw, 2f), new Color(0.10f, 0.12f, 0.145f), 0f, 0.008f, 0.084f, 0.004f, 0.150f, 0.0f, 0.153f, 0.004f, 0.150f, 0.008f, 0.092f, 0.013f, 0.086f, 0.03f, 0.084f, 0.075f, 0.074f, 0.100f, 0.040f, 0.108f, 0f, 0.104f);
                            break;
                    }
                    if (tryN >= 40 || !Overlaps(holder, blockers)) break;
                    foreach (var mf in holder.GetComponentsInChildren<MeshFilter>()) Destroy(mf.sharedMesh);   // Thing 이 새로 만든 메시
                    DestroyImmediate(holder.gameObject);
                }
                Target(kind, a, root, pos + new Vector3(0, 0.05f, 0), new Vector3(0.8f, 0.3f, 0.6f), Lang.T("계산대"));
                where[kind] = Lang.F("계산대 위 ({0})", thing);
                break;
            }

            case "standing_figure": // 손님이 없는데 통로에 누군가 서 있음 (자리·방향이 매번 다르다)
            {
                float li = StoreLayout.LeftInnerAisleX, ri = StoreLayout.RightInnerAisleX;   // 12-14: 곤돌라 사이 안쪽 통로도
                var spots = new[] { new Vector3(lx, 0, 7.8f), new Vector3(rx, 0, 7.8f), new Vector3(lx, 0, 3.0f), new Vector3(rx, 0, 3.4f), new Vector3(-1.2f, 0, 8.9f), new Vector3(li, 0, 6.2f), new Vector3(ri, 0, 4.6f) };
                var p = spots[PickSpot(kind, spots.Length, j => spots[j])];
                var yaws = new[] { -90f, 90f, 180f, 0f };
                Figure(root, p, Returning(kind) ? YawToStart(p) : yaws[Random.Range(0, yaws.Length)], new Color(0.18f, 0.2f, 0.24f), 0);   // 어제 놓쳤으면 계산대 쪽을 보고 있다
                Target(kind, a, root, p + new Vector3(0, 0.95f, 0), new Vector3(0.8f, 1.9f, 0.8f), Lang.T("사람"));
                where[kind] = Area(p);
                break;
            }

            case "products_reversed": // 진열대 한 면의 상품이 전부 뒤로 돌아섬 (뒷면만 보인다)
            {
                string face = PickFace(kind);
                var items = ShelfFaceByKey(face);
                var back = new MaterialPropertyBlock();
                back.SetColor("_BaseColor", new Color(0.72f, 0.7f, 0.66f));
                back.SetColor("_Color", new Color(0.72f, 0.7f, 0.66f));
                back.SetTexture("_BaseMap", Texture2D.whiteTexture);   // 포장 그림이 사라지고 민무늬 뒷면만 보인다
                foreach (var r in items) r.SetPropertyBlock(back);
                a.undo = () => { var clear = new MaterialPropertyBlock(); foreach (var r in items) r.SetPropertyBlock(clear); };
                FaceTarget(kind, a, root, face);
                where[kind] = FaceWhere(face);
                break;
            }

            case "wet_footprints":  // 아무도 들어오지 않았는데 젖은 발자국이 이어지다 끊김 (끝나는 곳이 매번 다르다)
            {
                var from = new Vector3(Random.Range(-0.4f, 0.4f), 0, front - 0.4f);
                var ends = new[] { new Vector3(lx, 0, front - 0.8f), new Vector3(rx, 0, front - 0.8f), new Vector3(Random.Range(-1.0f, 1.0f), 0, Random.Range(4.5f, 7.5f)) };
                var to = Returning(kind)
                    ? new Vector3(Random.Range(-0.3f, 0.3f), 0, 1.3f)   // 어제 놓쳤으면 계산대 바로 앞까지 온다
                    : ends[Random.Range(0, ends.Length)];
                int n = Mathf.Max(5, Mathf.RoundToInt(Vector3.Distance(from, to) / 0.45f));
                var dir = (to - from).normalized;
                for (int i = 0; i < n; i++)
                {
                    var p = Vector3.Lerp(from, to, i / (float)(n - 1)) + Vector3.Cross(Vector3.up, dir) * (i % 2 == 0 ? -0.12f : 0.12f);
                    Print(root, "bare", new Vector3(p.x, 0.005f, p.z), Quaternion.Euler(0, i % 2 == 0 ? -7f : 7f, 0) * dir, i % 2 == 0, 1f);   // 젖은 맨발 자국
                }
                var mid = (from + to) / 2f;
                var tgt = Target(kind, a, root, new Vector3(mid.x, 0.1f, mid.z), new Vector3(0.6f, 0.3f, Vector3.Distance(from, to) + 0.6f), Lang.T("바닥"));
                tgt.transform.rotation = Quaternion.LookRotation(dir);
                where[kind] = Lang.F("출입문에서 {0}까지", Area(to));
                break;
            }

            case "unseen_steps":    // 아무도 없는데 구두 소리와 함께 발자국이 하나씩 찍혀 나간다 (StoreWorld.UnseenSteps.cs)
                UnseenSteps(a, root, kind);
                break;

            case "phone_off_hook":  // 전화 수화기가 내려가 있음
                if (phone != null)
                {
                    HandsetOff(true);   // StoreWorld.Phone.cs
                    a.undo = () => HandsetOff(false);
                    Target(kind, a, root, phone.position, new Vector3(0.6f, 0.4f, 0.5f), Lang.T("전화기"));
                    where[kind] = Lang.T("계산대 전화기");
                }
                break;

            case "clock_backward":  // 벽시계 초침이 거꾸로 돔
                clockReverse = true;
                a.undo = () => clockReverse = false;
                Target(kind, a, root, StoreLayout.Clock, new Vector3(0.8f, 0.8f, 0.3f), Lang.T("벽시계"));
                where[kind] = Lang.T("출입문 위 벽시계");
                break;

            case "cctv_figure":     // CCTV 화면에만 보이는 사람 (실제 매장엔 없다). CCTV 에 비치는 자리 중 하나
            {
                var spots = new[] { new Vector3(rx, 0, 7.6f), new Vector3(StoreLayout.RightInnerAisleX, 0, 4.2f), new Vector3(0.6f, 0, 6.5f), new Vector3(-0.6f, 0, 3.2f) };
                var p = Returning(kind) ? new Vector3(0.4f, 0, 1.1f) : spots[Random.Range(0, spots.Length)];   // 어제 놓쳤으면 계산대 바로 앞에 비친다
                Figure(root, p, Returning(kind) ? YawToStart(p) : Random.Range(150f, 210f), new Color(0.1f, 0.1f, 0.12f), OnlyCctvLayer);
                if (cctvMonitor != null) Target(kind, a, root, cctvMonitor.bounds.center, cctvMonitor.bounds.size + new Vector3(0.15f, 0.15f, 0.15f), Lang.T("CCTV 모니터"));
                where[kind] = Lang.F("CCTV 화면 속 {0}", Area(p));
                break;
            }

            case "handprints":      // 유리창 안쪽에 손바닥 자국 (왼쪽 또는 오른쪽 유리창)
            {
                float side = Random.value < 0.5f ? -1f : 1f;
                int n = Returning(kind) ? Random.Range(16, 22) : Random.Range(5, 11);   // 어제 놓쳤으면 유리창을 뒤덮는다
                for (int i = 0; i < n; i++)
                {
                    var hp = new Vector3(side * Random.Range(1.2f, StoreLayout.HalfWidth - 0.4f), Random.Range(0.8f, 2.2f), front - 0.02f);
                    var hand = Part(PrimitiveType.Quad, root, hp, new Vector3(0.16f, 0.2f, 1f), itemMaterial, new Color(0.85f, 0.85f, 0.82f));
                    hand.transform.rotation = Quaternion.Euler(0, 0, Random.Range(-20f, 20f));
                }
                float cx = side * (0.75f + (StoreLayout.HalfWidth - 0.75f) / 2f);
                Target(kind, a, root, new Vector3(cx, 1.45f, front - 0.05f), new Vector3(StoreLayout.HalfWidth - 0.75f, 2.3f, 0.3f), Lang.T("유리창"));
                where[kind] = side < 0 ? Lang.T("왼쪽 유리창") : Lang.T("오른쪽 유리창");
                break;
            }

            case "empty_shelf":     // 진열대 한 면이 텅 빔
            {
                string face = PickFace(kind);
                var items = ShelfFaceByKey(face);
                foreach (var r in items) r.enabled = false;
                a.undo = () => { foreach (var r in items) r.enabled = true; };
                FaceTarget(kind, a, root, face);
                where[kind] = FaceWhere(face);
                break;
            }

            case "ceiling_stain":   // 천장에 검은 얼룩 (통로 위 어딘가)
            {
                var xs = StoreLayout.AisleXs;
                bool back = Returning(kind);   // 어제 놓쳤으면 계산대 바로 앞 천장에, 더 크게 번져 있다
                var p = back ? new Vector3(0f, StoreLayout.Height - 0.005f, 1.6f) : new Vector3(xs[Random.Range(0, xs.Length)], StoreLayout.Height - 0.005f, Random.Range(2.5f, 8.5f));
                var stain = Part(PrimitiveType.Quad, root, p, back ? new Vector3(Random.Range(1.5f, 1.8f), Random.Range(1.1f, 1.3f), 1f) : new Vector3(Random.Range(0.8f, 1.5f), Random.Range(0.6f, 1.1f), 1f), itemMaterial, new Color(0.12f, 0.09f, 0.07f));
                stain.transform.rotation = Quaternion.Euler(-90f, Random.Range(0f, 180f), 0);
                Target(kind, a, root, p + new Vector3(0, -0.1f, 0), back ? new Vector3(2.0f, 0.3f, 1.9f) : new Vector3(1.6f, 0.3f, 1.6f), Lang.T("천장"));
                where[kind] = Lang.F("{0} 천장", Area(p));
                break;
            }

            case "storage_door_open": // 닫혀 있어야 할 창고 문이 열려 있고 안쪽이 새카맣다
                if (storageDoor != null)
                {
                    var pos = storageDoor.position;
                    var rot = storageDoor.rotation;
                    storageDoor.RotateAround(pos + new Vector3(0, 0, 0.5f), Vector3.up, Returning(kind) ? -95f : -Random.Range(35f, 80f));   // 어제 놓쳤으면 활짝
                    var dark = Part(PrimitiveType.Quad, root, new Vector3(-StoreLayout.HalfWidth + 0.01f, pos.y, pos.z), new Vector3(1.0f, 2.1f, 1f), itemMaterial, Color.black);
                    dark.transform.rotation = Quaternion.Euler(0, -90f, 0);
                    a.undo = () => { storageDoor.SetPositionAndRotation(pos, rot); };
                    Target(kind, a, root, pos + new Vector3(0.35f, 0, 0), new Vector3(0.9f, 2.2f, 1.4f), Lang.T("창고 문"));
                    where[kind] = Lang.T("왼쪽 안쪽 창고 문");
                }
                break;

            default:
                if (!ActivateChoreOdd(kind, a, root) && !ActivateOutside(kind, a, root)) Debug.LogWarning("알 수 없는 이상현상: " + kind);   // 잡무의 이상 변형 (StoreWorld.Chores.cs)
                break;
        }
    }

    // 검사용 (PatrolCheck): 켜진 이상현상의 판정 영역 중심, 그리고 신고하지 않고 지금 겨눈 이상현상
    public List<KeyValuePair<string, Vector3>> DebugTargets()
    {
        var list = new List<KeyValuePair<string, Vector3>>();
        foreach (var kv in anomalies)
            foreach (var c in kv.Value.targets) list.Add(new KeyValuePair<string, Vector3>(kv.Key, c.bounds.center));
        return list;
    }

    public string DebugAimKind() { return Aim().kind; }

    // 정산에 보여 줄 이상현상 위치 (이번 순찰에 나온 것)
    public string WhereOf(string kind)
    {
        string w;
        return where.TryGetValue(kind, out w) ? w : null;
    }

    // 매장 위치를 말로: 왼쪽 끝/왼쪽/가운데/오른쪽/오른쪽 끝 통로, 계산대 쪽/출입문 쪽
    static string Area(Vector3 p)
    {
        return AisleName(p.x) + (p.z < StoreLayout.MidZ + 1f ? Lang.T(" 계산대 쪽") : Lang.T(" 출입문 쪽"));
    }

    // 12-14 곤돌라 4줄: 통로 다섯 (벽 진열대 앞 = 왼쪽 끝, 냉장고 앞 = 오른쪽 끝)
    static string AisleName(float x)
    {
        float a = StoreLayout.AisleAt(x);
        if (a == StoreLayout.LeftAisleX) return Lang.T("왼쪽 끝 통로");
        if (a == StoreLayout.LeftInnerAisleX) return Lang.T("왼쪽 통로");
        if (a == StoreLayout.RightInnerAisleX) return Lang.T("오른쪽 통로");
        if (a == StoreLayout.RightAisleX) return Lang.T("오른쪽 끝 통로");
        return Lang.T("가운데 통로");
    }

    // 진열대 한 면을 고른다 (같은 순찰에서 두 이상현상이 같은 면을 쓰지 않게)
    string PickFace(string kind)
    {
        var keys = new List<string>(shelfFaces.Keys);
        keys.RemoveAll(k => usedFaces.Contains(k));
        if (keys.Count == 0) keys.AddRange(shelfFaces.Keys);
        var key = keys[PickSpot(kind, keys.Count, j => FaceCenter(keys[j]))];
        usedFaces.Add(key);
        return key;
    }

    // 진열대 한 면의 가운데 (PickSpot 거리 재기용)
    Vector3 FaceCenter(string key)
    {
        var parts = key.Split('/');
        int i = System.Array.IndexOf(StoreLayout.ShelfNames, parts[0]);
        if (i < 0) return Vector3.one * 999f;
        var c = StoreLayout.ShelfCenters[i];
        float f = parts[1] == "N" ? -1f : 1f;
        return new Vector3(c.x + f * (StoreLayout.ShelfDepths[i] / 2f + 0.12f), 0, c.z);
    }

    List<Renderer> ShelfFaceByKey(string key)
    {
        List<Renderer> list;
        return shelfFaces.TryGetValue(key, out list) ? list : new List<Renderer>();
    }

    // 진열대 한 면의 판정 영역: 그 면 앞에 얇게 둔다 (반대쪽 통로에서 겨누면 맞지 않게)
    void FaceTarget(string kind, Anomaly a, Transform root, string key)
    {
        var parts = key.Split('/');
        int i = System.Array.IndexOf(StoreLayout.ShelfNames, parts[0]);
        if (i < 0) return;
        var c = StoreLayout.ShelfCenters[i];
        float f = parts[1] == "N" ? -1f : 1f;
        float dep = StoreLayout.ShelfDepths[i], hgt = StoreLayout.ShelfHeights[i];
        Target(kind, a, root, new Vector3(c.x + f * (dep / 2f + 0.12f), hgt / 2f, c.z), new Vector3(0.3f, hgt + 0.1f, StoreLayout.ShelfLengths[i]), Lang.T("진열대"));
    }

    // 예: "왼쪽 통로 쪽 왼쪽 가운데 진열대 (출입문 쪽)"
    static string FaceWhere(string key)
    {
        var parts = key.Split('/');
        int i = System.Array.IndexOf(StoreLayout.ShelfNames, parts[0]);
        if (i < 0) return Lang.T("진열대");
        var c = StoreLayout.ShelfCenters[i];
        float f = parts[1] == "N" ? -1f : 1f;
        float faceX = c.x + f * (StoreLayout.ShelfDepths[i] / 2f + 0.4f);   // 이 면이 바라보는 통로
        string aisle = AisleName(faceX);
        // 가운데 통로 양옆(C1·C2)이 안쪽, 그 바깥 줄(C3·C4)이 바깥쪽 곤돌라
        bool inner = Mathf.Abs(c.x) < 2.5f;
        string shelf = parts[0].StartsWith("Shelf_L") ? Lang.T("왼쪽 벽")
            : c.x < 0 ? (inner ? Lang.T("왼쪽 안쪽 곤돌라") : Lang.T("왼쪽 바깥 곤돌라"))
            : (inner ? Lang.T("오른쪽 안쪽 곤돌라") : Lang.T("오른쪽 바깥 곤돌라"));
        string row = c.z < StoreLayout.MidZ + 1f ? Lang.T("계산대 쪽") : Lang.T("출입문 쪽");
        return Lang.F("{0}에 면한 {1} 진열대 ({2})", aisle, shelf, row);
    }

    void Deactivate(string kind)
    {
        Anomaly a;
        if (!anomalies.TryGetValue(kind, out a)) return;
        anomalies.Remove(kind);
        if (a.undo != null) a.undo();
        foreach (var c in a.targets) targetInfo.Remove(c);
        foreach (var go in a.spawned) if (go != null) Destroy(go);
    }

    // 천장 등 하나를 신고하는 표적 크기: 확산판보다 조금 넓게. 12-13 개편으로 등이 통로를 따라 긴 라인 LED(0.06 x 1.9m)가 되어
    // 예전 사각 매입등에 맞춘 1.6 x 0.6 고정 크기로는 등 끝을 겨누면 빗나갔다. 계산대 등은 x 로 길다.
    static Vector3 TubeBox(Renderer tube)
    {
        var s = tube.bounds.size;
        return new Vector3(Mathf.Max(0.6f, s.x + 0.3f), 0.4f, Mathf.Max(0.6f, s.z + 0.3f));
    }

    // 신고 판정 영역 (눈에 보이지 않는 트리거). label 은 조준 보조에 보여 줄 물체 이름.
    BoxCollider Target(string kind, Anomaly a, Transform root, Vector3 center, Vector3 size, string label)
    {
        var go = new GameObject("ReportTarget");
        go.transform.SetParent(root, false);
        go.transform.position = center;
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = size;
        a.targets.Add(box);
        targetInfo[box] = new KeyValuePair<string, string>(kind, label);
        return box;
    }

    // 기본 도형 사람 (가만히 서 있다)
    static readonly string[] FigureFaces = { "f_29", "f_37", "f_26", "f_23", "f_18" };

    // 회전체 하나 (둥근 물건): 옆선의 (반지름, 높이) 쌍
    // 계산대 위에 올려진 물건들의 경계 (계산대 판·몸통·고무판·메모지처럼 바닥이 되는 것은 빼고)
    List<Bounds> CounterBlockers()
    {
        var list = new List<Bounds>();
        if (storeRoot == null) return list;
        foreach (var r in storeRoot.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            var b = r.bounds;
            if (b.min.y < 0.93f || b.min.y > 1.25f) continue;   // 계산대 판(0.96) 위에 얹힌 것만
            if (b.center.x < -1.7f || b.center.x > 1.7f || b.center.z < -0.3f || b.center.z > 0.6f) continue;
            string n = r.name;
            if (n == "Counter_Top" || n == "Counter_Body" || n == "Counter_Mat" || n == "Counter_Note") continue;
            list.Add(b);
        }
        return list;
    }

    static bool Overlaps(Transform holder, List<Bounds> blockers)
    {
        foreach (var r in holder.GetComponentsInChildren<Renderer>())
        {
            var b = r.bounds;
            b.Expand(0.01f);
            foreach (var o in blockers) if (b.Intersects(o)) return true;
        }
        return false;
    }

    Transform Thing(Transform parent, Vector3 pos, Quaternion rot, Color color, params float[] prof)
    {
        const int sides = 20;
        int rows = prof.Length / 2;
        var v = new Vector3[rows * (sides + 1)];
        var t = new List<int>();
        for (int i = 0; i < rows; i++)
            for (int k = 0; k <= sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                v[i * (sides + 1) + k] = new Vector3(Mathf.Cos(a) * prof[i * 2], prof[i * 2 + 1], Mathf.Sin(a) * prof[i * 2]);
            }
        for (int i = 0; i + 1 < rows; i++)
            for (int k = 0; k < sides; k++)
            {
                int q = i * (sides + 1) + k;
                t.AddRange(new[] { q, q + sides + 1, q + sides + 2, q, q + sides + 2, q + 1 });
            }
        var m = new Mesh { vertices = v, triangles = t.ToArray() };
        m.RecalculateNormals();
        m.RecalculateBounds();
        var go = new GameObject("Thing");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = rot;
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = customerMaterial;
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", color);
        block.SetColor("_Color", color);
        r.SetPropertyBlock(block);
        return go.transform;
    }

    // dark = false: 어둡게 칠하지 않고 손님 모델 그대로 (12-11 점장 문자 때 CCTV 속 사람: 검은 형체가 아니라 진짜 사람처럼)
    Transform Figure(Transform parent, Vector3 pos, float yaw, Color clothes, int layer, bool dark = true, string face = null)
    {
        var f = new GameObject("Figure").transform;
        f.SetParent(parent, false);
        f.position = pos;
        f.rotation = Quaternion.Euler(0, yaw, 0);
        // 손님 모델 하나를 어둡게 세운다. 숨도 쉬지 않고 눈도 깜빡이지 않는다.
        var model = face != null ? CharacterModels.Template(face, customerMaterial) : null;   // 정해 준 얼굴 (달려오던 것이 뒤에 손님으로 온다, StoreWorld.RunnerVisit.cs)
        if (model == null) model = CharacterModels.Template(FigureFaces[Random.Range(0, FigureFaces.Length)], customerMaterial);
        if (model != null)
        {
            var m = SpawnModel(model, f);
            var walk = m.GetComponentInChildren<ProceduralWalk>();
            if (walk != null) { walk.Step(0.02f, 0f); walk.enabled = false; }
            var tint = new MaterialPropertyBlock();
            if (dark) foreach (var r in m.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.GetPropertyBlock(tint);
                tint.SetColor("_BaseColor", clothes * 1.6f);
                tint.SetColor("_HairColor", Color.black);
                tint.SetFloat("_Gloss", 0.12f);   // 윤기를 거의 없앤다: 어두운 살갗이 번들거려 플라스틱 마네킹 같았다 (PLAN_POLISH 4-6)
                tint.SetFloat("_Bump", 0.35f);    // 얼굴 굴곡도 흐리게: 불빛 아래 윤곽만 보이게
                r.SetPropertyBlock(tint);
            }
        }
        else
        {
            Part(PrimitiveType.Capsule, f, new Vector3(0, 0.82f, 0), new Vector3(0.5f, 0.62f, 0.32f), customerMaterial, clothes);
            Part(PrimitiveType.Cube, f, new Vector3(0, 0.4f, 0), new Vector3(0.36f, 0.8f, 0.24f), customerMaterial, clothes * 0.6f);
            Part(PrimitiveType.Sphere, f, new Vector3(0, 1.6f, 0), new Vector3(0.26f, 0.3f, 0.26f), skinMaterial, new Color(0.85f, 0.82f, 0.8f));
        }
        foreach (var r in f.GetComponentsInChildren<Renderer>())
        {
            r.gameObject.layer = layer;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        return f;
    }
}
