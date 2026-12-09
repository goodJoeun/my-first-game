using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 공포 연출 shadow_me, 3D 쪽 (12-09, PLAN_RELEASE 3-1 A. 규칙 RunRules.SetPieceStore, 진행 GameController.SetPiece.cs).
// StoreWorld.SetPiece.cs 와 같은 규칙: 판정 영역도 충돌체도 없고, 끝나면 남는 것이 없다 (EndScares 도 치운다).
// 오래 걸리는 일을 하는 동안(고개를 돌릴 수 없다) 일하는 자리에 비친 내 그림자 뒤로 그림자가 하나 더 다가와 선다. 바로 뒤에서 숨소리.
//  - 사람은 그림자만 있다 (ShadowCastingMode.ShadowsOnly): 내 자리에 나(CCTV 속 나와 같은 clerk 모델), 내 뒤 0.5m 어깨 너머(옆 0.4m)에
//    새카만 사람 하나. 내 눈에는 둘 다 그려지지 않고 그림자만 진다. 옆으로 비켜 서야 두 그림자가 따로 보인다 (0.24m 는 하나로 뭉쳤다).
//  - 빛: 매장 천장 등은 약한 점 조명(세기 1.6)이 여럿 겹친 것이라, 뒤쪽 등 하나에 그림자를 켜거나 그 자리에 같은 세기의 스포트를 두어도
//    일하는 자리(3~5m 앞)에 닿는 빛이 계산대 등의 몇 %라 그림자가 보이지 않았다 (12-09 봇 화면 두 번). 그래서 그림자 전용 스포트를
//    '일하는 자리 → 뒤 사람 머리' 줄을 뒤로 늘인 곳(머리에서 ShadowLightBack m, 천장 2.8m 아래)에 두고 그 줄로 비춘다: 뒤 사람 머리 그림자가
//    화면 가운데 조금 위, 내 그림자가 그 옆에 진다. 1초에 걸쳐 그 빛이 ShadowLightIntensity 까지 밝아지고 앞쪽 등들은 ShadowMeDim 배로
//    낮아진다 (등 뒤에서 빛이 커지며 그림자 둘이 짙어진다). 그동안 다른 것은 불을 건드리지 않는다 (darkScare).
//    조명을 켜고 끄거나 새로 만들지 않는다 (URP 조명 목록이 밀리면 그 프레임에 다른 등의 색이 칠해진다, Outside.cs FlashlightOff):
//    스포트는 이 연출이 있는 순찰을 시작할 때 만들어 세기 0.001·천장 속에 세워 두고(ShadowMePrepare) 옮겨 쓴다.
//    빛 자리가 매장 밖이거나 머리까지 가리는 것이 있으면 반대쪽 어깨로, 둘 다 안 되면 이번 일에서는 하지 않는다 (다음 일에서).
//  - 단계 2: 그 그림자가 고개를 내 그림자 어깨 옆으로 기울이고 손을 내 그림자 어깨에 얹는다. 일을 마쳐 돌아서는 순간 그 등이 한 번 깜빡인다.
//  - 일을 마치면 (ShadowMeEnd: 고개를 돌릴 수 있게 되는 그 프레임) 둘 다 치우고 조명을 원래대로 돌린다. 돌아보면 아무도 없다.
public partial class StoreWorld
{
    const float ShadowMeSide = 0.4f;       // 뒤 사람이 내 뒤에서 옆으로 비켜 선 거리 (어깨 너머. 0.24m 는 두 그림자가 하나로 뭉쳤다)
    const float ShadowMeFade = 1.0f;
    // 빛의 세기·앞쪽 등을 낮추는 배수·머리에서 빛까지 거리 (봇이 리플렉션으로 바꿔 비교한다)
    static float ShadowLightIntensity = 14f, ShadowMeDim = 0.4f, ShadowLightBack = 1.8f;
    Light shadowMeSpot;                    // 그림자 전용 스포트 (ShadowMePrepare 가 순찰 시작 때 만든다)
    Vector3 shadowMeLightAt, shadowMeAim;
    readonly List<int> shadowMeDimmed = new List<int>();
    Transform shadowMeMine, shadowMeOther;
    AudioSource shadowMeBreath;
    bool shadowMeOn;

