using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static SynthClips;

// 신고한 사람 형체가 나에게 다가오다 서서히 사라진다 (12-12 사용자: "매장 안 사람 형체 이상현상을 신고하면 바로 사라지는 게 아니라,
// 나에게 다가오다가 서서히 사라지는 효과로").
//  - 통로에 서 있는 사람(standing_figure)과 창고 구석의 사람(storage_figure).
//  - 신고 판정 영역은 곧바로 치운다 (두 번 신고되지 않게). 형체만 따로 남겨:
//    고개가 먼저 나를 향하고 → 몸이 돌아서 → 굳은 걸음으로 다가온다 (선반에 막히면 그 앞에서 멈춘다, 0.9m 안으로는 오지 않는다).
//    다가오는 동안 몸이 점 무늬로 솎아지며 사라진다 (NightCharacter/NightHair 셰이더 _Fade). 그림자는 반쯤 사라지면 끈다.
//  - 순찰이 끝나면(EndPatrol) 남은 것은 바로 지운다.
public partial class StoreWorld
{
    readonly List<GameObject> fadingFigures = new List<GameObject>();
    static readonly int FadeId = Shader.PropertyToID("_Fade");

    static bool FadesOnReport(string kind) { return kind == "standing_figure" || kind == "storage_figure"; }

    // Report 에서 Deactivate 대신
    void DeactivateFading(string kind)
    {
        Anomaly a;
        if (!anomalies.TryGetValue(kind, out a)) return;
        GameObject holder = null;
        Transform fig = null;
        foreach (var go in a.spawned)
        {
            if (go == null) continue;
            var f = go.transform.Find("Figure");
            if (f != null) { holder = go; fig = f; break; }
        }
        if (holder != null) a.spawned.Remove(holder);
        Deactivate(kind);
        if (fig == null) return;
        fadingFigures.Add(holder);
        StartCoroutine(FigureFadeToMe(holder, fig));
    }

    // EndPatrol 에서
    void EndFadingFigures()
    {
        foreach (var go in fadingFigures) if (go != null) Destroy(go);
        fadingFigures.Clear();
    }

    IEnumerator FigureFadeToMe(GameObject holder, Transform fig)
    {
        var cam = Camera.main;
        var walk = fig.GetComponentInChildren<ProceduralWalk>();
        var rends = fig.GetComponentsInChildren<Renderer>();
        var mb = new MaterialPropertyBlock();
        System.Action<float> fade = k =>
        {
            foreach (var r in rends)
            {
                if (r == null) continue;
                r.GetPropertyBlock(mb);
                mb.SetFloat(FadeId, k);
                r.SetPropertyBlock(mb);
                if (k > 0.45f) r.shadowCastingMode = ShadowCastingMode.Off;
            }
        };
        if (walk != null) { walk.skin = null; walk.enabled = true; walk.speed = 0f; walk.breath = 0.05f; }   // 숨도 깜빡임도 없이
        const float total = 3.4f, fadeFrom = 1.2f;   // 12-12 봇: 0.7 초부터 흐려지면 1.9 초에 이미 반쯤 사라져 다가오는 것이 잘 안 보였다
        float yaw = fig.eulerAngles.y, pace = 0f, stepAt = 0.35f;
        bool breathed = false;
        for (float t = 0f; t < total && fig != null; t += Time.deltaTime)
        {
            var eye = cam != null ? cam.transform.position : fig.position + fig.forward * 3f + Vector3.up * 1.6f;
            var flat = eye - fig.position; flat.y = 0f;
            float dist = flat.magnitude;
            if (walk != null) { walk.lookAt = eye; walk.lookTarget = null; }
            // 고개가 먼저 돌고(0.35초 뒤부터) 몸이 따라 돈다
            if (t > 0.35f && dist > 0.05f)
            {
                float want = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw, want, Time.deltaTime * 140f);
                fig.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            // 몸이 나를 거의 보면 걷는다: 굳은 걸음 (보폭이 짧고 일정하다). 선반에 막히면 그 앞에서, 0.9m 안으로는 오지 않는다
            float face = Mathf.Abs(Mathf.DeltaAngle(yaw, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg));
            float room = dist - 0.9f;
            if (face < 25f && room > 0f && t > 0.6f)
            {
                var dir = flat / Mathf.Max(dist, 1e-4f);
                RaycastHit hit;
                if (Physics.SphereCast(fig.position + Vector3.up * 0.9f, 0.22f, dir, out hit, room + 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && (walker == null || hit.collider != walker))
                    room = Mathf.Min(room, hit.distance - 0.3f);
                pace = Mathf.MoveTowards(pace, room > 0.05f ? 0.95f : 0f, Time.deltaTime * 2.4f);
                fig.position += dir * Mathf.Min(Mathf.Max(room, 0f), pace * Time.deltaTime);
            }
            else pace = Mathf.MoveTowards(pace, 0f, Time.deltaTime * 3f);
            if (walk != null) walk.speed = pace;
            // 발소리: 맨발로 끌듯 낮게
            if (pace > 0.3f && t > stepAt) { stepAt = t + 0.62f; PlayFoot("shuffle", fig.position, 0.22f); }
            // 반쯤 사라질 무렵 바로 앞에서 숨을 한 번
            float k = Mathf.Clamp01((t - fadeFrom) / (total - fadeFrom));
            k = k * k * (3f - 2f * k);
            fade(k);
            if (!breathed && k > 0.4f) { breathed = true; ScareSound(fig.position + Vector3.up * 1.55f, BreathClip(), 0.32f, 0.6f, 5f).pitch = 0.9f; }
            yield return null;
        }
        fadingFigures.Remove(holder);
        if (holder != null) Destroy(holder);
    }
}
