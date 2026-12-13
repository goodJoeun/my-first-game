using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 1인칭 내 팔과 손 (12-13 사용자: "1인칭 내 팔과 손도 더 리얼하게. 약간 인형 같은 느낌이 있다").
// 예전 손은 손님 모델의 것을 그대로 써서 눈앞에서는 손목에 이음매가 보이고 네 손가락이 한 덩어리로 굽었다. 손톱·주름도 없었다.
// 이 손은 따로 만든 것이다 (Tools/hands): 손가락 뼈 15개와 사이사이의 반 뼈, 손톱·마디 주름·손금·핏줄·잔털이 있는 살갗, 흰 반팔 소매.
// 팔을 어디로 뻗을지는 지금처럼 ProceduralWalk 가 정하고, 여기서는 그 뼈(위팔·아래팔·손)를 따라가며 손가락만 움직인다:
//  - 빈손이면 굽힘(CurlNow)대로, 손가락마다 조금씩 다르게. 가만히 있을 때도 아주 조금 움직인다.
//  - 물건을 쥐면 마디를 하나씩 오므리다가 물건 겉에 닿는 데서 멈춘다.
//  - 손짓(펜 쥐기, 한 손가락으로 누르기)은 잡무가 시킨다 (Gesture).
// 손 공간(mm 가 아니라 m): 손목이 원점, +Y 손끝, +X 엄지, +Z 손등. 왼손은 X 를 뒤집은 것이다.
[DefaultExecutionOrder(200)]   // 팔이 자리를 잡은 뒤 (ProceduralWalk.LateUpdate)
public class FirstPersonHands : MonoBehaviour
{
    public enum Sign { None, Pen, Point }

    const string Dir = "Hands/";
    const int BoneCount = 39, Fingers = 5;   // 위팔, 팔꿈치 반, 아래팔, 비틀림 둘, 손목 반, 손, 손가락(엄지·검지·중지·약지·새끼) 마디마다 반 뼈와 뼈, 팔오금 살 둘

    class Finger { public Vector3[] joint = new Vector3[3]; public float[] len = new float[3]; public float size; public Vector3 along, back, side; }

    class Arm
    {
        public bool left;
        public float flip;                                   // 왼손 -1
        public Transform up, low, end;
        public Quaternion upFix, lowFix;                     // 뼈의 기준 자세 → 손 공간의 축
        public float scale;
        public Transform[] bone = new Transform[BoneCount];
        public float[] bend = new float[Fingers * 3], want = new float[Fingers * 3];
        public float opp = 20f, oppWant = 20f;
        public Sign sign;
        public float signMix;
        public Transform held;                               // 쥔 물건과 그 상자 (물건의 방향 기준)
        public Bounds heldBox;
        public bool heldRound;
        public Transform pen;
        public Vector3 shift, hand;                          // 물건에 손이 닿게 옮긴 만큼, 그렇게 놓인 손목 자리
        public Quaternion turn;                              // 그렇게 놓인 손의 방향 (손 공간의 축)
        public float boardMix, boxMix;
        public Vector3 boxAt;                                // 상자 옆면을 받친 손목 자리와 방향 (놓은 뒤에도 잠깐 남는다)
        public Quaternion boxTurn;
    }

    static Mesh rightMesh, leftMesh, rightSleeve, leftSleeve;
    static Finger[] fingers;
    static float elbow = 0.272f;
    static Material skinMat, sleeveMat;

    ProceduralWalk walk;
    readonly Arm[] arms = new Arm[2];
    float seed;

    static readonly float[] Rest = { 0f, 0f, 5f, 10f, 14f };       // 힘을 빼면 새끼손가락 쪽이 더 굽는다
    static readonly Vector3 Share = new Vector3(0.33f, 0.42f, 0.25f), Limit = new Vector3(78f, 100f, 62f);
    static readonly Vector3 OppAxis = new Vector3(0.25f, 0.95f, 0.15f).normalized;
    // 손짓의 마디 각 (엄지부터), Tools/hands/gestures.py
    static readonly float[] PenPose = { 14f, 14f, 3f, 54f, 42f, 10f, 64f, 54f, 18f, 70f, 66f, 30f, 68f, 64f, 34f };
    static readonly float[] PointPose = { 6f, 26f, 34f, 16f, 12f, 4f, 58f, 74f, 40f, 64f, 80f, 44f, 66f, 80f, 44f };
    const float PenOpp = 26f, PointOpp = 26f;
    static readonly Vector3 PenAt = new Vector3(0.0191f, 0.0932f, -0.0664f), PenDir = new Vector3(-0.186f, 0.258f, -0.948f);

