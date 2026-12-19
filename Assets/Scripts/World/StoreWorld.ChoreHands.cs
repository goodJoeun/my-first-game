using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 잡무를 하는 내 몸 (12-12 사용자: "매장 내 잡무 할 때 아무 상호작용 없이 일이 끝난다. 일에 어울리는 내 모션이 들어가게").
// 예전에는 F 를 누르면 화면이 멈춘 채 진행 막대만 찼다. 이제:
//  - 그 자리로 한두 걸음 다가가 그쪽으로 고개를 돌린다. 낮은 곳(쓰레기통·택배·바닥의 생수)은 쪼그려 앉는다.
//  - 내 팔과 손이 화면에 나와 일에 맞게 움직인다: 닦기(문지르기), 채우기(물건을 들어 넣기), 빼기, 봉투 묶기, 들어 올리기,
//    기록하기(왼손에 클립보드, 오른손으로 적기), 대걸레(자루를 두 손으로), 물받이(두 손으로 빼기), 포스기(자판 두드리기).
// 팔은 CCTV 속 나(clerk)와 같은 모델을 하나 더 세워 팔·손 삼각형만 남긴 것이다 (ArmsOnly). 손님 손과 같은 팔 IK(ProceduralWalk)로 움직인다.
// 메인 카메라에만 보이고 CCTV 에는 안 비친다(HiddenFromCctvLayer). 일이 끝나면 손을 내리고 감춘다.
public partial class StoreWorld
{
    Transform fpRoot;
    ProceduralWalk fpWalk;
    FirstPersonHands fpFine;             // 눈앞에 보이는 손과 소매 (FirstPersonHands.cs). 자료가 없으면 null 이고 손님 모델의 손이 그대로 보인다
    Coroutine fpRun;
    float fpCrouch;                      // 지금 쪼그린 깊이 (m)
    Transform fpClip, fpItem;            // 왼손의 클립보드, 오른손에 든 물건
    float fpItemR = 0.05f;               // 그 물건의 반지름 (선반 속으로 들어가지 않게)
    Vector3 mopGripTop, mopGripLow;      // 대걸레 자루를 쥘 두 곳 (MopSweep 이 매 프레임 적는다)
    bool mopGripOn;

    enum ChoreMove { Wipe, Place, Pull, Tie, Lift, Write, Mop, Tray, Scan }

    static ChoreMove MoveFor(string key)
    {
        switch (key)
        {
            case "clean.mop": return ChoreMove.Mop;
            case "clean.tray": return ChoreMove.Tray;
            case "waste.register": return ChoreMove.Scan;
            case "waste.pull": return ChoreMove.Pull;
            case "trash.bag": case "trash.soup": case "trash.recycle": return ChoreMove.Tie;
            case "restock.face": case "restock.ice": case "restock.cig": case "restock.news":
            case "walkin.beer": case "walkin.milk": return ChoreMove.Place;
            case "parcel.stack": case "backroom.cups": case "backroom.water": return ChoreMove.Lift;
            case "parcel.check": case "walkin.temp": case "backroom.count": return ChoreMove.Write;
        }
        return ChoreMove.Wipe;
    }

    // 그 일을 할 수 있는 쪽: 물건의 앞면이 보는 방향과, 거기서 벌어져도 되는 각. 뒤나 옆에서 하면 팔이 물건을 꿰뚫고 앞으로 나온다
    // (온수기 뒤에서 전자레인지를 닦거나, 손님 쪽에서 포스기를 두드리거나, 12-13). false 면 어느 쪽에서나 된다.
    static bool ChoreSide(string key, out Vector3 front, out float half)
    {
        front = Vector3.forward;
        half = 180f;
        switch (key)
        {
            case "waste.pull": front = Vector3.right; half = 68f; return true;                              // 왼쪽 벽 도시락 냉장고
            case "waste.register": front = Vector3.back; half = 85f; return true;                           // 계산대 안쪽
            case "clean.micro": case "clean.tray": front = Vector3.forward; half = 68f; return true;        // 온수기 앞
            case "trash.soup": front = Vector3.left; half = 88f; return true;                               // 앞은 일반 쓰레기통이 막는다
            case "trash.bag": front = new Vector3(-0.7f, 0f, 0.7f); half = 100f; return true;
            case "trash.recycle": case "parcel.stack": front = Vector3.right; half = 95f; return true;      // 왼쪽 벽 앞
            case "restock.face": case "restock.news": front = Vector3.back; half = 72f; return true;
            case "restock.cig": front = Vector3.forward; half = 68f; return true;                           // 뒷벽 담배 진열장
            case "walkin.beer": case "walkin.milk": case "backroom.count": front = Vector3.right; half = 78f; return true;
            case "walkin.temp": front = Vector3.left; half = 75f; return true;
            case "backroom.cups": front = Vector3.left; return true;                                        // 구석은 좁다: 벽을 따라 선다 (어느 쪽에서나 된다)
        }
        return false;
    }

