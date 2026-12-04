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
        // 맑은 고딕이 없는 PC 는 다음 이름으로 넘어간다. 명조는 제목·수칙 머리글·메모에만 쓴다.
        Sans = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 20);
        Serif = Font.CreateDynamicFontFromOSFont(new[] { "Batang", "바탕", "AppleMyungjo", "Noto Serif CJK KR", "Malgun Gothic" }, 40);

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
        audio = go.AddComponent<AudioSource>();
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
            font = serif ? Serif : Sans,
            fontSize = size,
            fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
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

    public static void Label(Rect r, string text, GUIStyle st, Color c)
    {
        if (string.IsNullOrEmpty(text)) return;
        var p = Px(st);
        p.normal.textColor = c;
        GUI.Label(P(r), text, p);
    }

    static readonly Regex colorTag = new Regex("</?color[^>]*>");

    // 3D 화면 위에 바로 쓰는 글자: 1픽셀 그림자를 깐다
    public static void LabelShadow(Rect r, string text, GUIStyle st, Color c, float shadow = 0.75f)
    {
        if (string.IsNullOrEmpty(text)) return;
        var p = Px(st);
        var pr = P(r);
        float o = Mathf.Max(1f, Mathf.Round(S));
        p.normal.textColor = new Color(0f, 0f, 0f, shadow * c.a);
        GUI.Label(new Rect(pr.x + o, pr.y + o, pr.width, pr.height), colorTag.Replace(text, ""), p);
        p.normal.textColor = c;
        GUI.Label(pr, text, p);
    }

    public static float Height(string text, GUIStyle st, float width)
    {
        if (string.IsNullOrEmpty(text)) return 0f;
        return Px(st).CalcHeight(new GUIContent(text), width * S) / S;
    }

    public static float Width(string text, GUIStyle st)
    {
        if (string.IsNullOrEmpty(text)) return 0f;
        return Px(st).CalcSize(new GUIContent(text)).x / S;
    }

    // 타자 치듯 나오는 글. 아직 안 나온 부분은 투명하게 그려서 줄바꿈 위치가 흔들리지 않게 한다.
    public const float TypeSpeed = 38f;   // 초당 글자 수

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
            Label(new Rect(center.x - rad, center.y - rad, size, size), text, St(Mathf.RoundToInt(size * 0.24f), true, TextAnchor.MiddleCenter, true), A(c, 0.9f));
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
            if (over) { hotNow = id; if (hotLast != id) HoverSound(); }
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
                if (on) Shadow(r, 10f + h * 8f, A(Accent, 0.18f + 0.22f * h), 2f);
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
            // 제목 화면 메뉴: 왼쪽 막대와 옅은 빛만
            if (h > 0f)
            {
                FadeRight(r, A(Accent, 0.16f * h));
                Box(new Rect(r.x, r.y + 6f, 3f, r.height - 12f), A(Accent, h));
            }
        }
        else
        {
            if (look != Look.Paper && look != Look.Primary) Shadow(r, 10f, new Color(0f, 0f, 0f, on ? 0.35f : 0.2f), 3f);
            Box(r, fill, radius);
            Outline(r, edge, 1f, radius);
            if (on && h > 0f && (look == Look.Secondary || look == Look.Choice))
                Box(new Rect(r.x + 1f, r.y + r.height * (0.5f - 0.3f * h), 3f, r.height * 0.6f * h), Accent, 1.5f);
        }

        var st = St(size, bold, leftAlign ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, false, false);
        float keyH = look == Look.Choice || look == Look.ChoiceDanger ? 24f : 22f;
        float kw = key != null ? KeyWidth(key, keyH) : 0f;
        if (leftAlign)
        {
            float x = r.x + (look == Look.Menu ? 18f + 10f * h : 14f);
            if (key != null && look != Look.Menu)
            {
                Key(x, r.y + (r.height - keyH) / 2f - 1f, key, keyH, lightKey);
                x += kw + 12f;
            }
            Label(new Rect(x, r.y, r.xMax - x - 10f, r.height), text, st, ink);
        }
        else
        {
            float tw = Width(text, st);
            float total = tw + (key != null ? kw + 10f : 0f);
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
            if (over) { hotNow = Id(text, r); if (hotLast != hotNow) HoverSound(); }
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