    // 팔 모델에 새 손을 붙인다. 자료가 없으면 null (예전 손을 그대로 쓴다)
    public static FirstPersonHands Attach(ProceduralWalk walk, Transform root, int layer)
    {
        if (walk == null || !Load()) return null;
        var h = root.gameObject.AddComponent<FirstPersonHands>();
        h.walk = walk;
        h.seed = Random.value * 50f;
        for (int i = 0; i < 2; i++) if (!h.Build(i == 0, layer)) { Destroy(h); return null; }
        return h;
    }

    // 오른손이 따라가며 쥘 물건 (봉투에 담을 때: 물건은 손과 따로 움직인다, StoreWorld.MyHandsCarry.cs)
    public System.Func<Transform> carried;

    // 클립보드 (원점이 아랫변 가운데, 종이는 -z 쪽): 왼손은 왼쪽 가장자리를 받쳐 들고, 펜 끝은 종이에 닿는다 (StoreWorld.ChoreHands.cs)
    public Transform board;
    const float BoardHalf = 0.115f, PageZ = -0.0060f;

    // 두 손으로 양옆을 받쳐 드는 상자 (원점이 한가운데, 폭은 x). StoreWorld.MyHandsLift.cs
    public Transform box;

    // 손짓: 잡무가 매 프레임 시킨다. 그만두려면 None
    public void Gesture(bool left, Sign sign) { var a = arms[left ? 0 : 1]; if (a != null) a.sign = sign; }

    // ------------------------------------------------------------ 자료

    // 처음 손이 나올 때 멈칫하지 않게 게임을 켤 때 미리 읽는다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Warm()
    {
        var cam = Camera.main;
        if (!Load() || cam == null) return;
        // 재질은 처음 그릴 때 그래픽 카드가 준비한다 (0.26초 멈췄다). 눈앞에 점보다 작게 몇 프레임 그려 둔다
        var root = new GameObject("Hands_Warm").transform;
        root.SetParent(cam.transform, false);
        root.localPosition = new Vector3(0f, 0f, 1f);
        root.localScale = Vector3.one * 0.0004f;
        foreach (var part in new[] { new { mesh = rightMesh, mat = skinMat }, new { mesh = rightSleeve, mat = sleeveMat } })
        {
            var r = new GameObject("Part") { layer = 31 }.AddComponent<SkinnedMeshRenderer>();
            r.transform.SetParent(root, false);
            var bones = new Transform[BoneCount];
            for (int b = 0; b < BoneCount; b++) bones[b] = r.transform;
            r.sharedMesh = part.mesh; r.bones = bones; r.rootBone = r.transform; r.sharedMaterial = part.mat;
            r.updateWhenOffscreen = true;
        }
        Destroy(root.gameObject, 0.5f);
    }

