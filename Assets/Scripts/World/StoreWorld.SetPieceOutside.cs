using System.Collections;
using UnityEngine;

// 바깥 연출 둘 더 (PLAN_STEAM 2단계에서 남은 것, 12-08). 흐름은 GameController.SetPiece.cs.
//  out_cctv_pole  골목 벽의 방범 카메라(바깥 순찰마다 늘 그 자리에 있다, 평소엔 골목 입구 바닥을 내려다본다)가
//                 내가 움직이는 대로 따라 돈다. 내가 멈춰 서면 카메라는 멈추지 않고 내 등 뒤 어둠(3.6m)을 향한다.
//                 돌아보면 거기 누가 서 있다 (한순간, 그리고 없다).
//                 단계 2: 등 뒤 1.7m, 카메라가 도는 동안 바로 뒤에서 숨소리.
//  out_store_call 매장 앞이 안 보이는 곳(골목·뒷마당)에 있는 동안 휴대폰이 울린다. 화면의 번호는 이 매장 전화다.
//                 단계 2: 끊긴 뒤 그 번호로 문자 '밖에 추워요. 들어와요.' 휴대폰 화면은 GameController 가 그린다 (여기는 진동 소리).
// 둘 다 남는 것이 없다 (신고할 것이 아니다). 방범 카메라는 늘 있는 물건이라 그 자체는 '평소와 다른 것'이 아니다.
// 빛은 더하지 않는다 (바깥 순찰 중에 조명을 더하면 URP 조명 목록이 밀린다).
public partial class StoreWorld
{
    Transform alleyCam;              // 골목 벽 방범 카메라 (매장 CCTV 모델을 복사)
    Quaternion alleyCamOffset = Quaternion.identity;   // 렌즈 방향 → 모델 회전
    bool alleyCamBusy;
    static AudioClip servoClip;

    static readonly Vector3 AlleyCamAt = new Vector3(OutsideLayout.AlleyRight - 0.2f, 3.0f, -2.6f);   // 오른쪽 옆 건물 벽 (워크인 별채 뒤쪽 맞은편)
    static readonly Vector3 AlleyCamRestLook = new Vector3(7.6f, 0.2f, 5.5f);                         // 평소: 골목 입구 쪽 바닥

    // 바깥을 처음 꾸밀 때 한 번 (BuildParkedCar 다음). 매장 계산대 위 CCTV 모델을 복사해 벽 받침에 단다
    void BuildAlleyCam()
    {
        if (outsideRoot == null || alleyCam != null) return;
        var src = propsRoot != null ? propsRoot.Find("Prop_Cctv") : null;
        var mount = new GameObject("Prop_AlleyCctv").transform;
        mount.SetParent(outsideRoot, false);
        // 벽 받침: 벽에서 나온 짧은 팔
        var arm = Part(PrimitiveType.Cube, mount, new Vector3(OutsideLayout.AlleyRight - 0.1f, AlleyCamAt.y + 0.1f, AlleyCamAt.z), new Vector3(0.2f, 0.05f, 0.06f), customerMaterial, new Color(0.16f, 0.16f, 0.17f));
        arm.name = "AlleyCctv_Arm";
        Transform head;
        if (src != null)
        {
            head = Instantiate(src.gameObject, mount).transform;
            head.name = "AlleyCctv_Head";
            foreach (var c in head.GetComponentsInChildren<Collider>(true)) Destroy(c);
            // 매장 CCTV 는 LookRotation(렌즈 방향) * 보정 으로 놓였다: 그 보정을 그대로 쓴다
            var lens = cctvCamera != null ? Vector3.ProjectOnPlane(cctvCamera.transform.forward, Vector3.up) : Vector3.forward;
            if (lens.sqrMagnitude < 0.001f) lens = Vector3.forward;
            alleyCamOffset = Quaternion.Inverse(Quaternion.LookRotation(lens.normalized)) * src.rotation;
        }
        else
        {
            head = new GameObject("AlleyCctv_Head").transform;
            head.SetParent(mount, false);
            Part(PrimitiveType.Cube, head, new Vector3(0f, 0f, 0.06f), new Vector3(0.11f, 0.1f, 0.24f), customerMaterial, new Color(0.82f, 0.82f, 0.8f));
            Part(PrimitiveType.Cylinder, head, new Vector3(0f, 0f, 0.19f), new Vector3(0.07f, 0.02f, 0.07f), customerMaterial, new Color(0.05f, 0.05f, 0.06f)).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            alleyCamOffset = Quaternion.identity;
        }
        head.position = AlleyCamAt;
        alleyCam = head;
        AimAlleyCam(AlleyCamRestLook);
    }

