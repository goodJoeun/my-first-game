using System.Collections.Generic;
using UnityEngine;

// 워크인 냉장고 (PLAN_NEXT 4단계 잡무), 3D 쪽 런타임. 공간은 Editor/StoreWalkIn.cs 가 짓는다 (좌표 StoreLayout.WalkIn*).
//  - 냉장고 칸 뒤는 보이게 열려 있지만 걸어서 지나갈 수는 없다 (보이지 않는 막이 냉장고 뒤에 있다).
//  - 문간의 비닐 커튼은 지나가면 젖혀졌다 돌아온다.
//  - 안에는 냉장실 압축기 소리가 깔린다.
public partial class StoreWorld
{
    readonly List<Transform> walkInStrips = new List<Transform>();
    readonly List<float> walkInStripAngles = new List<float>();

    // 순찰 중 플레이어가 워크인 냉장고 안에 있다
    public bool InWalkIn { get { return patrolling && walker != null && StoreLayout.InWalkIn(walker.transform.position); } }

    // 계산대 앞까지 왔다 (호출벨·워크인 차임은 계산대까지 걸어가면 받은 것이다, Docs/RULES.md 10-2). 매장 순찰에서만.
    public bool NearCounterDesk
    {
        get
        {
            if (!patrolling || outsideMode || walker == null) return false;
            var p = walker.transform.position;
            float dx = p.x - 0.35f, dz = p.z - 0.15f;   // 호출벨 자리 (CounterBell)
            return dx * dx + dz * dz <= RunRules.CounterAnswerDist * RunRules.CounterAnswerDist;
        }
    }

    void SetupWalkIn()
    {
        if (storeRoot == null) return;
        // 냉장고 칸 뒤의 막: 상품 사이로 보이기만 한다 (매장 쪽에서는 유리문·상품이 먼저 막는다)
        var back = new GameObject("Fridge_BackBlocker");
        back.transform.SetParent(storeRoot, false);
        back.transform.position = new Vector3(StoreLayout.HalfWidth, 1.2f, StoreLayout.FridgeCenter.z);
        back.AddComponent<BoxCollider>().size = new Vector3(0.1f, 2.4f, StoreLayout.FridgeLength);

        walkInStrips.Clear();
        walkInStripAngles.Clear();
        foreach (var t in storeRoot.GetComponentsInChildren<Transform>())
            if (t.name == "WalkIn_StripPivot") { walkInStrips.Add(t); walkInStripAngles.Add(0f); }
        if (walkInStrips.Count > 0)
            Hum("fridge_hum", new Vector3((StoreLayout.HalfWidth + StoreLayout.WalkInInnerX) / 2f, 2.0f, (StoreLayout.WalkInZ0 + StoreLayout.WalkInZ1) / 2f), 0.5f, 4.5f);
    }

    // UpdatePatrol 에서: 플레이어가 비닐 커튼을 지나가면 젖힌다 (나가는 쪽으로)
    void UpdateWalkIn(Vector3 player)
    {
        for (int i = 0; i < walkInStrips.Count; i++)
        {
            var p = walkInStrips[i];
            if (p == null) continue;
            float dz = Mathf.Abs(player.z - p.position.z), dx = player.x - p.position.x;
            float target = 0f;
            if (dz < 0.42f && Mathf.Abs(dx) < 0.45f)
            {
                float push = (1f - dz / 0.42f) * (1f - Mathf.Abs(dx) / 0.45f * 0.5f);
                target = -Mathf.Sign(dx == 0f ? 1f : dx) * Mathf.Lerp(10f, 72f, push);
            }
            float a = Mathf.MoveTowards(walkInStripAngles[i], target, (target == 0f ? 90f : 260f) * Time.deltaTime);
            walkInStripAngles[i] = a;
            p.localRotation = Quaternion.Euler(0, 0, a);
        }
    }

    // ------------------------------------------------------------ 들여다보는 사람 (잡무 이상 변형 walkin_watcher)
    // 처음엔 빈 칸 너머 매장 쪽에서 냉장고를 들여다본다(0). 한 번 보고 나서 눈을 떼면, 워크인 안에 있는 동안
    // 계산대 앞 손님 자리로 옮겨 서서 워크인 쪽을 본다(1). 거기서도 보고 눈을 떼면 워크인 문 바로 앞에 와 있다(2).
    // 옮기는 것은 지금 자리도 새 자리도 화면에 보이지 않을 때뿐이다. 판정 영역이 같이 옮겨 가고, 어디서든 신고하면 사라진다.
    Transform wwFigure;
    BoxCollider wwTarget;
    string wwKind;
    int wwStage;
    float wwSince, wwSeenFor, wwUnseenFor;

