using UnityEngine;

// 신분증을 그림이 아니라 손에 든 플라스틱 카드처럼 보이게 하는 재료 (코드로 만든다, 처음 한 번만).
//   바탕: 옅은 하늘색 그라데이션 + 물결 잔무늬 두 겹 + 둥근 무늬(로제트) + 인쇄 알갱이
//   사진: 카드에 인쇄된 사진처럼 (채도·대비를 조금 낮추고, 잔무늬가 사진 위로 지나가고, 망점 결)
//   홀로그램: 사진 귀퉁이에 걸친 둥근 무늬, 마우스를 움직이면 무지개 빛이 바뀐다
//   코팅 광택·긁힌 자국·붉은 직인
// 실제 신분증의 나라 문장·보안 무늬를 그대로 본뜨지 않는다. 주민번호 뒷자리는 가린다 (IdCards.Number).
public static class IdCardArt
{
    public const int CW = 1024, CH = 646;          // 신분증 크기 비율 (85.6 × 54mm)
    static readonly Texture2D[] bases = new Texture2D[2];
    static Texture2D holoRings, holoPetals, gloss, wear, mottle;

    // 미리 만들기 (12-17, Steam 출시 전 최적화): 처음 신분증을 볼 때 이 그림들을 OnGUI 안에서 픽셀마다 계산해 화면이 멈췄다
    // (바탕 1024x646 두 장 + 홀로그램·광택·손때·인주). 게임을 켤 때(GameController.Awake) 픽셀 계산을 작업 스레드에 맡기고
    // (Unity API 를 쓰지 않는 계산이다), 끝난 것을 Update 에서 한 프레임에 하나씩 텍스처로 만든다(PrewarmStep).
    // 미리 만들기 전에 카드를 열면 예전처럼 그 자리에서 만든다(작업이 돌고 있으면 그 결과를 기다린다).
    static System.Threading.Tasks.Task<Color[]> jBase0, jBase1, jRings, jPetals, jGloss, jWear, jMottle;
    static bool prewarming;

    public static void Prewarm()
    {
        if (prewarming || bases[0] != null) return;
        prewarming = true;
        jBase0 = System.Threading.Tasks.Task.Run(() => BasePixels(false));
        jBase1 = System.Threading.Tasks.Task.Run(() => BasePixels(true));
        jRings = System.Threading.Tasks.Task.Run(() => HoloPixels(false));
        jPetals = System.Threading.Tasks.Task.Run(() => HoloPixels(true));
        jGloss = System.Threading.Tasks.Task.Run(() => GlossPixels());
        jWear = System.Threading.Tasks.Task.Run(() => WearPixels());
        jMottle = System.Threading.Tasks.Task.Run(() => MottlePixels());
    }

    // Update 에서: 픽셀 계산이 끝난 것 하나를 텍스처로 (OnGUI 밖)
    public static void PrewarmStep()
    {
        if (!prewarming) return;
        if (bases[0] == null) { if (Done(jBase0)) Base(false); return; }
        if (bases[1] == null) { if (Done(jBase1)) Base(true); return; }
        if (holoRings == null) { if (Done(jRings)) holoRings = Holo(false); return; }
        if (holoPetals == null) { if (Done(jPetals)) holoPetals = Holo(true); return; }
        if (gloss == null) { if (Done(jGloss)) gloss = Gloss(); return; }
        if (wear == null) { if (Done(jWear)) wear = Wear(); return; }
        if (mottle == null) { if (Done(jMottle)) mottle = Mottle(); return; }
        prewarming = false;
    }

    static bool Done(System.Threading.Tasks.Task t) { return t == null || t.IsCompleted; }

    // 작업 스레드의 결과 (없거나 실패했으면 null: 그 자리에서 계산한다)
    static Color[] Take(ref System.Threading.Tasks.Task<Color[]> job)
    {
        var j = job; job = null;
        if (j == null) return null;
        try { return j.Result; } catch { return null; }
    }

