using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 잡무가 눈에 보이게 (PLAN_POLISH 4-3): 하기 전에는 할 거리가 보이고, 하는 동안 도구가 움직이고, 한 뒤에는 결과가 남는다.
//  - 바닥 닦기: 출입문 왼쪽에 대걸레 양동이. 문 앞 바닥에 흙 묻은 자국. 닦는 동안 대걸레가 바닥을 오가고 자국이 하나씩 지워진다.
//  - 쓰레기 봉투 갈기: 일반 쓰레기통이 넘쳐 뚜껑 위와 바닥에 쓰레기. 갈고 나면 깨끗하고 묶은 봉투가 옆에 (StoreWorld.Chores.ChoreDone).
//  - 담배 채우기: 진열장 눈높이 칸 몇 군데가 비어 있다. 보루 상자를 뜯어 채우면 빈 칸이 없어진다.
//  - 그 밖에 결과가 안 보이던 것: 온수기 물받이에 고인 찻물·불은 면 (비우고 닦기), 국물통 뚜껑에 흘린 국물 (비우기),
//    아이스크림 냉동고 안 가장자리의 성에 (긁기). 전자레인지 안·행사 매대·온도 기록표는 화면에서 차이가 안 보여 소리만 둔다.
// 이상현상과 헷갈리지 않게: 바닥 자국은 마른 흙 얼룩(발자국 모양이 아니고 번들거리지 않는다), 빈 칸은 진열대 한 면이 아니라 담배 칸 몇 개.
// 모두 순찰이 끝나면 치운다 (choreObjects).
public partial class StoreWorld
{
    Transform mopHead;                                         // 걸레 머리: 자루가 기울어도 바닥에 납작하게 붙는다
    Transform mop;                                             // 대걸레 (양동이에 꽂혀 있다가 닦는 동안 바닥을 오간다)
    Vector3 mopRestPos;
    Quaternion mopRestRot;
    readonly List<Transform> smudges = new List<Transform>();  // 문 앞 바닥의 흙 자국
    Transform binOverflow;                                     // 넘친 쓰레기
    Transform cigGaps;                                         // 담배 진열장의 빈 칸
    Transform trayMess, soupSpill, freezerFrost;               // 물받이에 고인 물, 국물통에 흘린 국물, 냉동고 성에
    Coroutine choreTool;

    static readonly Vector3 MopKitAt = new Vector3(-1.35f, 0, StoreLayout.FrontZ - 0.42f);
    static readonly Vector3 TrashBinAt = StoreLayout.HotwaterStation + new Vector3(-1.14f, 0, 0.27f);   // StoreGoods 의 일반 쓰레기통 (yaw -5)
    static readonly Vector3 SoupBinAt = StoreLayout.HotwaterStation + new Vector3(-1.12f, 0, -0.12f);   // 그 뒤 국물통 (yaw 3)
    static readonly Vector3 TrayAt = StoreLayout.HotwaterStation + new Vector3(0.58f, 0.945f, 0.14f);    // 온수기 물받이 윗면 (StoreGoods Hotwater_Tray)

    // BeginChores 에서: 오늘 할 일의 할 거리
    void ChoreToolsBegin(string key)
    {
        switch (key)
        {
            case "clean.mop": MopKit(); Smudges(ChoreSpotAt("clean.mop")); break;
            case "trash.bag": binOverflow = BinOverflow(); break;
            case "restock.cig": cigGaps = CigGaps(); break;
            case "clean.tray": trayMess = TrayMess(); break;
            case "trash.soup": soupSpill = SoupSpill(); break;
            case "restock.ice": freezerFrost = FreezerFrost(); break;
        }
    }

    void ChoreToolsEnd()
    {
        if (choreTool != null) StopCoroutine(choreTool);
        choreTool = null;
        MicrowaveRestore();
        TrayRestore();
        LidRestore();
        mop = mopHead = binOverflow = cigGaps = trayMess = soupSpill = freezerFrost = null;
        smudges.Clear();
        FpEnd();   // 일하던 내 손·쪼그린 자세 (StoreWorld.ChoreHands.cs)
    }

    // ChoreWork 에서: 하는 동안 도구가 움직인다
    void ChoreToolWork(string key, float sec)
    {
        if (choreTool != null) StopCoroutine(choreTool);
        choreTool = null;
        if (key == "clean.mop" && mop != null) choreTool = StartCoroutine(MopSweep(sec));
        if (key == "clean.micro") choreTool = StartCoroutine(MicrowaveOpen(sec));   // 문을 열고 속을 닦는다
        if (key == "clean.tray") choreTool = StartCoroutine(TrayPull(sec));         // 물받이를 빼서 비운다
        if (key == "restock.ice") choreTool = StartCoroutine(LidSlide(sec));        // 유리 뚜껑 한쪽을 밀어 연다
        FpChore(key, sec);   // 내 몸: 다가가 고개를 돌리고 손이 일한다 (StoreWorld.ChoreHands.cs)
    }