    static bool Load()
    {
        if (rightMesh != null && skinMat != null) return true;
        var data = Resources.Load<TextAsset>(Dir + "MyHands");
        var shader = Resources.Load<Shader>(Dir + "NightHands");
        if (data == null || shader == null || !shader.isSupported) return false;
        using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(data.bytes)))
        {
            if (new string(r.ReadChars(4)) != "MYH1") return false;
            elbow = r.ReadSingle();
            fingers = new Finger[Fingers];
            for (int i = 0; i < Fingers; i++)
            {
                var f = fingers[i] = new Finger();
                for (int j = 0; j < 3; j++) f.joint[j] = V3(r);
                for (int j = 0; j < 3; j++) f.len[j] = r.ReadSingle();
                f.size = r.ReadSingle();
                f.along = V3(r); f.back = V3(r); f.side = V3(r);
            }
            ReadMesh(r, "MyHand", out rightMesh, out leftMesh);
            ReadMesh(r, "MySleeve", out rightSleeve, out leftSleeve);
        }
        Resources.UnloadAsset(data);
        skinMat = Skin(shader, "myhand");
        sleeveMat = Skin(shader, "mysleeve");
        return true;
    }

    static Vector3 V3(System.IO.BinaryReader r) { return new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }

    static Material Skin(Shader shader, string name)
    {
        var m = new Material(shader) { name = name };
        m.SetTexture("_BaseMap", Resources.Load<Texture2D>(Dir + name + "_tex"));
        m.SetTexture("_NormalMap", Resources.Load<Texture2D>(Dir + name + "_nrm"));
        m.SetTexture("_MaskMap", Resources.Load<Texture2D>(Dir + name + "_msk"));
        return m;
    }

    static void ReadMesh(System.IO.BinaryReader r, string name, out Mesh right, out Mesh left)
    {
        int n = r.ReadInt32(), ni = r.ReadInt32();
        var pos = new Vector3[n]; var nrm = new Vector3[n]; var tan = new Vector4[n]; var uv = new Vector2[n]; var w = new BoneWeight[n]; var idx = new byte[n * 4];
        for (int i = 0; i < n; i++) pos[i] = V3(r);
        for (int i = 0; i < n; i++) nrm[i] = V3(r);
        for (int i = 0; i < n; i++) tan[i] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        for (int i = 0; i < n; i++) uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
        r.Read(idx, 0, idx.Length);
        for (int i = 0; i < n; i++)
            w[i] = new BoneWeight { boneIndex0 = idx[i * 4], boneIndex1 = idx[i * 4 + 1], boneIndex2 = idx[i * 4 + 2], boneIndex3 = idx[i * 4 + 3], weight0 = r.ReadSingle(), weight1 = r.ReadSingle(), weight2 = r.ReadSingle(), weight3 = r.ReadSingle() };
        var tri = new int[ni];
        for (int i = 0; i < ni; i++) tri[i] = r.ReadInt32();
        right = Make(name + "_R", pos, nrm, tan, uv, w, tri, false);
        left = Make(name + "_L", pos, nrm, tan, uv, w, tri, true);
    }

    static Mesh Make(string name, Vector3[] p, Vector3[] n, Vector4[] t, Vector2[] uv, BoneWeight[] w, int[] tri, bool left)
    {
        if (left)
        {
            p = System.Array.ConvertAll(p, v => new Vector3(-v.x, v.y, v.z));
            n = System.Array.ConvertAll(n, v => new Vector3(-v.x, v.y, v.z));
            t = System.Array.ConvertAll(t, v => new Vector4(-v.x, v.y, v.z, -v.w));
            tri = (int[])tri.Clone();
            for (int i = 0; i + 2 < tri.Length; i += 3) { int k = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = k; }
        }
        var bind = new Matrix4x4[BoneCount];
        for (int b = 0; b < BoneCount; b++)
        {
            var at = Pivot(b);
            if (left) at.x = -at.x;
            bind[b] = Matrix4x4.Translate(-at);
        }
        var m = new Mesh { name = name, vertices = p, normals = n, tangents = t, uv = uv, triangles = tri, boneWeights = w, bindposes = bind };
        // 그림자와 살빛에 쓰는 값 (NightHands.shader): 그림자 모양을 안으로 줄일 만큼, 그림자를 드리우나 (위팔은 아니다), 얇은 손인가 굵은 팔인가
        var cast = new List<Vector3>(p.Length);
        foreach (var v in p)
        {
            float arm = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, -0.06f, v.y));
            cast.Add(new Vector3(Mathf.Lerp(0.0022f, 0.0085f, arm), v.y > -0.235f ? 1f : 0f, 1f - arm));
        }
        m.SetUVs(1, cast);
        m.RecalculateBounds();
        m.UploadMeshData(false);
        return m;
    }

    // 뼈가 도는 자리 (손 공간)
    static Vector3 Pivot(int b)
    {
        if (b < 5 || b >= 37) return new Vector3(0f, -elbow, 0f);
        if (b < 7) return Vector3.zero;
        return fingers[(b - 7) / 6].joint[(b - 7) % 6 / 2];
    }

    // ------------------------------------------------------------ 팔 하나

    bool Build(bool left, int layer)
    {
        var a = new Arm { left = left, flip = left ? -1f : 1f };
        Vector3 ua, lb; float lower;
        if (!walk.ArmBones(left, out a.up, out a.low, out a.end, out ua, out lb, out lower)) return false;
        a.scale = lower / elbow;
        a.upFix = Axes(ua, a.flip); a.lowFix = Axes(lb, a.flip);
        var root = new GameObject(left ? "MyHand_L" : "MyHand_R").transform;
        root.SetParent(transform, false);
        root.gameObject.layer = layer;
        for (int b = 0; b < BoneCount; b++)
        {
            a.bone[b] = new GameObject("b" + b).transform;
            a.bone[b].SetParent(root, false);
            a.bone[b].localScale = Vector3.one * a.scale;
        }
        Renderer(root, "Skin", left ? leftMesh : rightMesh, skinMat, a, layer);
        Renderer(root, "Sleeve", left ? leftSleeve : rightSleeve, sleeveMat, a, layer);
        for (int i = 0; i < Fingers; i++) { var v = Bend(i, 16f); for (int j = 0; j < 3; j++) a.bend[i * 3 + j] = a.want[i * 3 + j] = v[j]; }
        arms[left ? 0 : 1] = a;
        return true;
    }

    static void Renderer(Transform root, string name, Mesh mesh, Material mat, Arm a, int layer)
    {
        var go = new GameObject(name) { layer = layer };
        go.transform.SetParent(root, false);
        var r = go.AddComponent<SkinnedMeshRenderer>();
        r.sharedMesh = mesh;
        r.bones = a.bone;
        r.rootBone = a.bone[6];
        r.sharedMaterial = mat;
        r.quality = SkinQuality.Bone4;
        r.updateWhenOffscreen = true;
        r.shadowCastingMode = mat == sleeveMat ? ShadowCastingMode.Off : ShadowCastingMode.On;   // 계산대 위에 손 그림자가 있어야 손이 떠 보이지 않는다 (CCTV 카메라는 이 층을 안 그리니 거기엔 안 생긴다). 소매는 제 팔에 톱니 같은 그늘을 드리워 뺀다
        r.receiveShadows = true;
    }

    // 기준 자세에서 손 공간의 축: 손끝 쪽은 팔이 내려가는 쪽, 손등은 몸 바깥, 엄지는 앞
    static Quaternion Axes(Vector3 dir, float side)
    {
        var palm = new Vector3(dir.y * side, -dir.x * side, 0f);
        return Quaternion.LookRotation(-palm, dir);
    }

    // 손 공간의 회전·자리를 왼손이면 뒤집는다
    static Quaternion Flip(Quaternion q, float f) { return f > 0f ? q : new Quaternion(q.x, -q.y, -q.z, q.w); }
    static Vector3 Flip(Vector3 v, float f) { return new Vector3(v.x * f, v.y, v.z); }

    void LateUpdate()
    {
        if (walk == null) return;
        float dt = Time.deltaTime;
        foreach (var a in arms) if (a != null && a.end != null) { Hold(a, dt); Fist(a, dt); Pose(a); }
    }

    // 무엇을 쥐었나. 손과 따로 움직이는 물건이면 손을 그 옆면에 갖다 댄다 (팔은 조금 늦게 따라가 물건과 벌어진다)
    void Hold(Arm a, float dt)
    {
        var held = walk.HeldNow(a.left);
        var loose = held == null && !a.left && carried != null ? carried() : null;
        if (loose != null) held = loose;
        if (box != null) held = box;
        if (held != a.held) { a.held = held; if (held != null) a.heldBox = Box(held, out a.heldRound); }
        var want = Vector3.zero;
        float s = a.scale * walk.transform.lossyScale.y;
        a.turn = a.end.rotation * a.lowFix;
        bool onBoard = board != null && held == board;
        a.boardMix = Mathf.MoveTowards(a.boardMix, onBoard ? 1f : 0f, dt * 6f);
        if (onBoard)
        {
            // 네 손가락은 판 뒤에, 엄지는 앞에: 판의 왼쪽 가장자리가 엄지와 검지 사이에 든다
            float m = Mathf.SmoothStep(0f, 1f, a.boardMix);
            var along = board.rotation * new Vector3(0.80f, 0.60f, 0f);
            var to = Quaternion.LookRotation(board.forward, along);
            var at = board.TransformPoint(new Vector3(-BoardHalf, 0.085f, 0.003f)) - to * Flip(Web, a.flip) * s;
            a.turn = Quaternion.Slerp(a.turn, to, m);
            a.hand = Vector3.Lerp(a.end.position, at, m);
            a.shift = Vector3.zero;
            return;
        }
        if (board != null && a.sign == Sign.Pen && a.signMix > 0.6f)
        {
            // 손은 팔이 움직이는 대로 오가고, 펜 끝만 종이 겉으로 데려온다
            var tip = a.end.position + a.turn * Flip(PenAt + PenDir * 0.029f, a.flip) * s;
            var p = board.InverseTransformPoint(tip);
            p = new Vector3(Mathf.Clamp(p.x, -0.045f, 0.075f), Mathf.Clamp(p.y, 0.09f, 0.235f), PageZ);
            want = Vector3.ClampMagnitude(board.TransformPoint(p) - tip, 0.16f);
            a.shift = Vector3.Lerp(a.shift, want, 1f - Mathf.Exp(-dt * 14f));
        }
        else if (loose != null)
        {
            var out1 = transform.right * a.flip;
            var x = loose.rotation;
            var e = a.heldBox.extents;
            float reach = Mathf.Abs(Vector3.Dot(x * Vector3.right, out1)) * e.x + Mathf.Abs(Vector3.Dot(x * Vector3.up, out1)) * e.y + Mathf.Abs(Vector3.Dot(x * Vector3.forward, out1)) * e.z;
            var side = loose.position + x * a.heldBox.center + out1 * (reach - 0.001f);
            var palm = a.end.position + a.turn * Flip(Palm, a.flip) * s;
            want = side - palm;
            want *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.07f, 0.18f, want.magnitude));   // 아직 멀면 기다린다
            a.shift = Vector3.Lerp(a.shift, want, 1f - Mathf.Exp(-dt * 40f));
        }
        else a.shift = Vector3.Lerp(a.shift, Vector3.zero, 1f - Mathf.Exp(-dt * 9f));
        a.hand = a.end.position + a.shift;
        OnBox(a, s, dt);
    }

    // 상자 양옆에 손바닥을 대고 손가락은 앞·아래로, 엄지는 위로
    void OnBox(Arm a, float s, float dt)
    {
        a.boxMix = Mathf.MoveTowards(a.boxMix, box != null ? 1f : 0f, dt * 5f);
        if (a.boxMix <= 0f) return;
        if (box != null)
        {
            // 내 쪽에서 본 왼쪽·오른쪽 끝을 잡는다. 반듯하면 옆면 가운데, 비스듬히 놓였으면 그쪽 모서리
            var e = a.heldBox.extents;
            var out1 = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized * a.flip;
            var fwd = Vector3.Cross(out1 * a.flip, Vector3.up);
            var grip = box.position + box.rotation * a.heldBox.center;
            float deep = 0f, tall = 0f, slant = 0f;
            for (int i = 0; i < 3; i++)
            {
                var axis = box.rotation * (i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward);
                float o = Vector3.Dot(axis, out1), f = Vector3.Dot(axis, fwd);
                grip += axis * (e[i] * Mathf.Clamp(o / 0.25f, -1f, 1f));
                deep += Mathf.Abs(f) * e[i];
                tall += Mathf.Abs(axis.y) * e[i];
                slant = Mathf.Max(slant, Mathf.Min(Mathf.Abs(o), Mathf.Abs(f)));
            }
            grip += -out1 * 0.001f - Vector3.up * (tall * 0.25f) - fwd * (deep * 0.35f * Mathf.Clamp01(1f - slant / 0.25f));
            a.boxTurn = Quaternion.LookRotation(out1, fwd * 0.84f - Vector3.up * 0.54f);
            a.boxAt = grip - a.boxTurn * Flip(Palm, a.flip) * s;
        }
        float m = Mathf.SmoothStep(0f, 1f, a.boxMix);
        a.hand = Vector3.Lerp(a.hand, a.boxAt, m);
        a.turn = Quaternion.Slerp(a.turn, a.boxTurn, m);
    }

    static readonly Vector3 Palm = new Vector3(0f, 0.080f, -0.0165f);   // 손바닥 살의 겉 (손가락 뿌리 안쪽)
    static readonly Vector3 Web = new Vector3(0.037f, 0.056f, -0.0250f);   // 엄지와 검지 사이

    // ------------------------------------------------------------ 손가락을 얼마나 굽힐까

    static Vector3 Bend(int finger, float curl)
    {
        if (finger == 0)
        {
            float k = Mathf.Clamp01(curl / 64f), b = 4f * k * (1f - k);
            return new Vector3(4f + 2f * k + 4f * b, 10f + 20f * k, 8f + 42f * k);
        }
        float t = 24f + Rest[finger] + 1.2f * curl + 0.026f * curl * curl;
        return Vector3.Max(Vector3.one * -10f, Vector3.Min(Share * t, Limit));
    }

    static float Opposed(float curl) { float k = Mathf.Clamp01(curl / 64f); return 10f + 20f * k + 48f * k * (1f - k); }

    void Fist(Arm a, float dt)
    {
        float curl = walk.CurlNow(a.left);
        a.oppWant = Opposed(curl);
        for (int i = 0; i < Fingers; i++) { var v = Bend(i, curl); for (int j = 0; j < 3; j++) a.want[i * 3 + j] = v[j]; }
        if (a.held != null) Wrap(a, curl);
        // 가만히 있는 손도 아주 조금씩 움직인다 (물건을 쥐면 덜)
        float alive = a.held != null ? 0.25f : 1f, time = Time.time * 0.45f + seed + (a.left ? 9f : 0f);
        for (int i = 0; i < Fingers; i++)
        {
            float w = (Mathf.PerlinNoise(time, i * 3.7f) - 0.5f) * 5f * alive;
            a.want[i * 3] += w; a.want[i * 3 + 1] += w * 0.8f;
        }
        a.signMix = Mathf.MoveTowards(a.signMix, a.sign == Sign.None ? 0f : 1f, dt * 5f);
        if (a.sign != Sign.None)
        {
            var to = a.sign == Sign.Pen ? PenPose : PointPose;
            float m = Mathf.SmoothStep(0f, 1f, a.signMix);
            for (int i = 0; i < a.want.Length; i++) a.want[i] = Mathf.Lerp(a.want[i], to[i], m);
            a.oppWant = Mathf.Lerp(a.oppWant, a.sign == Sign.Pen ? PenOpp : PointOpp, m);
        }
        Pen(a, a.sign == Sign.Pen && a.signMix > 0.5f);
        for (int i = 0; i < a.bend.Length; i++)
            a.bend[i] = Mathf.Lerp(a.bend[i], a.want[i], 1f - Mathf.Exp(-dt * (16f - (i / 3) * 0.9f)));   // 새끼손가락 쪽이 조금 늦다
        a.opp = Mathf.Lerp(a.opp, a.oppWant, 1f - Mathf.Exp(-dt * 13f));
    }

    // 물건을 감싼다: 손가락마다 편 채로 시작해 마디를 함께 오므리다가, 겉에 닿은 마디까지는 멈추고 그다음 마디만 더 굽힌다
    void Wrap(Arm a, float curl)
    {
        Matrix4x4 hand = Matrix4x4.TRS(a.hand, a.turn, Vector3.one * a.scale * walk.transform.lossyScale.y);
        var to = Matrix4x4.TRS(a.held.position, a.held.rotation, Vector3.one).inverse * hand;
        const int Steps = 30;
        for (int i = 0; i < Fingers; i++)
        {
            var f = fingers[i];
            bool thumb = i == 0;
            float opp = thumb ? Mathf.Lerp(46f, 30f, Mathf.InverseLerp(22f, 70f, curl)) : 0f;
            if (thumb) a.oppWant = opp;
            var max = thumb ? new Vector3(34f, 40f, 46f) : Vector3.Min(Bend(i, Mathf.Min(64f, curl + 14f)) + Vector3.one * 8f, Limit);
            var v = thumb ? new Vector3(-16f, -4f, -4f) : new Vector3(-14f, 2f, 2f);
            var from = v;
            int free = 0;
            for (int s = 0; s <= Steps && free < 3; s++)
            {
                for (int j = free; j < 3; j++) v[j] = Mathf.Lerp(from[j], max[j], s / (float)Steps);
                int hit = Touch(a, f, v, opp, to);
                if (hit >= 0) free = Mathf.Max(free, hit + 1);
            }
            for (int j = 0; j < 3; j++) a.want[i * 3 + j] = v[j];
        }
    }

    // 이렇게 굽히면 물건에 닿는 마디 (없으면 -1). 손끝 쪽부터 본다
    int Touch(Arm a, Finger f, Vector3 bend, float opp, Matrix4x4 to)
    {
        var q = Quaternion.AngleAxis(opp, OppAxis);
        var p = f.joint[0];
        int hit = -1;
        for (int j = 0; j < 3; j++)
        {
            q = q * Quaternion.AngleAxis(-bend[j], f.side);
            var d = q * f.along;
            var back = q * f.back;
            float r = (j == 0 ? 0.0100f : j == 1 ? 0.0086f : 0.0072f) * f.size;
            for (int k = 1; k <= 3; k++)
            {
                if (j == 0 && k == 1) continue;   // 뿌리 쪽은 손바닥 살이다
                var x = p + d * (f.len[j] * k / 3f * (j == 2 ? 0.92f : 1f)) - back * (r * 0.35f);
                if (Outside(a, to.MultiplyPoint3x4(Flip(x, a.flip))) < r * 0.65f) { hit = j; break; }
            }
            p += d * f.len[j];
        }
        return hit;
    }

    // 물건 겉에서 떨어진 거리 (안이면 음수). 둥근 물건은 타원 기둥, 아니면 상자
    static float Outside(Arm a, Vector3 p)
    {
        var h = a.heldBox.extents;
        var q = p - a.heldBox.center;
        float y = Mathf.Abs(q.y) - h.y;
        if (a.heldRound)
        {
            float e = Mathf.Sqrt(q.x * q.x / (h.x * h.x) + q.z * q.z / (h.z * h.z));
            float s = (e - 1f) * Mathf.Min(h.x, h.z);
            return y > 0f && s > 0f ? Mathf.Sqrt(y * y + s * s) : Mathf.Max(y, s);
        }
        float x = Mathf.Abs(q.x) - h.x, z = Mathf.Abs(q.z) - h.z;
        float o = new Vector3(Mathf.Max(x, 0f), Mathf.Max(y, 0f), Mathf.Max(z, 0f)).magnitude;
        return o + Mathf.Min(Mathf.Max(x, Mathf.Max(y, z)), 0f);
    }

    static readonly List<Vector3> scan = new List<Vector3>();

    public static Bounds Extent(Transform item) { bool round; return Box(item, out round); }

    // 물건의 방향에 맞춘 상자와, 위에서 본 모양이 둥근지
    static Bounds Box(Transform item, out bool round)
    {
        var inv = Matrix4x4.TRS(item.position, item.rotation, Vector3.one).inverse;
        Bounds b = default;
        bool any = false;
        round = false;
        foreach (var r in item.GetComponentsInChildren<Renderer>())
        {
            var mf = r.GetComponent<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null) continue;
            var m = inv * r.localToWorldMatrix;
            var mb = mesh.bounds;
            for (int c = 0; c < 8; c++)
            {
                var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c >> 1 & 2) - 1)));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
            }
        }
        if (!any) return new Bounds(Vector3.zero, Vector3.one * 0.05f);
        b.extents = Vector3.Max(b.extents, Vector3.one * 0.002f);
        // 둥근가: 꼭짓점이 모서리 쪽에 하나도 없다
        float corner = 0f;
        bool read = false;
        foreach (var mf in item.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
            read = true;
            var m = inv * mf.transform.localToWorldMatrix;
            mf.sharedMesh.GetVertices(scan);
            int step = Mathf.Max(1, scan.Count / 600);
            for (int i = 0; i < scan.Count; i += step)
            {
                var p = m.MultiplyPoint3x4(scan[i]) - b.center;
                corner = Mathf.Max(corner, Mathf.Abs(p.x) / b.extents.x + Mathf.Abs(p.z) / b.extents.z);
            }
        }
        round = read && corner < 1.62f;
        return b;
    }

    // ------------------------------------------------------------ 뼈를 놓는다

    // 손목이 놓인 자리에 맞춰 팔꿈치를 다시 굽힌다 (손을 물건·클립보드에 갖다 댄 만큼 아래팔도 따라간다).
    // 계산대에서는 손이 멀리 닿게 몸을 눈보다 70cm 나 앞으로 내민다 (StoreWorld.CounterHands.cs). 그대로 그리면 어깨가 계산대 속에 있어
    // 위팔이 윗판을 뚫고 잘려 보인다. 그때는 팔이 눈 아래 제 어깨에서 나오게 잇는다.
    void Elbow(Arm a, float s, ref Vector3 wrist, ref Vector3 elbowAt, ref Quaternion u, ref Quaternion l)
    {
        if (view == null) { var c = Camera.main; if (c == null) return; view = c.transform; }
        float side = a.flip;
        var yaw = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        var own = view.position + yaw * new Vector3(side * 0.20f, -0.25f, -0.04f) * s;
        float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.30f, Vector3.Distance(a.up.position, own)));
        var from = Vector3.Lerp(a.up.position, own, w);
        float la = UpperLen * s, lb = elbow * s, reach = (la + lb) * 0.97f;
        var to = wrist - from;
        float d = to.magnitude;
        if (d < 0.05f) return;
        if (d > reach)
        {
            // 안 닿으면 어깨를 내민다 (몸을 숙인다). 잡무에서 내려다볼 때는 조금만: 더 내밀면 잘린 위팔이 화면에 들어온다. 그래도 안 닿으면 손이 덜 간다
            float pull = w > 0.01f ? d - reach : Mathf.Min(d - reach, 0.10f * s);
            from += to * (pull / d);
            if (d - pull > reach) wrist = from + to * (reach / d);
            d = reach;
        }
        // 손이 몸에 가까우면 화면 밖 어깨를 뒤로 물린다: 팔꿈치가 96° 넘게 굽으면 아래팔과 위팔 살이 서로 파고들어 경계가 톱니처럼 보인다
        float least = Mathf.Sqrt(la * la + lb * lb + 2f * la * lb * Mathf.Cos(96f * Mathf.Deg2Rad));
        if (d < least) { from -= to * ((least - d) / to.magnitude); d = least; }
        var dir = to.normalized;
        float cos = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f), sin = Mathf.Sqrt(1f - cos * cos);
        var was = elbowAt - a.up.position;                                     // 지금 팔꿈치가 벌어진 쪽
        was = (was - dir * Vector3.Dot(was, dir)).normalized;
        // 계산대에서 팔꿈치는 아래·바깥으로. 윗판에 닿으면 닿지 않을 때까지 바깥으로 든다
        var at = elbowAt;
        for (int i = 0; i <= 8; i++)
        {
            var hint = was;
            if (w > 0f)
            {
                float out1 = Mathf.Lerp(28f, 105f, i / 8f) * Mathf.Deg2Rad;
                hint = yaw * new Vector3(side * Mathf.Sin(out1), -Mathf.Cos(out1), -0.12f);
                hint = Vector3.Slerp(was, (hint - dir * Vector3.Dot(hint, dir)).normalized, w);
            }
            at = from + dir * (la * cos) + hint * (la * sin);
            if (w <= 0f || !ProceduralWalk.Table.HasValue) break;
            var b = ProceduralWalk.Table.Value;
            b.Expand(0.10f);
            if (!b.Contains(at) && !b.Contains(Vector3.Lerp(at, from, 0.4f))) break;
        }
        Vector3 up = (at - from).normalized, fore = (wrist - at).normalized;
        var hinge = Vector3.Cross(fore, up);
        if (hinge.sqrMagnitude < 1e-6f) return;
        hinge = hinge.normalized * side;
        elbowAt = at;
        u = Quaternion.LookRotation(hinge, up);
        l = Quaternion.LookRotation(hinge, fore);
    }

    const float UpperLen = 0.329f;
    Transform view;

    void Pose(Arm a)
    {
        Quaternion u = a.up.rotation * a.upFix, l = a.low.rotation * a.lowFix, h = a.turn;
        Vector3 e = a.low.position, w = a.hand;
        Elbow(a, a.scale * walk.transform.lossyScale.y, ref w, ref e, ref u, ref l);
        a.hand = w;
        a.bone[0].SetPositionAndRotation(e, u);
        a.bone[1].SetPositionAndRotation(e, Quaternion.Slerp(u, l, 0.5f));
        a.bone[2].SetPositionAndRotation(e, l);
        // 팔오금 살은 굽힌 만큼 위팔 쪽과 아래팔 쪽으로 밀려난다
        Vector3 ua = u * Vector3.up, fa = l * Vector3.up;
        float slide = 0.043f * a.scale * walk.transform.lossyScale.y * Mathf.Tan(Mathf.Min(120f, Vector3.Angle(ua, fa)) * 0.5f * Mathf.Deg2Rad);
        a.bone[37].SetPositionAndRotation(e - ua * slide, u);
        a.bone[38].SetPositionAndRotation(e + fa * slide, l);
        // 손목을 돌리면 아래팔이 손목 쪽으로 갈수록 함께 비틀린다
        var rel = Quaternion.Inverse(l) * h;
        if (rel.w < 0f) rel = new Quaternion(-rel.x, -rel.y, -rel.z, -rel.w);
        float roll = 2f * Mathf.Atan2(rel.y, rel.w) * Mathf.Rad2Deg;
        var swing = rel * Quaternion.AngleAxis(-roll, Vector3.up);
        a.bone[3].SetPositionAndRotation(e, l * Quaternion.AngleAxis(roll * 0.33f, Vector3.up));
        a.bone[4].SetPositionAndRotation(e, l * Quaternion.AngleAxis(roll * 0.67f, Vector3.up));
        a.bone[5].SetPositionAndRotation(w, l * Quaternion.Slerp(Quaternion.identity, swing, 0.5f) * Quaternion.AngleAxis(roll * 0.95f, Vector3.up));
        a.bone[6].SetPositionAndRotation(w, h);
        float s = a.scale * walk.transform.lossyScale.y;
        for (int i = 0; i < Fingers; i++)
        {
            var f = fingers[i];
            var q = Quaternion.identity;
            var p = f.joint[0];
            for (int j = 0; j < 3; j++)
            {
                float ang = -a.bend[i * 3 + j];
                Quaternion half = Quaternion.AngleAxis(ang * 0.5f, f.side), full = Quaternion.AngleAxis(ang, f.side);
                if (i == 0 && j == 0) { half = Quaternion.AngleAxis(a.opp * 0.5f, OppAxis) * half; full = Quaternion.AngleAxis(a.opp, OppAxis) * full; }
                var at = w + h * Flip(p, a.flip) * s;
                int b = 7 + i * 6 + j * 2;
                a.bone[b].SetPositionAndRotation(at, h * Flip(q * half, a.flip));
                q = q * full;
                a.bone[b + 1].SetPositionAndRotation(at, h * Flip(q, a.flip));
                if (j < 2) p += q * (f.joint[j + 1] - f.joint[j]);
            }
        }
        if (a.pen != null && a.pen.gameObject.activeSelf)
            a.pen.SetPositionAndRotation(w + h * Flip(PenAt, a.flip) * s, h * Quaternion.FromToRotation(Vector3.up, -Flip(PenDir, a.flip)));
    }

    // ------------------------------------------------------------ 볼펜

    void Pen(Arm a, bool on)
    {
        if (!on) { if (a.pen != null) a.pen.gameObject.SetActive(false); return; }
        if (a.pen == null)
        {
            a.pen = new GameObject("Pen").transform;
            a.pen.SetParent(a.bone[6].parent, false);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return;
            Rod(a.pen, 0.030f, 0.118f, 0.0078f, new Color(0.86f, 0.87f, 0.88f), lit, false);    // 몸통
            Rod(a.pen, -0.004f, 0.034f, 0.0082f, new Color(0.06f, 0.07f, 0.09f), lit, false);   // 고무 손잡이
            Rod(a.pen, -0.020f, 0.017f, 0.0054f, new Color(0.55f, 0.56f, 0.58f), lit, true);
            Rod(a.pen, -0.029f, 0.010f, 0.0016f, new Color(0.55f, 0.56f, 0.58f), lit, true);    // 심
            Rod(a.pen, 0.148f, 0.012f, 0.0048f, new Color(0.06f, 0.07f, 0.09f), lit, false);    // 누르는 단추
        }
        a.pen.gameObject.SetActive(true);
    }

    static void Rod(Transform root, float from, float len, float wide, Color c, Shader lit, bool metal)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(go.GetComponent<Collider>());
        go.layer = root.parent.gameObject.layer;
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(0f, from + len * 0.5f, 0f);
        go.transform.localScale = new Vector3(wide, len * 0.5f, wide);
        var m = new Material(lit) { color = c };
        m.SetFloat("_Smoothness", metal ? 0.7f : 0.45f);
        m.SetFloat("_Metallic", metal ? 0.8f : 0f);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }
}
