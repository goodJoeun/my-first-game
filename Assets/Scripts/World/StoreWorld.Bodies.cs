using System.Collections.Generic;
using UnityEngine;
using static SynthClips;

// 걸어 다니는 내 몸과 다른 몸 (12-13 사용자: "NPC를 관통한다"). 사람·형체에는 충돌체가 없어 그대로 뚫고 지나갔고, 차도 나를 뚫고 지나갔다.
// 충돌체를 달면 조준(Aim)·가림 검사가 모두 사람에 걸리므로, 걷는 움직임(MoveWalker)에서 다른 몸의 둘레를 빼는 쪽으로 막는다:
//  - 사람·형체: 가운데 사이 BodyGap 안으로 들어가지 못하고 옆으로 미끄러진다. 나를 밀지는 않는다 (저쪽이 다가오는 연출은 그대로다).
//    좁은 데서 갇히지 않게, 계속 밀면(SqueezeAfter) 어깨를 틀어 SqueezeGap 까지 비집고 지나갈 수 있다.
//  - 부딪히면 사람은 이쪽을 돌아본다 (손님인 사람과 괴물이 똑같다: 부딪혀 보는 것이 판별법이 되면 안 된다).
//    순찰 중의 형체는 꿈쩍도 하지 않고 고개만 천천히 이쪽으로 돌아온다. 내가 한 걸음 밀려난다.
//  - 걷는 사람은 나를 비켜 간다 (StoreWorld.Crowd 에 내가 들어간다).
//  - 차·버스: 몸통에 들어갈 수 없고, 앞을 막으면 경적을 울리며 선다. 계속 막고 서 있으면 전조등이 꺼졌다 켜진다.
public partial class StoreWorld
{
    const float BodyGap = 0.47f;        // 내 몸과 다른 몸 가운데 사이 (내 충돌체 0.25 + 사람 0.22)
    const float SqueezeGap = 0.33f;
    const float SqueezeAfter = 1.1f;
    const float BumpEvery = 5f;         // 같은 몸에 다시 부딪혔다고 치기까지

    struct Body { public Transform t; public ProceduralWalk walk; public bool figure; }
    class Vehicle { public Transform t; public float halfX, halfZ; }

    readonly List<Body> bodies = new List<Body>();
    readonly List<Vehicle> vehicles = new List<Vehicle>();
    readonly Dictionary<Transform, float> bumpedAt = new Dictionary<Transform, float>();
    readonly HashSet<Transform> turnedHeads = new HashSet<Transform>();
    Transform playerBody, pushingOn;
    float bodiesAt = -1f, pushSec;
    int pushFrame;
    Vector3 recoil;

    public int FigureBumps { get; private set; }   // 이번 순찰에서 꿈쩍 않는 것에 부딪힌 번수 (GameController.PatrolSkip.cs 가 글을 띄운다)
    public string LastBump { get; private set; }   // 봇 확인용

    // 걷는 손님이 비켜 갈 나의 자리 (걸어 다니는 동안만). StoreWorld.Crowd 에서 쓴다
    Transform PlayerBody
    {
        get
        {
            if (walker == null || !walker.enabled) return null;
            if (playerBody == null) { playerBody = new GameObject("PlayerBody").transform; playerBody.SetParent(transform, false); }
            playerBody.position = Flat(walker.transform.position);
            return playerBody;
        }
    }

    // 순찰·심부름·출근길이 시작할 때가 아니라 처음 걸을 때 스스로 모은다. 0.2초마다 다시 (연출이 사람을 세우고 치운다)
    void CollectBodies()
    {
        if (Time.time - bodiesAt < 0.2f && bodiesAt >= 0f) return;
        bodiesAt = Time.time;
        bodies.Clear();
        var cam = Camera.main;
        int mask = cam != null ? cam.cullingMask : ~0;
        foreach (var w in FindObjectsByType<ProceduralWalk>())
        {
            if (w == null || w == fpWalk || (clerk != null && w.transform.IsChildOf(clerk))) continue;
            var r = w.GetComponentInChildren<SkinnedMeshRenderer>();
            if (r == null || !r.enabled || (mask & (1 << r.gameObject.layer)) == 0) continue;   // CCTV 에만 비치는 것·숨긴 것
            if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
            bodies.Add(new Body { t = w.transform, walk = w, figure = !w.enabled && patrolling && !errandWalking });   // 순찰의 형체는 숨도 쉬지 않게 걸음 부품을 꺼 둔다 (Figure)
        }
        vehicles.RemoveAll(v => v.t == null);
    }

    void AddVehicle(Transform t, float halfX, float halfZ) { vehicles.Add(new Vehicle { t = t, halfX = halfX, halfZ = halfZ }); }

