using System.Collections.Generic;
using UnityEngine;

// 진열대 상품(StoreGoods) 말고 손님이 사 가는 나머지 물건들의 모양과 포장 (12-12).
// 예전에는 크기와 색만 있는 민무늬 상자라 소금인지 고무장갑인지 알 수 없었다 (사용자: "실제 물건을 레퍼런스 삼아서").
//   굵은소금(투명 봉지 속 알갱이) 고무장갑(비치는 봉지 속 분홍 장갑) 진통제·밴드·성냥·담배(종이 갑) 파스·치즈·고양이 간식(납작한 봉지)
//   김치(서는 봉지) 두부(물 담긴 통에 필름 뚜껑) 양초(네 개를 종이 띠로) 바나나(한 손) 립밤·와인(둘레에 상표) 라이터 비닐우산(투명 비닐, 흰 J 손잡이)
// 그림: Resources/Goods/plain_goods.jpg 한 장, 자리는 plain_goods_map.json (Tools/portraits/plain_goods.py 가 함께 만든다).
// 모양은 처음 쓸 때 한 번 만들어 둔다. 바닥 가운데가 원점이고 앞면은 +z (진열대 상품과 같다).
public partial class StoreWorld
{
    [System.Serializable] class PlainRect { public string id; public float x = 0, y = 0, w = 0, h = 0; }
    [System.Serializable] class PlainMap { public PlainRect[] rects = null; }

    static Dictionary<string, Rect> plainRects;
    static readonly Dictionary<string, Mesh> plainMeshes = new Dictionary<string, Mesh>();
    static Material plainMaterial;

    static bool PlainReady(Material basis)
    {
        if (plainRects == null)
        {
            plainRects = new Dictionary<string, Rect>();
            var map = Resources.Load<TextAsset>("Goods/plain_goods_map");
            if (map != null) foreach (var r in JsonUtility.FromJson<PlainMap>(map.text).rects) plainRects[r.id] = new Rect(r.x, r.y, r.w, r.h);
        }
        if (plainRects.Count == 0 || basis == null) return false;
        if (plainMaterial == null)
        {
            var tex = Resources.Load<Texture2D>("Goods/plain_goods");
            if (tex == null) return false;
            plainMaterial = new Material(basis) { name = "PlainGoods" };
            if (plainMaterial.HasProperty("_BaseMap")) plainMaterial.SetTexture("_BaseMap", tex);
            plainMaterial.mainTexture = tex;
            if (plainMaterial.HasProperty("_BaseColor")) plainMaterial.SetColor("_BaseColor", new Color(0.86f, 0.86f, 0.86f));   // 계산대 조명이 세서 흰 상자가 날아간다
            if (plainMaterial.HasProperty("_Smoothness")) plainMaterial.SetFloat("_Smoothness", 0.42f);
        }
        return true;
    }

    // 진열대 상품 이름표(GoodsKey)가 있어도 모양은 여기 것을 쓰는 물건
    static bool OwnShape(string id) { return id == "wine"; }