    static Texture2D MakeTex(Color[] px, int w, int h, bool mips, FilterMode filter, int aniso)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, mips) { filterMode = filter, wrapMode = TextureWrapMode.Clamp, anisoLevel = aniso };
        t.SetPixels(px);
        if (mips) t.Apply(true, true); else t.Apply();
        return t;
    }

    static float Frac(float v) { return v - Mathf.Floor(v); }
    static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
    static float Hash(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return (h & 0xffffff) / (float)0xffffff; } }

    // 가는 선: v 의 정수 자리에서 1, 폭 w (주기의 비율)
    static float Line(float v, float w) { return Smooth(0.5f - w, 0.5f, Mathf.Abs(Frac(v) - 0.5f)); }

    // 물결 잔무늬 (카드 좌표, 픽셀). 사진 위에도 같은 무늬가 이어지게 밖으로 꺼낸다.
    static float WaveA(float x, float y) { return Line((y + 10f * Mathf.Sin(x * 0.011f + 0.8f) + 6f * Mathf.Sin(x * 0.031f + 2.1f * Mathf.Sin(y * 0.004f))) / 9f, 0.085f); }
    static float WaveB(float x, float y) { return Line((y - 14f * Mathf.Sin(x * 0.0085f + 2.0f) - 4f * Mathf.Sin(x * 0.047f + 0.5f)) / 11f, 0.07f); }

    public static Texture2D Base(bool student)
    {
        int k = student ? 1 : 0;
        if (bases[k] != null) return bases[k];
        var px = (student ? Take(ref jBase1) : Take(ref jBase0)) ?? BasePixels(student);
        bases[k] = MakeTex(px, CW, CH, true, FilterMode.Trilinear, 4);
        return bases[k];
    }

    static Color[] BasePixels(bool student)
    {
        var top = student ? new Color(0.82f, 0.91f, 0.86f) : new Color(0.80f, 0.87f, 0.94f);
        var bottom = student ? new Color(0.95f, 0.97f, 0.95f) : new Color(0.95f, 0.96f, 0.975f);
        var inkA = student ? new Color(0.30f, 0.58f, 0.45f) : new Color(0.36f, 0.52f, 0.74f);
        var inkB = new Color(0.78f, 0.52f, 0.66f);
        var inkR = student ? new Color(0.25f, 0.52f, 0.50f) : new Color(0.30f, 0.60f, 0.66f);
        var px = new Color[CW * CH];
        Vector2 ro = new Vector2(CW * 0.42f, CH * 0.60f);   // 둥근 무늬 가운데
        for (int y = 0; y < CH; y++)
        {
            float v = y / (float)CH;
            for (int x = 0; x < CW; x++)
            {
                float u = x / (float)CW;
                var c = Color.Lerp(top, bottom, Mathf.Pow(v, 0.7f));
                // 가운데가 조금 밝다
                float glow = Mathf.Exp(-((u - 0.38f) * (u - 0.38f) * 5f + (v - 0.58f) * (v - 0.58f) * 7f));
                c = Color.Lerp(c, Color.white, 0.22f * glow);
                // 물결 잔무늬 두 겹
                c = Color.Lerp(c, inkA, 0.20f * WaveA(x, y));
                c = Color.Lerp(c, inkB, 0.10f * WaveB(x, y));
                // 둥근 무늬: 꽃잎 모양으로 출렁이는 동심원 두 겹이 엇갈린다
                float dx = x - ro.x, dy = y - ro.y, r = Mathf.Sqrt(dx * dx + dy * dy), th = Mathf.Atan2(dy, dx);
                if (r < 200f)
                {
                    float fade = Smooth(30f, 60f, r) * (1f - Smooth(150f, 195f, r));
                    float a1 = Line((r - 9f * Mathf.Sin(16f * th)) / 7f, 0.09f);
                    float a2 = Line((r - 9f * Mathf.Sin(16f * th + Mathf.PI)) / 7f, 0.09f);
                    float spokes = Line(th / (Mathf.PI * 2f) * 48f + r * 0.012f, 0.06f) * Smooth(60f, 90f, r) * (1f - Smooth(120f, 150f, r));
                    c = Color.Lerp(c, inkR, fade * (0.16f * a1 + 0.08f * spokes));
                    c = Color.Lerp(c, inkA, fade * 0.12f * a2);
                }
                // 인쇄 알갱이와 가장자리의 어두움
                float n = (Hash(x, y) - 0.5f) * 0.022f + (Hash(x >> 3, y >> 3) - 0.5f) * 0.012f;
                float edge = Mathf.Min(Mathf.Min(u, 1f - u) * 1.6f, Mathf.Min(v, 1f - v));
                float dark = 1f - 0.05f * (1f - Smooth(0f, 0.06f, edge));
                c = new Color((c.r + n) * dark, (c.g + n) * dark, (c.b + n) * dark, 1f);
                px[(CH - 1 - y) * CW + x] = c;   // 텍스처는 아래가 0
            }
        }
        return px;
    }

    // 카드에 인쇄된 사진처럼: 텍스처를 그 자리에서 바꾼다 (읽을 수 없는 텍스처는 그대로)
    public static Texture2D Print(Texture2D t)
    {
        if (t == null || !t.isReadable) return t;
        var px = t.GetPixels();
        PrintPixels(px, t.width, t.height);
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    // Print 의 픽셀 계산 (Unity API 를 쓰지 않아 작업 스레드에서도 된다: GameController 의 신분증 사진)
    public static void PrintPixels(Color[] px, int w, int h)
    {
        float s = 448f / Mathf.Max(1, w);   // 잔무늬를 카드와 비슷한 굵기로
        var tint = new Color(0.97f, 0.985f, 1.02f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                var c = px[i];
                float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                c = Color.Lerp(c, new Color(l, l, l), 0.14f);                         // 채도를 조금
                c = new Color((c.r - 0.5f) * 0.88f + 0.52f, (c.g - 0.5f) * 0.88f + 0.52f, (c.b - 0.5f) * 0.88f + 0.53f);   // 대비를 조금, 검정이 들뜨게
                c = new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b);
                float yy = (h - 1 - y) * s, xx = x * s + 700f;                         // 카드 오른쪽의 잔무늬가 사진 위로 이어진다
                float wave = WaveA(xx, yy + 40f);
                c = Color.Lerp(c, new Color(0.55f, 0.66f, 0.82f), 0.09f * wave);
                // 망점과 알갱이
                float dot = (Mathf.Sin(x * 1.9f) * Mathf.Sin(y * 1.9f)) * 0.012f;
                float n = (Hash(x + 91, y + 17) - 0.5f) * 0.035f;
                c = new Color(c.r + dot + n, c.g + dot + n, c.b + dot + n, 1f);
                // 가장자리 한 줄은 바탕에 스민다
                if (x == 0 || y == 0 || x == w - 1 || y == h - 1) c = Color.Lerp(c, new Color(0.85f, 0.89f, 0.94f), 0.5f);
                px[i] = c;
            }
    }

    // 홀로그램: 고리(rings)와 꽃잎(petals)을 따로 만들어 다른 빛깔로 겹친다
    const int HoloN = 256;

    static Texture2D Holo(bool petals)
    {
        var px = (petals ? Take(ref jPetals) : Take(ref jRings)) ?? HoloPixels(petals);
        return MakeTex(px, HoloN, HoloN, true, FilterMode.Trilinear, 1);
    }

    static Color[] HoloPixels(bool petals)
    {
        const int N = HoloN;
        var px = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = x - N / 2f + 0.5f, dy = y - N / 2f + 0.5f, r = Mathf.Sqrt(dx * dx + dy * dy), th = Mathf.Atan2(dy, dx);
                float a;
                if (petals) a = Line((r - 14f * Mathf.Abs(Mathf.Sin(6f * th))) / 10f, 0.11f) * Smooth(20f, 34f, r) * (1f - Smooth(96f, 124f, r));
                else a = (Line(r / 6f, 0.12f) * 0.7f + Line(th / (Mathf.PI * 2f) * 72f, 0.08f) * 0.35f) * Smooth(8f, 20f, r) * (1f - Smooth(104f, 126f, r));
                px[y * N + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            }
        return px;
    }

    // 코팅 광택: 비스듬한 넓은 띠 (가로로 밀어서 움직인다)
    const int GlossW = 256, GlossH = 128;

    static Texture2D Gloss()
    {
        return MakeTex(Take(ref jGloss) ?? GlossPixels(), GlossW, GlossH, false, FilterMode.Bilinear, 1);
    }

    static Color[] GlossPixels()
    {
        const int GW = GlossW, GH = GlossH;
        var px = new Color[GW * GH];
        for (int y = 0; y < GH; y++)
            for (int x = 0; x < GW; x++)
            {
                float d = (x - GW * 0.5f) + (y - GH * 0.5f) * 0.9f;   // 비스듬한 거리
                float a = Mathf.Exp(-d * d / (2f * 26f * 26f)) * 0.9f + Mathf.Exp(-(d - 46f) * (d - 46f) / (2f * 6f * 6f)) * 0.35f;
                px[y * GW + x] = new Color(1f, 1f, 1f, a);
            }
        return px;
    }

    // 손때: 가는 긁힘(빛을 받아 밝다)과 작은 얼룩
    const int WearW = 512, WearH = 323;

    static Texture2D Wear()
    {
        return MakeTex(Take(ref jWear) ?? WearPixels(), WearW, WearH, false, FilterMode.Bilinear, 1);
    }

    static Color[] WearPixels()
    {
        const int WW = WearW, WH = WearH;
        var px = new Color[WW * WH];
        var rng = new System.Random(7);
        for (int i = 0; i < px.Length; i++) px[i] = new Color(1f, 1f, 1f, 0f);
        for (int s = 0; s < 70; s++)
        {
            float x = (float)rng.NextDouble() * WW, y = (float)rng.NextDouble() * WH;
            float ang = (float)(rng.NextDouble() * Mathf.PI * 2f), len = 6f + (float)rng.NextDouble() * 40f, bend = ((float)rng.NextDouble() - 0.5f) * 0.04f;
            float alpha = 0.10f + (float)rng.NextDouble() * 0.25f;
            for (float k = 0; k < len; k += 0.5f)
            {
                ang += bend;
                x += Mathf.Cos(ang) * 0.5f; y += Mathf.Sin(ang) * 0.5f;
                int ix = (int)x, iy = (int)y;
                if (ix < 0 || iy < 0 || ix >= WW || iy >= WH) break;
                float fade = Mathf.Sin(k / len * Mathf.PI);
                var c = px[iy * WW + ix]; c.a = Mathf.Max(c.a, alpha * fade); px[iy * WW + ix] = c;
            }
        }
        for (int s = 0; s < 40; s++)   // 작은 얼룩 (어둡게)
        {
            int cx = rng.Next(WW), cy = rng.Next(WH); float r = 0.8f + (float)rng.NextDouble() * 1.8f;
            for (int y = cy - 3; y <= cy + 3; y++)
                for (int x = cx - 3; x <= cx + 3; x++)
                {
                    if (x < 0 || y < 0 || x >= WW || y >= WH) continue;
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    float a = Mathf.Clamp01(r - d) * 0.25f;
                    if (a > px[y * WW + x].a) px[y * WW + x] = new Color(0.2f, 0.2f, 0.25f, a);
                }
        }
        return px;
    }

    // 직인의 인주 얼룩: 바탕색 점으로 붉은 글씨에 빈 곳을 낸다
    const int MottleN = 96;

    static Texture2D Mottle()
    {
        return MakeTex(Take(ref jMottle) ?? MottlePixels(), MottleN, MottleN, false, FilterMode.Bilinear, 1);
    }

    static Color[] MottlePixels()
    {
        const int N = MottleN;
        var px = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float n = Hash(x, y) * 0.5f + Hash(x >> 2, y >> 2) * 0.35f + Hash(x >> 4, y >> 4) * 0.15f;
                px[y * N + x] = new Color(1f, 1f, 1f, Smooth(0.62f, 0.86f, n) * 0.85f);
            }
        return px;
    }

    // ------------------------------------------------------------ 그리기 (가상 좌표)

    // 카드 한 장: 바탕 → (호출한 쪽이 글씨·사진) → Finish 로 홀로그램·광택·긁힘
    public static void Card(Rect r, bool student)
    {
        Ui.Shadow(r, 18f, new Color(0f, 0f, 0f, 0.62f), 8f);
        Ui.Image(r, Base(student), Color.white, 14f);
    }

    public static void Photo(Rect r, Texture photo)
    {
        if (photo == null) return;
        Ui.Box(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), new Color(0.55f, 0.6f, 0.68f, 0.35f));
        Ui.Image(r, photo, Color.white);
    }

    // 붉은 직인: 테두리 두 줄 안에 두 줄 글씨, 인주가 덜 묻은 자리
    public static void Seal(Rect r, string line1, string line2, Color paper)
    {
        var red = new Color(0.80f, 0.12f, 0.10f, 0.82f);
        Ui.Outline(r, red, 2.2f, 2f);
        Ui.Outline(new Rect(r.x + 3.5f, r.y + 3.5f, r.width - 7f, r.height - 7f), new Color(red.r, red.g, red.b, 0.6f), 1f, 1f);
        var st = Ui.St(Mathf.Max(8, Mathf.RoundToInt(r.height * 0.27f)), true, TextAnchor.MiddleCenter, true, false);
        var r1 = new Rect(r.x, r.y + r.height * 0.14f, r.width, r.height * 0.36f);
        var r2 = new Rect(r.x, r.y + r.height * 0.50f, r.width, r.height * 0.36f);
        Ui.Label(r1, line1, Ui.Shrink(r1, line1, st, 6), red);   // 번역(Gwangjin-gu 등)은 도장 안에 들게 줄인다. 한국어는 그대로
        Ui.Label(r2, line2, Ui.Shrink(r2, line2, st, 6), red);
        if (mottle == null) mottle = Mottle();
        Ui.Image(r, mottle, new Color(paper.r, paper.g, paper.b, 0.9f));
    }

    // 홀로그램·코팅 광택·손때. holo: 홀로그램 둥근 무늬의 가운데와 반지름
    public static void Finish(Rect r, Vector2 holo, float holoR)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (holoRings == null) holoRings = Holo(false);
        if (holoPetals == null) holoPetals = Holo(true);
        if (gloss == null) gloss = Gloss();
        if (wear == null) wear = Wear();
        // 기울기는 고정 (12-08: 예전엔 마우스를 따라 광택 띠가 미끄러졌다. 눌러서 하는 것이 없는 카드라 마우스에 반응하지 않고,
        // 광택이 사진·생년월일 위로 지나가지 않게 오른쪽 위 모서리 쪽에 둔다). 홀로그램 빛깔만 천천히 돈다
        const float tiltX = -0.75f, tiltY = -0.4f;
        float hue = Frac(0.55f + tiltX * 0.35f + tiltY * 0.15f + GameTime.Now * 0.02f);
        var hr = new Rect(holo.x - holoR, holo.y - holoR, holoR * 2f, holoR * 2f);
        var c1 = Color.HSVToRGB(hue, 0.55f, 1f); c1.a = 0.26f;
        var c2 = Color.HSVToRGB(Frac(hue + 0.38f), 0.6f, 1f); c2.a = 0.30f;
        Ui.Image(hr, holoRings, c1);
        Ui.Image(hr, holoPetals, c2);
        // 비스듬한 광택 띠: 마우스를 따라 미끄러진다
        Ui.ImageUV(r, gloss, new Rect(-tiltX * 0.45f, 0f, 1f, 1f), new Color(1f, 1f, 1f, 0.16f), 14f);
        Ui.Image(r, wear, new Color(1f, 1f, 1f, 0.9f), 14f);
        // 카드 가장자리: 바깥은 어둡게, 안쪽 한 줄은 밝게 (두께)
        Ui.Outline(r, new Color(0f, 0f, 0f, 0.30f), 1f, 14f);
        Ui.Outline(new Rect(r.x + 1.5f, r.y + 1.5f, r.width - 3f, r.height - 3f), new Color(1f, 1f, 1f, 0.45f), 1f, 12.5f);
    }
}
