using System;
using UnityEngine;

// 애니메이션 없이 뼈를 돌려 걷고, 뛰고, 서 있게 한다 (CharacterModels 의 3D 사람용).
// speed(m/s)는 StoreWorld 가 Animator 의 Speed 와 같은 자리에서 넣는다. 0 이면 숨쉬기·고개 움직임만 한다.
// 걸음: 뒤꿈치로 딛고 → 발바닥 → 발끝으로 민다. 디딘 발은 몸이 나아가는 만큼만 뒤로 가므로 미끄러지지 않는다 (역운동학).
// 2.3m/s 를 넘으면 뛴다: 두 발이 다 뜨는 구간이 있고, 팔꿈치를 굽히고, 몸을 앞으로 기울인다.
// 뼈는 모두 돌지 않은 채 모델 공간에 있다: x 축으로 +각도면 아래로 뻗은 다리·팔이 뒤로 간다 (발은 발끝이 내려간다).
public partial class ProceduralWalk : MonoBehaviour
{
    public float speed;
    public float height = 1.7f;
    public float armSpread = 7f;     // 팔을 내렸을 때 몸에서 벌어진 각도
    public float strideScale = 1f;   // 걸음새: 노인·슬리퍼는 보폭이 짧다
    public float stoop;              // 앞으로 굽은 정도 (도)
    public float armScale = 1f;
    public float breath = 1f;        // 숨의 크기: 뛰어온 사람은 크고, 서 있으면 천천히 1 로 돌아온다
    // 서 있는 버릇 (손님마다 다르게, StoreWorld.Gait. 12-16 평가: "손님이 모두 같은 꼿꼿한 자세로 선다")
    public float stance;             // 무게를 싣는 다리: + 오른 다리(+x), − 왼 다리, 0 두 다리에 고르게 (크기 0~1)
    public float restFoot;           // 쉬는 발을 앞으로 내놓는 거리 (m, 키 1.7m 기준)
    public float headTilt;           // 서 있을 때 고개를 늘 조금 기울인 각도 (도)
    public float headRoll;           // 고개를 옆으로 꺾은 각도 (도, + 는 손님의 왼쪽 어깨 쪽). 비상벨에 정체를 드러내는 괴물 (StoreWorld.AlarmReveal.cs)

    // 발이 바닥에 닿는 순간 (왼발이면 true). 발소리를 여기에 맞춘다.
    public event Action<bool> FootDown;

    // 그 자리의 바닥 높이 (세계 좌표, StoreWorld.Patrol.cs 에서 정한다)
    public static Func<Vector3, float> Ground;

    class Limb
    {
        public Transform up, low, end;
        public Vector3 a, b;          // 기준 자세의 위·아래 마디
        public float la, lb, side;    // 길이, 왼쪽 -1 오른쪽 +1
        public float ground;          // 이 발이 딛는 바닥이 몸이 선 높이보다 높은 만큼 (m, 연석을 넘을 때)
    }

    Transform hips, spine, chest, neck, head;
    Limb legL, legR, armL, armR;
    Vector3 hipsBase;
    float ankleH, heel, ball, leg, cycle, amount, run, seed, hipNow, strike, breathPhase;
    bool ready;

    public bool Running { get { return run > 0.5f; } }

    // 방금 닿은 발의 바닥 자리 (발 한가운데). FootDown 을 받았을 때 쓴다.
    public Vector3 StrikePoint(bool left)
    {
        if (!ready) Init();
        var l = left ? legL : legR;
        float x = l != null && l.end != null ? hipsBase.x + l.up.localPosition.x + l.a.x + l.b.x : 0f;
        return transform.TransformPoint(new Vector3(x, 0f, strike * amount + 0.045f * height / 1.7f));
    }