    const float ShadowSpotOff = 0.001f;

    // 순찰을 시작할 때 (GameController.SetPieceBeginPatrol): 이번 순찰이 shadow_me 면 스포트를 미리 만들어 둔다 (아니면 치운다)
    public void ShadowMePrepare(bool on)
    {
        if (!on)
        {
            if (shadowMeSpot != null && !shadowMeOn) { Destroy(shadowMeSpot.gameObject); shadowMeSpot = null; }
            return;
        }
        if (shadowMeSpot != null || storeRoot == null) return;
        var go = new GameObject("ShadowMe_Spot");
        go.transform.SetParent(storeRoot, true);
        shadowMeSpot = go.AddComponent<Light>();
        shadowMeSpot.type = LightType.Spot;
        shadowMeSpot.spotAngle = 84f;
        shadowMeSpot.innerSpotAngle = 52f;
        shadowMeSpot.renderMode = LightRenderMode.ForcePixel;
        shadowMeSpot.shadows = LightShadows.Soft;   // 그림자 자리도 처음부터 잡아 둔다 (세기 0)
        shadowMeSpot.shadowResolution = LightShadowResolution.VeryHigh;
        shadowMeSpot.shadowBias = 0.02f;
        shadowMeSpot.shadowNormalBias = 0.25f;
        shadowMeSpot.shadowNearPlane = 0.1f;
        ParkShadowSpot();
    }

    // 쓰지 않을 때: 천장 속에서 위를 보고, 세기·그림자 0
    void ParkShadowSpot()
    {
        if (shadowMeSpot == null) return;
        shadowMeSpot.transform.SetPositionAndRotation(new Vector3(0f, StoreLayout.Height + 0.3f, 5f), Quaternion.LookRotation(Vector3.up));
        shadowMeSpot.intensity = ShadowSpotOff;
        shadowMeSpot.range = 0.2f;
        shadowMeSpot.shadowStrength = 0f;
    }

