using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 잡무를 하다가 놀라는 일, 바깥에서 매장 불이 꺼지는 일 (StoreWorld.Scares.cs 의 Scare() 가 부른다, RunRules.ScareChore·ScareOutside).
// 이상현상이 아니다: 신고할 것도, 남는 흔적도 없다 (수칙 R10·R11 에 "잠깐 그러고 마는 것은 신고하지 않는다").
//  shelf_spill    가까운 진열대에서 물건 몇 개가 우르르 쏟아진다 (물리로 떨어지고 구른다). 바닥에 멈춘 것은 안 보는 사이 없어진다.
//                 4일차부터는 건너편에서 밀어낸 듯 튀어나오고, 곤돌라 건너편 통로에서 질질 끄는 발소리가 난다.
//  flicker        매장 형광등이 다 함께 지지직거리며 깜빡이다 잠깐 꺼지고 돌아온다 (늘 꺼져 있는 형광등 하나 A01 과 다르다)
//                 5일차부터는 꺼져 있는 동안 바로 등 뒤에서 숨소리가 난다.
//  microwave      아무도 누르지 않은 전자레인지가 삑삑 눌리고 돌아간다
//  out_store_dark 바깥 순찰 중 매장 안 불이 한꺼번에 꺼졌다가 몇 초 뒤 깜빡이며 돌아온다.
//                 5일차부터는 돌아오며 깜빡이는 순간 유리문 바로 안쪽에 누가 서서 밖을 보고 있다 (불이 다 켜지면 없다).
// 떨어진 물건·잠깐 보인 사람은 Ignore Raycast 층에 둔다: 신고 조준(SphereCast)과 '보이는지' 검사에 걸리지 않는다.
public partial class StoreWorld
{
    static AudioClip goodsThud, ballastBuzz, keypadBeeps, breakerClunk, tubeTink;
    int darkScare;            // 1: 매장 안 깜빡임, 2: 바깥에서 본 매장 불 꺼짐 (그동안 다른 것은 불을 건드리지 않는다)
    readonly List<KeyValuePair<Renderer, int>> insideBaked = new List<KeyValuePair<Renderer, int>>();
    readonly List<UnityEngine.Rendering.LightProbeUsage> insideProbes = new List<UnityEngine.Rendering.LightProbeUsage>();
    bool insideBakedOff;
    const int ScareLayer = 2;   // Ignore Raycast

    static readonly string[] SpillGoods =
    {
        "sn_chip", "sn_corn", "sn_oni", "sn_swe", "sn_shr", "bx_cho", "bx_coo", "bx_pie", "bx_waf",
        "cup_kim", "cup_udon", "rb_kim", "rb_sea", "cn_cof", "cn_tuna", "cn_gra",
    };

    // ------------------------------------------------------------ 물건이 쏟아진다

    bool ScareShelfSpill(Vector3 eye)
    {
        if (InWalkIn || InStorage) return false;
        var cam = Camera.main;
        var f = cam.transform.forward; f.y = 0; f.Normalize();
        KeyValuePair<Vector3, Vector3> best = default(KeyValuePair<Vector3, Vector3>);
        float bestScore = -1f;
        foreach (var s in CanDropSpots())
        {
            float d = Flat(eye, s.Key);
            if (d < 1.3f || d > 4.8f || !FaceStocked(s.Key, s.Value)) continue;
            var to = s.Key - eye; to.y = 0; to.Normalize();
            // 등 뒤·옆일수록, 2~3m 일수록 좋다 (보던 일에서 고개를 돌리게)
            float score = (1.2f - Vector3.Dot(f, to)) + 0.6f - Mathf.Abs(d - 2.6f) * 0.25f + Random.value * 0.4f;
            if (score > bestScore) { bestScore = score; best = s; }
        }
        if (bestScore < 0f) return false;
        var edge = new Vector3(best.Key.x, 1.12f, best.Key.z);
        Run(ShelfSpill(edge, best.Value));
        LastScareNote = "shelf_spill d=" + Flat(eye, edge).ToString("F1") + " @" + edge.ToString("F1");
        return true;
    }

