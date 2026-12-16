using System.Collections.Generic;
using UnityEngine;

// 손으로 하는 일: 물건을 집고, 들고(안고) 걷고, 내려놓는다. 걸음(Step)이 자세를 잡은 뒤 팔을 덮어쓴다.
// 눈 깜빡임과 고개(바라보는 곳)도 여기서 한다.
public partial class ProceduralWalk
{
    public enum Pose
    {
        Free,     // 걸음에 맞춰 흔든다
        Front,    // 물건을 들고 팔꿈치를 굽혀 몸 앞에
        Cradle,   // 아래팔로 배 앞에 여러 개를 안는다: 물건은 아래팔과 배 사이에, 손은 맨 끝 것을 감싼다
        Reach,    // reachAt(세계 좌표)으로 손을 뻗는다
        Both,     // 두 손으로 큰 물건을 앞에 든다
        Face,     // 물건을 얼굴 앞으로 들어 살펴본다
    }

    public float front = 0.12f;               // 가슴·배의 앞면 (모델 공간 z)
    public float frontHigh = 0.12f;           // 가슴 위쪽(키의 72~82%)의 앞면: 키 큰 물건의 윗부분이 가슴을 뚫지 않게
    public SkinnedMeshRenderer skin;
    public Vector3? lookAt;                   // 바라보는 곳 (세계 좌표)
    public Transform lookTarget;              // lookAt 이 비어 있을 때 계속 따라 보는 상대 (계산대 앞 손님 → 점원의 눈). 손이 물건으로 갈 때만 lookAt 이 이긴다
    Vector3? LookPoint { get { return lookAt.HasValue ? lookAt : lookTarget != null ? lookTarget.position : (Vector3?)null; } }
    public float crouch;                      // 쪼그려 앉는 정도 (0~1)
    public bool cradleLeft = true;            // 물건을 안는 팔
    public float elbowOut = 0.45f;             // 팔꿈치가 바깥으로 벌어지는 버릇
    public float crossOut = 1f;                // 몸 가운데를 넘어 뻗을 때 팔꿈치를 앞으로 드는 정도 (0 이면 옆구리에 둔다)
    public float elbowDrop = 1f;               // 팔꿈치가 처지는 정도 (계산대 위에서 일할 때는 윗판에 안 닿게 덜 처진다)
    public ProceduralWalk follow;             // 두 손을 이 몸과 똑같이 움직인다 (CCTV 속 나 ← 화면 앞의 내 팔, StoreWorld.CounterHands.cs)
    public float handTempo = 1f;              // 손놀림의 빠르기 (사람마다 다르다)
    public bool armOnly;                      // 팔만 뻗는다: 손이 닿지 않아도 허리를 굽히거나 가슴을 돌리지 않는다 (가리키는 손님, StoreWorld.Unease.cs)
    float crouchNow;
    Transform bothItem;                       // 두 손으로 든 물건
    float bothH, bothHalf;
    Quaternion bothTurn;

    class HandState
    {
        public Limb limb;
        public Transform fingers, tips;
        public Pose pose;
        public Vector3 reachAt, at, vel;      // at: 손목의 자리 (모델 공간)
        public float w, curl = 16f, curlWant = 16f, settle = 0.12f;
        public Transform item;                // 쥔 물건
        public float itemH, itemR;
        public Quaternion turn;               // 쥔 물건의 방향 (몸 기준)
        public Transform extra;               // 함께 쥔 두 번째 물건
        public float extraX;                  // 첫 물건 옆으로 벌어진 거리
        public bool top;                      // 위에서 집는다 (손바닥이 아래)
        public float topNow, roll, tilt;
        public Transform hang;                // 손잡이를 쥐고 늘어뜨린 것 (봉투): 원점이 손잡이
        public float hangLen, hangClear;      // 손잡이에서 무게중심까지, 몸 가운데에서 떨어져야 하는 거리
        public Vector3 hangTip, hangPrev;     // 손잡이에서 무게중심까지 (세계 방향, 이번·지난 프레임. 12-11 부터 손잡이 기준)
        public Vector3 hangPivot, hangVel;    // 지난 프레임의 손잡이 자리·빠르기
        public bool hangSet;
        public float hangAge;                 // 걸고 나서 지난 시간 (처음에는 다리에서 천천히 밀어낸다)
        public float caneLen;                 // 0 보다 크면 지팡이: 빈손으로 걸을 때 끝을 바닥에 짚는다 (손잡이에서 끝까지 길이)
        public bool caneOn;                   // 지난 프레임에 짚고 있었다
        public Vector3 canePlant, caneFrom;   // 짚은 자리 (세계 좌표), 옮겨 짚기 시작한 자리
        public float caneSwing = 1f;          // 옮겨 짚는 중 (0→1)
        public float clench;                  // 빈손이어도 이만큼 쥔다 (봉투 손잡이를 잡고 있을 때)
        public Transform bar;                 // 쥐고 미는 손잡이 (수레). 손은 bar 의 barLocal 을 따라간다
        public Vector3 barLocal;
        public float hug;                     // 안는 자세로 들어선 정도 (팔꿈치를 앞으로 모은다)
        public Vector3 guard;                 // 계산대 속으로 들어가지 않게 밀어낸 만큼 (Guard)
        public int guardSide;                 // 밀어내는 쪽: 1 위, 2 손님 쪽, 3 점원 쪽
        public float cross;                   // 뻗는 손이 몸 가운데를 넘어 반대쪽으로 간 정도 (0~1)
    }

    // 팔에 안은 물건 하나. 자리는 아래팔을 따라 손 쪽 끝에서 s 만큼 팔꿈치 쪽, 아래팔에서 몸 쪽으로 off, 밑면은 아래팔 높이에서 lift.
    class Held
    {
        public Transform t;
        public Vector3 size;
        public Quaternion turn;
        public int layer;                     // 0 아래팔 바로 안쪽, 1 그 안쪽 (가슴에 닿는 줄: 첫 줄이 다 찼을 때)
        public float s, off, lift;
        public bool along;                    // 긴 것(우산): 아래팔을 따라 눕힌다
        public float tilt, yaw, roll;         // 하나하나 조금씩 비뚤게 (윗부분은 몸에 기댄다)
        public Vector3 local;                 // 아래팔 뼈 기준 자리: 안는 자세가 아닐 때(쏟아 놓을 때)는 그대로 붙어 간다
        public Quaternion localRot;
        public bool placed;
        public Vector3 fromPos;               // 손에서 팔로 옮겨 오는 동안
        public Quaternion fromRot;
        public float blend;
    }

