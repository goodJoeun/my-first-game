using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static SynthClips;

// 매장 잡무 중 다가오는 것 (JumpRules creeper, 12-15 사용자: "슬렌더맨 게임처럼, 시선을 돌리면 점점 가까워지는 귀신").
//  처음엔 먼 통로에 서 있고 고개가 한 번 그쪽으로 돌아간다 (무엇이 있는지는 알아야 무섭다).
//  보는 동안에는 움직이지 않는다. 눈을 떼면 CreepUnseenSec 뒤부터 한 번에 1.5m 쯤씩, 되도록 '돌아보면 보이는' 자리로 옮긴다.
//  잡무를 하는 동안은 고개를 못 돌리니 그동안에도 온다. 가까울수록 지직거리는 소리가 커지고 고개가 꺾인다.
//  한참 마주 보면(CreepStareSec) 불이 깜빡이고 없다. 조금 뒤 다시 먼 데 서 있다 (단계만큼). 할 일을 다 하면 물러간다.
//  바로 뒤까지 오면: 일하는 중이면 일을 마칠 때까지 기다렸다가, 고개가 홱 돌아가며 얼굴 (StoreWorld.Catch.cs 를 같이 쓴다).
// 등 뒤의 형체(stalker)와 다르다: 신고할 것도 위험도도 없고, 잡히면 순찰 시간을 잃는다. 팔이 무릎까지 내려온다.
public partial class StoreWorld
{
    Transform creeper;
    Transform creeperHead;
    AudioSource creeperHiss;
    readonly List<Transform> creeperEyes = new List<Transform>();
    float creeperUnseen, creeperSeen, creeperNextAt, creeperBackAt = -1f, creeperEndAt, creeperBehindAt = -1f;
    int creeperReturns;
    bool creeperMet, creeperCaught, creeperWarned;
    Coroutine creeperRun;

    const float CreepUnseenSec = 1.0f, CreepStepSec = 2.1f, CreepStareSec = 3.2f, CreepStep = 1.25f, CreepBehind = 1.0f, CreepMaxSec = 80f;

    // 다가오는 동안(물러가 있는 동안도) 다른 놀람·연출은 쉰다
    public bool CreeperActive { get { return creeper != null || creeperBackAt > 0f || creeperRun != null; } }
    public bool CreeperAimed { get { return creeper != null && creeperRun == null && CreeperInFront(); } }
    public bool CreeperHolds { get { return creeperRun != null || freezeHold; } }   // 몸이 굳은 동안도 (StoreWorld.JumpMore.cs)   // 얼굴이 들이닥친 동안: 고개·걸음은 내 것이 아니다
    public Vector3 CreeperAt { get { return creeper != null ? creeper.position : Vector3.zero; } }
    public bool TakeCreeperCatch() { bool c = creeperCaught; creeperCaught = false; return c; }

    bool CreeperInFront()
    {
        var cam = Camera.main;
        if (cam == null || !StalkerSeen(creeper.position)) return false;
        return Vector3.Angle(cam.transform.forward, creeper.position + Vector3.up * 1.4f - cam.transform.position) < 12f;
    }

    public bool BeginCreeper(int level)
    {
        EndCreeper();
        var cam = Camera.main;
        if (cam == null || !patrolling || outsideMode || InWalkIn || InStorage) return false;
        Vector3 at;
        if (!CreeperFar(cam, true, out at)) return false;
        creeperReturns = level;
        creeperEndAt = Time.time + CreepMaxSec;
        creeperMet = creeperWarned = false;
        SpawnCreeper(at, cam);
        LastScareNote = "creeper@" + level + " d=" + Flat(cam.transform.position, at).ToString("F1");
        return true;
    }

    void SpawnCreeper(Vector3 at, Camera cam)
    {
        var root = new GameObject("Scare_Creeper").transform;
        root.position = at;
        var fig = Figure(root, at, 0f, FigureDark, ScareLayer);
        foreach (var c in root.GetComponentsInChildren<Collider>(true)) Destroy(c);
        // 키가 조금 크고 팔이 무릎까지 온다
        fig.localScale = new Vector3(0.94f, 1.1f, 0.94f);
        foreach (var t in fig.GetComponentsInChildren<Transform>(true))
            if (t.name == "LowerArm_L" || t.name == "LowerArm_R" || t.name == "UpperArm_L" || t.name == "UpperArm_R") t.localScale = new Vector3(0.92f, 1.2f, 0.92f);
        creeper = root;
        creeperHead = FindBone(root, "Head");
        creeperEyes.Clear();
        creeperEyes.AddRange(GlintEyes(fig, 0.02f));
        creeperUnseen = creeperSeen = 0f;
        creeperBehindAt = -1f;
        creeperNextAt = Time.time + 1.2f;
        FaceCreeper(cam.transform.position, 0f);
        StalkerDimAt(at);
        creeperHiss = ScareSound(at + Vector3.up * 1.5f, StaticClip(), 0.05f, 1.2f, 16f, true);
        creeperHiss.pitch = 0.62f;
        creeperHiss.transform.SetParent(root, true);
        scareProps.Remove(creeperHiss.gameObject);
    }

