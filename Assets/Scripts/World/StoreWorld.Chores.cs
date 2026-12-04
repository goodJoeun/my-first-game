using System.Collections.Generic;
using UnityEngine;

// 잡무 (PLAN_NEXT 4단계), 3D 쪽. 순찰하며 자리마다 F 로 일한다. 할 일·급여·이상 변형의 판정은 GameController.Chores.cs.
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
            case "clean.soup": return Find("Hotwater_Bin", StoreLayout.HotwaterStation + new Vector3(-1.12f, 0.5f, -0.12f));
            case "clean.face": return StoreLayout.EndCaps[0] + new Vector3(0, 0.8f, -0.2f);  // 왼쪽 곤돌라 끝 행사 매대
            case "walkin.beer": return new Vector3(StoreLayout.HalfWidth + 0.15f, EmptyTierY + 0.12f, StoreLayout.FridgeDoorZ(0));   // 워크인 안, 맥주 칸 뒤
            case "walkin.milk": return new Vector3(StoreLayout.HalfWidth + 0.15f, EmptyTierY + 0.12f, StoreLayout.FridgeDoorZ(2));   // 우유 칸 뒤
            case "walkin.temp": return new Vector3(StoreLayout.WalkInInnerX - 0.02f, 1.42f, StoreLayout.WalkInDoorZ0 + 0.55f);       // 문 옆 온도 기록표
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
    }

    public void EndChores()
    {
        choreSpots.Clear();
        foreach (var o in choreObjects) if (o != null) Destroy(o);
        choreObjects.Clear();
        basketBento = null;
        ChoreAim = ChoreAimVerb = null;
        EmptyTier(0, false);
        EmptyTier(2, false);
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

    // UpdatePatrol 에서: 겨눈 잡무 자리
    void UpdateChoreAim()
    {
        ChoreAim = ChoreAimVerb = null;
        var main = Camera.main;
        if (main == null || choreSpots.Count == 0) return;
        var eye = main.transform.position;
        float best = ChoreAngle;
        foreach (var s in choreSpots)
        {
            if (s.done) continue;
            var to = s.at - eye;
            if (to.magnitude > ChoreRange) continue;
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
    public void ChoreWork(string key)
    {
        var at = ChoreSpotAt(key);
        switch (key)
        {
            case "waste.pull": if (fridgeDoor != null) AudioSource.PlayClipAtPoint(fridgeDoor, at, 0.45f); break;
            case "waste.register": ScanBeep(); break;
            default: if (putDown != null) AudioSource.PlayClipAtPoint(putDown, at, 0.4f); break;
        }
    }

    // 일을 마쳤다: 매장이 그만큼 바뀐다
    public void ChoreDone(string key)
    {
        foreach (var s in choreSpots) if (s.key == key) s.done = true;
        var at = ChoreSpotAt(key);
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
                if (putDown != null) AudioSource.PlayClipAtPoint(putDown, basket.position, 0.4f);
                break;
            }
            case "waste.register":
                ScanBeep();
                break;
            case "walkin.beer":
            case "walkin.milk":
                EmptyTier(key == "walkin.beer" ? 0 : 2, false);   // 채웠다
                if (fridgeDoor != null) AudioSource.PlayClipAtPoint(fridgeDoor, at, 0.3f);
                break;
            case "clean.mop":
            {
                // 닦은 자리에 '청소 중' 표지판
                mopCenter = at;
                var sign = new GameObject("Chore_WetSign").transform;
                sign.position = new Vector3(at.x + 1.1f, 0f, at.z - 0.5f);
                sign.rotation = Quaternion.Euler(0, 200f, 0);
                choreObjects.Add(sign.gameObject);
                var yellow = new Color(0.98f, 0.8f, 0.12f);
                foreach (float sz in new[] { -1f, 1f })
                {
                    var leaf = Part(PrimitiveType.Cube, sign, new Vector3(0, 0.31f, sz * 0.09f), new Vector3(0.3f, 0.62f, 0.012f), itemMaterial, yellow);
                    leaf.transform.localRotation = Quaternion.Euler(sz * 14f, 0, 0);
                    var band = Part(PrimitiveType.Cube, sign, new Vector3(0, 0.42f, sz * 0.1f), new Vector3(0.24f, 0.08f, 0.014f), itemMaterial, Color.black);
                    band.transform.localRotation = Quaternion.Euler(sz * 14f, 0, 0);
                }
                if (putDown != null) AudioSource.PlayClipAtPoint(putDown, at, 0.35f);
                break;
            }
            default:
                if (putDown != null) AudioSource.PlayClipAtPoint(putDown, at, 0.35f);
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
                Target(kind, a, root, shelf + new Vector3(0.05f, 0.1f, 0f), new Vector3(0.45f, 0.5f, 0.9f), "도시락 냉장고");
                where[kind] = "왼쪽 벽 도시락 냉장고";
                return true;
            }
            case "walkin_watcher":   // 워크인에서 채우는 사이, 아직 비어 있는 칸 너머 매장 쪽에 누가 서서 이쪽을 들여다본다
            {
                int door = 2;
                foreach (var sp in choreSpots) if (!sp.done && (sp.key == "walkin.beer" || sp.key == "walkin.milk")) { door = sp.key == "walkin.beer" ? 0 : 2; break; }
                EmptyTier(door, true);
                float z = StoreLayout.FridgeDoorZ(door) + Random.Range(-0.2f, 0.2f);
                var p = new Vector3(StoreLayout.FridgeFrontX - 0.42f, 0, z);
                Figure(root, p, 90f, new Color(0.16f, 0.17f, 0.2f), 0);   // 냉장고(+x) 쪽을 본다
                // 판정 영역: 그 사람과, 그 문의 냉장고 칸 전체 (워크인 안에서 칸 너머로 겨눠도, 매장에서 겨눠도)
                float x0 = p.x - 0.35f, x1 = StoreLayout.HalfWidth + 0.1f;
                Target(kind, a, root, new Vector3((x0 + x1) / 2f, 1.05f, z), new Vector3(x1 - x0, 2.0f, 1.0f), "냉장고 너머 사람");
                where[kind] = "워크인 냉장고 유리문 너머 (" + (door == 0 ? "맥주" : "우유") + " 칸)";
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
                var tgt = Target(kind, a, root, new Vector3(mid.x, 0.1f, mid.z), new Vector3(0.6f, 0.3f, Vector3.Distance(from, to) + 0.6f), "바닥");
                tgt.transform.rotation = Quaternion.LookRotation(dir);
                where[kind] = "출입문 앞 닦은 바닥";
                return true;
            }
        }
        return false;
    }

    // 잡무의 이상 변형을 지금 켠다 (일을 마친 뒤에 나타난다)
    public void ActivateOdd(string kind) { Activate(kind); }
}
