using System.Collections;
using UnityEngine;
using static SynthClips;

// 출근길에서 매장으로 오지 않고 배회한다 (12-13 사용자: "처음에 점장에게 안가고 주변만 배회한다").
// 막거나 재촉하는 글 대신, 길이 나를 매장 쪽으로 부른다. 시간은 가야 할 곳에 가까워지지 않는 동안만 흐른다 (천천히 와도 괜찮다).
//  - 1일차: 점장이 손을 흔들며 부르고(두 번), 그래도 오지 않으면 길을 건너 내 앞까지 와서 노트를 준다.
//    끝내 달아나면 노트를 계산대에 두고 간다 (Esc 로 건너뛴 것과 같다).
//  - 4·7일차: 매장에서 먼 가로등부터 하나씩 꺼진다. 마지막 하나(문 앞)만 남으면 발소리가 등 뒤로 따라온다.
public partial class StoreWorld
{
    const float CallFirst = 18f, CallSecond = 36f, CallCome = 54f, ChaseSec = 38f;
    const float LampFirst = 24f, LampEvery = 9f, StepsAgain = 22f;

    float wanderSec, wanderBest;
    int wanderStage;
    float[] lampSaved;
    bool managerCalling;

    public string CommuteCall { get; private set; }        // 점장이 부르는 말·혼잣말 (Lang 열쇠가 아니라 다 된 글)
    public bool CommuteCallManager { get; private set; }   // 점장의 말인가
    public float CommuteCallAt { get; private set; }
    public bool ManagerCame { get; private set; }          // 점장이 내 앞까지 걸어왔다 (첫 말이 다르다)
    public bool ManagerGaveUp { get; private set; }        // 노트를 계산대에 두고 갔다

    void WanderReset()
    {
        wanderSec = 0f;
        wanderBest = 999f;
        wanderStage = 0;
        managerCalling = false;
        CommuteCall = null;
        ManagerCame = ManagerGaveUp = false;
    }

    void Call(string text, bool manager)
    {
        CommuteCall = text;
        CommuteCallManager = manager;
        CommuteCallAt = GameTime.Now;
        Debug.Log("[commute] call " + wanderStage + " " + text);
    }

    // UpdateCommute 에서 (걷는 동안)
    void UpdateWander(Vector3 here)
    {
        if (CommuteIntroOn || !patrolInput) return;
        bool waiting = commuteManager != null && !managerMet;
        if (managerCalling && wanderStage >= 3) return;   // 걸어오는 중
        var goal = waiting ? Flat(commuteManager.position) : OutsideLayout.DoorFront;
        float dist = (goal - here).magnitude;
        if (dist < wanderBest - 1f)
        {
            wanderBest = dist;
            wanderSec = Mathf.Max(0f, wanderSec - 6f);
        }
        wanderSec += Time.deltaTime;
        if (commuteDay.manager)
        {
            if (!waiting) return;
            if (wanderStage == 0 && wanderSec > CallFirst) { wanderStage = 1; Call(Lang.T("(손을 흔든다) 알바님? 이쪽이에요."), true); commuteRoutines.Add(StartCoroutine(ManagerWaves())); }
            else if (wanderStage == 1 && wanderSec > CallSecond) { wanderStage = 2; Call(Lang.T("(더 크게 손을 흔든다) 여기요! 편의점 앞이요."), true); commuteRoutines.Add(StartCoroutine(ManagerWaves())); }
            else if (wanderStage == 2 && wanderSec > CallCome) { wanderStage = 3; Call(Lang.T("(이쪽으로 걸어온다)"), true); commuteRoutines.Add(StartCoroutine(ManagerComes())); }
            return;
        }
        // 4·7일차: 먼 가로등부터
        if (wanderSec < LampFirst + wanderStage * LampEvery) return;
        wanderStage++;
        if (LampOut())
        {
            if (wanderStage == 2) Call(Lang.T("불이 저쪽부터 꺼진다. 들어가자."), false);
            return;
        }
        wanderSec = LampFirst + wanderStage * LampEvery - StepsAgain;   // 더 끌 등이 없다: 이따금 발소리가 등 뒤까지
        StepsBehindMe();
    }