    // ChoreDone 에서: 결과
    void ChoreToolDone(string key)
    {
        switch (key)
        {
            case "clean.mop":
                if (choreTool != null) StopCoroutine(choreTool);
                choreTool = null;
                foreach (var s in smudges) if (s != null) Destroy(s.gameObject);
                smudges.Clear();
                if (mop != null) { mop.position = mopRestPos; mop.rotation = mopRestRot; }   // 양동이에 도로 꽂는다
                if (mopHead != null) mopHead.localRotation = Quaternion.identity;
                break;
            case "trash.bag":
                if (binOverflow != null) Destroy(binOverflow.gameObject);
                binOverflow = null;
                break;
            case "restock.cig":
                if (cigGaps != null) Destroy(cigGaps.gameObject);
                cigGaps = null;
                break;
            case "clean.tray":
                if (choreTool != null) StopCoroutine(choreTool);
                choreTool = null;
                if (trayMess != null) Destroy(trayMess.gameObject);
                trayMess = null;
                TrayRestore();
                break;
            case "clean.micro":
                if (choreTool != null) StopCoroutine(choreTool);
                choreTool = null;
                MicrowaveRestore();
                break;
            case "trash.soup":
                if (soupSpill != null) Destroy(soupSpill.gameObject);
                soupSpill = null;
                break;
            case "restock.ice":
                if (choreTool != null) StopCoroutine(choreTool);
                choreTool = null;
                LidRestore();
                if (freezerFrost != null) Destroy(freezerFrost.gameObject);
                freezerFrost = null;
                break;
        }
    }

    static void Shine(GameObject g, Color col, float smooth)
    {
        var r = g.GetComponent<Renderer>();
        var block = new MaterialPropertyBlock();
        r.GetPropertyBlock(block);
        block.SetColor("_Color", col);
        block.SetColor("_BaseColor", col);
        block.SetFloat("_Smoothness", smooth);
        r.SetPropertyBlock(block);
    }

    // ------------------------------------------------------------ 물받이·국물통·냉동고

    // 온수기 물받이에 고인 찻물, 불은 면 가닥 몇 개, 티백 하나
    Transform TrayMess()
    {
        var t = Prop("Chore_TrayMess", TrayAt, 0f);
        var tea = new Color(0.27f, 0.17f, 0.08f);
        Shine(RoundPart(t, new Vector3(0f, 0.0012f, 0.004f), new Vector3(0.25f, 0.0024f, 0.094f), 0.001f, Quaternion.identity, tea), tea, 0.86f);
        var noodle = new Color(0.86f, 0.77f, 0.52f);
        for (int i = 0; i < 4; i++)
            RoundPart(t, new Vector3(Random.Range(-0.09f, 0.05f), 0.0035f, Random.Range(-0.03f, 0.035f)), new Vector3(Random.Range(0.035f, 0.06f), 0.004f, 0.004f), 0.0018f, Quaternion.Euler(0, Random.Range(0f, 180f), 0), noodle);
        RoundPart(t, new Vector3(0.075f, 0.004f, -0.008f), new Vector3(0.034f, 0.006f, 0.044f), 0.003f, Quaternion.Euler(0, 22f, 0), new Color(0.6f, 0.45f, 0.28f));   // 티백
        RoundPart(t, new Vector3(0.096f, 0.012f, -0.035f), new Vector3(0.002f, 0.022f, 0.002f), 0.0008f, Quaternion.Euler(0, 0, -35f), new Color(0.92f, 0.9f, 0.85f));   // 티백 실
        return t;
    }

    // 국물통 뚜껑 구멍 둘레와 앞 비탈에 흘러내린 국물, 옆 바닥에 떨어진 몇 방울 (StoreDevices.Bin: 뚜껑 높이 0.715 - 0.40(x²+z²) - 0.10·max(0,z), 구멍 z 0.06)
    Transform SoupSpill()
    {
        var t = Prop("Chore_SoupSpill", SoupBinAt, 3f);
        var soup = new Color(0.42f, 0.24f, 0.1f);
        System.Func<float, float, float> lid = (x, z) => 0.715f - 0.40f * (x * x + z * z) - 0.10f * Mathf.Max(0f, z);
        foreach (var c in new[] { new Vector3(-0.06f, 0, 0.128f), new Vector3(0.045f, 0, 0.132f), new Vector3(0.1f, 0, 0.04f), new Vector3(-0.02f, 0, 0.145f) })
        {
            float slope = Mathf.Atan(0.8f * c.z + 0.1f) * Mathf.Rad2Deg;
            var s = Puddle(t, new Vector3(c.x, lid(c.x, c.z) + 0.0025f, c.z), Random.Range(0.02f, 0.035f), Random.Range(0.014f, 0.024f), soup);
            s.transform.localRotation = Quaternion.Euler(slope, 0, 0);
            Shine(s, soup, 0.8f);
        }
        // 앞 비탈을 타고 테까지 흘러내린 줄기 두 가닥
        foreach (float x in new[] { -0.035f, 0.06f })
        {
            float z = 0.152f, slope = Mathf.Atan(0.8f * z + 0.1f) * Mathf.Rad2Deg;
            Shine(RoundPart(t, new Vector3(x, lid(x, z) + 0.002f, z), new Vector3(0.014f, 0.003f, 0.04f), 0.0012f, Quaternion.Euler(slope, 0, 0), soup), soup, 0.8f);
        }
        var floor = Puddle(t, new Vector3(-0.25f, 0.0025f, 0.02f), 0.07f, 0.05f, soup * 0.8f);
        Shine(floor, soup * 0.8f, 0.75f);
        return t;
    }