    // 그 자리 진열대 면에 상품이 있는가 (빈 진열대 이상현상으로 비운 면에서는 쏟아지지 않는다)
    bool FaceStocked(Vector3 spot, Vector3 outward)
    {
        int best = 0;
        for (int i = 1; i < StoreLayout.ShelfCenters.Length; i++)
            if (Mathf.Abs(StoreLayout.ShelfCenters[i].x - spot.x) < Mathf.Abs(StoreLayout.ShelfCenters[best].x - spot.x)) best = i;
        foreach (var r in ShelfFaceByKey(StoreLayout.ShelfNames[best] + "/" + (outward.x < 0 ? "N" : "P")))
            if (r != null && !r.enabled) return false;
        return true;
    }

    IEnumerator ShelfSpill(Vector3 edge, Vector3 outward)
    {
        var along = Vector3.Cross(Vector3.up, outward).normalized;
        // 먼저 선반 위에서 무언가 밀리는 소리
        var scrape = ScareSound(edge, FreezerSlideClip(), 0.4f, 1.2f, 14f);
        scrape.pitch = 1.45f;
        yield return new WaitForSeconds(0.32f);
        int n = Random.Range(4, 7);
        bool pushed = Day >= 4;
        var items = new List<Rigidbody>();
        float slide = Random.Range(-0.25f, 0.25f);
        for (int i = 0; i < n; i++)
        {
            var at = edge + outward * 0.09f + along * (slide + Random.Range(-0.22f, 0.22f)) + Vector3.up * Random.Range(0.02f, 0.14f);
            var rb = SpillGood(SpillGoods[Random.Range(0, SpillGoods.Length)], at);
            if (rb != null)
            {
                rb.linearVelocity = outward * (pushed ? Random.Range(1.6f, 2.3f) : Random.Range(0.5f, 1.25f)) + Vector3.up * Random.Range(0f, 0.5f) + along * Random.Range(-0.35f, 0.35f);
                rb.angularVelocity = Random.onUnitSphere * Random.Range(3f, 9f);
                items.Add(rb);
            }
            yield return new WaitForSeconds(i == 0 ? Random.Range(0.3f, 0.45f) : Random.Range(0.03f, 0.14f));
        }
        // 곤돌라 건너편 통로에서 누가 물러난다 (벽 진열대는 건너편이 없다)
        if (pushed)
        {
            int g = Mathf.Abs(edge.x - StoreLayout.ShelfCenters[1].x) < Mathf.Abs(edge.x - StoreLayout.ShelfCenters[2].x) ? 1 : 2;
            float cx = StoreLayout.ShelfCenters[g].x;
            if (Mathf.Abs(edge.x - cx) < StoreLayout.ShelfDepths[g])
            {
                var other = new Vector3(cx - outward.x * (StoreLayout.ShelfDepths[g] / 2f + 0.6f), 0f, edge.z);
                yield return new WaitForSeconds(0.5f);
                PlayFoot("shuffle", other, 0.5f);
                yield return new WaitForSeconds(0.62f);
                PlayFoot("shuffle", other + along * 0.55f, 0.42f);
            }
        }
        // 멈춘 것은 1.5초 넘게 안 보는 사이 없어진다 (바닥 깨끗함, R10)
        var unseen = new float[items.Count];
        float since = 0f;
        while (true)
        {
            bool any = false;
            since += Time.deltaTime;
            for (int i = 0; i < items.Count; i++)
            {
                var rb = items[i];
                if (rb == null) continue;
                any = true;
                bool still = since > 2f && (rb.IsSleeping() || rb.linearVelocity.sqrMagnitude < 0.01f);
                unseen[i] = still && !ScareSeen(rb.worldCenterOfMass) ? unseen[i] + Time.deltaTime : 0f;
                if (unseen[i] > 1.5f || rb.position.y < -2f) Destroy(rb.gameObject);
            }
            if (!any) yield break;
            yield return null;
        }
    }