    void AimAlleyCam(Vector3 at) { if (alleyCam != null) alleyCam.rotation = AlleyCamLook(at); }
    Quaternion AlleyCamLook(Vector3 at) { return Quaternion.LookRotation((at - AlleyCamAt).normalized) * alleyCamOffset; }

    // out_cctv_pole: 카메라가 보이는 곳(3.5~13m, 가리지 않고 화면 안)에 있으면 시작한다
    public bool AlleyCamFollow(int level)
    {
        var cam = Camera.main;
        if (cam == null || !outsideMode || alleyCam == null || alleyCamBusy) return false;
        float d = Vector3.Distance(cam.transform.position, AlleyCamAt);
        if (d < 3.5f || d > 13f || !ScareSeen(AlleyCamAt + Vector3.down * 0.05f)) return false;
        alleyCamBusy = true;
        Run(AlleyCamRun(level));
        LastScareNote = "out_cctv_pole L" + level + " d=" + d.ToString("F1");
        return true;
    }

    IEnumerator AlleyCamRun(int level)
    {
        if (servoClip == null) servoClip = ServoClip();
        var servo = ScareSound(AlleyCamAt, servoClip, 0f, 2f, 22f, true);
        servo.pitch = 1f;
        var cam = Camera.main;
        Vector3 last = cam != null ? cam.transform.position : AlleyCamAt;
        float still = 0f, t = 0f;
        bool noted = false, behind = false;
        const float MaxTurn = 55f;   // 도/초
        // 1) 내 걸음을 따라 돈다 (14초, 멀어지면 끝)
        while (t < 14f && alleyCam != null && outsideMode)
        {
            cam = Camera.main;
            if (cam == null) break;
            var me = cam.transform.position;
            float moved = Flat(me, last) / Mathf.Max(Time.deltaTime, 0.0001f);
            last = me;
            still = moved < 0.15f ? still + Time.deltaTime : 0f;
            if (Vector3.Distance(me, AlleyCamAt) > 18f) break;
            float turned = 0f;
            if (still < 0.25f)   // 움직이는 동안만 돈다
            {
                var want = AlleyCamLook(me + Vector3.down * 0.15f);
                var from = alleyCam.rotation;
                alleyCam.rotation = Quaternion.RotateTowards(from, want, MaxTurn * Time.deltaTime);
                turned = Quaternion.Angle(from, alleyCam.rotation) / Mathf.Max(Time.deltaTime, 0.0001f);
            }
            servo.volume = Mathf.MoveTowards(servo.volume, turned > 2f ? 0.42f : 0f, Time.deltaTime * 4f);
            if (!noted && t > 2.5f)
            {
                noted = true;
                setPieceNote = Lang.T("골목 벽의 방범 카메라가 내 걸음을 따라 돈다. 내가 멈추면 멈춘다. …다시 걸으면 다시 돈다.");
            }
            // 한동안 따라온 뒤 내가 멈춰 서면, 카메라는 멈추지 않고 내 등 뒤 어둠 쪽으로 계속 돈다
            if (t > 3f && still > 1.2f) { behind = true; break; }
            t += Time.deltaTime;
            yield return null;
        }
        if (behind && alleyCam != null && Camera.main != null)
        {
            cam = Camera.main;
            var me = cam.transform.position;
            var back = -cam.transform.forward; back.y = 0f;
            if (back.sqrMagnitude < 0.01f) back = Vector3.back;
            var spot = BehindSpot(me, back.normalized, level >= 2 ? 1.7f : 3.6f);
            var want = AlleyCamLook(spot + Vector3.up * 0.9f);
            setPieceNote = Lang.T("내가 멈췄는데도 카메라는 계속 돈다. 윙— 내 어깨 너머, 등 뒤 어둠 쪽으로.");
            if (level >= 2) ScareSound(spot + Vector3.up * 1.55f, BreathClip(), 0.55f, 1f, 8f).pitch = 0.9f;   // 바로 뒤에서
            while (alleyCam != null && Quaternion.Angle(alleyCam.rotation, want) > 0.5f)
            {
                alleyCam.rotation = Quaternion.RotateTowards(alleyCam.rotation, want, MaxTurn * 0.6f * Time.deltaTime);
                servo.volume = 0.42f;
                yield return null;
            }
            servo.volume = 0f;
            // 돌아보는가 (8초): 그 자리가 화면 가운데 쪽에 들어오는 순간 한순간 누가 서 있다
            float wait = 0f;
            bool seen = false;
            while (wait < 8f && outsideMode)
            {
                cam = Camera.main;
                if (cam == null) break;
                var v = cam.WorldToViewportPoint(spot + Vector3.up * 1.2f);
                if (v.z > 0.5f && v.x > 0.2f && v.x < 0.8f && v.y > 0.1f && v.y < 0.95f) { seen = true; break; }
                wait += Time.deltaTime;
                yield return null;
            }
            if (seen && cam != null)
            {
                var toMe = cam.transform.position - spot; toMe.y = 0f;
                var f = Figure(storeRoot, spot, Quaternion.LookRotation(toMe).eulerAngles.y, new Color(0.03f, 0.03f, 0.035f), ScareLayer);
                f.name = "Scare_AlleyCamFigure";
                scareProps.Add(f.gameObject);
                ScareSound(spot + Vector3.up * 1.5f, BreathClip(), 0.6f, 1.5f, 12f).pitch = 0.92f;
                yield return new WaitForSeconds(0.32f);
                if (f != null) Destroy(f.gameObject);
                setPieceNote = Lang.T("…돌아본 순간, 카메라가 비추던 어둠 속에 누가 서 있었다. 다음 순간엔 아무도 없었다.");
                LastScareNote = "out_cctv_pole_seen";
            }
            else LastScareNote = "out_cctv_pole_unseen";
            yield return new WaitForSeconds(0.8f);
        }
        // 2) 천천히 제자리로
        var rest = AlleyCamLook(AlleyCamRestLook);
        while (alleyCam != null && Quaternion.Angle(alleyCam.rotation, rest) > 0.5f)
        {
            alleyCam.rotation = Quaternion.RotateTowards(alleyCam.rotation, rest, 22f * Time.deltaTime);
            if (servo != null) servo.volume = 0.25f;
            yield return null;
        }
        if (servo != null) Destroy(servo.gameObject);
        alleyCamBusy = false;
    }

