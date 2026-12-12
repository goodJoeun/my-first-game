using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using static SynthClips;

// 비상벨에 괴물 손님이 정체를 드러낸다 (12-10, 사용자: "그냥 사라지기만 해서 두려운 느낌이 안 난다").
// 예전(Vanish)에는 불이 꺼졌다 켜지면 없어질 뿐이었다. 이제는 벨이 울리면 손님이 숨을 멈추고 눈을 깜빡이지 않은 채
// 이쪽을 보고, 매장 소리가 끊기고 배경 소리가 늘어지며, 형광등이 지지직 가라앉은 뒤 셋 가운데 하나:
//   crack  고개가 뚜둑, 뚜둑 옆으로 꺾이고 얼굴이 검게 죽으며 눈만 하얗게 뜬다 → 암전 → 번쩍일 때마다 계산대를 넘어
//          얼굴이 다가와 있다 (0.95m 에서 쿵, 0.34m 에서 비명과 화면 흔들림) → 암전 → 없다
//   eyes   불이 꺼지고 하얀 두 눈만 남아 쿵, 쿵, 쿵 어둠 속에서 다가온다 → 귓가의 숨 → 눈이 꺼지고 불이 들어오면 없다
//   slide  고개가 꺾인 채 걷지 않고 뒤로 미끄러져 출입문 유리에 쾅 → 암전 → 없다. 아무도 없는 문에서 딩동
// 12-11 (사용자: "너무 예상 가능하다. 아무 반응 안 하다가 입만 씨익 웃으면서 돌아가서 나가는 등 예상 못 한 반응을"):
// 불도 소리도 그대로인, 아무 일도 없는 척하는 셋을 더했다 (calm: 형광등 지지직·매장 소리 끊김이 없다).
//   grin   꿈쩍하지 않고 한참 이쪽을 본다 → 입이 귀 밑까지 천천히 찢어지듯 웃는다 → 웃은 채 돌아서서 평소 걸음으로 걸어 나간다
//   cctv   놀라지도 않고 고개만 한 번 끄덕이고 걸어 나간다. 문을 나서면 CCTV 속 계산대 앞에는 그 사람이 그대로 서서
//          CCTV 카메라를 올려다보고 있다 (모니터가 한 번 지직). 모니터를 보면 지직, 하고 없다
//   ring   손 하나 까딱하지 않는데 계산대 호출벨이 띵… 띵… 띵. 불이 한 번 깜빡이면 없고, 빈 매장에서 한 번 더 띵
// 셋은 on_alarm 글(불이 꺼졌다 켜지면 사라진다)과 맞지 않아 글을 바꾼다 (AlarmRevealLine, GameController.cs).
// 회차의 첫 번째는 늘 crack (가장 센 것, GameController 가 AlarmRevealFirst 로 알려 준다). 그 뒤로는 바로 전 것과 다르게,
// 늦은 날일수록 crack 이 잦다. 계산대 안쪽에 들어와 있던 손님(부탁하는 미믹, R06B)은 slide·grin·cctv 를 하지 않는다 (계산대를 뚫고 간다).
// 끝은 예전과 같다: 불이 다시 들어오면 손님도, 들어올 때 찍힌 발자국도 없다 (on_alarm 글과 맞는다).
// 도는 동안(AlarmRevealOn) 대화창을 내리고 글은 끝난 뒤에 한 글자씩 (GameController.Screens.cs), 다음 손님·계산대 놀람은 미룬다.
// 번쩍임 줄이기(설정)를 켜면 SetLights 가 부드럽게 따라가므로 번쩍이는 동안을 길게 잡는다.
// 걸음(ProceduralWalk)은 끄고 여기서 Step 을 부른다: LateUpdate 의 Step 이 몸 기울기·얼굴 자리를 덮지 않게 (StoreWorld.Catch.cs 와 같다).
public partial class StoreWorld
{
    public bool AlarmRevealOn { get; private set; }
    [System.NonSerialized] public bool AlarmRevealFirst;     // 이 회차의 첫 비상벨 괴물 (GameController.Choose)
    [System.NonSerialized] public int AlarmRevealDay = 1;    // 늦은 날일수록 crack 이 잦다
    [System.NonSerialized] public string AlarmRevealForce;   // 봇·검사용: crack / eyes / slide / grin / cctv / ring
    public string LastAlarmReveal { get; private set; }
    string alarmRevealPrev;
    GameObject alarmRevealFig;
    bool alarmRevealDark, alarmRevealHums;
    AudioSource alarmRevealLoop;
    float revealFlickAt;

    class RevealRig
    {
        public Transform fig, head, anchor;
        public ProceduralWalk walk;
        public Vector3 fwd, right;   // 얼굴의 앞·오른쪽 (머리뼈 기준)
        public float scale = 1f;
        public Transform[] eyes;
        public SkinnedMeshRenderer[] skins;
        public Vector3 Face { get { return FaceFront(head, anchor, fwd, scale, fig); } }
    }

    static bool Walks(string style) { return style == "slide" || style == "grin" || style == "cctv"; }   // 계산대 앞에서 문까지 간다

    string PickAlarmReveal(bool inside)
    {
        if (!string.IsNullOrEmpty(AlarmRevealForce) && !(inside && Walks(AlarmRevealForce))) return AlarmRevealForce;
        if (AlarmRevealFirst) return "crack";
        string[] names = { "crack", "eyes", "slide", "grin", "cctv", "ring" };
        bool late = AlarmRevealDay >= 4;
        // 무서운 셋과 조용한 셋을 반씩: 벨을 누를 때마다 무엇이 올지 모르게 (12-11)
        float[] w = { late ? 0.26f : 0.2f, 0.17f, late ? 0.1f : 0.14f, 0.18f, 0.15f, 0.14f };
        float sum = 0f;
        for (int i = 0; i < names.Length; i++) { if (names[i] == alarmRevealPrev || (inside && Walks(names[i]))) w[i] = 0f; sum += w[i]; }
        float x = Random.value * sum;
        for (int i = 0; i < names.Length; i++) { if (x < w[i]) return names[i]; x -= w[i]; }
        return "crack";
    }