    // 켜진 가로등 가운데 문에서 가장 먼 것을 끈다. 문 앞 하나는 남긴다
    bool LampOut()
    {
        if (lampSaved == null || lampSaved.Length != streetLights.Count)
        {
            lampSaved = new float[streetLights.Count];
            for (int i = 0; i < lampSaved.Length; i++) lampSaved[i] = -1f;
        }
        int pick = -1, on = 0;
        float far = -1f;
        for (int i = 0; i < streetLights.Count; i++)
        {
            if (streetLights[i] == null || lampSaved[i] >= 0f) continue;
            on++;
            float d = (Flat(streetLights[i].transform.position) - OutsideLayout.DoorFront).magnitude;
            if (d > far) { far = d; pick = i; }
        }
        if (on <= 1 || pick < 0) return false;
        lampSaved[pick] = streetLights[pick].intensity;
        commuteRoutines.Add(StartCoroutine(LampDies(pick)));
        Debug.Log("[commute] lamp " + pick + " out");
        return true;
    }

    IEnumerator LampDies(int i)
    {
        var l = streetLights[i];
        float full = lampSaved[i];
        ScareSound(l.transform.position, TubeTinkClip(), 1f, 4f, 50f).pitch = 0.7f;
        for (int k = 0; k < 4; k++)
        {
            SetLamp(i, full * (k % 2 == 0 ? 0.12f : 0.7f));
            yield return new WaitForSeconds(Random.Range(0.05f, 0.16f));
        }
        SetLamp(i, FlashlightOff);
    }