    // 창백한 눈 두 점 (지름 size m): 새카만 얼굴에서 어디를 보는지 알아보게. 머리뼈에 붙어 같이 움직인다
    List<Transform> GlintEyes(Transform fig, float size)
    {
        var eyes = new List<Transform>();
        var head = FindBone(fig, "Head");
        var anchor = head != null ? FindBone(head, "FaceAnchor") : null;
        if (anchor == null || glowMaterial == null) return eyes;
        float k = anchor.lossyScale.x;
        var front = FaceFront(head, anchor, head.InverseTransformDirection(fig.forward), k, fig);
        for (int i = 0; i < 2; i++)
        {
            var g = Part(PrimitiveType.Sphere, fig, Vector3.zero, Vector3.one, glowMaterial, new Color(0.86f, 0.88f, 0.84f) * 1.35f).transform;
            g.gameObject.layer = ScareLayer;
            g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            g.position = front + fig.right * (i == 0 ? -0.032f : 0.032f) * k + fig.forward * 0.006f;
            g.SetParent(head, true);
            SetWorldSize(g, size);
            eyes.Add(g);
        }
        return eyes;
    }

    // 먼 자리: 4.4~8.5m, 지금은 안 보이지만 고개를 돌리면 트여 보이는 곳 (open). 없으면 가려진 곳이라도
    bool CreeperFar(Camera cam, bool open, out Vector3 at)
    {
        if (stalkerSpots.Count == 0) BuildStalkerSpots();
        var eye = cam.transform.position;
        var ok = new List<Vector3>();
        var dark = new List<Vector3>();
        foreach (var s in stalkerSpots)
        {
            float d = Flat(s, eye);
            if (d < 4.4f || d > 8.5f || StoreLayout.InWalkIn(s) || StalkerSeen(s)) continue;
            if (open && (!LineClear(eye, s + Vector3.up * 1.5f, 0.3f) || !LineClear(eye, s + Vector3.up * 0.45f, 0.3f))) continue;   // 몸까지 보이게
            var side = Vector3.Cross(Vector3.up, FlatDir(s - eye)) * 0.35f + Vector3.up * 1.05f;
            if (open && (!LineClear(eye, s + side, 0.3f) || !LineClear(eye, s - side + Vector3.up * 2.1f, 0.3f))) continue;   // 매대 끝에 반쯤 가리지 않게
            // 뒤가 깜깜한 앞유리면 새카만 몸이 묻힌다: 벽·냉장고·진열대가 뒤에 오는 자리를 먼저
            var dir = FlatDir(s - eye);
            float toGlass = dir.z > 0.05f ? (StoreLayout.FrontZ - s.z) / dir.z : 99f;
            var back = s + dir * Mathf.Max(0f, toGlass);
            if (toGlass < 9f && back.x > -6f && back.x < StoreLayout.FridgeFrontX) dark.Add(s); else ok.Add(s);
        }
        if (ok.Count == 0) ok = dark;
        ok.Sort((a, b) => Flat(a, eye).CompareTo(Flat(b, eye)));   // 가까운 쪽 셋 가운데: 멀면 무엇인지 안 보인다
        at = ok.Count > 0 ? ok[Random.Range(0, Mathf.Min(3, ok.Count))] : Vector3.zero;
        return ok.Count > 0;
    }