    // 그 쪽에 서 있나 (UpdateChoreAim)
    static bool OnChoreSide(string key, Vector3 at, Vector3 eye)
    {
        Vector3 front;
        float half;
        if (!ChoreSide(key, out front, out half)) return true;
        var d = eye - at;
        d.y = 0f;
        return d.sqrMagnitude < 0.04f || Vector3.Angle(d, front) < half;
    }

    // 눈과 손 사이에 물건이 있으면 그 겉에서 멈춘다: 손과 든 물건이 벽·선반·상자 속으로 들어가지 않는다 (r: 손이나 든 물건의 반지름)
    Vector3 Surface(Vector3 eye, Vector3 p, float r)
    {
        var d = p - eye;
        float len = d.magnitude;
        if (len < 0.05f) return p;
        d /= len;
        int n = Physics.SphereCastNonAlloc(eye, r, d, surfaceHits, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float near = len;
        for (int i = 0; i < n; i++)
        {
            var h = surfaceHits[i];
            if (h.collider == walker || h.distance <= 0f || h.distance >= near) continue;
            if (surfaceOpen != null && h.collider.name.StartsWith(surfaceOpen)) continue;
            near = h.distance;
        }
        return near < len ? eye + d * Mathf.Max(0.12f, near - 0.005f) : p;
    }

    readonly RaycastHit[] surfaceHits = new RaycastHit[24];
    string surfaceOpen;   // 지금 열려 있어 손이 들어가는 것 (전자레인지 문, 냉동고 뚜껑)의 이름

    // 빼낸 물받이의 앞 테두리 가운데 (손잡이)
    Vector3 TrayLip()
    {
        var r = trayBox.GetComponent<Renderer>();
        if (r == null) return trayBox.position;
        var b = r.bounds;
        return new Vector3(b.center.x, b.max.y, b.center.z) + trayBox.forward * (b.extents.z - 0.01f);
    }

    // 채울 때 손에 드는 물건 (Resources/Goods)
    static readonly string[] WasteGoods = { "lb_bul", "tr_kim", "lb_bul", "tr_jeo" };   // 폐기로 빼는 것 (ChoreDone 의 바구니에 담기는 것과 같다)

    static string PlaceGoods(string key)
    {
        switch (key)
        {
            case "restock.face": return "sn_shr";
            case "restock.ice": return "ic_bar";
            case "walkin.beer": return "cn_be1";
            case "walkin.milk": return "ct_mil";
        }
        return null;
    }

    // ChoreToolWork 에서
    void FpChore(string key, float sec)
    {
        if (walker == null || !walker.enabled) return;
        if (fpRun != null) StopCoroutine(fpRun);
        fpRun = StartCoroutine(FpChoreRun(key, Mathf.Max(0.5f, sec)));
    }

    // ChoreToolsEnd 에서 (순찰이 끝날 때): 곧바로 일어서고 손을 감춘다
    void FpEnd()
    {
        if (fpRun != null) StopCoroutine(fpRun);
        fpRun = null;
        SetCrouch(0f);
        FpClear();
        if (fpRoot != null) fpRoot.gameObject.SetActive(false);
        mopGripOn = false;
    }

    void FpClear()
    {
        if (fpFine != null) { fpFine.Gesture(true, FirstPersonHands.Sign.None); fpFine.Gesture(false, FirstPersonHands.Sign.None); }
        if (fpWalk != null)
        {
            fpWalk.crossOut = 1f;
            fpWalk.elbowDrop = 1f;
            fpWalk.elbowOut = 0.45f;
            fpWalk.Release(true); fpWalk.Release(false);
            fpWalk.SetPose(true, ProceduralWalk.Pose.Free); fpWalk.SetPose(false, ProceduralWalk.Pose.Free);
        }
        DropLift();
        if (fpClip != null) Destroy(fpClip.gameObject);
        if (fpItem != null) Destroy(fpItem.gameObject);
        fpClip = fpItem = null;
    }

    // 팔만 남긴 내 모델 (처음 한 번)
    bool EnsureFpArms()
    {
        if (fpRoot != null) return fpWalk != null;
        fpRoot = new GameObject("Clerk_FirstPerson").transform;
        fpRoot.SetParent(transform, false);
        var tpl = CharacterPrefab("clerk") ?? (customerMaterial != null ? CharacterModels.Template("clerk", customerMaterial) : null);
        if (tpl != null)
        {
            var model = SpawnModel(tpl, fpRoot);
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>()) ArmsOnly(smr);
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                r.gameObject.layer = HiddenFromCctvLayer;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer) ((SkinnedMeshRenderer)r).updateWhenOffscreen = true;   // 몸통이 없어 경계 상자가 화면 밖으로 잡힌다
            }
            fpWalk = model.GetComponentInChildren<ProceduralWalk>();
            // 손님 모델의 손은 눈앞에서 인형 같다: 뼈만 쓰고 모습은 따로 만든 손으로 바꾼다 (12-13)
            fpFine = FirstPersonHands.Attach(fpWalk, fpRoot, HiddenFromCctvLayer);
            if (fpFine != null)
            {
                fpFine.carried = FpCarried;
                foreach (var r in model.GetComponentsInChildren<Renderer>()) r.enabled = false;
            }
        }
        fpRoot.gameObject.SetActive(false);
        return fpWalk != null;
    }

    // 팔(위팔 아래쪽부터)·손·손가락에 붙은 삼각형만 남긴다. 어깨·몸통·머리는 지운다 (눈 바로 앞에 머리 속이 보이지 않게).
    static void ArmsOnly(SkinnedMeshRenderer smr)
    {
        var src = smr.sharedMesh;
        if (src == null || smr.bones == null) return;
        var bones = smr.bones;
        var weights = src.boneWeights;
        var verts = src.vertices;
        if (weights == null || weights.Length != verts.Length) return;
        var arm = new bool[bones.Length];
        var shoulderY = new float[bones.Length];
        var bind = src.bindposes;
        for (int b = 0; b < bones.Length; b++)
        {
            string n = bones[b] != null ? bones[b].name : "";
            arm[b] = n.StartsWith("UpperArm") || n.StartsWith("LowerArm") || n.StartsWith("Hand") || n.StartsWith("Fingers") || n.StartsWith("Tips");
            shoulderY[b] = n.StartsWith("UpperArm") && b < bind.Length ? bind[b].inverse.GetColumn(3).y : float.MaxValue;
        }
        var keepV = new bool[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            var w = weights[i];
            int b = w.boneIndex0;
            keepV[i] = b < arm.Length && arm[b] && verts[i].y < shoulderY[b] - 0.07f;   // 위팔은 어깨에서 7cm 아래부터
        }
        var mesh = Object.Instantiate(src);
        mesh.name = src.name + "_Arms";
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            var tri = mesh.GetTriangles(s);
            var keep = new List<int>(tri.Length / 4);
            for (int i = 0; i + 2 < tri.Length; i += 3)
                if (keepV[tri[i]] && keepV[tri[i + 1]] && keepV[tri[i + 2]]) { keep.Add(tri[i]); keep.Add(tri[i + 1]); keep.Add(tri[i + 2]); }
            mesh.SetTriangles(keep, s);
        }
        smr.sharedMesh = mesh;
    }

    // 쪼그리기: 걷기 충돌체를 줄이고 그만큼 눈높이를 내린다 (발은 바닥에)
    void SetCrouch(float c)
    {
        if (walker == null) return;
        c = Mathf.Clamp(c, 0f, 0.85f);
        float d = c - fpCrouch;
        if (Mathf.Abs(d) < 1e-4f) return;
        if (d < 0f && walker.enabled) MoveWalker(Vector3.up * -d);   // 일어설 때는 먼저 올라간 뒤 충돌체를 늘린다
        walker.height = 1.7f - c;
        fpCrouch = c;
        WalkerUpright();
        if (d > 0f && walker.enabled) MoveWalker(Vector3.down * d);
    }

    IEnumerator FpChoreRun(string key, float sec)
    {
        var cam = Camera.main;
        if (cam == null) yield break;
        var ct = cam.transform;
        var move = MoveFor(key);
        var spot = key == "restock.ice" ? LidOpening(ct.position) : key == "backroom.water" ? NearPack() : ChoreSpotAt(key);   // 냉동고는 열린 뚜껑 쪽으로
        bool arms = EnsureFpArms();
        if (arms) { FpClear(); fpRoot.gameObject.SetActive(true); }
        var w = fpWalk;
        var flat = spot - ct.position; flat.y = 0f;
        var fwd0 = Vector3.ProjectOnPlane(ct.forward, Vector3.up).normalized;   // 대걸레는 보던 쪽 바닥을 닦는다 (MopSweep 과 같은 방향)
        var dir = flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.ProjectOnPlane(ct.forward, Vector3.up).normalized;
        // 낮은 곳은 쪼그린다 (택배·바닥의 생수는 깊게)
        float crouch = move == ChoreMove.Mop ? 0f : Mathf.Clamp((0.95f - spot.y) * 0.85f, 0f, 0.55f);
        float stand = move == ChoreMove.Mop ? 0f : move == ChoreMove.Place && spot.y < 1.0f ? 0.42f : key == "parcel.stack" || key == "backroom.water" ? 0.38f : 0.50f;   // 냉동고·행사 매대는 몸을 숙여 넣으니 조금 더 가까이
        // 설 자리: 물건 앞면 쪽에서 30° 안. 비스듬히 시작하면 앞으로 돌아 들어간다 (옆에서 뻗으면 팔이 옆판을 꿰뚫는다)
        Vector3 front;
        float half;
        var away = -dir;
        if (ChoreSide(key, out front, out half))
        {
            float off = Vector3.SignedAngle(front, away, Vector3.up);
            away = Quaternion.Euler(0f, Mathf.Clamp(off, move == ChoreMove.Lift ? -8f : -30f, move == ChoreMove.Lift ? 8f : 30f), 0f) * front.normalized;
        }
        surfaceOpen = key == "clean.micro" ? "Hotwater_Microwave" : key == "restock.ice" ? "Freezer_Lid" : null;
        // 물건·클립보드
        if (arms && move == ChoreMove.Write) fpClip = Clipboard();
        if (fpFine != null) fpFine.board = fpClip;
        string goods = move == ChoreMove.Place ? PlaceGoods(key) : null;

        float t = 0f, approach = Mathf.Min(0.55f, sec * 0.3f), endAt = sec - Mathf.Min(0.35f, sec * 0.2f);
        while (t < sec)
        {
            t += Time.deltaTime;
            // 다가가기: 처음 approach 초 동안 그 자리 앞 stand m 까지 (벽·진열대에 막히면 거기서 멈춘다)
            var eye = ct.position;
            var toStand = spot + away * stand - eye; toStand.y = 0f;
            float gap = toStand.magnitude;
            if (stand > 0f && t < approach + 0.45f && gap > 0.02f && walker != null && walker.enabled)
                MoveWalker(toStand / gap * Mathf.Min(gap, Time.deltaTime * Mathf.Clamp(gap / 0.35f, 0.8f, 2.4f)));
            // 쪼그리기 (다가가면서), 끝날 무렵 일어선다
            float want = t < endAt ? crouch * Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.2f, approach)) : crouch * (1f - Mathf.SmoothStep(0f, 1f, (t - endAt) / Mathf.Max(0.1f, sec - endAt)));
            if (move == ChoreMove.Lift && fpFine != null) want = LiftCrouch(key, t / sec, crouch);
            SetCrouch(want);
            // 고개: 일하는 곳을 본다 (기록은 반쯤 지나 클립보드를 내려다본다)
            var look = move == ChoreMove.Mop ? ct.position + fwd0 * 1.1f - Vector3.up * 1.4f : spot;   // 대걸레는 발 앞 바닥
            if (move == ChoreMove.Write && t > sec * 0.45f && fpClip != null) look = fpClip.position + Vector3.up * 0.12f;
            if (move == ChoreMove.Tray && trayBox != null) look = Vector3.Lerp(spot, TrayLip(), 0.7f);   // 빼낸 물받이와 두 손이 보이게
            var lv = look - eye;
            float yawWant = Mathf.Atan2(lv.x, lv.z) * Mathf.Rad2Deg;
            float pitchWant = Mathf.Clamp(-Mathf.Atan2(lv.y, new Vector2(lv.x, lv.z).magnitude) * Mathf.Rad2Deg, -45f, 58f);
            float turn = 1f - Mathf.Exp(-Time.deltaTime * 7f);
            patrolYaw = Mathf.LerpAngle(patrolYaw, yawWant, turn);
            patrolPitch = Mathf.Lerp(patrolPitch, pitchWant, turn);

            if (arms)
            {
                // 몸은 카메라를 따라간다: 눈이 카메라에, 몸통은 고개 방향으로
                float k = w.height / 1.7f;
                var yawQ = Quaternion.Euler(0f, patrolYaw, 0f);
                fpRoot.SetPositionAndRotation(ct.position - Vector3.up * (1.58f * k) - yawQ * Vector3.forward * (0.09f * k), yawQ);
                FpHands(w, move, key, goods, spot, t, sec, endAt, ct, yawQ);
            }
            yield return null;
        }
        SetCrouch(0f);
        DropLift();
        // 손을 내리고 감춘다
        if (arms)
        {
            if (fpItem != null) { Destroy(fpItem.gameObject); fpItem = null; }
            w.Release(true); w.Release(false);
            w.SetPose(true, ProceduralWalk.Pose.Free, 0.15f); w.SetPose(false, ProceduralWalk.Pose.Free, 0.15f);
            for (float e = 0f; e < 0.35f; e += Time.deltaTime)
            {
                var yawQ = Quaternion.Euler(0f, patrolYaw, 0f);
                float k = w.height / 1.7f;
                fpRoot.SetPositionAndRotation(ct.position - Vector3.up * (1.58f * k) - yawQ * Vector3.forward * (0.09f * k), yawQ);
                yield return null;
            }
            FpClear();
            fpRoot.gameObject.SetActive(false);
        }
        mopGripOn = false;
        surfaceOpen = null;
        fpRun = null;
    }

    // 손이 갈 곳 (일마다)
    void FpHands(ProceduralWalk w, ChoreMove move, string key, string goods, Vector3 spot, float t, float sec, float endAt, Transform ct, Quaternion yawQ)
    {
        float k = w.height / 1.7f;
        var right = yawQ * Vector3.right;
        var fwd = yawQ * Vector3.forward;
        var chest = ct.position - Vector3.up * 0.40f * k + fwd * 0.26f * k;   // 가슴 앞 (물건을 들고 오는 곳)
        var sh = ct.position - Vector3.up * 0.22f * k;                       // 두 어깨 사이
        // 손이 닿는 곳으로 당긴다 (어깨에서 60cm)
        System.Func<Vector3, Vector3> Reachable = p =>
        {
            var d = p - sh;
            float max = 0.60f * k;
            return d.magnitude > max ? sh + d.normalized * max : p;
        };
        var eye = ct.position;
        // 손을 뻗되 물건 겉에서 멈춘다. 든 물건이 있으면 그 반지름만큼 앞에서
        System.Action<bool, Vector3, float> Hand = (left, p, settle) => w.Reach(left, Surface(eye, p, !left && fpItem != null ? fpItemR : 0.035f), settle);
        var at = Reachable(spot);
        bool ending = t > endAt;
        // 오른손의 손짓: 재고표는 손가락으로 짚어 보고 볼펜으로 적는다, 포스기는 검지로 누른다
        if (fpFine != null)
            fpFine.Gesture(false, ending ? FirstPersonHands.Sign.None
                : move == ChoreMove.Write ? (t < sec * 0.45f - 0.15f ? FirstPersonHands.Sign.Point : FirstPersonHands.Sign.Pen)
                : move == ChoreMove.Scan ? FirstPersonHands.Sign.Point : FirstPersonHands.Sign.None);
        const float S = 0.09f;   // 손이 따라가는 빠르기 (작을수록 빠르다)
        switch (move)
        {
            case ChoreMove.Wipe:
            {
                // 오른손이 작은 원을 그리며 문지른다, 왼손은 가장자리를 짚는다
                float a = t * 8.5f;
                if (key == "clean.micro" && microDoors.Count > 0 && microDoors[0] != null)
                {
                    // 왼손으로 문 손잡이를 잡아 열고 그대로 붙들고, 문이 다 열린 동안만 오른손을 속에 넣어 닦는다
                    var door = microDoors[0];
                    w.Reach(true, Reachable(door.TransformPoint(new Vector3(-MicroDoor + 0.015f, 0.02f, 0.075f))), 0.05f);
                    w.Clench(true, 48f);
                    bool inside = t > 0.70f && t < sec - 0.80f;
                    var wipe = spot + right * (0.055f * Mathf.Sin(a)) + Vector3.up * (0.03f * Mathf.Cos(a));
                    w.Reach(false, inside ? Reachable(wipe) : chest + right * 0.10f, inside ? 0.10f : 0.12f);
                    w.Clench(false, 30f);
                    break;
                }
                Hand(false, at - fwd * 0.04f + right * (0.06f * Mathf.Sin(a)) + Vector3.up * (0.035f * Mathf.Cos(a)), S);
                Hand(true, Reachable(spot - right * 0.20f - fwd * 0.05f + Vector3.up * 0.01f), 0.14f);
                w.Clench(false, 30f);
                break;
            }
            case ChoreMove.Place:
            {
                // 가슴 앞에서 물건을 들어 칸에 넣고, 빈손으로 돌아와 다음 것을 든다 (한 번에 1.1초). 왼손은 상자를 받친다
                float cyc = 1.1f, ph = (t % cyc) / cyc;
                int n = Mathf.FloorToInt(t / cyc);
                var slot = Reachable(spot + right * (((n * 7) % 5 - 2) * 0.06f) + Vector3.up * (((n * 3) % 3 - 1) * 0.03f));
                float out1 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.45f, ph)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.95f, ph)));
                Hand(false, Vector3.Lerp(chest + right * 0.10f, slot, out1), S);
                Hand(true, chest - right * 0.07f - Vector3.up * 0.04f, 0.14f);
                if (goods != null)
                {
                    bool holding = ph < 0.5f && !ending;
                    if (holding && w.ItemIn(false) == null) GripGoodsItem(w, goods);
                    if (!holding && w.ItemIn(false) != null) { var it = w.Release(false); if (it != null) Destroy(it.gameObject); fpItem = null; }
                }
                else w.Clench(false, ph < 0.5f ? 40f : 12f);
                break;
            }
            case ChoreMove.Pull:
            {
                // 칸 안의 것을 집어 눈앞까지 빼서 발치의 바구니 쪽으로 내린다 (한 번에 1.6초)
                // 12-19 (점검: "손이 아무것도 쥐지 않은 채 허공에서 오므려 있다"): 오른손에 도시락·삼각김밥을 실제로 쥔다. 도시락은 왼손이 옆을 받친다
                float cyc = 1.6f, ph = (t % cyc) / cyc;
                string item = WasteGoods[Mathf.FloorToInt(t / cyc) % WasteGoods.Length];
                bool big = item == "lb_bul";
                float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.30f, 0.68f, ph));
                float drop = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.74f, 0.95f, ph));
                var c = Vector3.Lerp(at, Reachable(chest + fwd * 0.16f + Vector3.up * 0.06f), back * 0.85f) - Vector3.up * (0.20f * drop) + right * (0.05f * drop);
                bool holding = ph > 0.22f && ph < 0.93f && !ending;
                if (holding && w.ItemIn(false) == null) GripGoodsItem(w, item);
                if (!holding && w.ItemIn(false) != null) { var it = w.Release(false); if (it != null) Destroy(it.gameObject); fpItem = null; }
                Hand(false, c + right * 0.09f, S);
                Hand(true, big ? c - right * 0.10f : Reachable(at - right * 0.20f - fwd * 0.03f - Vector3.up * 0.04f), big ? S : 0.14f);
                if (w.ItemIn(false) == null) w.Clench(false, 10f);
                w.Clench(true, big && holding ? 26f : 10f);
                break;
            }
            case ChoreMove.Tie:
            {
                // 통 위로 봉투 입구를 모아 쥐고 묶는다: 두 손이 오므라들며 비튼다
                // 통 뚜껑(0.72m)보다는 늘 위에서
                float above = key == "trash.recycle" ? spot.y + 0.32f : Mathf.Max(spot.y + 0.32f, 0.80f);
                var c = Reachable(new Vector3(spot.x, Mathf.Max(above, ct.position.y - 0.75f * k), spot.z) - fwd * 0.05f);
                float s = Mathf.Abs(Mathf.Sin(t * 3.4f));
                float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(sec * 0.55f, sec * 0.9f, t)) * 0.12f;
                Hand(false, c + right * (0.11f - 0.07f * s) + Vector3.up * (0.03f * s + lift), S);
                Hand(true, c - right * (0.11f - 0.07f * s) + Vector3.up * (0.03f * (1f - s) + lift), S);
                w.Clench(false, 55f); w.Clench(true, 55f);
                break;
            }
            case ChoreMove.Lift:
            {
                // 두 손으로 상자의 양옆을 잡고, 반쯤 지나 들어 올려 옮긴다 (StoreWorld.MyHandsLift.cs)
                if (fpFine != null) { LiftHands(w, key, spot, chest, yawQ, t / sec); if (fpLift != null) break; }
                float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(sec * 0.35f, sec * 0.7f, t));
                var c = Vector3.Lerp(at + Vector3.up * 0.05f, Reachable(chest + fwd * 0.10f), up * 0.7f);
                Hand(false, c + right * 0.15f, S);
                Hand(true, c - right * 0.15f, S);
                w.Clench(false, 35f); w.Clench(true, 35f);
                break;
            }
            case ChoreMove.Write:
            {
                // 왼손에 클립보드, 처음엔 오른손으로 그 자리를 짚어 보고(세기·확인), 반쯤 지나 클립보드에 적는다
                var board = chest - right * 0.04f + Vector3.up * 0.02f + fwd * 0.03f;
                if (fpClip != null && w.ItemIn(true) == null) w.Grip(true, fpClip, 0.30f, 0.012f, Quaternion.Euler(52f, 8f, 0f), 18f);
                w.Reach(true, Surface(eye, board, 0.09f), 0.12f);
                if (t < sec * 0.45f)
                {
                    float a = t * 5f;
                    Hand(false, Reachable(spot + right * (0.10f * Mathf.Sin(a * 0.5f)) - fwd * 0.05f), 0.11f);
                    w.Clench(false, 14f);   // 손가락으로 짚는다
                }
                else
                {
                    var pad = (fpClip != null ? fpClip.position + fpClip.up * 0.16f : board + Vector3.up * 0.1f) + right * 0.05f;
                    float a = t * 11f;
                    w.Reach(false, pad + right * (0.03f * Mathf.Sin(a * 0.35f)) + Vector3.up * (0.008f * Mathf.Sin(a)) - fwd * 0.02f, 0.06f);
                    w.Clench(false, 50f);   // 펜을 쥔 손
                }
                break;
            }
            case ChoreMove.Mop:
            {
                if (mopGripOn)
                {
                    w.crossOut = 0f;      // 팔꿈치는 옆구리에: 앞으로 들면 잘린 위팔이 화면에 들어왔다
                    w.elbowOut = 0.30f;
                    w.Reach(false, mopGripTop, 0.05f);
                    w.Reach(true, mopGripLow, 0.03f);
                    w.Clench(false, 60f); w.Clench(true, 60f);
                }
                break;
            }
            case ChoreMove.Tray:
            {
                // 물받이 앞 모서리를 두 손으로 잡고 빼서 기울여 비운다 (물받이는 TrayPull 이 움직인다)
                // 예전에는 물받이 가운데에서 13cm 앞(허공)을 잡아 손이 화면 아래로 빠졌다 (12-12 봇). 앞 테두리를 잡는다
                var c = trayBox != null ? TrayLip() : at;
                w.Reach(false, Reachable(c + right * 0.16f), 0.07f);
                w.Reach(true, Reachable(c - right * 0.16f), 0.07f);
                w.Clench(false, 50f); w.Clench(true, 50f);
                break;
            }
            case ChoreMove.Scan:
            {
                // 포스기 자판을 두드린다 (오른손 검지 쪽이 오르내린다), 왼손은 계산대 끝을 짚는다
                float tap = Mathf.Abs(Mathf.Sin(t * 9f));
                var keys = Reachable(spot + Vector3.up * 0.06f - fwd * 0.10f);
                Hand(false, keys + right * (0.04f * Mathf.Sin(t * 2.3f)) + Vector3.up * (0.035f * tap), 0.05f);
                Hand(true, Reachable(keys - right * 0.24f - Vector3.up * 0.04f), 0.14f);
                w.Clench(false, 22f);
                break;
            }
        }
        if (ending)
        {
            // 끝날 무렵: 손을 거두어 가슴 앞으로
            float f = Mathf.InverseLerp(endAt, sec, t);
            if (move != ChoreMove.Write && move != ChoreMove.Mop)
            {
                w.Reach(false, Surface(eye, Vector3.Lerp(w.Palm(false), chest + right * 0.12f - Vector3.up * 0.10f, f), 0.035f), 0.12f);
                w.Reach(true, Surface(eye, Vector3.Lerp(w.Palm(true), chest - right * 0.12f - Vector3.up * 0.10f, f), 0.035f), 0.12f);
            }
        }
    }

    void GripGoodsItem(ProceduralWalk w, string goods)
    {
        var prefab = Resources.Load<GameObject>("Goods/" + goods);
        if (prefab == null) return;
        var go = Instantiate(prefab, fpRoot, false);
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.gameObject.layer = HiddenFromCctvLayer; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        go.transform.rotation = Quaternion.identity;
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { Destroy(go); return; }
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        var size = b.size;
        fpItem = go.transform;
        fpItemR = Mathf.Clamp(Mathf.Max(size.x, size.z) * 0.5f + 0.02f, 0.045f, 0.10f);
        var g = new Goods { t = fpItem, size = size };
        GripGoods(w, false, g);
    }

    // 왼손에 드는 클립보드 (재고표·온도 기록·송장). 원점이 아랫변 가운데
    Transform Clipboard()
    {
        var root = new GameObject("Chore_Clipboard").transform;
        root.SetParent(fpRoot, false);
        var mat = customerMaterial;
        if (mat == null) return root;
        var board = Part(PrimitiveType.Cube, root, new Vector3(0f, 0.15f, 0f), new Vector3(0.23f, 0.30f, 0.006f), mat, new Color(0.42f, 0.30f, 0.18f));
        var paper = Part(PrimitiveType.Cube, root, new Vector3(0f, 0.14f, -0.004f), new Vector3(0.20f, 0.26f, 0.002f), mat, new Color(0.93f, 0.93f, 0.90f));
        var clip = Part(PrimitiveType.Cube, root, new Vector3(0f, 0.292f, -0.006f), new Vector3(0.08f, 0.025f, 0.010f), mat, new Color(0.55f, 0.56f, 0.58f));
        // 적힌 줄
        for (int i = 0; i < 7; i++)
            Part(PrimitiveType.Cube, root, new Vector3(-0.015f + (i % 2) * 0.01f, 0.235f - i * 0.03f, -0.0055f), new Vector3(0.13f - (i % 3) * 0.02f, 0.0025f, 0.0008f), mat, new Color(0.25f, 0.27f, 0.35f));
        foreach (var r in root.GetComponentsInChildren<Renderer>()) { r.gameObject.layer = HiddenFromCctvLayer; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        return root;
    }
}