    // 물리로 떨어질 상품 하나 (가운데가 피벗, 충돌체·부딪는 소리)
    Rigidbody SpillGood(string id, Vector3 at)
    {
        var root = new GameObject("Scare_Spill").transform;
        root.position = at;   // 돌리기 전에 크기를 잰다 (축에 맞춘 상자 = 상품의 상자)
        scareProps.Add(root.gameObject);
        var g = Good(root, id, Vector3.zero, Quaternion.identity);
        if (g == null) { Destroy(root.gameObject); return null; }
        foreach (var col in g.GetComponentsInChildren<Collider>(true)) Destroy(col);
        foreach (var r0 in g.GetComponentsInChildren<Rigidbody>(true)) Destroy(r0);
        var rs = g.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { Destroy(root.gameObject); return null; }
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        g.position -= b.center - root.position;
        var size = b.size;
        bool can = id.StartsWith("cn_");
        if (can)
        {
            var cc = root.gameObject.AddComponent<CapsuleCollider>();
            cc.radius = Mathf.Max(0.02f, Mathf.Min(size.x, size.z) / 2f);
            cc.height = Mathf.Max(cc.radius * 2f, size.y);
            cc.direction = 1;
        }
        else root.gameObject.AddComponent<BoxCollider>().size = Vector3.Max(size, Vector3.one * 0.03f);
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ScareLayer;
        root.rotation = Quaternion.Euler(Random.Range(-8f, 8f), Random.Range(0f, 360f), Random.Range(-8f, 8f));
        var rb = root.gameObject.AddComponent<Rigidbody>();
        rb.mass = can ? 0.35f : 0.18f;
        rb.linearDamping = 0.05f;
        rb.angularDamping = can ? 0.15f : 0.6f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var bump = root.gameObject.AddComponent<ScareBump>();
        if (goodsThud == null) goodsThud = Thud("goods_thud", 1, 0.3f, 120f, 1.5f, 1f);
        bump.clip = can ? CanHit() : goodsThud;
        bump.volume = can ? 0.85f : 0.8f;
        return rb;
    }

    // ------------------------------------------------------------ 형광등이 다 함께 깜빡인다

    bool ScareFlicker(Vector3 eye)
    {
        if (darkScare != 0 || flicker || blackout || outsideMode) return false;
        Run(FlickerScare(eye));
        LastScareNote = "flicker";
        return true;
    }

    IEnumerator FlickerScare(Vector3 eye)
    {
        darkScare = 1;
        if (ballastBuzz == null) ballastBuzz = BallastBuzzClip();
        if (tubeTink == null) tubeTink = TubeTinkClip();
        var above = new Vector3(eye.x, StoreLayout.Height - 0.1f, eye.z);
        if (InWalkIn) above.y = StoreLayout.WalkInHeight - 0.1f;
        if (InStorage) above = new Vector3(eye.x, StoreLayout.StorageHeight - 0.1f, eye.z);
        var buzz = ScareSound(above, ballastBuzz, 0.7f, 2.5f, 20f, true);
        // 지지직: 짧게 꺼졌다 켜졌다 (점점 길게 꺼진다)
        float end = Time.time + Random.Range(1.2f, 1.7f);
        while (Time.time < end)
        {
            float left = end - Time.time;
            bool off = Random.value < Mathf.Lerp(0.75f, 0.35f, left / 1.7f);
            SetLights(off ? Random.Range(0.02f, 0.12f) : Random.Range(0.55f, 1f));
            if (buzz != null) buzz.volume = off ? 0.25f : 0.75f;
            yield return new WaitForSeconds(off ? Random.Range(0.03f, 0.11f) : Random.Range(0.03f, 0.09f));
        }
        // 꺼진다 (안정기 소리도 뚝)
        SetLights(0f);
        if (buzz != null) Destroy(buzz.gameObject);
        float dark = Random.Range(0.9f, 1.4f);
        if (Day >= 5)
        {
            // 어둠 속, 바로 등 뒤에서 숨소리 (한 번 들이쉬고 내쉰다)
            dark += 1.2f;
            yield return new WaitForSeconds(0.25f);
            var cam = Camera.main;
            if (cam != null)
            {
                var s = ScareSound(cam.transform.position - cam.transform.forward * 0.45f + Vector3.up * 0.05f, BreathClip(), 0.65f, 0.35f, 5f);
                s.spatialBlend = 0.85f;
            }
            yield return new WaitForSeconds(dark - 0.25f);
        }
        else yield return new WaitForSeconds(dark);
        // 돌아온다: 두어 번 깜빡이며
        SetLights(1f);
        ScareSound(above, tubeTink, 0.5f, 2f, 16f);
        yield return new WaitForSeconds(0.06f);
        SetLights(0.05f);
        yield return new WaitForSeconds(0.14f);
        SetLights(1f);
        ScareSound(above, tubeTink, 0.4f, 2f, 16f).pitch = 1.12f;
        yield return new WaitForSeconds(0.05f);
        SetLights(0.3f);
        yield return new WaitForSeconds(0.05f);
        SetLights(1f);
        darkScare = 0;
    }