    // 그 물건의 모양. 없으면 null (택배·신문은 SoftBox 에 덧붙인다)
    static Mesh PlainMesh(string id, Vector3 size)
    {
        Mesh m;
        if (plainMeshes.TryGetValue(id, out m) && m != null) return m;
        var b = new PlainBuilder();
        switch (id)
        {
            case "painkiller": b.Box(Vector3.zero, size, 0.0012f, "pain", "pain_back", "pain_side", "pain_top"); break;
            case "bandage": b.Box(Vector3.zero, size, 0.0012f, "band", "band_back", "band_side", "band_top"); break;
            case "match": b.Box(Vector3.zero, size, 0.0008f, "match", "match", "match_end", "match_side"); break;
            case "cigarette": b.Box(Vector3.zero, size, 0.0016f, "cig", "cig", "cig_side", "cig_top"); break;
            case "tofu": b.Tub(size, "tofu", "tofu_side", "tray"); break;
            case "salt": b.Pouch(size, "salt", "salt_back", "saltside", 0.92f, 0.55f, 1); break;
            case "kimchi": b.Pouch(size, "kimchi", "kimchi_back", "kimchiside", 0.98f, 0.35f, 2); break;
            case "gloves": b.Pouch(size, "gloves", "gloves_back", "pink", 0.75f, 0f, 3); break;
            case "pas": b.Pouch(size, "pas", "pas_back", "white", 0.9f, 0f, 4); break;
            case "cattreat": b.Pouch(size, "cat", "cat_back", "white", 0.85f, 0f, 5); break;
            case "cheese": b.Box(Vector3.zero, size, 0.004f, "cheese", "cheese_back", "cheese_side", "cheese_side"); break;
            case "lipbalm":
            {
                float r = size.x * 0.5f, h = size.y;
                b.Lathe(Vector3.zero, new[] { 0f, 0f, r * 0.92f, 0f, r, h * 0.02f, r, h * 0.66f }, "balm", true);
                b.Lathe(Vector3.up * (h * 0.665f), new[] { r * 0.90f, 0f, r * 1.02f, h * 0.004f, r * 1.02f, h * 0.30f, r * 0.90f, h * 0.33f, 0f, h * 0.335f }, "pinkcap", false);
                break;
            }
            case "wine":
            {
                float r = size.x * 0.5f, h = size.y;
                b.Lathe(Vector3.zero, new[] { 0f, 0f, r * 0.94f, 0f, r, h * 0.015f, r, h * 0.60f, r * 0.93f, h * 0.655f, r * 0.66f, h * 0.70f, r * 0.40f, h * 0.745f, r * 0.37f, h * 0.80f }, "glass", false, 28);
                b.Lathe(Vector3.up * (h * 0.80f), new[] { r * 0.385f, 0f, r * 0.385f, h * 0.165f, r * 0.43f, h * 0.17f, r * 0.43f, h * 0.196f, r * 0.36f, h * 0.20f, 0f, h * 0.20f }, "foil", false, 20);
                b.Lathe(Vector3.up * (h * 0.17f), new[] { r * 1.008f, 0f, r * 1.008f, h * 0.31f }, "wine", true, 20, 0.40f);
                break;
            }
            case "candle":
            {
                // 흰 양초 넷을 종이 띠로 묶었다
                float r = size.x * 0.245f;
                for (int i = 0; i < 4; i++)
                {
                    float h = size.y - 0.012f - (i % 3) * 0.002f;
                    var at = new Vector3((i % 2 == 0 ? -1f : 1f) * r * 1.01f, 0f, (i < 2 ? -1f : 1f) * r * 1.01f);
                    b.Lathe(at, new[] { 0f, 0f, r, 0f, r, h - 0.004f, r * 0.72f, h, r * 0.35f, h - 0.002f, 0f, h - 0.002f }, "wax", false);
                    b.Lathe(at + Vector3.up * (h - 0.003f), new[] { 0.0011f, 0f, 0.0011f, 0.012f, 0f, 0.013f }, "wick", false, 6);
                }
                b.Box(new Vector3(0f, size.y * 0.24f, 0f), new Vector3(size.x * 1.01f, size.y * 0.45f, size.z * 1.01f), r * 0.9f, "candle", "candle", "candle", "wax");
                break;
            }
            case "banana":
            {
                // 한 손에 네 개: 꼭지에서 부챗살로 벌어지며 바닥에 휘어 눕는다
                for (int i = 0; i < 4; i++)
                {
                    float f = i - 1.5f, yaw = f * 11f, lift = 0.020f + Mathf.Abs(f) * 0.0012f;
                    var turn = Quaternion.Euler(0f, yaw, 0f);
                    var stem = new Vector3(-size.x * 0.46f, size.y * 0.78f, f * 0.004f);
                    var mid = stem + turn * new Vector3(size.x * 0.40f, 0f, f * 0.010f); mid.y = lift - 0.014f;
                    var tip = stem + turn * new Vector3(size.x * 0.96f, 0f, f * 0.006f); tip.y = size.y * 0.62f;
                    b.Tube(stem, mid, tip, u => 0.0158f * Mathf.Min(1f, 0.26f + 3.6f * Mathf.Max(0f, u - 0.09f)) * Mathf.Min(1f, 0.30f + 5.5f * (1f - u)), "peel", 20, 9);
                }
                b.Box(new Vector3(-size.x * 0.475f, size.y * 0.80f - 0.004f, 0f), new Vector3(0.013f, 0.013f, 0.026f), 0.004f, "wick", "wick", "wick", "wick");
                b.Quad(new Vector3(size.x * 0.06f, size.y * 0.42f, size.z * 0.44f), Quaternion.Euler(-38f, 0f, 0f), 0.022f, 0.022f, "sticker");
                break;
            }
            case "lighter":
            {
                float h = size.y;
                b.Box(new Vector3(0f, 0f, 0f), new Vector3(size.x, h * 0.80f, size.z), 0.0035f, "lighter", "lighter", "red", "red");
                b.Box(new Vector3(size.x * 0.10f, h * 0.79f, 0f), new Vector3(size.x * 0.74f, h * 0.17f, size.z * 0.92f), 0.002f, "metal", "metal", "metal", "metal");   // 바람막이
                b.Box(new Vector3(-size.x * 0.36f, h * 0.79f, 0f), new Vector3(size.x * 0.24f, h * 0.10f, size.z * 0.70f), 0.0015f, "red", "red", "red", "red");            // 누르는 단추
                b.Disc(new Vector3(-size.x * 0.10f, h * 0.945f, 0f), h * 0.052f, size.z * 0.55f, "black");                                                             // 부싯돌 바퀴
                break;
            }
            case "umbrella":
            {
                // 접어서 끈으로 여민 투명 비닐우산: 아래가 손잡이가 아니라 꼭지 (세우면 꼭지로 선다)
                float h = size.y, r = size.x * 0.5f;
                b.Lathe(Vector3.zero, new[] { 0f, 0f, 0.003f, 0.001f, 0.0035f, 0.030f, 0f, 0.031f }, "metal", false, 8);
                b.Pleats(new Vector3(0f, 0.026f, 0f), h * 0.70f, r, "vinyl", "vinyl2");
                b.Lathe(Vector3.up * (h * 0.30f), new[] { r * 0.93f, 0f, r * 0.96f, 0.002f, r * 0.96f, 0.016f, r * 0.93f, 0.018f }, "white", false);                        // 여밈 끈
                b.Lathe(Vector3.up * (h * 0.72f), new[] { 0.0045f, 0f, 0.0045f, h * 0.10f }, "metal", false, 8);
                // J 손잡이
                var s = new Vector3(0f, h * 0.80f, 0f);
                b.Tube(s, s + Vector3.up * h * 0.065f, s + Vector3.up * h * 0.13f, u => 0.0080f, "handle", 6, 9);
                b.Tube(s + Vector3.up * h * 0.13f, s + new Vector3(0.004f, h * 0.245f, 0f), s + new Vector3(0.040f, h * 0.155f, 0f), u => 0.0080f, "handle", 12, 9);
                break;
            }
            default: return null;
        }
        m = b.ToMesh("Plain_" + id);
        plainMeshes[id] = m;
        return m;
    }

