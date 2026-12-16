using System.Collections.Generic;
using UnityEngine;

// 신분증 사진. 실사 얼굴 사진(Resources/Faces)이 있으면 그것에 단서를 그려 넣고, 없으면 픽셀로 그린다.
// 정면 사진이라 손님의 왼쪽은 사진의 오른쪽에 그려진다. 3D 매장에서 마주 본 손님 얼굴과 같은 방향이다.
public static class IdPhoto
{
    const int W = 96, H = 120;
    public static readonly Color Background = new Color(0.78f, 0.84f, 0.9f);

    public static Texture2D Draw(IdCard card, bool glasses, string sex)
    {
        var px = new Color[W * H];
        for (int i = 0; i < px.Length; i++) px[i] = Background;

        var skin = new Color(0.93f, 0.8f, 0.68f);
        var hair = new Color(0.12f, 0.1f, 0.09f);
        var dark = new Color(0.15f, 0.12f, 0.1f);
        var shirt = sex == "f" ? new Color(0.35f, 0.38f, 0.5f) : new Color(0.25f, 0.27f, 0.32f);

        // 어깨·목
        Ellipse(px, 48, 122, 44, 22, shirt);
        Rect(px, 41, 82, 14, 18, skin * 0.95f);
        // 긴 머리는 얼굴 뒤로 늘어진다
        if (card.hair == "long") Ellipse(px, 48, 66, 32, 40, hair);
        // 얼굴
        Ellipse(px, 48, 55, 25, 32, skin);
        // 윗머리
        Ellipse(px, 48, 26, 27, 12, hair);   // 이마가 보이게 (눈썹 위 점)
        if (card.hair == "long") { Rect(px, 22, 30, 7, 40, hair); Rect(px, 67, 30, 7, 40, hair); }
        // 눈썹·눈·코·입
        Rect(px, 33, 44, 11, 2, dark); Rect(px, 52, 44, 11, 2, dark);
        Ellipse(px, 38, 51, 3, 2, dark); Ellipse(px, 58, 51, 3, 2, dark);
        Rect(px, 47, 56, 2, 8, skin * 0.85f);
        Rect(px, 42, 70, 12, 2, new Color(0.6f, 0.3f, 0.3f));

        // 점·흉터 (손님의 왼쪽 → 사진의 오른쪽)
        if (card.marks != null)
            foreach (var m in card.marks)
            {
                switch (m)
                {
                    case "mole_left_cheek": Ellipse(px, 64, 62, 2, 2, dark); break;
                    case "mole_right_cheek": Ellipse(px, 32, 62, 2, 2, dark); break;
                    case "mole_left_brow": Ellipse(px, 59, 40, 2, 2, dark); break;
                    case "mole_right_brow": Ellipse(px, 37, 40, 2, 2, dark); break;
                    case "mole_chin": Ellipse(px, 48, 80, 2, 2, dark); break;
                    case "scar_left_brow": Line(px, 55, 47, 61, 40, new Color(0.65f, 0.35f, 0.35f)); break;
                    case "scar_right_brow": Line(px, 41, 47, 35, 40, new Color(0.65f, 0.35f, 0.35f)); break;
                }
            }

        if (glasses)
        {
            Frame(px, 31, 47, 14, 9, dark);
            Frame(px, 51, 47, 14, 9, dark);
            Rect(px, 45, 50, 6, 1, dark);
        }

        if (card.old_photo) Fade(px);

        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        // 위에서 아래로 그린 것을 텍스처 좌표(아래가 0)로 뒤집는다
        var flipped = new Color[px.Length];
        for (int y = 0; y < H; y++)
            System.Array.Copy(px, y * W, flipped, (H - 1 - y) * W, W);
        tex.SetPixels(flipped);
        tex.Apply();
        return tex;
    }

    // ------------------------------------------------------------ 실사 얼굴 사진

    // Resources/Faces/{appearance.face}.png (신분증에 머리를 따로 적은 이벤트는 {face}_{card.hair} 먼저, 안경 쓴 손님은 {face}_glasses 먼저) 가 있으면
    // 그 사진에 신분증의 점·흉터(card.marks)와 안경을 그려 넣는다. 사진이 없으면 null.
    // 단서 자리는 Faces/faces.json 의 눈 좌표(0~1, 사진 왼쪽 위 기준)에서 눈 사이 거리로 어림한다.
    // 사진 파일은 점·흉터 없이 만들어 둔다. 손님마다 이벤트마다 단서가 달라서다.
    const int PW = 336, PH = 420;   // 카드에서 1080p 로 봐도 또렷하게

