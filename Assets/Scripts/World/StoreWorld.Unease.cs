using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static SynthClips;

// 불쾌한 일상, 계산대 쪽 (UneaseRules.Counter, 12-13). 계산대 연출(StoreWorld.CounterPiece.cs)과 같은 틀에서 돈다:
// 손님이 나간 뒤 대화창을 내린 조용한 틈에 하나, 끝나면 한 줄. 귀신·형체는 나오지 않는다. 평범한 사람·물건·불이 그럴 리 없는 일을 한다.
//  point_fall · lights_wave · talk_beside · receipt_count (무엇인지는 UneaseRules 에)
// 모르는 손님은 이 회차에 나오지 않는 얼굴이다 (GameController.Unease.cs 가 UneaseVisitor 로 고른다). 물건을 사지 않고 판단할 것도 없다.
public partial class StoreWorld
{
    [System.NonSerialized] public EventData UneaseVisitor;                 // 이번에 올 모르는 손님 (모습만 쓴다)
    [System.NonSerialized] public int UneaseCameIn, UneaseWentOut;         // receipt_count: 집계표에 찍힐 수
    readonly List<Renderer> uneaseHidden = new List<Renderer>();           // 잠깐 감춘 진열 상품 (거둘 때 되돌린다)
    float[] lightRows;                                                     // lights_wave: 줄마다 켜진 정도 (출입문 쪽부터, 마지막은 계산대)

    // CounterPiece 의 default 에서
    IEnumerator UneaseCounter(string kind, int level)
    {
        switch (kind)
        {
            case "point_fall": return UneaseVisitor != null ? PointFall(level) : null;
            case "talk_beside": return UneaseVisitor != null ? TalkBeside(level) : null;
            case "lights_wave": return darkScare == 0 && !blackout ? LightsWave(level) : null;
            case "receipt_count": return ReceiptCount(level);
        }
        return null;
    }

    // EndScares 에서
    void EndUnease()
    {
        foreach (var r in uneaseHidden) if (r != null) r.enabled = true;
        uneaseHidden.Clear();
        lightRows = null;
        EndUneasePatrol();   // StoreWorld.UneasePatrol.cs
    }

    // ------------------------------------------------------------ 모르는 손님

    // 손님과 똑같이 만든다 (걸음새·발소리까지). crowd: 다른 손님이 비켜 가고, 순찰을 나가면 치운다 (leavers)
    GameObject SpawnVisitor(Vector3 at, bool crowd)
    {
        var e = UneaseVisitor;
        if (e == null || ModelFor(e) == null) return null;
        var c = BuildCustomer(e);
        c.name = "Unease_Visitor";
        c.transform.position = at;
        paces[c.transform] = Mathf.Clamp(PaceOf(e), 1.2f, 1.6f);
        walkerSteps[c.transform] = StepRole(e);
        foreach (var r in c.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = ShadowCastingMode.On;
            if (r.gameObject.layer == HiddenFromCctvLayer) r.gameObject.layer = 0;
        }
        if (crowd) leavers.Add(c);
        scareProps.Add(c);
        return c;
    }

    void DropVisitor(GameObject c)
    {
        if (c == null) return;
        leavers.Remove(c);
        modelWalkers.Remove(c.transform);
        Destroy(c);
    }

    // 유리 왼쪽 어둠에서 걸어와 문으로 들어온다 (차임도 발자국도 여느 손님과 같다)
    IEnumerator VisitorEnters(GameObject c)
    {
        float lane = Random.Range(11.8f, 12.4f), pace = Pace(c.transform);
        c.transform.position = new Vector3(-7.9f, 0f, lane);
        Face(c.transform, doorOutside.position);
        var near = new Vector3(-0.95f, 0f, lane - 0.15f);
        yield return Walk(c.transform, near, pace * 1.2f, false, doorOutside.position);
        if (c == null) yield break;
        yield return Walk(c.transform, doorOutside.position, pace, false, doorOutside.position + Vector3.back * 2f);
        if (c == null) yield break;
        PlayOnce(chime);
    }