    // 포장이 있는 물건을 parent 밑에 만든다. 눕혀 놓는 것은 이 조각만 돌린다 (LayFlat)
    bool PlainDress(Transform parent, string id, Vector3 size)
    {
        if (!PlainReady(itemMaterial)) return false;
        var mesh = PlainMesh(id, size);
        if (mesh == null) return false;
        var go = new GameObject("Body");
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = plainMaterial;
        return true;
    }

    // ------------------------------------------------------------ 눕혀 놓기

    // 계산대에 놓으면 눕는 것: 납작한 봉지·신문은 앞면이 위로 (점원이 바로 읽게), 우산은 계산대 모서리를 따라 길게.
    // 예전에는 신문도 장갑도 55cm 우산도 세워져 있었다
    static bool LiesDown(string id)
    {
        switch (id)
        {
            case "gloves": case "pas": case "cattreat": case "cheese": case "match": case "newspaper": case "umbrella": return true;
        }
        return false;
    }

    // 눕힌(down) 또는 세운 크기와 자세로. 손에 쥐면 다시 세운다 (GripGoods). 물건 밑의 "Body" 조각만 돌리므로 물건의 원점(바닥 가운데)은 그대로다
    void LayFlat(Goods g, bool down, float dur = 0.14f)
    {
        if (g.lying == down || g.t == null || !LiesDown(g.id)) return;
        var body = g.t.Find("Body");
        if (body == null) return;
        if (down) g.upright = g.size;
        g.lying = down;
        var up = g.upright;
        bool longOne = g.id == "umbrella";
        g.size = !down ? up : longOne ? new Vector3(up.y, up.x, up.z) : new Vector3(up.x, up.z, up.y);
        var rot = !down ? Quaternion.identity : longOne ? Quaternion.Euler(0f, 0f, 90f) * Quaternion.Euler(0f, 90f, 0f) : Quaternion.Euler(-90f, 0f, 0f);
        var pos = !down ? Vector3.zero : longOne ? new Vector3(up.y * 0.5f, up.x * 0.5f, 0f) : new Vector3(0f, up.z * 0.5f, up.y * 0.5f);
        if (dur <= 0f) { body.localPosition = pos; body.localRotation = rot; }
        else StartCoroutine(LayTo(body, pos, rot, dur));
    }