    // glasses: 사진에 이미 안경을 쓰고 있다 (덧그리지 않는다)
    [System.Serializable] internal class FaceSpot { public string id; public float[] right_eye; public float[] left_eye; public bool glasses; }
    [System.Serializable] class FaceSpotList { public FaceSpot[] faces; }
    static Dictionary<string, FaceSpot> spots;

    public static Texture2D FromPortrait(EventData e, IdCard card, bool glasses)
    {
        var job = PreparePortrait(e, card, glasses);
        if (job == null) return null;
        job.Run();
        return ToTexture(job.Pixels);
    }

    // 12-12 (사용자: "손님 계산해 주고 다음 손님이 올 때 화면이 잠깐 멈춘다"): 손님이 들어온 다음 프레임에 이 사진을 만드느라
    // 0.14~0.19초 멈췄다 (14만 픽셀을 GetPixelBilinear 로 줄이고 인쇄 무늬를 입힌다). 이제 주 스레드에서는 원본 픽셀만 꺼내고(PreparePortrait),
    // 줄이기·점·안경·바램은 작업 스레드에서(Run), 텍스처 만들기만 다시 주 스레드에서(ToTexture) 한다. Run 은 Unity API 를 쓰지 않는다.
    public sealed class PortraitJob
    {
        internal Color32[] src;
        internal int sw, sh;
        internal FaceSpot spot;
        internal IdCard card;
        internal bool glasses;
        public Color[] Pixels { get; private set; }

        public void Run()
        {
            var px = new Color[PW * PH];   // 아래가 0 인 텍스처 좌표
            for (int y = 0; y < PH; y++)
                for (int x = 0; x < PW; x++)
                    px[y * PW + x] = Bilinear(src, sw, sh, (x + 0.5f) / PW, (y + 0.5f) / PH);
            var s = spot;
            if (s != null)
            {
                // 사진 좌표(왼쪽 위 0)를 픽셀(아래 0)로. 사진의 오른쪽에 손님의 왼쪽 눈이 있다.
                var L = new Vector2(s.left_eye[0] * PW, (1 - s.left_eye[1]) * PH);
                var R = new Vector2(s.right_eye[0] * PW, (1 - s.right_eye[1]) * PH);
                float d = Vector2.Distance(L, R);
                var down = new Vector2(0, -1);
                if (card.marks != null)
                    foreach (var m in card.marks) DrawMark(px, m, L, R, d, down);
                if (glasses && !s.glasses) DrawGlasses(px, L, R, d);
            }
            if (card.old_photo) Fade(px);
            Pixels = px;
        }
    }

    // GetPixelBilinear 와 같게 (가장자리는 늘인다)
    static Color Bilinear(Color32[] src, int w, int h, float u, float v)
    {
        float fx = u * w - 0.5f, fy = v * h - 0.5f;
        int x0 = (int)System.Math.Floor(fx), y0 = (int)System.Math.Floor(fy);
        float tx = fx - x0, ty = fy - y0;
        int x1 = Mathf.Clamp(x0 + 1, 0, w - 1), y1 = Mathf.Clamp(y0 + 1, 0, h - 1);
        x0 = Mathf.Clamp(x0, 0, w - 1); y0 = Mathf.Clamp(y0, 0, h - 1);
        Color a = src[y0 * w + x0], b = src[y0 * w + x1], c = src[y1 * w + x0], dd = src[y1 * w + x1];
        return Color.Lerp(Color.Lerp(a, b, tx), Color.Lerp(c, dd, tx), ty);
    }

    // 주 스레드에서: 사진 원본을 읽어 둔다. 사진이 없으면 null.
    public static PortraitJob PreparePortrait(EventData e, IdCard card, bool glasses)
    {
        if (e == null || e.appearance == null || string.IsNullOrEmpty(e.appearance.face) || card == null) return null;
        string face = e.appearance.face;
        Texture2D src = null;
        string used = face;
        if (e.card != null && !string.IsNullOrEmpty(e.card.hair))
        {
            used = face + "_" + e.card.hair;
            src = Resources.Load<Texture2D>("Faces/" + used);
        }
        // 안경 쓴 손님: 안경을 씌워 다시 그린 사진 (Tools/portraits/addglasses.py, 12-16). 선으로 덧그린 네모 테가 어색했다
        if (src == null && glasses)
        {
            used = face + "_glasses";
            src = Resources.Load<Texture2D>("Faces/" + used);
        }
        if (src == null) { used = face; src = Resources.Load<Texture2D>("Faces/" + face); }
        if (src == null || !src.isReadable) return null;
        FaceSpot s;
        if (!Spots().TryGetValue(used, out s)) Spots().TryGetValue(face, out s);
        return new PortraitJob { src = src.GetPixels32(), sw = src.width, sh = src.height, spot = s, card = card, glasses = glasses };
    }

