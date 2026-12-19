using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

// 화면 UI 의 테마와 그리기 도구 (IMGUI).
// 좌표는 가상 해상도(높이 720) 단위로 받아서 그릴 때 실제 픽셀로 바꾼다. GUI.matrix 로 키우면 글자가 흐려지므로
// 글자 크기도 화면 높이에 맞춰 다시 만든다 (1080p 에서도 글자가 또렷하다).
public static class Ui
{
    public const float VirtualHeight = 720f;

    public static float S = 1f;                       // 가상 → 픽셀 배율
    public static float W = 1280f, H = VirtualHeight;  // 가상 화면 크기
    public static bool Interactive = true;            // false 면 마우스 올림·클릭을 받지 않는다 (수칙 노트 밑 화면)

    // ------------------------------------------------------------ 색
    public static readonly Color Text = new Color(0.93f, 0.91f, 0.87f);
    public static readonly Color Dim = new Color(0.68f, 0.68f, 0.72f);
    public static readonly Color Mute = new Color(0.48f, 0.49f, 0.54f);
    static readonly Color HintInk = new Color(0.82f, 0.82f, 0.85f);
    public static readonly Color PanelFill = new Color(0.032f, 0.036f, 0.046f, 0.88f);
    public static readonly Color PanelEdge = new Color(1f, 1f, 1f, 0.10f);
    public static readonly Color Accent = new Color(0.97f, 0.73f, 0.32f);   // 새벽 가로등 같은 호박색
    public static readonly Color Danger = new Color(0.90f, 0.29f, 0.24f);
    public static readonly Color Calm = new Color(0.48f, 0.80f, 0.70f);
    public static readonly Color Paper = new Color(0.95f, 0.92f, 0.84f);
    public static readonly Color Ink = new Color(0.13f, 0.11f, 0.09f);
    public static readonly Color InkSoft = new Color(0.32f, 0.28f, 0.23f);

    public static Color A(Color c, float a) { c.a *= a; return c; }

    public static Font Sans, Serif;
    static Font sansBold;   // 넣은 굵은 고딕 (NotoSansKR-Bold). Unity 는 굵게를 같은 이름의 다른 파일에서 찾지 않고 획을 부풀려 흉내 내서, 굵은 글자 모양은 이 글꼴로 따로 그린다
    static bool bundledFonts;
    // 크레딧의 글꼴 줄 (UI/GameController.EndingsScreen.cs)
    public static string FontCredit { get { return bundledFonts ? "Noto Sans KR · Noto Serif KR (SIL Open Font License 1.1)" : Lang.T("맑은 고딕 · 바탕 (Windows 글꼴)"); } }
    static GUISkin skin;
    static Texture2D shadowTex, fadeVTex, fadeHTex, vignetteTex, grainTex, thumbTex, trackTex;
    static AudioSource audio;
    static AudioClip clickClip, hoverClip, paperClip, buzzClip;

    // ------------------------------------------------------------ 한 프레임

    public static void Begin(GameObject host)
    {
        if (skin == null) Init(host);
        S = Screen.height / VirtualHeight;
        W = Screen.width / S;
        H = VirtualHeight;
        GUI.matrix = Matrix4x4.identity;
        GUI.skin = skin;
        float sw = Mathf.Max(4f, Mathf.Round(6f * S));
        skin.verticalScrollbar.fixedWidth = sw;
        skin.verticalScrollbarThumb.fixedWidth = sw;
        Interactive = true;
    }

    // 마우스가 버튼·패널 위에 있다 (지난 화면 그리기 기준). 계산대 시점은 이때 화면 가장자리로 돌지 않는다.
    public static bool PointerOnUi;
    static bool pointerNow;
    static void MarkPointer(Rect r) { if (Repaint && P(r).Contains(Event.current.mousePosition)) pointerNow = true; }

    public static void End()
    {
        if (Event.current.type == EventType.Repaint) { hotLast = hotNow; hotNow = 0; PointerOnUi = pointerNow; pointerNow = false; }
        GUI.color = Color.white;
        GUI.backgroundColor = Color.white;
        GUI.enabled = true;
    }

    static bool Repaint { get { return Event.current.type == EventType.Repaint; } }