    HandState handL, handR;
    readonly List<Held> cradled = new List<Held>();
    float cradleDepth = 0.11f, cradleWidth = 0.08f;   // 안은 더미의 두께(아래팔 굵기 포함)·길이 (모델 공간, 키 1.7m 기준)
    const float ForearmR = 0.036f;                     // 아래팔(소매 포함)의 반지름
    const float CradleSpan = 0.25f;                    // 아래팔과 손바닥을 따라 나란히 안을 수 있는 길이
    // 안은 손의 손가락 굽힘. 맨 끝 물건을 손이 받치는데, 예전(46°)에는 손가락이 그 물건 속으로 파고들었다 (12-12)
    const float CradleCurl = 22f;
    const float CradleTip = 0.018f;                    // 더미 끝이 손목에서 손 쪽으로 이만큼 (키 비율). 예전 0.028 은 손바닥 한가운데라 손이 맨 끝 것에 묻혔다
    float reachLean, reachTwist, lookYaw, lookPitch, lookLean, lidDown, blinkAt = -1f, glanceAt, glanceYaw;
    // 내려다볼 때 (12-12 사용자: "숙인 얼굴이 어색하다"): 계산대를 볼 때 고개가 늘 38° 까지 꺾여 얼굴이 납작하게 눌려 보였다 (몸을 3~8° 만 숙여도).
    // 사람은 고개를 20° 남짓만 숙이고 나머지는 눈을 내리깔고(위 눈꺼풀이 반쯤 내려온다) 윗몸을 조금 더 숙인다.
    const float LookDownHead = 20f;     // 고개가 이만큼까지는 그대로 숙인다
    const float LookDownSoft = 0.22f;   // 그 너머는 이 비율만 고개로
    const float LookDownLean = 0.35f;   // 그 너머의 이 비율은 윗몸으로 (도)
    const float LookDownLid = 0.38f;    // 많이 내려다볼 때 위 눈꺼풀이 내려오는 정도 (_Blink)
    MaterialPropertyBlock block;
    static readonly int BlinkId = Shader.PropertyToID("_Blink");

    HandState Hand(bool left)
    {
        if (!ready) Init();
        return left ? handL : handR;
    }

    void InitHands()
    {
        handL = new HandState { limb = armL, fingers = Find("Fingers_L"), tips = Find("Tips_L") };
        handR = new HandState { limb = armR, fingers = Find("Fingers_R"), tips = Find("Tips_R") };
        blinkAt = UnityEngine.Random.Range(0.5f, 4f);
    }

    public bool HasHands { get { if (!ready) Init(); return handR != null && handR.limb != null && handR.limb.end != null; } }

    public void SetPose(bool left, Pose pose, float settle = 0.12f)
    {
        var h = Hand(left);
        if (h == null) return;
        h.pose = pose;
        h.settle = settle;
        if (h.item == null && h.hang == null) h.curlWant = h.clench > 0f ? h.clench : pose == Pose.Reach ? 8f : pose == Pose.Cradle ? CradleCurl : 16f;
    }

    // 빈손으로 무언가(봉투 손잡이)를 쥔다. 0 이면 놓는다.
    public void Clench(bool left, float curl)
    {
        var h = Hand(left);
        if (h == null) return;
        h.clench = curl;
        if (h.item == null && h.hang == null) h.curlWant = curl > 0f ? curl : h.pose == Pose.Reach ? 8f : 16f;
    }

    // 손바닥이 at 에 닿게 뻗는다. settle: 다가가는 빠르기 (작을수록 빠르다)
    public void Reach(bool left, Vector3 at, float settle = 0.13f)
    {
        var h = Hand(left);
        if (h == null) return;
        h.bar = null;
        h.reachAt = at;
        SetPose(left, Pose.Reach, settle / Mathf.Max(0.4f, handTempo));
    }

    // follow 의 두 손이 가는 곳으로 내 손도 간다. 팔꿈치와 허리 숙임은 내가 선 자리에 맞게 따로 풀린다
    void FollowHands()
    {
        for (int i = 0; i < 2; i++)
        {
            HandState h = Hand(i == 0), o = follow.Hand(i == 0);
            if (h == null || o == null) continue;
            h.pose = o.pose; h.reachAt = o.reachAt; h.settle = o.settle; h.top = o.top;
            h.clench = o.clench; h.curlWant = o.curlWant;
        }
    }

    // 움직이는 손잡이(수레)를 위에서 움켜쥐고 따라간다. 손잡이가 없어지면 저절로 놓는다.
    public void HoldBar(bool left, Transform bar, Vector3 local, float settle = 0.18f)
    {
        var h = Hand(left);
        if (h == null || bar == null) return;
        h.bar = bar;
        h.barLocal = local;
        h.reachAt = bar.TransformPoint(local);
        h.top = true;
        h.clench = 64f;
        SetPose(left, Pose.Reach, settle);
    }

    public void ReleaseBar(bool left)
    {
        var h = Hand(left);
        if (h == null || ReferenceEquals(h.bar, null)) return;
        h.bar = null;
        h.top = false;
        h.clench = 0f;
        SetPose(left, Pose.Free, 0.25f);
    }

    // 손잡이가 움직인 만큼 손이 갈 곳을 옮긴다
    void FollowBar(HandState h)
    {
        if (h == null || ReferenceEquals(h.bar, null)) return;
        if (h.bar == null) { ReleaseBar(h == handL); return; }
        if (h.pose == Pose.Reach) h.reachAt = h.bar.TransformPoint(h.barLocal);
    }

    // 다음에 집을 때 위에서 잡을지 (낮고 작은 물건), 옆에서 감쌀지
    public void GripFrom(bool left, bool top) { var h = Hand(left); if (h != null) h.top = top; }

    // 두 손으로 center 를 양옆에서 잡으러 간다
    public void ReachBoth(Vector3 center, float half, float settle = 0.13f)
    {
        var side = transform.right * half;
        Reach(true, center - side, settle);
        Reach(false, center + side, settle);
    }

    public void GripBoth(Transform item, float h, float half, Quaternion turn)
    {
        bothItem = item; bothH = h; bothHalf = half; bothTurn = turn;
        SetPose(true, Pose.Both, 0.16f);
        SetPose(false, Pose.Both, 0.16f);
    }

    public Transform BothItem { get { return bothItem; } }
    public Transform ReleaseBoth() { var t = bothItem; bothItem = null; return t; }
    public Vector3 BothPalm { get { return (Palm(true) + Palm(false)) / 2f; } }

