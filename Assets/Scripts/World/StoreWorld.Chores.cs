using System.Collections.Generic;
using UnityEngine;
using static SynthClips;

// 잡무 (PLAN_NEXT 4단계), 3D 쪽. 순찰하며 자리마다 F 로 일한다. 할 일·이상 변형의 판정은 GameController.Chores.cs.
//  - 자리는 겨눠서 고른다: 가까이(2.6m) 서서 화면 가운데 가까이(30°) 두면 "F: 폐기 빼기" 처럼 뜬다. 벽·진열대 너머는 안 된다.
//  - 이상 변형 중 신고로 찾는 것(waste_back, mop_prints)은 순찰 이상현상과 똑같이 Activate 로 켠다 (판정 영역·정산 위치).
//    사람이 아닌 것이 남긴 흔적이라 순찰 수칙 R10 의 "평소 모습"과 다르고, 수칙 R12 가 잡무마다의 평소 모습을 적는다.
public partial class StoreWorld
{
    const float ChoreRange = 2.6f, ChoreAngle = 30f;

    class ChoreSpot
    {
        public string key;      // "waste.pull"
        public string verb;
        public Vector3 at;
        public bool done;
    }

    readonly List<ChoreSpot> choreSpots = new List<ChoreSpot>();
    readonly List<GameObject> choreObjects = new List<GameObject>();   // 순찰이 끝나면 치운다
    Transform basketBento;    // 폐기 바구니 속 도시락 (다시 진열되면 바구니에서 사라진다)
    Vector3 mopCenter;
    // 소품 자리: 왼쪽 벽 뒤쪽(창고 문과 계산대 뒷벽 사이)은 비어 있다. 택배는 계산대 왼쪽 끝 바닥에 쌓여 있다가 창고 문 옆으로 옮긴다.
    static readonly Vector3 RecycleAt = new Vector3(-5.42f, 0, -0.68f);   // 구석의 우유 상자(z -1.55)와 겹치지 않게 문 쪽으로 (PLAN_REVIEW O4)
    static readonly Vector3 ParcelAt = new Vector3(-2.2f, 0, 0.42f);
    static readonly Vector3 ParcelShelfAt = new Vector3(-5.45f, 0, -0.12f);
    Transform recycleRoot, parcelRoot, cigCarton, newsStack;
    readonly List<Transform> parcels = new List<Transform>();
    Vector3 parcelAislePos;   // 이상 변형 parcel_moved: 상자 하나가 나와 있을 통로 자리 (순찰을 시작할 때 고른다)

    // 지금 겨눈 잡무 자리 (없으면 null)
    public string ChoreAim { get; private set; }
    public string ChoreAimVerb { get; private set; }

    // 자리마다 위치 (매장 물체가 있으면 그 물체의 가운데)
    public Vector3 ChoreSpotAt(string key)
    {
        switch (key)
        {
            case "waste.pull": return new Vector3(-5.36f, 1.0f, 1.95f);                     // 왼쪽 벽 도시락 냉장고 (StoreGoods.FreshCase)
            case "waste.register": return Find("Register", new Vector3(0.5f, 1.0f, -0.25f));  // 계산대 포스기
            case "clean.mop": return new Vector3(0f, 0.05f, StoreLayout.FrontZ - 1.1f);      // 출입문 앞 바닥
            case "clean.micro": return StoreLayout.HotwaterStation + new Vector3(-0.425f, 1.01f, 0.11f);   // 왼쪽 전자레인지의 속 (문을 열고 닦는다, MicrowaveOpen)
            case "clean.tray": return StoreLayout.HotwaterStation + new Vector3(0.58f, 0.95f, 0.15f);     // 온수기 물받이
            case "trash.soup": return Find("Hotwater_Bin", StoreLayout.HotwaterStation + new Vector3(-1.12f, 0.5f, -0.12f));   // 국물통
            case "trash.bag": return StoreLayout.HotwaterStation + new Vector3(-1.14f, 0.36f, 0.27f);    // 그 옆 일반 쓰레기통
            case "trash.recycle": return RecycleAt + new Vector3(0, 0.4f, 0);                 // 창고 문 옆 분리수거 자루
            case "restock.face": return StoreLayout.EndCaps[0] + new Vector3(0, 0.8f, -0.2f); // 왼쪽 곤돌라 끝 행사 매대
            case "restock.ice": return StoreLayout.Freezer + new Vector3(0, 0.88f, 0);        // 아이스크림 냉동고
            case "restock.cig": return new Vector3(0.55f, 1.3f, -1.78f);                       // 계산대 뒤 담배 진열장
            case "restock.news": return StoreLayout.MagazineRack + new Vector3(0, 0.75f, -0.2f);   // 출입문 옆 신문 진열대
            case "parcel.check": return ParcelAt + new Vector3(0, 0.3f, 0);                   // 계산대 왼쪽 끝에 쌓인 택배
            case "parcel.stack": return ParcelShelfAt + new Vector3(0, 0.35f, 0);             // 창고 문 옆 보관 자리
            case "walkin.beer": return new Vector3(StoreLayout.HalfWidth + 0.15f, EmptyTierY + 0.12f, StoreLayout.FridgeDoorZ(0));   // 워크인 안, 맥주 칸 뒤
            case "walkin.milk": return new Vector3(StoreLayout.HalfWidth + 0.15f, EmptyTierY + 0.12f, StoreLayout.FridgeDoorZ(2));   // 우유 칸 뒤
            case "walkin.temp": return new Vector3(StoreLayout.WalkInInnerX - 0.02f, 1.42f, StoreLayout.WalkInDoorZ0 + 0.55f);       // 문 옆 온도 기록표
            case "backroom.count": return new Vector3(StoreLayout.StorageInnerX + 0.58f, 1.3f, 0.9f);       // 창고 안쪽 선반에 걸린 재고표 (문 맞은편)
            case "backroom.cups": return new Vector3(-6.95f, 0.55f, StoreLayout.StorageZ1 - 0.3f);           // 선반 뒤 구석의 컵라면 상자 더미
            case "backroom.water": return new Vector3(-7.25f, 0.2f, -0.62f);                                  // 사물함 앞 바닥에 흩어진 생수 묶음
            case StorageDoorKey: return StoreLayout.StorageDoor;                                                // 창고 문 (F 로 연다, 단계는 아니다)
        }
        return Vector3.zero;
    }