    // 조용한 셋은 data 의 on_alarm 글(불이 꺼졌다 켜지면 사라진다…)과 맞지 않는다: 이 글로 바꾼다 (GameController.Resolve)
    public string AlarmRevealLine
    {
        get
        {
            if (!AlarmRevealOn) return null;
            switch (LastAlarmReveal)
            {
                case "grin": return Lang.T("(꿈쩍도 하지 않는다. 입만 귀밑까지 씨익 웃더니, 돌아서 걸어 나간다.)");
                case "cctv": return Lang.T("(놀라지도 않는다. 고개를 한 번 끄덕이고 걸어 나갔다.)");
                case "ring": return Lang.T("(손 하나 까딱하지 않았는데 호출벨이 울렸다. 불이 깜빡이자 없다.)");
            }
            return null;
        }
    }

    IEnumerator AlarmReveal()
    {
        var c = customer;
        var cam = Camera.main;
        var walk = c != null ? c.GetComponentInChildren<ProceduralWalk>() : null;
        var head = c != null ? FindBone(c.transform, "Head") : null;
        if (cam == null || walk == null || head == null) { yield return Vanish(); yield break; }

        var r = new RevealRig { fig = c.transform, walk = walk, head = head };
        r.anchor = FindBone(head, "FaceAnchor");
        // 뼈는 모두 돌지 않은 채 모델 공간에 있다 (ProceduralWalk): 머리뼈의 쉬는 자세는 골반의 부모와 같은 방향이다
        var hips = FindBone(r.fig, "Hips");
        var rig = hips != null && hips.parent != null ? hips.parent : walk.transform;
        r.fwd = rig.InverseTransformDirection(r.fig.forward).normalized;
        r.right = rig.InverseTransformDirection(r.fig.right).normalized;
        r.scale = r.anchor != null ? r.anchor.lossyScale.x : 1f;
        r.skins = c.GetComponentsInChildren<SkinnedMeshRenderer>();
        if (glowMaterial != null)
        {
            r.eyes = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var g = Part(PrimitiveType.Sphere, r.fig, Vector3.zero, Vector3.zero, glowMaterial, new Color(0.86f, 0.88f, 0.84f) * 1.35f);
                g.name = "AlarmEye";
                g.layer = ScareLayer;
                g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                r.eyes[i] = g.transform;
            }
        }
        walk.enabled = false;
        if (walk.skin != null)   // 눈을 깜빡이지 않는다
        {
            var mb = new MaterialPropertyBlock();
            walk.skin.GetPropertyBlock(mb);
            mb.SetFloat("_Blink", 0f);
            walk.skin.SetPropertyBlock(mb);
            walk.skin = null;
        }

        bool inside = r.fig.position.z < 0.5f;   // 계산대 앞판(z 0.54)보다 안쪽
        string style = PickAlarmReveal(inside);
        alarmRevealPrev = LastAlarmReveal = style;
        LastScareNote = "alarm_" + style;
        Debug.Log("[alarm] D" + AlarmRevealDay + " reveal " + style + (AlarmRevealFirst ? " (first)" : "") + (inside ? " inside" : ""));
        AlarmRevealFirst = false;
        AlarmRevealOn = true;
        alarmRevealFig = c;

        var cc = cam.GetComponent<CounterCamera>();
        bool calm = style == "grin" || style == "cctv" || style == "ring";   // 아무 일도 없는 척 (12-11)
        if (cc != null && style != "cctv") cc.LookAtPoint(r.Face);
        bool lights = !blackout && darkScare == 0;
        if (!calm)
        {
            musicDipAt = Time.time;   // 배경 소리가 늘어지며 낮아진다
            PauseHums(true);          // 냉장고·환풍기 소리가 뚝 끊긴다
            alarmRevealHums = true;
        }
        if (lights && (!calm || style == "ring")) { darkScare = 1; alarmRevealDark = true; }
        revealFlickAt = 0f;