    // 지금 일하는 자리에 그림자를 드리울 수 있으면 시작한다 (아니면 false)
    public bool ShadowMe(int level)
    {
        var cam = Camera.main;
        if (cam == null || storeRoot == null || outsideMode || InWalkIn || shadowMeOn) return false;
        if (darkScare != 0 || flicker || blackout) return false;
        var eye = cam.transform.position;
        var fwd = cam.transform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) return false;
        fwd.Normalize();
        var right = Vector3.Cross(Vector3.up, fwd);
        var feet = new Vector3(eye.x, 0f, eye.z);
        // 일하는 자리: 화면 가운데가 닿는 곳. 머리 그림자는 그보다 조금 위(세운 면)에
        Vector3 work;
        if (!ShadowRayHit(eye, cam.transform.forward, 4.5f, out work)) return false;
        var aim = work + (work.y > 0.2f ? Vector3.up * 0.22f : fwd * 0.25f);
        if (!ScareSeen(aim + (eye - aim).normalized * 0.05f)) return false;
        // 어깨 너머 (화면 가운데에서 먼 쪽 어깨부터: 그림자가 가운데로 들어오게 빛이 반대쪽에서 온다)
        foreach (float side in new[] { 1f, -1f })
        {
            var other = feet - fwd * 0.45f + right * side * ShadowMeSide;
            if (!StandClear(other)) continue;
            var head = other + Vector3.up * 1.62f;
            var back = (head - aim).normalized;
            float d = ShadowLightBack;
            if (back.y > 0.01f) d = Mathf.Min(d, (2.8f - head.y) / back.y);
            if (d < 0.7f) continue;
            var lp = head + back * d;
            if (Mathf.Abs(lp.x) > StoreLayout.HalfWidth - 0.15f || lp.z < StoreLayout.BackZ + 0.15f || lp.z > StoreLayout.FrontZ - 0.15f) continue;
            Vector3 _;
            if (ShadowRayHit(lp, -back, d - 0.2f, out _)) continue;   // 빛과 머리 사이가 막혔다
            Run(ShadowMeRun(feet, fwd, other, lp, aim, work, level));
            LastScareNote = "shadow_me light=" + lp.ToString("F2") + " aim=" + aim.ToString("F2") + " side=" + side;
            return true;
        }
        return false;
    }

    // from 에서 dir 로 가다 처음 닿는 곳 (나·트리거는 빼고)
    bool ShadowRayHit(Vector3 from, Vector3 dir, float maxD, out Vector3 point)
    {
        point = Vector3.zero;
        float near = float.MaxValue;
        foreach (var h in Physics.RaycastAll(from, dir, Mathf.Max(0.01f, maxD), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (h.collider != walker && h.distance < near) { near = h.distance; point = h.point; }
        return near < float.MaxValue;
    }

    static void ShadowsOnly(Transform root)
    {
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            var sk = r as SkinnedMeshRenderer;
            if (sk != null) sk.updateWhenOffscreen = true;   // 내 눈에 안 보여도 그림자 자세는 따라온다
        }
    }

    IEnumerator ShadowMeRun(Vector3 feet, Vector3 fwd, Vector3 other, Vector3 lp, Vector3 aim, Vector3 work, int level)
    {
        shadowMeOn = true;
        darkScare = 1;   // 그동안 다른 것은 불을 건드리지 않는다
        var right = Vector3.Cross(Vector3.up, fwd);
        float side = Vector3.Dot(other - feet, right) > 0f ? 1f : -1f;
        ShadowMePrepare(true);   // 순찰 시작 때 만들어 두었다 (봇·검사로 도중에 걸었으면 지금)
        shadowMeLightAt = lp;
        shadowMeAim = aim;
        shadowMeSpot.transform.SetPositionAndRotation(lp, Quaternion.LookRotation(Vector3.Lerp(aim, work, 0.5f) - lp));
        shadowMeSpot.color = lights.Length > 1 && lights[1] != null ? lights[1].color : new Color(1f, 0.96f, 0.9f);
        shadowMeSpot.range = Vector3.Distance(lp, work) + 3f;
        shadowMeSpot.spotAngle = 72f;
        shadowMeSpot.innerSpotAngle = 40f;
        shadowMeSpot.intensity = ShadowSpotOff;
        shadowMeSpot.shadowStrength = 1f;
        // 앞쪽 등 (일하는 자리 5m 안, 계산대 등 포함): 천천히 낮춘다
        shadowMeDimmed.Clear();
        for (int j = 0; j <= StoreLayout.StoreLights.Length && j < lights.Length; j++)
            if (j != offLight && lights[j] != null && Flat(lights[j].transform.position, work) < 5f) shadowMeDimmed.Add(j);

        // 나: 일하는 쪽을 본다
        shadowMeMine = MeFigure(feet, feet + fwd * 3f + Vector3.up * 1.3f);
        ShadowsOnly(shadowMeMine);
        shadowMeMine.gameObject.SetActive(true);

        // 뒤 사람: 등 쪽 0.7m 더 뒤에서 다가와 내 어깨 너머에 선다
        var away = lp - other;
        away.y = 0f;
        away = away.sqrMagnitude > 0.01f ? away.normalized : -fwd;
        var from = other + away * 0.7f;
        if (!StandClear(from)) from = other + away * 0.3f;
        if (!StandClear(from)) from = other;
        var holder = new GameObject("Scare_Shadow").transform;
        holder.SetParent(storeRoot, true);
        scareProps.Add(holder.gameObject);
        var look = feet - other;
        look.y = 0f;
        if (look.sqrMagnitude < 0.01f) look = fwd;
        var fig = Figure(holder, from, Quaternion.LookRotation(look).eulerAngles.y, new Color(0.04f, 0.04f, 0.05f), ScareLayer);
        ShadowsOnly(holder);
        shadowMeOther = holder;
        var walk = fig.GetComponentInChildren<ProceduralWalk>(true);
        var myHead = feet + Vector3.up * 1.55f + fwd * 0.05f;
        var myShoulder = feet + Vector3.up * 1.42f + right * side * 0.17f;
        if (walk != null && level >= 2)
        {
            walk.speed = 0f;
            walk.breath = 0.3f;
            walk.lookAt = myHead + right * side * 0.05f;
            walk.enabled = true;
        }

        shadowMeBreath = ScareSound(other + Vector3.up * 1.55f, BreathClip(), 0f, 0.3f, 5f, true);
        if (shadowMeBreath != null) shadowMeBreath.spatialBlend = 0.9f;

        float t0 = Time.time;
        bool reached = false;
        while (shadowMeOn)
        {
            float t = Time.time - t0;
            float a = Mathf.SmoothStep(0f, 1f, t / ShadowMeFade);
            shadowMeSpot.intensity = Mathf.Max(ShadowSpotOff, ShadowLightIntensity * lightK * a);
            foreach (var j in shadowMeDimmed) lights[j].intensity = baseIntensity[j] * lightK * Mathf.Lerp(1f, ShadowMeDim, a);
            fig.position = Vector3.Lerp(from, other, Mathf.SmoothStep(0f, 1f, t / 1.15f));
            if (shadowMeBreath != null)
            {
                shadowMeBreath.volume = 0.55f * a;
                shadowMeBreath.transform.position = fig.position + Vector3.up * 1.55f;
            }
            // 단계 2: 다 와서 고개를 내 어깨 옆으로 기울이고 손을 내 어깨에
            if (level >= 2 && walk != null && t > 1.15f)
            {
                walk.stoop = Mathf.Lerp(0f, 16f, Mathf.Clamp01((t - 1.15f) / 0.6f));
                if (!reached) { walk.Reach(side > 0f, myShoulder, 0.45f); reached = true; }
            }
            yield return null;
        }
    }

    // 일을 마쳐 고개를 돌릴 수 있게 됐다: 같은 프레임에 치운다. 글은 GameController 가 일을 마친 뒤에 띄운다 (TakeSetPieceNote)
    public void ShadowMeEnd(int level)
    {
        if (!shadowMeOn) return;
        int behind = NearestStoreLight(shadowMeLightAt);
        EndShadowMe();
        if (level >= 2 && behind >= 0 && !GameSettings.ReduceFlash) Run(ShadowMeBlink(lights[behind]));
        setPieceNote = level >= 2
            ? Lang.T("…내 그림자 뒤에 선 그림자가 고개를 내 어깨 옆으로 기울이고, 손을 내 그림자 어깨에 얹었다. 어깨에는 아무것도 닿지 않았다. 돌아보니 아무도 없다.")
            : Lang.T("…일하는 동안 내 그림자 뒤로 그림자가 하나 더 다가와 섰다. 숨소리가 바로 뒤에서 났다. 돌아보니 아무도 없다.");
    }

    // 그 자리에서 가장 가까운 통로 천장 등 (lights 번호, 없으면 -1)
    int NearestStoreLight(Vector3 p)
    {
        int best = -1;
        float bd = float.MaxValue;
        for (int i = 1; i <= StoreLayout.StoreLights.Length && i < lights.Length; i++)
        {
            if (lights[i] == null || i == offLight) continue;
            float d = Flat(lights[i].transform.position, p);
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    // 돌아서는 순간 뒤쪽 등이 한 번 깜빡인다 (단계 2)
    IEnumerator ShadowMeBlink(Light l)
    {
        if (tubeTink == null) tubeTink = TubeTinkClip();
        float was = l.intensity;
        l.intensity = was * 0.04f;
        ScareSound(l.transform.position, tubeTink, 0.45f, 2f, 15f);
        yield return new WaitForSeconds(0.09f);
        if (l.intensity < was * 0.05f) l.intensity = was;   // 그사이 다른 것이 불을 바꿨으면 그대로 둔다
    }

    // 그림자 둘과 숨소리를 치우고 조명을 원래대로 (EndScares 도 부른다. 스포트는 세워 두기만: 다음 순찰 시작 때 ShadowMePrepare 가 치운다)
    void EndShadowMe()
    {
        if (!shadowMeOn) return;
        shadowMeOn = false;
        ParkShadowSpot();
        shadowMeDimmed.Clear();
        if (darkScare == 1) darkScare = 0;
        ApplyLights(lightK);   // 세기를 원래대로 (꺼진 형광등·형체 가까운 등도 다시 맞춘다)
        if (shadowMeMine != null) Destroy(shadowMeMine.gameObject);
        if (shadowMeOther != null) Destroy(shadowMeOther.gameObject);
        if (shadowMeBreath != null) Destroy(shadowMeBreath.gameObject);
        shadowMeMine = shadowMeOther = null;
        shadowMeBreath = null;
    }
}
