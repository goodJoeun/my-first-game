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
        mop = binOverflow = cigGaps = trayMess = soupSpill = freezerFrost = null;
        smudges.Clear();
    }

    // ChoreWork 에서: 하는 동안 도구가 움직인다
    void ChoreToolWork(string key, float sec)
    {
        if (choreTool != null) StopCoroutine(choreTool);
        choreTool = null;
        if (key == "clean.mop" && mop != null) choreTool = StartCoroutine(MopSweep(sec));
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
                if (trayMess != null) Destroy(trayMess.gameObject);
                trayMess = null;
                break;
            case "trash.soup":
                if (soupSpill != null) Destroy(soupSpill.gameObject);
                soupSpill = null;
                break;
            case "restock.ice":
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
        RoundPart(mop, new Vector3(0, 0.70f, 0), new Vector3(0.026f, 1.30f, 0.026f), 0.012f, Quaternion.identity, stick);                          // 자루
        RoundPart(mop, new Vector3(0, 1.31f, 0), new Vector3(0.034f, 0.16f, 0.034f), 0.015f, Quaternion.identity, new Color(0.16f, 0.32f, 0.62f));  // 손잡이
        RoundPart(mop, new Vector3(0, 0.055f, 0), new Vector3(0.10f, 0.04f, 0.06f), 0.015f, Quaternion.identity, grey);                            // 머리 꽂이
        var cloth = new Color(0.80f, 0.79f, 0.74f);
        for (int k = 0; k < 9; k++)   // 늘어진 걸레 가닥
        {
            float x = -0.17f + k * 0.0425f;
            RoundPart(mop, new Vector3(x, 0.022f, Random.Range(-0.012f, 0.012f)), new Vector3(0.05f, 0.04f, 0.13f + Random.Range(-0.02f, 0.03f)), 0.018f,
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
        }
        var size = new Dictionary<Transform, float>();
        foreach (var s in smudges) if (s != null) size[s] = 1f;
        float t = 0f;
        while (t < sec && mop != null)
        {
            t += Time.deltaTime;
            float drift = Mathf.Lerp(-0.25f, 0.25f, t / sec);                  // 문지르며 조금씩 옆으로 옮겨 간다
            var head = center + right * (Mathf.Sin(t * 5.4f) * 0.48f + drift) + fwd * (Mathf.Sin(t * 2.7f) * 0.16f);
            var hand = ct.position + fwd * 0.38f + right * 0.10f - Vector3.up * 0.52f;   // 자루 끝은 내 손 (화면 아래)
            var along = (hand - head).normalized;
            mop.position = head;
            mop.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(fwd, along), along);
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
}