    void Init()
    {
        ready = true;
        hips = Find("Hips"); spine = Find("Spine"); chest = Find("Chest"); neck = Find("Neck"); head = Find("Head");
        if (hips == null) return;
        legL = Make("UpperLeg_L", "LowerLeg_L", "Foot_L", -1f);
        legR = Make("UpperLeg_R", "LowerLeg_R", "Foot_R", 1f);
        armL = Make("UpperArm_L", "LowerArm_L", "Hand_L", -1f);
        armR = Make("UpperArm_R", "LowerArm_R", "Hand_R", 1f);
        hipsBase = hips.localPosition;
        leg = legL.la + legL.lb;
        ankleH = Mathf.Max(0.04f, hipsBase.y + legL.up.localPosition.y + legL.a.y + legL.b.y);
        heel = 0.030f * height;
        ball = 0.075f * height;
        seed = UnityEngine.Random.value * 100f;
        cycle = UnityEngine.Random.value;
        InitHands();
    }

    Limb Make(string up, string low, string end, float side)
    {
        var l = new Limb { up = Find(up), low = Find(low), end = Find(end), side = side };
        l.a = l.low.localPosition;
        l.b = l.end != null ? l.end.localPosition : Vector3.down * 0.25f;
        l.la = l.a.magnitude;
        l.lb = l.b.magnitude;
        return l;
    }