    static Transform Bone(GameObject c, string name)
    {
        foreach (var t in c.GetComponentsInChildren<Transform>()) if (t.name == name) return t;
        return null;
    }

    // ------------------------------------------------------------ 가리키면 떨어진다

    IEnumerator PointFall(int level)
    {
        for (float w = 0f; w < 9f && LeaverInside(0.8f); w += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(0.8f);
        var cam = Camera.main;
        var c = SpawnVisitor(new Vector3(-7.9f, 0f, 12f), true);
        if (c == null || cam == null) { CounterPieceAbort(); yield break; }
        var body = c.GetComponentInChildren<ProceduralWalk>();
        yield return VisitorEnters(c);
        if (c == null) { CounterPieceAbort(); yield break; }
        // 가운데 통로 안쪽, 멀리서 멈춘다
        yield return Walk(c.transform, new Vector3(0.12f, 0f, 5.7f), Pace(c.transform), false);
        if (c == null) { CounterPieceAbort(); yield break; }
        yield return FaceSlow(c.transform, counterSpot.position);
        if (c == null) { CounterPieceAbort(); yield break; }
        if (body != null) { body.lookAt = null; body.lookTarget = cam.transform; }   // 내내 나를 본다
        LastScareNote = "counter_point_fall@" + level;
        yield return new WaitForSeconds(2.4f);

        // 팔을 천천히 든다
        const int side = 1;   // 오른쪽 행사 매대 (왼쪽은 CCTV 모니터에 가린다)
        var target = level >= 2 ? new Vector3(0.1f, 1.45f, -1.8f) : StoreLayout.EndCaps[side] + new Vector3(0f, 0.95f, -0.2f);
        bool left = level < 2 || Random.value < 0.5f;   // 나를 보고 서면 손님의 왼쪽이 +x
        var shoulder = Bone(c, left ? "UpperArm_L" : "UpperArm_R");
        // 12-16 사용자: "손짓만 하는 괴물의 상체가 너무 어색하다. 팔만 움직이는 것으로" — 닿지 않는 곳을 주면 허리를 굽히고 가슴을 돌려
        // 팔을 뻗었다. 이제 몸은 서 있는 그대로 두고, 팔이 닿는 길이(곧게 편 팔)만큼만 그쪽으로 든다
        float arm = body != null ? body.ArmReach * 0.93f : 0.62f;
        if (body != null) body.armOnly = true;
        float raised = Time.time;
        musicDipAt = Time.time;   // 배경 소리가 늘어지며 낮아진다
        System.Action aim = () =>
        {
            if (body == null || shoulder == null) return;
            float k = Mathf.SmoothStep(0f, 1f, (Time.time - raised) / 1.5f);
            var dir = Vector3.Slerp(Vector3.down + c.transform.forward * 0.15f, (target - shoulder.position).normalized, k).normalized;
            body.Reach(left, shoulder.position + dir * arm, 0.1f);
        };
        for (float t = 0f; t < 2.3f && c != null; t += Time.deltaTime) { aim(); yield return null; }

        // 쏟아진다
        LastScareNote = "counter_point_fall_drop@" + level;
        var fell = new List<Rigidbody>();
        var drop = level >= 2 ? PacksFall(fell) : EndCapFall(side, fell);
        float until = Time.time + 12f;
        while (Time.time < until && drop.MoveNext())
        {
            var wait = drop.Current is float ? (float)drop.Current : 0f;
            for (float t = 0f; t <= wait; t += Time.deltaTime) { if (c != null) aim(); yield return null; }
        }
        for (float t = 0f; t < 2.2f && c != null; t += Time.deltaTime) { aim(); yield return null; }
        if (c != null && body != null) { body.SetPose(left, ProceduralWalk.Pose.Free, 0.3f); body.armOnly = false; }
        yield return new WaitForSeconds(1.8f);   // 손을 내리고 잠깐 나를 본다

        if (c != null)
        {
            if (body != null) body.lookTarget = null;
            yield return FaceSlow(c.transform, doorOutside.position);
            if (c != null) StartCoroutine(WalkOut(c, Pace(c.transform)));
        }
        for (float w = 0f; w < 9f && c != null && c.transform.position.z < StoreLayout.FrontZ + 1.2f; w += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(1.6f);

        // 불이 한 번 깜빡이자 전부 제자리다
        darkScare = 1;
        SetLights(0f);
        ScareSound(new Vector3(0f, StoreLayout.Height - 0.1f, 3f), BreakerClunk(), 0.5f, 2f, 22f);
        yield return new WaitForSeconds(GameSettings.ReduceFlash ? 0.5f : 0.28f);
        foreach (var rb in fell) if (rb != null) Destroy(rb.gameObject);
        foreach (var r in uneaseHidden) if (r != null) r.enabled = true;
        uneaseHidden.Clear();
        yield return new WaitForSeconds(0.1f);
        SetLights(1f);
        darkScare = 0;
        ScareSound(new Vector3(0f, StoreLayout.Height - 0.1f, 3f), TubeTinkClip(), 0.45f, 2f, 18f);
        LastScareNote = "counter_point_fall_back@" + level;
        yield return new WaitForSeconds(1.9f);
        CounterPieceFinish(level >= 2
            ? Lang.T("…손님이 내 쪽을 가리키자 등 뒤 담배가 쏟아졌다. 돌아보니 전부 제자리다.")
            : Lang.T("…손님이 가리키자 매대의 물건이 쏟아졌다. 다시 보니 전부 제자리다."));
    }

    // 곤돌라 끝 행사 매대: 위 단부터 차례로 비며 앞(계산대 쪽)으로 쏟아진다. 기다릴 초를 내놓는다
    IEnumerator EndCapFall(int side, List<Rigidbody> fell)
    {
        var at = StoreLayout.EndCaps[side];
        var stock = StoreLayout.EndCapStock[side];
        float front = at.z - StoreLayout.EndCapDepth;
        var scrape = ScareSound(new Vector3(at.x, 1.1f, front), FreezerSlideClip(), 0.5f, 2f, 20f);
        scrape.pitch = 1.4f;
        yield return 0.4f;
        for (int lv = StoreLayout.EndCapTiers.Length - 1; lv >= 0; lv--)
        {
            float y = StoreLayout.EndCapTiers[lv], top = lv + 1 < StoreLayout.EndCapTiers.Length ? StoreLayout.EndCapTiers[lv + 1] : 1.45f;
            foreach (var r in storeRoot.GetComponentsInChildren<Renderer>())
            {
                if (r.name != "Shelf_End_Item" || !r.enabled) continue;
                var b = r.bounds.center;
                if (Mathf.Abs(b.x - at.x) < 0.5f && Mathf.Abs(b.z - at.z) < 0.6f && b.y > y && b.y < top) { r.enabled = false; uneaseHidden.Add(r); }
            }
            int n = lv == 0 ? 4 : 9;
            for (int i = 0; i < n; i++)
            {
                float x = at.x + ((i + 0.5f) / n - 0.5f) * 0.5f + Random.Range(-0.02f, 0.02f);
                var rb = SpillGood(stock[lv][Random.Range(0, stock[lv].Length)], new Vector3(x, y + 0.14f, front - 0.03f));
                if (rb == null) continue;
                // 가운데 통로 쪽으로: 계산대 너머로 보이는 바닥은 z 2.55 부터라, 내 쪽으로 쏟으면 떨어진 것이 안 보인다
                float far = Random.value;
                rb.linearVelocity = new Vector3(-Mathf.Lerp(0.5f, 2.5f, far), Mathf.Lerp(0.1f, 0.7f, far), Random.Range(-0.25f, 0.12f));
                rb.angularVelocity = Random.onUnitSphere * Random.Range(2f, 8f);
                fell.Add(rb);
                if (i % 2 == 1) yield return Random.Range(0.02f, 0.07f);
            }
            yield return Random.Range(0.12f, 0.24f);
        }
    }

    // 등 뒤 담배 진열장: 계산대에서는 뒤를 볼 수 없다. 등 뒤에서 쏟아지는 소리, 몇 갑이 어깨 너머로 계산대 위에 떨어진다
    IEnumerator PacksFall(List<Rigidbody> fell)
    {
        var mat = CigarettePackMaterial();
        for (int i = 0; i < 34; i++)
        {
            bool over = i >= 4 && i % 4 == 0;   // 내 머리 옆을 지나 계산대 위로 (눈앞을 가리지 않게 어깨 밖에서)
            float sx = i % 8 == 0 ? -1f : 1f, x = over ? sx * Random.Range(0.46f, 0.62f) : Random.Range(-1.2f, 1.2f);
            var rb = CigarettePack(mat, Random.Range(0, 16), over ? new Vector3(x, 2.0f, -1.0f) : new Vector3(x, Random.Range(1.0f, 2.0f), -1.62f));
            rb.linearVelocity = over ? new Vector3(-x * Random.Range(0.2f, 0.9f), 0.25f, Random.Range(1.9f, 2.4f)) : new Vector3(Random.Range(-0.3f, 0.3f), 0.2f, Random.Range(0.4f, 1.1f));
            rb.angularVelocity = Random.onUnitSphere * Random.Range(4f, 12f);
            fell.Add(rb);
            yield return Random.Range(0.02f, i < 6 ? 0.2f : 0.07f);
        }
    }

    Material CigarettePackMaterial()
    {
        if (storeRoot != null)
            foreach (var r in storeRoot.GetComponentsInChildren<Renderer>()) if (r.name == "Cigarette_Packs") return r.sharedMaterial;
        return itemMaterial;
    }

    static readonly Dictionary<int, Mesh> packMeshes = new Dictionary<int, Mesh>();

    // 진열장의 갑과 같은 그림 (Editor/StoreGoods.Cigarettes 의 그림 자리). 5.6 × 8.8 × 2.4cm
    Rigidbody CigarettePack(Material mat, int kind, Vector3 at)
    {
        Mesh m;
        if (!packMeshes.TryGetValue(kind, out m) || m == null)
        {
            var half = new Vector3(0.028f, 0.044f, 0.012f);
            float u0 = (kind * 64 + 2) / 1024f, u1 = (kind * 64 + 61) / 1024f, v0 = 1f - 1660 / 2048f, v1 = 1f - 1538 / 2048f;
            Vector3[] dirs = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.up, Vector3.down };
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int f = 0; f < 6; f++)
            {
                var d = dirs[f];
                var up = Mathf.Abs(d.y) > 0.5f ? Vector3.forward : Vector3.up;
                var right = Vector3.Cross(up, d);
                bool face = f < 2;
                int q = v.Count;
                for (int k = 0; k < 4; k++)
                {
                    float a = k == 0 || k == 3 ? -1f : 1f, b = k < 2 ? -1f : 1f;
                    v.Add(Vector3.Scale(d + right * a + up * b, half));
                    n.Add(d);
                    uv.Add(face ? new Vector2(a > 0 ? u0 : u1, b < 0 ? v0 : v1) : new Vector2((u0 + u1) / 2f, (v0 + v1) / 2f));
                }
                t.AddRange(new[] { q, q + 1, q + 2, q, q + 2, q + 3 });
            }
            m = new Mesh { name = "Unease_Pack_" + kind };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            packMeshes[kind] = m;
        }
        var go = new GameObject("Unease_Pack");
        go.layer = ScareLayer;
        go.transform.SetPositionAndRotation(at, Random.rotation);
        go.AddComponent<MeshFilter>().sharedMesh = m;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.AddComponent<BoxCollider>().size = new Vector3(0.056f, 0.088f, 0.024f);
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.03f;
        rb.angularDamping = 0.4f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var bump = go.AddComponent<ScareBump>();
        bump.clip = GoodsThud();
        bump.volume = 0.6f;
        scareProps.Add(go);
        return rb;
    }