    // 쥔 손에 같은 물건을 하나 더
    public void GripExtra(bool left, Transform item, float apart) { var h = Hand(left); if (h == null) return; h.extra = item; h.extraX = apart; h.curlWant = Mathf.Min(h.curlWant, 26f); }
    public Transform ReleaseExtra(bool left) { var h = Hand(left); if (h == null) return null; var t = h.extra; h.extra = null; return t; }
    // 쥔 물건의 방향을 바꾼다 (살펴볼 때 돌려 본다)
    public void Turn(bool left, Quaternion turn) { var h = Hand(left); if (h != null) h.turn = turn; }

    // 지금 손바닥의 자리 (세계 좌표)
    public Vector3 Palm(bool left)
    {
        var h = Hand(left);
        return h == null || h.limb.end == null ? transform.position : h.limb.end.TransformPoint(GripLocal(h, 0f));
    }

    public Transform ItemIn(bool left) { var h = Hand(left); return h != null ? h.item : null; }
    public int Cradled { get { return cradled.Count; } }
    public Transform CradledAt(int i) { return cradled[i].t; }

    // 물건을 쥔다. h: 높이, r: 손바닥에서 가운데까지. 물건의 방향은 몸에 대해 turn 만큼 돌아 선다.
    // curl: 손가락을 굽히는 정도를 정해 줄 때 (납작한 것은 거의 편다). 음수면 굵기로 정한다
    // curl: 손가락 굽힘 (주지 않으면 굵기에 맞춰). 손 모델의 손가락은 기준 자세에서 이미 반쯤 굽어 있어 음수면 편다
    public void Grip(bool left, Transform item, float h, float r, Quaternion turn, float curl = float.NaN)
    {
        var s = Hand(left);
        if (s == null) return;
        s.item = item;
        s.itemH = h;
        s.itemR = r;
        s.turn = turn;
        // 가는 것은 깊이, 굵은 것은 얕게 감싼다
        s.curlWant = !float.IsNaN(curl) ? curl : Mathf.Lerp(70f, 22f, Mathf.InverseLerp(0.010f, 0.075f, r));
    }

    public Transform Release(bool left)
    {
        var s = Hand(left);
        if (s == null) return null;
        var t = s.item;
        s.item = null;
        s.curlWant = s.hang != null ? 64f : s.clench > 0f ? s.clench : s.pose == Pose.Reach ? 8f : 16f;
        return t;
    }

    // 손잡이를 쥐고 늘어뜨린다 (봉투). item 의 원점이 손잡이, len 은 손잡이에서 무게중심까지.
    // clear: 무게중심이 몸 가운데에서 옆으로 떨어져 있어야 하는 거리 (다리를 뚫지 않게)
    public void Hang(bool left, Transform item, float len, float clear)
    {
        var h = Hand(left);
        if (h == null) return;
        h.hang = item; h.hangLen = len; h.hangClear = clear; h.hangSet = false;
        h.caneLen = 0f; h.caneOn = false;
        h.clench = 0f;
        h.curlWant = 64f;
    }

    // 지팡이 삼아 짚는 것 (할아버지의 접은 우산). 빈손으로 걸을 때는 손을 옆구리 조금 앞에 두고 끝을 바닥에 짚었다가
    // 몸이 나아가면 들어서 앞에 다시 짚는다. 물건을 집거나 안을 때는 Hang 처럼 늘어뜨린다. shaft: 손잡이에서 끝까지
    public void Cane(bool left, Transform item, float len, float clear, float shaft)
    {
        Hang(left, item, len, clear);
        var h = Hand(left);
        if (h != null) h.caneLen = shaft;
    }

    bool Caning(HandState h) { return h.hang != null && h.caneLen > 0f && h.pose == Pose.Free && h.item == null && h.bar == null; }

    public Transform HangIn(bool left) { var h = Hand(left); return h != null ? h.hang : null; }

    public Transform ReleaseHang(bool left)
    {
        var h = Hand(left);
        if (h == null) return null;
        var t = h.hang;
        h.hang = null;
        h.caneLen = 0f; h.caneOn = false;
        h.clench = 0f;
        if (h.item == null) h.curlWant = h.pose == Pose.Reach ? 8f : 16f;
        return t;
    }

    // 팔에 안는다 (cradleLeft 쪽 팔). size: 물건의 크기 (밑면 가운데가 원점). 지금 자리에서 안길 자리로 옮겨 온다.
    public void Cradle(Transform item, Vector3 size, Quaternion turn)
    {
        if (!ready) Init();
        cradled.Add(new Held
        {
            t = item, size = size, turn = turn,
            tilt = UnityEngine.Random.Range(6f, 12f), yaw = UnityEngine.Random.Range(-7f, 7f), roll = UnityEngine.Random.Range(-4f, 4f),
            fromPos = item.position, fromRot = item.rotation,
        });
        Layout();
        SetPose(cradleLeft, Pose.Cradle);
    }

    public void Cradle(Transform item, float h, Quaternion turn) { Cradle(item, new Vector3(0.07f, h, 0.07f), turn); }

    public Transform Uncradle(int i)
    {
        var t = cradled[i].t;
        cradled.RemoveAt(i);
        Layout();
        return t;
    }

    // 안은 물건의 자리를 정한다: 아래팔 바로 안쪽에 한 줄로, 두꺼운 것(캔·병)은 틈이 넓은 손 쪽에, 납작한 것(과자 봉지)은
    // 팔꿈치 쪽에. 한 줄이 차면 가슴에 붙는 안쪽 줄로. 물건은 아래팔에 얹혀 가슴에 기대고, 아래팔이 아랫부분 앞을 가로지른다.
    void Layout()
    {
        float k = height / 1.7f, span = CradleSpan * k, arm = ForearmR * k;
        var used = new float[2];
        var depth = new float[2];
        var order = new List<Held>(cradled);
        order.Sort((a, b) => b.size.z.CompareTo(a.size.z) != 0 ? b.size.z.CompareTo(a.size.z) : cradled.IndexOf(a).CompareTo(cradled.IndexOf(b)));
        foreach (var c in order)
        {
            c.along = c.size.y > 0.30f;
            if (c.along) continue;
            int layer = used[0] > 0f && used[0] + c.size.x > span ? 1 : 0;
            c.layer = layer;
            c.s = used[layer] + c.size.x * 0.5f;
            used[layer] += c.size.x + 0.004f;
            depth[layer] = Mathf.Max(depth[layer], c.size.z);
        }
        foreach (var c in cradled)
        {
            if (c.along) { c.s = span * 0.45f; c.off = arm * 0.4f + c.size.x * 0.5f; c.lift = arm * 0.6f; continue; }
            if (c.layer == 0) { c.off = arm + c.size.z * 0.5f; c.lift = -c.size.y * 0.18f; }
            else { c.off = arm + depth[0] + 0.004f + c.size.z * 0.5f; c.lift = -c.size.y * 0.12f + 0.012f * k; }
            if (c.blend >= 1f) { c.fromPos = c.t != null ? c.t.position : Vector3.zero; c.fromRot = c.t != null ? c.t.rotation : Quaternion.identity; c.blend = 0f; }
        }
        cradleDepth = (arm + Mathf.Max(0.05f, depth[0] + (depth[1] > 0f ? depth[1] + 0.004f : 0f))) / k;
        cradleWidth = Mathf.Max(0.06f * k, Mathf.Max(used[0], used[1])) / k;
    }