        IEnumerator body = style == "eyes" ? RevealEyesInDark(r, cam, lights, inside) : style == "slide" ? RevealSlide(r, cam, lights, cc)
            : style == "grin" ? RevealGrin(r, cam, cc) : style == "cctv" ? RevealCctvStay(r, cam) : style == "ring" ? RevealRing(r, cam, lights)
            : RevealCrack(r, cam, lights, cc, inside);
        while (body.MoveNext()) yield return body.Current;
        EndAlarmReveal();
    }

    // 끝나거나 멈췄을 때 (EndScares): 손님을 치우고 불·소리·시선을 되돌린다
    void EndAlarmReveal()
    {
        if (!AlarmRevealOn) return;
        AlarmRevealOn = false;
        if (alarmRevealFig != null && customer == alarmRevealFig) ClearCustomer();
        else if (alarmRevealFig != null) Destroy(alarmRevealFig);
        alarmRevealFig = null;
        if (alarmRevealLoop != null) Destroy(alarmRevealLoop.gameObject);
        alarmRevealLoop = null;
        if (alarmGrin != null) Destroy(alarmGrin.gameObject);   // 걸어 나가던 손님에 붙은 웃음은 남긴다 (DetachRevealWalker 가 비운다)
        alarmGrin = null;
        if (alarmRevealDark)
        {
            alarmRevealDark = false;
            darkScare = 0;
            if (!blackout) SetLights(1f);
        }
        if (alarmRevealHums) { alarmRevealHums = false; PauseHums(false); }
        var cam = Camera.main;
        var cc = cam != null ? cam.GetComponent<CounterCamera>() : null;
        if (cc != null) { cc.shake = 0f; cc.LookAt(0f, 0f); }
    }

    // ------------------------------------------------------------ 세 가지

    IEnumerator RevealCrack(RevealRig r, Camera cam, bool lights, CounterCamera cc, bool inside)
    {
        var eye = cam.transform.position;
        var dir = (r.Face - eye).normalized;
        float d0 = Vector3.Distance(eye, r.Face);
        float lean1 = inside ? 16f : 40f, lean2 = inside ? 20f : 38f;   // 계산대 앞판에 걸쳐 몸을 내민다 (다리는 계산대 상판에 가린다)
        float hold = GameSettings.ReduceFlash ? 0.42f : 0.13f;
        float t = 0f, roll = 0f, rollTo = 0f;
        int cracks = 0;
        // 1) 노려보다가 고개가 뚜둑, 뚜둑 꺾인다. 얼굴이 검게 죽고 눈만 하얗게 뜬다. 형광등이 지지직 가라앉는다
        while (t < 1.9f && r.fig != null)
        {
            float dt = Time.deltaTime;
            t += dt;
            if (t > 0.45f) { RevealBuzz(eye, lights); RevealFlicker(lights, 0.4f, 0.75f); }
            if (cracks == 0 && t > 0.95f) { cracks++; rollTo = 34f; RevealCrackSound(r, 1f); }
            if (cracks == 1 && t > 1.4f) { cracks++; rollTo = 80f; RevealCrackSound(r, 0.86f); }
            roll = Mathf.MoveTowards(roll, rollTo, dt * 420f);
            RevealShade(r, Mathf.Lerp(1f, 0.26f, Mathf.InverseLerp(1.0f, 1.8f, t)));
            RevealPose(r, eye, roll, Mathf.Lerp(0f, 6f, t / 1.9f), null, dt, false);
            RevealEyes(r, eye, Mathf.InverseLerp(1.0f, 1.5f, t));
            yield return null;
        }
        if (r.fig == null) yield break;
        // 2) 암전: 하얀 두 눈만 계산대 앞에 떠 있다
        RevealDark(eye, lights);
        yield return RevealHold(r, eye, 80f, 6f, null, 1f, 0.45f);
        // 3) 번쩍: 계산대를 넘어 몸을 내밀고 있다 (쿵)
        var near = eye + dir * Mathf.Min(0.95f, d0 * 0.6f);
        RevealPose(r, eye, 80f, lean1, near, 0.02f, true);
        RevealEyes(r, eye, 1f);
        ScareSound(near, CatchHitClip(), 0.9f, 1f, 12f);
        if (lights) SetLights(0.42f);
        yield return RevealHold(r, eye, 82f, lean1, near, 1f, hold);
        if (lights) SetLights(0.02f);
        yield return RevealHold(r, eye, 82f, lean1, near, 1f, 0.3f);
        // 4) 번쩍: 얼굴이 눈앞에 (비명, 화면이 흔들린다)
        var close = eye + dir * 0.34f + Vector3.up * -0.015f;
        RevealPose(r, eye, 86f, lean2, close, 0.02f, true);
        RevealEyes(r, eye, 1f);
        ScareSound(close, LungeShriekClip(), 1f, 1f, 12f).spatialBlend = 0.6f;
        if (cc != null) cc.shake = 2.6f;
        if (lights) SetLights(0.45f);
        yield return RevealHold(r, eye, 86f, lean2, close, 1f, hold + 0.03f);
        // 5) 암전: 눈도 꺼지고, 불이 들어오면 아무도 없다
        if (lights) SetLights(0f);
        yield return RevealHold(r, eye, 86f, lean2, close, 1f, 0.15f);
        RevealGone(r);
        yield return new WaitForSeconds(0.6f);
        yield return RevealLightsBack(lights);
    }

    IEnumerator RevealEyesInDark(RevealRig r, Camera cam, bool lights, bool inside)
    {
        var eye = cam.transform.position;
        var dir = (r.Face - eye).normalized;
        float d0 = Vector3.Distance(eye, r.Face);
        float t = 0f, roll = 0f;
        // 1) 노려본다. 고개가 천천히 기울고 눈이 희게 뜬다
        while (t < 1.1f && r.fig != null)
        {
            float dt = Time.deltaTime;
            t += dt;
            if (t > 0.35f) { RevealBuzz(eye, lights); RevealFlicker(lights, 0.45f, 0.8f); }
            roll = Mathf.Lerp(0f, 14f, Mathf.SmoothStep(0f, 1f, t / 1.1f));
            RevealShade(r, Mathf.Lerp(1f, 0.5f, Mathf.InverseLerp(0.6f, 1.1f, t)));
            RevealPose(r, eye, roll, 0f, null, dt, false);
            RevealEyes(r, eye, Mathf.InverseLerp(0.6f, 1.1f, t));
            yield return null;
        }
        if (r.fig == null) yield break;
        // 2) 불이 꺼진다. 눈만 남아 쿵, 쿵, 쿵 다가온다
        RevealDark(eye, lights);
        if (lights) SetLights(0f);
        RevealShade(r, 0.12f);
        yield return RevealHold(r, eye, roll, 0f, null, 1f, 0.55f);
        // 눈 두 점이 한 줄로만 다가오면 크기만 바뀌어 잘 모른다: 뛸 때마다 옆으로도 자리를 옮긴다
        float[] dists = { Mathf.Min(1.25f, d0 * 0.68f), Mathf.Min(0.78f, d0 * 0.42f), 0.4f };
        float[] leans = { 14f, 26f, 32f };
        float[] side = { -0.24f, 0.15f, 0f }, rise = { -0.06f, 0.04f, -0.01f };
        if (inside) for (int i = 0; i < leans.Length; i++) leans[i] *= 0.5f;
        var camRight = cam.transform.right;
        Vector3 at = r.Face;
        for (int i = 0; i < dists.Length && r.fig != null; i++)
        {
            at = eye + dir * dists[i] + camRight * side[i] + Vector3.up * rise[i];
            roll += 6f;
            RevealPose(r, eye, roll, leans[i], at, 0.02f, true);
            var s = ScareSound(at, CeilingThud(), 0.75f + 0.1f * i, 1f, 14f);
            s.pitch = 0.78f - 0.04f * i;
            yield return RevealHold(r, eye, roll, leans[i], at, 1f, i < dists.Length - 1 ? 0.48f : 0.2f);
        }
        if (r.fig == null) yield break;
        // 3) 귓가의 숨. 고개가 더 기운다
        var breathAt = eye + cam.transform.right * 0.22f + cam.transform.forward * 0.1f;
        var breath = ScareSound(breathAt, BreathClip(), 0.85f, 0.5f, 5f);
        breath.pitch = 0.86f;
        breath.spatialBlend = 0.75f;
        for (float k = 0f; k < 0.9f && r.fig != null; k += Time.deltaTime)
        {
            RevealPose(r, eye, roll + 18f * (k / 0.9f), leans[leans.Length - 1], at, Time.deltaTime, false);
            RevealEyes(r, eye, 1f);
            yield return null;
        }
        // 4) 눈이 꺼지고 조용하다. 불이 들어오면 아무도 없다
        RevealGone(r);
        if (breath != null) Destroy(breath.gameObject);
        yield return new WaitForSeconds(0.45f);
        yield return RevealLightsBack(lights);
    }

    IEnumerator RevealSlide(RevealRig r, Camera cam, bool lights, CounterCamera cc)
    {
        var eye = cam.transform.position;
        float t = 0f, roll = 0f, rollTo = 0f;
        bool cracked = false;
        // 1) 노려보다가 고개가 뚜둑 꺾인다
        while (t < 0.9f && r.fig != null)
        {
            float dt = Time.deltaTime;
            t += dt;
            if (t > 0.3f) { RevealBuzz(eye, lights); RevealFlicker(lights, 0.45f, 0.8f); }
            if (!cracked && t > 0.55f) { cracked = true; rollTo = 26f; RevealCrackSound(r, 1f); }
            roll = Mathf.MoveTowards(roll, rollTo, dt * 380f);
            RevealShade(r, Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(0.55f, 0.9f, t)));
            RevealPose(r, eye, roll, 0f, null, dt, false);
            RevealEyes(r, eye, Mathf.InverseLerp(0.55f, 0.9f, t));
            yield return null;
        }
        if (r.fig == null) yield break;
        // 2) 걷지 않고 이쪽을 본 채 뒤로 미끄러진다 (갈수록 빠르게), 출입문 유리 바로 안쪽까지
        var from = r.fig.position;
        var to = new Vector3(0f, 0f, StoreLayout.FrontZ - 0.55f);
        const float glide = 1.35f;
        for (float k = 0f; k < glide && r.fig != null; k += Time.deltaTime)
        {
            float u = Mathf.Pow(k / glide, 2.2f);
            r.fig.position = Vector3.Lerp(from, to, u);
            RevealFlicker(lights, 0.25f, 0.7f);
            RevealPose(r, eye, roll, -5f, null, Time.deltaTime, false);
            RevealEyes(r, eye, 1f);
            yield return null;
        }
        if (r.fig == null) yield break;
        // 3) 유리에 쾅. 암전, 불이 들어오면 아무도 없고, 아무도 없는 문에서 딩동
        var door = new Vector3(0f, 1.4f, StoreLayout.FrontZ - 0.05f);
        ScareSound(door, GlassSlamClip(), 0.95f, 3f, 30f);
        if (cc != null) cc.shake = 0.8f;
        RevealDark(eye, lights);
        if (lights) SetLights(0f);
        yield return RevealHold(r, eye, roll, -5f, null, 1f, 0.2f);
        RevealGone(r);
        yield return new WaitForSeconds(0.4f);
        yield return RevealLightsBack(lights);
        yield return new WaitForSeconds(0.3f);
        if (chime != null) ScareSound(door, chime, 0.5f, 2f, 25f).pitch = 0.97f;
        yield return new WaitForSeconds(0.5f);
    }

    // ------------------------------------------------------------ 조용한 셋 (12-11)

    // 꿈쩍하지 않고 본다 → 입꼬리만 살짝 올라간다(평범한 미소) → 멈칫 → 천천히, 그러다 빨라지며 입이 귀밑까지 찢어지듯 벌어지고
    // 고개가 갸웃 기운다 → 소리 없이 어깨를 들썩이며 웃는다 → 웃은 채 돌아서 평소 걸음으로 나간다 (고개는 끝까지 나를 돌아본다).
    // 불도 소리도 그대로다. 숨만 멈추고 눈을 깜빡이지 않는다 (AlarmReveal 이 깜빡임을 껐다).
    // 12-12 (사용자: "웃는 모션이 너무 부자연스럽다. 확실하게 개선해 줘"): 예전에는 입 자리에 검은 초승달을 붙여 스티커처럼 보였고
    // 몸은 굳은 채 입만 늘어났다. 이제 웃음은 얼굴 자체에 그린다 (NightCharacter.shader _Grin, Tools/portraits/mouthtex.py):
    // 진짜 입술이 늘어나고 입꼬리·볼이 올라가며 턱이 내려가 이와 입속이 보인다. 턱은 모양 키로 조금 내려 옆에서 봐도 길어진다.
    IEnumerator RevealGrin(RevealRig r, Camera cam, CounterCamera cc)
    {
        var eye = cam.transform.position;
        float still = Random.Range(2.2f, 2.8f);
        for (float t = 0f; t < still && r.fig != null; t += Time.deltaTime)
        {
            RevealPose(r, eye, 0f, 0f, null, Time.deltaTime, false);
            yield return null;
        }
        if (r.fig == null) yield break;
        var face = GrinFace(r);
        var sticker = face == null ? MakeGrin(r) : null;   // 입 둘레 그림이 없는 얼굴만 예전 초승달
        System.Action<float> grin = g => { if (face != null) face.Set(g); else SetGrin(sticker, r.scale, g); };
        float tilt = Random.value < 0.5f ? 1f : -1f;   // 어느 쪽 어깨로 고개를 꺾을지
        // 입꼬리만 (0.8초): 평범한 미소처럼
        for (float t = 0f; t < 0.8f && r.fig != null; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.8f);
            grin(0.2f * k);
            RevealPose(r, eye, tilt * 2.5f * k, 0f, null, Time.deltaTime, false);
            yield return null;
        }
        if (r.fig == null) yield break;
        yield return RevealHold(r, eye, tilt * 2.5f, 0f, null, 0f, 0.6f);
        // 천천히, 그러다 빨라지며 (2.1초): 입이 찢어지고 고개가 옆으로 기울며 조금 숙인다 (눈은 치켜뜬 채 나를 본다)
        const float open = 2.1f;
        for (float t = 0f; t < open && r.fig != null; t += Time.deltaTime)
        {
            float k = t / open, e = k * k * (2.2f - 1.2f * k), s = Mathf.SmoothStep(0f, 1f, k);
            grin(Mathf.Lerp(0.2f, 1f, e));
            RevealPose(r, eye - Vector3.up * 0.35f * s, tilt * Mathf.Lerp(2.5f, 13f, s), 1.2f * s, null, Time.deltaTime, false);
            yield return null;
        }
        if (r.fig == null) yield break;
        grin(1f);
        // 소리 없이 웃는다 (1.4초): 숨이 끊어져 새어 나오며 어깨가 대여섯 번 들썩인다
        ScareSound(r.head.position, GiggleClip(), 0.55f, 0.6f, 6f).pitch = Random.Range(0.94f, 1.04f);
        float[] at = { 0.02f, 0.25f, 0.47f, 0.73f, 0.99f }, amp = { 1f, 0.92f, 0.8f, 0.62f, 0.45f };
        for (float t = 0f; t < 1.4f && r.fig != null; t += Time.deltaTime)
        {
            float h = 0f;
            for (int i = 0; i < at.Length; i++) { float d = (t - at[i]) / 0.055f; h += amp[i] * Mathf.Exp(-d * d); }
            RevealPose(r, eye - Vector3.up * (0.35f - 0.12f * h), tilt * (13f + 1.6f * h), 1.2f + 1.3f * h, null, Time.deltaTime, false);
            yield return null;
        }
        if (r.fig == null) yield break;
        yield return RevealHold(r, eye - Vector3.up * 0.35f, tilt * 13f, 1.2f, null, 0f, 0.9f);
        if (r.fig == null) yield break;
        // 웃은 채 돌아서서 걸어 나간다 (뛰지 않는다). 고개는 기운 채 끝까지 나를 돌아본다. 문을 나서면 끝: 글이 나오고 다음 손님을 받을 수 있다
        var walk = r.walk;
        var c = DetachRevealWalker(r);
        if (walk != null) { walk.lookAt = eye; walk.headRoll = tilt * 9f; }
        if (cc != null) cc.LookAt(0f, 0f);
        yield return FaceSlow(c.transform, doorOutside.position);
        if (c == null) yield break;
        StartCoroutine(WalkOut(c, Mathf.Clamp(Pace(c.transform) * 0.85f, 0.9f, 1.3f)));
        for (float g = Time.time + 14f; c != null && c.transform.position.z < StoreLayout.FrontZ + 0.3f && Time.time < g;) yield return null;
        if (walk != null) { walk.lookAt = null; walk.headRoll = 0f; }
    }

    // 놀라지도 않고 고개를 한 번 끄덕이고 나간다. 문을 나서면 CCTV 속 계산대 앞에 그 사람이 그대로 서서 CCTV 카메라를 올려다본다.
    // 모니터를 1초 넘게 보면 지직, 하고 없다. 안 보면 22초 뒤, 또는 다음 손님이 오면 그냥 없다 (손님 판단과 겹치지 않게).
    IEnumerator RevealCctvStay(RevealRig r, Camera cam)
    {
        var eye = cam.transform.position;
        for (float t = 0f; t < 1.2f && r.fig != null; t += Time.deltaTime)
        {
            RevealPose(r, eye, 0f, 0f, null, Time.deltaTime, false);
            yield return null;
        }
        // 끄덕: 시선을 아래로 내렸다가 올린다
        for (float t = 0f; t < 0.9f && r.fig != null; t += Time.deltaTime)
        {
            float nod = Mathf.Sin(Mathf.Clamp01(t / 0.9f) * Mathf.PI);
            RevealPose(r, eye + Vector3.down * 1.1f * nod, 0f, 0f, null, Time.deltaTime, false);
            yield return null;
        }
        if (r.fig == null) yield break;
        // CCTV 에 남길 사람: 계산대 앞, 지금 모습 그대로 (얼굴·옷 블록까지 옮긴다)
        Vector3 at = r.fig.position;
        var c = DetachRevealWalker(r);
        var stay = Instantiate(c, at, c.transform.rotation, storeRoot);
        stay.name = "AlarmCctvStay";
        stay.SetActive(false);
        CopyBlocks(c, stay);
        var look = StoreLayout.CctvCamera - at;
        look.y = 0f;
        stay.transform.rotation = Quaternion.LookRotation(look);
        var sw = stay.GetComponentInChildren<ProceduralWalk>();
        foreach (var col in stay.GetComponentsInChildren<Collider>()) Destroy(col);
        foreach (var rr in stay.GetComponentsInChildren<Renderer>()) { rr.gameObject.layer = OnlyCctvLayer; rr.shadowCastingMode = ShadowCastingMode.Off; }
        scareProps.Add(stay);

        yield return FaceSlow(c.transform, doorOutside.position);
        if (c == null) { Destroy(stay); yield break; }
        StartCoroutine(WalkOut(c, Mathf.Clamp(Pace(c.transform) * 0.9f, 0.9f, 1.4f)));
        for (float g = Time.time + 14f; c != null && c.transform.position.z < StoreLayout.FrontZ + 0.3f && Time.time < g;) yield return null;

        // 문을 나섰다: 여기서 끝 (글이 나온다). CCTV 속 사람은 따로 돈다
        if (cctvMonitor != null && !BellGhostOn && stay != null)
        {
            stay.SetActive(true);
            if (sw != null)
            {
                sw.enabled = false;
                sw.speed = 0f;
                sw.breath = 0.05f;
                sw.headRoll = 4f;
                sw.lookAt = StoreLayout.CctvCamera;
                sw.lookTarget = null;
                for (int i = 0; i < 6; i++) sw.Step(0.2f, Time.time);
            }
            BellGhostOn = true;
            scareRuns.Add(StartCoroutine(CctvStayWatch(stay)));
        }
        else if (stay != null) Destroy(stay);
    }

    IEnumerator CctvStayWatch(GameObject stay)
    {
        var cam = Camera.main;
        var mon = cctvMonitor.bounds.center;
        var hiss = ScareSound(mon, StaticClip(), 0.3f, 0.5f, 7f, true);
        yield return CctvStatic(0.25f, hiss);   // 한 번 지직: 모니터 쪽으로 눈이 가게
        BellGhostOn = true;                     // CctvStatic 이 되돌려 놓은 것을 다시
        if (hiss != null) hiss.volume = 0.12f;
        float seen = 0f;
        for (float end = Time.time + 22f; Time.time < end && stay != null && cam != null && customer == null && !patrolling && !outsideMode;)
        {
            seen = MonitorLooked(cam, mon) ? seen + Time.deltaTime : 0f;
            if (seen > 1.0f) { yield return CctvStatic(0.35f, hiss); break; }
            yield return null;
        }
        if (hiss != null) Destroy(hiss.gameObject);
        if (stay != null) Destroy(stay);
        scareProps.Remove(stay);
        BellGhostOn = false;
    }

    // 손 하나 까딱하지 않는데 호출벨이 띵… 띵… 띵. 불이 한 번 깜빡이면 없고, 빈 매장에서 한 번 더 띵.
    IEnumerator RevealRing(RevealRig r, Camera cam, bool lights)
    {
        var eye = cam.transform.position;
        float[] gaps = { 1.6f, 1.5f, 1.15f, 0.95f };
        for (int i = 0; i < gaps.Length && r.fig != null; i++)
        {
            for (float t = 0f; t < gaps[i] && r.fig != null; t += Time.deltaTime)
            {
                RevealPose(r, eye, i * 3f, 0f, null, Time.deltaTime, false);
                yield return null;
            }
            if (r.fig == null) yield break;
            if (i < gaps.Length - 1) CounterBell(1);
        }
        if (r.fig == null) yield break;
        // 불이 한 번 깜빡: 그 사이 없다
        RevealDark(eye, lights);
        if (lights) SetLights(0.02f);
        yield return new WaitForSeconds(0.22f);
        RevealGone(r);
        if (lights) SetLights(1f);
        yield return new WaitForSeconds(1.5f);
        CounterBell(1);
        yield return new WaitForSeconds(0.9f);
    }

    // 정체를 드러내던 손님을 평범하게 나가는 손님으로 돌린다: 걷기를 다시 켜고, 계산대 손님 자리를 비운다 (EndAlarmReveal 이 지우지 않게)
    GameObject DetachRevealWalker(RevealRig r)
    {
        var c = r.fig.gameObject;
        r.walk.headRoll = 0f;
        r.walk.breath = 1f;
        r.walk.lookAt = null;
        r.walk.lookTarget = null;
        r.walk.enabled = true;
        if (r.eyes != null) foreach (var e in r.eyes) if (e != null) Destroy(e.gameObject);
        r.eyes = null;
        if (customer == c) customer = null;
        leavers.Add(c);
        alarmRevealFig = null;
        alarmGrin = null;   // 웃음은 머리에 붙어 같이 나간다 (손님이 지워질 때 같이 지워진다)
        return c;
    }

    static void CopyBlocks(GameObject from, GameObject to)
    {
        var a = from.GetComponentsInChildren<Renderer>(true);
        var b = to.GetComponentsInChildren<Renderer>(true);
        var mb = new MaterialPropertyBlock();
        for (int i = 0; i < a.Length && i < b.Length; i++)
        {
            if (!a[i].HasPropertyBlock()) continue;
            a[i].GetPropertyBlock(mb);
            b[i].SetPropertyBlock(mb);
        }
    }

    // ---- 얼굴의 웃음 (NightCharacter.shader _Grin). 손님마다 몸 메시를 하나 복사해 턱을 내리는 모양 키를 단다 (손님과 함께 지운다)
    class GrinFaceRig
    {
        public SkinnedMeshRenderer skin;
        public int shape = -1;
        readonly MaterialPropertyBlock mb = new MaterialPropertyBlock();
        public void Set(float g)
        {
            if (skin == null) return;
            skin.GetPropertyBlock(mb);
            mb.SetFloat(GrinId, g);
            skin.SetPropertyBlock(mb);
            if (shape >= 0) skin.SetBlendShapeWeight(shape, Mathf.Clamp01(g) * 100f);
        }
    }
    static readonly int GrinId = Shader.PropertyToID("_Grin");

    GrinFaceRig GrinFace(RevealRig r)
    {
        SkinnedMeshRenderer body = null;
        if (r.skins != null) foreach (var sk in r.skins) if (sk != null && sk.name == "Body") body = sk;
        var mat = body != null ? body.sharedMaterial : null;
        if (mat == null || !mat.HasProperty("_MouthMap") || mat.GetTexture("_MouthMap") == null) return null;
        var rig = new GrinFaceRig { skin = body };
        var src = body.sharedMesh;
        if (src != null && src.isReadable && src.blendShapeCount == 0)
        {
            // 턱: 아랫입술 밑에서 턱 끝까지 5.5mm 내리고 조금 뒤로 (목·귀 뒤는 그대로)
            Vector4 m = mat.GetVector("_Mouth");
            float k = Mathf.Max(0.3f, m.w);
            var mesh = Instantiate(src);
            mesh.name = src.name + "_grin";
            var v = mesh.vertices;
            var d = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                float x = Mathf.Abs(v[i].x - m.x) / k, y = (v[i].y - m.y) / k, z = (v[i].z - m.z) / k;
                if (y > -0.004f || y < -0.15f || x > 0.09f || z < -0.09f) continue;
                float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.006f, -0.03f, y)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.085f, 0.05f, x))
                        * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.085f, -0.055f, z)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.10f, -0.14f, y)));
                d[i] = new Vector3(0f, -0.0055f, -0.0015f) * (k * w);
            }
            mesh.AddBlendShapeFrame("grin_jaw", 100f, d, null, null);
            body.sharedMesh = mesh;
            var owned = r.fig.GetComponent<OwnedAssets>() ?? r.fig.gameObject.AddComponent<OwnedAssets>();
            owned.Add(mesh);
            rig.shape = 0;
        }
        return rig;
    }

    // ---- 찢어진 웃음: 입 자리에 붙이는 초승달 (안은 검붉고 윗니가 보인다). 머리뼈에 붙어 같이 움직인다
    Transform alarmGrin;

    Transform MakeGrin(RevealRig r)
    {
        var ff = r.head.TransformDirection(r.fwd).normalized;
        var right = r.head.TransformDirection(r.right).normalized;
        var up = Vector3.Cross(ff, right).normalized;
        var g = new GameObject("AlarmGrin").transform;
        g.position = r.Face + ff * MouthDepth(r, ff, right, up) - up * 0.071f * r.scale;
        g.rotation = Quaternion.LookRotation(ff, up);
        g.SetParent(r.head, true);
        var owned = g.gameObject.AddComponent<OwnedAssets>();   // 손님과 함께 지워질 때 메시도
        for (int i = 0; i < 2; i++)
        {
            var part = new GameObject(i == 0 ? "Mouth" : "Teeth");
            part.transform.SetParent(g, false);
            part.layer = r.fig.gameObject.layer;
            part.AddComponent<MeshFilter>().sharedMesh = owned.Add(new Mesh { name = part.name });
            var mr = part.AddComponent<MeshRenderer>();
            mr.sharedMaterial = customerMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            var col = i == 0 ? new Color(0.06f, 0.012f, 0.016f) : new Color(0.80f, 0.76f, 0.66f);
            block.SetColor("_Color", col);
            block.SetColor("_BaseColor", col);
            mr.SetPropertyBlock(block);
        }
        alarmGrin = g;
        SetGrin(g, r.scale, 0f);
        return g;
    }

    // 입술 앞면의 깊이 (눈 앞면 r.Face 기준, ff 쪽 +): 얼굴 모델을 구워 입 자리(가운데, 눈 아래 7cm) 살갗의 가장 앞을 찾는다.
    // 얼굴마다 입이 눈보다 1~2cm 앞에 있다. 못 찾으면 1.2cm
    float MouthDepth(RevealRig r, Vector3 ff, Vector3 right, Vector3 up)
    {
        float best = float.NegativeInfinity, s = r.scale;
        var face = r.Face;
        var baked = new Mesh();
        if (r.skins != null)
            foreach (var skin in r.skins)
            {
                if (skin == null || skin.sharedMesh == null) continue;
                skin.BakeMesh(baked, true);
                var t = skin.transform;
                foreach (var v in baked.vertices)
                {
                    var d = t.position + t.rotation * v - face;
                    if (Mathf.Abs(Vector3.Dot(d, right)) > 0.012f * s) continue;
                    if (Mathf.Abs(Vector3.Dot(d, up) + 0.071f * s) > 0.009f * s) continue;
                    float z = Vector3.Dot(d, ff);
                    if (z > best && z < 0.06f * s) best = z;
                }
            }
        Destroy(baked);
        float depth = float.IsNegativeInfinity(best) ? 0.012f * s : Mathf.Clamp(best + 0.0015f * s, -0.01f * s, 0.04f * s);
        Debug.Log("[alarm] grin mouth depth " + (float.IsNegativeInfinity(best) ? "none" : (best / s).ToString("F3")) + " → " + (depth / s).ToString("F3"));
        return depth;
    }

    // k 0 → 1: 다문 입 너비에서 귀밑까지, 입꼬리가 올라가고 가운데가 벌어진다. 얼굴 곡면을 따라 입꼬리 쪽은 뒤로 휜다
    static void SetGrin(Transform g, float scale, float k)
    {
        if (g == null || g.childCount < 2) return;
        const int n = 28;
        float w = Mathf.Lerp(0.046f, 0.118f, k) * scale * 0.5f;     // 반 너비
        float lift = Mathf.Lerp(0.002f, 0.034f, k) * scale;          // 입꼬리가 올라간 높이
        float gape = Mathf.Lerp(0.0025f, 0.017f, k) * scale;         // 가운데가 벌어진 높이
        float teeth = gape * 0.42f;
        var mv = new Vector3[n * 2];
        var tv = new Vector3[n * 2];
        for (int i = 0; i < n; i++)
        {
            float u = -1f + 2f * i / (n - 1);
            float x = u * w;
            float back = -(u * u) * Mathf.Lerp(0.01f, 0.024f, k) * scale;   // 볼 쪽으로 휜다
            float top = lift * Mathf.Pow(Mathf.Abs(u), 1.6f);
            float bottom = top - gape * (1f - u * u);
            mv[i] = new Vector3(x, top, back);
            mv[n + i] = new Vector3(x, bottom, back);
            float tu = Mathf.Clamp(u, -0.82f, 0.82f);
            float tt = lift * Mathf.Pow(Mathf.Abs(tu), 1.6f) - gape * 0.08f * (1f - tu * tu);
            tv[i] = new Vector3(tu * w, tt, back + 0.0008f * scale);
            tv[n + i] = new Vector3(tu * w, tt - teeth * (1f - tu * tu * 0.9f), back + 0.0008f * scale);
        }
        var tris = new int[(n - 1) * 6];
        for (int i = 0; i < n - 1; i++)
        {
            int o = i * 6;
            tris[o] = i; tris[o + 1] = n + i; tris[o + 2] = i + 1;   // 얼굴 앞(+z)에서 보아 시계 방향
            tris[o + 3] = i + 1; tris[o + 4] = n + i; tris[o + 5] = n + i + 1;
        }
        Fill(g.GetChild(0).GetComponent<MeshFilter>().sharedMesh, mv, tris);
        Fill(g.GetChild(1).GetComponent<MeshFilter>().sharedMesh, tv, tris);
    }

    static void Fill(Mesh m, Vector3[] v, int[] tris)
    {
        m.Clear();
        m.vertices = v;
        m.triangles = tris;
        var nrm = new Vector3[v.Length];
        for (int i = 0; i < nrm.Length; i++) nrm[i] = Vector3.forward;
        m.normals = nrm;
        m.RecalculateBounds();
    }

    // ------------------------------------------------------------ 도움

    // 한 프레임의 자세: 걷지 않고, 숨을 멈추고, eye 를 본다. lean 만큼 앞으로 기울고(계산대 너머로 몸을 내민다),
    // want 가 있으면 얼굴 앞면이 그 자리에 오게 몸을 옮긴다. snap 이면 몸의 방향도 한 번에 (불이 꺼진 사이).
    void RevealPose(RevealRig r, Vector3 eye, float roll, float lean, Vector3? want, float dt, bool snap)
    {
        if (r.fig == null) return;
        var flat = eye - r.fig.position;
        flat.y = 0f;
        if (flat.sqrMagnitude > 1e-4f)
        {
            var aim = Quaternion.LookRotation(flat) * Quaternion.Euler(lean, 0f, 0f);
            r.fig.rotation = snap ? aim : Quaternion.Slerp(r.fig.rotation, aim, 1f - Mathf.Exp(-dt * 9f));
        }
        r.walk.speed = 0f;
        r.walk.breath = 0.05f;   // 숨을 멈춘다
        r.walk.lookAt = eye;
        r.walk.lookTarget = null;
        r.walk.headRoll = roll;
        r.walk.Step(snap ? 0.2f : dt, Time.time);
        if (want.HasValue) r.fig.position += want.Value - r.Face;
    }

    // 하얀 두 눈 (StoreWorld.Catch.cs 와 같은 자리). 멀수록 조금 크게 (계산대 너머 1.9m 에서도 두 점으로 보이게)
    void RevealEyes(RevealRig r, Vector3 eye, float glow)
    {
        if (r.eyes == null || r.fig == null) return;
        var ff = r.head.TransformDirection(r.fwd).normalized;
        var right = r.head.TransformDirection(r.right).normalized;
        var mid = r.Face + ff * 0.002f * r.scale;
        float size = 0.0065f * r.scale * Mathf.Clamp(Vector3.Distance(eye, mid) / 0.6f, 1f, 2.2f) * Mathf.Clamp01(glow);
        float parent = Mathf.Max(1e-4f, r.fig.lossyScale.x);
        for (int i = 0; i < 2; i++)
        {
            if (r.eyes[i] == null) continue;
            var g = mid + (i == 0 ? -right : right) * 0.032f * r.scale;
            r.eyes[i].position = g + (eye - g).normalized * 0.02f * r.scale;   // 고개가 꺾이면 안쪽 눈이 광대 뒤로 숨는다: 내 쪽으로 당긴다
            r.eyes[i].localScale = Vector3.one * size / parent;
        }
    }

    // 몸 전체의 밝기 (1 그대로 ~ 0 새카맣게). 같은 모델을 여러 손님이 쓰므로 재질 대신 손님마다의 블록에
    void RevealShade(RevealRig r, float k)
    {
        if (r.skins == null) return;
        var c = new Color(k, k, k, 1f);
        var mb = new MaterialPropertyBlock();
        foreach (var s in r.skins)
        {
            if (s == null) continue;
            s.GetPropertyBlock(mb);
            mb.SetColor("_BaseColor", c);
            s.SetPropertyBlock(mb);
        }
    }

    // 자세를 잡은 채 sec 초
    IEnumerator RevealHold(RevealRig r, Vector3 eye, float roll, float lean, Vector3? want, float glow, float sec)
    {
        for (float k = 0f; k < sec && r.fig != null; k += Time.deltaTime)
        {
            RevealPose(r, eye, roll, lean, want, Time.deltaTime, false);
            RevealEyes(r, eye, glow);
            yield return null;
        }
    }

    void RevealCrackSound(RevealRig r, float pitch)
    {
        var s = ScareSound(r.head.position, BoneCrackClip(), 0.95f, 1f, 12f);
        s.pitch = pitch * Random.Range(0.96f, 1.04f);
    }

    // 형광등 안정기가 지지직 (한 번만 켠다)
    void RevealBuzz(Vector3 eye, bool lights)
    {
        if (!lights || alarmRevealLoop != null) return;
        alarmRevealLoop = ScareSound(eye + Vector3.up * 1.1f + Vector3.forward * 1.2f, BallastBuzzClip(), 0.5f, 2f, 16f, true);
        scareProps.Remove(alarmRevealLoop.gameObject);   // 여기서 치운다
    }

    void RevealFlicker(bool lights, float low, float high)
    {
        if (!lights || Time.time < revealFlickAt) return;
        bool dip = Random.value < 0.35f;
        SetLights(dip ? Random.Range(low * 0.5f, low) : Random.Range(low, high));
        revealFlickAt = Time.time + (dip ? Random.Range(0.04f, 0.09f) : Random.Range(0.12f, 0.32f));
    }

    // 뚝 꺼진다: 형광등이 '틱', 지지직 소리도 끊긴다
    void RevealDark(Vector3 eye, bool lights)
    {
        if (alarmRevealLoop != null) Destroy(alarmRevealLoop.gameObject);
        alarmRevealLoop = null;
        if (!lights) return;
        SetLights(0.02f);
        ScareSound(eye + Vector3.up * 1.2f + Vector3.forward * 1f, TubeTinkClip(), 0.55f, 2f, 16f).pitch = 0.8f;
    }

    // 어둠 속에서 없어진다: 손님도, 들어올 때 찍힌 발자국도 (다시 켜지면 바닥이 말라 있다)
    void RevealGone(RevealRig r)
    {
        if (r.eyes != null) foreach (var e in r.eyes) if (e != null) e.gameObject.SetActive(false);
        if (alarmRevealFig != null && customer == alarmRevealFig) ClearCustomer();
        else if (alarmRevealFig != null) Destroy(alarmRevealFig);
        alarmRevealFig = null;
        r.fig = null;
        ClearFootprints();
    }

    // 불이 돌아온다: 두어 번 떨다가 켜진다
    IEnumerator RevealLightsBack(bool lights)
    {
        if (!lights) yield break;
        SetLights(0.3f);
        yield return new WaitForSeconds(0.06f);
        SetLights(0.04f);
        yield return new WaitForSeconds(0.09f);
        SetLights(1f);
        yield return new WaitForSeconds(0.15f);
    }
}