    // MoveWalker 에서: 다른 몸 속으로 들어가는 만큼을 뺀 움직임
    Vector3 KeepOffBodies(Vector3 d)
    {
        CollectBodies();
        var here = walker.transform.position;
        var flat = new Vector3(d.x, 0f, d.z);
        if (recoil.sqrMagnitude > 1e-6f)   // 부딪혀 밀려난다
        {
            var r = Vector3.MoveTowards(recoil, Vector3.zero, 2.2f * Time.deltaTime);
            flat += recoil - r;
            recoil = r;
        }
        float len = flat.magnitude;
        if (len < 1e-5f) { if (Time.frameCount - pushFrame > 1) pushSec = Mathf.Max(0f, pushSec - Time.deltaTime); return new Vector3(flat.x, d.y, flat.z); }
        var want = flat;
        Body hit = default(Body);
        float press = 0f;
        float gap = pushSec > SqueezeAfter ? Mathf.Lerp(BodyGap, SqueezeGap, (pushSec - SqueezeAfter) / 0.5f) : BodyGap;
        for (int i = 0; i < bodies.Count; i++)
        {
            var b = bodies[i];
            if (b.t == null) continue;
            var to = b.t.position - here;
            if (Mathf.Abs(to.y + 1.5f) > 0.8f) continue;   // 다른 높이 (위층 창·탁자 위). 앉아 있을 때의 눈높이까지 본다
            to.y = 0f;
            float dist = to.magnitude;
            if (dist > gap + len) continue;
            var n = dist > 0.01f ? to / dist : want / len;
            float into = Vector3.Dot(flat, n), room = Mathf.Max(0f, dist - gap);
            if (into <= room) continue;
            flat -= n * (into - room);
            float p = Vector3.Dot(want, n) / len;
            if (p > press) { press = p; hit = b; }
        }
        for (int i = 0; i < vehicles.Count; i++) flat = KeepOffVehicle(vehicles[i], here, flat);
        if (hit.t != null && press > 0.5f)
        {
            pushSec = pushingOn == hit.t ? pushSec + Time.deltaTime : Time.deltaTime;
            pushingOn = hit.t;
            pushFrame = Time.frameCount;
            if (pushSec > 0.06f) Bump(hit, want / len);
        }
        else pushSec = Mathf.Max(0f, pushSec - Time.deltaTime * 0.5f);
        return new Vector3(flat.x, d.y, flat.z);
    }

    // 차는 x 로만 다니는 네모다. 밖에서 들어가려는 축만 막는다
    static Vector3 KeepOffVehicle(Vehicle v, Vector3 here, Vector3 flat)
    {
        if (v.t == null) return flat;
        const float me = 0.27f;
        float hx = v.halfX + me, hz = v.halfZ + me;
        var c = v.t.position;
        float x0 = here.x - c.x, z0 = here.z - c.z, x1 = x0 + flat.x, z1 = z0 + flat.z;
        if (Mathf.Abs(x1) >= hx || Mathf.Abs(z1) >= hz) return flat;
        float outX = Mathf.Abs(x0) - hx, outZ = Mathf.Abs(z0) - hz;
        if (outX >= outZ) { if (x0 * flat.x < 0f) flat.x = Mathf.Sign(x0) * hx - x0; }
        else if (z0 * flat.z < 0f) flat.z = Mathf.Sign(z0) * hz - z0;
        // 이미 속에 있으면 (차가 와서 닿았다) 밖으로 천천히 밀려난다
        flat.x = Mathf.Clamp(flat.x, -0.06f, 0.06f);
        flat.z = Mathf.Clamp(flat.z, -0.06f, 0.06f);
        return flat;
    }

    void Bump(Body b, Vector3 dir)
    {
        float at;
        if (bumpedAt.TryGetValue(b.t, out at) && Time.time - at < BumpEvery) return;
        bool again = bumpedAt.ContainsKey(b.t);
        bumpedAt[b.t] = Time.time;
        var cam = Camera.main;
        if (cam == null) return;
        var chest = b.t.position + Vector3.up * 1.25f;
        LastBump = (b.figure ? "figure " : "person ") + b.t.root.name + "/" + b.t.name;
        Debug.Log("[bump] " + LastBump);
        Mix.At(LidThump(), chest, b.figure ? 0.55f : 0.35f);
        if (!b.figure)
        {
            StartCoroutine(LooksAtMe(b.walk));
            return;
        }
        recoil = -dir * 0.28f;
        if (again) return;
        FigureBumps++;
        if (turnedHeads.Add(b.t)) StartCoroutine(HeadTurns(b.t));
    }