    // 이름이 꼭 같은 물체 (Register_Cable 같은 곁가지는 빼고)
    Vector3 Find(string name, Vector3 fallback)
    {
        if (storeRoot == null) return fallback;
        foreach (var r in storeRoot.GetComponentsInChildren<Renderer>(true))
            if (r.name == name) return r.bounds.center;
        return fallback;
    }

    // 순찰을 시작할 때: 오늘 할 일의 자리들 (key → 동작 이름)
    public void BeginChores(IList<KeyValuePair<string, string>> spots)
    {
        EndChores();
        foreach (var s in spots)
        {
            choreSpots.Add(new ChoreSpot { key = s.Key, verb = s.Value, at = ChoreSpotAt(s.Key) });
            // 채울 칸은 비어 있다: 냉장고 문의 눈높이 한 단 (워크인 안에서 그 칸 너머로 매장이 보인다)
            if (s.Key == "walkin.beer") EmptyTier(0, true);
            if (s.Key == "walkin.milk") EmptyTier(2, true);
        }
        // 할 일이 눈에 보이게: 뜯지 않은 담배 보루, 갈아 끼울 신문 묶음, 분리할 쓰레기, 택배 더미
        foreach (var s in spots)
            switch (s.Key)
            {
                case "restock.cig": cigCarton = CigCarton(); break;
                case "restock.news": newsStack = NewsBundle(StoreLayout.MagazineRack + new Vector3(0.62f, 0, -0.05f), false); break;
                case "trash.recycle": recycleRoot = RecycleSacks(false); break;
                case "parcel.check": case "parcel.stack": if (parcelRoot == null) parcelRoot = ParcelPile(ParcelAt, 12f); break;
            }
        foreach (var s in spots) ChoreToolsBegin(s.Key);   // 대걸레·흙 자국, 넘친 쓰레기통, 담배 빈 칸 (StoreWorld.ChoreTools.cs)
        var keys = new HashSet<string>();
        foreach (var s in spots) keys.Add(s.Key);
        BeginStorage(keys);   // 창고 문을 열 수 있게, 구석의 컵라면 상자·흩어진 생수 (StoreWorld.Storage.cs)
        var aisles = new[] { new Vector3(StoreLayout.LeftAisleX + 0.1f, 0, Random.Range(4.0f, 7.0f)), new Vector3(0.05f, 0, Random.Range(5.5f, 7.5f)), new Vector3(StoreLayout.RightAisleX - 0.1f, 0, Random.Range(3.5f, 6.5f)) };
        parcelAislePos = aisles[Random.Range(0, aisles.Length)];
    }

    public void EndChores()
    {
        choreSpots.Clear();
        ChoreToolsEnd();
        foreach (var o in choreObjects) if (o != null) Destroy(o);
        choreObjects.Clear();
        basketBento = null;
        recycleRoot = parcelRoot = cigCarton = newsStack = null;
        parcels.Clear();
        ChoreAim = ChoreAimVerb = null;
        EmptyTier(0, false);
        EmptyTier(2, false);
        EndStorage();   // 창고 문을 닫고 불을 끈다 (StoreWorld.Storage.cs)
    }

    // ------------------------------------------------------------ 워크인 냉장고: 빈 칸

    const int EmptyTierLevel = 4;                                   // StoreGoods.Fridge 의 단 (0 = 맨 아래)
    const float EmptyTierY = 0.215f + EmptyTierLevel * 0.292f;      // 그 단의 바닥 높이
    readonly Dictionary<int, List<Renderer>> emptied = new Dictionary<int, List<Renderer>>();

    // 냉장고 문 door 의 눈높이 단을 비운다 (empty=false 면 다시 채운다)
    void EmptyTier(int door, bool empty)
    {
        List<Renderer> list;
        if (!empty)
        {
            if (emptied.TryGetValue(door, out list)) foreach (var r in list) if (r != null) r.enabled = true;
            emptied.Remove(door);
            return;
        }
        if (storeRoot == null || emptied.ContainsKey(door)) return;
        list = new List<Renderer>();
        float z = StoreLayout.FridgeDoorZ(door);
        foreach (var r in storeRoot.GetComponentsInChildren<Renderer>())
        {
            if (r.name != "Fridge_Bottle" || !r.enabled) continue;
            var c = r.bounds.center;
            if (Mathf.Abs(c.z - z) < 0.45f && c.y > EmptyTierY && c.y < EmptyTierY + 0.29f) { r.enabled = false; list.Add(r); }
        }
        emptied[door] = list;
    }

    ChoreSpot storageDoorSpot;   // 창고 문 자리 (UpdateChoreAim 이 겨눌 때만 쓴다)