    // 아이스크림 냉동고 안: 유리 뚜껑 바로 아래 네 벽 안쪽을 따라 하얗게 낀 성에와 덩어리 몇 (StoreGoods.Freezer: 벽 0.72~0.86, 안쪽 x ±0.57, z ±0.37)
    Transform FreezerFrost()
    {
        var f = StoreLayout.Freezer;
        var t = Prop("Chore_Frost", new Vector3(f.x, 0f, f.z), 0f);
        var frost = new Color(0.86f, 0.9f, 0.95f);
        foreach (float sz in new[] { -1f, 1f })
        {
            Shine(RoundPart(t, new Vector3(0f, 0.815f, sz * 0.352f), new Vector3(1.1f, 0.07f, 0.04f), 0.016f, Quaternion.identity, frost), frost, 0.55f);
            Shine(RoundPart(t, new Vector3(sz * 0.552f, 0.815f, 0f), new Vector3(0.04f, 0.07f, 0.66f), 0.016f, Quaternion.identity, frost), frost, 0.55f);
        }
        for (int i = 0; i < 6; i++)
        {
            bool longWall = i % 2 == 0;
            float s = Random.value < 0.5f ? -1f : 1f;
            var at = longWall ? new Vector3(Random.Range(-0.45f, 0.45f), 0.8f, s * 0.335f) : new Vector3(s * 0.535f, 0.8f, Random.Range(-0.28f, 0.28f));
            Shine(RoundPart(t, at, new Vector3(Random.Range(0.06f, 0.12f), Random.Range(0.05f, 0.08f), Random.Range(0.05f, 0.07f)), 0.022f, Quaternion.Euler(0, Random.Range(0f, 90f), 0), frost * 0.97f), frost * 0.97f, 0.5f);
        }
        return t;
    }

    // ------------------------------------------------------------ 대걸레

    // 노란 대걸레 양동이(짜개 달림)와 거기 꽂힌 대걸레. 출입문 왼쪽 유리 아래.
    void MopKit()
    {
        var kit = Prop("Chore_MopBucket", MopKitAt, 18f);
        Block(kit, new Vector3(0, 0.23f, 0), new Vector3(0.46f, 0.46f, 0.34f));
        var yellow = new Color(0.93f, 0.74f, 0.12f);
        var grey = new Color(0.42f, 0.43f, 0.45f);
        RoundPart(kit, new Vector3(0, 0.19f, 0), new Vector3(0.46f, 0.30f, 0.34f), 0.07f, Quaternion.identity, yellow);           // 통
        RoundPart(kit, new Vector3(0, 0.335f, 0), new Vector3(0.47f, 0.035f, 0.35f), 0.015f, Quaternion.identity, yellow * 0.9f); // 테두리
        RoundPart(kit, new Vector3(0.12f, 0.40f, 0), new Vector3(0.18f, 0.12f, 0.30f), 0.03f, Quaternion.identity, grey);         // 짜개
        RoundPart(kit, new Vector3(0.12f, 0.62f, -0.13f), new Vector3(0.03f, 0.34f, 0.03f), 0.012f, Quaternion.Euler(-8f, 0, 0), grey);   // 짜개 손잡이
        RoundPart(kit, new Vector3(-0.08f, 0.33f, 0), new Vector3(0.26f, 0.006f, 0.28f), 0.002f, Quaternion.identity, new Color(0.34f, 0.31f, 0.24f));   // 구정물
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                RoundPart(kit, new Vector3(sx * 0.18f, 0.025f, sz * 0.12f), new Vector3(0.05f, 0.05f, 0.03f), 0.02f, Quaternion.identity, new Color(0.12f, 0.12f, 0.13f));   // 바퀴

        mop = Prop("Chore_Mop", Vector3.zero, 0f);
        var stick = new Color(0.72f, 0.74f, 0.76f);
        RoundPart(mop, new Vector3(0, 0.765f, 0), new Vector3(0.026f, 1.43f, 0.026f), 0.012f, Quaternion.identity, stick);                          // 자루
        RoundPart(mop, new Vector3(0, 1.42f, 0), new Vector3(0.034f, 0.18f, 0.034f), 0.015f, Quaternion.identity, new Color(0.16f, 0.32f, 0.62f));  // 손잡이
        mopHead = new GameObject("Chore_MopHead").transform;
        mopHead.SetParent(mop, false);
        RoundPart(mopHead, new Vector3(0, 0.055f, 0), new Vector3(0.10f, 0.04f, 0.06f), 0.015f, Quaternion.identity, grey);                        // 머리 꽂이
        var cloth = new Color(0.80f, 0.79f, 0.74f);
        for (int k = 0; k < 9; k++)   // 늘어진 걸레 가닥
        {
            float x = -0.17f + k * 0.0425f;
            RoundPart(mopHead, new Vector3(x, 0.022f, Random.Range(-0.012f, 0.012f)), new Vector3(0.05f, 0.04f, 0.13f + Random.Range(-0.02f, 0.03f)), 0.018f,
                      Quaternion.Euler(Random.Range(-6f, 6f), Random.Range(-8f, 8f), 0), cloth * Random.Range(0.92f, 1.02f));
        }
        // 양동이에 꽂아 기대 둔다 (머리는 통 안)
        mopRestPos = kit.TransformPoint(new Vector3(-0.08f, 0.10f, 0.02f));
        mopRestRot = kit.rotation * Quaternion.Euler(-4f, 0, 14f);
        mop.position = mopRestPos;
        mop.rotation = mopRestRot;
    }