    // 내 등 뒤 dist 남짓, 걸을 수 있는 골목·뒷마당 안 (벽 너머면 조금씩 당긴다)
    static Vector3 BehindSpot(Vector3 me, Vector3 back, float dist)
    {
        for (float d = dist; d > 1.4f; d -= 0.4f)
        {
            var p = new Vector3(me.x, 0f, me.z) + back * d;
            if (OutsideLayout.Walkable(p)) return p;
        }
        return new Vector3(me.x, 0f, me.z) + back * 1.4f;
    }

    // 연출이 끝났거나 순찰이 끝났을 때 (EndScares 에서): 카메라를 제자리로
    void EndAlleyCam()
    {
        alleyCamBusy = false;
        AimAlleyCam(AlleyCamRestLook);
    }

    // 작은 모터가 도는 소리 (되풀이): 높은 윙 소리와 기어 떨림
    static AudioClip ServoClip()
    {
        const int rate = 44100;
        var d = new float[rate];
        var rng = new System.Random(41);
        float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float w = (float)rng.NextDouble() * 2f - 1f;
            lp = lp * 0.8f + w * 0.2f;
            float whine = Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.12f;
            float gear = Mathf.Sin(2f * Mathf.PI * 52f * t) > 0.6f ? 0.5f : 0.2f;
            d[i] = (whine + lp * 0.6f) * gear;
        }
        return MakeClip("servo", d);
    }
}