    // ------------------------------------------------------------ 전자레인지가 혼자 돈다

    bool ScareMicrowave(Vector3 eye)
    {
        if (outsideMode || InWalkIn || InStorage || (microwaveSource != null && microwaveSource.isPlaying)) return false;
        float d = Flat(eye, MicrowaveAt);
        if (d < 0.4f || d > 9f) return false;
        Run(MicrowaveScare());
        LastScareNote = "microwave d=" + d.ToString("F1");
        return true;
    }

    IEnumerator MicrowaveScare()
    {
        if (keypadBeeps == null) keypadBeeps = KeypadClip();
        ScareSound(MicrowaveAt, keypadBeeps, 0.7f, 1.5f, 16f).pitch = 1f;
        yield return new WaitForSeconds(keypadBeeps.length + 0.15f);
        RunMicrowave(Random.Range(4.5f, 6.5f));
    }

    // ------------------------------------------------------------ 바깥에서 본 매장 불이 꺼진다

    bool ScareStoreDark(Vector3 eye)
    {
        if (!outsideMode || darkScare != 0 || blackout) return false;
        var cam = Camera.main;
        var inside = new Vector3(Mathf.Clamp(eye.x, -4.5f, 4.5f), 1.6f, StoreLayout.FrontZ - 2f);
        var v = cam.WorldToViewportPoint(inside);
        float d = Vector3.Distance(eye, inside);
        if (eye.z < StoreLayout.FrontZ + 0.3f || d > 26f || v.z < 0.5f || v.x < 0.1f || v.x > 0.9f || v.y < 0.05f || v.y > 0.95f) return false;
        bool someone = Day >= 5 && d > 3.5f;
        Run(StoreDarkScare(eye, someone));
        LastScareNote = "out_store_dark d=" + d.ToString("F1") + (someone ? " someone" : "");
        return true;
    }

    IEnumerator StoreDarkScare(Vector3 eye, bool someone)
    {
        darkScare = 2;
        if (breakerClunk == null) breakerClunk = Thud("breaker_clunk", 1, 0.3f, 62f, 1.8f, 1f);
        if (tubeTink == null) tubeTink = TubeTinkClip();
        var center = new Vector3(0f, 2.2f, StoreLayout.FrontZ - 3f);
        ScareSound(center, breakerClunk, 1f, 4f, 45f);
        StoreLightsFromOutside(0f);
        // 유리문 바로 안쪽에 선 사람 (깜빡여 켜지는 순간에만 보인다)
        Transform who = null;
        if (someone)
        {
            float x = Mathf.Clamp(eye.x + Random.Range(-1.2f, 1.2f), -4.6f, 4.6f);
            var holder = new GameObject("Scare_StoreFigure").transform;
            scareProps.Add(holder.gameObject);
            who = Figure(holder, new Vector3(x, 0f, StoreLayout.FrontZ - 0.55f), 0f, new Color(0.05f, 0.05f, 0.06f), ScareLayer);
            who.gameObject.SetActive(false);
        }
        yield return new WaitForSeconds(Random.Range(3.4f, 4.8f));
        // 돌아온다: 켜졌다(사람) 꺼졌다 켜졌다(사람) 꺼졌다 … 켜진다(없다)
        float[] steps = { 0.07f, 0.28f, 0.1f, 0.45f };
        for (int i = 0; i < steps.Length; i++)
        {
            bool on = i % 2 == 0;
            StoreLightsFromOutside(on ? 1f : 0f);
            if (on) ScareSound(center, tubeTink, 0.45f, 3f, 30f);
            if (who != null) who.gameObject.SetActive(on);
            yield return new WaitForSeconds(steps[i]);
        }
        if (who != null) Destroy(who.parent.gameObject);
        StoreLightsFromOutside(1f);
        ScareSound(center, tubeTink, 0.4f, 3f, 30f).pitch = 1.1f;
        darkScare = 0;
    }

    // 바깥 순찰 중 매장 불만 끈다: 실시간 조명·형광등 막대에 더해, 매장 안 물체의 구운 빛(라이트맵)도 뺀다.
    // (SetLights 는 라이트맵을 통째로 바꿔서 바깥 인도·도로까지 어두워진다)
    void StoreLightsFromOutside(float k)
    {
        lightTarget = k; lightFromOutside = true;
        if (!GameSettings.ReduceFlash) ApplyOutsideLights(k);
    }