    static System.Collections.IEnumerator LayTo(Transform body, Vector3 pos, Quaternion rot, float dur)
    {
        var p0 = body.localPosition;
        var r0 = body.localRotation;
        for (float s = 0f; s < dur && body != null; s += Time.deltaTime)
        {
            float f = Mathf.SmoothStep(0f, 1f, s / dur);
            body.localPosition = Vector3.Lerp(p0, pos, f);
            body.localRotation = Quaternion.Slerp(r0, rot, f);
            yield return null;
        }
        if (body == null) yield break;
        body.localPosition = pos;
        body.localRotation = rot;
    }

    // ------------------------------------------------------------ 모양 만들기

    class PlainBuilder
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();

        static Vector2 At(string part, float x, float y)
        {
            Rect r;
            if (!plainRects.TryGetValue(part, out r)) return Vector2.zero;
            return new Vector2(r.x + Mathf.Clamp01(x) * r.width, r.y + Mathf.Clamp01(y) * r.height);
        }

        int Add(Vector3 p, Vector3 nn, Vector2 u) { v.Add(p); n.Add(nn); uv.Add(u); return v.Count - 1; }

        // 법선 쪽에서 보이게 감는다
        void Tri(int a, int b, int c)
        {
            var f = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (f.sqrMagnitude < 1e-16f) return;
            t.Add(a);
            if (Vector3.Dot(f, n[a] + n[b] + n[c]) >= 0f) { t.Add(b); t.Add(c); } else { t.Add(c); t.Add(b); }
        }