    void FaceCreeper(Vector3 me, float near)
    {
        var d = me - creeper.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.01f) creeper.rotation = Quaternion.LookRotation(d);
    }

    // 한 걸음 가까이: 나를 둘러싼 자리 가운데 지금 거리보다 CreepStep 쯤 가깝고, 안 보이고, 되도록 트인 곳
    bool CreepTo(Camera cam, float want)
    {
        var eye = cam.transform.position;
        var feet = new Vector3(eye.x, 0f, eye.z);
        float best = float.MaxValue;
        var at = Vector3.zero;
        var was = FlatDir(creeper.position - feet);
        for (int a = 0; a < 360; a += 12)
            for (int k = 0; k < 2; k++)
            {
                var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                float r = Mathf.Max(CreepBehind, want + k * 0.4f);
                var p = feet + dir * r;
                if (StoreLayout.InWalkIn(p) || StoreLayout.InStorage(p) || !SpotFree(p) || StalkerSeen(p)) continue;
                bool clear = LineClear(eye, p + Vector3.up * 1.5f, 0.25f);
                if (r < 3f && !clear) continue;
                float score = (clear ? 0f : 60f) + Vector3.Angle(was, dir) * 0.25f + k * 8f + Random.value * 12f;
                if (score < best) { best = score; at = p; }
            }
        if (best == float.MaxValue) return false;
        creeper.position = at;
        FaceCreeper(eye, 0f);
        StalkerDimAt(at);
        PlayFoot("shuffle", at, Mathf.Lerp(0.5f, 0.28f, Mathf.Clamp01(want / 8f)));
        return true;
    }

    static void SetWorldSize(Transform t, float size)
    {
        var p = t.parent != null ? t.parent.lossyScale : Vector3.one;
        t.localScale = new Vector3(size / p.x, size / p.y, size / p.z);
    }

    // 봇·로그용 거리
    public float CreeperDist { get { var cam = Camera.main; return creeper == null || cam == null ? -1f : Flat(cam.transform.position, creeper.position); } }

    // 신고서를 쓰느라 눈을 뗐다
    public void CreeperCloser()
    {
        var cam = Camera.main;
        if (creeper == null || cam == null) return;
        // 한순간 어두워진 사이에 옮긴다: 같은 쪽에서 곧장 (보고 있던 자리라 안 보이는 곳을 고를 수 없다)
        var eye = cam.transform.position;
        float d = Flat(eye, creeper.position);
        var to = FlatDir(creeper.position - eye);
        var p = new Vector3(eye.x, 0f, eye.z) + to * Mathf.Max(1.3f, d - 2.2f);
        if (SpotFree(p)) creeper.position = p;
        Run(CreeperBlink());
        creeperSeen = 0f;
        if (Flat(eye, creeper.position) < 1.6f) StartCatchCreeper(false);
    }

    IEnumerator CreeperBlink()
    {
        if (darkScare != 0) yield break;
        darkScare = 1;
        ScareSound(Camera.main.transform.position + Vector3.up, TubeTinkClip(), 0.5f, 1f, 12f);
        SetLights(0.04f);
        yield return new WaitForSeconds(0.16f);
        SetLights(1f);
        darkScare = 0;
    }

    // UpdatePatrol 에서
    void UpdateCreeper()
    {
        if (creeperRun != null) return;
        var cam = Camera.main;
        if (cam == null) return;
        if (creeper == null)
        {
            // 물러갔다가 다시
            if (creeperBackAt <= 0f || Time.time < creeperBackAt) return;
            if (Time.time > creeperEndAt || creeperReturns <= 0) { creeperBackAt = -1f; return; }
            Vector3 far;
            if (InWalkIn || InStorage || !CreeperFar(cam, true, out far)) return;
            creeperReturns--;
            creeperBackAt = -1f;
            SpawnCreeper(far, cam);
            LastScareNote = "creeper_back";
            return;
        }
        var eye = cam.transform.position;
        bool busy = !patrolInput && GazeHeld;   // 일하는 중 (고개를 못 돌린다)
        float d = Flat(eye, creeper.position);
        // 할 일을 다 했거나 너무 오래 끌었다: 안 보는 사이 없어진다
        if ((choreSpots.TrueForAll(s => s.done) || Time.time > creeperEndAt) && !StalkerSeen(creeper.position)) { CreeperLeave(false); jumpNote = Lang.T("통로에 서 있던 것이 없어졌다."); return; }

        // 처음 한 번은 고개가 그쪽으로 돌아간다
        if (!creeperMet && !busy)
        {
            creeperMet = true;
            var at = creeper.position;
            Gaze(() => creeper != null ? creeper.position + Vector3.up * 1.5f : at + Vector3.up * 1.5f, 1.1f);
            ScareSound(at + Vector3.up * 1.6f, BoneCrackClip(), 0.5f, 3f, 25f);
        }

        bool seen = StalkerSeen(creeper.position);
        float near = Mathf.Clamp01(1f - (d - 1.2f) / 6f);
        foreach (var g in creeperEyes) if (g != null) SetWorldSize(g, Mathf.Lerp(0.0085f, 0.02f, d / 9f));   // 멀어도 점으로 남게
        if (creeperHiss != null) creeperHiss.volume = Mathf.Lerp(0.04f, 0.5f, near * near) * (seen ? 1.35f : 0.8f);
        if (seen)
        {
            creeperUnseen = 0f;
            creeperSeen += Time.deltaTime;
            if (d < 3f) creeperWarned = true;
            creeperNextAt = Mathf.Max(creeperNextAt, Time.time + CreepUnseenSec);
            if (creeperHead != null)   // 마주 보는 동안 고개만 천천히 꺾인다
                creeperHead.localRotation *= Quaternion.Euler(0f, 0f, Time.deltaTime * Mathf.Lerp(3f, 11f, near) * (creeperSeen < 2.6f ? 1f : 0f));
            if (creeperSeen > CreepStareSec) { Run(CreeperBlink()); CreeperLeave(true); }
            return;
        }
        creeperSeen = Mathf.Max(0f, creeperSeen - Time.deltaTime * 2f);
        creeperUnseen += Time.deltaTime;
        if (InWalkIn || InStorage) return;   // 문간 밖에서 기다린다
        if (creeperBehindAt > 0f)
        {
            // 바로 뒤다. 일을 마치면 곧바로, 아니면 1.1초 뒤
            if (d > 2.4f) { creeperBehindAt = -1f; return; }
            if (busy) { creeperBehindAt = Time.time + 0.12f; return; }
            if (Time.time >= creeperBehindAt) StartCatchCreeper(true);
            return;
        }
        if (GazeLocked || creeperUnseen < CreepUnseenSec || Time.time < creeperNextAt) return;
        creeperNextAt = Time.time + CreepStepSec * Random.Range(0.85f, 1.2f);
        float want = d - CreepStep;
        if (want <= 1.5f && !creeperWarned)
        {
            // 처음 한 번은 바로 앞에서 기다린다: 돌아보면 코앞이다 (모르고 일만 하다 잡히면 억울하다). 3.5초 안 보면 온다
            creeperWarned = true;
            creeperNextAt = Time.time + 3.5f;
            if (CreepTo(cam, 1.9f)) LastScareNote = "creeper_wait d=" + CreeperDist.ToString("F1") + (busy ? " busy" : "");
            return;
        }
        if (want <= 1.5f)
        {
            if (!CreepTo(cam, CreepBehind)) { CreepTo(cam, 1.9f); return; }
            creeperBehindAt = Time.time + 1.1f;
            ScareSound(creeper.position + Vector3.up * 1.55f, BreathClip(), 0.75f, 0.4f, 5f);
            LastScareNote = "creeper_behind";
            return;
        }
        if (CreepTo(cam, want)) LastScareNote = "creeper_step d=" + CreeperDist.ToString("F1") + (busy ? " busy" : "");
    }

    void StartCatchCreeper(bool behind)
    {
        if (creeperRun != null || creeper == null) return;
        StopGaze();
        creeperRun = StartCoroutine(CatchCreeper(behind));
        LastScareNote = "creeper_catch";
    }

    IEnumerator CatchCreeper(bool behind)
    {
        var fig = creeper;
        creeper = null;
        foreach (var g in creeperEyes) if (g != null) Destroy(g.gameObject);
        creeperEyes.Clear();
        StalkerDimClear();
        if (creeperHiss != null) Destroy(creeperHiss.gameObject);
        audioSource.PlayOneShot(JumpHitClip(), 0.75f);   // 1·0.55 면 찢어졌다 (12-16 재평가)
        audioSource.PlayOneShot(LungeShriekClip(), 0.45f);
        Hush(3f);
        BeginCatchScene(fig, behind, CreeperStyle(Day));   // 날마다 다른 모습 (StoreWorld.Catch.cs)
        while (CatchScenePlaying) yield return null;
        EndCatchScene();
        creeperBackAt = -1f;
        creeperCaught = true;
        creeperRun = null;
    }

    void CreeperLeave(bool comeBack)
    {
        if (creeper != null) Destroy(creeper.gameObject);
        creeper = null;
        StalkerDimClear();
        creeperBackAt = comeBack && creeperReturns > 0 ? Time.time + Random.Range(7f, 13f) : -1f;
        if (comeBack && creeperBackAt < 0f) jumpNote = Lang.T("한참 마주 보자 불이 깜빡이고, 통로엔 아무도 없었다.");
    }

    // EndScares 에서
    void EndCreeper()
    {
        if (creeperRun != null) { StopCoroutine(creeperRun); EndCatchScene(); }
        creeperRun = null;
        if (creeper != null) { Destroy(creeper.gameObject); StalkerDimClear(); }
        creeper = null;
        creeperBackAt = creeperBehindAt = -1f;
        creeperCaught = false;
    }
}