    // 출입문 앞 바닥의 마른 흙 자국 몇 개 (밖에서 묻혀 들어온 것. 발자국 모양이 아니다)
    void Smudges(Vector3 spot)
    {
        smudges.Clear();
        var root = Prop("Chore_Smudges", new Vector3(spot.x, 0f, spot.z), 0f);
        int n = Random.Range(4, 6);
        for (int i = 0; i < n; i++)
        {
            var p = new Vector3(Random.Range(-0.75f, 0.75f), 0.0035f + i * 0.0004f, Random.Range(-0.45f, 0.55f));
            var col = Color.Lerp(new Color(0.56f, 0.51f, 0.43f), new Color(0.66f, 0.62f, 0.55f), Random.value);
            var s = Puddle(root, p, Random.Range(0.09f, 0.2f), Random.Range(0.06f, 0.13f), col);
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", col);
            block.SetColor("_BaseColor", col);
            block.SetFloat("_Smoothness", 0.18f);   // 마른 흙: 번들거리지 않는다 (젖은 발자국과 다르게)
            s.GetComponent<Renderer>().SetPropertyBlock(block);
            smudges.Add(s.transform);
        }
    }

    // 닦는 동안: 겨눈 바닥 둘레를 대걸레가 좌우로 문지르며 오가고, 지나간 자국이 옅어져 사라진다
    IEnumerator MopSweep(float sec)
    {
        var cam = Camera.main;
        if (cam == null || mop == null) yield break;
        var ct = cam.transform;
        var fwd = ct.forward; fwd.y = 0f;
        fwd = fwd.sqrMagnitude < 1e-4f ? Vector3.forward : fwd.normalized;
        var right = Vector3.Cross(Vector3.up, fwd);
        var eye = new Vector3(ct.position.x, 0f, ct.position.z);
        // 겨눈 곳: 시선이 바닥에 닿는 곳 (너무 멀거나 가까우면 몸 앞 1m 남짓)
        var center = eye + fwd * 1.15f;
        if (ct.forward.y < -0.15f)
        {
            float d = ct.position.y / -ct.forward.y;
            var hit = ct.position + ct.forward * d;
            float reach = Vector3.Distance(new Vector3(hit.x, 0, hit.z), eye);
            if (reach > 0.7f && reach < 2.0f) center = new Vector3(hit.x, 0f, hit.z);
            center = eye + Vector3.ClampMagnitude(center - eye, 1.0f);   // 더 멀면 자루가 손에 닿지 않는다
        }
        var size = new Dictionary<Transform, float>();
        foreach (var s in smudges) if (s != null) size[s] = 1f;
        float t = 0f;
        var lowFix = Vector3.zero;   // 왼손이 자루에서 벗어난 만큼 더 보낸다
        while (t < sec && mop != null)
        {
            t += Time.deltaTime;
            float drift = Mathf.Lerp(-0.25f, 0.25f, t / sec);                  // 문지르며 조금씩 옆으로 옮겨 간다
            var head = center + right * (Mathf.Sin(t * 5.4f) * 0.48f + drift) + fwd * (Mathf.Sin(t * 2.7f) * 0.16f);
            var low = new Vector3(0f, 0.215f, 0f);   // 걸레가 문틀·양동이·우산꽂이에 닿으면 거기까지만
            head = Surface(new Vector3(ct.position.x, 0f, ct.position.z) + low, head + low, 0.20f) - low;
            head.y = 0.004f;
            var hand = ct.position + fwd * 0.36f + right * 0.08f - Vector3.up * 0.38f;   // 윗손 (자루 끝 가까이)
            var along = (hand - head).normalized;
            mopGripTop = hand - along * 0.03f;   // 내 두 손이 자루를 쥐는 곳 (StoreWorld.ChoreHands.cs)
            mopGripLow = hand - along * 0.24f;   // 아랫손: 더 아래면 왼팔이 닿지 않아 손이 자루에서 떨어졌다 (12-13)
            if (mopGripOn && fpWalk != null && t > 0.4f)
            {
                // 자루는 윗손이 쥔 자리를 지나고, 아랫손은 그 자루 위로 (손에서 떨어져 보이지 않게)
                var top = fpWalk.Palm(false);
                along = (top - head).normalized;
                var low2 = top - along * 0.21f;
                lowFix = Vector3.ClampMagnitude(lowFix + (low2 - fpWalk.Palm(true)) * Mathf.Min(1f, Time.deltaTime * 10f), 0.10f);
                mopGripLow = low2 + lowFix;
            }
            mopGripOn = true;
            mop.position = head;
            mop.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(fwd, along), along);
            if (mopHead != null) mopHead.rotation = Quaternion.LookRotation(fwd);
            // 걸레가 지나간 자국은 옅어진다 (작아지다 사라진다)
            foreach (var s in smudges)
            {
                if (s == null) continue;
                var q = s.position; q.y = 0f;
                if ((q - head).sqrMagnitude < 0.30f * 0.30f) size[s] = Mathf.Max(0f, size[s] - Time.deltaTime * 2.4f);
                // 끝날 무렵에는 남은 것도 지운다 (닦은 자리 전체)
                if (t > sec * 0.7f) size[s] = Mathf.Max(0f, size[s] - Time.deltaTime * 1.6f);
                s.localScale = Vector3.one * Mathf.Max(0.001f, size[s]);
            }
            yield return null;
        }
    }

    // ------------------------------------------------------------ 넘친 쓰레기통

    // 일반 쓰레기통 뚜껑 위와 앞 바닥에 구긴 종이·컵·비닐 (봉투를 갈면 사라진다)
    Transform BinOverflow()
    {
        var t = Prop("Chore_BinOverflow", TrashBinAt, -5f);
        var paper = new Color(0.9f, 0.9f, 0.87f);
        var wrap = new Color(0.82f, 0.25f, 0.2f);
        // 뚜껑 구멍에서 비어져 나온 것
        RoundPart(t, new Vector3(-0.04f, 0.735f, 0.07f), new Vector3(0.09f, 0.075f, 0.08f), 0.035f, Quaternion.Euler(10f, 25f, 15f), paper);
        RoundPart(t, new Vector3(0.05f, 0.74f, 0.05f), new Vector3(0.07f, 0.06f, 0.075f), 0.028f, Quaternion.Euler(-20f, 70f, 5f), paper * 0.94f);
        RoundPart(t, new Vector3(0.01f, 0.75f, 0.0f), new Vector3(0.13f, 0.03f, 0.08f), 0.012f, Quaternion.Euler(0f, -30f, 18f), wrap);                // 과자 봉지
        RoundPart(t, new Vector3(0.09f, 0.745f, -0.06f), new Vector3(0.065f, 0.09f, 0.065f), 0.03f, Quaternion.Euler(0f, 0f, 78f), new Color(0.95f, 0.94f, 0.9f));   // 누운 컵
        RoundPart(t, new Vector3(-0.1f, 0.73f, -0.05f), new Vector3(0.12f, 0.02f, 0.05f), 0.008f, Quaternion.Euler(0, 40f, 0), new Color(0.3f, 0.55f, 0.85f));      // 빨대 비닐
        // 앞 바닥에 떨어진 것
        RoundPart(t, new Vector3(0.15f, 0.035f, 0.31f), new Vector3(0.075f, 0.065f, 0.07f), 0.03f, Quaternion.Euler(15f, 10f, 0), paper * 0.9f);
        RoundPart(t, new Vector3(-0.12f, 0.033f, 0.29f), new Vector3(0.065f, 0.088f, 0.065f), 0.03f, Quaternion.Euler(0f, 30f, 88f), new Color(0.95f, 0.94f, 0.9f));
        RoundPart(t, new Vector3(0.02f, 0.006f, 0.36f), new Vector3(0.11f, 0.008f, 0.07f), 0.003f, Quaternion.Euler(0, -15f, 0), wrap * 0.9f);
        return t;
    }

    // ------------------------------------------------------------ 담배 진열장 빈 칸

    // 눈높이 두 단의 몇 칸이 비어 진열장 뒤판이 보인다 (StoreGoods.Cigarettes: 단 y = 0.80 + r*0.235, 갑 x = 1.42 - k*0.0685)
    Transform CigGaps()
    {
        var t = Prop("Chore_CigGaps", Vector3.zero, 0f);
        var back = new Color(0.085f, 0.085f, 0.095f);
        System.Action<int, int, int> gap = (r, k0, n) =>
        {
            float y = 0.80f + r * 0.235f;
            float x1 = 1.42f - k0 * 0.0685f + 0.031f, x0 = 1.42f - (k0 + n - 1) * 0.0685f - 0.031f;
            RoundPart(t, new Vector3((x0 + x1) / 2f, y + 0.046f, -1.752f), new Vector3(x1 - x0, 0.094f, 0.102f), 0.002f, Quaternion.identity, back);
        };
        gap(2, 9, 3);
        gap(2, 25, 2);
        gap(3, 15, 4);
        gap(1, 31, 2);
        return t;
    }

    // ------------------------------------------------------------ 전자레인지 문·물받이 (PLAN_REVIEW O6)

    // 전자레인지는 장면에서 통짜 상자와 앞판 그림이다 (StoreGoods.Hotwater). 닦는 동안만 그것을 감추고, 속이 빈 몸통과 열리는 문으로 바꿔 세운다.
    readonly List<Renderer> microHidden = new List<Renderer>();
    readonly List<Transform> microDoors = new List<Transform>();
    Transform microRoot, trayBox;
    Vector3 trayHome, trayMessHome;
    const float MicroU0 = 0.25f, MicroU1 = 0.499f, MicroV0 = 0f, MicroV1 = 0.125f;   // 앞판 그림이 간판 지도에서 차지하는 자리 (Sign(..., 1792, 2048, 0.25, 0.499))
    const float MicroDoor = 0.325f;                                                    // 앞판 0.48 가운데 문 너비 (나머지는 조작판)

    IEnumerator MicrowaveOpen(float sec)
    {
        MicrowaveRestore();
        if (storeRoot == null || sec < 1.2f) yield break;
        Material bodyMat = null, faceMat = null;
        foreach (var r in storeRoot.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.name.StartsWith("Hotwater_Microwave")) continue;
            if (r.name == "Hotwater_Microwave") bodyMat = r.sharedMaterial;
            if (r.name == "Hotwater_MicrowaveFace") faceMat = r.sharedMaterial;
            if (r.enabled) { r.enabled = false; microHidden.Add(r); }
        }
        if (bodyMat == null || faceMat == null) { MicrowaveRestore(); yield break; }
        microRoot = new GameObject("Chore_Microwave").transform;
        microRoot.SetParent(storeRoot, false);
        var hw = StoreLayout.HotwaterStation;
        var liner = new Color(0.66f, 0.66f, 0.63f);
        for (int k = 0; k < 2; k++)
        {
            // 원점은 몸통 가운데 (0.5 × 0.28 × 0.38). 앞(+z)에서 볼 때 문은 왼쪽(+x), 조작판은 오른쪽(-x)
            var t = new GameObject("Microwave").transform;
            t.SetParent(microRoot, false);
            t.position = new Vector3(hw.x - 0.5f + k * 0.56f, 1.04f, hw.z - 0.04f);
            float split = 0.24f - MicroDoor;   // 문과 조작판의 경계 x
            MicroBox(t, new Vector3(0, 0.131f, 0), new Vector3(0.5f, 0.018f, 0.38f), bodyMat, Color.white);        // 지붕
            MicroBox(t, new Vector3(0, -0.131f, 0), new Vector3(0.5f, 0.018f, 0.38f), bodyMat, Color.white);       // 바닥
            MicroBox(t, new Vector3(0, 0, -0.181f), new Vector3(0.5f, 0.28f, 0.018f), bodyMat, Color.white);       // 뒤
            MicroBox(t, new Vector3(0.241f, 0, 0), new Vector3(0.018f, 0.28f, 0.38f), bodyMat, Color.white);       // 문 쪽 옆
            MicroBox(t, new Vector3((split - 0.25f) / 2f, 0, 0), new Vector3(split + 0.25f, 0.28f, 0.38f), bodyMat, Color.white);   // 조작판 뒤는 막혀 있다
            // 속: 밝은 법랑 벽과 유리 접시
            float cx = (split + 0.232f) / 2f, cw = 0.232f - split;
            MicroBox(t, new Vector3(cx, 0, -0.170f), new Vector3(cw, 0.244f, 0.004f), itemMaterial, liner);
            MicroBox(t, new Vector3(cx, 0.120f, 0.005f), new Vector3(cw, 0.004f, 0.35f), itemMaterial, liner * 0.92f);
            MicroBox(t, new Vector3(cx, -0.120f, 0.005f), new Vector3(cw, 0.004f, 0.35f), itemMaterial, liner * 0.86f);
            MicroBox(t, new Vector3(0.230f, 0, 0.005f), new Vector3(0.004f, 0.244f, 0.35f), itemMaterial, liner * 0.9f);
            MicroBox(t, new Vector3(split + 0.002f, 0, 0.005f), new Vector3(0.004f, 0.244f, 0.35f), itemMaterial, liner * 0.9f);
            Part(PrimitiveType.Cylinder, t, new Vector3(cx, -0.112f, 0.01f), new Vector3(0.25f, 0.003f, 0.25f), itemMaterial, new Color(0.80f, 0.86f, 0.86f));
            // 조작판: 앞판 그림의 오른쪽 조각
            MicroFace(t, new Vector3((split - 0.24f) / 2f, 0, 0.192f), split + 0.24f, 0.26f, MicroU0 + (MicroU1 - MicroU0) * (MicroDoor / 0.48f), MicroU1, faceMat, false);
            // 문: 경첩은 앞에서 볼 때 왼쪽 모서리. 바깥 면은 앞판 그림의 왼쪽 조각, 손잡이는 문에 붙어 같이 돈다
            var door = new GameObject("Microwave_Door").transform;
            door.SetParent(t, false);
            door.localPosition = new Vector3(0.24f, 0, 0.19f);
            MicroBox(door, new Vector3(-MicroDoor / 2f, 0, 0.007f), new Vector3(MicroDoor, 0.26f, 0.014f), bodyMat, Color.white);
            MicroFace(door, new Vector3(-MicroDoor / 2f, 0, 0.0145f), MicroDoor, 0.26f, MicroU0, MicroU0 + (MicroU1 - MicroU0) * (MicroDoor / 0.48f), faceMat, false);
            MicroBox(door, new Vector3(-MicroDoor / 2f, 0, -0.001f), new Vector3(MicroDoor - 0.05f, 0.19f, 0.002f), itemMaterial, new Color(0.10f, 0.11f, 0.12f));   // 안쪽 유리창
            MicroBox(door, new Vector3(-MicroDoor + 0.015f, 0, 0.026f), new Vector3(0.015f, 0.2f, 0.02f), itemMaterial, new Color(0.62f, 0.64f, 0.66f));
            microDoors.Add(door);
        }
        float open = 0.45f, close = 0.4f, hold = Mathf.Max(0.1f, sec - open - close - 0.15f);
        for (float e = 0; e < open; e += Time.deltaTime) { MicroSwing(Mathf.SmoothStep(0, 1, e / open)); yield return null; }
        MicroSwing(1f);
        if (fridgeDoor != null) Mix.At(fridgeDoor, microRoot.GetChild(0).position, 0.25f);
        yield return new WaitForSeconds(hold);
        for (float e = 0; e < close; e += Time.deltaTime) { MicroSwing(1f - Mathf.SmoothStep(0, 1, e / close)); yield return null; }
        MicrowaveRestore();
        choreTool = null;
    }

    // 문 둘을 연다 (0 닫힘 ~ 1 은 80°). 경첩이 +x 모서리이고 문은 -x 로 뻗어 있어, +y 로 돌면 앞(+z)으로 나온다
    void MicroSwing(float k)
    {
        foreach (var d in microDoors) if (d != null) d.localRotation = Quaternion.Euler(0, 80f * k, 0);
    }

    void MicrowaveRestore()
    {
        foreach (var r in microHidden) if (r != null) r.enabled = true;
        microHidden.Clear();
        microDoors.Clear();
        if (microRoot != null) Destroy(microRoot.gameObject);
        microRoot = null;
    }

    void MicroBox(Transform parent, Vector3 pos, Vector3 size, Material mat, Color tint)
    {
        Part(PrimitiveType.Cube, parent, pos, size, mat, tint).GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // 앞판 그림의 한 조각 (u0~u1). 면은 +z 를 본다
    void MicroFace(Transform parent, Vector3 pos, float w, float h, float u0, float u1, Material mat, bool flip)
    {
        var m = new Mesh { name = "MicroFace" };
        m.vertices = new[] { new Vector3(w / 2, -h / 2, 0), new Vector3(-w / 2, -h / 2, 0), new Vector3(-w / 2, h / 2, 0), new Vector3(w / 2, h / 2, 0) };
        m.uv = new[] { new Vector2(u0, MicroV0), new Vector2(u1, MicroV0), new Vector2(u1, MicroV1), new Vector2(u0, MicroV1) };
        m.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
        m.triangles = new[] { 0, 3, 2, 0, 2, 1 };   // +z 에서 보아 시계 방향
        m.RecalculateBounds();
        var go = new GameObject("Microwave_Face");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // 아이스크림 냉동고의 유리 뚜껑: 두 짝 가운데 내 쪽 한 짝을 다른 짝 위로 밀어 연다 (닫힌 유리 속으로 손이 들어가지 않게)
    Transform freezerLid;
    Vector3 lidHome, lidSize;
    float lidWide;   // 유리의 실제 너비 (크기가 메시에 구워져 있어 localScale 은 1 이다)

    // 열리는 쪽의 가운데, 상품 바로 위 (손이 갈 곳)
    Vector3 LidOpening(Vector3 eye)
    {
        var f = StoreLayout.Freezer;
        float sx = eye.x >= f.x ? 1f : -1f, dz = eye.z - f.z;
        return new Vector3(f.x + sx * 0.28f, 0.86f, f.z + Mathf.Clamp(dz, -0.14f, 0.14f));
    }

    bool LidFind()
    {
        foreach (var r in storeRoot.GetComponentsInChildren<MeshRenderer>()) if (r.name == "Freezer_Lid") freezerLid = r.transform;
        if (freezerLid == null) return false;
        lidHome = freezerLid.position;
        lidSize = freezerLid.localScale;
        lidWide = freezerLid.GetComponent<Renderer>().bounds.size.x;
        return true;
    }

    IEnumerator LidSlide(float sec)
    {
        LidRestore();
        var main = Camera.main;
        if (storeRoot == null || main == null || sec < 1f) yield break;
        if (!LidFind()) yield break;
        float sx = main.transform.position.x >= StoreLayout.Freezer.x ? 1f : -1f, move = 0.4f, hold = Mathf.Max(0.1f, sec - move * 2f - 0.1f);
        for (float e = 0; e < move; e += Time.deltaTime) { LidAt(sx, Mathf.SmoothStep(0, 1, e / move)); yield return null; }
        LidAt(sx, 1f);
        yield return new WaitForSeconds(hold);
        for (float e = 0; e < move; e += Time.deltaTime) { LidAt(sx, 1f - Mathf.SmoothStep(0, 1, e / move)); yield return null; }
        LidRestore();
        choreTool = null;
    }

    // 유리는 한 장으로 지어져 있다: 열린 만큼 줄이고 반대쪽으로 붙인다 (가운데 살은 제자리)
    void LidAt(float sx, float k)
    {
        if (freezerLid == null) return;
        float open = 0.5f * k;
        freezerLid.localScale = new Vector3(lidSize.x * (1f - open), lidSize.y, lidSize.z);
        freezerLid.position = lidHome - new Vector3(sx * lidWide * open * 0.5f, 0f, 0f);
    }

    void LidRestore()
    {
        if (freezerLid != null) { freezerLid.position = lidHome; freezerLid.localScale = lidSize; }
        freezerLid = null;
    }

    // 물받이를 앞으로 빼서 기울여 비우고 다시 끼운다 (고인 찻물은 물받이와 같이 움직인다)
    IEnumerator TrayPull(float sec)
    {
        TrayRestore();
        if (storeRoot == null || sec < 1.2f) yield break;
        foreach (var r in storeRoot.GetComponentsInChildren<MeshRenderer>()) if (r.name == "Hotwater_Tray") trayBox = r.transform;
        if (trayBox == null) yield break;
        trayHome = trayBox.position;
        if (trayMess != null) trayMessHome = trayMess.position;
        float move = 0.4f, hold = Mathf.Max(0.1f, sec - move * 2 - 0.15f);
        for (float e = 0; e < move; e += Time.deltaTime) { TrayAtK(Mathf.SmoothStep(0, 1, e / move), 0f); yield return null; }
        for (float e = 0; e < hold; e += Time.deltaTime) { TrayAtK(1f, Mathf.Sin(Mathf.Clamp01(e / hold) * Mathf.PI)); yield return null; }
        for (float e = 0; e < move; e += Time.deltaTime) { TrayAtK(1f - Mathf.SmoothStep(0, 1, e / move), 0f); yield return null; }
        TrayRestore();
        choreTool = null;
    }

    void TrayAtK(float k, float tilt)
    {
        if (trayBox == null) return;
        var off = new Vector3(0, 0.035f * k, 0.15f * k);
        trayBox.position = trayHome + off;
        trayBox.rotation = Quaternion.Euler(-16f * tilt, 0, 0);
        if (trayMess != null) { trayMess.position = trayMessHome + off; trayMess.rotation = trayBox.rotation; }
    }

    void TrayRestore()
    {
        if (trayBox != null) { trayBox.position = trayHome; trayBox.rotation = Quaternion.identity; }
        if (trayMess != null && trayBox != null) { trayMess.position = trayMessHome; trayMess.rotation = Quaternion.identity; }
        trayBox = null;
    }
}