    public const int PhotoW = PW, PhotoH = PH;

    public static Texture2D ToTexture(Color[] px)
    {
        var tex = new Texture2D(PW, PH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    public static bool HasPortrait(string face)
    {
        return !string.IsNullOrEmpty(face) && Resources.Load<Texture2D>("Faces/" + face) != null && Spots().ContainsKey(face);
    }

    // 사진 속 얼굴이 이미 안경을 쓰고 있나 (그 사진으로 만든 3D 손님도 안경이 그려져 있다)
    public static bool PaintedGlasses(string face)
    {
        FaceSpot s;
        return !string.IsNullOrEmpty(face) && Spots().TryGetValue(face, out s) && s.glasses;
    }

    static Dictionary<string, FaceSpot> Spots()
    {
        if (spots != null) return spots;
        spots = new Dictionary<string, FaceSpot>();
        var j = Resources.Load<TextAsset>("Faces/faces");
        if (j != null)
            foreach (var f in JsonUtility.FromJson<FaceSpotList>(j.text).faces)
                if (f.left_eye != null && f.left_eye.Length == 2 && f.right_eye != null && f.right_eye.Length == 2) spots[f.id] = f;
        return spots;
    }

    // 손님의 왼쪽(사진의 오른쪽)이면 eye = L, 바깥쪽 = +x
    static void DrawMark(Color[] px, string m, Vector2 L, Vector2 R, float d, Vector2 down)
    {
        bool left = m.Contains("left");
        var eye = left ? L : R;
        var outward = new Vector2(left ? 1 : -1, 0);
        var mole = new Color(0.16f, 0.1f, 0.08f);
        switch (m)
        {
            case "mole_left_cheek": case "mole_right_cheek":
                Dot(px, eye + outward * (0.12f * d) + down * (0.72f * d), 0.05f * d, mole); break;
            case "mole_left_brow": case "mole_right_brow":
                Dot(px, eye + outward * (0.05f * d) - down * (0.55f * d), 0.045f * d, mole); break;
            case "mole_chin":
                Dot(px, (L + R) / 2 + down * (1.5f * d), 0.05f * d, mole); break;
            case "scar_left_brow": case "scar_right_brow":
            {
                // 눈썹을 끊고 지나가는 흉터: 이마 피부색으로 눈썹에 틈을 내고, 그 위에 분홍 선
                var c = eye - down * (0.3f * d) + outward * (0.05f * d);
                var a = c + (-outward * 0.12f + down * 0.2f) * d;
                var b = c + (outward * 0.12f - down * 0.2f) * d;
                var skin = Sample(px, eye - down * (0.62f * d));
                Stroke(px, a, b, 0.09f * d, skin, 0.9f);
                Stroke(px, a, b, 0.045f * d, Color.Lerp(skin, new Color(0.85f, 0.45f, 0.45f), 0.7f), 0.95f);
                break;
            }
        }
    }

    // 안경 사진({face}_glasses)이 없을 때만: 3D 손님과 같은 가는 둥근 테 (12-16, 각진 네모 테·옆으로 뻗은 다리가 덧그린 선처럼 보였다).
    // 다리는 앞에서 거의 안 보이므로 테 끝에서 짧게만. 테 아래 살에 옅은 그림자.
    static void DrawGlasses(Color[] px, Vector2 L, Vector2 R, float d)
    {
        var c = new Color(0.06f, 0.06f, 0.07f);
        float rx = 0.40f * d, ry = 0.32f * d, t = 0.032f * d;
        var down = new Vector2(0, -0.04f * d);
        var inner = Mathf.Sign(R.x - L.x);   // 사진의 L 에서 R 쪽
        const int seg = 28;
        foreach (var e in new[] { L, R })
        {
            var o = e + down;
            float side = e == L ? -inner : inner;   // 얼굴 바깥쪽
            for (int k = 0; k < seg; k++)
            {
                float a0 = k * Mathf.PI * 2 / seg, a1 = (k + 1) * Mathf.PI * 2 / seg;
                var p0 = o + new Vector2(Mathf.Cos(a0) * rx, Mathf.Sin(a0) * ry);
                var p1 = o + new Vector2(Mathf.Cos(a1) * rx, Mathf.Sin(a1) * ry);
                Stroke(px, p0 + new Vector2(0.02f * d, -0.05f * d), p1 + new Vector2(0.02f * d, -0.05f * d), t * 1.6f, new Color(0, 0, 0), 0.10f);   // 그림자
                Stroke(px, p0, p1, Mathf.Sin(a0) > 0.3f ? t * 1.15f : t, c, 0.85f);   // 윗테가 조금 굵다
            }
            Stroke(px, o + new Vector2(side * rx, 0.18f * ry), o + new Vector2(side * (rx + 0.16f * d), 0.24f * ry), t, c, 0.8f);   // 경첩·다리 시작
        }
        // 코걸이: 두 테 안쪽 윗부분을 잇는 낮은 아치
        var b0 = L + down + new Vector2(inner * rx * 0.97f, 0.25f * ry);
        var b1 = R + down - new Vector2(inner * rx * 0.97f, -0.25f * ry);
        var mid = (b0 + b1) / 2 + new Vector2(0, 0.10f * d);
        Stroke(px, b0, mid, t, c, 0.85f); Stroke(px, mid, b1, t, c, 0.85f);
    }

    // 가장자리가 부드러운 점
    static void Dot(Color[] px, Vector2 at, float r, Color c)
    {
        r = Mathf.Max(r, 1.2f);
        for (int y = Mathf.FloorToInt(at.y - r - 1); y <= at.y + r + 1; y++)
            for (int x = Mathf.FloorToInt(at.x - r - 1); x <= at.x + r + 1; x++)
                Blend(px, x, y, c, Mathf.Clamp01(r + 0.5f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), at)) * 0.9f);
    }