    // ------------------------------------------------------------ 불이 한 줄씩

    const int LightRowCount = 5;   // 매장 형광등 네 줄 (z 8.6 · 6.5 · 4.4 · 2.3) + 계산대 쪽 나머지

    static int LightRow(int i)
    {
        float z = StoreLayout.StoreLights[i - 1].z;
        return z > 7.5f ? 0 : z > 5.4f ? 1 : z > 3.3f ? 2 : 3;
    }

    void ApplyLightRows()
    {
        if (lightRows == null) return;
        float sum = 0f;
        foreach (var k in lightRows) sum += k;
        SetBakedLight(sum / lightRows.Length > 0.45f);   // 구운 간접광은 통째로만 바꿀 수 있다: 절반이 꺼지면 같이
        for (int i = 1; i <= StoreLayout.StoreLights.Length && i < lights.Length && i < lightTubes.Length; i++) LightAt(i, lightRows[LightRow(i)]);
        float last = lightRows[LightRowCount - 1];
        for (int i = 0; i < lights.Length; i++)
            if (i == 0 || i > StoreLayout.StoreLights.Length) lights[i].intensity = baseIntensity[i] * last;
        for (int i = 0; i < lightTubes.Length; i++)
            if (i == 0 || i > StoreLayout.StoreLights.Length) TubeGlow(lightTubes[i], last);
        if (otherTubes != null) foreach (var r in otherTubes) TubeGlow(r, last);
    }