    void ApplyOutsideLights(float k)
    {
        lightK = k;
        for (int i = 0; i < lights.Length; i++) lights[i].intensity = baseIntensity[i] * k;
        for (int i = 0; i < lightTubes.Length; i++) TubeGlow(lightTubes[i], k);
        if (otherTubes != null) foreach (var r in otherTubes) TubeGlow(r, k);
        if (offLight > 0 && offLight < lights.Length && offLight < lightTubes.Length)
        {
            lights[offLight].intensity = 0f;
            TubeGlow(lightTubes[offLight], 0f);
        }
        ApplyStalkerDim();
        bool off = k < 0.5f;
        if (off == insideBakedOff) return;
        if (insideBaked.Count == 0 && storeRoot != null)
            foreach (var r in storeRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r.lightmapIndex < 0 || r.lightmapIndex >= 0xFFFE) continue;
                if (outsideRoot != null && r.transform.IsChildOf(outsideRoot)) continue;
                if (propsRoot != null && r.transform.IsChildOf(propsRoot)) continue;
                insideBaked.Add(new KeyValuePair<Renderer, int>(r, r.lightmapIndex));
                insideProbes.Add(r.lightProbeUsage);
            }
        insideBakedOff = off;
        for (int i = 0; i < insideBaked.Count; i++)
        {
            var r = insideBaked[i].Key;
            if (r == null) continue;
            r.lightmapIndex = off ? -1 : insideBaked[i].Value;
            r.lightProbeUsage = off ? UnityEngine.Rendering.LightProbeUsage.Off : insideProbes[i];
        }
    }

    // EndScares 에서: 불을 쥔 채 멈춘 것이 있으면 되돌린다
    void EndDarkScare()
    {
        if (darkScare == 0 || blackout) { darkScare = 0; return; }
        if (darkScare == 1) SetLights(1f);
        else StoreLightsFromOutside(1f);
        darkScare = 0;
    }

    // ------------------------------------------------------------ 합성음

    // 형광등 안정기가 지지직: 120Hz 윙윙 위에 거친 방전 딱딱이 (되풀이)
    static AudioClip BallastBuzzClip()
    {
        const int rate = 44100;
        var d = new float[rate];
        var rng = new System.Random(41);
        float crack = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float hum = Mathf.Sin(2 * Mathf.PI * 120f * t) * 0.35f + Mathf.Sin(2 * Mathf.PI * 240f * t) * 0.22f + Mathf.Sin(2 * Mathf.PI * 360f * t) * 0.12f;
            hum = Mathf.Clamp(hum * 2.2f, -0.6f, 0.6f);   // 찌그러진 윙윙
            if (rng.NextDouble() < 0.0012) crack = 1f;
            crack *= 0.993f;
            float n = ((float)rng.NextDouble() * 2f - 1f) * crack;
            d[i] = hum * 0.6f + n * 0.9f;
        }
        return MakeClip("ballast_buzz", d);
    }

    // 형광등이 들어오는 '팅'
    static AudioClip TubeTinkClip()
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.35f)];
        var rng = new System.Random(17);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            d[i] = Mathf.Sin(2 * Mathf.PI * 2950f * t) * Mathf.Exp(-t * 22f) * 0.6f
                 + Mathf.Sin(2 * Mathf.PI * 4410f * t) * Mathf.Exp(-t * 30f) * 0.3f
                 + ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 160f) * 0.5f;
        }
        return MakeClip("tube_tink", d);
    }

    // 전자레인지 단추 세 번 (삑 삑 삑) 과 시작 '삐-'
    static AudioClip KeypadClip()
    {
        const int rate = 44100;
        float[] at = { 0f, 0.22f, 0.41f, 0.78f };
        float[] len = { 0.07f, 0.07f, 0.07f, 0.32f };
        var d = new float[(int)(rate * 1.15f)];
        for (int k = 0; k < at.Length; k++)
        {
            int st = (int)(rate * at[k]);
            int n = (int)(rate * len[k]);
            for (int i = 0; i < n && st + i < d.Length; i++)
            {
                float t = i / (float)rate;
                float s = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 2730f * t)) * 0.4f;
                float env = Mathf.Clamp01(i / 120f) * Mathf.Clamp01((n - i) / 200f);
                d[st + i] = s * env;
            }
        }
        return MakeClip("keypad", d);
    }
}
