using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 워크인 냉장고 잡무의 이상 변형 walkin_posters (12-07, GameController.Chores.cs 가 부른다).
//  워크인 안에서 일을 시작하면 조금 뒤 매장 앞쪽에서 누가 출입문 유리를 두드린다 (워크인 벽 너머라 먹먹하다).
//  두드림이 그치면 유리를 따라 옮겨 가며 손바닥으로 종이를 탁, 탁 붙이는 소리. 그 사이(유리가 안 보일 때)
//  출입문 양옆 유리 바깥면에 실종 전단이 '안쪽을 보고' 빽빽하게 붙는다. 전부 내 얼굴(CCTV 속 나, clerk)이고
//  실종 일시는 그날 새벽이다 (Posters/missing_me_4..7, Tools/story/posters.py). 이름 자리는 번져서 읽을 수 없다.
//  순찰 신고로 찾는 이상현상이다 (놓치면 위험도). 4일차부터라 신고해도 기록만 되고 그대로 붙어 있다. 순찰이 끝나면 없다.
public partial class StoreWorld
{
    public const float MyPostersSlapAfter = 3.6f;   // 두드리기 시작해서 종이 붙이는 소리가 나기까지 (GameController 가 이때 전단을 켠다)
    const float MyPosterW = 0.3f, MyPosterH = 0.42f;
    static AudioClip paperSlap;
    static readonly float[] MyPosterXs = { -4.6f, -3.2f, -1.6f, 1.6f, 3.2f, 4.6f };   // 보이는지 재는 유리 자리

    public void MyPostersKnock() { Run(MyPostersKnockRun()); }

    IEnumerator MyPostersKnockRun()
    {
        if (glassKnock == null) glassKnock = GlassKnockClip();
        if (paperSlap == null) paperSlap = PaperSlapClip();
        float front = StoreLayout.FrontZ + 0.07f;
        var door = new Vector3(0f, 1.3f, front);
        // 출입문 유리를 똑똑똑 … 한 번 더, 이번엔 양옆 유리에서도
        Muffle(ScareSound(door, glassKnock, 1f, 3f, 30f));
        yield return new WaitForSeconds(glassKnock.length + 0.55f);
        Muffle(ScareSound(door + new Vector3(-1.3f, 0.1f, 0f), glassKnock, 0.9f, 3f, 30f)).pitch = 0.94f;
        yield return new WaitForSeconds(0.45f);
        Muffle(ScareSound(door + new Vector3(1.6f, -0.1f, 0f), glassKnock, 0.9f, 3f, 30f)).pitch = 1.04f;
        float slapAt = Time.time + Mathf.Max(0.3f, MyPostersSlapAfter - (glassKnock.length + 1.0f));
        while (Time.time < slapAt) yield return null;
        // 손바닥으로 종이를 유리에 탁, 탁 붙인다: 한쪽 끝에서 시작해 유리를 따라 옮겨 가고, 점점 빨라지며 여러 곳에서 겹친다
        float side = Random.value < 0.5f ? -1f : 1f;
        int n = Random.Range(14, 19);
        for (int i = 0; i < n; i++)
        {
            float k = i / (float)(n - 1);
            float x = side * Mathf.Lerp(5.2f, -5.2f, k) + Random.Range(-0.6f, 0.6f);
            if (Mathf.Abs(x) < 0.85f) x = Mathf.Sign(x == 0f ? 1f : x) * 0.95f;
            var at = new Vector3(x, Random.Range(0.7f, 2.2f), front);
            var s = Muffle(ScareSound(at, paperSlap, Random.Range(0.75f, 1f), 2.5f, 26f));
            s.pitch = Random.Range(0.9f, 1.1f);
            yield return new WaitForSeconds(Mathf.Lerp(0.42f, 0.11f, k) * Random.Range(0.8f, 1.2f));
        }
    }

    // 워크인 안에서 들으면 벽 너머라 먹먹하다
    AudioSource Muffle(AudioSource s)
    {
        if (s != null && InWalkIn)
        {
            var lp = s.gameObject.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = 1600f;
        }
        return s;
    }