    // 이것까지 안으면 두 줄 모두 넘치는지 (넘치면 마지막 것은 다른 손에 든다)
    public bool CradleFull(Vector3 size)
    {
        if (size.y > 0.30f) return false;
        float k = height / 1.7f, span = CradleSpan * k, used = size.x;
        foreach (var c in cradled) if (!c.along) used += c.size.x + 0.004f;
        return used > span * 2f;
    }

    // 안는 자세에서 손목이 갈 곳 (모델 공간): 팔꿈치를 옆구리 앞으로 모으고, 아래팔이 명치 아래에서 더미 앞을 가로질러
    // 몸 가운데를 조금 넘어간다.
    Vector3 CradleWrist(Vector3 shoulder, HandState h)
    {
        float k = height / 1.7f;
        // 손목은 몸 가운데쯤, 명치 아래 높이. 예전에는 가슴 높이에서 가운데를 10cm 넘겨 잡아 팔꿈치가 가슴 앞으로 들렸고,
        // 옆·뒤에서 보면 팔을 어깨 높이로 치켜든 것처럼 보였다 (12-11)
        float across = Mathf.Clamp(0.15f + cradleWidth * 0.2f, 0.16f, 0.20f);
        var want = shoulder + new Vector3(-h.limb.side * across, -0.235f, 0f) * k;
        want.z = Mathf.Max(front, 0.10f * k) + (cradleDepth + 0.006f) * k;
        return want;
    }

    // 다음 물건이 안길 자리 (다른 손이 여기로 가져간다). 팔이 아직 안는 자세가 아니어도 그 자세를 기준으로.
    public Vector3 CradleMouth()
    {
        if (!ready) Init();
        float k = height / 1.7f;
        var h = cradleLeft ? handL : handR;
        var wrist = CradleWrist(ShoulderRest(h), h);
        float used = 0f;
        foreach (var c in cradled) if (!c.along && c.layer == 0) used = Mathf.Max(used, c.s + c.size.x * 0.5f);
        var toElbow = new Vector3(h.limb.side * 0.95f, -0.06f, -0.30f).normalized;
        return transform.TransformPoint(wrist + toElbow * (used + 0.06f * k) + new Vector3(0, 0.05f * k, -(ForearmR + 0.035f) * k));
    }

    // ------------------------------------------------------------ 자세

    Vector3 ShoulderRest(HandState h)
    {
        if (!ready) Init();
        float sq = crouchNow * crouchNow * (3f - 2f * crouchNow), k = height / 1.7f;
        return hipsBase + new Vector3(0, -0.40f * sq * k, (-0.13f + 0.20f) * sq * k) + spine.localPosition + chest.localPosition + h.limb.up.localPosition;
    }

    public float ArmReach { get { return armR.la + armR.lb + 0.050f * height; } }

    // 손이 닿지 않으면 허리를 굽히고 그쪽 어깨를 내민다 (Step 이 몸통을 잡기 전에 부른다).
    void PrepareReach(float dt)
    {
        float lean = 0f, twist = 0f;
        FollowBar(handL);
        FollowBar(handR);
        float f = 1f - Mathf.Exp(-dt * 6.5f), k = height / 1.7f;
        for (int i = 0; i < 2; i++)
        {
            var h = i == 0 ? handL : handR;
            if (h == null || h.limb == null) continue;
            float cross = 0f;
            if (h.pose == Pose.Reach)
            {
                var s = ShoulderRest(h);
                var at = transform.InverseTransformPoint(h.reachAt);
                var to = at - s;
                float need = to.magnitude - ArmReach * 0.90f, arm = Mathf.Max(0.3f, s.y - hipsBase.y);
                lean = Mathf.Max(lean, Mathf.Clamp(need / arm * Mathf.Rad2Deg * 1.15f, 0f, 38f) + 3f);
                // 몸 가운데를 넘어 반대쪽으로 뻗을수록 가슴을 그쪽으로 더 돌리고(뻗는 어깨가 앞으로 나온다) 팔꿈치를 앞·바깥으로 든다.
                // 그러지 않으면 팔꿈치가 옆구리에 남고 아래팔이 가슴을 뚫고 지나갔다 (봉투에 담기, 안은 것 꺼내기)
                cross = crossOut * Mathf.Clamp01((-h.limb.side * (at.x - hipsBase.x) + 0.06f * k) / (0.30f * k));
                if (armOnly) cross = 0f;
                twist += -h.limb.side * (Mathf.Clamp(6f + need * 40f, 4f, 16f) + cross * 18f);
            }
            h.cross = Mathf.Lerp(h.cross, cross, f);
        }
        if (armOnly) lean = twist = 0f;
        reachLean = Mathf.Lerp(reachLean, lean, f);
        reachTwist = Mathf.Lerp(reachTwist, twist, f);
    }

    void Hands(float dt)
    {
        if (handL == null || handL.limb == null || handL.limb.end == null) return;
        HandStep(handL, dt);
        HandStep(handR, dt);
        Guard(handL, dt);
        Guard(handR, dt);
        Place(handL);
        Place(handR);
        PlaceHang(handL, dt);
        PlaceHang(handR, dt);
        if (bothItem != null)
        {
            var rot = transform.rotation * bothTurn;
            bothItem.SetPositionAndRotation(BothPalm - rot * Vector3.up * (bothH * 0.5f), rot);
        }
        PlaceCradled(dt);
    }

