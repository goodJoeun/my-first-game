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
        Cradle,   // 아래팔로 배 앞에 여러 개를 안는다
        Reach,    // reachAt(세계 좌표)으로 손을 뻗는다
        Both,     // 두 손으로 큰 물건을 앞에 든다
        Face,     // 물건을 얼굴 앞으로 들어 살펴본다
        Tuck,     // 옆구리에 낀다
    }

    public float front = 0.12f;               // 가슴·배의 앞면 (모델 공간 z)
    public SkinnedMeshRenderer skin;
    public Vector3? lookAt;                   // 바라보는 곳 (세계 좌표)
    public float crouch;                      // 쪼그려 앉는 정도 (0~1)
    public bool cradleLeft = true;            // 물건을 안는 팔
    public float elbowOut = 0.45f;             // 팔꿈치가 바깥으로 벌어지는 버릇
    public float handTempo = 1f;              // 손놀림의 빠르기 (사람마다 다르다)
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
        public Vector3 hangTip, hangPrev;     // 무게중심 (세계 좌표, 흔들림)
        public Vector3 hangPivot;             // 지난 프레임의 손잡이 자리
        public bool hangSet;
        public float clench;                  // 빈손이어도 이만큼 쥔다 (봉투 손잡이를 잡고 있을 때)
        public Transform bar;                 // 쥐고 미는 손잡이 (수레). 손은 bar 의 barLocal 을 따라간다
        public Vector3 barLocal;
    }

    class Held { public Transform t; public Vector3 at; public float h; public Quaternion turn; }

    HandState handL, handR;
    readonly List<Held> cradled = new List<Held>();
    float reachLean, reachTwist, lookYaw, lookPitch, blinkAt = -1f, glanceAt, glanceYaw;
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
        if (h.item == null && h.hang == null) h.curlWant = h.clench > 0f ? h.clench : pose == Pose.Reach ? 8f : pose == Pose.Cradle ? 30f : 16f;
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
    public Transform ExtraIn(bool left) { var h = Hand(left); return h != null ? h.extra : null; }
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
    public void Grip(bool left, Transform item, float h, float r, Quaternion turn)
    {
        var s = Hand(left);
        if (s == null) return;
        s.item = item;
        s.itemH = h;
        s.itemR = r;
        s.turn = turn;
        // 가는 것은 깊이, 굵은 것은 얕게 감싼다
        s.curlWant = Mathf.Lerp(70f, 22f, Mathf.InverseLerp(0.010f, 0.075f, r));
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
        h.clench = 0f;
        h.curlWant = 64f;
    }

    public Transform HangIn(bool left) { var h = Hand(left); return h != null ? h.hang : null; }

    public Transform ReleaseHang(bool left)
    {
        var h = Hand(left);
        if (h == null) return null;
        var t = h.hang;
        h.hang = null;
        h.clench = 0f;
        if (h.item == null) h.curlWant = h.pose == Pose.Reach ? 8f : 16f;
        return t;
    }

    // 왼팔에 안은 물건. slot 순서대로 팔꿈치 안쪽에서 손 쪽으로, 둘째 줄은 그 앞·위에.
    public void Cradle(Transform item, float h, Quaternion turn)
    {
        float k = height / 1.7f;
        int slot = cradled.Count;
        float side = cradleLeft ? 1f : -1f;
        var shoulder = ShoulderRest(cradleLeft ? handL : handR);
        int col = slot % 3, row = slot / 3;
        var at = new Vector3(shoulder.x + side * (0.075f + col * 0.085f) * k, shoulder.y - 0.305f * k + row * 0.05f * k, Mathf.Max(front, 0.10f) + (0.055f + row * 0.055f) * k);
        cradled.Add(new Held { t = item, at = at, h = h, turn = turn * Quaternion.Euler(-6f + col * 4f, col * 13f - 10f, 5f - col * 5f) });
        SetPose(cradleLeft, Pose.Cradle);
    }

    public Transform Uncradle(int i)
    {
        var t = cradled[i].t;
        cradled.RemoveAt(i);
        return t;
    }

    // 물건이 안길 자리 (오른손이 여기로 가져간다)
    public Vector3 CradleMouth()
    {
        float k = height / 1.7f;
        var s = ShoulderRest(cradleLeft ? handL : handR);
        return transform.TransformPoint(new Vector3(s.x + (cradleLeft ? 0.19f : -0.19f) * k, s.y - 0.20f * k, Mathf.Max(front, 0.10f) + 0.09f * k));
    }

    public void DropAll()
    {
        if (!ready) return;
        if (handL != null) handL.item = null;
        if (handR != null) handR.item = null;
        if (handL != null) handL.extra = null;
        if (handR != null) handR.extra = null;
        if (handL != null) { handL.hang = null; handL.clench = 0f; handL.bar = null; }
        if (handR != null) { handR.hang = null; handR.clench = 0f; handR.bar = null; }
        bothItem = null;
        cradled.Clear();
    }

    // ------------------------------------------------------------ 자세

    Vector3 ShoulderRest(HandState h)
    {
        if (!ready) Init();
        float sq = crouchNow * crouchNow * (3f - 2f * crouchNow), k = height / 1.7f;
        return hipsBase + new Vector3(0, -0.40f * sq * k, (-0.13f + 0.20f) * sq * k) + spine.localPosition + chest.localPosition + h.limb.up.localPosition;
    }

    float ArmReach { get { return armR.la + armR.lb + 0.050f * height; } }

    // 손이 닿지 않으면 허리를 굽히고 그쪽 어깨를 내민다 (Step 이 몸통을 잡기 전에 부른다).
    void PrepareReach(float dt)
    {
        float lean = 0f, twist = 0f;
        FollowBar(handL);
        FollowBar(handR);
        for (int i = 0; i < 2; i++)
        {
            var h = i == 0 ? handL : handR;
            if (h == null || h.limb == null || h.pose != Pose.Reach) continue;
            var s = ShoulderRest(h);
            var to = transform.InverseTransformPoint(h.reachAt) - s;
            float need = to.magnitude - ArmReach * 0.90f, arm = Mathf.Max(0.3f, s.y - hipsBase.y);
            lean = Mathf.Max(lean, Mathf.Clamp(need / arm * Mathf.Rad2Deg * 1.15f, 0f, 38f) + 3f);
            twist += -h.limb.side * Mathf.Clamp(6f + need * 40f, 4f, 16f);
        }
        float f = 1f - Mathf.Exp(-dt * 6.5f);
        reachLean = Mathf.Lerp(reachLean, lean, f);
        reachTwist = Mathf.Lerp(reachTwist, twist, f);
    }

    void Hands(float dt)
    {
        if (handL == null || handL.limb == null || handL.limb.end == null) return;
        HandStep(handL, dt);
        HandStep(handR, dt);
        Place(handL);
        Place(handR);
        PlaceHang(handL, dt);
        PlaceHang(handR, dt);
        if (bothItem != null)
        {
            var rot = transform.rotation * bothTurn;
            bothItem.SetPositionAndRotation(BothPalm - rot * Vector3.up * (bothH * 0.5f), rot);
        }
        for (int i = 0; i < cradled.Count; i++)
        {
            var c = cradled[i];
            if (c.t == null) continue;
            // 가슴을 따라 움직인다
            var rest = hipsBase + spine.localPosition + chest.localPosition;   // 안은 자리는 선 자세에서 잰 값
            var p = chest.TransformPoint(c.at - rest);
            c.t.SetPositionAndRotation(Vector3.Lerp(c.t.position, p, 1f - Mathf.Exp(-dt * 16f)), Quaternion.Slerp(c.t.rotation, transform.rotation * c.turn, 1f - Mathf.Exp(-dt * 14f)));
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
        bool on = h.pose != Pose.Free;
        // 기준이 되는 손목 자리를 모델 공간에서 부드럽게 옮긴다
        var now = transform.InverseTransformPoint(l.end.position);
        if (h.w <= 0.001f) { h.at = now; h.vel = Vector3.zero; }
        h.w = Mathf.MoveTowards(h.w, on ? 1f : 0f, dt * (on ? 4.5f : 3.0f));

        var shoulder = transform.InverseTransformPoint(l.up.position);
        Vector3 want = h.at;
        float belly = Mathf.Max(front, 0.10f * k);
        float bob = Mathf.Sin(cycle * Mathf.PI * 4f) * 0.008f * k * amount;
        switch (h.pose)
        {
            case Pose.Front:
                // 팔꿈치를 옆구리에 붙이고 아래팔은 비스듬히 내린다 (팔을 수평으로 받치면 힘이 들어 보인다)
                want = shoulder + new Vector3(-l.side * 0.030f, -0.405f, 0f) * k;
                want.z = Mathf.Max(shoulder.z + 0.17f * k, belly + 0.075f * k);
                want.y += bob;
                break;
            case Pose.Cradle:
                want = shoulder + new Vector3(-l.side * 0.235f, -0.320f, 0f) * k;
                want.z = Mathf.Max(shoulder.z + 0.15f * k, belly + 0.055f * k);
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
            case Pose.Tuck:
                want = shoulder + new Vector3(l.side * 0.015f, -0.335f, 0.175f) * k;
                want.y += bob;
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

    // 두 마디 팔을 세계 좌표의 손목 자리로. 팔꿈치는 아래·바깥·뒤로. w 는 걸음의 팔과 섞는 정도.
    void SolveArm(HandState h, Vector3 wrist, float w)
    {
        var l = h.limb;
        var inv = Quaternion.Inverse(l.up.parent.rotation);
        var d = inv * (wrist - l.up.position);
        float scale = Mathf.Max(0.01f, transform.lossyScale.y);
        d /= scale;
        float len = Mathf.Clamp(d.magnitude, Mathf.Abs(l.la - l.lb) + 0.03f, l.la + l.lb - 0.002f);
        if (d.sqrMagnitude < 1e-6f) return;
        var dir = d.normalized;
        float cosA = Mathf.Clamp((l.la * l.la + len * len - l.lb * l.lb) / (2f * l.la * len), -1f, 1f);
        var hint = new Vector3(l.side * Mathf.Lerp(elbowOut, 1.1f, h.topNow), -1f, -0.45f);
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
        // 손목: 쥐고 있으면 손바닥을 세우고, 안을 때는 손바닥이 위를 보게 조금 돌린다
        float rollWant = h.pose == Pose.Cradle ? l.side * -38f : h.pose == Pose.Reach ? l.side * 8f : h.pose == Pose.Face ? l.side * -16f : h.pose == Pose.Tuck ? l.side * -20f : 0f;
        rollWant = Mathf.Lerp(rollWant, l.side * 78f, h.topNow);
        float tiltWant = h.pose == Pose.Reach ? -14f : h.pose == Pose.Face ? -24f : -6f;
        float mix = 1f - Mathf.Exp(-Time.deltaTime * 9f);
        h.roll = Mathf.Lerp(h.roll, rollWant, mix);
        h.tilt = Mathf.Lerp(h.tilt, tiltWant, mix);
        float roll = h.roll, tilt = h.tilt;
        var hand = Quaternion.AngleAxis(roll, l.b.normalized) * Quaternion.AngleAxis(tilt, restHinge);
        l.end.localRotation = Quaternion.Slerp(l.end.localRotation, hand, w);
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
        h.item.SetPositionAndRotation(c - rot * Vector3.up * (h.itemH * 0.5f), rot);
        if (h.extra != null) h.extra.SetPositionAndRotation(h.item.position + transform.forward * h.extraX * 0.55f - transform.right * (h.limb.side * h.extraX * 0.75f), rot * Quaternion.Euler(0, 14f, 0));
    }

    // 늘어뜨린 봉투: 손잡이는 손에, 무게중심은 늦게 따라오며 흔들린다. 봉투의 넓은 면은 다리 쪽을 본다.
    void PlaceHang(HandState h, float dt)
    {
        if (h.hang == null) return;
        var pivot = h.limb.end.TransformPoint(GripLocal(h, 0.004f));
        if (!h.hangSet)
        {
            h.hangTip = h.hangPrev = pivot - h.hang.up * h.hangLen;
            h.hangPivot = pivot;
            h.hangSet = true;
        }
        dt = Mathf.Clamp(dt, 0f, 0.05f);
        // 손을 따라 움직이는 만큼은 그대로 두고, 손에 대해 흔들리는 것만 잦아든다 (걸어도 뒤로 끌리지 않는다)
        var carried = pivot - h.hangPivot;
        h.hangPivot = pivot;
        var move = carried + (h.hangTip - h.hangPrev - carried) * Mathf.Exp(-dt * 3.4f);
        h.hangPrev = h.hangTip;
        h.hangTip += move + Vector3.down * (9.81f * dt * dt);
        h.hangTip = pivot + (h.hangTip - pivot).normalized * h.hangLen;
        // 다리에 닿으면 바깥으로 밀린다
        var local = transform.InverseTransformPoint(h.hangTip);
        float clear = h.hangClear / Mathf.Max(0.01f, transform.lossyScale.x);
        if (local.x * h.limb.side < clear)
        {
            local.x = h.limb.side * clear;
            h.hangTip = pivot + (transform.TransformPoint(local) - pivot).normalized * h.hangLen;
        }
        var up = (pivot - h.hangTip).normalized;
        var along = Vector3.ProjectOnPlane(transform.forward, up);
        if (along.sqrMagnitude < 1e-5f) along = Vector3.ProjectOnPlane(transform.right, up);
        h.hang.SetPositionAndRotation(pivot, Quaternion.LookRotation(Vector3.Cross(along.normalized, up), up));
    }

    // ------------------------------------------------------------ 고개와 눈

    // 바라보는 곳으로 고개를 돌린다. 가끔 눈길을 옆으로 뗐다가 돌아온다 (가만히 노려보는 인형 같지 않게).
    void Look(float dt, float time)
    {
        float yaw = 0f, pitch = 0f;
        if (lookAt.HasValue)
        {
            var d = transform.InverseTransformPoint(lookAt.Value) - (hipsBase + Vector3.up * (height * 0.93f - hipsBase.y));
            yaw = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -62f, 62f);
            pitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -25f, 38f);
            if (time > glanceAt)
            {
                glanceAt = time + UnityEngine.Random.Range(1.6f, 4.5f);
                glanceYaw = UnityEngine.Random.value < 0.35f ? UnityEngine.Random.Range(-22f, 22f) : UnityEngine.Random.Range(-3f, 3f);
            }
            yaw += glanceYaw;
        }
        float f = 1f - Mathf.Exp(-dt * 5f);
        lookYaw = Mathf.Lerp(lookYaw, yaw, f);
        lookPitch = Mathf.Lerp(lookPitch, pitch, f);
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
        if (block == null) block = new MaterialPropertyBlock();
        skin.GetPropertyBlock(block);
        block.SetFloat(BlinkId, b);
        skin.SetPropertyBlock(block);
    }
}