    Transform Find(string n)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }

    void LateUpdate() { Step(Time.deltaTime, Time.time); }

    // 걸음을 dt 만큼 진행해 자세를 잡는다. 편집기 검사(CharacterCheck)는 시간을 직접 넣는다.
    public void Step(float dt, float time)
    {
        if (!ready) Init();
        if (hips == null) return;
        if (follow != null) FollowHands();
        float k = height / 1.7f, t = time + seed, v = Mathf.Max(speed, 0f);
        amount = Mathf.MoveTowards(amount, v > 0.05f ? 1f : 0f, dt * 4f);
        run = Mathf.MoveTowards(run, v > 2.3f ? 1f : 0f, dt * 3.5f);
        breath = Mathf.MoveTowards(breath, run > 0.5f ? 3.2f : 1f, dt * (run > 0.5f ? 0.9f : 0.28f));
        float a = amount * amount * (3f - 2f * amount), idle = 1f - a, r = run * run * (3f - 2f * run);

        // 한 걸음의 길이 (m): 걸을 때는 빠를수록 길고(1.4m/s 에서 72cm), 뛸 때는 1초에 2.8걸음쯤
        float walkStep = Mathf.Min(0.60f * Mathf.Pow(Mathf.Max(v, 0.35f), 0.55f) * k * strideScale, leg * 1.0f);
        float step = Mathf.Lerp(walkStep, Mathf.Max(v, 1.8f) / 2.8f, r);
        float duty = Mathf.Lerp(Mathf.Lerp(0.64f, 0.59f, Mathf.InverseLerp(0.8f, 2f, v)), 0.37f, r);   // 한 주기에서 바닥을 딛는 비율 (0.5 보다 작으면 뜨는 구간이 생긴다)
        float before = cycle;
        cycle += dt * v / (2f * Mathf.Max(step, 0.2f));

        float shuffle = Mathf.InverseLerp(0.55f, 0.95f, strideScale);   // 노인은 발을 덜 든다
        float zL, yL, pL, zR, yR, pR;
        Foot(cycle, step, duty, r, shuffle, k, out zL, out yL, out pL);
        Foot(cycle + 0.5f, step, duty, r, shuffle, k, out zR, out yR, out pR);
        float zs, ys, ps;
        Foot(0f, step, duty, r, shuffle, k, out zs, out ys, out ps);
        strike = zs;
        zL *= a; zR *= a; pL *= a; pR *= a;
        float rest = restFoot * k * idle;   // 무게를 싣지 않은 발은 조금 앞에 둔다
        if (stance > 0.01f) zL += rest; else if (stance < -0.01f) zR += rest;
        yL = Mathf.Lerp(ankleH, yL, a); yR = Mathf.Lerp(ankleH, yR, a);

        PrepareReach(dt);
        Look(dt, time);

        // 골반: 위아래(걸을 때는 두 발을 디딘 순간 가장 낮고, 뛸 때는 한 발로 버틸 때 가장 낮다), 좌우(디딘 발 쪽으로), 돌기, 기울기
        float w = cycle * Mathf.PI * 2f, lag = duty * Mathf.PI;   // lag: 디디기 시작 ~ 몸이 발 위를 지나는 순간
        float twice = Mathf.Cos(2f * (w - lag));                  // 발 위를 지날 때 +1
        float lead = Mathf.Cos(w);                                // 왼발이 앞일 때 +1
        float over = Mathf.Cos(w - lag);                          // 왼발로 버틸 때 +1
        float hip = leg + ankleH - leg * Mathf.Lerp(0.004f, Mathf.Lerp(0.030f, 0.075f, r), a)
            + twice * Mathf.Lerp(0.016f, -0.034f, r) * k * a + Mathf.Sin(t * 0.9f) * 0.0015f * idle;
        float full = leg * 0.997f;
        hip = Mathf.Min(hip, Reach(full, zL, yL, pL), Reach(full, zR, yR, pR));
        hipNow = hipNow <= 0f ? hip : Mathf.Lerp(hipNow, hip, 1f - Mathf.Exp(-dt * 30f));
        hip = Mathf.Min(hipNow, hip + 0.006f);

        float sway = Mathf.Sin(t * 0.41f);
        sway = sway * (1.5f - 0.5f * sway * sway) * 1.9f;   // 무게를 한 다리에 싣고 머물다가 옮긴다
        if (Mathf.Abs(stance) > 0.01f) sway = sway * 0.35f + stance * 3.2f;   // 버릇이 있는 사람은 늘 같은 다리에 싣고, 조금만 흔들린다
        float hipYaw = (4.5f + 2.5f * r) * lead * a * Mathf.Min(strideScale, 1f);     // 왼발이 앞이면 골반의 왼쪽이 앞으로
        float hipRoll = (2.6f + 1.2f * r) * over * a;                                  // 든 발 쪽 골반이 내려간다
        float hipTilt = Mathf.Lerp(0f, 4f, r) * a;
        var hipRot = Quaternion.Euler(hipTilt, hipYaw, -hipRoll + sway * 0.6f * idle);
        hips.localRotation = hipRot;
        // 쪼그려 앉기: 골반이 내려가며 뒤로 빠지고 무릎이 굽는다
        crouchNow = Mathf.MoveTowards(crouchNow, crouch * idle, dt * 2.6f);
        float squat = crouchNow * crouchNow * (3f - 2f * crouchNow);
        hip -= squat * 0.40f * k;
        var hipPos = new Vector3(hipsBase.x - over * Mathf.Lerp(0.017f, 0.010f, r) * k * a + sway * 0.010f * idle, hip - legL.up.localPosition.y, hipsBase.z - squat * 0.13f * k);
        hips.localPosition = hipPos;

        // 걸을 때는 두 발이 가운데 줄에 가까워진다
        Leg(legL, hipPos, hipRot, zL, yL, pL, Mathf.Lerp(1f, Mathf.Lerp(0.72f, 0.5f, r), a));
        Leg(legR, hipPos, hipRot, zR, yR, pR, Mathf.Lerp(1f, Mathf.Lerp(0.72f, 0.5f, r), a));

        // 몸통: 골반과 반대로 돌고, 빠를수록 앞으로 기운다. 어깨의 높이도 조금 바뀐다.
        breathPhase += dt * Mathf.Lerp(1.5f, 6.2f, Mathf.InverseLerp(1f, 3.2f, breath));
        float inhale = Mathf.Sin(breathPhase) * breath;
        float lean = stoop + a * Mathf.Lerp(Mathf.Lerp(0.5f, 3f, Mathf.InverseLerp(1f, 2.2f, v)), 10f, r) + (breath - 1f) * 1.6f * idle + reachLean + lookLean + squat * 24f;
        float turn = (9.5f + 5f * r) * lead * a * Mathf.Lerp(0.6f, 1f, armScale);
        Rot(spine, lean * 0.5f - hipTilt * 0.5f, -hipYaw * 0.6f - turn * 0.25f + reachTwist * 0.5f, hipRoll * 0.7f - sway * 0.5f * idle);
        Rot(chest, lean * 0.5f - inhale * 0.45f, -hipYaw * 0.4f - turn * 0.45f + reachTwist * 0.5f, hipRoll * 0.6f - sway * 0.35f * idle);

        // 팔: 다리와 반대로. 앞으로 나올 때 팔꿈치가 더 굽고, 뒤로 갈 때 펴진다. 손은 조금 늦게 따라온다.
        float amp = Mathf.Lerp(Mathf.Lerp(10f, 21f, Mathf.InverseLerp(0.8f, 1.9f, v)), 34f, r) * a * armScale;
        float lateL = Mathf.Cos(w - 0.25f), lateR = -lateL;
        Arm(armL, amp, lateL, Mathf.Cos(w - 0.75f), a, r, lean, inhale);
        Arm(armR, amp, lateR, -Mathf.Cos(w - 0.75f), a, r, lean, inhale);

        // 고개는 앞을 본다: 몸통의 돌기와 기울기를 되돌린다. 서 있을 때는 천천히 둘러본다.
        float back = turn * 0.70f, nod = twice * Mathf.Lerp(0.5f, 1.4f, r) * a;
        bool looking = lookAt.HasValue || lookTarget != null;
        float wander = idle * (looking ? 0.08f : 1f), level = looking ? 0.5f : 0.45f;
        // 숙일 때는 목이 더 많이 굽는다 (목 밑동에서 굽어야 머리가 앞으로 나가고, 머리만 꺾으면 턱이 목에 파묻힌다)
        float neckShare = lookPitch > 0f ? 0.55f : 0.4f;
        Rot(neck, -lean * level + inhale * 0.18f + lookPitch * neckShare, back * 0.5f + Mathf.Sin(t * 0.23f) * 4f * wander + lookYaw * 0.4f - reachTwist * 0.5f, -hipRoll * 0.5f + headRoll * 0.4f);
        Rot(head, -lean * level + nod + Mathf.Sin(t * 0.31f) * 1.2f * idle + lookPitch * (1f - neckShare), back * 0.5f + Mathf.Sin(t * 0.17f + 1f) * 3.5f * wander + lookYaw * 0.6f - reachTwist * 0.5f, -hipRoll * 0.3f + Mathf.Sin(t * 0.13f) * 1.2f * idle + headRoll * 0.6f + headTilt * idle);
        Hands(dt);
        Blink(time);

        // 발이 바닥에 닿는 순간 (주기의 시작 = 왼발, 절반 = 오른발)
        if (a > 0.3f && FootDown != null)
        {
            if (Mathf.Floor(cycle) != Mathf.Floor(before)) FootDown(true);
            if (Mathf.Floor(cycle + 0.5f) != Mathf.Floor(before + 0.5f)) FootDown(false);
        }
    }

    // 발목의 자리 (앞뒤 z, 높이 y)와 발의 기울기 (도, + 면 발끝이 내려간다).
    void Foot(float phase, float step, float duty, float r, float shuffle, float k, out float z, out float y, out float pitch)
    {
        float p = phase - Mathf.Floor(phase);
        if (p < duty) { Stance(p / duty, step, duty, r, shuffle, out z, out y, out pitch); return; }
        float z0, y0, p0, z1, y1, p1, u = (p - duty) / (1f - duty);
        Stance(1f, step, duty, r, shuffle, out z0, out y0, out p0);
        Stance(0f, step, duty, r, shuffle, out z1, out y1, out p1);
        // 드는 동안: 앞뒤는 부드럽게, 높이는 처음에 빨리 (무릎이 굽으며 발뒤꿈치가 들린다)
        float s = u * u * (3f - 2f * u), e = Mathf.Lerp(u, s, 0.6f);
        z = Mathf.Lerp(z0, z1, s) - Mathf.Sin(Mathf.PI * u) * (1f - u) * 0.05f * r * k;
        float lift = Mathf.Lerp(Mathf.Lerp(0.010f, 0.035f, shuffle), 0.30f, r) * k;
        y = Mathf.Lerp(y0, y1, e) + lift * Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.72f));
        float toe = Mathf.Lerp(p0, p1, Mathf.Clamp01(u * 1.15f));
        pitch = toe + Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.4f)) * Mathf.Lerp(4f * shuffle, 18f, r);
    }

    // 디딘 동안 (u: 0 = 뒤꿈치가 닿음, 1 = 발끝이 떨어짐). 발바닥의 기준점은 몸이 나아가는 빠르기로 뒤로 간다.
    void Stance(float u, float step, float duty, float r, float shuffle, out float z, out float y, out float pitch)
    {
        float reach = 2f * step * duty;
        float flat = Mathf.Lerp(0.5f, 0.5f, r) * reach - reach * u - Mathf.Lerp(0.050f, 0.030f, r) * height / 1.7f;
        float strikeAngle = Mathf.Lerp(Mathf.Lerp(-7f, -19f, shuffle), -6f, r) * Mathf.Clamp01(step / (0.5f * height / 1.7f));
        float pushAngle = Mathf.Lerp(Mathf.Lerp(26f, 50f, shuffle), 52f, r) * Mathf.Clamp01(step / (0.55f * height / 1.7f));
        float land = Mathf.Lerp(0.20f, 0.14f, r), rise = Mathf.Lerp(0.56f, 0.50f, r);
        pitch = 0f;
        if (u < land) { float q = 1f - u / land; pitch = strikeAngle * q * q; }
        else if (u > rise) { float q = (u - rise) / (1f - rise); pitch = pushAngle * q * q * (1.5f - 0.5f * q); }
        float c = Mathf.Cos(pitch * Mathf.Deg2Rad), s = Mathf.Sin(pitch * Mathf.Deg2Rad);
        // 발끝이 들리면 뒤꿈치를, 뒤꿈치가 들리면 발볼을 축으로 돈다
        float pivot = pitch < 0f ? -heel : ball;
        float oz = -pivot, oy = ankleH;                 // 축에서 발목까지
        z = flat + pivot + oz * c + oy * s;
        y = -oz * s + oy * c;
    }

    float Reach(float full, float z, float y, float pitch)
    {
        // 들고 있는 발은 무릎을 굽히므로 거의 걸리지 않는다
        return y + Mathf.Sqrt(Mathf.Max(0.01f, full * full - z * z));
    }

    // 모델 공간의 발목 자리에 닿게 허벅지와 무릎을 돌린다 (무릎은 앞으로만 굽는다)
    void Leg(Limb l, Vector3 hipPos, Quaternion hipRot, float z, float y, float pitch, float narrow)
    {
        var from = hipPos + hipRot * l.up.localPosition;
        float restX = hipsBase.x + l.up.localPosition.x + l.a.x + l.b.x;
        var to = new Vector3(hipsBase.x + (restX - hipsBase.x) * narrow, y, hipsBase.z + z);
        // 연석처럼 높이가 다른 바닥: 발마다 그 자리의 바닥을 딛는다 (몸은 비스듬히 오르내리지만 발이 인도에 묻히지 않게, 12-13)
        if (Ground != null && transform.position.z > 12.8f)
        {
            float unit = Mathf.Max(0.01f, transform.lossyScale.y), here = transform.position.y;
            var at = transform.TransformPoint(new Vector3(to.x, 0f, to.z));
            var ahead = transform.forward * 0.14f;
            float floor = Mathf.Max(Ground(at), Mathf.Max(Ground(at + ahead), Ground(at - ahead * 0.6f)));   // 발끝이나 뒤꿈치가 걸치면 높은 쪽
            float want = amount > 0.01f && Mathf.Abs(floor - here) < 0.17f ? floor - here : 0f;   // 바닥에서 떨어져 있는 몸(뛰어내리는 것 따위)은 그대로
            l.ground = Mathf.MoveTowards(l.ground, want, Time.deltaTime * 1.6f);
            to.y += l.ground / unit;
        }
        var d = to - from;
        float len = Mathf.Clamp(d.magnitude, Mathf.Abs(l.la - l.lb) + 0.02f, l.la + l.lb - 0.0004f);
        var dir = d.normalized;
        float cosA = Mathf.Clamp((l.la * l.la + len * len - l.lb * l.lb) / (2f * l.la * len), -1f, 1f);
        var fwd = Quaternion.Euler(0, l.side * 3f, 0) * Vector3.forward;         // 무릎은 조금 바깥을 본다
        var pole = (fwd - dir * Vector3.Dot(fwd, dir)).normalized;
        var knee = from + dir * (l.la * cosA) + pole * (l.la * Mathf.Sqrt(1f - cosA * cosA));
        var ankle = from + dir * len;
        var up = Aim(l.a, knee - from, fwd);
        var low = Aim(l.b, ankle - knee, fwd);
        l.up.localRotation = Quaternion.Inverse(hipRot) * up;
        l.low.localRotation = Quaternion.Inverse(up) * low;
        if (l.end != null) l.end.localRotation = Quaternion.Inverse(low) * Quaternion.Euler(pitch, 0, 0);
    }

    // 기준 자세에서 rest 로 뻗은 마디를 want 로 돌리되, 앞면은 fwd 를 보게 한다
    static Quaternion Aim(Vector3 rest, Vector3 want, Vector3 fwd)
    {
        var from = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.forward, rest), -rest);
        var to = Quaternion.LookRotation(Vector3.ProjectOnPlane(fwd, want), -want);
        return to * Quaternion.Inverse(from);
    }

    // 어깨를 내려 앞뒤로 흔들고 팔꿈치를 굽힌다. s: +1 이면 팔이 뒤, -1 이면 앞
    void Arm(Limb l, float amp, float s, float lateS, float a, float r, float lean, float inhale)
    {
        if (l == null || l.up == null || l.low == null) return;
        // 봉투를 늘어뜨린 팔은 무게에 곧게 펴지고 덜 흔들리며 조금 벌어진다. 물건을 쥔 팔도 덜 흔든다.
        var hs = l == armL ? handL : handR;
        float load = hs != null && hs.hang != null ? 1f : 0f, held = hs != null && hs.item != null ? 1f : 0f;
        amp *= 1f - 0.45f * load - 0.2f * held * (1f - load);
        float open = Mathf.Atan2(Mathf.Abs(l.a.x), -l.a.y) * Mathf.Rad2Deg;
        // 서 있을 때는 덜 벌린다: 팔꿈치가 조금 굽어 손이 허벅지 앞쪽(몸통이 좁은 곳)에 오므로 옷에 덜 묻힌다.
        // 벌린 채 곧게 내리면 뒤에서 볼 때 두 팔이 A 자로 떠 있었다 (12-11)
        float spreadNow = Mathf.Lerp(Mathf.Max(3f, armSpread - 2.5f), armSpread, Mathf.Max(a, load));
        // 쥔 물건은 손바닥 안쪽(허벅지 쪽)에 있다: 그 두께만큼 팔을 더 벌려 물건이 허벅지에 묻히지 않게 (12-12)
        if (held > 0f && load <= 0f) spreadNow += Mathf.Clamp(Mathf.Atan2(2f * hs.itemR + 0.010f * height, 0.60f * height / 1.7f) * Mathf.Rad2Deg - 2f, 0f, 12f);
        var down = Quaternion.Euler(0, 0, -l.side * (open - spreadNow - 6f * load - 2f * r * a));
        float swing = amp * (s > 0f ? s * 0.95f : s * 1.05f) - amp * 0.10f;
        float bend = Mathf.Lerp(16f, Mathf.Lerp(16f + Mathf.Max(0f, -lateS) * 17f, 82f + Mathf.Max(0f, -lateS) * 22f, r), a) * (1f - 0.55f * load);
        // 뛸 때는 아래팔이 몸 앞쪽으로 모인다
        var upper = Quaternion.Euler(swing - lean * 0.55f + 2f, 0, 0) * Quaternion.Euler(0, -l.side * Mathf.Lerp(4f, 16f, r * a), 0) * down;
        l.up.localRotation = upper;
        // 팔꿈치는 늘 앞뒤로 굽는다: 내린 팔의 축에서 x 축으로
        l.low.localRotation = Quaternion.Inverse(down) * Quaternion.Euler(-bend, 0, 0) * down;
        if (l.end != null)
        {
            float curl = Mathf.Lerp(2f, 6f, a) + Mathf.Max(0f, -lateS) * 4f * a;
            l.end.localRotation = Quaternion.Inverse(down) * Quaternion.Euler(curl * 0.6f, 0, -l.side * Mathf.Lerp(11f, 5f, a) * (1f - 0.6f * held)) * down;   // 서 있을 때는 손끝이 허벅지 쪽으로 (쥔 물건이 있으면 덜: 물건이 허벅지로 기운다)
        }
    }

    static void Rot(Transform b, float x, float y, float z)
    {
        if (b != null) b.localRotation = Quaternion.Euler(x, y, z);
    }
}