    // 한 줄을 끄거나 켠다: 켤 때는 형광등답게 한 번 깜빡이고 들어온다
    IEnumerator LightRowTo(int row, float to)
    {
        float z = row < 4 ? new[] { 8.6f, 6.5f, 4.4f, 2.3f }[row] : 0f;
        var at = new Vector3(0f, StoreLayout.Height - 0.1f, z);
        if (to < 0.5f) { var s = ScareSound(at, BreakerClunk(), 0.42f + row * 0.06f, 2.5f, 26f); s.pitch = 1.15f - row * 0.05f; }
        else { var s = ScareSound(at, TubeTinkClip(), 0.5f, 2.5f, 22f); s.pitch = 0.94f + row * 0.04f; }
        if (GameSettings.ReduceFlash)
        {
            float from = lightRows[row];
            for (float t = 0f; t < 0.35f && lightRows != null; t += Time.deltaTime) { lightRows[row] = Mathf.Lerp(from, to, t / 0.35f); ApplyLightRows(); yield return null; }
        }
        else if (to > 0.5f && lightRows != null)
        {
            lightRows[row] = 0.7f; ApplyLightRows();
            yield return new WaitForSeconds(0.05f);
            if (lightRows != null) { lightRows[row] = 0.08f; ApplyLightRows(); }
            yield return new WaitForSeconds(0.08f);
        }
        if (lightRows != null) { lightRows[row] = to; ApplyLightRows(); }
    }