    bool ActivateMyPosters(string kind, Anomaly a, Transform root)
    {
        var mat = PosterMaterial("missing_me_" + Mathf.Clamp(Day, 4, 7));
        float front = StoreLayout.FrontZ;
        float[] mullions = { -4.75f, 2.6f, 4.4f };
        float[] rows = { 0.64f, 1.06f, 1.48f, 1.9f, 2.3f };
        int count = 0;
        if (mat != null)
            foreach (float sd in new[] { -1f, 1f })
                for (float x = 0.98f; x < StoreLayout.HalfWidth - 0.2f; x += Random.Range(0.31f, 0.35f))
                    foreach (float row in rows)
                    {
                        if (Random.value < 0.1f) continue;   // 듬성듬성 빈 데가 있다 (사람 손으로 붙였다)
                        float px = sd * x + Random.Range(-0.03f, 0.03f), py = row + Random.Range(-0.04f, 0.04f);
                        bool clash = false;
                        foreach (float m in mullions) if (Mathf.Abs(px - m) < MyPosterW / 2f + 0.05f) clash = true;   // 알루미늄 창살에 걸리지 않게
                        if (clash || py + MyPosterH / 2f > 2.56f) continue;
                        float s = Random.Range(0.97f, 1.03f);
                        // 유리 바깥면에서 안쪽을 보고 붙었다 (인쇄면이 매장 쪽). 겹친 것끼리 깜빡이지 않게 조금씩 띄운다
                        var q = PosterQuad("Odd_MyPoster", new Vector3(px, py, front + 0.066f - count * 0.0002f), Quaternion.Euler(0, 0, Random.Range(-5f, 5f)),
                                           new Vector3(MyPosterW * s, MyPosterH * s, 1f), mat);
                        q.transform.SetParent(root, true);
                        count++;
                    }
        float cx = (0.85f + StoreLayout.HalfWidth) / 2f;
        foreach (float sd in new[] { -1f, 1f })
            Target(kind, a, root, new Vector3(sd * cx, 1.45f, front - 0.05f), new Vector3(StoreLayout.HalfWidth - 0.85f, 2.3f, 0.3f), Lang.T("유리창"));
        where[kind] = Lang.F("출입문 양옆 유리창 ({0}장)", count);
        return true;
    }

    // 지금 매장 앞 유리가 눈에 들어오는가.
    //  strict (전단이 생길 때): 화면에 걸리기만 해도 본 것으로 친다. 워크인의 빈 냉장고 칸 너머로 매장 앞쪽이 비스듬히 보이는데,
    //    냉장고 유리문에도 충돌체가 있어서 가리는 것까지 보면 보는 앞에서 생긴다.
    //  아니면 (처음 봤을 때 한 줄): 진열대 등에 가리지 않고 보여야 한다.
    bool MyPostersGlassSeen(float maxDist, bool strict)
    {
        var cam = Camera.main;
        if (cam == null) return false;
        foreach (float x in MyPosterXs)
            foreach (float y in strict ? new[] { 0.8f, 1.45f, 2.1f } : new[] { 1.45f })
            {
                var p = new Vector3(x, y, StoreLayout.FrontZ - 0.25f);
                if (Vector3.Distance(cam.transform.position, p) > maxDist) continue;
                if (!strict) { if (ScareSeen(p)) return true; continue; }
                var v = cam.WorldToViewportPoint(p);
                if (v.z > 0.1f && v.x > -0.08f && v.x < 1.08f && v.y > -0.08f && v.y < 1.08f) return true;
            }
        return false;
    }

    public bool MyPostersInSight()
    {
        return anomalies.ContainsKey("walkin_posters") && !InWalkIn && MyPostersGlassSeen(9f, false);
    }

    // 손바닥으로 종이를 유리에 붙이는 소리: 판유리가 낮게 '퉁' + 종이가 눌리며 바스락
    static AudioClip PaperSlapClip()
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.34f)];
        var rng = new System.Random(57);
        float prev = 0f, hp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float w = (float)rng.NextDouble() * 2f - 1f;
            hp = 0.6f * hp + (w - prev); prev = w;
            float thump = Mathf.Sin(2 * Mathf.PI * 92f * t) * Mathf.Exp(-t * 26f) * 0.9f + Mathf.Sin(2 * Mathf.PI * 205f * t) * Mathf.Exp(-t * 38f) * 0.45f;
            float ring = Mathf.Sin(2 * Mathf.PI * 1580f * t) * Mathf.Exp(-t * 32f) * 0.12f;
            float paper = hp * (Mathf.Exp(-t * 70f) * 0.5f + Mathf.Exp(-Mathf.Abs(t - 0.07f) * 90f) * 0.18f);
            d[i] = thump + ring + paper;
        }
        return MakeClip("paper_slap", d);
    }
}
