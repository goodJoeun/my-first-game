using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static SynthClips;

// 매장 덧 놀람 (JumpRules.InsideExtra, 12-16 사용자가 꼽은 여섯 가지 가운데 셋). 놀람처럼 이상현상이 아니다: 신고할 것도 위험도도 없고 남는 것도 없다.
//  neck_turn      통로에 등을 돌린 새카만 것. 보고 있으면 몸은 그대로인 채 목만 우두둑 우두둑 180도 돌아가 나를 보고 씨익 웃는다.
//                 불이 깜빡이면 없다 (2: 깜빡인 사이 그 모습 그대로 바로 앞에 와 있다)
//  rush_prints    발소리가 우다다 나며 맨발 자국이 엄청 빠르게 찍혀 나에게 달려와 코앞에서 멈춘다. 코앞에서 숨소리
//                 (2: 멈췄다가 내 둘레를 한 바퀴 돌아 등 뒤에서 멈춘다. 돌아보면 자국뿐이다)
//  freeze_behind  등 뒤에서 발소리와 숨소리. 돌아보려는데 몸이 안 움직인다(고개가 떨리며 조금씩). 겨우 돌아보면 아무도 없다.
//                 숨을 돌리고 다시 앞을 보면 바로 앞에 있다 (2: 앞으로도 몸이 천천히밖에 안 돌아가, 그것이 화면 안으로 미끄러져 들어온다)
//  (둘째 묶음 glass_lag·phone_front·silent_knob 은 StoreWorld.JumpMore2.cs)
public partial class StoreWorld
{
    readonly List<GameObject> jumpMore = new List<GameObject>();
    bool freezeHold;              // 몸이 굳었다: 고개·걸음은 내 것이 아니다 (CreeperHolds 로 GameController 에 알린다)

    // EndJump 에서
    void EndJumpMore()
    {
        foreach (var g in jumpMore) if (g != null) Destroy(g);
        jumpMore.Clear();
        freezeHold = false;
    }

    bool JumpMore(string kind, int level, Camera cam)
    {
        if (outsideMode || InWalkIn || InStorage || CreeperActive || catchRun != null) return false;
        switch (kind)
        {
            case "neck_turn": return NeckTurn(cam, level);
            case "rush_prints": return RushPrints(cam, level);
            case "freeze_behind": return FreezeBehind(cam, level);
        }
        return JumpMore2(kind, level, cam);   // StoreWorld.JumpMore2.cs
    }

    // ------------------------------------------------------------ 목이 돌아간다

    // 2.4~4.8m (웃는 입이 보일 만큼), 가리는 것 없이 몸 전체가 보이는 곳. 지금 보이지 않는 곳을 먼저 (소리를 듣고 돌아보면 거기 있다), 뒤가 깜깜한 유리가 아닌 곳
    bool NeckSpot(Camera cam, out Vector3 at)
    {
        if (stalkerSpots.Count == 0) BuildStalkerSpots();
        var eye = cam.transform.position;
        var fwd = FlatDir(cam.transform.forward);
        float best = float.MaxValue;
        at = Vector3.zero;
        int nd = 0, nl = 0, ns = 0;
        foreach (var s in stalkerSpots)
        {
            float d = Flat(s, eye);
            if (d < 2.4f || d > 4.8f || StoreLayout.InWalkIn(s) || StoreLayout.InStorage(s)) continue;
            nd++;
            if (!LineClear(eye, s + Vector3.up * 1.55f, 0.3f) || !LineClear(eye, s + Vector3.up * 0.6f, 0.3f)) continue;
            nl++;
            var side = Vector3.Cross(Vector3.up, FlatDir(s - eye)) * 0.25f;
            if (!LineClear(eye, s + side + Vector3.up * 1.1f, 0.3f) || !LineClear(eye, s - side + Vector3.up * 1.1f, 0.3f)) continue;
            ns++;
            var dir = FlatDir(s - eye);
            float toGlass = dir.z > 0.05f ? (StoreLayout.FrontZ - s.z) / dir.z : 99f;
            float score = Mathf.Abs(d - 3.2f) * 12f + Vector3.Angle(fwd, dir) * 0.15f + (StalkerSeen(s) ? 60f : 0f) + (toGlass < 9f ? 90f : 0f) + Random.value * 15f;
            if (score < best) { best = score; at = s; }
        }
        if (best == float.MaxValue) Debug.Log("[jump] neck_turn no spot: spots=" + stalkerSpots.Count + " dist=" + nd + " line=" + nl + " side=" + ns + " eye=" + eye.ToString("F1"));
        return best < float.MaxValue;
    }