    // 두께 t 인 부드러운 선
    static void Stroke(Color[] px, Vector2 a, Vector2 b, float t, Color c, float alpha)
    {
        t = Mathf.Max(t, 0.8f);
        var ab = b - a;
        float len2 = Mathf.Max(ab.sqrMagnitude, 1e-4f);
        int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x) - t - 1), x1 = Mathf.CeilToInt(Mathf.Max(a.x, b.x) + t + 1);
        int y0 = Mathf.FloorToInt(Mathf.Min(a.y, b.y) - t - 1), y1 = Mathf.CeilToInt(Mathf.Max(a.y, b.y) + t + 1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                float dist = Vector2.Distance(p, a + ab * k);
                Blend(px, x, y, c, Mathf.Clamp01(t / 2 + 0.5f - dist) * alpha);
            }
    }

    // 둘레 3×3 평균 색
    static Color Sample(Color[] px, Vector2 at)
    {
        var sum = Color.clear; int n = 0;
        for (int y = (int)at.y - 1; y <= (int)at.y + 1; y++)
            for (int x = (int)at.x - 1; x <= (int)at.x + 1; x++)
                if (x >= 0 && y >= 0 && x < PW && y < PH) { sum += px[y * PW + x]; n++; }
        return n > 0 ? sum / n : Color.gray;
    }

    static void Blend(Color[] px, int x, int y, Color c, float a)
    {
        if (a <= 0 || x < 0 || y < 0 || x >= PW || y >= PH) return;
        int i = y * PW + x;
        px[i] = Color.Lerp(px[i], c, a);
    }

    // 오래된 사진: 빛바랜 누런 색 (손님 모델로 찍은 사진에도 쓴다)
    public static void Fade(Color[] px)
    {
        for (int i = 0; i < px.Length; i++)
        {
            float g = px[i].grayscale;
            px[i] = Color.Lerp(new Color(g * 1.05f, g * 0.95f, g * 0.75f), Color.white, 0.25f);
        }
    }

    static void Set(Color[] px, int x, int y, Color c)
    {
        if (x >= 0 && x < W && y >= 0 && y < H) px[y * W + x] = c;
    }

    static void Rect(Color[] px, int x, int y, int w, int h, Color c)
    {
        for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++) Set(px, i, j, c);
    }

    static void Frame(Color[] px, int x, int y, int w, int h, Color c)
    {
        Rect(px, x, y, w, 1, c); Rect(px, x, y + h - 1, w, 1, c);
        Rect(px, x, y, 1, h, c); Rect(px, x + w - 1, y, 1, h, c);
    }

    static void Ellipse(Color[] px, int cx, int cy, int rx, int ry, Color c)
    {
        for (int j = cy - ry; j <= cy + ry; j++)
            for (int i = cx - rx; i <= cx + rx; i++)
            {
                float dx = (i - cx) / (float)rx, dy = (j - cy) / (float)ry;
                if (dx * dx + dy * dy <= 1f) Set(px, i, j, c);
            }
    }

    static void Line(Color[] px, int x0, int y0, int x1, int y1, Color c)
    {
        int n = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
        for (int k = 0; k <= n; k++)
        {
            int x = x0 + (x1 - x0) * k / Mathf.Max(1, n), y = y0 + (y1 - y0) * k / Mathf.Max(1, n);
            Set(px, x, y, c); Set(px, x + 1, y, c);
        }
    }
}