    // 나타나는 정도 (0→1). since 는 나타나기 시작한 뒤 지난 시간.
    public static float Appear(float since, float duration = 0.3f)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(since / duration));
    }

    public static float Pulse(float speed, float phase = 0f)
    {
        return 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed + phase);
    }

    // ------------------------------------------------------------ 준비

    static void Init(GameObject host)
    {
        // 게임에 넣은 글꼴(Resources/Fonts/NotoSansKR·NotoSerifKR, SIL OFL)이 있으면 그것 (PLAN_STEAM 6-1: Steam Deck 처럼 맑은 고딕이 없는 곳).
        // 없으면 OS 글꼴: 맑은 고딕이 없는 PC 는 다음 이름으로 넘어간다. 명조는 제목·수칙 머리글·메모에만 쓴다.
        var sans = Resources.Load<Font>("Fonts/NotoSansKR");
        var serif = Resources.Load<Font>("Fonts/NotoSerifKR");
        bundledFonts = sans != null && serif != null;
        sansBold = sans != null ? Resources.Load<Font>("Fonts/NotoSansKR-Bold") : null;
        Sans = sans != null ? sans : Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 20);   // lang:ko
        Serif = serif != null ? serif : Font.CreateDynamicFontFromOSFont(new[] { "Batang", "바탕", "AppleMyungjo", "Noto Serif CJK KR", "Malgun Gothic" }, 40);   // lang:ko

        shadowTex = MakeShadow();
        fadeVTex = MakeFade(true);
        fadeHTex = MakeFade(false);
        vignetteTex = MakeVignette();
        grainTex = MakeGrain();
        thumbTex = Solid(new Color(1f, 1f, 1f, 0.32f));
        trackTex = Solid(new Color(1f, 1f, 1f, 0.06f));

        skin = Object.Instantiate(GUI.skin);
        skin.hideFlags = HideFlags.HideAndDontSave;
        // 얇은 스크롤바 (위아래 화살표 없음). 색은 GUI.backgroundColor 로 바꾼다.
        var track = skin.verticalScrollbar;
        track.normal.background = trackTex;
        track.border = new RectOffset(0, 0, 0, 0);
        track.margin = new RectOffset(0, 0, 0, 0);
        track.padding = new RectOffset(0, 0, 0, 0);
        var thumb = skin.verticalScrollbarThumb;
        thumb.normal.background = thumb.hover.background = thumb.active.background = thumbTex;
        thumb.border = new RectOffset(0, 0, 0, 0);
        thumb.margin = new RectOffset(0, 0, 0, 0);
        thumb.padding = new RectOffset(0, 0, 0, 0);
        foreach (var b in new[] { skin.verticalScrollbarUpButton, skin.verticalScrollbarDownButton })
        {
            b.fixedHeight = 0f; b.fixedWidth = 0f;
            b.normal.background = null; b.hover.background = null; b.active.background = null;
            b.margin = new RectOffset(0, 0, 0, 0); b.padding = new RectOffset(0, 0, 0, 0); b.border = new RectOffset(0, 0, 0, 0);
        }

        InitAudio(host);
    }

    static Texture2D NewTex(int w, int h, TextureWrapMode wrap)
    {
        return new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = wrap,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave,
        };
    }

    static Texture2D Solid(Color c)
    {
        var t = NewTex(2, 2, TextureWrapMode.Clamp);
        t.SetPixels(new[] { c, c, c, c });
        t.Apply();
        return t;
    }

    // 부드러운 그림자: 가운데가 진하고 가장자리 Blur 만큼 옅어진다 (9등분해서 늘려 쓴다)
    const int ShadowN = 64, ShadowB = 24;
    static Texture2D MakeShadow()
    {
        var t = NewTex(ShadowN, ShadowN, TextureWrapMode.Clamp);
        var px = new Color32[ShadowN * ShadowN];
        for (int y = 0; y < ShadowN; y++)
            for (int x = 0; x < ShadowN; x++)
            {
                float cx = x + 0.5f, cy = y + 0.5f;
                float dx = Mathf.Max(ShadowB - cx, 0f, cx - (ShadowN - ShadowB));
                float dy = Mathf.Max(ShadowB - cy, 0f, cy - (ShadowN - ShadowB));
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / ShadowB);
                a = a * a * (3f - 2f * a);
                px[y * ShadowN + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    // vertical: 위가 진하고 아래로 옅어짐. 아니면 왼쪽이 진하고 오른쪽으로 옅어짐.
    static Texture2D MakeFade(bool vertical)
    {
        const int N = 128;
        var t = NewTex(vertical ? 1 : N, vertical ? N : 1, TextureWrapMode.Clamp);
        for (int i = 0; i < N; i++)
        {
            float f = i / (N - 1f);
            float a = vertical ? f : 1f - f;   // 텍스처 0번 줄이 화면 아래
            a = a * a * (3f - 2f * a);
            if (vertical) t.SetPixel(0, i, new Color(1, 1, 1, a)); else t.SetPixel(i, 0, new Color(1, 1, 1, a));
        }
        t.Apply();
        return t;
    }

    static Texture2D MakeVignette()
    {
        const int N = 128;
        var t = NewTex(N, N, TextureWrapMode.Clamp);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float nx = x / (N - 1f) * 2f - 1f, ny = y / (N - 1f) * 2f - 1f;
                float d = Mathf.Sqrt(nx * nx + ny * ny);
                float a = Mathf.Clamp01((d - 0.55f) / 0.85f);
                a = Mathf.Pow(a * a * (3f - 2f * a), 1.2f);
                t.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        t.Apply();
        return t;
    }

    // 종이 결: 잔 알갱이 + 섬유처럼 가로로 늘어진 얼룩
    static Texture2D MakeGrain()
    {
        const int N = 128;
        var t = NewTex(N, N, TextureWrapMode.Repeat);
        var rng = new System.Random(7);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float fine = (float)rng.NextDouble();
                float fiber = Mathf.PerlinNoise(x * 0.05f + 3.1f, y * 0.35f + 1.7f);
                float blot = Mathf.PerlinNoise(x * 0.03f + 9.4f, y * 0.03f + 4.2f);
                float a = Mathf.Clamp01(fine * 0.45f + fiber * 0.35f + blot * 0.35f - 0.25f);
                t.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        t.Apply();
        return t;
    }

    // ------------------------------------------------------------ 효과음 (합성)

    static void InitAudio(GameObject host)
    {
        if (host == null) return;
        var go = new GameObject("UiAudio");
        go.transform.SetParent(host.transform, false);
        audio = Mix.Route(go.AddComponent<AudioSource>(), Mix.Kind.Sfx);
        audio.playOnAwake = false;
        audio.spatialBlend = 0f;
        audio.ignoreListenerPause = true;
        const int Rate = 44100;

        // 누름: 짧고 마른 플라스틱 딸깍
        var rng = new System.Random(11);
        var click = new float[(int)(0.07f * Rate)];
        float lp = 0f;
        for (int i = 0; i < click.Length; i++)
        {
            float t = i / (float)Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            lp += (n - lp) * 0.5f;
            float body = Mathf.Sin(2f * Mathf.PI * 1250f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 2750f * t) * 0.2f;
            click[i] = (body + lp * 0.35f) * Mathf.Exp(-t * 85f) * Mathf.Clamp01(t / 0.0015f);
        }
        clickClip = MakeClip("ui_click", click, Rate);

        // 올림: 아주 작은 틱
        var hover = new float[(int)(0.03f * Rate)];
        for (int i = 0; i < hover.Length; i++)
        {
            float t = i / (float)Rate;
            hover[i] = Mathf.Sin(2f * Mathf.PI * 3100f * t) * Mathf.Exp(-t * 230f) * Mathf.Clamp01(t / 0.001f) * 0.6f;
        }
        hoverClip = MakeClip("ui_hover", hover, Rate);

        // 종이: 바스락 (고음 잡음에 불규칙한 구김)
        var paper = new float[(int)(0.34f * Rate)];
        lp = 0f;
        for (int i = 0; i < paper.Length; i++)
        {
            float t = i / (float)Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            lp += (n - lp) * 0.3f;
            float crinkle = Mathf.PerlinNoise(t * 110f, 0.37f) > 0.52f ? 1f : 0.25f;
            float env = Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 8f);
            paper[i] = (n - lp) * crinkle * env * 0.7f;
        }
        paperClip = MakeClip("ui_paper", paper, Rate);

        // 휴대폰 진동: 웅— 웅— (낮은 모터 소리에 책상이 떨리는 잡음)
        var buzz = new float[(int)(0.78f * Rate)];
        lp = 0f;
        for (int i = 0; i < buzz.Length; i++)
        {
            float t = i / (float)Rate;
            bool on = t < 0.3f || (t > 0.44f && t < 0.74f);
            float local = t < 0.3f ? t : t - 0.44f;
            float env = on ? Mathf.Clamp01(local / 0.02f) * Mathf.Clamp01((0.3f - local) / 0.03f) : 0f;
            float n = (float)rng.NextDouble() * 2f - 1f;
            lp += (n - lp) * 0.08f;
            float motor = Mathf.Sin(2f * Mathf.PI * 160f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 320f * t) * 0.18f;
            float rattle = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 80f * t)) * lp * 1.2f;
            buzz[i] = (motor + rattle) * env * 0.55f;
        }
        buzzClip = MakeClip("ui_buzz", buzz, Rate);
    }

    static AudioClip MakeClip(string name, float[] data, int rate)
    {
        var c = AudioClip.Create(name, data.Length, 1, rate, false);
        c.SetData(data, 0);
        return c;
    }

    public static void Click() { if (audio != null) audio.PlayOneShot(clickClip, 0.32f); }
    public static void HoverSound() { if (audio != null) audio.PlayOneShot(hoverClip, 0.08f); }
    public static void PaperSound() { if (audio != null) audio.PlayOneShot(paperClip, 0.45f); }
    public static void Buzz() { if (audio != null) audio.PlayOneShot(buzzClip, 0.5f); }

    // ------------------------------------------------------------ 좌표와 글자

    // 가상 좌표 → 픽셀 (가장자리를 픽셀에 맞춰 선이 번지지 않게)
    public static Rect P(Rect r)
    {
        float x0 = Mathf.Round(r.x * S), y0 = Mathf.Round(r.y * S);
        float x1 = Mathf.Round(r.xMax * S), y1 = Mathf.Round(r.yMax * S);
        return new Rect(x0, y0, x1 - x0, y1 - y0);
    }

    static readonly Dictionary<int, GUIStyle> styles = new Dictionary<int, GUIStyle>();
    static readonly Dictionary<GUIStyle, GUIStyle> pxStyles = new Dictionary<GUIStyle, GUIStyle>();
    static float pxFor = -1f;

    // 글자 모양 (가상 크기). 같은 조합이면 같은 것을 돌려준다.
    public static GUIStyle St(int size, bool bold = false, TextAnchor align = TextAnchor.UpperLeft, bool serif = false, bool wrap = true)
    {
        int key = size | (bold ? 1 << 8 : 0) | ((int)align << 9) | (serif ? 1 << 14 : 0) | (wrap ? 1 << 15 : 0);
        GUIStyle s;
        if (styles.TryGetValue(key, out s)) return s;
        s = new GUIStyle(skin.label)
        {
            font = serif ? Serif : bold && sansBold != null ? sansBold : Sans,
            fontSize = size,
            fontStyle = bold && (serif || sansBold == null) ? FontStyle.Bold : FontStyle.Normal,
            alignment = align,
            wordWrap = wrap,
            richText = true,
            clipping = TextClipping.Overflow,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
        };
        styles[key] = s;
        return s;
    }

    static GUIStyle Px(GUIStyle v)
    {
        if (pxFor != S) { pxStyles.Clear(); pxFor = S; }
        GUIStyle p;
        if (pxStyles.TryGetValue(v, out p)) return p;
        p = new GUIStyle(v) { fontSize = Mathf.Max(1, Mathf.RoundToInt(v.fontSize * S)) };
        pxStyles[v] = p;
        return p;
    }

    public static void Label(Rect r, string text, GUIStyle st) { Label(r, text, st, Text); }

    // 글이 칸을 넘치는지 적는다 (PLAN_STEAM 6-1 가짜 영어 시험, 명령줄 -langfit). 같은 칸은 한 번만.
    // 칸 = 가상 좌표의 사각형과 글자 크기 (글은 언어마다 달라서 열쇠에 넣지 않는다) → 한국어 실행과 견주어 새로 넘친 칸을 찾는다.
    public static readonly bool FitLog = CmdArgs.Has("-langfit");
    static readonly HashSet<string> fitSeen = new HashSet<string>();
    static void Fit(Rect r, string text, GUIStyle st, float needW = -1f)
    {
        if (!FitLog || !Repaint || string.IsNullOrEmpty(text)) return;
        float w = needW >= 0f ? needW : (st.wordWrap ? 0f : Width(text, st));
        float h = st.wordWrap && needW < 0f ? Height(text, st, r.width) : 0f;
        if (needW >= 0f ? w <= r.width + 1f : !Overflows(r, text, st)) return;
        string k = Mathf.RoundToInt(r.x) + "," + Mathf.RoundToInt(r.y) + "," + Mathf.RoundToInt(r.width) + "," + Mathf.RoundToInt(r.height) + "," + st.fontSize;
        if (!fitSeen.Add(k)) return;
        string t = text.Replace("\n", " ");
        Debug.Log("LANGFIT over at=" + k + " need=" + Mathf.RoundToInt(Mathf.Max(w, 0f)) + "x" + Mathf.RoundToInt(h) + " text=" + (t.Length > 70 ? t.Substring(0, 70) : t));
    }

    // 칸을 넘치는가: 한 줄 글은 폭, 줄바꿈 글은 높이 (한 줄 반까지는 봐준다 — 한국어 화면이 모두 이 안에 든다)
    static bool Overflows(Rect r, string text, GUIStyle st)
    {
        if (!st.wordWrap) return Width(text, st) > r.width + 1f;
        float line = st.fontSize * 1.45f;
        return Height(text, st, r.width) > Mathf.Max(r.height, line) + line * 0.5f;
    }

    // 한국어가 아니면 칸을 넘치는 글의 글자를 줄인다 (0.72배까지). 번역 글은 길이가 제각각이라, 칸을 하나하나 고치기 전의 안전망이다.
    // 한국어는 그대로 둔다 (지금 화면이 바뀌지 않게).
    public const float MinShrink = 0.72f;
    static readonly Dictionary<GUIStyle, GUIStyle[]> shrunk = new Dictionary<GUIStyle, GUIStyle[]>();
    // minSize: 작은 도장처럼 글이 그림인 곳은 더 줄여도 된다 (IdCardArt.Seal)
    public static GUIStyle Shrink(Rect r, string text, GUIStyle st, int minSize = 0)
    {
        if (Lang.Korean || string.IsNullOrEmpty(text) || !Overflows(r, text, st)) return st;
        int min = minSize > 0 ? minSize : Mathf.Max(7, Mathf.CeilToInt(st.fontSize * MinShrink));
        GUIStyle[] a;
        if (!shrunk.TryGetValue(st, out a)) { a = new GUIStyle[st.fontSize]; shrunk[st] = a; }
        GUIStyle s = st;
        for (int size = st.fontSize - 1; size >= min; size--)
        {
            if (a[size] == null) a[size] = new GUIStyle(st) { fontSize = size };
            s = a[size];
            if (!Overflows(r, text, s)) break;
        }
        return s;
    }

    public static void Label(Rect r, string text, GUIStyle st, Color c)
    {
        if (string.IsNullOrEmpty(text)) return;
        st = Shrink(r, text, st);
        Fit(r, text, st);
        var p = Px(st);
        p.normal.textColor = c;
        string lines = Wrap(text, st, r.width);
        GUI.Label(Slack(P(r), lines, text), lines, p);
    }

    // 낱말에서 미리 나눈 줄(Wrap)이 칸 너비에 꼭 맞으면 IMGUI 가 그릴 때 한 번 더 접는다 ('…밤에 일하는 / 거': 12-19 퇴근길 엄마 문자가
    // 풍선보다 한 줄 길어져 다음 풍선과 겹쳤다). 나눈 글은 칸을 2 만큼 넓혀 그리고(Height 도 같은 너비로 잰다) 나눈 줄 그대로 나오게 한다.
    const float WrapSlack = 2f;
    static Rect Slack(Rect px, string lines, string text)
    {
        if (!ReferenceEquals(lines, text)) px.width += WrapSlack * S;
        return px;
    }

    // 한국어 줄바꿈 (12-08, PLAN_RELEASE 3-7). IMGUI 는 한글을 글자마다 끊어 '맞았는 / 지는'처럼 낱말 가운데서 줄이 바뀐다.
    // 한국어일 때 줄바꿈 글은 띄어쓰기에서 미리 '\n' 으로 나눈다 (칸에 들어가는 만큼 낱말을 채운다). 한 낱말이 칸보다 길면 그 낱말만 예전처럼 끊긴다.
    //  - 재는 것은 태그를 뺀 글: 타자 치듯 나오는 글(Typed: 안 나온 부분을 투명 태그로 감싼다)도 줄 나눔이 처음부터 끝까지 같다.
    //    <b> 가 있으면 굵은 글자로 잰다(조금 넉넉하게). 태그 안에 띄어쓰기가 있거나 <size> 가 있으면 나누지 않는다.
    //  - 결과(몇 번째 띄어쓰기에서 나누는지)는 태그를 뺀 글·칸 너비(픽셀)·글자 모양으로 기억한다. 4,000개가 넘으면 비운다.
    //  - 영어 등은 그대로 둔다 (IMGUI 가 띄어쓰기에서 나눈다).
    static readonly Dictionary<string, int[]> wrapCache = new Dictionary<string, int[]>();
    static readonly Dictionary<GUIStyle, GUIStyle> boldPx = new Dictionary<GUIStyle, GUIStyle>();
    static readonly System.Text.StringBuilder wrapSb = new System.Text.StringBuilder();
    static readonly int[] NoBreaks = new int[0];

    public static string Wrap(string text, GUIStyle st, float width)
    {
        if (!st.wordWrap || !Lang.Korean || string.IsNullOrEmpty(text) || text.IndexOf(' ') < 0 || width <= 0f) return text;
        // 태그를 뺀 글 (태그 안 띄어쓰기·<size> 는 나누지 않는다)
        wrapSb.Length = 0;
        bool bold = false;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch == '<')
            {
                int end = text.IndexOf('>', i);
                if (end > i)
                {
                    string tag = text.Substring(i, end - i + 1);
                    if (tag.IndexOf(' ') >= 0 || tag.StartsWith("<size")) return text;
                    if (tag == "<b>") bold = true;
                    i = end;
                    continue;
                }
            }
            wrapSb.Append(ch);
        }
        string plain = wrapSb.ToString();
        var p = Px(st);
        if (bold)
        {
            GUIStyle b;
            if (!boldPx.TryGetValue(p, out b) || b.fontSize != p.fontSize) { b = new GUIStyle(p) { fontStyle = FontStyle.Bold }; boldPx[p] = b; }
            p = b;
        }
        float maxW = width * S + 0.5f;   // 글 너비에 꼭 맞춘 칸(휴대폰 말풍선 등)은 한 줄 그대로 (12-08: 2픽셀 여유를 두었더니 '첫 출근 / 잘했어?'로 끊겼다)
        string key = plain + "\u0001" + Mathf.RoundToInt(maxW) + "\u0001" + p.fontSize + (bold ? "b" : "") + (p.font != null ? p.font.name : "");
        int[] breaks;
        if (!wrapCache.TryGetValue(key, out breaks))
        {
            if (wrapCache.Count > 4000) wrapCache.Clear();
            breaks = Breaks(plain, p, maxW);
            wrapCache[key] = breaks;
        }
        if (breaks.Length == 0) return text;
        // 원래 글(태그 포함)에서 그 번째 띄어쓰기를 '\n' 으로
        var chars = text.ToCharArray();
        int space = 0, k = 0;
        for (int i = 0; i < chars.Length && k < breaks.Length; i++)
        {
            if (chars[i] == '<') { int end = text.IndexOf('>', i); if (end > i) { i = end; continue; } }
            if (chars[i] != ' ') continue;
            if (space == breaks[k]) { chars[i] = '\n'; k++; }
            space++;
        }
        return new string(chars);
    }

    // 태그 없는 글에서 줄을 나눌 띄어쓰기 번호들 (앞에서부터 센다, 줄바꿈 '\n' 은 세지 않는다)
    // 12-11 (사용자: "'손님은 정말 별로 없었다'를 새로운 줄로 시작하는 거지"): 문장 단위로도 나눈다. 새 문장이 이 줄의 남은 자리에
    // 다 들어가지 않으면, 그 문장이 한 줄에 들어가는 길이이거나 이 줄이 이미 2/3 넘게 찼을 때 문장 앞에서 줄을 바꾼다
    // ('…생각보다 밝다. 손님은 정말 별로 / 없었다.' → '…생각보다 밝다. / 손님은 정말 별로 없었다.'). 한 줄보다 긴 문장이 짧은 줄 끝에서
    // 시작하면 그대로 이어 쓴다 (칸이 쓸데없이 길어지지 않게).
    // 한 문장이 줄을 넘어 끝 낱말 몇 개만 다음 줄에 홀로 떨어지면('…귀에서 떠나지 / 않는다.') 두 줄을 고르게 다시 나눈다:
    // 그 문장이 다음 줄에 다 들어가는 자리 가운데, 이은 말끝('…는데', '…고', 쉼표) 뒤나 문장 앞을 먼저, 아니면 두 줄 길이가 비슷한 곳 (Rebalance).
    static int[] Breaks(string plain, GUIStyle p, float maxW)
    {
        // 1) 낱말로 나눈다: 낱말, 그 앞 띄어쓰기 번호(거기서 나눈다), 문단의 첫 낱말인지
        var words = new List<string>();
        var before = new List<int>();
        var para = new List<bool>();
        int space = 0;   // 지금 낱말 앞까지 지나온 띄어쓰기 수
        bool newPara = true;
        int i = 0;
        while (true)
        {
            int j = i;   // 다음 낱말 [i, j)
            while (j < plain.Length && plain[j] != ' ' && plain[j] != '\n') j++;
            // 글자·숫자 없이 기호뿐인 낱말('−)', '→')은 앞 낱말에 붙여 혼자 다음 줄로 넘어가지 않게 한다 (12-09: '(거절하면 급여 / −)')
            int glued = 0;
            while (j < plain.Length && plain[j] == ' ')
            {
                int k = j + 1;
                while (k < plain.Length && plain[k] != ' ' && plain[k] != '\n') k++;
                if (k == j + 1 || !SymbolsOnly(plain, j + 1, k)) break;
                j = k; glued++;
            }
            words.Add(plain.Substring(i, j - i));
            before.Add(space - 1);
            para.Add(newPara);
            newPara = false;
            space += glued;   // 붙인 낱말 앞의 띄어쓰기도 센다 (거기서는 나누지 않는다)
            if (j >= plain.Length) break;
            if (plain[j] == ' ') space++;
            else newPara = true;   // 문단이 바뀌면 줄을 새로
            i = j + 1;
        }

        // 2) 줄을 채운다
        List<int> list = null;
        var content = new GUIContent();
        var line = new System.Text.StringBuilder();
        var sent = new System.Text.StringBuilder();
        int lineStart = 0;   // 지금 줄의 첫 낱말
        for (int w = 0; w < words.Count; w++)
        {
            string word = words[w];
            if (para[w]) { line.Length = 0; line.Append(word); lineStart = w; continue; }
            bool brk = false, overflow = false;
            if (word.Length > 0 && EndsSentence(words[w - 1]))
            {
                sent.Length = 0;
                for (int e = w; e < words.Count && (e == w || !para[e]); e++)
                {
                    if (e > w) sent.Append(' ');
                    sent.Append(words[e]);
                    if (EndsSentence(words[e])) break;
                }
                content.text = line + " " + sent;
                if (p.CalcSize(content).x > maxW)
                {
                    content.text = sent.ToString();
                    float sw = p.CalcSize(content).x;
                    content.text = line.ToString();
                    brk = sw <= maxW || p.CalcSize(content).x > maxW * 0.66f;
                }
            }
            if (!brk && word.Length > 0)
            {
                content.text = line + " " + word;
                brk = overflow = p.CalcSize(content).x > maxW;
            }
            if (brk)
            {
                int at = overflow ? Rebalance(words, para, lineStart, w, p, maxW, content) : w;
                if (list == null) list = new List<int>();
                list.Add(before[at]);   // 이 낱말 바로 앞의 띄어쓰기에서 나눈다
                line.Length = 0;
                for (int e = at; e <= w; e++) { if (e > at) line.Append(' '); line.Append(words[e]); }
                lineStart = at;
            }
            else line.Append(' ').Append(word);
        }
        return list == null ? NoBreaks : list.ToArray();
    }

    // 줄이 넘쳐 낱말 w 앞에서 나누려 할 때, 그 문장의 남은 부분(w ~ 문장 끝)이 짧으면 더 앞(lineStart 다음 ~ w)에서 나눌 자리를 고른다.
    // 고른 자리부터 문장 끝까지가 한 줄에 들어가야 한다. 못 고르면 w.
    static int Rebalance(List<string> words, List<bool> para, int lineStart, int w, GUIStyle p, float maxW, GUIContent content)
    {
        int end = w;   // 문장 끝 낱말
        while (end < words.Count - 1 && !EndsSentence(words[end]) && !para[end + 1]) end++;
        content.text = Join(words, w, end);
        if (p.CalcSize(content).x > maxW * 0.38f) return w;   // 남은 것이 짧지 않다: 그대로
        int s0 = w;   // 이 문장의 첫 낱말 (앞 문장 끝을 다음 줄로 끌고 가지 않는다)
        while (s0 > lineStart && !EndsSentence(words[s0 - 1])) s0--;
        int best = w;
        float bestCost = float.MaxValue;
        for (int b = Mathf.Max(lineStart + 1, s0); b <= w; b++)
        {
            content.text = Join(words, b, end);
            float w2 = p.CalcSize(content).x;
            if (w2 > maxW) continue;
            content.text = Join(words, lineStart, b - 1);
            float w1 = p.CalcSize(content).x;
            float cost = Mathf.Abs(w1 - w2) / maxW;
            if (EndsSentence(words[b - 1])) cost -= 0.8f;
            else if (EndsClause(words[b - 1])) cost -= 0.5f;
            if (cost < bestCost) { bestCost = cost; best = b; }
        }
        return best;
    }

    static string Join(List<string> words, int a, int b)
    {
        var sb = new System.Text.StringBuilder();
        for (int e = a; e <= b; e++) { if (e > a) sb.Append(' '); sb.Append(words[e]); }
        return sb.ToString();
    }

    // 이은 말끝: 쉼표, '…는데·…니까·…지만·…면서·…고·…서·…며·…면' 으로 끝나는 낱말 (줄을 나누기 좋은 자리)
    static bool EndsClause(string word)
    {
        int n = word.Length;
        if (n == 0) return false;
        char c = word[n - 1];
        if (c == ',' || c == '，' || c == '、') return true;
        if (n < 2) return false;
        foreach (var e in ClauseEnds) if (word.EndsWith(e, System.StringComparison.Ordinal)) return true;
        return false;
    }
    static readonly string[] ClauseEnds = { "는데", "은데", "니까", "지만", "면서", "는지", "고", "서", "며", "면" };   // lang:ko (화면 글이 아니라 한국어 말끝 판별)

    // 문장 끝 낱말: 마침표·물음표·느낌표·말줄임표(닫는 따옴표·괄호가 뒤에 붙어도), 또는 지문 괄호 '(…)' 가 닫힌 낱말
    static bool EndsSentence(string word)
    {
        int n = word.Length;
        if (n == 0) return false;
        if (word[n - 1] == ')') return true;
        while (n > 0 && "\"'”’」』".IndexOf(word[n - 1]) >= 0) n--;
        if (n == 0) return false;
        char c = word[n - 1];
        return c == '.' || c == '?' || c == '!' || c == '…' || c == '~';
    }

    static bool SymbolsOnly(string s, int from, int to)
    {
        for (int i = from; i < to; i++) if (char.IsLetterOrDigit(s[i])) return false;
        return true;
    }

    static readonly Regex colorTag = new Regex("</?color[^>]*>");

    // 3D 화면 위에 바로 쓰는 글자: 1픽셀 그림자를 깐다
    public static void LabelShadow(Rect r, string text, GUIStyle st, Color c, float shadow = 0.75f)
    {
        if (string.IsNullOrEmpty(text)) return;
        st = Shrink(r, text, st);
        Fit(r, text, st);
        var p = Px(st);
        var pr = P(r);
        float o = Mathf.Max(1f, Mathf.Round(S));
        string plain = text;
        text = Wrap(text, st, r.width);
        pr = Slack(pr, text, plain);
        p.normal.textColor = new Color(0f, 0f, 0f, shadow * c.a);
        GUI.Label(new Rect(pr.x + o, pr.y + o, pr.width, pr.height), colorTag.Replace(text, ""), p);
        p.normal.textColor = c;
        GUI.Label(pr, text, p);
    }

    public static float Height(string text, GUIStyle st, float width)
    {
        if (string.IsNullOrEmpty(text)) return 0f;
        string lines = Wrap(text, st, width);
        return Px(st).CalcHeight(new GUIContent(lines), (ReferenceEquals(lines, text) ? width : width + WrapSlack) * S) / S;
    }

    public static float Width(string text, GUIStyle st)
    {
        if (string.IsNullOrEmpty(text)) return 0f;
        return Px(st).CalcSize(new GUIContent(text)).x / S;
    }

    // 타자 치듯 나오는 글. 아직 안 나온 부분은 투명하게 그려서 줄바꿈 위치가 흔들리지 않게 한다.
    public static float TypeSpeed { get { return GameSettings.TypeSpeed; } }   // 초당 글자 수 (설정의 글자 속도, 보통 38)

    public static string Typed(string text, float since)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf('<') >= 0) return text;
        int n = Mathf.Clamp(Mathf.FloorToInt(since * TypeSpeed), 0, text.Length);
        if (n >= text.Length) return text;
        return text.Substring(0, n) + "<color=#00000000>" + text.Substring(n) + "</color>";
    }

    public static bool TypedDone(string text, float since)
    {
        return string.IsNullOrEmpty(text) || text.IndexOf('<') >= 0 || since * TypeSpeed >= text.Length;
    }

    // 타자로 지금까지 나온 글자 수 (Para 의 visible). 태그가 있는 글은 한꺼번에 (Typed 와 같다)
    public static int TypedCount(string text, float since)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf('<') >= 0) return -1;
        return Mathf.Clamp(Mathf.FloorToInt(since * TypeSpeed), 0, text.Length);
    }

    // ------------------------------------------------------------ 줄 간격을 둔 글

    // 12-12 (사용자: "점장 메모의 LINE-HEIGHT 가 너무 좁다. 날짜가 바뀔 때 나의 일기도"): IMGUI 는 줄 간격을 바꿀 수 없어서
    // 줄을 먼저 나누고(한국어는 Wrap, 다른 말은 띄어쓰기마다 채우기) 한 줄씩 그린다. gap = 줄 사이에 더 두는 가상 픽셀.
    // visible >= 0 이면 앞에서 그만큼만 보이고 나머지는 투명하게 (타자 치듯, 줄 나눔은 처음부터 끝까지 같다).
    // 태그가 줄을 넘어 이어지면 깨지므로 태그 있는 글에는 쓰지 않는다.
    static readonly Dictionary<string, List<string>> paraCache = new Dictionary<string, List<string>>();
    static readonly Dictionary<GUIStyle, float> lineH = new Dictionary<GUIStyle, float>();

    public static float LineHeight(GUIStyle st)
    {
        float h;
        var p = Px(st);
        if (!lineH.TryGetValue(p, out h)) { h = p.CalcHeight(new GUIContent("\uAC00Ag"), 100000f); lineH[p] = h; }
        return h / S;
    }

    static List<string> ParaLines(string text, GUIStyle st, float width)
    {
        string key = text + "\u0001" + Mathf.RoundToInt(width * S) + "\u0001" + Px(st).fontSize + (Lang.Korean ? "k" : "e") + (st.font != null ? st.font.name : "");
        List<string> lines;
        if (paraCache.TryGetValue(key, out lines)) return lines;
        if (paraCache.Count > 2000) paraCache.Clear();
        lines = new List<string>();
        if (Lang.Korean) lines.AddRange(Wrap(text, st, width).Split('\n'));
        else
            foreach (var para in text.Split('\n'))
            {
                string line = "";
                foreach (var word in para.Split(' '))
                {
                    string next = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && Width(next, st) > width) { lines.Add(line); line = word; }
                    else line = next;
                }
                lines.Add(line);
            }
        paraCache[key] = lines;
        return lines;
    }

    public static float ParaHeight(string text, GUIStyle st, float width, float gap)
    {
        if (string.IsNullOrEmpty(text)) return 0f;
        int n = ParaLines(text, st, width).Count;
        return n * LineHeight(st) + (n - 1) * gap;
    }

    public static void Para(Rect r, string text, GUIStyle st, Color c, float gap, int visible = -1)
    {
        if (string.IsNullOrEmpty(text)) return;
        float lh = LineHeight(st), y = r.y;
        int shown = 0;
        foreach (var ln in ParaLines(text, st, r.width))
        {
            string s = ln;
            if (visible >= 0)
            {
                int n = Mathf.Clamp(visible - shown, 0, ln.Length);
                if (n < ln.Length) s = ln.Substring(0, n) + "<color=#00000000>" + ln.Substring(n) + "</color>";
                shown += ln.Length + 1;   // 줄을 나눈 띄어쓰기·줄바꿈 한 글자
            }
            Label(new Rect(r.x, y, r.width, lh), s, st, c);
            y += lh + gap;
        }
    }

    // ------------------------------------------------------------ 도형

    static Color Tint(Color c)
    {
        var g = GUI.color;
        return new Color(c.r * g.r, c.g * g.g, c.b * g.b, c.a * g.a);
    }

    public static void Box(Rect r, Color c, float radius = 0f)
    {
        if (!Repaint || c.a <= 0f) return;
        GUI.DrawTexture(P(r), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Tint(c), Vector4.zero, Vector4.one * (radius * S));
    }

    // 모서리마다 둥근 정도를 따로 (왼위, 오른위, 오른아래, 왼아래)
    public static void Box(Rect r, Color c, Vector4 radii)
    {
        if (!Repaint || c.a <= 0f) return;
        GUI.DrawTexture(P(r), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Tint(c), Vector4.zero, radii * S);
    }

    public static void Outline(Rect r, Color c, float width = 1f, float radius = 0f)
    {
        if (!Repaint || c.a <= 0f) return;
        float w = Mathf.Max(1f, Mathf.Round(width * S));
        GUI.DrawTexture(P(r), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Tint(c), Vector4.one * w, Vector4.one * (radius * S));
    }

    public static void Circle(Vector2 center, float radius, Color c, float outline = 0f)
    {
        var r = new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f);
        if (outline > 0f) Outline(r, c, outline, radius); else Box(r, c, radius);
    }

    // 가로선 (두께는 가상 단위, 최소 1픽셀)
    public static void HLine(float x, float y, float w, Color c, float thick = 1f)
    {
        if (!Repaint) return;
        var r = new Rect(Mathf.Round(x * S), Mathf.Round(y * S), Mathf.Round(w * S), Mathf.Max(1f, Mathf.Round(thick * S)));
        var old = GUI.color;
        GUI.color = Tint(c);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    public static void VLine(float x, float y, float h, Color c, float thick = 1f)
    {
        if (!Repaint) return;
        var r = new Rect(Mathf.Round(x * S), Mathf.Round(y * S), Mathf.Max(1f, Mathf.Round(thick * S)), Mathf.Round(h * S));
        var old = GUI.color;
        GUI.color = Tint(c);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    public static void Dashed(float x, float y, float w, Color c, float dash = 5f, float gap = 4f)
    {
        for (float d = 0f; d < w; d += dash + gap) HLine(x + d, y, Mathf.Min(dash, w - d), c);
    }

    static void Tex(Rect pixels, Texture t, Color c)
    {
        var old = GUI.color;
        GUI.color = Tint(c);
        GUI.DrawTexture(pixels, t, ScaleMode.StretchToFill, true);
        GUI.color = old;
    }

    // 그림 한 장 (둥근 모서리 가능). GUI.color(나타나기 효과)를 따른다.
    public static void Image(Rect r, Texture t, Color c, float radius = 0f)
    {
        if (!Repaint || t == null || c.a <= 0f) return;
        GUI.DrawTexture(P(r), t, ScaleMode.StretchToFill, true, 0f, Tint(c), Vector4.zero, Vector4.one * (radius * S));
    }

    // 그림의 일부(uv, 아래가 0)를 r 에 늘여 그린다
    public static void ImageUV(Rect r, Texture t, Rect uv, Color c, float radius = 0f)
    {
        if (!Repaint || t == null || c.a <= 0f) return;
        var old = GUI.color;
        GUI.color = Tint(c);
        if (radius <= 0f) GUI.DrawTextureWithTexCoords(P(r), t, uv, true);
        else
        {
            // 둥근 모서리가 필요하면 잘라 그린 창 안에 그림 전체를 옮겨 그린다
            var p = P(r);
            GUI.BeginClip(p);
            var full = new Rect(-uv.x / uv.width * p.width, -(1f - uv.yMax) / uv.height * p.height, p.width / uv.width, p.height / uv.height);
            GUI.DrawTexture(full, t, ScaleMode.StretchToFill, true);
            GUI.EndClip();
        }
        GUI.color = old;
    }

    // 위가 진하고 아래로 옅어지는 띠
    public static void FadeDown(Rect r, Color c) { if (Repaint) Tex(P(r), fadeVTex, c); }

    // 아래가 진하고 위로 옅어지는 띠
    public static void FadeUp(Rect r, Color c)
    {
        if (!Repaint) return;
        var old = GUI.color;
        GUI.color = Tint(c);
        GUI.DrawTextureWithTexCoords(P(r), fadeVTex, new Rect(0f, 1f, 1f, -1f), true);
        GUI.color = old;
    }

    // 왼쪽이 진하고 오른쪽으로 옅어지는 띠
    public static void FadeRight(Rect r, Color c) { if (Repaint) Tex(P(r), fadeHTex, c); }

    public static void Vignette(Rect r, Color c) { if (Repaint) Tex(P(r), vignetteTex, c); }

    public static void Grain(Rect r, Color c, float scale = 1f)
    {
        if (!Repaint) return;
        var p = P(r);
        float tile = 128f * scale * S;
        var old = GUI.color;
        GUI.color = Tint(c);
        GUI.DrawTextureWithTexCoords(p, grainTex, new Rect(r.x * 0.013f, r.y * 0.017f, p.width / tile, p.height / tile), true);
        GUI.color = old;
    }

    // 부드러운 그림자 (빛 번짐에도 쓴다). blur 는 가상 단위.
    public static void Shadow(Rect r, float blur, Color c, float dy = 0f)
    {
        if (!Repaint || c.a <= 0f) return;
        var e = P(new Rect(r.x - blur, r.y - blur + dy, r.width + blur * 2f, r.height + blur * 2f));
        float d = Mathf.Min(blur * S * 2f, e.width / 2f, e.height / 2f);
        float u = (float)ShadowB / ShadowN;
        var old = GUI.color;
        GUI.color = Tint(c);
        float[] xs = { e.x, e.x + d, e.xMax - d, e.xMax };
        float[] ys = { e.y, e.y + d, e.yMax - d, e.yMax };
        float[] us = { 0f, u, 1f - u, 1f };
        for (int iy = 0; iy < 3; iy++)
            for (int ix = 0; ix < 3; ix++)
            {
                var dst = new Rect(xs[ix], ys[iy], xs[ix + 1] - xs[ix], ys[iy + 1] - ys[iy]);
                if (dst.width <= 0f || dst.height <= 0f) continue;
                // 텍스처 v 는 아래에서 위로 (그림자는 위아래가 같아서 뒤집혀도 상관없다)
                var src = new Rect(us[ix], us[iy], us[ix + 1] - us[ix], us[iy + 1] - us[iy]);
                GUI.DrawTextureWithTexCoords(dst, shadowTex, src, true);
            }
        GUI.color = old;
    }

    public static void Rotated(Vector2 pivot, float degrees, System.Action draw)
    {
        var m = GUI.matrix;
        GUIUtility.RotateAroundPivot(degrees, pivot * S);
        draw();
        GUI.matrix = m;
    }

    // 3D 화면 위에 얹는 어두운 반투명 판
    public static void Panel(Rect r, float radius = 8f)
    {
        MarkPointer(r);
        Shadow(r, 16f, new Color(0f, 0f, 0f, 0.45f), 6f);
        Box(r, PanelFill, radius);
        if (Repaint)   // 위쪽에서 비치는 옅은 빛
        {
            var top = new Rect(r.x, r.y, r.width, Mathf.Min(48f, r.height));
            GUI.DrawTexture(P(top), fadeVTex, ScaleMode.StretchToFill, true, 0f, Tint(new Color(1f, 1f, 1f, 0.04f)),
                Vector4.zero, new Vector4(radius, radius, 0f, 0f) * S);
        }
        Outline(r, PanelEdge, 1f, radius);
    }

    // 종이에 붙인 반투명 테이프
    public static void Tape(Rect r, float degrees)
    {
        Rotated(r.center, degrees, () =>
        {
            Box(r, new Color(0.93f, 0.90f, 0.78f, 0.55f), 1f);
            Grain(r, new Color(1f, 1f, 1f, 0.25f), 0.5f);
            HLine(r.x, r.y, r.width, new Color(1f, 1f, 1f, 0.25f));
        });
    }

    // 고무 도장
    public static void Stamp(Vector2 center, float size, string text, Color c, float degrees)
    {
        Rotated(center, degrees, () =>
        {
            float rad = size * 0.5f;
            Circle(center, rad, A(c, 0.85f), 2.5f);
            Circle(center, rad - 5f, A(c, 0.6f), 1f);
            // 줄은 글의 '\n' 으로만 나눈다. 영어 'MGR / CHECKED'가 'CHECK / ED'로 끊기던 것(12-09) → 안쪽 원 너비에 맞게 글자를 줄인다
            float iw = size * 0.84f;
            Label(new Rect(center.x - iw * 0.5f, center.y - rad, iw, size), text, St(Mathf.RoundToInt(size * 0.24f), true, TextAnchor.MiddleCenter, true, false), A(c, 0.9f));
        });
    }

    // ------------------------------------------------------------ 키캡과 안내

    static GUIStyle KeyStyle(float h) { return St(Mathf.RoundToInt(h * 0.52f), true, TextAnchor.MiddleCenter, false, false); }

    public static float KeyWidth(string key, float h = 22f)
    {
        return Mathf.Max(h, Width(key, KeyStyle(h)) + 12f);
    }

    // 키보드 자판 모양. 너비를 돌려준다.
    public static float Key(float x, float y, string key, float h = 22f, bool light = false)
    {
        float w = KeyWidth(key, h);
        var r = new Rect(x, y, w, h);
        Box(new Rect(x, y + 2f, w, h), light ? new Color(0.48f, 0.43f, 0.35f, 0.9f) : new Color(0f, 0f, 0f, 0.7f), 4f);
        Box(r, light ? new Color(0.99f, 0.97f, 0.92f) : new Color(0.18f, 0.18f, 0.2f, 0.96f), 4f);
        Outline(r, light ? new Color(0f, 0f, 0f, 0.28f) : new Color(1f, 1f, 1f, 0.18f), 1f, 4f);
        Label(r, key, KeyStyle(h), light ? Ink : Text);
        return w;
    }

    // [키] 설명 — 다음에 그릴 x 를 돌려준다
    public static float Hint(float x, float y, string key, string text)
    {
        float w = Key(x, y, key);
        var st = St(15, false, TextAnchor.MiddleLeft, false, false);
        LabelShadow(new Rect(x + w + 7f, y, 400f, 22f), text, st, HintInk);
        return x + w + 7f + Width(text, st) + 20f;
    }

    public static float Hint(float x, float y, string[] keys, string text)
    {
        for (int i = 0; i < keys.Length; i++) x += Key(x, y, keys[i]) + 3f;
        var st = St(15, false, TextAnchor.MiddleLeft, false, false);
        LabelShadow(new Rect(x + 4f, y, 400f, 22f), text, st, HintInk);
        return x + 4f + Width(text, st) + 20f;
    }

    // ------------------------------------------------------------ 버튼

    public enum Look { Primary, Secondary, Danger, Choice, ChoiceDanger, Menu, Paper }

    static readonly Dictionary<int, float> hover = new Dictionary<int, float>();
    static int hotNow, hotLast;   // 마우스가 올라간 버튼 (처음 올라갈 때만 소리를 낸다)

    static int Id(string text, Rect r)
    {
        unchecked
        {
            int h = text != null ? text.GetHashCode() : 17;
            h = h * 31 + Mathf.RoundToInt(r.x * 4f);
            h = h * 31 + Mathf.RoundToInt(r.y * 4f);
            return h;
        }
    }

    // 마우스를 올리면 0→1 로 부드럽게
    static float Ease(int id, bool over)
    {
        float v;
        hover.TryGetValue(id, out v);
        if (Repaint)
        {
            v = Mathf.MoveTowards(v, over ? 1f : 0f, Time.unscaledDeltaTime * 9f);
            if (hover.Count > 400) hover.Clear();
            hover[id] = v;
        }
        return v;
    }

    public static bool Over(Rect r)
    {
        return Interactive && GUI.enabled && P(r).Contains(Event.current.mousePosition);
    }

    // 끌어서 값을 고르는 막대 (설정 화면, PLAN_STEAM 6-3). 고른 값을 돌려준다. 손을 뗄 때 딸깍.
    static int sliderDrag;   // 끄는 중인 막대
    public static float Slider(Rect r, float v, float min, float max)
    {
        int id = Id("slider", r);
        var e = Event.current;
        var pr = P(r);
        float t = Mathf.InverseLerp(min, max, v);
        bool on = Interactive && GUI.enabled;
        switch (e.type)
        {
            case EventType.MouseDown:
                if (on && e.button == 0 && pr.Contains(e.mousePosition)) { sliderDrag = id; t = Mathf.Clamp01((e.mousePosition.x - pr.x) / pr.width); e.Use(); }
                break;
            case EventType.MouseDrag:
                if (sliderDrag == id) { t = Mathf.Clamp01((e.mousePosition.x - pr.x) / pr.width); e.Use(); }
                break;
            case EventType.MouseUp:
                if (sliderDrag == id) { sliderDrag = 0; e.Use(); Click(); }
                break;
            case EventType.Repaint:
                bool hot = sliderDrag == id;
                float h = Ease(id, hot || Over(r));
                float cy = r.center.y, x1 = r.x + r.width * t;
                Box(new Rect(r.x, cy - 2f, r.width, 4f), new Color(1f, 1f, 1f, 0.12f), 2f);
                Box(new Rect(r.x, cy - 2f, x1 - r.x, 4f), A(Accent, on ? 0.75f + 0.25f * h : 0.35f), 2f);
                Circle(new Vector2(x1, cy), 7f + 2f * h, on ? Color.Lerp(Text, Accent, h) : Mute);
                break;
        }
        MarkPointer(r);
        return Mathf.Lerp(min, max, t);
    }

    // 누르면 true. key 는 버튼에 같이 그리는 단축키 표시.
    public static bool Button(Rect r, string text, Look look = Look.Secondary, string key = null)
    {
        bool on = GUI.enabled;
        bool over = Over(r);
        int id = Id(text, r);
        float h = Ease(id, over);
        MarkPointer(r);
        if (Repaint)
        {
            // 올렸을 때 소리는 제목·일시정지 메뉴에만 (12-08: 계산대에서 둘러보느라 마우스를 움직일 때마다 틱틱거리지 않게)
            if (over) { hotNow = id; if (hotLast != id && look == Look.Menu) HoverSound(); }
            bool down = over && Input.GetMouseButton(0);
            // IMGUI 는 GUI.enabled 가 false 면 모든 그림을 반투명하게 그린다. 꺼진 모습은 직접 그리므로 잠깐 켠다.
            GUI.enabled = true;
            DrawButton(r, text, look, key, h, down, on);
            GUI.enabled = on;
        }
        if (!Interactive) return false;
        bool click = GUI.Button(P(r), GUIContent.none, GUIStyle.none);
        if (click) Click();
        return click;
    }

    static void DrawButton(Rect r, string text, Look look, string key, float h, bool down, bool on)
    {
        if (down) r.y += 1f;
        float radius = look == Look.Menu ? 0f : 6f;
        Color fill, edge, ink;
        bool leftAlign = look == Look.Choice || look == Look.ChoiceDanger || look == Look.Menu;
        bool lightKey = false;
        int size = look == Look.Menu ? 22 : (look == Look.Choice || look == Look.ChoiceDanger ? 18 : 17);
        bool bold = look != Look.Menu;

        switch (look)
        {
            case Look.Primary:
                fill = on ? Color.Lerp(new Color(0.88f, 0.64f, 0.25f), new Color(1f, 0.80f, 0.42f), h) : new Color(0.12f, 0.12f, 0.14f, 0.92f);
                edge = on ? new Color(1f, 0.9f, 0.7f, 0.5f) : new Color(1f, 1f, 1f, 0.14f);
                ink = on ? new Color(0.10f, 0.07f, 0.03f) : new Color(0.58f, 0.58f, 0.62f);
                lightKey = on;
                if (on) Shadow(r, 10f, A(Accent, 0.18f), 2f);   // 올렸을 때 번지는 빛은 뺐다 (12-08: 색만 조금 밝아진다)
                break;
            case Look.Danger:
            case Look.ChoiceDanger:
                fill = on ? Color.Lerp(new Color(0.22f, 0.05f, 0.04f, 0.92f), new Color(0.52f, 0.10f, 0.08f, 0.96f), h) : new Color(0.10f, 0.08f, 0.08f, 0.85f);
                edge = on ? A(Danger, 0.55f + 0.45f * h) : PanelEdge;
                ink = on ? new Color(1f, 0.88f, 0.84f) : Mute;
                break;
            case Look.Menu:
                fill = new Color(0f, 0f, 0f, 0f);
                edge = new Color(0f, 0f, 0f, 0f);
                ink = on ? Color.Lerp(Dim, Text, h) : A(Mute, 0.7f);
                break;
            case Look.Paper:
                fill = new Color(Ink.r, Ink.g, Ink.b, 0.06f + 0.10f * h);
                edge = A(Ink, on ? 0.45f + 0.3f * h : 0.2f);
                ink = on ? Ink : A(Ink, 0.4f);
                lightKey = true;
                break;
            default:   // Secondary, Choice
                fill = on ? Color.Lerp(PanelFill, new Color(0.13f, 0.13f, 0.15f, 0.95f), h) : new Color(0.03f, 0.035f, 0.045f, 0.6f);
                edge = on ? Color.Lerp(PanelEdge, A(Accent, 0.7f), h) : new Color(1f, 1f, 1f, 0.06f);
                ink = on ? Text : new Color(0.52f, 0.53f, 0.57f);
                break;
        }

        if (look == Look.Menu)
        {
            // 제목 화면 메뉴: 올린 줄에 왼쪽 막대만 (12-08: 옆으로 번지는 빛·글씨가 밀리는 움직임은 뺐다)
            if (h > 0f) Box(new Rect(r.x, r.y + 8f, 3f, r.height - 16f), A(Accent, h));
        }
        else
        {
            if (look != Look.Paper && look != Look.Primary) Shadow(r, 10f, new Color(0f, 0f, 0f, on ? 0.35f : 0.2f), 3f);
            Box(r, fill, radius);
            Outline(r, edge, 1f, radius);   // 올렸을 때는 바탕·테두리 색만 바뀐다 (12-08: 왼쪽에서 자라던 막대는 뺐다)
        }

        var st = St(size, bold, leftAlign ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, false, false);
        float keyH = look == Look.Choice || look == Look.ChoiceDanger ? 24f : 22f;
        float kw = key != null ? KeyWidth(key, keyH) : 0f;
        if (leftAlign)
        {
            float x = r.x + (look == Look.Menu ? 18f : 14f);
            if (key != null && look != Look.Menu)
            {
                Key(x, r.y + (r.height - keyH) / 2f - 1f, key, keyH, lightKey);
                x += kw + 12f;
            }
            Label(new Rect(x, r.y, r.xMax - x - 10f, r.height), text, st, ink);
        }
        else
        {
            float keyW = key != null ? kw + 10f : 0f;
            st = Shrink(new Rect(r.x + 8f, r.y, r.width - 16f - keyW, r.height), text, st);
            float tw = Width(text, st);
            float total = tw + keyW;
            Fit(new Rect(r.x + 8f, r.y, r.width - 16f, r.height), text, st, total);   // 단추 안에 들어가는지
            float x = r.center.x - total / 2f;
            Label(new Rect(x, r.y, tw + 4f, r.height), text, st, ink);
            if (key != null) Key(x + tw + 10f, r.y + (r.height - keyH) / 2f - 1f, key, keyH, lightKey);
        }
    }

    // 종이 위로 튀어나온 색인 탭
    public static bool Tab(Rect r, string text, bool on)
    {
        bool over = !on && Over(r);
        float h = Ease(Id(text, r), over);
        if (Repaint)
        {
            if (over) hotNow = Id(text, r);
            var radii = new Vector4(6f, 6f, 0f, 0f);
            if (on) Box(r, Paper, radii);
            else
            {
                Shadow(new Rect(r.x, r.y + 4f, r.width, r.height - 4f), 8f, new Color(0f, 0f, 0f, 0.35f));
                Box(r, Color.Lerp(new Color(0.72f, 0.68f, 0.58f), new Color(0.84f, 0.80f, 0.69f), h), radii);
                Grain(r, new Color(0.3f, 0.24f, 0.15f, 0.12f));
            }
            Label(r, text, St(17, true, TextAnchor.MiddleCenter, false, false), on ? Ink : A(Ink, 0.62f + 0.3f * h));
            if (on) Box(new Rect(r.x + 14f, r.y + 6f, r.width - 28f, 3f), new Color(0.70f, 0.16f, 0.13f, 0.85f), 1.5f);
        }
        if (!Interactive) return false;
        bool click = GUI.Button(P(r), GUIContent.none, GUIStyle.none);
        if (click && !on) PaperSound();
        return click;
    }

    // ------------------------------------------------------------ 스크롤

    public static Vector2 BeginScroll(Rect view, Vector2 scroll, Rect content)
    {
        return GUI.BeginScrollView(P(view), scroll, new Rect(0f, 0f, Mathf.Round(content.width * S), Mathf.Round(content.height * S)),
            false, false, skin.horizontalScrollbar, skin.verticalScrollbar);
    }

    public static void EndScroll() { GUI.EndScrollView(); }

    // 맨 아래로 내린 스크롤 위치 (픽셀)
    public static float ScrollBottom(Rect view, float contentHeight)
    {
        return Mathf.Max(0f, Mathf.Round(contentHeight * S) - P(view).height);
    }
}
