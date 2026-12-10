using System.Collections.Generic;
using UnityEngine;

// 바깥 이상현상이 가까이 가면 움직인다 (RunRules.Runner*, OutsideCatchRisk). 신고·놓친 것의 셈은 다른 이상현상과 같다.
// 모습은 실사 그림(Resources/Anomaly/*.png, Tools/story/anomaly_art.py 로 만든다)과 손님 모델.
//  out_figure        서 있는 사람. 숨도 안 쉬다가 내가 보면 고개를 돌려 나를 본다.
//                    RunnerFromDay 부터는 달려온다: RunnerHaltDist 앞에서 RunnerHaltSec 동안 고개를 꺾고 숨을 몰아쉬다가 덮친다.
//                    덮치면 위험도 +OutsideCatchRisk, 정면에서 얼굴을 들이밀고(StoreWorld.Catch.cs) 순찰이 끝난다(놓친 것으로 세지 않는다). 그 전에 신고하면 사라진다.
//                    길이 막혀 있으면(벽·차) 서서 노려보다가 길이 트이면 온다. 그 전 날에는 고개로 따라 보며 몇 걸음 다가오고 선다.
//  out_window_face   불 꺼진 창 안쪽 깊이 사람이 서 있다(window_lurk). 가까이 가 창을 올려다보면 유리로 달려들어 얼굴과 두 손바닥을 붙인다(쾅, window_face).
//                    붙은 채로 가끔 손바닥으로 유리를 친다. 멀리 가면 다시 방 안쪽으로 물러난다.
//  out_shutter_open  반쯤 열린 셔터 밑에서 거꾸로 누운 얼굴이 내다본다. 다가가면 얼굴이 어둠으로 물러나고 셔터가 덜컹거리더니
//                    손 하나가 바닥을 긁으며 뻗어 나온다. 더 다가가면 홱 들어간다. 멀어지면 얼굴이 다시 내다본다.
//  out_eyes          어둠 속 눈. 손전등을 받으면 얼굴이 어렴풋이 보인다. 손전등으로 똑바로 비추면 감았다가
//                    더 가까운 곳에서 다시 뜬다 (처음엔 바닥 가까이 낮게, 다음엔 눈높이에서 바로 앞).
//  out_lying_figure  쓰레기 더미 옆에 누운 사람. 다가가면 목이 꺾이는 소리와 함께 고개를 홱 돌려 나를 보고, 그 뒤로 계속 따라 본다.
//                    6일차부터는 바로 곁에 서면 상체가 뻣뻣하게 벌떡 들렸다가 도로 눕는다.
// 판정 영역(Target)은 움직이는 것에 붙여 함께 옮긴다. 수칙 노트를 보거나 잡무를 하는 동안(patrolInput 이 꺼짐)은 멈춘다.
public partial class StoreWorld
{
    class Fear
    {
        public string kind;
        public Transform root;            // 움직이는 것 (판정 영역도 그 밑에 있다)
        public ProceduralWalk walk;
        public Transform head;
        public int stage, hops;
        public float t, wait, speed, yaw, idle;
        public Vector3 home, normal, facePos;
        public Renderer face, hand;
        public Renderer[] glints;
        public Material mat;
        public Transform shutter;
        public Vector3 shutterPos;
        public bool rose;
    }
    readonly List<Fear> fears = new List<Fear>();
    string outsideCaught;     // 방금 덮친 이상현상 (GameController 가 TakeOutsideCatch 로 가져간다)
    static Texture2D artWindow, artWindowLurk, artShutter, artHand, artEyes;
    static AudioClip glassSlam, shutterRattle, nailScrape, boneCrack, lungeShriek;

    // 그림 속 자리 (anomaly_art.py 의 PICKS 에 맞춘다)
    static readonly Vector2 WindowFaceAt = new Vector2(0.48f, 0.58f);    // window_face: 얼굴 가운데 (anomaly_art.py export_win 이 알려 준다)
    static readonly Vector2[] EyeAt = { new Vector2(0.255f, 0.5f), new Vector2(0.745f, 0.5f) };   // dark_eyes: 두 눈 (export 가 알려 준다)
    static readonly Vector2 EyeCard = new Vector2(0.2f, 0.2f / 2.875f);     // 눈 사이가 10cm 남짓: 사람 눈보다 조금 크다
    // 창 그림 배율: 클수록 작게, WindowNear 면 유리에 붙은 사람 크기 (얼굴 너비 30cm 남짓). WindowLunge: 달려드는 처음 모습
    // 12-10 사용자: "흰색 귀신 같은 이미지가 너무 현실감 없다" — 방 안쪽 모습은 같은 그림을 작게 줄인 것이라 검은 판에 붙인 사진 같았고,
    // 바탕색이 흰색이라 거리 불빛에 창 전체가 갈색으로 밝았고, 붙은 얼굴은 하얗게 빛났다(0.62). 방 안쪽은 따로 그린 어두운 방(window_lurk)을
    // 창 크기 그대로 쓰고, 바탕색을 낮추고, 붙은 얼굴도 어렴풋이만 빛나게 한다.
    const float WindowFar = 4.0f, WindowNear = 1.45f, WindowLunge = 2.6f;
    const float WindowLurkGlow = 0.35f, WindowNearGlow = 0.55f;
    static readonly Color WindowBase = new Color(0.3f, 0.3f, 0.3f);
    static readonly Color ShutterFaceTint = new Color(0.8f, 0.8f, 0.8f, 1f);
    const float HandLen = 0.42f;   // reach_hand 그림 세로 (팔뚝 + 손, 손이 조금 길다)