    // UpdatePatrol 에서: 겨눈 잡무 자리
    void UpdateChoreAim()
    {
        ChoreAim = ChoreAimVerb = null;
        var main = Camera.main;
        if (main == null || choreSpots.Count == 0) return;
        var eye = main.transform.position;
        float best = ChoreAngle;
        // 창고 문은 창고 정리가 있는 날만 (StoreWorld.Storage.cs). 매 프레임 새로 만들지 않는다
        if (StorageDoorAimable && storageDoorSpot == null) storageDoorSpot = new ChoreSpot { key = StorageDoorKey, at = StoreLayout.StorageDoor };
        int count = choreSpots.Count + (StorageDoorAimable ? 1 : 0);
        for (int k = 0; k < count; k++)
        {
            var s = k < choreSpots.Count ? choreSpots[k] : storageDoorSpot;
            if (s == storageDoorSpot) s.verb = Lang.T("창고 문 열기");
            if (s.done) continue;
            if (s.key.StartsWith("backroom.") && eye.x > StoreLayout.StorageWallX - 0.25f) continue;   // 창고 일은 창고 안에 들어가서 (열린 문 너머로는 안 된다)
            var to = s.at - eye;
            if (to.magnitude > ChoreRange) continue;
            if (!OnChoreSide(s.key, s.at, eye)) continue;   // 물건 뒤나 옆에서는 안 된다 (StoreWorld.ChoreHands.cs)
            float ang = Vector3.Angle(main.transform.forward, to);
            if (ang > best) continue;
            // 벽·진열대 너머는 안 된다 (자리의 물체 바로 앞에서 맞는 것은 괜찮다)
            RaycastHit hit;
            if (Physics.Raycast(eye, to.normalized, out hit, to.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.distance < to.magnitude - 0.7f && hit.collider != walker) continue;
            best = ang;
            ChoreAim = s.key;
            ChoreAimVerb = s.verb;
        }
    }

    // 일을 시작한다 (소리)
    public void ChoreWork(string key, float sec = 0f)
    {
        var at = ChoreSpotAt(key);
        ChoreToolWork(key, sec);   // 하는 동안 도구가 움직인다 (대걸레)
        switch (key)
        {
            case "waste.pull": if (fridgeDoor != null) Mix.At(fridgeDoor, at, 0.45f); break;
            case "waste.register": ScanBeep(); break;
            case "trash.bag": case "trash.recycle": case "trash.soup": PlayAt(Rustle(0), at, 0.45f); break;
            case "restock.ice": PlayAt(FreezerSlideClip(), at, 0.4f); break;
            default: if (putDown != null) Mix.At(putDown, at, 0.4f); break;
        }
    }

    // 일을 마쳤다: 매장이 그만큼 바뀐다
    public void ChoreDone(string key)
    {
        foreach (var s in choreSpots) if (s.key == key) s.done = true;
        var at = ChoreSpotAt(key);
        ChoreToolDone(key);   // 자국이 지워지고, 쓰레기통이 비고, 빈 칸이 찬다 (StoreWorld.ChoreTools.cs)
        switch (key)
        {
            case "waste.pull":
            {
                // 도시락 냉장고 앞 바닥에 폐기 바구니 (도시락 하나, 삼각김밥 둘)
                var basket = new GameObject("Chore_WasteBasket").transform;
                basket.position = new Vector3(-4.95f, 0f, 2.6f);
                basket.rotation = Quaternion.Euler(0, 12f, 0);
                choreObjects.Add(basket.gameObject);
                var red = new Color(0.72f, 0.16f, 0.13f);
                Part(PrimitiveType.Cube, basket, new Vector3(0, 0.005f, 0), new Vector3(0.46f, 0.01f, 0.34f), itemMaterial, red);
                foreach (float sx in new[] { -1f, 1f })
                {
                    Part(PrimitiveType.Cube, basket, new Vector3(sx * 0.225f, 0.09f, 0), new Vector3(0.012f, 0.18f, 0.34f), itemMaterial, red);
                    Part(PrimitiveType.Cube, basket, new Vector3(0, 0.09f, sx * 0.165f), new Vector3(0.46f, 0.18f, 0.012f), itemMaterial, red);
                }
                basketBento = Good(basket, "lb_bul", new Vector3(-0.09f, 0.02f, 0f), Quaternion.Euler(0, 90f, 0));
                Good(basket, "tr_kim", new Vector3(0.1f, 0.02f, -0.06f), Quaternion.Euler(0, 20f, 0));
                Good(basket, "tr_jeo", new Vector3(0.12f, 0.02f, 0.07f), Quaternion.Euler(0, -35f, 0));
                if (putDown != null) Mix.At(putDown, basket.position, 0.4f);
                break;
            }
            case "waste.register":
                ScanBeep();
                break;
            case "walkin.beer":
            case "walkin.milk":
                EmptyTier(key == "walkin.beer" ? 0 : 2, false);   // 채웠다
                if (fridgeDoor != null) Mix.At(fridgeDoor, at, 0.3f);
                break;
            case "backroom.cups":    // 구석의 컵라면 상자를 문 안쪽 오른편으로 옮겨 쌓았다
            case "backroom.water":   // 흩어진 생수 묶음을 사물함 옆에 쌓았다
                StorageChoreDone(key);
                if (putDown != null) Mix.At(putDown, at, 0.4f);
                break;
            case "trash.bag":   // 묶은 봉투를 쓰레기통 옆에
            {
                var bag = Prop("Chore_TrashBag", StoreLayout.HotwaterStation + new Vector3(-1.56f, 0, 0.35f), Random.Range(0f, 360f));
                Block(bag, new Vector3(0, 0.25f, 0), new Vector3(0.36f, 0.5f, 0.36f));
                RoundPart(bag, new Vector3(0, 0.22f, 0), new Vector3(0.36f, 0.44f, 0.32f), 0.15f, Quaternion.Euler(0, 0, 6f), new Color(0.07f, 0.07f, 0.08f));
                RoundPart(bag, new Vector3(0.02f, 0.47f, 0), new Vector3(0.08f, 0.09f, 0.06f), 0.03f, Quaternion.Euler(0, 0, -20f), new Color(0.07f, 0.07f, 0.08f));   // 묶은 매듭
                PlayAt(Rustle(3), bag.position, 0.4f);
                break;
            }
            case "trash.recycle":   // 흩어진 캔·병이 사라지고 자루 셋이 묶였다
                if (recycleRoot != null) Destroy(recycleRoot.gameObject);
                recycleRoot = RecycleSacks(true);
                PlayAt(Rustle(3), at, 0.4f);
                break;
            case "restock.cig":
                if (cigCarton != null) Destroy(cigCarton.gameObject);
                if (putDown != null) Mix.At(putDown, at, 0.3f);
                break;
            case "restock.news":   // 지난 신문은 끈으로 묶어 진열대 옆 바닥에
                if (newsStack != null) Destroy(newsStack.gameObject);
                newsStack = NewsBundle(StoreLayout.MagazineRack + new Vector3(0.62f, 0, -0.05f), true);
                break;
            case "parcel.check":   // 확인한 상자에는 노란 확인 딱지
                foreach (var p in parcels)
                    if (p != null) { var tag = p.Find("Check"); if (tag != null) tag.gameObject.SetActive(true); }
                break;
            case "parcel.stack":   // 계산대 끝에서 창고 문 옆으로 옮겨 쌓았다
                if (parcelRoot != null)
                {
                    parcelRoot.position = ParcelShelfAt;
                    parcelRoot.rotation = Quaternion.Euler(0, 92f, 0);
                }
                if (putDown != null) Mix.At(putDown, at, 0.45f);
                break;
            case "clean.mop":
            {
                // 닦은 자리에 '청소 중' 표지판
                mopCenter = at;
                var sign = new GameObject("Chore_WetSign").transform;
                sign.position = new Vector3(at.x + 1.1f, 0f, at.z - 0.5f);
                sign.rotation = Quaternion.Euler(0, 200f, 0);
                choreObjects.Add(sign.gameObject);
                Block(sign, new Vector3(0, 0.31f, 0), new Vector3(0.3f, 0.62f, 0.3f));
                var yellow = new Color(0.98f, 0.8f, 0.12f);
                foreach (float sz in new[] { -1f, 1f })
                {
                    var leaf = Part(PrimitiveType.Cube, sign, new Vector3(0, 0.31f, sz * 0.09f), new Vector3(0.3f, 0.62f, 0.012f), itemMaterial, yellow);
                    leaf.transform.localRotation = Quaternion.Euler(sz * 14f, 0, 0);
                    var band = Part(PrimitiveType.Cube, sign, new Vector3(0, 0.42f, sz * 0.1f), new Vector3(0.24f, 0.08f, 0.014f), itemMaterial, Color.black);
                    band.transform.localRotation = Quaternion.Euler(sz * 14f, 0, 0);
                }
                if (putDown != null) Mix.At(putDown, at, 0.35f);
                break;
            }
            default:
                if (putDown != null) Mix.At(putDown, at, 0.35f);
                break;
        }
    }

    Transform Good(Transform parent, string id, Vector3 local, Quaternion rot)
    {
        var prefab = Resources.Load<GameObject>("Goods/" + id);
        if (prefab == null) return null;
        var t = Instantiate(prefab, parent, false).transform;
        t.localPosition = local;
        t.localRotation = rot;
        return t;
    }

    // ------------------------------------------------------------ 이상 변형 (Patrol.Activate 의 default 에서)

    bool ActivateChoreOdd(string kind, Anomaly a, Transform root)
    {
        switch (kind)
        {
            case "waste_back":   // 방금 뺀 폐기 도시락이 냉장고에 다시 진열돼 있다 (바구니에서는 사라졌다)
            {
                var shelf = new Vector3(-5.44f, 0.735f, 1.95f + Random.Range(-0.25f, 0.25f));
                var bento = Good(root, "lb_bul", Vector3.zero, Quaternion.identity);
                if (bento != null)
                {
                    bento.position = shelf;
                    bento.rotation = Quaternion.Euler(0, 90f + Random.Range(-14f, 14f), 0);   // 줄에서 삐뚜름하게 앞으로 나와 있다
                }
                if (basketBento != null)
                {
                    var hidden = basketBento;
                    hidden.gameObject.SetActive(false);
                    a.undo = () => { if (hidden != null) hidden.gameObject.SetActive(true); };
                }
                Target(kind, a, root, shelf + new Vector3(0.05f, 0.1f, 0f), new Vector3(0.45f, 0.5f, 0.9f), Lang.T("도시락 냉장고"));
                where[kind] = Lang.T("왼쪽 벽 도시락 냉장고");
                return true;
            }
            case "walkin_watcher":   // 워크인에서 채우는 사이, 아직 비어 있는 칸 너머 매장 쪽에 누가 서서 이쪽을 들여다본다
            {
                int door = 2;
                foreach (var sp in choreSpots) if (!sp.done && (sp.key == "walkin.beer" || sp.key == "walkin.milk")) { door = sp.key == "walkin.beer" ? 0 : 2; break; }
                EmptyTier(door, true);
                float z = StoreLayout.FridgeDoorZ(door) + Random.Range(-0.2f, 0.2f);
                var p = new Vector3(StoreLayout.FridgeFrontX - 0.42f, 0, z);
                var fig = Figure(root, p, 90f, new Color(0.16f, 0.17f, 0.2f), 0);   // 냉장고(+x) 쪽을 본다
                // 판정 영역: 그 사람과, 그 문의 냉장고 칸 전체 (워크인 안에서 칸 너머로 겨눠도, 매장에서 겨눠도)
                float x0 = p.x - 0.35f, x1 = StoreLayout.HalfWidth + 0.1f;
                var box = Target(kind, a, root, new Vector3((x0 + x1) / 2f, 1.05f, z), new Vector3(x1 - x0, 2.0f, 1.0f), Lang.T("냉장고 너머 사람"));
                where[kind] = Lang.F("워크인 냉장고 유리문 너머 ({0} 칸)", (door == 0 ? Lang.T("맥주") : Lang.T("우유")));
                BeginWalkInWatcher(fig, box, kind);   // 안 보는 사이 자리를 옮긴다 (StoreWorld.WalkIn.cs)
                return true;
            }
            case "walkin_posters":   // 워크인에서 일하는 사이 출입문 양옆 유리에 내 얼굴 전단이 안쪽을 보고 빽빽하게 붙었다 (StoreWorld.MyPosters.cs)
                return ActivateMyPosters(kind, a, root);
            case "storage_figure":   // 창고에서 재고를 세는 사이 선반 뒤 구석에 누가 구석을 보고 서 있다 (StoreWorld.Storage.cs)
                return ActivateStorageFigure(kind, a, root);
            case "recycle_shoes":   // 분리수거 자루 옆에 젖은 운동화 한 켤레가 가지런히 (누가 벗어 두고 맨발로 서 있는 것처럼, 앞코가 매장 쪽)
            {
                var at = RecycleAt + new Vector3(0.55f, 0, 0.62f);
                var pair = new GameObject("Odd_Shoes").transform;
                pair.SetParent(root, false);
                pair.position = at;
                pair.rotation = Quaternion.Euler(0, 90f + Random.Range(-7f, 7f), 0);
                foreach (float sx in new[] { -1f, 1f }) Shoe(pair, new Vector3(sx * 0.07f, 0, sx * 0.012f));
                Puddle(pair, new Vector3(0.01f, 0.002f, 0.03f), 0.2f, 0.25f, new Color(0.4f, 0.41f, 0.39f));   // 신발에서 흘러 고인 물 (바닥보다 어둡고 번들거린다) (모양이 고르지 않은 얼룩)
                Target(kind, a, root, at + new Vector3(0, 0.12f, 0), new Vector3(0.6f, 0.4f, 0.6f), Lang.T("신발"));
                where[kind] = Lang.T("창고 문 옆 분리수거 자루 옆 바닥");
                return true;
            }
            case "freezer_hands":   // 아이스크림 냉동고 유리 뚜껑 안쪽에 하얗게 서린 손자국 (안에서 밀어 올린 듯)
            {
                var f = StoreLayout.Freezer;
                int n = Random.Range(3, 6);
                for (int i = 0; i < n; i++)
                {
                    var hp = f + new Vector3(Random.Range(-0.42f, 0.42f), 0.857f, Random.Range(-0.24f, 0.24f));
                    var hand = new GameObject("Odd_Hand");
                    hand.transform.SetParent(root, false);
                    hand.transform.position = hp;
                    hand.transform.rotation = Quaternion.Euler(0, Random.Range(-40f, 40f) + (i % 2 == 0 ? 0f : 180f), 0);
                    hand.transform.localScale = Vector3.one * Random.Range(0.9f, 1.1f);
                    hand.AddComponent<MeshFilter>().sharedMesh = HandMesh();
                    var hr = hand.AddComponent<MeshRenderer>();
                    hr.sharedMaterial = itemMaterial;
                    var block = new MaterialPropertyBlock();
                    block.SetColor("_Color", new Color(0.92f, 0.95f, 0.97f));
                    block.SetColor("_BaseColor", new Color(0.92f, 0.95f, 0.97f));
                    hr.SetPropertyBlock(block);
                    hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                Target(kind, a, root, f + new Vector3(0, 0.85f, 0), new Vector3(1.25f, 0.35f, 0.85f), Lang.T("아이스크림 냉동고"));
                where[kind] = Lang.T("아이스크림 냉동고 유리 뚜껑 안쪽");
                return true;
            }
            case "parcel_moved":   // 보관 자리에 쌓아 둔 택배 상자 하나가 통로 한가운데 나와 있다
            {
                Transform box = null;
                for (int i = parcels.Count - 1; i >= 0; i--) if (parcels[i] != null && parcels[i].gameObject.activeSelf) { box = parcels[i]; break; }
                var p = parcelAislePos;
                Transform moved;
                if (box != null)
                {
                    moved = Instantiate(box.gameObject, root).transform;
                    var hidden = box.gameObject;
                    hidden.SetActive(false);
                    a.undo = () => { if (hidden != null) hidden.SetActive(true); };
                }
                else moved = ParcelBox(root, Vector3.zero, new Vector3(0.42f, 0.28f, 0.32f), 0f, 3);
                moved.position = p;
                moved.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
                Target(kind, a, root, p + new Vector3(0, 0.2f, 0), new Vector3(0.75f, 0.5f, 0.75f), Lang.T("택배 상자"));
                where[kind] = Lang.F("{0} 통로 한가운데", Area(p));
                return true;
            }
            case "mop_prints":   // 방금 닦은 출입문 앞 바닥에 젖은 맨발 자국이 다시 찍혀 있다
            {
                var c = mopCenter == Vector3.zero ? ChoreSpotAt("clean.mop") : mopCenter;
                var from = new Vector3(c.x + Random.Range(-0.3f, 0.3f), 0f, StoreLayout.FrontZ - 0.35f);
                var to = new Vector3(c.x + Random.Range(-1.4f, 1.4f), 0f, c.z - 1.3f);
                int n = Mathf.Max(5, Mathf.RoundToInt(Vector3.Distance(from, to) / 0.42f));
                var dir = (to - from).normalized;
                for (int i = 0; i < n; i++)
                {
                    var p = Vector3.Lerp(from, to, i / (float)(n - 1)) + Vector3.Cross(Vector3.up, dir) * (i % 2 == 0 ? -0.11f : 0.11f);
                    Print(root, "bare", new Vector3(p.x, 0.005f, p.z), dir, i % 2 == 0, 1f);
                }
                var mid = (from + to) / 2f;
                var tgt = Target(kind, a, root, new Vector3(mid.x, 0.1f, mid.z), new Vector3(0.6f, 0.3f, Vector3.Distance(from, to) + 0.6f), Lang.T("바닥"));
                tgt.transform.rotation = Quaternion.LookRotation(dir);
                where[kind] = Lang.T("출입문 앞 닦은 바닥");
                return true;
            }
        }
        return false;
    }

    // 잡무의 이상 변형을 지금 켠다 (일을 마친 뒤에 나타난다)
    public void ActivateOdd(string kind) { Activate(kind); }

    // 등을 돌린 사이에 생기는 이상 변형: 그 자리가 지금 화면에 보이는지 (보이면 GameController 가 미룬다)
    public bool OddSpotInView(string kind)
    {
        if (kind == "walkin_posters") return MyPostersGlassSeen(16f, true);   // 냉장고 칸 너머로 비스듬히 보여도 본 것으로 (StoreWorld.MyPosters.cs)
        if (kind == "storage_figure") return StorageNookInView();             // 구석이 보이거나 구석에 있다 (StoreWorld.Storage.cs)
        var spots = new List<Vector3>();
        switch (kind)
        {
            case "recycle_shoes": spots.Add(RecycleAt + new Vector3(0.55f, 0.1f, 0.62f)); break;
            case "freezer_hands": spots.Add(StoreLayout.Freezer + new Vector3(0, 0.86f, 0)); break;
            case "parcel_moved":
                spots.Add(parcelAislePos + new Vector3(0, 0.25f, 0));
                if (parcelRoot != null) spots.Add(parcelRoot.position + new Vector3(0, 0.3f, 0));
                break;
            default: return false;
        }
        var cam = Camera.main;
        if (cam == null) return false;
        foreach (var p in spots) if (OnScreen(cam, p, -0.1f, -0.1f, 0f, 14f)) return true;
        return false;
    }

    // ------------------------------------------------------------ 잡무 소품 (모서리가 둥글고 조금씩 비뚤다)

    Transform Prop(string name, Vector3 pos, float yaw)
    {
        var t = new GameObject(name).transform;
        t.position = pos;
        t.rotation = Quaternion.Euler(0, yaw, 0);
        choreObjects.Add(t.gameObject);
        return t;
    }

    // 잡무 소품도 몸으로 지나가지 못하게 상자 하나를 둘러 둔다 (발로 넘는 낮은 것은 두르지 않는다)
    static void Block(Transform t, Vector3 center, Vector3 size)
    {
        var c = t.gameObject.AddComponent<BoxCollider>();
        c.center = center;
        c.size = size;
        BodyWall(t, center, size);
    }

    // 무릎 높이 물건: 걷기 충돌체는 아래가 둥글어 30cm 상자에도 올라섰다 (눈높이가 2m 가 됐다, 12-13 봇).
    // 몸만 막는 높은 상자를 하나 더 둔다. Ignore Raycast 층이라 조준과 손은 그대로 지나간다
    static void BodyWall(Transform t, Vector3 center, Vector3 size)
    {
        float bottom = center.y - size.y / 2f, high = Mathf.Max(size.y, 0.8f / Mathf.Max(0.01f, t.lossyScale.y));
        var go = new GameObject("Body_Wall") { layer = 2 };
        go.transform.SetParent(t, false);
        go.transform.localPosition = new Vector3(center.x, bottom + high / 2f, center.z);
        go.AddComponent<BoxCollider>().size = new Vector3(size.x, high, size.z);
    }

    static readonly Dictionary<string, Mesh> roundParts = new Dictionary<string, Mesh>();

    // 둥근 상자 하나 (같은 크기는 메시를 같이 쓴다)
    GameObject RoundPart(Transform parent, Vector3 local, Vector3 size, float r, Quaternion rot, Color color)
    {
        string key = size.x.ToString("F3") + "," + size.y.ToString("F3") + "," + size.z.ToString("F3") + "," + r.ToString("F3");
        Mesh m;
        if (!roundParts.TryGetValue(key, out m) || m == null)
        {
            var b = new RoundMesh.Builder();
            RoundMesh.Box(b, Vector3.zero, size, r, 3, null, f => 0, (f, p) => new Vector2(p.x + p.z, p.y));
            roundParts[key] = m = b.ToMesh("RoundPart");
        }
        var go = new GameObject("RoundPart");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localRotation = rot;
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var rend = go.AddComponent<MeshRenderer>();
        rend.sharedMaterial = itemMaterial;
        var block = new MaterialPropertyBlock();
        block.SetColor("_Color", itemMaterial.color * color);
        block.SetColor("_BaseColor", itemMaterial.color * color);
        rend.SetPropertyBlock(block);
        return go;
    }

    // 바닥에 고인 물: 가장자리가 고르지 않은 납작한 얼룩 하나와 곁에 작은 물방울 몇. 반지름 rx·rz, 매번 모양이 다르다.
    GameObject Puddle(Transform parent, Vector3 local, float rx, float rz, Color color)
    {
        var b = new RoundMesh.Builder();
        System.Action<Vector2, Vector2> blob = (c, r) =>
        {
            const int n = 28;
            float p1 = Random.value * 6.28f, p2 = Random.value * 6.28f, p3 = Random.value * 6.28f;
            int ci = b.Add(new Vector3(c.x, 0, c.y), Vector3.up, Vector2.zero, 0f);
            var rim = new int[n];
            for (int i = 0; i < n; i++)
            {
                float t = i * Mathf.PI * 2f / n;
                float k = 1f + 0.16f * Mathf.Sin(2f * t + p1) + 0.09f * Mathf.Sin(3f * t + p2) + 0.05f * Mathf.Sin(5f * t + p3);
                rim[i] = b.Add(new Vector3(c.x + Mathf.Cos(t) * r.x * k, 0, c.y + Mathf.Sin(t) * r.y * k), Vector3.up, Vector2.zero, 0f);
            }
            for (int i = 0; i < n; i++) b.Tri(0, ci, rim[(i + 1) % n], rim[i]);
        };
        blob(Vector2.zero, new Vector2(rx, rz));
        int drops = Random.Range(2, 4);
        for (int i = 0; i < drops; i++)
        {
            float t = Random.Range(0f, Mathf.PI * 2f), d = Random.Range(1.15f, 1.45f), s = Random.Range(0.025f, 0.05f);
            blob(new Vector2(Mathf.Cos(t) * rx * d, Mathf.Sin(t) * rz * d), new Vector2(s, s * Random.Range(0.7f, 1.2f)));
        }
        var go = new GameObject("Puddle");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
        go.AddComponent<MeshFilter>().sharedMesh = b.ToMesh("Puddle");
        var rend = go.AddComponent<MeshRenderer>();
        rend.sharedMaterial = itemMaterial;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var block = new MaterialPropertyBlock();
        block.SetColor("_Color", color);
        block.SetColor("_BaseColor", color);
        block.SetFloat("_Smoothness", 0.88f);   // 젖은 바닥: 천장 불이 비친다 (바닥 0.62보다 매끈)
        rend.SetPropertyBlock(block);
        return go;
    }

    static Color Cardboard(int k)
    {
        float t = (k * 37 % 10) / 10f;
        return new Color(0.56f + 0.08f * t, 0.43f + 0.05f * t, 0.29f + 0.03f * t);
    }

    // 택배 상자 하나: 골판지, 테이프, 송장, (확인하면 켜지는) 노란 딱지. 원점은 바닥 가운데.
    Transform ParcelBox(Transform parent, Vector3 local, Vector3 size, float yaw, int k)
    {
        var t = new GameObject("Parcel").transform;
        t.SetParent(parent, false);
        t.localPosition = local;
        t.localRotation = Quaternion.Euler(0, yaw, 0);
        RoundPart(t, new Vector3(0, size.y / 2f, 0), size, 0.012f, Quaternion.identity, Cardboard(k));
        RoundPart(t, new Vector3(0, size.y + 0.001f, 0), new Vector3(size.x + 0.004f, 0.003f, 0.05f), 0.001f, Quaternion.identity, new Color(0.72f, 0.6f, 0.42f));   // 테이프
        RoundPart(t, new Vector3(-size.x * 0.2f, size.y + 0.003f, size.z * 0.22f), new Vector3(0.14f, 0.002f, 0.09f), 0.001f, Quaternion.Euler(0, 4f, 0), new Color(0.9f, 0.9f, 0.88f));   // 송장
        var check = RoundPart(t, new Vector3(size.x * 0.25f, size.y + 0.004f, -size.z * 0.2f), new Vector3(0.06f, 0.003f, 0.05f), 0.001f, Quaternion.identity, new Color(0.95f, 0.78f, 0.12f));
        check.name = "Check";
        check.SetActive(false);
        parcels.Add(t);
        Block(t, new Vector3(0, size.y / 2f, 0), size);
        return t;
    }

    Transform ParcelPile(Vector3 at, float yaw)
    {
        var root = Prop("Chore_Parcels", at, yaw);
        ParcelBox(root, new Vector3(0, 0, 0), new Vector3(0.5f, 0.32f, 0.38f), 3f, 1);
        ParcelBox(root, new Vector3(0.02f, 0.32f, 0.01f), new Vector3(0.4f, 0.26f, 0.32f), -7f, 2);
        ParcelBox(root, new Vector3(0.05f, 0.58f, -0.02f), new Vector3(0.28f, 0.16f, 0.22f), 14f, 3);
        ParcelBox(root, new Vector3(0.02f, 0, 0.42f), new Vector3(0.36f, 0.22f, 0.3f), -4f, 4);
        return root;
    }

    // 계산대 뒤 바닥: 뜯은 골판지 상자 안에 담배 보루
    Transform CigCarton()
    {
        var t = Prop("Chore_CigBox", new Vector3(-0.14f, 0, -1.52f), 8f);
        Block(t, new Vector3(0, 0.16f, 0), new Vector3(0.48f, 0.32f, 0.34f));
        RoundPart(t, new Vector3(0, 0.15f, 0), new Vector3(0.48f, 0.3f, 0.34f), 0.012f, Quaternion.identity, Cardboard(5));
        for (int k = 0; k < 3; k++)
            RoundPart(t, new Vector3(-0.13f + k * 0.13f, 0.31f, 0), new Vector3(0.11f, 0.06f, 0.27f), 0.006f, Quaternion.Euler(0, 0, k * 3f - 3f),
                      k == 1 ? new Color(0.85f, 0.85f, 0.82f) : new Color(0.25f, 0.32f, 0.55f));
        foreach (float sx in new[] { -1f, 1f })   // 벌어진 뚜껑 날개
            RoundPart(t, new Vector3(sx * 0.3f, 0.29f, 0), new Vector3(0.14f, 0.006f, 0.33f), 0.002f, Quaternion.Euler(0, 0, sx * -35f), Cardboard(6));
        return t;
    }

    // 신문 묶음: 새 신문(노란 끈) / 빼 둔 지난 신문(누렇고 노끈으로 묶음)
    Transform NewsBundle(Vector3 at, bool old)
    {
        var t = Prop(old ? "Chore_OldNews" : "Chore_NewNews", at, old ? -12f : 6f);
        var paper = old ? new Color(0.78f, 0.74f, 0.62f) : new Color(0.86f, 0.86f, 0.84f);
        for (int k = 0; k < 4; k++)
            RoundPart(t, new Vector3(Random.Range(-0.01f, 0.01f), 0.025f + k * 0.045f, Random.Range(-0.01f, 0.01f)), new Vector3(0.38f, 0.045f, 0.28f), 0.008f, Quaternion.Euler(0, Random.Range(-3f, 3f), 0), paper * (0.95f + 0.05f * k));
        var band = old ? new Color(0.55f, 0.45f, 0.3f) : new Color(0.95f, 0.78f, 0.1f);
        foreach (float z in new[] { -0.07f, 0.07f })
            RoundPart(t, new Vector3(0, 0.1f, z), new Vector3(0.39f, 0.2f, 0.012f), 0.004f, Quaternion.identity, band);
        return t;
    }

    // 분리수거 자루 셋 (캔·페트·종이). 아직이면 낮고 앞에 캔·병이 흩어져 있고, 하고 나면 불룩하게 묶였다.
    Transform RecycleSacks(bool tied)
    {
        var t = Prop("Chore_Recycle", RecycleAt, 0f);
        Block(t, new Vector3(0, tied ? 0.3f : 0.21f, 0), new Vector3(0.44f, tied ? 0.6f : 0.42f, 1.3f));
        Color[] cols = { new Color(0.30f, 0.42f, 0.60f), new Color(0.74f, 0.76f, 0.78f), new Color(0.56f, 0.43f, 0.29f) };
        for (int k = 0; k < 3; k++)
        {
            float h = tied ? 0.6f : 0.42f;
            var z = (k - 1) * 0.44f;
            if (k == 2)
            {
                // 종이: 골판지 상자. 윗날개 이음매와 테이프, 옆면 손잡이 구멍
                var card = cols[k];
                RoundPart(t, new Vector3(0, h / 2f, z), new Vector3(0.4f, h, 0.36f), 0.012f, Quaternion.Euler(0, 5f, 0), card);
                RoundPart(t, new Vector3(0, h + 0.001f, z), new Vector3(0.402f, 0.004f, 0.012f), 0.001f, Quaternion.Euler(0, 5f, 0), card * 0.45f);
                RoundPart(t, new Vector3(0, h + 0.002f, z), new Vector3(0.404f, 0.004f, 0.06f), 0.001f, Quaternion.Euler(0, 5f, 0), new Color(0.66f, 0.56f, 0.38f));
                RoundPart(t, new Vector3(0.201f, h * 0.72f, z + 0.017f), new Vector3(0.004f, 0.03f, 0.10f), 0.001f, Quaternion.Euler(0, 5f, 0), card * 0.3f);
                if (!tied) RoundPart(t, new Vector3(0.03f, h + 0.012f, z - 0.02f), new Vector3(0.34f, 0.016f, 0.26f), 0.004f, Quaternion.Euler(0, 31f, 4f), card * 0.9f);   // 접어 올려 둔 상자 한 장
                continue;
            }
            // 비닐 자루: 공이 아니라 아래가 퍼지고 위가 모이는 자루 (묶기 전에는 입이 벌어져 있다)
            var turn = Quaternion.Euler(0, k * 20f, tied ? 3f : -4f);
            RoundPart(t, new Vector3(0, h * 0.36f, z), new Vector3(0.44f, h * 0.72f, 0.40f), 0.13f, turn, cols[k]);
            RoundPart(t, new Vector3(0, h * 0.76f, z), new Vector3(tied ? 0.26f : 0.36f, h * 0.36f, tied ? 0.24f : 0.33f), 0.09f, turn, cols[k] * 0.94f);
            if (tied)
            {
                RoundPart(t, new Vector3(0, h * 0.96f, z), new Vector3(0.09f, 0.07f, 0.08f), 0.03f, Quaternion.Euler(0, k * 40f, 15f), cols[k] * 0.86f);
                RoundPart(t, new Vector3(0.03f, h * 1.02f, z), new Vector3(0.13f, 0.03f, 0.05f), 0.012f, Quaternion.Euler(0, k * 40f + 20f, 28f), cols[k] * 0.9f);
            }
            else RoundPart(t, new Vector3(0, h * 0.93f, z), new Vector3(0.28f, 0.012f, 0.25f), 0.005f, turn, cols[k] * 0.22f);   // 벌어진 입 안쪽
        }
        if (!tied)
        {
            string[] loose = { "cn_be1", "cn_cof", "pt_wat", "cn_gra", "pt_col" };
            for (int k = 0; k < loose.Length; k++)
                Good(t, loose[k], new Vector3(0.38f + (k % 2) * 0.12f, 0.03f, -0.45f + k * 0.22f), Quaternion.Euler(90f, k * 47f, 0));
        }
        return t;
    }

    // 젖은 운동화 한 짝 (원점은 바닥, 앞이 +z)
    void Shoe(Transform parent, Vector3 local)
    {
        var t = new GameObject("Shoe").transform;
        t.SetParent(parent, false);
        t.localPosition = local;
        RoundPart(t, new Vector3(0, 0.017f, 0), new Vector3(0.1f, 0.034f, 0.27f), 0.014f, Quaternion.identity, new Color(0.62f, 0.6f, 0.56f));
        RoundPart(t, new Vector3(0, 0.07f, -0.03f), new Vector3(0.092f, 0.08f, 0.2f), 0.036f, Quaternion.identity, new Color(0.1f, 0.11f, 0.13f));
        RoundPart(t, new Vector3(0, 0.05f, 0.085f), new Vector3(0.086f, 0.05f, 0.09f), 0.03f, Quaternion.identity, new Color(0.12f, 0.13f, 0.15f));
        RoundPart(t, new Vector3(0, 0.1f, -0.09f), new Vector3(0.07f, 0.03f, 0.05f), 0.012f, Quaternion.identity, new Color(0.03f, 0.03f, 0.035f));   // 발 넣는 구멍
    }

    // 손바닥 자국 (위를 보는 평면): 손바닥 타원 + 손가락 넷 + 엄지
    static Mesh handMesh;
    static Mesh HandMesh()
    {
        if (handMesh != null) return handMesh;
        var b = new RoundMesh.Builder();
        System.Action<Vector2, Vector2, float> blob = (c, r, ang) =>
        {
            const int n = 18;
            int ci = b.Add(new Vector3(c.x, 0, c.y), Vector3.up, Vector2.zero, 0f);
            var rim = new int[n];
            float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var p = new Vector2(Mathf.Cos(a) * r.x, Mathf.Sin(a) * r.y);
                p = new Vector2(p.x * cs - p.y * sn, p.x * sn + p.y * cs) + c;
                rim[i] = b.Add(new Vector3(p.x, 0, p.y), Vector3.up, Vector2.zero, 0f);
            }
            for (int i = 0; i < n; i++) b.Tri(0, ci, rim[i], rim[(i + 1) % n]);
        };
        blob(new Vector2(0, 0), new Vector2(0.043f, 0.05f), 0f);
        float[] xs = { -0.03f, -0.01f, 0.012f, 0.032f }, lens = { 0.032f, 0.04f, 0.038f, 0.03f }, angs = { 0.12f, 0.03f, -0.04f, -0.14f };
        for (int k = 0; k < 4; k++) blob(new Vector2(xs[k] + Mathf.Sin(-angs[k]) * lens[k], 0.05f + lens[k]), new Vector2(0.0085f, lens[k]), angs[k]);
        blob(new Vector2(-0.052f, 0.006f), new Vector2(0.01f, 0.03f), 0.75f);
        handMesh = b.ToMesh("HandPrint");
        return handMesh;
    }
}