    IEnumerator LightsWave(int level)
    {
        for (float w = 0f; w < 9f && LeaverInside(0.8f); w += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(1.8f);
        darkScare = 1;
        lightRows = new float[LightRowCount];
        for (int i = 0; i < lightRows.Length; i++) lightRows[i] = 1f;
        LastScareNote = "counter_lights_wave@" + level;
        // 출입문 쪽부터 한 줄씩 나를 향해 꺼져 온다
        for (int row = 0; row < LightRowCount; row++)
        {
            if (level >= 2 && row == 3) yield return new WaitForSeconds(3.4f);   // 내 바로 앞에서 멈춘다
            yield return LightRowTo(row, 0f);
            if (row == 2) LastScareNote = "counter_lights_wave_half@" + level;
            yield return new WaitForSeconds(row < 3 ? 0.95f - row * 0.08f : row == 3 ? 0.8f : 0f);
        }
        LastScareNote = "counter_lights_wave_dark@" + level;
        yield return new WaitForSeconds(level >= 2 ? 3.2f : 2.0f);   // 깜깜하다. 아무 일도 없다
        // 꺼진 차례대로 다시 켜진다: 어둠이 나를 지나간 것처럼
        for (int row = 0; row < LightRowCount; row++)
        {
            yield return LightRowTo(row, 1f);
            yield return new WaitForSeconds(0.55f);
        }
        lightRows = null;
        SetLights(1f);
        darkScare = 0;
        yield return new WaitForSeconds(1.6f);
        CounterPieceFinish(level >= 2
            ? Lang.T("…불이 문 쪽부터 꺼져 왔다. 내 앞에서 한 번 멈췄다가 지나갔다.")
            : Lang.T("…불이 문 쪽부터 한 줄씩 꺼졌다가 다시 켜졌다. 두꺼비집은 멀쩡하다."));
    }

    // ------------------------------------------------------------ 내 옆의 누군가

    IEnumerator TalkBeside(int level)
    {
        for (float w = 0f; w < 9f && LeaverInside(0.8f); w += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(0.8f);
        var cam = Camera.main;
        var c = SpawnVisitor(new Vector3(-7.9f, 0f, 12f), true);
        if (c == null || cam == null) { CounterPieceAbort(); yield break; }
        var body = c.GetComponentInChildren<ProceduralWalk>();
        yield return VisitorEnters(c);
        if (c == null) { CounterPieceAbort(); yield break; }
        float pace = Pace(c.transform);
        yield return Walk(c.transform, new Vector3(-0.72f, 0f, 4.4f), pace, false, counterSpot.position);
        if (c == null) { CounterPieceAbort(); yield break; }
        yield return Walk(c.transform, counterSpot.position, pace, false);
        if (c == null) { CounterPieceAbort(); yield break; }
        yield return FaceSlow(c.transform, counterSpot.position + counterSpot.forward);
        if (c == null) { CounterPieceAbort(); yield break; }

        // 나는 보지 않는다. 내 오른쪽 빈자리, 사람 눈높이
        var beside = new Vector3(0.95f, 1.62f, cam.transform.position.z - 0.05f);
        LastScareNote = "counter_talk_beside@" + level;
        if (body != null) { body.lookTarget = null; body.lookAt = beside; }
        yield return new WaitForSeconds(2.2f);
        // 듣고 있는 것처럼 고개를 끄덕인다: 한 번 … 두 번 … 크게 한 번
        float[] gap = { 1.5f, 0.12f, 1.9f, 0.5f };
        float[] dip = { 0.34f, 0.28f, 0.28f, 0.46f };
        for (int i = 0; i < gap.Length && c != null; i++)
        {
            if (body != null) body.lookAt = beside + Vector3.down * dip[i];
            yield return new WaitForSeconds(0.24f);
            if (body != null) body.lookAt = beside;
            yield return new WaitForSeconds(0.2f + gap[i]);
        }
        // 그쪽에 허리 숙여 인사한다
        float was = body != null ? body.stoop : 0f;
        for (float t = 0f; t < 1.9f && c != null && body != null; t += Time.deltaTime)
        {
            float k = t < 0.6f ? Mathf.SmoothStep(0f, 1f, t / 0.6f) : t < 1.2f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - 1.2f) / 0.7f);
            body.stoop = was + 30f * k;
            body.lookAt = Vector3.Lerp(beside, new Vector3(0.55f, 0.95f, -0.1f), k);
            yield return null;
        }
        if (body != null) body.stoop = was;
        // 그제야 나를 잠깐 본다. 그리고 다시 내 옆을 본다
        if (body != null && cam != null) body.lookAt = cam.transform.position;
        yield return new WaitForSeconds(1.2f);
        if (body != null) body.lookAt = beside;
        yield return new WaitForSeconds(0.9f);
        if (c != null)
        {
            if (body != null) body.lookAt = null;
            yield return FaceSlow(c.transform, doorOutside.position);
        }
        if (c != null)
        {
            // 2: 발소리가 하나 더 따라 나간다 (맨발로 끄는 소리, 반 박자 늦게)
            if (level >= 2 && body != null)
            {
                var t = c.transform;
                body.FootDown += l => { if (t != null && t.position.z < StoreLayout.FrontZ + 0.5f) StartCoroutine(SecondSteps(t.position - t.forward * 0.85f + t.right * 0.4f)); };
            }
            StartCoroutine(WalkOut(c, Pace(c.transform) * (level >= 2 ? 0.8f : 1f)));
        }
        for (float w = 0f; w < 11f && c != null && c.transform.position.z < StoreLayout.FrontZ + 1.2f; w += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(1.6f);
        CounterPieceFinish(level >= 2
            ? Lang.T("…손님은 내 옆 빈자리에 인사하고 나갔다. 나가는 발소리는 둘이었다.")
            : Lang.T("…손님은 내 옆 빈자리를 보며 끄덕이다 인사하고 나갔다. 여긴 나뿐이다."));
    }

    IEnumerator SecondSteps(Vector3 at)
    {
        yield return new WaitForSeconds(0.2f);
        PlayFoot("shuffle", at, 0.6f);
    }

    // ------------------------------------------------------------ 집계표

    IEnumerator ReceiptCount(int level)
    {
        for (float w = 0f; w < 9f && LeaverInside(0.8f); w += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(1.8f);
        var printer = GameObject.Find("Register_Printer");
        var from = printer != null ? printer.GetComponent<Renderer>().bounds.center + Vector3.up * 0.07f : new Vector3(1.14f, 1.1f, 0.05f);
        var at = new Vector3(0.30f, 0.968f, -0.06f);   // 내 앞 계산대 위
        // 찍찍 … 혼자 나온다
        var root = new GameObject("Unease_Receipt").transform;
        scareProps.Add(root.gameObject);
        var paper = FlatQuad("Receipt", root, itemMaterial);
        Tint(paper, new Color(0.52f, 0.51f, 0.48f));   // 눈앞에서는 정면 조명을 곧장 받는다: 흰 종이가 날아가지 않게
        const float w2 = 0.10f, h2 = 0.17f;
        var cam = Camera.main;
        var view = cam != null ? cam.GetComponent<CounterCamera>() : null;
        ScareSound(from, ReceiptPrintClip(), 0.6f, 1.2f, 12f);
        LastScareNote = "counter_receipt@" + level;
        if (view != null) view.LookAtPoint(new Vector3(0.75f, 1.0f, 0.1f));
        float sec = ReceiptPrintClip().length;
        for (float t = 0f; t < sec && paper != null; t += Time.deltaTime)
        {
            // 프린터 구멍에서 위로 자라 나온다 (나를 보고 조금 눕는다)
            float k = Mathf.Max(0.02f, t / sec);
            var rot = Quaternion.Euler(18f, 32f, 0f);
            paper.transform.SetPositionAndRotation(from + rot * Vector3.up * (h2 * k * 0.5f), rot);
            paper.transform.localScale = new Vector3(w2 * 0.8f, h2 * k, 1f);
            yield return null;
        }
        yield return new WaitForSeconds(0.35f);
        PlayAt(PaperSlapClip(), from, 0.25f);
        // 뜯겨 내 앞으로 미끄러져 온다
        var p0 = paper.transform.position; var r0 = paper.transform.rotation;
        var r1 = Quaternion.Euler(90f, 4f, 0f);
        for (float t = 0f; t < 0.55f && paper != null; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.55f);
            paper.transform.SetPositionAndRotation(Vector3.Lerp(p0, at, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.1f), Quaternion.Slerp(r0, r1, k));
            paper.transform.localScale = new Vector3(Mathf.Lerp(w2 * 0.8f, w2, k), h2, 1f);
            yield return null;
        }
        paper.transform.SetPositionAndRotation(at, r1);
        int came = Mathf.Max(2, UneaseCameIn), went = level >= 2 ? came : came - 1;
        string body = Lang.T("방문 집계") + "\n\n" + Lang.F("들어온 손님  {0}", came) + "\n" + Lang.F("나간 손님  {0}", went);
        if (level >= 2) body += "\n" + Lang.T("지금 매장 안  3");
        // 종이에 딸려 다니는 글씨: 종이의 앞면(-z)에서 1mm
        var text = ReceiptText(root, at + Vector3.up * 0.0015f, r1, body);
        if (view != null) view.LookAtPoint(at + new Vector3(0f, 0.06f, 0.04f));
        LastScareNote = "counter_receipt_out@" + level;
        yield return new WaitForSeconds(1.1f);
        // 집어 든다: 눈앞 27cm
        PlayAt(Rustle(1), at, 0.25f);
        if (view != null) view.LookAt(8f, 12f);
        for (float t = 0f; t < 5.2f && paper != null && cam != null; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.7f), away = Mathf.SmoothStep(0f, 1f, (t - 4.75f) / 0.45f);
            var ct = cam.transform;
            var hold = ct.position + ct.forward * 0.27f - ct.up * (0.02f + 0.30f * away) + ct.right * 0.012f;
            var facing = Quaternion.LookRotation(ct.forward, ct.up) * Quaternion.Euler(0f, 0f, 2.5f + Mathf.Sin(Time.time * 1.3f) * 0.5f);
            paper.transform.SetPositionAndRotation(Vector3.Lerp(at, hold, k), Quaternion.Slerp(r1, facing, k));
            text.SetPositionAndRotation(paper.transform.position - paper.transform.forward * 0.0015f, paper.transform.rotation);
            if (k >= 1f && away <= 0f) LastScareNote = "counter_receipt_read@" + level;
            yield return null;
        }
        if (view != null) view.LookAt(0f, 0f);
        PlayAt(Rustle(1), at, 0.25f);
        if (root != null) Destroy(root.gameObject);
        yield return new WaitForSeconds(0.6f);
        CounterPieceFinish(level >= 2
            ? Lang.T("…포스기가 혼자 집계표를 뽑았다. 지금 매장 안에 셋이라고 찍혀 있다.")
            : Lang.F("…포스기가 혼자 집계표를 뽑았다. 들어온 손님 {0}명, 나간 손님 {1}명.", came, went));
    }

    static void Tint(GameObject go, Color c)
    {
        var b = new MaterialPropertyBlock();
        b.SetColor("_BaseColor", c);
        b.SetColor("_Color", c);
        go.GetComponent<Renderer>().SetPropertyBlock(b);
    }

    Transform ReceiptText(Transform parent, Vector3 pos, Quaternion rot, string text)
    {
        var go = new GameObject("Receipt_Text");
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        var tm = go.AddComponent<TextMesh>();
        var font = Ui.Sans != null ? Ui.Sans : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.font = font;
        tm.fontSize = 64;
        tm.characterSize = 0.0128f / 6.4f;
        tm.lineSpacing = 1.15f;
        tm.fontStyle = FontStyle.Bold;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(0.03f, 0.03f, 0.05f);
        tm.text = text;
        if (font.material != null) go.GetComponent<MeshRenderer>().sharedMaterial = TextMaterial(font);
        return go.transform;
    }
}