    public int WalkInWatcherStage { get { return wwFigure != null ? wwStage : -1; } }

    void BeginWalkInWatcher(Transform fig, BoxCollider box, string kind)
    {
        wwFigure = fig;
        wwTarget = box;
        wwKind = kind;
        wwStage = 0;
        wwSince = Time.time;
        wwSeenFor = wwUnseenFor = 0f;
    }

    static Vector3 WatcherCounterSpot { get { return StoreLayout.CounterSpot + new Vector3(0.12f, 0, 0.06f); } }
    static Vector3 WatcherDoorSpot { get { return new Vector3(StoreLayout.HalfWidth - 0.72f, 0, (StoreLayout.WalkInDoorZ0 + StoreLayout.WalkInDoorZ1) / 2f); } }

    // UpdatePatrol 에서
    void UpdateWalkInWatcher(Vector3 player)
    {
        if (wwFigure == null) return;
        bool seen = SeenThroughFridge(wwFigure.position);
        if (seen) { wwSeenFor += Time.deltaTime; wwUnseenFor = 0f; }
        else wwUnseenFor += Time.deltaTime;
        bool looked = wwSeenFor >= 0.8f || (wwStage == 0 && Time.time - wwSince > 15f);
        if (!looked || wwUnseenFor < 0.4f || !StoreLayout.InWalkIn(player)) return;
        if (wwStage == 0 && !SeenThroughFridge(WatcherCounterSpot))
        {
            var to = player - WatcherCounterSpot;
            MoveWalkInWatcher(1, WatcherCounterSpot, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, Lang.T("계산대 앞 손님 자리"));
        }
        else if (wwStage == 1 && !SeenThroughFridge(WatcherDoorSpot))
            MoveWalkInWatcher(2, WatcherDoorSpot, 90f, Lang.T("워크인 냉장고 문 바로 앞"));
    }

    void MoveWalkInWatcher(int stage, Vector3 at, float yaw, string place)
    {
        wwStage = stage;
        wwSeenFor = wwUnseenFor = 0f;
        wwFigure.position = at;
        wwFigure.rotation = Quaternion.Euler(0, yaw + Random.Range(-5f, 5f), 0);
        if (wwTarget != null)
        {
            wwTarget.transform.position = at + Vector3.up * 0.95f;
            wwTarget.size = new Vector3(0.8f, 1.9f, 0.8f);
            targetInfo[wwTarget] = new KeyValuePair<string, string>(wwKind, Lang.T("사람"));
        }
        where[wwKind] = place;
    }

    // 사람 하나가 지금 화면에 보이는지. 냉장고 유리·뒤 막은 투명하게 본다 (워크인 안에서 칸 너머로 보이므로).
    bool SeenThroughFridge(Vector3 pos)
    {
        var cam = Camera.main;
        if (cam == null) return false;
        var from = cam.transform.position;
        for (int i = 0; i < 2; i++)
        {
            var p = pos + Vector3.up * (i == 0 ? 1.55f : 1.0f);
            var v = cam.WorldToViewportPoint(p);
            if (v.z <= 0.1f || v.x < -0.03f || v.x > 1.03f || v.y < -0.05f || v.y > 1.05f) continue;
            var dir = p - from;
            float len = dir.magnitude;
            bool blocked = false;
            foreach (var h in Physics.RaycastAll(from, dir / len, len - 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (h.collider == walker) continue;
                string n = h.collider.name;
                if (n.StartsWith("Fridge") || (h.collider.transform.parent != null && h.collider.transform.parent.name.StartsWith("Fridge"))) continue;
                blocked = true;
                break;
            }
            if (!blocked) return true;
        }
        return false;
    }

    // 매장 쪽 출입문 차임 (워크인 안에서 듣는다: 멀고 작게)
    public void DoorChimeFar()
    {
        if (chime != null) audioSource.PlayOneShot(chime, 0.32f);
    }
}