    // 안은 물건: 안는 자세면 아래팔과 배 사이에 (아래팔이 앞을 가로지른다), 아니면 아래팔에 붙은 채로 따라간다
    void PlaceCradled(float dt)
    {
        if (cradled.Count == 0) return;
        var hs = cradleLeft ? handL : handR;
        var l = hs.limb;
        float k = height / 1.7f;
        bool hugging = hs.pose == Pose.Cradle && hs.w > 0.5f;
        Vector3 elbow = l.low.position, wrist = l.end.position;
        var f = wrist - elbow;
        if (f.sqrMagnitude < 1e-6f) return;
        f.Normalize();
        var up = transform.up;
        var tip = wrist + f * (CradleTip * height);              // 손바닥 뿌리쯤: 맨 끝 것은 손이 받친다
        var n = Vector3.Cross(up, f);                            // 아래팔에서 몸 쪽 (수평)
        if (Vector3.Dot(n, -transform.forward) < 0f) n = -n;
        if (n.sqrMagnitude < 1e-4f) n = -transform.forward;
        n.Normalize();
        // 배의 앞면 (가슴뼈를 따라 기운다). 뼈는 돌지 않은 기준 자세에서 모델 공간과 축이 같다.
        var rest = hipsBase + spine.localPosition + chest.localPosition;
        var belly = chest.TransformPoint(new Vector3(-rest.x, 0f, Mathf.Max(front, 0.10f * k) - rest.z));
        var bellyN = chest.TransformDirection(Vector3.forward).normalized;
        for (int i = 0; i < cradled.Count; i++)
        {
            var c = cradled[i];
            if (c.t == null) continue;
            Vector3 pos;
            Quaternion rot;
            if (hugging || !c.placed)
            {
                var along = tip - f * c.s;
                if (c.along)
                {
                    rot = Quaternion.LookRotation(-n, f);
                    pos = along + n * c.off + up * c.lift - f * (c.size.y * 0.5f);
                }
                else
                {
                    rot = Quaternion.LookRotation(-n, up) * Quaternion.Euler(-c.tilt, c.yaw, c.roll) * c.turn;
                    pos = along + n * c.off + up * c.lift;
                    // 몸을 뚫지 않게: 뒷면이 배 앞에 오도록 앞으로 민다
                    float gap = Vector3.Dot(pos - belly, bellyN) - c.size.z * 0.5f - 0.004f;
                    // 키 큰 것(과자 봉지)은 윗부분이 가슴 높이까지 올라온다: 배보다 나온 가슴 앞면에도 닿지 않게
                    var topAt = pos + rot * Vector3.up * c.size.y;
                    float high = Mathf.InverseLerp(0.68f, 0.74f, transform.InverseTransformPoint(topAt).y / Mathf.Max(0.5f, height));
                    if (high > 0f)
                        gap = Mathf.Min(gap, Vector3.Dot(topAt - belly, bellyN) - high * Mathf.Max(0f, frontHigh - Mathf.Max(front, 0.10f * k)) - c.size.z * 0.5f - 0.006f);
                    if (gap < 0f) pos -= bellyN * gap;
                }
                c.local = l.low.InverseTransformPoint(pos);
                c.localRot = Quaternion.Inverse(l.low.rotation) * rot;
                c.placed = true;
            }
            else
            {
                pos = l.low.TransformPoint(c.local);
                rot = l.low.rotation * c.localRot;
            }
            if (c.blend < 1f)
            {
                c.blend = Mathf.Min(1f, c.blend + dt / 0.22f);
                float e = c.blend * c.blend * (3f - 2f * c.blend);
                pos = Vector3.Lerp(c.fromPos, pos, e);
                rot = Quaternion.Slerp(c.fromRot, rot, e);
            }
            c.t.SetPositionAndRotation(pos, rot);
        }
    }

    // 손바닥에 쥔 물건의 가운데 (손 뼈 기준): 손가락 뿌리 안쪽
    Vector3 GripLocal(HandState h, float r)
    {
        var dir = h.limb.b.normalized;
        var palm = new Vector3(dir.y * h.limb.side, -dir.x * h.limb.side, 0f);   // 몸 쪽
        return dir * (0.047f * height) + palm * (0.010f * height + r);
    }