    // 사람: 잠깐 나를 쳐다보고 다시 하던 대로
    System.Collections.IEnumerator LooksAtMe(ProceduralWalk w)
    {
        if (w == null) yield break;
        var old = w.lookAt;
        // 등 뒤에서 부딪히면 고개만으로는 못 돌아본다: 서 있는 손님은 몸도 조금 튼다
        var root = errandWalking && customer != null && w.transform.IsChildOf(customer.transform) ? customer.transform : null;
        var rot0 = root != null ? root.rotation : Quaternion.identity;
        const float Sec = 2.1f;
        for (float t = 0f; t < Sec && w != null; t += Time.deltaTime)
        {
            var cam = Camera.main;
            if (cam != null) w.lookAt = cam.transform.position;
            if (cam != null && root != null && customer != null && root == customer.transform)
            {
                var to = Flat(cam.transform.position) - Flat(root.position);
                float turn = Mathf.Clamp(Mathf.DeltaAngle(rot0.eulerAngles.y, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg), -55f, 55f);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(t / 0.45f, (Sec - t) / 0.5f));
                root.rotation = rot0 * Quaternion.AngleAxis(turn * k, Vector3.up);
            }
            yield return null;
        }
        if (w != null) w.lookAt = old;
        if (root != null && customer != null && root == customer.transform) root.rotation = rot0;
    }

    // 형체: 몸은 그대로인데 고개만 천천히 이쪽으로 돌아온다. 그대로 나를 따라 보다가 멎는다
    System.Collections.IEnumerator HeadTurns(Transform fig)
    {
        var head = FindBone(fig, "Head");
        var cam = Camera.main;
        if (head == null || cam == null) yield break;
        yield return new WaitForSeconds(0.45f);
        if (head == null) yield break;
        var start = head.rotation;
        float from = fig.eulerAngles.y, turned = 0f;
        ScareSound(head.position, BreathClip(), 0.4f, 0.4f, 5f);
        for (float t = 0f; t < 9f && head != null && fig != null; t += Time.deltaTime)
        {
            var to = cam.transform.position - head.position;
            float want = Mathf.Clamp(Mathf.DeltaAngle(from, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg), -88f, 88f);
            turned = Mathf.MoveTowards(turned, want, 34f * Time.deltaTime);
            head.rotation = Quaternion.AngleAxis(turned, Vector3.up) * start;
            yield return null;
        }
    }

    void BodiesNewWalk()
    {
        bumpedAt.Clear();
        turnedHeads.Clear();
        recoil = Vector3.zero;
        pushSec = 0f;
        bodiesAt = -1f;
        FigureBumps = 0;
    }

    // ------------------------------------------------------------ 차 앞을 막아선다

    static AudioClip hornClip;
    static AudioClip HornClip()
    {
        if (hornClip != null) return hornClip;
        const int rate = 44100;
        var d = new float[(int)(rate * 0.75f)];
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate, s = 0f;
            foreach (float f in new[] { 415f, 520f })   // 두 음이 겹친 승용차 경적
                for (int h = 1; h <= 7; h++) s += Mathf.Sin(2f * Mathf.PI * f * h * t + h) / (h * 0.9f + 0.6f);
            float env = Mathf.Clamp01(t / 0.012f) * Mathf.Clamp01((0.75f - t) / 0.05f);
            d[i] = Mathf.Clamp(s * 0.22f, -0.8f, 0.8f) * env * 0.7f;
        }
        hornClip = AudioClip.Create("car_horn", d.Length, 1, rate, false);
        hornClip.SetData(d, 0);
        return hornClip;
    }

    // 달리는 차 앞의 빈 거리 (앞범퍼부터 나까지). 내가 차로에 없으면 아주 크다
    float RoadAhead(Vector3 car, float dirX, float halfX, float halfZ)
    {
        if (walker == null || !walker.enabled) return 999f;
        var me = walker.transform.position;
        float side = Mathf.Abs(me.z - car.z), ahead = (me.x - car.x) * dirX - halfX - 0.3f;
        if (side > halfZ + 0.45f || ahead < -0.6f || (ahead < 0f && side > halfZ + 0.15f)) return 999f;   // 옆에 섰거나 이미 지나갔다
        return Mathf.Max(0f, ahead);
    }

    // 막아선 사람 앞에서 줄이는 빠르기. 제동으로 설 수 있는 만큼만 달린다
    static float BrakeFor(float room, float speed, float wanted)
    {
        if (room > 60f) return wanted;
        return Mathf.Min(wanted, Mathf.Sqrt(2f * 9f * Mathf.Max(0f, room - 0.9f)));
    }
}