        void Grid(int start, int nu, int nv) { for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) { int q = start + j * (nu + 1) + i; Tri(q, q + 1, q + nu + 2); Tri(q, q + nu + 2, q + nu + 1); } }

        // 모서리가 둥근 상자. at 은 바닥 가운데. 앞 +z, 뒤 -z, 옆 ±x, 위·아래 ±y
        public void Box(Vector3 at, Vector3 size, float r, string front, string back, string side, string top)
        {
            var h = size * 0.5f;
            r = Mathf.Min(r, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.95f);
            Vector3[] N = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };
            for (int f = 0; f < 6; f++)
            {
                // 그 면을 바로 보는 사람의 오른쪽·위쪽
                var up = f == 4 ? Vector3.back : f == 5 ? Vector3.forward : Vector3.up;
                var right = Vector3.Cross(up, -N[f]);
                float hu = Mathf.Abs(Vector3.Dot(right, h)), hw = Mathf.Abs(Vector3.Dot(up, h)), hn = Mathf.Abs(Vector3.Dot(N[f], h));
                float[] lu = { -hu, -(hu - r * 0.4f), -(hu - r), hu - r, hu - r * 0.4f, hu }, lw = { -hw, -(hw - r * 0.4f), -(hw - r), hw - r, hw - r * 0.4f, hw };
                string part = f == 0 ? front : f == 1 ? back : f < 4 ? side : top;
                int b = v.Count;
                foreach (float y in lw)
                    foreach (float x in lu)
                    {
                        var p = N[f] * hn + right * x + up * y;
                        var inner = new Vector3(Mathf.Clamp(p.x, -(h.x - r), h.x - r), Mathf.Clamp(p.y, -(h.y - r), h.y - r), Mathf.Clamp(p.z, -(h.z - r), h.z - r));
                        var d = (p - inner).normalized;
                        Add(at + Vector3.up * h.y + inner + d * r, d, At(part, x / (2f * hu) + 0.5f, y / (2f * hw) + 0.5f));
                    }
                Grid(b, 5, 5);
            }
        }

        // 물 담긴 통에 필름 뚜껑 (두부): 위로 갈수록 조금 넓고, 테두리가 나와 있다. 그림은 위에
        public void Tub(Vector3 size, string lid, string side, string rim)
        {
            float w = size.x * 0.5f, d = size.z * 0.5f, h = size.y - 0.003f;
            int b = v.Count;
            for (int f = 0; f < 4; f++)
            {
                var N = f == 0 ? Vector3.forward : f == 1 ? Vector3.back : f == 2 ? Vector3.right : Vector3.left;
                var right = Vector3.Cross(Vector3.up, -N);
                float hn = f < 2 ? d : w, hu = f < 2 ? w : d;
                b = v.Count;
                for (int j = 0; j <= 1; j++)
                    for (int i = 0; i <= 1; i++)
                    {
                        float k = j == 0 ? 0.86f : 0.95f;
                        Add(N * hn * k + right * hu * k * (i * 2 - 1) + Vector3.up * h * j, (N + Vector3.down * 0.15f).normalized, At(side, i, j));
                    }
                Grid(b, 1, 1);
            }
            Box(new Vector3(0f, h - 0.001f, 0f), new Vector3(size.x, 0.004f, size.z), 0.0015f, rim, rim, rim, lid);
        }

        // 비닐 봉지: 앞·뒤 두 장이 가운데로 불룩하고 옆과 위는 붙어 있다. full: 불룩한 모양(1 에 가까울수록 각지다), foot: 바닥이 두꺼워 서는 정도
        public void Pouch(Vector3 size, string front, string back, string edge, float full, float foot, int seed)
        {
            const int NU = 16, NV = 18;
            float w = size.x * 0.5f, d = size.z * 0.5f, e = Mathf.Lerp(0.75f, 0.30f, full);
            for (int s = 0; s < 2; s++)
            {
                float sign = s == 0 ? 1f : -1f;
                int b = v.Count;
                var pos = new Vector3[NU + 1, NV + 1];
                for (int j = 0; j <= NV; j++)
                    for (int i = 0; i <= NU; i++)
                    {
                        float u = i / (float)NU, y = j / (float)NV, cu = u * 2f - 1f;
                        float across = Mathf.Pow(Mathf.Max(0f, 1f - cu * cu), e);
                        float topSeal = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.80f, y)) * (y > 0.945f ? 0f : 1f);
                        float low = Mathf.Pow(Mathf.Clamp01(y / Mathf.Lerp(0.16f, 0.03f, foot)), 0.5f);
                        float bulge = across * topSeal * Mathf.Max(low, foot * 0.92f) * Mathf.Lerp(1f, 1.12f - 0.30f * y, foot);
                        float wr = (Mathf.PerlinNoise(u * 5f + seed * 7.1f + s * 3f, y * 6f + seed * 3.7f) - 0.5f) * 2f;
                        float z = d * 0.94f * Mathf.Min(1f, bulge) + wr * Mathf.Min(0.0022f, d * 0.10f) * (0.25f + across * topSeal);
                        float side = w * (1f - 0.03f * Mathf.Sin(y * Mathf.PI) * (foot > 0f ? 1f : 0.5f));   // 속이 찬 만큼 허리가 조금 들어간다
                        pos[i, j] = new Vector3(-cu * side * sign, y * size.y, sign * Mathf.Max(0.0006f, z));
                    }
                for (int j = 0; j <= NV; j++)
                    for (int i = 0; i <= NU; i++)
                    {
                        var du = pos[Mathf.Min(NU, i + 1), j] - pos[Mathf.Max(0, i - 1), j];
                        var dv = pos[i, Mathf.Min(NV, j + 1)] - pos[i, Mathf.Max(0, j - 1)];
                        var nn = Vector3.Cross(du, dv).normalized;
                        if (nn.z * sign < 0f) nn = -nn;
                        Add(pos[i, j], nn, At(s == 0 ? front : back, i / (float)NU, j / (float)NV));
                    }
                Grid(b, NU, NV);
            }
            if (foot > 0f)
            {
                // 바닥 (접힌 밑면)
                int b = v.Count;
                for (int i = 0; i <= NU; i++)
                {
                    float cu = i / (float)NU * 2f - 1f, z = d * 0.94f * foot * 0.92f * Mathf.Pow(Mathf.Max(0f, 1f - cu * cu), e);
                    Add(new Vector3(cu * w, 0.0005f, -z), Vector3.down, At(edge, 0.5f, 0.5f));
                    Add(new Vector3(cu * w, 0.0005f, z), Vector3.down, At(edge, 0.5f, 0.5f));
                }
                for (int i = 0; i < NU; i++) { int q = b + i * 2; Tri(q, q + 1, q + 3); Tri(q, q + 3, q + 2); }
            }
        }

        // 돌려 깎은 모양. prof: (반지름, 높이) 쌍, 아래에서 위로. wrap 이면 그림을 둘레에 한 바퀴 감는다 (앞면 가운데가 그림의 1/4 자리)
        // arc 가 1 보다 작으면 앞쪽 그만큼만 (병의 상표)
        public void Lathe(Vector3 at, float[] prof, string part, bool wrap, int seg = 20, float arc = 1f)
        {
            int np = prof.Length / 2;
            float y0 = prof[1], y1 = prof[prof.Length - 1];
            for (int j = 0; j + 1 < np; j++)
            {
                float ra = prof[j * 2], ya = prof[j * 2 + 1], rb = prof[j * 2 + 2], yb = prof[j * 2 + 3];
                var slope = new Vector2(yb - ya, ra - rb).normalized;                 // (바깥, 위)
                int b = v.Count;
                for (int k = 0; k <= 1; k++)
                    for (int i = 0; i <= seg; i++)
                    {
                        float f = i / (float)seg, a = (arc < 1f ? (f - 0.5f) * arc : f - 0.25f) * Mathf.PI * 2f;     // f 0.25 가 앞(+z), 보는 사람의 오른쪽(-x)으로 감는다
                        var o = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                        float r = k == 0 ? ra : rb, y = k == 0 ? ya : yb;
                        Add(at + o * r + Vector3.up * y, o * slope.x + Vector3.up * slope.y, wrap ? At(part, f, Mathf.InverseLerp(y0, y1, y)) : At(part, 0.5f, 0.5f));
                    }
                Grid(b, seg, 1);
            }
        }

        // 여러 겹 접힌 비닐 (우산): 둘레가 물결치고 아래(꼭지)와 위로 갈수록 가늘다
        public void Pleats(Vector3 at, float h, float r, string light, string dark)
        {
            const int SEG = 48, NV = 12;
            int b = v.Count;
            for (int j = 0; j <= NV; j++)
                for (int i = 0; i <= SEG; i++)
                {
                    float y = j / (float)NV, a = i / (float)SEG * Mathf.PI * 2f + y * 0.9f;                    // 여미면서 조금 비틀린다
                    float fold = 0.5f + 0.5f * Mathf.Cos(i / (float)SEG * Mathf.PI * 2f * 8f);
                    float body = Mathf.Min(1f, 0.22f + y * 1.9f) * Mathf.Lerp(1f, 0.80f, Mathf.InverseLerp(0.75f, 1f, y)) * (Mathf.Abs(y - 0.40f) < 0.09f ? 0.92f : 1f);
                    float rr = r * 0.96f * body * Mathf.Lerp(0.70f, 1f, fold);
                    var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float da = Mathf.Sin(i / (float)SEG * Mathf.PI * 2f * 8f);
                    var nn = (o + new Vector3(-o.z, 0f, o.x) * da * 0.8f).normalized;
                    Add(at + o * rr + Vector3.up * y * h, nn, At(fold > 0.45f ? light : dark, 0.5f, 0.5f));
                }
            Grid(b, SEG, NV);
        }

        // 굽은 대롱 (바나나·손잡이). a→m→c 를 지나는 곡선, u 는 길이 방향 그림
        public void Tube(Vector3 a, Vector3 m, Vector3 c, System.Func<float, float> radius, string part, int nv, int seg)
        {
            var ctrl = m * 2f - (a + c) * 0.5f;
            int b = v.Count;
            var side = Vector3.Cross(c - a, m - (a + c) * 0.5f);
            side = side.sqrMagnitude > 1e-10f ? side.normalized : Vector3.Cross(c - a, Vector3.right).normalized;
            for (int j = 0; j <= nv; j++)
            {
                float u = j / (float)nv;
                var p = a * (1f - u) * (1f - u) + ctrl * 2f * u * (1f - u) + c * u * u;
                var d = ((ctrl - a) * (1f - u) + (c - ctrl) * u).normalized;
                var e = Vector3.Cross(d, side).normalized;
                float r = radius(u);
                for (int i = 0; i <= seg; i++)
                {
                    float an = i / (float)seg * Mathf.PI * 2f;
                    var o = side * Mathf.Cos(an) + e * Mathf.Sin(an);
                    Add(p + o * r, o, At(part, u, i / (float)seg));
                }
            }
            Grid(b, seg, nv);
            // 끝 막기
            for (int s = 0; s < 2; s++)
            {
                int row = b + (s == 0 ? 0 : nv * (seg + 1));
                var d = s == 0 ? (a - ctrl).normalized : (c - ctrl).normalized;
                var end = At(part == "peel" ? "bananatip" : part, 0.5f, 0.5f);
                int mid = Add(s == 0 ? a : c, d, end);
                for (int i = 0; i < seg; i++) { int q = Add(v[row + i], d, end), q2 = Add(v[row + i + 1], d, end); Tri(mid, q, q2); }
            }
        }

        // 옆으로 누운 작은 바퀴 (축이 z)
        public void Disc(Vector3 at, float r, float thick, string part)
        {
            const int SEG = 14;
            for (int s = -1; s <= 1; s += 2)
            {
                int mid = Add(at + Vector3.forward * s * thick * 0.5f, Vector3.forward * s, At(part, 0.5f, 0.5f)), b = v.Count;
                for (int i = 0; i <= SEG; i++) { float a = i * Mathf.PI * 2f / SEG; Add(at + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, s * thick * 0.5f), Vector3.forward * s, At(part, 0.5f, 0.5f)); }
                for (int i = 0; i < SEG; i++) Tri(mid, b + i, b + i + 1);
            }
            int c = v.Count;
            for (int k = 0; k <= 1; k++) for (int i = 0; i <= SEG; i++) { float a = i * Mathf.PI * 2f / SEG; var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f); Add(at + o * r + Vector3.forward * (k - 0.5f) * thick, o, At(part, 0.5f, 0.5f)); }
            Grid(c, SEG, 1);
        }

        // 붙인 딱지 하나. rot 의 +z 가 보이는 쪽
        public void Quad(Vector3 at, Quaternion rot, float w, float h, string part)
        {
            int b = v.Count;
            for (int j = 0; j <= 1; j++) for (int i = 0; i <= 1; i++) Add(at + rot * new Vector3(-(i - 0.5f) * w, (j - 0.5f) * h, 0f), rot * Vector3.forward, At(part, i, j));
            Grid(b, 1, 1);
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }
    }
}