    // 조명은 끄지 않고 세기만 낮춘다 (FlashlightOff 의 까닭과 같다)
    void SetLamp(int i, float intensity)
    {
        if (streetLights[i] != null) streetLights[i].intensity = intensity;
        var lamp = i < streetLamps.Count ? streetLamps[i] : null;
        if (lamp == null) return;
        var block = new MaterialPropertyBlock();
        if (intensity < 0.1f)
        {
            block.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.05f));
            block.SetColor("_EmissionColor", Color.black);
        }
        lamp.SetPropertyBlock(block);
    }

    // EndCommute 에서
    void WanderEnd()
    {
        if (lampSaved != null)
            for (int i = 0; i < lampSaved.Length && i < streetLights.Count; i++)
                if (lampSaved[i] >= 0f) SetLamp(i, lampSaved[i]);
        lampSaved = null;
        CommuteCall = null;
    }

    // ------------------------------------------------------------ 1일차: 점장

    IEnumerator ManagerWaves()
    {
        managerCalling = true;
        var m = commuteManager;
        var w = m != null ? m.GetComponentInChildren<ProceduralWalk>() : null;
        if (w != null && w.HasHands)
        {
            float tall = w.height > 0.5f ? w.height : 1.7f;
            for (float s = 0f; s < 3.4f && m != null && !managerMet; s += Time.deltaTime)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    w.lookAt = cam.transform.position;
                    Turn(m, (Flat(cam.transform.position) - Flat(m.position)).normalized * 0.5f);
                }
                float wave = Mathf.Sin(s * 8f) * 0.07f * Mathf.Clamp01(s / 0.3f);
                w.Reach(true, m.position + Vector3.up * (tall * 1.1f) - m.right * (0.36f + wave) + m.forward * 0.1f, 0.11f);
                yield return null;
            }
            if (m != null && !managerMet) FreeHand(w, true, 0.3f);
        }
        managerCalling = false;
    }

    // 내 앞까지 걸어온다. 나를 따라오다가, 끝내 따라잡지 못하면 노트를 두고 간다
    IEnumerator ManagerComes()
    {
        managerCalling = true;
        var m = commuteManager;
        var w = m != null ? m.GetComponentInChildren<ProceduralWalk>() : null;
        float pace = 0f, t = 0f;
        while (m != null && !managerMet)
        {
            var cam = Camera.main;
            if (cam == null) yield break;
            t += Time.deltaTime;
            var to = Flat(cam.transform.position) - Flat(m.position);
            if (w != null) w.lookAt = cam.transform.position;
            if (t > ChaseSec)
            {
                Call(Lang.T("(멈춰 선다) 노트는 계산대에 둘게요. 꼭 읽어요."), true);
                if (commuteNotebook != null) commuteNotebook.gameObject.SetActive(false);
                if (w != null) { w.Release(false); w.lookAt = null; }
                SetSpeed(m, 0f);
                ManagerGaveUp = managerMet = notebookTaken = true;
                wanderBest = 999f;
                yield return new WaitForSeconds(2.6f);
                if (m != null) yield return ManagerLeaves(m);
                yield break;
            }
            pace = Mathf.MoveTowards(pace, 1.55f, 1.5f * Time.deltaTime);
            StreetStep(m, to.normalized, pace);
            yield return null;
        }
        managerCalling = false;   // MeetDistance 안이면 UpdateCommute 가 말을 건다 (StartMeet → ManagerArrived)
    }

    // 길 건너 어두운 데까지 왔다: 멈춰 서고, 정류장 불빛이 얼굴에 닿는다 (문 앞이 아니라 DoorLight 가 없다)
    void ManagerArrived(Transform cam)
    {
        ManagerCame = true;
        SetSpeed(commuteManager, 0f);
        if (commuteManager.position.z < OutsideLayout.SidewalkFar) return;   // 매장 앞이면 밝다
        var go = new GameObject("Commute_MeetLight");
        go.transform.SetParent(transform, false);
        var mid = Vector3.Lerp(Flat(commuteManager.position), Flat(cam.position), 0.55f);
        go.transform.position = mid + Vector3.up * 2.5f + cam.right * 0.5f;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 4f;
        l.color = new Color(0.9f, 0.92f, 1f);
        l.intensity = 0f;
        l.shadows = LightShadows.None;
        commuteObjects.Add(go);
        commuteRoutines.Add(StartCoroutine(LightUp(l, 2.4f, 1.2f)));
    }

    IEnumerator LightUp(Light l, float to, float sec)
    {
        for (float t = 0f; t < sec && l != null; t += Time.deltaTime) { l.intensity = to * t / sec; yield return null; }
        while (l != null && commuteStage == CommuteStage.Meet) yield return null;
        for (float t = 0f; t < 2.5f && l != null; t += Time.deltaTime) { l.intensity = to * (1f - t / 2.5f); yield return null; }
        if (l != null) Destroy(l.gameObject);
    }

    // 길 위를 한 프레임 걷는다: 연석에서 높이를 맞추고, 가구·벽에 닿으면 옆으로 미끄러진다
    void StreetStep(Transform m, Vector3 dir, float pace)
    {
        SetSpeed(m, pace);
        Turn(m, dir);
        var p = m.position + dir * pace * Time.deltaTime;
        p += KeepOff(p, Vector3.Cross(Vector3.up, dir), p + Vector3.down * 5f, p + Vector3.down * 5f);
        p.y = Mathf.MoveTowards(m.position.y, FootGround(p), 0.5f * Time.deltaTime);
        m.position = p;
    }

    // 길 건너나 차도에 있으면 매장 앞 인도까지 먼저 (ManagerLeaves 앞에서)
    IEnumerator BackToSidewalk(Transform m)
    {
        var goal = new Vector3(Mathf.Clamp(m.position.x, -6f, 8f), 0f, 12.6f);
        float pace = 0f, t = 0f;
        while (m != null && m.position.z > OutsideLayout.SidewalkFar - 0.4f && t < 14f)
        {
            t += Time.deltaTime;
            pace = Mathf.MoveTowards(pace, 1.35f, 1.5f * Time.deltaTime);
            StreetStep(m, (goal - Flat(m.position)).normalized, pace);
            yield return null;
        }
    }
}