    bool NeckTurn(Camera cam, int level)
    {
        Vector3 at;
        if (!NeckSpot(cam, out at)) return false;
        Run(NeckTurnRun(at, level));
        LastScareNote = "neck_turn@" + level + " d=" + Flat(cam.transform.position, at).ToString("F1");
        return true;
    }

    IEnumerator NeckTurnRun(Vector3 at, int level)
    {
        var cam = Camera.main;
        var me = cam.transform.position;
        var away = FlatDir(at - me);
        var fig = Figure(storeRoot, at, Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg, FigureDark, ScareLayer);   // 나에게 등을 보인다
        foreach (var c in fig.GetComponentsInChildren<Collider>(true)) Destroy(c);
        jumpMore.Add(fig.gameObject);
        var head = FindBone(fig, "Head");
        var neck = FindBone(fig, "Neck");
        var anchor = head != null ? FindBone(head, "FaceAnchor") : null;
        if (head == null || neck == null || anchor == null) { Destroy(fig.gameObject); yield break; }
        // 웃음과 눈은 얼굴(지금은 저쪽)에 미리 붙여 둔다: 머리가 돌면 같이 온다
        var rig = new RevealRig { fig = fig, head = head, anchor = anchor, scale = anchor.lossyScale.x, skins = fig.GetComponentsInChildren<SkinnedMeshRenderer>(true) };
        rig.fwd = head.InverseTransformDirection(fig.forward);
        rig.right = head.InverseTransformDirection(fig.right);
        var keepGrin = alarmGrin;
        var grin = MakeGrin(rig);
        alarmGrin = keepGrin;
        foreach (var r in grin.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = ScareLayer;
        var eyes = GlintEyes(fig, 0.016f);
        StalkerDimAt(at);
        var headAt = (System.Func<Vector3>)(() => head != null ? head.position + Vector3.up * 0.02f : at + Vector3.up * 1.6f);
        // 시선은 어깨에: 화면 가운데 조준점이 얼굴(웃는 입)을 가리지 않게
        var aimAt = (System.Func<Vector3>)(() => headAt() - Vector3.up * 0.3f);

        // 발 끄는 소리 하나. 돌아보면 등을 보이고 서 있다
        PlayFoot("shuffle", at, 0.55f);
        yield return new WaitForSeconds(0.5f);
        bool going = true;
        Gaze(aimAt, 1.2f, () => going, 16f);
        for (float w = 0f; w < 4f && !StalkerSeen(at); w += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(1.3f);

        // 목만 돈다: 우두둑, 멈칫, 우두둑. 몸은 그대로다 (목뼈 70°, 머리 110°)
        var neck0 = neck.localRotation;   // 부모 기준: 몸을 옮기거나 돌려도 같은 꺾임
        var head0 = head.localRotation;
        float[] stops = { 0f, 48f, 112f, 180f };
        float[] secs = { 0f, 0.55f, 0.75f, 0.65f };
        float[] pause = { 0f, 0.5f, 0.35f, 0f };
        float turned = 0f;
        System.Action<float> setTurn = a =>
        {
            if (neck == null || head == null) return;
            turned = a;
            float n = a * 70f / 180f;
            neck.rotation = Quaternion.AngleAxis(n, Vector3.up) * (neck.parent.rotation * neck0);
            head.rotation = Quaternion.AngleAxis(a - n, Vector3.up) * (neck.rotation * head0);
        };
        LastScareNote = "neck_turn_start@" + level;
        for (int i = 1; i < stops.Length && fig != null; i++)
        {
            ScareSound(headAt(), BoneCrackClip(), 0.85f, 1.5f, 18f).pitch = Random.Range(0.85f, 1.05f);
            for (float t = 0f; t < secs[i] && fig != null; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / secs[i]);
                setTurn(Mathf.Lerp(stops[i - 1], stops[i], k) + Mathf.Sin(t * 70f) * 1.2f * (1f - k));
                yield return null;
            }
            setTurn(stops[i]);
            yield return new WaitForSeconds(pause[i]);
        }
        LastScareNote = "neck_turn_face@" + level;
        // 나를 보고 천천히 씨익 웃는다
        yield return new WaitForSeconds(0.45f);
        var giggle = ScareSound(headAt(), GiggleClip(), 0.45f, 1.2f, 14f);
        giggle.pitch = 0.78f;
        for (float t = 0f; t < 1.3f && grin != null; t += Time.deltaTime)
        {
            SetGrin(grin, rig.scale * 1.2f, Mathf.SmoothStep(0f, 1f, t / 1.3f));   // 조금 크게: 몇 걸음 떨어져서도 보이게
            yield return null;
        }
        LastScareNote = "neck_turn_grin@" + level;
        yield return new WaitForSeconds(1.5f);

        // 불이 깜빡이면 없다 (2: 그 모습 그대로 바로 앞에)
        if (darkScare == 0 && !blackout)
        {
            darkScare = 1;
            ScareSound(me + Vector3.up, TubeTinkClip(), 0.5f, 1f, 12f);
            SetLights(0.03f);
            yield return new WaitForSeconds(GameSettings.ReduceFlash ? 0.45f : 0.22f);
            if (level >= 2 && fig != null && cam != null)
            {
                var eye = cam.transform.position;
                var look = FlatDir(cam.transform.forward);
                var near = new Vector3(eye.x, 0f, eye.z) + look * 1.05f;
                if (!SpotFree(near)) near = new Vector3(eye.x, 0f, eye.z) + look * 0.8f;
                fig.position = near;
                fig.rotation = Quaternion.LookRotation(look);   // 등은 여전히 나를 향하고, 얼굴만 이쪽
                setTurn(turned);
                StalkerDimClear();
                SetLights(1f);
                JumpHit(0.8f);
                LastScareNote = "neck_turn_near@" + level;
                yield return new WaitForSeconds(0.55f);
                SetLights(0.03f);
                yield return new WaitForSeconds(0.2f);
            }
            if (fig != null) Destroy(fig.gameObject);
            SetLights(1f);
            darkScare = 0;
        }
        else if (fig != null) Destroy(fig.gameObject);
        foreach (var e in eyes) if (e != null) Destroy(e.gameObject);
        StalkerDimClear();
        going = false;
        LetGo();
        jumpNote = level >= 2
            ? Lang.T("등을 돌린 채 목만 돌려 웃었다. 불이 깜빡이자 코앞에 그대로 서 있었다.")
            : Lang.T("등을 돌린 사람이 목만 뒤로 돌려 나를 보고 웃었다. 불이 깜빡이자 없었다.");
    }

    // ------------------------------------------------------------ 발자국이 달려온다

    // 나에게서 바닥이 가장 길게 트인 쪽 (4.5m 넘게). 진열대 사이 통로를 따라 온다
    bool PrintLane(Camera cam, out Vector3 from, out float len)
    {
        var eye = cam.transform.position;
        var feet = new Vector3(eye.x, 0f, eye.z);
        var fwd = FlatDir(cam.transform.forward);
        float best = float.MaxValue;
        from = Vector3.zero;
        len = 0f;
        for (int a = 0; a < 360; a += 10)
        {
            var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            float reach = 0f;
            for (float r = 1f; r <= 8f; r += 0.5f)
            {
                var p = feet + dir * r;
                if (StoreLayout.InWalkIn(p) || StoreLayout.InStorage(p) || !SpotFree(p) || !LineClear(eye, p + Vector3.up * 0.35f, 0.2f)) break;
                reach = r;
            }
            if (reach < 4.5f) continue;
            float l = Mathf.Min(reach, 7.5f);
            float score = Vector3.Angle(fwd, dir) * 0.35f - l * 6f + Random.value * 12f;   // 되도록 앞쪽, 길게
            if (score < best) { best = score; from = feet + dir * l; len = l; }
        }
        return len > 0f;
    }

    bool RushPrints(Camera cam, int level)
    {
        Vector3 from;
        float len;
        if (!PrintLane(cam, out from, out len)) return false;
        Run(RushPrintsRun(from, level));
        LastScareNote = "rush_prints@" + level + " len=" + len.ToString("F1");
        return true;
    }

    IEnumerator RushPrintsRun(Vector3 from, int level)
    {
        var cam = Camera.main;
        var eye = cam.transform.position;
        var feet = new Vector3(eye.x, 0f, eye.z);
        var root = new GameObject("Jump_RushPrints").transform;
        root.SetParent(storeRoot, true);
        jumpMore.Add(root.gameObject);
        var prints = new List<Renderer>();
        var last = from;
        bool going = true;
        // 저 끝에서 바닥을 치는 소리가 나고, 고개가 그쪽 바닥으로
        PlayFoot("sport", from, 0.6f);
        Gaze(() => last + Vector3.up * 0.15f, 0.6f, () => going, 18f);
        yield return new WaitForSeconds(0.75f);

        // 우다다다: 0.085초마다 한 발, 보폭 0.8m. 코앞(0.55m)에서 두 발을 모으고 멈춘다
        var dir = FlatDir(feet - from);
        var side = Vector3.Cross(Vector3.up, dir);
        float len = Flat(feet, from) - 0.55f;
        int n = Mathf.Max(5, Mathf.RoundToInt(len / 0.8f));
        bool left = true;
        LastScareNote = "rush_prints_run@" + level;
        JumpHit(0.55f);
        for (int i = 0; i <= n; i++)
        {
            var p = from + dir * (len * i / n);
            var at = p + side * (left ? -0.1f : 0.1f);
            prints.Add(Print(root, "bare", new Vector3(at.x, 0.0055f + (i % 4) * 0.0004f, at.z), dir, left, 1f).GetComponent<Renderer>());
            PlayFoot("sport", at, Mathf.Lerp(0.55f, 1f, (float)i / n));
            last = p;
            left = !left;
            yield return new WaitForSeconds(0.085f);
        }
        var stop = from + dir * len;
        {
            var at = stop + side * (left ? -0.1f : 0.1f);
            prints.Add(Print(root, "bare", new Vector3(at.x, 0.0062f, at.z), dir, left, 1f).GetComponent<Renderer>());
            PlayFoot("sport", at, 0.8f);
        }
        LastScareNote = "rush_prints_stop@" + level;
        // 코앞에서 멈췄다. 조용하다. 바로 앞에서 숨소리
        yield return new WaitForSeconds(1.1f);
        ScareSound(stop + Vector3.up * 1.55f, BreathClip(), 0.85f, 0.4f, 5f);
        yield return new WaitForSeconds(1.6f);

        if (level >= 2 && cam != null)
        {
            // 내 둘레를 한 바퀴 돌아 등 뒤에서 멈춘다
            var c = new Vector3(cam.transform.position.x, 0f, cam.transform.position.z);
            float a0 = Mathf.Atan2(stop.x - c.x, stop.z - c.z) * Mathf.Rad2Deg, spin = Random.value < 0.5f ? 1f : -1f;
            LastScareNote = "rush_prints_circle@" + level;
            const int m = 14;
            for (int i = 1; i <= m; i++)
            {
                float a = a0 + spin * 300f * i / m;   // 한 바퀴에 조금 모자라게, 등 뒤 조금 옆에서
                var p = c + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 0.7f;
                var tangent = Quaternion.Euler(0f, a + spin * 90f, 0f) * Vector3.forward;
                if (!SpotFree(p)) continue;
                prints.Add(Print(root, "bare", new Vector3(p.x, 0.0058f + (i % 3) * 0.0004f, p.z), tangent, i % 2 == 0, 1f).GetComponent<Renderer>());
                PlayFoot("sport", p, 0.85f);
                last = p;
                yield return new WaitForSeconds(0.075f);
            }
            yield return new WaitForSeconds(0.5f);
            ScareSound(last + Vector3.up * 1.55f, BreathClip(), 0.95f, 0.3f, 4f).pitch = 0.88f;
            yield return new WaitForSeconds(1.4f);
        }
        going = false;
        LetGo();
        yield return DryPrints(prints, 3.5f);
        if (root != null) Destroy(root.gameObject);
        jumpNote = level >= 2
            ? Lang.T("젖은 맨발 자국이 달려와 코앞에서 멈췄다가, 내 둘레를 돌아 등 뒤에서 멈췄다.")
            : Lang.T("젖은 맨발 자국이 엄청 빠르게 달려와 바로 코앞에서 멈췄다. 아무도 없었다.");
    }

    // ------------------------------------------------------------ 몸이 굳는다

    bool FreezeBehind(Camera cam, int level)
    {
        if (darkScare != 0 || blackout) return false;
        var eye = cam.transform.position;
        var fwd = FlatDir(cam.transform.forward);
        // 앞이 0.5m 넘게 트여 있어야 그것이 설 수 있다
        var front = new Vector3(eye.x, 0f, eye.z) + fwd * 0.6f;
        if (!SpotFree(front) || !LineClear(eye, front + Vector3.up * 1.5f, 0.1f)) return false;
        Run(FreezeRun(level));
        LastScareNote = "freeze_behind@" + level;
        return true;
    }

    IEnumerator FreezeRun(int level)
    {
        var cam = Camera.main;
        var eye = cam.transform.position;
        float yaw0 = patrolYaw, pitch0 = patrolPitch;
        var back = -FlatDir(cam.transform.forward);
        // 등 뒤에서 발 끄는 소리, 그리고 바로 뒤에서 숨소리. 몸이 굳는다
        PlayFoot("shuffle", eye + back * 1.6f, 0.5f);
        yield return new WaitForSeconds(0.7f);
        freezeHold = true;
        var breath = ScareSound(eye + back * 0.45f + Vector3.up * 0.05f, BreathClip(), 0.9f, 0.3f, 4f);
        breath.spatialBlend = 1f;
        var heart = ScareSound(eye, HeartClip(), 0.05f, 0.5f, 6f, true);
        heart.transform.SetParent(cam.transform, true);
        jumpMore.Add(heart.gameObject);
        Hush(14f);

        // 돌아보려 해도 안 된다: 고개가 떨리며 조금 갔다가 되돌아온다, 몇 번
        float[] tries = { 9f, 14f, 21f };
        LastScareNote = "freeze_stuck@" + level;
        for (int i = 0; i < tries.Length; i++)
        {
            float to = tries[i], sec = 0.9f;
            for (float t = 0f; t < sec; t += Time.deltaTime)
            {
                heart.volume = Mathf.Lerp(heart.volume, 0.55f, Time.deltaTime);
                float k = Mathf.Sin(Mathf.Clamp01(t / sec) * Mathf.PI);
                patrolYaw = yaw0 + to * k + Mathf.Sin(t * 53f) * 0.7f;
                patrolPitch = pitch0 + Mathf.Sin(t * 67f) * 0.4f;
                yield return null;
            }
            yield return new WaitForSeconds(0.25f);
        }
        // 겨우 조금씩 돈다: 멈칫멈칫 (가다 서다), 떨리며
        LastScareNote = "freeze_turning@" + level;
        float side = Random.value < 0.5f ? 1f : -1f, got = 0f;
        while (got < 178f)
        {
            float step = Random.Range(22f, 40f), sec = Random.Range(0.45f, 0.7f), from = got;
            for (float t = 0f; t < sec; t += Time.deltaTime)
            {
                got = Mathf.Min(178f, from + step * Mathf.SmoothStep(0f, 1f, t / sec));
                patrolYaw = yaw0 + side * got + Mathf.Sin(t * 53f) * 0.6f;
                patrolPitch = pitch0 + Mathf.Sin(t * 71f) * 0.35f;
                yield return null;
            }
            yield return new WaitForSeconds(Random.Range(0.12f, 0.3f));
        }
        patrolYaw = yaw0 + side * 180f;
        patrolPitch = pitch0;
        // 아무도 없다. 숨소리도 그쳤다. 심장이 천천히 가라앉는다
        if (breath != null) Destroy(breath.gameObject);
        LastScareNote = "freeze_empty@" + level;
        for (float t = 0f; t < 2.2f; t += Time.deltaTime) { heart.volume = Mathf.Lerp(heart.volume, 0.12f, Time.deltaTime * 1.5f); yield return null; }

        // 다시 앞으로. 거기 서 있다
        var feet = new Vector3(eye.x, 0f, eye.z);
        var fwd0 = Quaternion.Euler(0f, yaw0, 0f) * Vector3.forward;
        var fig = Figure(storeRoot, feet + fwd0 * 0.62f, yaw0 + 180f, FigureDark, ScareLayer);
        foreach (var c in fig.GetComponentsInChildren<Collider>(true)) Destroy(c);
        jumpMore.Add(fig.gameObject);
        var eyes = GlintEyes(fig, 0.009f);
        float back0 = patrolYaw, turn = level >= 2 ? 2.4f : 0.75f;
        LastScareNote = "freeze_return@" + level;
        bool hit = false;
        for (float t = 0f; t < turn; t += Time.deltaTime)
        {
            float k = level >= 2 ? Mathf.Clamp01(t / turn) : Mathf.SmoothStep(0f, 1f, t / turn);
            patrolYaw = Mathf.LerpAngle(back0, yaw0, k) + (level >= 2 ? Mathf.Sin(t * 53f) * 0.5f : 0f);
            if (!hit && Mathf.Abs(Mathf.DeltaAngle(patrolYaw, yaw0)) < (level >= 2 ? 40f : 25f)) { hit = true; JumpHit(level >= 2 ? 0.6f : 0.85f); }
            yield return null;
        }
        patrolYaw = yaw0;
        heart.volume = 0.7f;
        LastScareNote = "freeze_face@" + level;
        yield return new WaitForSeconds(level >= 2 ? 0.5f : 0.25f);
        // 얼굴이 들이닥친다 (다가오는 것의 정면 장면, StoreWorld.Catch.cs)
        foreach (var e in eyes) if (e != null) Destroy(e.gameObject);
        jumpMore.Remove(fig.gameObject);
        audioSource.PlayOneShot(LungeShriekClip(), 0.4f);
        BeginCatchScene(fig, false);   // 얼굴 그림 없이 새카만 머리와 흰 눈 (12-19: 다가오는 것의 얼굴·손 그림은 갖다 붙인 느낌이라 뺐다)
        while (CatchScenePlaying) yield return null;
        EndCatchScene();
        if (heart != null) Destroy(heart.gameObject);
        freezeHold = false;
        LetGo();
        jumpNote = level >= 2
            ? Lang.T("몸이 굳어 겨우 돌아봤다. 아무도 없었다. 앞으로 돌아서는 동안, 그것이 보였다.")
            : Lang.T("몸이 굳어 겨우 뒤를 돌아봤다. 아무도 없었다. 다시 앞을 보자, 바로 앞에 있었다.");
    }
}