    void HandStep(HandState h, float dt)
    {
        var l = h.limb;
        float k = height / 1.7f;
        h.curl = Mathf.Lerp(h.curl, h.curlWant, 1f - Mathf.Exp(-dt * 11f));
        h.topNow = Mathf.MoveTowards(h.topNow, h.top && h.pose != Pose.Cradle && h.pose != Pose.Both && h.pose != Pose.Free ? 1f : 0f, dt * 5f);
        h.hug = Mathf.MoveTowards(h.hug, h.pose == Pose.Cradle ? 1f : 0f, dt * 3.5f);
        bool caning = Caning(h);
        bool on = h.pose != Pose.Free || caning;
        // 기준이 되는 손목 자리를 모델 공간에서 부드럽게 옮긴다
        var now = transform.InverseTransformPoint(l.end.position);
        if (h.w <= 0.001f) { h.at = now; h.vel = Vector3.zero; }
        h.w = Mathf.MoveTowards(h.w, on ? 1f : 0f, dt * (on ? 4.5f : 3.0f));

        var shoulder = transform.InverseTransformPoint(l.up.position);
        Vector3 want = h.at;
        float belly = Mathf.Max(front, 0.10f * k);
        float bob = Mathf.Sin(cycle * Mathf.PI * 4f) * 0.008f * k * amount;
        if (caning)   // 지팡이 손잡이를 쥐고 팔꿈치를 조금 굽힌다. 옮겨 짚을 때 손이 조금 들린다
            want = shoulder + new Vector3(l.side * 0.045f, -0.43f + 0.03f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(h.caneSwing)), 0.13f) * k + Vector3.up * bob;
        switch (h.pose)
        {
            case Pose.Front:
                // 팔꿈치를 옆구리에 붙이고 아래팔은 비스듬히 내린다 (팔을 수평으로 받치면 힘이 들어 보인다)
                want = shoulder + new Vector3(-l.side * 0.030f, -0.405f, 0f) * k;
                want.z = Mathf.Max(shoulder.z + 0.17f * k, belly + 0.075f * k);
                want.y += bob;
                break;
            case Pose.Cradle:
                want = CradleWrist(shoulder, h);
                want.y += bob;
                break;
            case Pose.Both:
                want = new Vector3(hipsBase.x + l.side * (bothHalf + 0.022f * k), shoulder.y - 0.300f * k, 0f);
                want.z = Mathf.Max(shoulder.z + 0.16f * k, belly + 0.075f * k);
                want.y += bob;
                break;
            case Pose.Face:
                want = shoulder + new Vector3(-l.side * 0.115f, -0.115f, 0.265f) * k;
                break;
            case Pose.Reach:
            {
                var at = transform.InverseTransformPoint(h.reachAt);
                var dir = (at - shoulder).normalized;
                float off = 0.010f * height + (h.item != null ? h.itemR : 0.02f);
                want = at - dir * (0.047f * height) + Vector3.Lerp(new Vector3(l.side, 0, 0), Vector3.up, h.topNow) * off;
                break;
            }
        }
        if (on) h.at = Vector3.SmoothDamp(h.at, want, ref h.vel, Mathf.Max(0.02f, h.settle), 6f, dt);
        if (h.w > 0.001f) SolveArm(h, transform.TransformPoint(h.at), h.w * h.w * (3f - 2f * h.w));
        Curl(h);
    }

    public static Bounds? Table;               // 계산대 (세계 좌표, StoreWorld.Patrol.cs)

    // 손이 계산대 속을 지나가지 않게: 손목·손바닥·손끝이 들어가면 들어온 쪽(위 또는 앞)으로 밀어낸다.
    // 물건을 내려놓고 손을 거둘 때 손이 윗판 모서리를 뚫고 내려갔다 (12-13 봇).
    void Guard(HandState h, float dt)
    {
        if (!Table.HasValue || h.bar != null || h.limb.low == null) return;
        var b = Table.Value;
        var wrist = h.limb.end.position;
        bool near = wrist.x > b.min.x - 0.3f && wrist.x < b.max.x + 0.3f && wrist.z > b.min.z - 0.3f && wrist.z < b.max.z + 0.3f;
        if (!near) { h.guard = Vector3.zero; h.guardSide = 0; return; }
        var palm = h.limb.end.TransformPoint(GripLocal(h, 0f));
        var tip = wrist + (palm - wrist).normalized * (0.155f * Mathf.Max(0.01f, transform.lossyScale.y) * (height / 1.7f));
        float up = 0f, front = 0f, back = 0f;
        for (int i = 0; i < 3; i++)
        {
            var p = i == 0 ? wrist : i == 1 ? palm : tip;
            float r = i == 0 ? 0.030f : i == 1 ? 0.022f : 0.008f;
            if (p.x < b.min.x - r || p.x > b.max.x + r || p.z < b.min.z - r || p.z > b.max.z + r || p.y > b.max.y + r) continue;
            up = Mathf.Max(up, b.max.y + r - p.y);
            front = Mathf.Max(front, b.max.z + r - p.z);
            back = Mathf.Max(back, p.z - b.min.z + r);
        }
        var want = Vector3.zero;
        if (up <= 0f) h.guardSide = 0;
        else
        {
            if (h.guardSide == 0) h.guardSide = up <= front && up <= back ? 1 : front <= back ? 2 : 3;
            want = h.guardSide == 1 ? Vector3.up * up : h.guardSide == 2 ? Vector3.forward * front : Vector3.back * back;
        }
        h.guard = Vector3.MoveTowards(h.guard, want, dt * (want.sqrMagnitude > h.guard.sqrMagnitude ? 3f : 0.9f));   // 벗어난 뒤에는 천천히 놓아 준다
        float off = h.guard.magnitude;
        if (off > 0.001f) SolveArm(h, wrist + h.guard, Mathf.Clamp01(off / 0.03f), false);
    }

    // 두 마디 팔을 세계 좌표의 손목 자리로. 팔꿈치는 아래·바깥·뒤로. w 는 걸음의 팔과 섞는 정도.
    void SolveArm(HandState h, Vector3 wrist, float w, bool hand = true)
    {
        var l = h.limb;
        var inv = Quaternion.Inverse(l.up.parent.rotation);
        var d = inv * (wrist - l.up.position);
        float scale = Mathf.Max(0.01f, transform.lossyScale.y);
        d /= scale;
        // 다 펴도 팔꿈치는 조금 굽어 있다 (끝까지 펴면 팔이 곧은 대롱처럼 보인다): 길이의 97% 까지만
        float len = Mathf.Clamp(d.magnitude, Mathf.Abs(l.la - l.lb) + 0.03f, (l.la + l.lb) * 0.97f);
        if (d.sqrMagnitude < 1e-6f) return;
        var dir = d.normalized;
        float cosA = Mathf.Clamp((l.la * l.la + len * len - l.lb * l.lb) / (2f * l.la * len), -1f, 1f);
        var hint = new Vector3(l.side * Mathf.Lerp(elbowOut, 1.1f, h.topNow), -elbowDrop, -0.45f);
        hint = Vector3.Lerp(hint, new Vector3(l.side * 0.85f, -0.30f, 0.60f), h.cross * (1f - h.hug));   // 반대쪽으로 뻗을 때: 팔꿈치를 앞·바깥으로 (아래팔이 가슴 앞을 지난다)
        hint = Vector3.Lerp(hint, new Vector3(l.side * 0.81f, -0.57f, 0.10f), h.hug);   // 안을 때는 팔꿈치가 옆구리 바로 앞·바깥에 낮게: 위팔은 몸 옆에 내려와 있다
        var pole = (hint - dir * Vector3.Dot(hint, dir)).normalized;
        var elbow = dir * (l.la * cosA) + pole * (l.la * Mathf.Sqrt(1f - cosA * cosA));
        Vector3 u = elbow.normalized, f = (dir * len - elbow).normalized;
        var hinge = Vector3.Cross(f, u);
        hinge = hinge.sqrMagnitude > 1e-5f ? hinge.normalized : Vector3.right;

        // 기준 자세에서 팔꿈치가 굽는 축: 팔을 곧게 내렸을 때의 x 축
        float open = Mathf.Atan2(Mathf.Abs(l.a.x), -l.a.y) * Mathf.Rad2Deg;
        var restHinge = Quaternion.Euler(0, 0, l.side * open) * Vector3.right;
        var up = Frame(u, hinge) * Quaternion.Inverse(Frame(l.a.normalized, restHinge));
        var low = Frame(f, hinge) * Quaternion.Inverse(Frame(l.b.normalized, restHinge));
        l.up.localRotation = Quaternion.Slerp(l.up.localRotation, up, w);
        l.low.localRotation = Quaternion.Slerp(l.low.localRotation, Quaternion.Inverse(up) * low, w);
        if (!hand) return;
        // 손목: 쥐고 있으면 손바닥을 세우고, 안을 때는 손바닥이 위를 보게 조금 돌린다
        float rollWant = h.pose == Pose.Cradle ? l.side * -14f : h.pose == Pose.Reach ? l.side * 8f : h.pose == Pose.Face ? l.side * -16f : 0f;
        rollWant = Mathf.Lerp(rollWant, l.side * 78f, h.topNow);
        float tiltWant = h.pose == Pose.Reach ? -14f : h.pose == Pose.Face ? -24f : -6f;
        float mix = 1f - Mathf.Exp(-Time.deltaTime * 9f);
        h.roll = Mathf.Lerp(h.roll, rollWant, mix);
        h.tilt = Mathf.Lerp(h.tilt, tiltWant, mix);
        float roll = h.roll, tilt = h.tilt;
        var palmTurn = Quaternion.AngleAxis(roll, l.b.normalized) * Quaternion.AngleAxis(tilt, restHinge);
        l.end.localRotation = Quaternion.Slerp(l.end.localRotation, palmTurn, w);
    }

    static Quaternion Frame(Vector3 along, Vector3 hinge) { return Quaternion.LookRotation(hinge, -along); }

    void Curl(HandState h)
    {
        if (h.fingers == null) return;
        h.fingers.localRotation = Quaternion.Euler(0, 0, -h.limb.side * h.curl * 0.85f);
        if (h.tips != null) h.tips.localRotation = Quaternion.Euler(0, 0, -h.limb.side * h.curl * 0.95f);
    }

    // 쥔 물건은 손바닥에 붙어 곧게 선다
    void Place(HandState h)
    {
        if (h.item == null) return;
        var c = h.limb.end.TransformPoint(GripLocal(h, h.itemR));
        var rot = transform.rotation * h.turn;
        var foot = c - rot * Vector3.up * (h.itemH * 0.5f);
        if (Table.HasValue)
        {
            // 내려놓으려고 낮출 때 물건 밑이 윗판 속으로 들어가지 않게
            var b = Table.Value;
            if (foot.x > b.min.x && foot.x < b.max.x && foot.z > b.min.z && foot.z < b.max.z && foot.y < b.max.y && c.y > b.max.y) foot.y = b.max.y;
        }
        h.item.SetPositionAndRotation(foot, rot);
        if (h.extra != null) h.extra.SetPositionAndRotation(h.item.position + transform.forward * h.extraX * 0.55f - transform.right * (h.limb.side * h.extraX * 0.75f), rot * Quaternion.Euler(0, 14f, 0));
    }

    // 늘어뜨린 봉투: 손잡이는 손에, 무게중심은 늦게 따라오며 흔들린다. 봉투의 넓은 면은 다리 쪽을 본다.
    void PlaceHang(HandState h, float dt)
    {
        if (h.hang == null) return;
        var pivot = h.limb.end.TransformPoint(GripLocal(h, 0.004f));
        if (Caning(h)) { PlaceCane(h, pivot, dt); return; }
        if (h.caneOn) { h.caneOn = false; h.hangSet = false; }   // 짚다가 물건을 집으면 지금 기울기에서 흔들리기 시작한다
        // 그 팔로 물건을 안고 있으면 끈을 팔뚝(팔꿈치 가까이)에 걸친다: 헬멧·우산이 가슴 앞에 들려 있지 않고 옆구리 아래로 늘어진다 (PLAN_POLISH 4-2)
        if (h.pose == Pose.Cradle && h.limb.low != null) pivot = Vector3.Lerp(h.limb.low.position, pivot, 0.25f);
        else if (h.item != null && h.limb.low != null) pivot = Vector3.Lerp(h.limb.low.position, h.limb.end.position, 0.9f);   // 같은 손에 산 물건을 쥐면 끈을 손목에 건다
        if (!h.hangSet)
        {
            h.hangTip = h.hangPrev = -h.hang.up * h.hangLen;
            h.hangPivot = pivot;
            h.hangVel = new Vector3(float.NaN, 0f, 0f);   // 첫 프레임은 손 빠르기를 모른다: 가속도로 치지 않는다
            h.hangAge = 0f;
            h.hangSet = true;
        }
        // 손잡이 기준 진자 (12-11, 사용자: "봉투가 부자연스럽게 흔들리다가 잡힌다"). 예전에는 세계 좌표 Verlet 이라
        //  ① 손님이 돌아서거나 한 프레임이 길어지면(손이 한 번에 많이 움직이면) 그만큼이 통째로 흔들림이 되어 봉투가 155° 까지 돌았고,
        //  ② 걷는 팔 흔들기(1초 남짓)가 봉투(끈 40cm, 1.3초)의 제 흔들림과 거의 같아 감쇠(3.4/s)로는 ±50° 로 계속 흔들리다가
        //  ③ 다리에 닿는 순간 바깥으로 딱 잘려 '잡히는' 것처럼 보였다.
        // 이제: 손의 가속도만 봉투를 흔든다(손목이 받아 주므로 한도 6 m/s²), 감쇠는 거의 임계(7/s), 기울기는 35° 를 넘으면 부드럽게 되돌리고,
        // 다리에 닿으면 그쪽으로 가던 속도를 버린다(튕기지 않는다). 손이 한 번에 40cm 넘게 옮겨지면(순간이동) 흔들림 없이 따라간다.
        float realDt = Mathf.Max(dt, 1e-4f);
        dt = Mathf.Clamp(dt, 1e-4f, 0.05f);
        h.hangAge += dt;
        var carried = pivot - h.hangPivot;
        h.hangPivot = pivot;
        var vel = carried / realDt;
        var acc = float.IsNaN(h.hangVel.x) ? Vector3.zero : (vel - h.hangVel) / realDt;
        h.hangVel = vel;
        if (carried.sqrMagnitude > 0.4f * 0.4f) { acc = Vector3.zero; h.hangVel = Vector3.zero; h.hangPrev = h.hangTip; }
        acc = Vector3.ClampMagnitude(acc, 6f);
        var r = h.hangTip;
        var swing = (r - h.hangPrev) * Mathf.Exp(-dt * 7f);
        var next = r + swing + (Vector3.down * 9.81f - acc) * (dt * dt);
        next = next.normalized * h.hangLen;
        float tilt = Vector3.Angle(next, Vector3.down);
        if (tilt > 35f)
        {
            var back = Vector3.Slerp(next.normalized, Vector3.down, Mathf.Clamp01((tilt - 35f) / tilt) * 0.6f);
            next = back * h.hangLen;
            r = Vector3.Lerp(r, next, 0.5f);   // 되돌린 만큼 바깥으로 가던 속도도 줄인다
        }
        // 다리에 닿으면 바깥으로 밀린다 (밀린 쪽으로는 속도를 버린다)
        var local = transform.InverseTransformDirection(next);
        float clear = h.hangClear / Mathf.Max(0.01f, transform.lossyScale.x);
        var pivotLocal = transform.InverseTransformPoint(pivot);
        float tipX = pivotLocal.x + local.x / Mathf.Max(0.01f, transform.lossyScale.x);
        if (tipX * h.limb.side < clear)
        {
            // 걸자마자 한 프레임에 10~15° 튀어 나가지 않게 처음 0.3초는 조금씩 (계산대에서 막 든 봉투)
            float ease = Mathf.Lerp(0.12f, 1f, Mathf.Clamp01(h.hangAge / 0.3f));
            local.x += (h.limb.side * clear - tipX) * ease * Mathf.Max(0.01f, transform.lossyScale.x);
            next = transform.TransformDirection(local).normalized * h.hangLen;
            r = next - swing * 0.3f;
        }
        h.hangPrev = r;
        h.hangTip = next;
        var up = -next.normalized;
        var along = Vector3.ProjectOnPlane(transform.forward, up);
        if (along.sqrMagnitude < 1e-5f) along = Vector3.ProjectOnPlane(transform.right, up);
        h.hang.SetPositionAndRotation(pivot, Quaternion.LookRotation(Vector3.Cross(along.normalized, up), up));
    }

    // 짚는 지팡이: 손잡이는 손에, 끝은 바닥의 짚은 자리. 짚은 자리가 손 아래 알맞은 자리에서 22cm 넘게 뒤처지면 들어서 앞으로 옮겨 짚는다.
    void PlaceCane(HandState h, Vector3 pivot, float dt)
    {
        float floor = transform.position.y;
        float drop = Mathf.Clamp(pivot.y - floor, 0.2f, h.caneLen * 0.985f);
        float reach = Mathf.Sqrt(h.caneLen * h.caneLen - drop * drop);
        var flat = (transform.forward * 0.6f + transform.right * (h.limb.side * 0.4f)).normalized;   // 발 앞 바깥쪽
        var ideal = new Vector3(pivot.x, floor, pivot.z) + flat * reach;
        if (!h.caneOn)
        {
            var tip = h.hang.position - h.hang.up * h.caneLen;
            h.caneFrom = new Vector3(tip.x, Mathf.Max(floor, tip.y), tip.z);
            h.canePlant = h.caneFrom;
            h.caneSwing = 0f;
            h.caneOn = true;
        }
        else if (h.caneSwing >= 1f && (ideal - h.canePlant).sqrMagnitude > 0.22f * 0.22f)
        {
            h.caneFrom = h.canePlant;
            h.caneSwing = 0f;
        }
        var at = h.canePlant;
        if (h.caneSwing < 1f)
        {
            h.caneSwing = Mathf.Min(1f, h.caneSwing + Mathf.Clamp(dt, 0f, 0.05f) / 0.28f);
            float u = Mathf.SmoothStep(0f, 1f, h.caneSwing);
            var ahead = ideal - h.caneFrom; ahead.y = 0f;
            var to = ideal + (ahead.sqrMagnitude > 1e-4f ? ahead.normalized * 0.08f : Vector3.zero);
            h.canePlant = Vector3.Lerp(h.caneFrom, to, u);
            at = h.canePlant + Vector3.up * (Mathf.Sin(Mathf.PI * u) * 0.07f);
        }
        var up = (pivot - at).normalized;
        var along = Vector3.ProjectOnPlane(transform.forward, up);
        if (along.sqrMagnitude < 1e-5f) along = Vector3.ProjectOnPlane(transform.right, up);
        h.hang.SetPositionAndRotation(pivot, Quaternion.LookRotation(Vector3.Cross(along.normalized, up), up));
    }

    // ------------------------------------------------------------ 고개와 눈

    // 바라보는 곳으로 고개를 돌린다.
    void Look(float dt, float time)
    {
        float yaw = 0f, pitch = 0f;
        var look = LookPoint;
        if (look.HasValue)
        {
            var d = transform.InverseTransformPoint(look.Value) - (hipsBase + Vector3.up * (height * 0.93f - hipsBase.y));
            yaw = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -62f, 62f);
            pitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -25f, 38f);
            if (time > glanceAt)
            {
                // 예전에는 셋에 한 번 ±22° 로 몇 초씩 눈길을 떼서, 말하는 내내 시선을 피하는 것처럼 보였다 (12-09).
                // 이제는 상대를 계속 보고, 인형처럼 굳지 않을 만큼만 아주 조금 흔들린다.
                glanceAt = time + UnityEngine.Random.Range(1.6f, 4.5f);
                glanceYaw = UnityEngine.Random.Range(-1.5f, 1.5f);
            }
            yaw += glanceYaw;
        }
        // 내려다볼 때: 고개는 LookDownHead 남짓까지만, 나머지는 윗몸과 눈꺼풀로
        float over = Mathf.Max(0f, pitch - LookDownHead);
        float lean = over * LookDownLean, lid = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 34f, pitch)) * LookDownLid;
        pitch -= over * (1f - LookDownSoft);
        float f = 1f - Mathf.Exp(-dt * 5f);
        lookYaw = Mathf.Lerp(lookYaw, yaw, f);
        lookPitch = Mathf.Lerp(lookPitch, pitch, f);
        lookLean = Mathf.Lerp(lookLean, lean, 1f - Mathf.Exp(-dt * 3f));
        lidDown = Mathf.Lerp(lidDown, lid, f);
    }

    void Blink(float time)
    {
        if (skin == null) return;
        float b = 0f;
        if (blinkAt < 0f || blinkAt > time + 8f) blinkAt = time + UnityEngine.Random.Range(1.5f, 5f);
        if (time >= blinkAt)
        {
            float t = (time - blinkAt) / 0.17f;   // 감고 뜨는 데 0.17초
            if (t >= 1f) blinkAt = time + (UnityEngine.Random.value < 0.15f ? 0.12f : UnityEngine.Random.Range(2.0f, 5.5f));
            else b = t < 0.4f ? t / 0.4f : 1f - (t - 0.4f) / 0.6f;
        }
        b = Mathf.Max(b, lidDown);   // 내리깐 눈
        if (block == null) block = new MaterialPropertyBlock();
        skin.GetPropertyBlock(block);
        block.SetFloat(BlinkId, b);
        skin.SetPropertyBlock(block);
    }
}