    // 덮쳤으면 한 번 true
    public bool TakeOutsideCatch(out string kind)
    {
        kind = outsideCaught;
        outsideCaught = null;
        return kind != null;
    }

    void EndFears()
    {
        fears.Clear();
        outsideCaught = null;
    }

    // ------------------------------------------------------------ 만들기 (ActivateOutside 에서)

    static Texture2D Art(string name, ref Texture2D cache)
    {
        if (cache == null)
        {
            cache = Resources.Load<Texture2D>("Anomaly/" + name);
            if (cache != null) cache.wrapMode = TextureWrapMode.Clamp;
        }
        return cache;
    }

    // 불투명 + 스스로 어렴풋이 빛나는 그림 (어둠 속에서도 보이게)
    Material ArtLit(Texture2D tex, float glow)
    {
        var m = new Material(LitBase());
        m.color = Color.white;
        m.SetColor("_BaseColor", Color.white);
        if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTexture("_EmissionMap", tex); }
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        m.SetColor("_EmissionColor", Color.white * glow);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.75f);   // 유리 뒤: 반들반들
        return m;
    }

    // 스스로 보이는 투명 그림 (빛을 받지 않아도 어둠 속에 어렴풋이 보인다: 어둠 속 눈, 셔터 밑 얼굴·손).
    // 빌드에 늘 들어 있는 Sprites/Default 를 쓴다 (StoreWorld.Commute 의 창가 사람과 같다).
    static Material ArtGlow(Texture2D tex, Color tint)
    {
        var m = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
        m.color = tint;
        return m;
    }

    GameObject Card(Transform parent, Vector3 pos, Quaternion rot, Vector2 size, Material mat)
    {
        var q = Part(PrimitiveType.Quad, parent, Vector3.zero, new Vector3(size.x, size.y, 1f), mat, Color.white);
        q.transform.SetPositionAndRotation(pos, rot);
        var r = q.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return q;
    }

    static void Tint(Renderer r, Color c)
    {
        var b = new MaterialPropertyBlock();
        r.GetPropertyBlock(b);
        b.SetColor("_BaseColor", c);
        b.SetColor("_Color", c);
        r.SetPropertyBlock(b);
    }

    static Transform FindBone(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }

    // out_figure: 서 있는 사람 (Figure) 에 움직임을 붙인다
    void FearRunner(string kind, Anomaly a, Transform root, Vector3 at, float yaw)
    {
        var fig = Figure(root, at, yaw, new Color(0.05f, 0.05f, 0.06f), 0);
        Target(kind, a, fig, at + new Vector3(0, 0.95f, 0), new Vector3(0.8f, 1.9f, 0.8f), Lang.T("사람"));
        var f = new Fear { kind = kind, root = fig, walk = fig.GetComponentInChildren<ProceduralWalk>(), home = at, yaw = yaw };
        if (f.walk != null)
        {
            f.head = FindBone(fig, "Head");
            f.walk.FootDown += left =>
            {
                if (f.root != null && (f.stage == 2 || f.stage == 6)) PlayFoot("labor", f.walk.StrikePoint(left), 0.95f);
                else if (f.root != null && f.stage == 5) PlayFoot("labor", f.walk.StrikePoint(left), 0.45f);
            };
        }
        fears.Add(f);
    }

    // out_window_face: 창 크기만 한 그림 한 장. 배율을 크게 하면 방 안쪽 깊이 작게, 1 이면 유리에 붙어 있다.
    void FearWindow(string kind, Anomaly a, Transform root, int w)
    {
        var c = OutsideLayout.Windows[w];
        var nrm = OutsideLayout.WindowNormals[w];
        var right = Vector3.Cross(Vector3.up, nrm);
        var size = new Vector2(1.4f, 1.1f);
        var center = c;
        float front = 0.02f;
        var pane = outsideRoot.Find("Window_" + w);
        if (pane != null)
        {
            var b = BoundsOf(pane);
            size = new Vector2((Mathf.Abs(right.x) > 0.5f ? b.size.x : b.size.z) * 0.97f, b.size.y * 0.97f);
            center = b.center;
            front = Mathf.Abs(nrm.x) * b.extents.x + Mathf.Abs(nrm.z) * b.extents.z + 0.008f;
        }
        var mat = ArtLit(Art("window_face", ref artWindow), 0.16f);
        mat.SetColor("_BaseColor", WindowBase);
        mat.color = WindowBase;
        // 다른 어두운 창(Window_Dark)과 같은 반들거림: 0.75 면 비스듬히 볼 때 가로등 빛이 창 전체에 넓게 번져 베이지색 판처럼 보였다
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.92f);
        var q = Card(root, center + nrm * front, Quaternion.LookRotation(-nrm), size, mat);
        var tgt = Target(kind, a, root, c + nrm * 0.15f, new Vector3(1.8f, 1.6f, 0.6f), Lang.T("창문"));
        tgt.transform.rotation = Quaternion.LookRotation(nrm);
        var f = new Fear { kind = kind, root = q.transform, face = q.GetComponent<Renderer>(), mat = mat, home = center, normal = nrm };
        WindowLurk(f);
        fears.Add(f);
    }

    // 방 안쪽 깊이 서 있는 모습: 어두운 방 그림을 창 크기 그대로 (그림이 없으면 예전처럼 얼굴 그림을 작게)
    static void WindowLurk(Fear f)
    {
        var lurk = Art("window_lurk", ref artWindowLurk);
        if (lurk == null) { WindowZoom(f, WindowFar, 0.16f); return; }
        f.mat.SetTexture("_BaseMap", lurk);
        f.mat.SetTexture("_EmissionMap", lurk);
        f.mat.SetTextureScale("_BaseMap", Vector2.one);
        f.mat.SetTextureOffset("_BaseMap", Vector2.zero);
        f.mat.SetColor("_EmissionColor", Color.white * WindowLurkGlow);
    }

    // 유리에 붙은 모습 (s: 배율)
    static void WindowPress(Fear f, float s, float glow)
    {
        var face = Art("window_face", ref artWindow);
        if (face != null && f.mat.GetTexture("_BaseMap") != face)
        {
            f.mat.SetTexture("_BaseMap", face);
            f.mat.SetTexture("_EmissionMap", face);
        }
        WindowZoom(f, s, glow);
    }

    static void WindowZoom(Fear f, float s, float glow)
    {
        // 얼굴이 창 가운데에 오게 (그림 밖은 가장자리의 검은색이 이어진다: Clamp)
        f.mat.SetTextureScale("_BaseMap", new Vector2(s, s));
        f.mat.SetTextureOffset("_BaseMap", WindowFaceAt - 0.5f * s * Vector2.one);
        f.mat.SetColor("_EmissionColor", Color.white * glow);
    }

    // out_shutter_open: 셔터를 들어 올린 틈의 검은 판, 그 앞에 얼굴, 셔터 안쪽 바닥에 숨은 손
    void FearShutter(string kind, Anomaly a, Transform root, int k)
    {
        var shutter = propsRoot != null ? propsRoot.Find("Prop_Shutter_" + k) : null;
        if (shutter == null) return;
        var b = BoundsOf(shutter);
        var pos = shutter.position;
        const float lift = 0.42f;
        shutter.position = pos + Vector3.up * lift;
        float n = k == 0 ? 1f : -1f;   // 바깥을 향하는 방향 (z)
        float z = OutsideLayout.Shutters[k].z;
        float width = Mathf.Max(b.size.x, 1f) * 0.95f;
        var outward = new Vector3(0, 0, n);
        var dark = Part(PrimitiveType.Quad, root, new Vector3(b.center.x, lift / 2f, z + n * 0.012f), new Vector3(width, lift, 1f), glowMaterial, Color.black);
        dark.transform.rotation = Quaternion.LookRotation(-outward);
        float fx = b.center.x + Random.Range(-width / 4f, width / 4f);
        // 빛을 받지 않는 그림: 반들반들한 재질은 틈의 검은 판 위에 회색 네모로 비친다
        var faceMat = ArtGlow(Art("shutter_face", ref artShutter), ShutterFaceTint);
        var fq = Card(root, new Vector3(fx, lift * 0.5f, z + n * 0.02f), Quaternion.LookRotation(-outward), new Vector2(lift * 1.73f, lift), faceMat);
        // 손·팔뚝 그림: 위쪽(팔뚝)이 셔터 쪽, 손가락이 바깥쪽. 크기는 그림 비율(512x778)대로.
        // 손전등이 없어도 어둠 속에 허연 손이 어렴풋이 보이게 스스로 보이는 그림으로.
        var handMat = ArtGlow(Art("reach_hand", ref artHand), new Color(0.62f, 0.6f, 0.58f, 1f));
        var hq = Card(root, new Vector3(fx + 0.2f, 0.012f, z - n * 0.34f), Quaternion.LookRotation(Vector3.down, -outward), new Vector2(HandLen * 0.658f, HandLen), handMat);
        hq.SetActive(false);
        a.undo = () => { shutter.position = pos; };
        Target(kind, a, root, new Vector3(b.center.x, 0.9f, z + n * 0.3f), new Vector3(width + 0.4f, 1.9f, 0.9f), Lang.T("셔터"));
        fears.Add(new Fear
        {
            kind = kind, root = fq.transform, face = fq.GetComponent<Renderer>(), hand = hq.GetComponent<Renderer>(), mat = faceMat,
            shutter = shutter, shutterPos = shutter.position, home = new Vector3(fx, 0f, z), normal = outward, facePos = fq.transform.position,
        });
    }

    // out_eyes: 어둠 속 얼굴(눈만 빛을 받는다) + 먼 데서도 보이는 눈의 반짝임 둘
    void FearEyes(string kind, Anomaly a, Transform root, Vector3 at)
    {
        var holder = new GameObject("Eyes").transform;
        holder.SetParent(root, false);
        holder.position = at;
        var size = EyeCard;
        var q = Card(holder, at, Quaternion.identity, size, ArtGlow(Art("dark_eyes", ref artEyes), new Color(0.95f, 0.95f, 0.95f, 1f)));
        var glints = new Renderer[EyeAt.Length];
        for (int i = 0; i < EyeAt.Length; i++)
        {
            var g = Part(PrimitiveType.Sphere, holder, new Vector3((EyeAt[i].x - 0.5f) * size.x, (EyeAt[i].y - 0.5f) * size.y, -0.012f), Vector3.one * 0.008f, glowMaterial, new Color(0.9f, 0.95f, 1f) * 1.7f);
            glints[i] = g.GetComponent<Renderer>();
            glints[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        Target(kind, a, holder, at, new Vector3(0.8f, 0.7f, 0.8f), Lang.T("어둠 속"));
        var f = new Fear { kind = kind, root = holder, face = q.GetComponent<Renderer>(), glints = glints, home = at, wait = Time.time + Random.Range(2f, 4f) };
        FaceMe(f, OutsideLayout.Start, 1000f);
        fears.Add(f);
    }

    // out_lying_figure: 손님 모델을 반듯이 눕힌다 (발이 원점, 얼굴이 하늘)
    void FearLying(string kind, Anomaly a, Transform root, Vector3 p, float yaw)
    {
        var holder = new GameObject("Lying").transform;
        holder.SetParent(root, false);
        var fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
        var fig = Figure(holder, p, yaw, new Color(0.22f, 0.22f, 0.23f), 0);
        fig.SetPositionAndRotation(p + fwd * 0.85f + Vector3.up * 0.11f, Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(-90f, 0, 0));
        var tgt = Target(kind, a, root, p + new Vector3(0, 0.25f, 0), new Vector3(0.9f, 0.6f, 2.3f), Lang.T("사람"));
        tgt.transform.rotation = Quaternion.Euler(0, yaw, 0);
        var f = new Fear { kind = kind, root = fig, walk = fig.GetComponentInChildren<ProceduralWalk>(), home = p, yaw = yaw };
        if (f.walk != null) f.head = FindBone(fig, "Head");
        fears.Add(f);
    }

    // ------------------------------------------------------------ 움직이기 (UpdateOutside 에서)

    void UpdateFears()
    {
        if (fears.Count == 0 || !patrolInput) return;
        var cam = Camera.main;
        if (cam == null) return;
        var me = cam.transform.position;
        for (int i = fears.Count - 1; i >= 0; i--)
        {
            var f = fears[i];
            if (f.root == null) { fears.RemoveAt(i); continue; }   // 신고해서 사라졌다
            switch (f.kind)
            {
                case "out_figure": UpdateRunner(f, me); break;
                case "out_window_face": UpdateWindow(f, me, cam); break;
                case "out_shutter_open": UpdateShutter(f, me, cam); break;
                case "out_eyes": UpdateEyes(f, me, cam); break;
                case "out_lying_figure": UpdateLying(f, me); break;
            }
        }
    }

    static bool InView(Camera cam, Vector3 p, float mx, float my)
    {
        var v = cam.WorldToViewportPoint(p);
        return v.z > 0.3f && v.x > mx && v.x < 1f - mx && v.y > my && v.y < 1f - my;
    }

    // 손님 모델을 한 프레임 움직인다 (걸음·숨·눈 깜빡임·고개). 꺼 둔 걸음을 여기서 직접 돌린다.
    void Drive(Fear f, float speed, Vector3 look, float dtScale = 1f, float tilt = 0f)
    {
        if (f.walk == null) return;
        f.walk.speed = speed;
        f.walk.lookAt = look;
        f.walk.Step(Time.deltaTime * dtScale, Time.time);
        if (f.head != null && tilt != 0f) f.head.localRotation *= Quaternion.Euler(0, 0, tilt);
    }

    static void FaceMe(Fear f, Vector3 me, float degPerSec)
    {
        var d = me - f.root.position;
        d.y = 0;
        if (d.sqrMagnitude < 1e-4f) return;
        var want = f.kind == "out_eyes" ? Quaternion.LookRotation(-d) : Quaternion.LookRotation(d);
        f.root.rotation = Quaternion.RotateTowards(f.root.rotation, want, degPerSec * Time.deltaTime);
    }

    // ---- 달려오는 사람

    bool RunnerPathClear(Vector3 from, Vector3 to)
    {
        from.y = 0; to.y = 0;
        float len = Vector3.Distance(from, to);
        for (float s = 0.5f; s < len - 0.4f; s += 0.5f)
            if (!OutsideLayout.Walkable(Vector3.Lerp(from, to, s / len))) return false;
        var a = from + Vector3.up * 0.9f;
        foreach (var h in Physics.RaycastAll(a, (to - from).normalized, Mathf.Max(0f, len - 0.4f), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (h.collider != walker) return false;
        return true;
    }

    static float GroundAt(Vector3 p) { return p.z > OutsideLayout.SidewalkFar && p.z < OutsideLayout.RoadFar ? OutsideLayout.RoadY : 0f; }

    bool RunnerStep(Fear f, Vector3 dir, float step)
    {
        var p = f.root.position + dir * step;
        if (!OutsideLayout.Walkable(p)) return false;
        p.y = Mathf.MoveTowards(f.root.position.y, GroundAt(p), 1.5f * Time.deltaTime);
        f.root.position = p;
        return true;
    }

    void UpdateRunner(Fear f, Vector3 me)
    {
        var to = me - f.root.position; to.y = 0;
        float d = to.magnitude;
        var dir = d > 0.01f ? to / d : f.root.forward;
        float dt = Time.deltaTime;
        var chest = f.root.position + Vector3.up * 1.3f;
        bool fast = Day >= RunRules.RunnerFromDay;
        switch (f.stage)
        {
            case 0:   // 숨도 안 쉬고 서 있다. 내가 보면 알아챈다.
                if (d <= RunRules.RunnerSeeDist && ScareSeen(chest)) { f.stage = 1; f.t = 0f; }
                return;
            case 1:   // 고개를 돌려 나를 본다 (몸은 그대로)
                f.t += dt;
                Drive(f, 0f, me, 1.6f);
                if (f.t < 0.8f) return;
                if (fast && RunnerPathClear(f.root.position, me)) { f.stage = 2; f.speed = 0f; }
                else f.stage = fast ? 4 : 5;
                f.t = 0f;
                return;
            case 2:   // 달려온다
                if (d <= RunRules.RunnerHaltDist)
                {
                    f.stage = 3; f.t = 0f;
                    var s = ScareSound(chest + Vector3.up * 0.3f, BreathClip(), 0.85f, 1f, 14f);
                    s.pitch = 0.85f;
                    s.transform.SetParent(f.root, true);
                    return;
                }
                if (d > RunRules.RunnerSeeDist + 8f || !RunnerPathClear(f.root.position, me)) { f.stage = 4; return; }
                f.speed = Mathf.MoveTowards(f.speed, RunRules.RunnerSpeed, dt * 6f);
                if (!RunnerStep(f, dir, f.speed * dt)) { f.stage = 4; return; }
                FaceMe(f, me, 720f);
                Drive(f, f.speed, me);
                return;
            case 3:   // 몇 m 앞에서 멈칫: 고개를 꺾고 숨을 몰아쉰다
                f.t += dt;
                f.speed = Mathf.MoveTowards(f.speed, 0f, dt * 14f);
                if (f.speed > 0.05f) RunnerStep(f, dir, f.speed * dt);
                FaceMe(f, me, 360f);
                Drive(f, f.speed, me, 1f, Mathf.SmoothStep(0f, 32f, f.t / 0.6f));
                if (d > RunRules.RunnerHaltDist + 1.6f) { f.stage = 2; return; }   // 물러서면 다시 달려온다
                if (f.t >= RunRules.RunnerHaltSec)
                {
                    f.stage = 6; f.t = 0f;
                    if (lungeShriek == null) lungeShriek = LungeShriekClip();
                    ScareSound(chest + Vector3.up * 0.3f, lungeShriek, 1f, 2f, 30f);
                }
                return;
            case 6:   // 덮친다
                f.t += dt;
                if (d > 0.6f) RunnerStep(f, dir, Mathf.Min(d - 0.55f, 9f * dt));
                FaceMe(f, me, 1440f);
                Drive(f, 5f, me, 1f, 32f);
                if (d <= 0.65f || f.t > 0.4f) CatchOutside(f);
                return;
            case 4:   // 길이 막혔거나 멀다: 서서 노려본다
                FaceMe(f, me, 120f);
                Drive(f, 0f, me);
                if (d <= RunRules.RunnerSeeDist && RunnerPathClear(f.root.position, me) && ScareSeen(chest)) { f.stage = 2; f.speed = 0f; }
                return;
            case 5:   // (RunnerFromDay 전) 고개로 따라 보다가, 가까이 오면 몇 걸음 다가오고 선다
                if (f.hops == 0 && d < 9f && ScareSeen(chest)) { f.hops = 1; f.t = 0f; }
                if (f.hops == 1)
                {
                    f.t += dt;
                    f.speed = f.t < 1.8f && d > 2.6f ? Mathf.MoveTowards(f.speed, 0.85f, dt * 2f) : Mathf.MoveTowards(f.speed, 0f, dt * 2.5f);
                    if (f.speed > 0.02f) { RunnerStep(f, dir, f.speed * dt); FaceMe(f, me, 200f); }
                    if (f.t > 2.6f) f.hops = 2;
                }
                Drive(f, f.speed, me);
                return;
        }
    }

    // 덮쳤다: 그 모습은 잡히는 장면(정면에서 얼굴을 들이댄다, StoreWorld.Catch.cs)이 가져가고, 이상현상은 치운다
    void CatchOutside(Fear f)
    {
        outsideCaught = f.kind;
        if (catchHit == null) catchHit = CatchHitClip();
        audioSource.PlayOneShot(catchHit, 1f);
        f.stage = 7;   // 발소리를 더 내지 않게 (FootDown 은 2·5·6 단계에서만)
        var fig = f.root;
        if (fig != null) fig.SetParent(null, true);   // 이상현상을 치워도 남게
        Deactivate(f.kind);
        where.Remove(f.kind);
        fears.Remove(f);
        BeginCatchScene(fig, false);
    }

    // ---- 창문의 얼굴

    void UpdateWindow(Fear f, Vector3 me, Camera cam)
    {
        var to = me - f.home;
        float front = Vector3.Dot(new Vector3(to.x, 0, to.z), f.normal);
        float d = new Vector2(to.x, to.z).magnitude;
        float dt = Time.deltaTime;
        switch (f.stage)
        {
            case 0:   // 방 안쪽 깊이 서 있다. 가까이 와서 창을 보면
                f.t = front > 2f && d <= 11f && InView(cam, f.home, 0.12f, 0.08f) ? f.t + dt : 0f;
                if (f.t > 0.4f)
                {
                    f.stage = 1; f.t = 0f;
                    if (glassSlam == null) glassSlam = GlassSlamClip();
                    ScareSound(f.home, glassSlam, 1f, 3f, 45f);
                }
                return;
            case 1:   // 유리로 달려든다
            {
                f.t += dt;
                float k = Mathf.Clamp01(f.t / 0.15f);
                WindowPress(f, Mathf.Lerp(WindowLunge, WindowNear, k * k), Mathf.Lerp(0.05f, WindowNearGlow, k));
                if (k >= 1f) { f.stage = 2; f.t = 0f; f.wait = Time.time + Random.Range(2.2f, 3.4f); f.idle = 0f; }
                return;
            }
            case 2:   // 붙어 있다: 숨에 유리가 조금씩 밀린다. 가끔 손바닥으로 친다.
            {
                f.t += dt;
                float s = WindowNear + 0.02f * Mathf.Sin(f.t * 2.3f);
                if (Time.time >= f.wait && d < 16f)
                {
                    f.wait = Time.time + Random.Range(2.6f, 4.6f);
                    var slap = ScareSound(f.home, glassSlam != null ? glassSlam : (glassSlam = GlassSlamClip()), 0.6f, 3f, 35f);
                    slap.pitch = Random.Range(1.15f, 1.3f);
                    f.idle = 0.07f;
                }
                if (f.idle > 0f) { f.idle -= dt; s -= 0.05f; }
                WindowPress(f, s, WindowNearGlow);
                f.speed = d > 20f ? f.speed + dt : 0f;   // 멀리 간 시간
                if (f.speed > 4f) { f.stage = 3; f.t = 0f; }
                return;
            }
            case 3:   // 다시 물러난다: 어둠 속으로 작아지며 사라지고, 다시 방 안쪽에 선다
            {
                f.t += dt;
                float k = Mathf.Clamp01(f.t / 1.4f);
                WindowPress(f, Mathf.Lerp(WindowNear, WindowLunge, Mathf.SmoothStep(0f, 1f, k)), Mathf.Lerp(WindowNearGlow, 0f, k));
                if (k >= 1f) { WindowLurk(f); f.stage = 0; f.t = 0f; f.speed = 0f; }
                return;
            }
        }
    }

    // ---- 셔터 밑

    void UpdateShutter(Fear f, Vector3 me, Camera cam)
    {
        var to = me - f.home; to.y = 0;
        float front = Vector3.Dot(to, f.normal);
        float d = to.magnitude;
        float dt = Time.deltaTime;
        // 손 그림 가운데: 안쪽이면 셔터 밑 어둠에 다 숨고, 바깥이면 팔뚝 끝이 아직 틈 안에 있다
        var inside = f.home - f.normal * (HandLen / 2f + 0.13f) + new Vector3(0.2f, 0.012f, 0f);
        var outside = f.home + f.normal * (HandLen / 2f - 0.04f) + new Vector3(0.2f, 0.012f, 0f);
        switch (f.stage)
        {
            case 0:   // 거꾸로 누운 얼굴이 셔터 밑으로 내다본다
                if (front > 1f && d <= 7.5f && InView(cam, f.home + Vector3.up * 0.2f, 0.1f, 0.05f))
                {
                    f.stage = 1; f.t = 0f;
                    if (shutterRattle == null) shutterRattle = ShutterRattleClip();
                    ScareSound(f.home + Vector3.up * 1.2f, shutterRattle, 1f, 3f, 40f);
                }
                return;
            case 1:   // 얼굴이 어둠으로 물러나고 셔터가 덜컹거린다
            {
                f.t += dt;
                float k = Mathf.Clamp01(f.t / 0.22f);
                f.root.position = f.facePos - f.normal * (0.5f * k);
                f.mat.color = Color.Lerp(ShutterFaceTint, Color.black, k);
                if (k >= 1f && f.face.enabled) f.face.enabled = false;
                float shake = Mathf.Clamp01(1f - f.t / 1.0f);
                f.shutter.position = f.shutterPos + new Vector3(Random.Range(-0.012f, 0.012f), Random.Range(-0.025f, 0.025f), Random.Range(-0.008f, 0.008f)) * shake;
                if (f.t >= 1.0f)
                {
                    f.shutter.position = f.shutterPos;
                    f.stage = 2; f.t = 0f;
                    f.hand.gameObject.SetActive(true);
                    f.hand.transform.position = inside;
                    if (nailScrape == null) nailScrape = NailScrapeClip();
                    ScareSound(f.home + f.normal * 0.2f, nailScrape, 0.85f, 1.5f, 18f);
                }
                return;
            }
            case 2:   // 손이 바닥을 긁으며 뻗어 나온다
            {
                f.t += dt;
                float k = Mathf.Clamp01(f.t / 0.6f);
                f.hand.transform.position = Vector3.Lerp(inside, outside, 1f - (1f - k) * (1f - k));
                if (k >= 1f) { f.stage = 3; f.t = 0f; f.wait = Time.time + Random.Range(0.8f, 1.6f); }
                return;
            }
            case 3:   // 손가락을 꿈틀거리며 바닥을 짚고 있다. 더 다가오면(또는 오래 두면) 홱 들어간다.
            {
                f.t += dt;
                float jerk = 0f;
                if (Time.time >= f.wait)
                {
                    f.wait = Time.time + Random.Range(1.0f, 2.2f);
                    f.idle = 0.18f;
                    ScareSound(outside, nailScrape, 0.35f, 1.2f, 12f).pitch = Random.Range(1.1f, 1.4f);
                }
                if (f.idle > 0f) { f.idle -= dt; jerk = Mathf.Sin((0.18f - f.idle) / 0.18f * Mathf.PI) * 0.045f; }
                f.hand.transform.position = outside + f.normal * jerk;
                var handTo = me - outside; handTo.y = 0;
                if (handTo.magnitude <= 2.0f || f.t > 9f)
                {
                    f.stage = 4; f.t = 0f;
                    ScareSound(f.home + Vector3.up * 0.6f, shutterRattle, 0.75f, 3f, 35f).pitch = 1.2f;
                }
                return;
            }
            case 4:   // 홱 들어간다 (셔터가 한 번 덜컥)
            {
                f.t += dt;
                float k = Mathf.Clamp01(f.t / 0.12f);
                f.hand.transform.position = Vector3.Lerp(outside, inside, k);
                f.shutter.position = f.shutterPos + Vector3.down * (0.03f * Mathf.Sin(Mathf.Clamp01(f.t / 0.25f) * Mathf.PI));
                if (f.t >= 0.25f)
                {
                    f.shutter.position = f.shutterPos;
                    f.hand.gameObject.SetActive(false);
                    f.stage = 5; f.t = 0f;
                }
                return;
            }
            case 5:   // 멀어지면 얼굴이 다시 내다본다
                f.t = d > 9f ? f.t + dt : 0f;
                if (f.t > 2f)
                {
                    f.root.position = f.facePos;
                    f.face.enabled = true;
                    f.mat.color = ShutterFaceTint;
                    f.stage = 0; f.t = 0f;
                }
                return;
        }
    }

    // ---- 어둠 속 눈

    void UpdateEyes(Fear f, Vector3 me, Camera cam)
    {
        FaceMe(f, me, 1000f);
        var to = me - f.root.position; to.y = 0;
        float d = to.magnitude;
        float dt = Time.deltaTime;
        switch (f.stage)
        {
            case 0:   // 본다 (가끔 깜빡인다). 손전등으로 똑바로 비추면 감는다.
            {
                bool shut = Time.time >= f.wait && Time.time < f.wait + 0.14f;
                if (Time.time >= f.wait + 0.14f) f.wait = Time.time + Random.Range(2f, 5f);
                Show(f, !shut);
                bool lit = FlashlightLit && d <= 9f && InView(cam, f.root.position, 0.32f, 0.25f);
                f.t = f.hops < 2 && lit ? f.t + dt : Mathf.Max(0f, f.t - dt);
                if (f.t > 0.45f) { f.stage = 1; f.t = 0f; Show(f, false); }
                return;
            }
            case 1:   // 감았다: 더 가까운 곳에서 다시 뜬다 (처음엔 바닥 가까이, 다음엔 눈높이)
            {
                f.t += dt;
                if (f.t < 0.9f) return;
                var from = f.root.position;
                var away = (from - me); away.y = 0;
                float nd = Mathf.Max(2.1f, away.magnitude * 0.5f);
                bool moved = false;
                foreach (float turn in new[] { 0f, 25f, -25f, 50f, -50f })
                {
                    var p = new Vector3(me.x, 0f, me.z) + Quaternion.Euler(0, turn, 0) * away.normalized * nd;
                    if (!OutsideLayout.Walkable(p)) continue;
                    var src = new Vector3(from.x, 0.8f, from.z);
                    var dst = new Vector3(p.x, 0.8f, p.z);
                    if (Physics.Linecast(src, dst, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    p.y = GroundAt(p) + (f.hops == 0 ? Random.Range(0.28f, 0.42f) : 1.52f);
                    f.root.position = p;
                    moved = true;
                    break;
                }
                f.hops++;
                if (moved && f.hops == 2)
                {
                    var s = ScareSound(f.root.position, BreathClip(), 0.5f, 0.8f, 8f);
                    s.pitch = 0.9f;
                }
                FaceMe(f, me, 100000f);
                Show(f, true);
                f.stage = 0; f.t = 0f;
                f.wait = Time.time + Random.Range(2.5f, 4.5f);
                return;
            }
        }
    }

    static void Show(Fear f, bool open)
    {
        if (f.face != null && f.face.enabled != open) f.face.enabled = open;
        if (f.glints != null) foreach (var g in f.glints) if (g != null) g.enabled = open;
    }

    // ---- 누워 있는 사람

    void UpdateLying(Fear f, Vector3 me)
    {
        var to = me - f.home; to.y = 0;
        float d = to.magnitude;
        float dt = Time.deltaTime;
        var headAt = f.head != null ? f.head.position : f.home;
        switch (f.stage)
        {
            case 0:   // 가만히 누워 있다 (숨도 안 쉰다)
                if (d <= 4.2f && ScareSeen(f.home + Vector3.up * 0.3f))
                {
                    f.stage = 1; f.t = 0f;
                    if (boneCrack == null) boneCrack = BoneCrackClip();
                    ScareSound(headAt, boneCrack, 0.9f, 1.2f, 16f);
                }
                return;
            case 1:   // 고개를 홱
                f.t += dt;
                Drive(f, 0f, me, 6f);
                if (f.t > 0.2f) { f.stage = 2; f.t = 0f; }
                return;
            case 2:   // 따라 본다. 6일차부터는 바로 곁에 서면 상체가 들린다.
                Drive(f, 0f, me);
                if (!f.rose && Day >= 6 && d <= 1.9f)
                {
                    f.rose = true;
                    f.stage = 3; f.t = 0f;
                    var s = ScareSound(headAt, BreathClip(), 0.9f, 1f, 12f);
                    s.pitch = 1.35f;
                }
                return;
            case 3:   // 뻣뻣하게 벌떡 (발을 축으로) 들렸다가 도로 눕는다
            {
                f.t += dt;
                float up = f.t < 0.22f ? Mathf.SmoothStep(0f, 1f, f.t / 0.22f) : f.t < 1.1f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (f.t - 1.1f) / 0.4f);
                f.root.rotation = Quaternion.Euler(0, f.yaw, 0) * Quaternion.Euler(-90f + 34f * up, 0, 0);
                Drive(f, 0f, me);
                if (f.t >= 1.5f) { f.root.rotation = Quaternion.Euler(0, f.yaw, 0) * Quaternion.Euler(-90f, 0, 0); f.stage = 2; }
                return;
            }
        }
    }

    // ------------------------------------------------------------ 합성음

    // 유리창을 몸으로 쾅: 낮은 쿵 + 유리가 떨며 우는 소리
    static AudioClip GlassSlamClip()
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 1.1f)];
        var rng = new System.Random(61);
        float lp = 0f;
        float[] f = { 870f, 1630f, 2480f, 3390f };
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float thump = Mathf.Sin(2 * Mathf.PI * (70f + 40f * Mathf.Exp(-t * 30f)) * t) * Mathf.Exp(-t * 9f);
            float ring = 0f;
            for (int j = 0; j < f.Length; j++) ring += Mathf.Sin(2 * Mathf.PI * f[j] * t + j) * Mathf.Exp(-t * (5f + j * 3f)) / (j + 1.5f);
            ring *= 0.75f + 0.25f * Mathf.Sin(2 * Mathf.PI * 31f * t);   // 창틀에서 떨리는 소리
            lp = lp * 0.7f + ((float)rng.NextDouble() * 2f - 1f) * 0.3f;
            d[i] = thump * 1.2f + ring * 0.8f + lp * Mathf.Exp(-t * 45f) * 1.4f;
        }
        return MakeClip("glass_slam", d);
    }

    // 철 셔터가 덜컹덜컹 흔들리는 소리 (골판 철판이 여러 번 부딪는다)
    static AudioClip ShutterRattleClip()
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 1.4f)];
        var rng = new System.Random(23);
        float at = 0f;
        float[] f = { 410f, 760f, 1240f, 1980f };
        while (at < 1.05f)
        {
            int st = (int)(at * rate);
            float a = Mathf.Lerp(1f, 0.45f, at / 1.05f) * (0.7f + 0.3f * (float)rng.NextDouble());
            float shift = 0.9f + 0.2f * (float)rng.NextDouble();
            for (int i = 0; st + i < d.Length && i < rate * 0.3f; i++)
            {
                float t = i / (float)rate, s = 0f;
                for (int j = 0; j < f.Length; j++) s += Mathf.Sin(2 * Mathf.PI * f[j] * shift * t) * Mathf.Exp(-t * (18f + j * 9f)) / (j + 1f);
                s += Mathf.Sin(2 * Mathf.PI * 95f * t) * Mathf.Exp(-t * 14f) * 0.8f;
                s += ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 120f) * 0.7f;
                d[st + i] += s * a;
            }
            at += Random.Range(0.035f, 0.09f);
        }
        return MakeClip("shutter_rattle", d);
    }

    // 손톱으로 바닥을 긁는 소리
    static AudioClip NailScrapeClip()
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.65f)];
        var rng = new System.Random(37);
        float prev = 0f, hp = 0f, grain = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float w = (float)rng.NextDouble() * 2f - 1f;
            hp = 0.82f * (hp + w - prev); prev = w;
            if (rng.NextDouble() < 0.004) grain = 1f;
            grain *= 0.996f;
            float env = Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((0.65f - t) / 0.2f);
            float squeal = Mathf.Sin(2 * Mathf.PI * (3100f + 400f * Mathf.Sin(t * 9f)) * t) * 0.18f;
            d[i] = (hp * (0.35f + grain) + squeal) * env;
        }
        return MakeClip("nail_scrape", d);
    }

    // 목이 꺾이는 소리 (뚝, 뚜둑)
    static AudioClip BoneCrackClip()
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.4f)];
        var rng = new System.Random(19);
        float[] at = { 0f, 0.055f, 0.085f, 0.16f };
        for (int k = 0; k < at.Length; k++)
        {
            int st = (int)(at[k] * rate);
            float a = k == 0 ? 1f : 0.6f;
            for (int i = 0; st + i < d.Length && i < rate * 0.06f; i++)
            {
                float t = i / (float)rate;
                d[st + i] += (((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 600f) + Mathf.Sin(2 * Mathf.PI * 1650f * t) * Mathf.Exp(-t * 140f) * 0.6f
                             + Mathf.Sin(2 * Mathf.PI * 240f * t) * Mathf.Exp(-t * 60f) * 0.5f) * a;
            }
        }
        return MakeClip("bone_crack", d);
    }

    // 덮칠 때의 비명 (거칠게 찢어지며 내려간다)
    static AudioClip LungeShriekClip()
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.75f)];
        var rng = new System.Random(8);
        float ph = 0f, n = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float f0 = Mathf.Lerp(640f, 300f, t / 0.75f) * (1f + 0.04f * Mathf.Sin(t * 70f));
            ph += f0 / rate;
            float saw = 2f * (ph - Mathf.Floor(ph)) - 1f;
            n = n * 0.5f + ((float)rng.NextDouble() * 2f - 1f) * 0.5f;
            float env = Mathf.Clamp01(t / 0.02f) * Mathf.Clamp01((0.75f - t) / 0.25f);
            float s = saw * 0.8f + n * 0.7f + Mathf.Sin(2 * Mathf.PI * f0 * 2.03f * t) * 0.4f;
            d[i] = (float)System.Math.Tanh(s * 2.6f) * env;
        }
        return MakeClip("lunge_shriek", d);
    }
}
