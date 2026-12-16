using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 편의점 집기와 상품 (실제 한국 편의점 사진을 보고 정한 구성: 선반을 꽉 채우고, 같은 상품을 여러 줄 나란히, 구역마다 간판).
// 상품은 모두 지어낸 상표다. 그림은 Assets/Art/Products (Tools/portraits/products.py 가 만든 아틀라스, 출처 CREDITS.md).
// 상품 하나하나가 아니라 선반 한 칸(약 1m)씩 메시를 합친다. 이름 규칙은 순찰 이상현상이 쓴다:
//   Product_P / Product_N  진열대의 +x 면 / -x 면 상품    Fridge_Bottle  냉장고 상품
public static class StoreGoods
{
    const string Dir = "Assets/Art/Products", MeshPath = "Assets/Art/Meshes/StoreGoods.asset", ResDir = "Assets/Resources/Goods";

    [System.Serializable] class Item { public string id, section, shape, name; public int index; public float w, h, d; }
    [System.Serializable] class Items { public int cols, rows; public Item[] items; }

    static Dictionary<string, List<Item>> sections;
    static Dictionary<string, Item> byId;
    static Material goods, signs, glow, steel, white, dark, glass, black;
    static Object container;
    static System.Random rng;

    // ------------------------------------------------------------ 메시 만들기

    class Geo
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> t = new List<int>();

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            // 법선 쪽에서 보이게 감는다
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), na + nb + nc) < 0) { var x = b; b = c; c = x; x = nb; nb = nc; nc = x; var y = ub; ub = uc; uc = y; }
            int k = v.Count;
            v.Add(a); v.Add(b); v.Add(c); n.Add(na.normalized); n.Add(nb.normalized); n.Add(nc.normalized); uv.Add(ua); uv.Add(ub); uv.Add(uc);
            t.Add(k); t.Add(k + 1); t.Add(k + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            Tri(a, b, c, nrm, nrm, nrm, ua, ub, uc);
            Tri(a, c, d, nrm, nrm, nrm, ua, uc, ud);
        }

        public void Add(Geo g, Matrix4x4 m)
        {
            int k = v.Count;
            for (int i = 0; i < g.v.Count; i++) { v.Add(m.MultiplyPoint3x4(g.v[i])); n.Add(m.MultiplyVector(g.n[i]).normalized); uv.Add(g.uv[i]); }
            foreach (var i in g.t) t.Add(k + i);
        }

        public Mesh ToMesh(string name)
        {
            // 같은 꼭짓점을 합치고 압축한다 (합치지 않으면 메시 파일이 200MB 를 넘어 GitHub 에 올릴 수 없다)
            var map = new Dictionary<string, int>();
            var pv = new List<Vector3>(); var pn = new List<Vector3>(); var pu = new List<Vector2>(); var idx = new List<int>();
            foreach (var i in t)
            {
                Vector3 a = v[i], b = n[i];
                var key = Mathf.RoundToInt(a.x * 10000) + "," + Mathf.RoundToInt(a.y * 10000) + "," + Mathf.RoundToInt(a.z * 10000) + "," + Mathf.RoundToInt(b.x * 40) + "," + Mathf.RoundToInt(b.y * 40) + "," + Mathf.RoundToInt(b.z * 40) + "," + Mathf.RoundToInt(uv[i].x * 8192) + "," + Mathf.RoundToInt(uv[i].y * 8192);
                int k;
                if (!map.TryGetValue(key, out k)) { k = pv.Count; map[key] = k; pv.Add(a); pn.Add(b); pu.Add(uv[i]); }
                idx.Add(k);
            }
            var m = new Mesh { name = name };
            if (pv.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(pv); m.SetNormals(pn); m.SetUVs(0, pu); m.SetTriangles(idx, 0);
            m.RecalculateBounds();
            MeshUtility.Optimize(m);
            MeshUtility.SetMeshCompression(m, ModelImporterMeshCompression.Medium);
            if (container == null) { AssetDatabase.DeleteAsset(MeshPath); AssetDatabase.CreateAsset(m, MeshPath); container = m; }
            else AssetDatabase.AddObjectToAsset(m, container);
            return m;
        }
    }

    // 아틀라스 칸의 UV. 왼쪽 절반이 앞면, 오른쪽 절반이 뒷면.
    static Vector2 Cell(int i, float u, float v)
    {
        const float e = 0.006f;
        u = Mathf.Lerp(e, 1 - e, u); v = Mathf.Lerp(e, 1 - e, v);
        return new Vector2((i % 8 + u) / 8f, 1f - (i / 8 + 1 - v) / 8f);
    }
    static Vector2 Front(int i, float u, float v) { return Cell(i, Mathf.Clamp01(u) * 0.494f + 0.003f, v); }
    static Vector2 Back(int i, float u, float v) { return Cell(i, 0.503f + Mathf.Clamp01(u) * 0.494f, v); }
    static Vector2 Swatch(int cell, int k) { return Cell(cell, (k % 8 + 0.5f) / 8f, 1f - (k / 8 + 0.5f) / 8f); }
    static Vector2 Own(Item it) { return Swatch(62, it.index); }              // 상품 바탕색(병 몸통색)
    static Vector2 Common(int k) { return Swatch(63, k); }                    // 0 흰 1 검 2 은 3 밝은회 4 빨 5 파 6 초 7 노 8 회 9 종이 10 소주병

    static void BoxGeo(Geo g, Vector3 lo, Vector3 hi, System.Func<int, float, float, Vector2> uv)
    {
        Vector3 a = lo, b = hi;
        g.Quad(new Vector3(b.x, a.y, b.z), new Vector3(a.x, a.y, b.z), new Vector3(a.x, b.y, b.z), new Vector3(b.x, b.y, b.z), Vector3.forward, uv(0, 0, 0), uv(0, 1, 0), uv(0, 1, 1), uv(0, 0, 1));
        g.Quad(new Vector3(a.x, a.y, a.z), new Vector3(b.x, a.y, a.z), new Vector3(b.x, b.y, a.z), new Vector3(a.x, b.y, a.z), Vector3.back, uv(1, 0, 0), uv(1, 1, 0), uv(1, 1, 1), uv(1, 0, 1));
        g.Quad(new Vector3(a.x, a.y, a.z), new Vector3(a.x, a.y, b.z), new Vector3(a.x, b.y, b.z), new Vector3(a.x, b.y, a.z), Vector3.left, uv(2, 0, 0), uv(2, 1, 0), uv(2, 1, 1), uv(2, 0, 1));
        g.Quad(new Vector3(b.x, a.y, a.z), new Vector3(b.x, a.y, b.z), new Vector3(b.x, b.y, b.z), new Vector3(b.x, b.y, a.z), Vector3.right, uv(2, 0, 0), uv(2, 1, 0), uv(2, 1, 1), uv(2, 0, 1));
        g.Quad(new Vector3(b.x, b.y, b.z), new Vector3(a.x, b.y, b.z), new Vector3(a.x, b.y, a.z), new Vector3(b.x, b.y, a.z), Vector3.up, uv(3, 0, 0), uv(3, 1, 0), uv(3, 1, 1), uv(3, 0, 1));
        g.Quad(new Vector3(b.x, a.y, b.z), new Vector3(a.x, a.y, b.z), new Vector3(a.x, a.y, a.z), new Vector3(b.x, a.y, a.z), Vector3.down, uv(2, 0, 0), uv(2, 1, 0), uv(2, 1, 1), uv(2, 0, 1));
    }

    // 회전체: 옆선(반지름, 높이) 을 돌린다. 앞(+z)이 라벨 앞면의 가운데. label(높이) 가 null 이면 fixedUv 색.
    static void Lathe(Geo g, IList<Vector2> prof, System.Func<int, float, Vector2?> seg, int sides = 12)
    {
        for (int i = 0; i + 1 < prof.Count; i++)
        {
            Vector2 p = prof[i], q = prof[i + 1];
            var slope = new Vector2(q.y - p.y, p.x - q.x);
            for (int k = 0; k < sides; k++)
            {
                float a0 = k / (float)sides, a1 = (k + 1) / (float)sides;
                Vector3 d0 = Dir2(a0), d1 = Dir2(a1);
                Vector3 n0 = (d0 * slope.x + Vector3.up * slope.y).normalized, n1 = (d1 * slope.x + Vector3.up * slope.y).normalized;
                if (slope.sqrMagnitude < 1e-12f) { n0 = d0; n1 = d1; }
                Vector3 A = d0 * p.x + Vector3.up * p.y, B = d1 * p.x + Vector3.up * p.y, C = d1 * q.x + Vector3.up * q.y, D = d0 * q.x + Vector3.up * q.y;
                Vector2? fa = seg(i, a0);
                Vector2 ua, ub, uc, ud;
                if (fa != null) ua = ub = uc = ud = fa.Value;
                else { ua = Wrap(a0, 0); ub = Wrap(a1, 0); uc = Wrap(a1, 1); ud = Wrap(a0, 1); }
                g.Tri(A, B, C, n0, n1, n1, ua, ub, uc);
                if (q.x > 1e-5f || p.x < 1e-5f) g.Tri(A, C, D, n0, n1, n0, ua, uc, ud);
            }
        }
    }
    static Item wrapItem;
    // a: 0~1 한 바퀴. 0.25 가 앞(+z) 가운데. 앞 반 바퀴는 앞면, 뒤 반 바퀴는 뒷면.
    static Vector2 Wrap(float a, float v) { float u = a <= 0.5f ? a * 2f : (a - 0.5f) * 2f; return a <= 0.5f ? Front(wrapItem.index, u, v) : Back(wrapItem.index, u, v); }
    static Vector3 Dir2(float a) { float r = a * Mathf.PI * 2f; return new Vector3(Mathf.Cos(r), 0, Mathf.Sin(r)); }

    static Vector2[] V(params float[] f) { var o = new Vector2[f.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = new Vector2(f[i * 2], f[i * 2 + 1]); return o; }

    static readonly Dictionary<string, Geo> shapes = new Dictionary<string, Geo>();

    // 상품 하나. 바닥 가운데가 원점, 앞이 +z.
    static Geo Shape(Item it)
    {
        Geo g;
        if (shapes.TryGetValue(it.id, out g)) return g;
        g = new Geo();
        shapes[it.id] = g;
        wrapItem = it;
        float w = it.w, h = it.h, d = it.d, R = w / 2f;
        Vector2 own = Own(it);
        switch (it.shape)
        {
            case "bag":
            {
                // 빵빵한 봉지: 위아래는 납작하게 눌린 띠, 가운데가 부푼다
                const int nx = 6, ny = 7;
                System.Func<float, float, float> depth = (u, v) =>
                {
                    float vv = Mathf.InverseLerp(0.06f, 0.94f, v);
                    float x = 1f - Mathf.Pow(Mathf.Abs(u * 2f - 1f), 2.6f), y = 1f - Mathf.Pow(Mathf.Abs(vv * 2f - 1f), 3f);
                    return v <= 0.06f || v >= 0.94f ? 0.0015f : 0.0015f + d * 0.5f * Mathf.Sqrt(Mathf.Max(0, x)) * Mathf.Pow(Mathf.Max(0, y), 0.6f);
                };
                for (int side = 0; side < 2; side++)
                {
                    float s = side == 0 ? 1f : -1f;
                    System.Func<int, int, Vector3> P = (i, j) => { float u = i / (float)nx, v = j / (float)ny; if (j == 1) v = 0.065f; if (j == ny - 1) v = 0.935f; float pinch = 1f - 0.05f * (1f - Mathf.Abs(v * 2f - 1f)); return new Vector3(s * (0.5f - u) * w * pinch, v * h, s * depth(u, v)); };
                    System.Func<int, int, Vector3> N = (i, j) => { var a = P(Mathf.Min(i + 1, nx), j) - P(Mathf.Max(i - 1, 0), j); var b = P(i, Mathf.Min(j + 1, ny)) - P(i, Mathf.Max(j - 1, 0)); var c = Vector3.Cross(b, a); if (c.z * s < 0) c = -c; return c.sqrMagnitude < 1e-12f ? new Vector3(0, 0, s) : (c.normalized + new Vector3(0, 0, s * 0.15f)).normalized; };
                    System.Func<int, int, Vector2> U = (i, j) => { float v = P(i, j).y / h; return side == 0 ? Front(it.index, i / (float)nx, v) : Back(it.index, i / (float)nx, v); };
                    for (int i = 0; i < nx; i++)
                        for (int j = 0; j < ny; j++)
                        {
                            g.Tri(P(i, j), P(i + 1, j), P(i + 1, j + 1), N(i, j), N(i + 1, j), N(i + 1, j + 1), U(i, j), U(i + 1, j), U(i + 1, j + 1));
                            g.Tri(P(i, j), P(i + 1, j + 1), P(i, j + 1), N(i, j), N(i + 1, j + 1), N(i, j + 1), U(i, j), U(i + 1, j + 1), U(i, j + 1));
                        }
                }
                break;
            }
            case "cup":
                Lathe(g, V(R * 0.70f, 0, R * 0.73f, 0.004f, R * 0.95f, h * 0.93f, R, h * 0.93f, R, h * 0.96f, R * 0.96f, h * 0.975f, 0, h * 0.975f), (i, a) => i == 1 ? (Vector2?)null : i < 1 ? own : i < 5 ? Common(0) : own);
                break;
            case "bowl":
                Lathe(g, V(R * 0.66f, 0, R * 0.70f, 0.004f, R * 0.93f, h * 0.86f, R, h * 0.88f, R, h * 0.95f, R * 0.95f, h, 0, h), (i, a) => i == 1 ? (Vector2?)null : i < 1 ? own : i < 5 ? Common(0) : own);
                TopPicture(g, it, R * 0.93f, h + 0.0005f);
                break;
            case "tin":
                Lathe(g, V(R * 0.95f, 0, R, 0.003f, R, h - 0.003f, R * 0.96f, h, R * 0.93f, h - 0.002f, 0, h - 0.002f), (i, a) => i == 1 ? (Vector2?)null : Common(2));
                break;
            case "can":
                Lathe(g, V(R * 0.78f, 0, R * 0.97f, h * 0.035f, R, h * 0.06f, R, h * 0.90f, R * 0.84f, h * 0.965f, R * 0.84f, h * 0.99f, R * 0.76f, h * 0.985f, 0, h * 0.975f), (i, a) => i == 2 ? (Vector2?)null : i == 1 || i == 3 ? own : Common(2));
                break;
            case "pet":
            {
                int cap = it.id == "pt_col" ? 4 : it.id == "pt_wat" ? 5 : it.id == "pt_cid" || it.id == "pt_gre" ? 6 : 0;
                Lathe(g, V(R * 0.80f, 0, R * 0.96f, h * 0.02f, R, h * 0.06f, R * 0.95f, h * 0.18f, R, h * 0.30f, R, h * 0.34f, R, h * 0.64f, R, h * 0.67f, R * 0.90f, h * 0.76f, R * 0.60f, h * 0.85f, R * 0.40f, h * 0.90f, R * 0.40f, h * 0.915f, R * 0.46f, h * 0.915f, R * 0.46f, h * 0.99f, R * 0.40f, h, 0, h),
                    (i, a) => i == 5 ? (Vector2?)null : i >= 11 ? Common(cap) : own);
                break;
            }
            case "soju":
                Lathe(g, V(R * 0.90f, 0, R, h * 0.01f, R, h * 0.16f, R, h * 0.18f, R, h * 0.52f, R, h * 0.54f, R * 0.92f, h * 0.60f, R * 0.60f, h * 0.70f, R * 0.40f, h * 0.80f, R * 0.36f, h * 0.91f, R * 0.40f, h * 0.91f, R * 0.40f, h * 0.99f, 0, h),
                    (i, a) => i == 3 ? (Vector2?)null : i >= 9 ? Common(6) : Common(10));
                break;
            case "carton":
            {
                float b = h * 0.76f;
                BoxGeo(g, new Vector3(-R, 0, -d / 2), new Vector3(R, b, d / 2), (f, u, v) => f == 0 ? Front(it.index, u, v) : f == 1 ? Back(it.index, u, v) : f == 2 ? Front(it.index, u, v) : own);
                float rz = 0.004f, top = h * 0.93f;
                g.Quad(new Vector3(R, b, d / 2), new Vector3(-R, b, d / 2), new Vector3(-R, top, rz), new Vector3(R, top, rz), new Vector3(0, 0.5f, 1), own, own, own, own);
                g.Quad(new Vector3(R, b, -d / 2), new Vector3(-R, b, -d / 2), new Vector3(-R, top, -rz), new Vector3(R, top, -rz), new Vector3(0, 0.5f, -1), own, own, own, own);
                foreach (float s in new[] { -1f, 1f }) g.Tri(new Vector3(s * R, b, d / 2), new Vector3(s * R, b, -d / 2), new Vector3(s * R * 0.9f, top, 0), new Vector3(s, 0.3f, 0), new Vector3(s, 0.3f, 0), new Vector3(s, 0.3f, 0), Common(3), Common(3), Common(3));
                BoxGeo(g, new Vector3(-R, top, -rz), new Vector3(R, h, rz), (f, u, v) => Common(0));
                break;
            }
            case "tri":
                foreach (float s in new[] { 1f, -1f })
                {
                    Vector3 a = new Vector3(-R, 0, s * d / 2), b2 = new Vector3(R, 0, s * d / 2), c = new Vector3(0, h, s * d / 2), n = new Vector3(0, 0, s);
                    g.Tri(a, b2, c, n, n, n, s > 0 ? Front(it.index, 1, 0.08f) : Back(it.index, 0, 0.08f), s > 0 ? Front(it.index, 0, 0.08f) : Back(it.index, 1, 0.08f), s > 0 ? Front(it.index, 0.5f, 1) : Back(it.index, 0.5f, 1));
                }
                foreach (float s in new[] { 1f, -1f })
                {
                    var n = new Vector3(s * h, R, 0);
                    g.Quad(new Vector3(s * R, 0, d / 2), new Vector3(s * R, 0, -d / 2), new Vector3(0, h, -d / 2), new Vector3(0, h, d / 2), n, Common(1), Common(1), Common(1), Common(1));
                }
                break;
            case "tray":
                BoxGeo(g, new Vector3(-R, 0, -d / 2), new Vector3(R, h, d / 2), (f, u, v) => f == 3 ? Front(it.index, u, 1f - v) : Common(1));
                break;
            default:
                BoxGeo(g, new Vector3(-R, 0, -d / 2), new Vector3(R, h, d / 2), (f, u, v) => f == 0 ? Front(it.index, u, v) : f == 1 ? Back(it.index, u, v) : own);
                break;
        }
        return g;
    }

    // 사발면 뚜껑 그림
    static void TopPicture(Geo g, Item it, float r, float y)
    {
        for (int k = 0; k < 16; k++)
        {
            Vector3 a = Dir2(k / 16f), b = Dir2((k + 1) / 16f);
            System.Func<Vector3, Vector2> U = p => Front(it.index, 0.5f - p.x * 0.49f, 0.5f - p.z * 0.49f);
            g.Tri(new Vector3(0, y, 0), a * r + Vector3.up * y, b * r + Vector3.up * y, Vector3.up, Vector3.up, Vector3.up, U(Vector3.zero), U(a), U(b));
        }
    }

    // ------------------------------------------------------------ 진열

    // 선반 한 단을 상품으로 채운다. from~to 는 선반을 따라가는 거리, toWorld 는 (선반 방향, 높이, 앞쪽 깊이) → 월드.
    // 같은 상품을 3~5줄 나란히, 깊이로 여러 겹, 납작한 것은 쌓는다. 약 1m 마다 메시 하나.
    static void Fill(Transform parent, string name, float length, float depth, float clear, Matrix4x4 place, List<Item> kinds, int start, float gapChance)
    {
        Geo g = new Geo();
        float at = 0.012f, segStart = 0f;
        int k = start;
        while (at < length - 0.03f)
        {
            Item it = null;
            for (int tries = 0; tries < kinds.Count && it == null; tries++, k++) if (kinds[k % kinds.Count].h < clear - 0.005f && kinds[k % kinds.Count].d < depth + 0.01f && at + kinds[k % kinds.Count].w < length - 0.005f) it = kinds[k % kinds.Count];
            if (it == null) break;   // 남은 폭에 들어가는 상품이 없다
            var geo = Shape(it);
            float pitch = it.w + (it.shape == "bag" ? -0.004f : 0.006f);
            int faces = it.w > 0.16f ? rng.Next(2, 4) : it.w > 0.11f ? rng.Next(3, 5) : rng.Next(4, 7);
            int deep = Mathf.Clamp(Mathf.FloorToInt(depth / (it.d + 0.004f)), 1, it.shape == "bag" ? 3 : 2);
            bool stackable = it.shape == "bowl" || it.shape == "tin" || it.shape == "tray" || it.shape == "cup" || (it.shape == "box" && it.h < 0.15f);
            int high = stackable ? Mathf.Clamp(Mathf.FloorToInt((clear - 0.02f) / it.h), 1, 4) : 1;
            for (int f = 0; f < faces && at + it.w < length - 0.005f; f++, at += pitch)
            {
                double roll = rng.NextDouble();
                int first = roll < gapChance ? rng.Next(1, deep + 1) : 0;   // 앞줄이 팔려 빈 칸
                int top = high > 1 && rng.NextDouble() < 0.35 ? rng.Next(1, high) : high;
                for (int q = first; q < deep; q++)
                    for (int s = 0; s < (q == first ? top : high); s++)
                    {
                        float jit = (float)(rng.NextDouble() - 0.5);
                        var m = Matrix4x4.TRS(new Vector3(at + it.w / 2f + jit * 0.003f, s * it.h, -(it.d / 2f + 0.006f) - q * (it.d + 0.004f) + jit * 0.006f),
                            Quaternion.Euler(it.shape == "bag" ? -5f - 3f * Mathf.Abs(jit) : 0, jit * (it.shape == "pet" || it.shape == "can" || it.shape == "cup" ? 34f : 9f), it.shape == "bag" ? jit * 4f : 0), Vector3.one);
                        if (q > first && s < high - 1 && q < deep - 1) continue;   // 앞줄과 윗단에 가려 안 보이는 것은 뺀다
                        g.Add(geo, place * m);
                    }
            }
            if (at - segStart > 0.95f) { Emit(parent, name, g); g = new Geo(); segStart = at; }
        }
        Emit(parent, name, g);
    }

    static void Emit(Transform parent, string name, Geo g)
    {
        if (g.v.Count == 0) return;
        // 메시의 원점을 가운데로 (라이트 프로브 자리)
        var b = new Bounds(g.v[0], Vector3.zero);
        foreach (var p in g.v) b.Encapsulate(p);
        for (int i = 0; i < g.v.Count; i++) g.v[i] -= b.center;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = b.center;
        go.AddComponent<MeshFilter>().sharedMesh = g.ToMesh(name);
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = goods;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }

    // 선반 앞면의 좌표계: 앞(바라보는 쪽)이 face(±1) x 방향. 길이는 앞에서 볼 때 왼쪽→오른쪽.
    static Matrix4x4 ShelfSpace(Vector3 frontStart, float face)
    {
        // 지역 x → 선반 방향, z → 바깥(앞). face=+1 이면 앞이 +x, 선반 방향은 -z
        return Matrix4x4.TRS(frontStart, Quaternion.LookRotation(new Vector3(face, 0, 0), Vector3.up), Vector3.one);
    }

    // 간판·가격 띠. 아틀라스(signs) 의 세로 칸(px)을 잘라 쓴다.
    static void Sign(Transform parent, string name, Vector3 center, Vector3 right, Vector3 up, float w, float h, float px0, float px1, float u0, float u1)
    {
        var g = new Geo();
        Vector3 nrm = Vector3.Cross(up, right).normalized;      // 앞에서 볼 때 오른쪽이 right
        Vector3 a = center - right * w / 2 - up * h / 2, b = center + right * w / 2 - up * h / 2, c = center + right * w / 2 + up * h / 2, d = center - right * w / 2 + up * h / 2;
        float v1 = 1f - px0 / 2048f, v0 = 1f - px1 / 2048f;
        g.Quad(a, b, c, d, nrm, new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var bb = (a + c) / 2;
        for (int i = 0; i < g.v.Count; i++) g.v[i] -= bb;
        go.transform.position = bb;
        go.AddComponent<MeshFilter>().sharedMesh = g.ToMesh(name);
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = signs;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }

    static void Rail(Transform parent, string name, Vector3 center, Vector3 right, float len, int row)
    {
        // 가격표 8장이 0.9m
        for (float at = 0; at < len - 0.01f; at += 0.9f)
        {
            float w = Mathf.Min(0.9f, len - at);
            Sign(parent, name, center + right * (at + w / 2 - len / 2), right, Vector3.up, w, 0.036f, 1280 + (row % 4) * 64, 1280 + (row % 4) * 64 + 64, 0, w / 0.9f);
        }
    }

    static List<Item> Sec(params string[] names) { var l = new List<Item>(); foreach (var n in names) l.AddRange(sections[n]); return l; }
    static List<Item> Ids(params string[] ids) { var l = new List<Item>(); foreach (var i in ids) l.Add(byId[i]); return l; }

    static Material M(string name, Texture2D tex, float smooth, Color? emission = null)
    {
        var m = SceneBuilder.Mat(name, Color.white, smooth, emission);
        if (tex != null) { m.mainTexture = tex; if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex); }
        EditorUtility.SetDirty(m);
        return m;
    }

    public static void Load()
    {
        container = null;
        shapes.Clear();
        rng = new System.Random(11);
        var data = JsonUtility.FromJson<Items>(File.ReadAllText(Dir + "/products.json"));
        sections = new Dictionary<string, List<Item>>();
        byId = new Dictionary<string, Item>();
        foreach (var it in data.items)
        {
            List<Item> l;
            if (!sections.TryGetValue(it.section, out l)) sections[it.section] = l = new List<Item>();
            l.Add(it);
            byId[it.id] = it;
        }
        goods = M("Goods", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/products_atlas.jpg"), 0.42f);
        signs = M("Goods_Signs", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/signs.png"), 0.25f);
        steel = SceneBuilder.Mat("Fixture_Steel", new Color(0.62f, 0.64f, 0.66f), 0.62f);
        white = SceneBuilder.Mat("Fixture_White", new Color(0.92f, 0.93f, 0.93f), 0.5f);   // 12-13 개편: 새로 들인 흰 곤돌라
        dark = SceneBuilder.Mat("Fixture_Dark", new Color(0.13f, 0.14f, 0.16f), 0.45f);
        black = SceneBuilder.Mat("Fixture_Black", new Color(0.045f, 0.048f, 0.055f), 0.6f);
        glow = SceneBuilder.Mat("Fridge_Led", new Color(0.9f, 0.96f, 1f), 0.3f, new Color(1.5f, 1.75f, 1.95f));
    }

    // 발자국 재질 (Resources/Footprints/{신발}.mat). 투명 재질이라 편집기에서 만들어 두어야 빌드에 셰이더가 들어간다.
    public static void Footprints()
    {
        foreach (var kind in new[] { "shoe", "sneaker", "boot", "heel", "slipper", "bare" })
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Footprints/" + kind + ".png");
            if (tex == null) { Debug.LogWarning("발자국 무늬 없음: " + kind); continue; }
            SaveFoot(kind, tex, new Color(0.035f, 0.04f, 0.046f, 0.62f), 0.6f);   // 새까만 스티커가 아니라 바닥이 비치는 물자국 (PLAN_REVIEW O5)
            if (kind == "bare") SaveFoot("bare_pale", tex, new Color(0.78f, 0.75f, 0.70f, 0.95f), 0.15f);   // 어두운 도로 위의 맨발 자국
        }
    }

    static void SaveFoot(string name, Texture2D tex, Color color, float smooth)
    {
        string path = "Assets/Resources/Footprints/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool fresh = m == null;
        if (fresh) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.color = color;
        m.mainTexture = tex;
        m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_BlendModePreserveSpecular", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Smoothness", smooth);
        // 천장 반사가 얹히면 계산대에서 옅어진다 (판별 단서라 또렷해야 한다)
        m.SetFloat("_EnvironmentReflections", 0f);
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        // URP 는 재질을 다시 검사할 때 순서를 투명(3000) + _QueueOffset 으로 되돌린다: 오프셋에도 -20 을 적어 둬야 2980 이 남는다
        m.SetFloat("_QueueOffset", -20f);
        m.renderQueue = (int)RenderQueue.Transparent - 20;
        if (fresh) AssetDatabase.CreateAsset(m, path);
        EditorUtility.SetDirty(m);
    }

    // ------------------------------------------------------------ 진열대 (벽 진열대 1, 양면 곤돌라 4)

    public static void Shelves(Transform store)
    {
        for (int i = 0; i < StoreLayout.ShelfNames.Length; i++)
        {
            var c = StoreLayout.ShelfCenters[i];
            float len = StoreLayout.ShelfLengths[i], hgt = StoreLayout.ShelfHeights[i], dep = StoreLayout.ShelfDepths[i];
            bool two = StoreLayout.ShelfDoubleSided[i];
            var shelf = new GameObject(StoreLayout.ShelfNames[i]).transform;
            shelf.SetParent(store);
            var faces = two ? new[] { 1, -1 } : new[] { c.x < 0 ? 1 : -1 };
            float backX = two ? c.x : c.x - faces[0] * (dep / 2 - 0.015f);
            // 12-16 끝판·옆판의 바깥 면과 한 평면에서 겹치면 카메라가 움직일 때 두 면이 번갈아 비쳐 번쩍인다(z-fighting): 3mm 안으로 줄인다.
            SceneBuilder.Box(shelf, "Shelf_BackPanel", new Vector3(backX, hgt / 2, c.z), new Vector3(0.03f, hgt, len - 0.006f), white);
            SceneBuilder.Box(shelf, "Shelf_Kick", new Vector3(c.x, 0.05f, c.z), new Vector3(dep, 0.10f, len - 0.006f), dark);
            foreach (float e in new[] { -1f, 1f }) SceneBuilder.Box(shelf, "Shelf_End", new Vector3(c.x, hgt / 2, c.z + e * (len / 2 - 0.012f)), new Vector3(dep - 0.01f, hgt, 0.024f), white);
            // 900mm 마다 기둥
            for (float z = c.z - len / 2 + 0.9f; z < c.z + len / 2 - 0.3f; z += 0.9f) SceneBuilder.Box(shelf, "Shelf_Post", new Vector3(backX, hgt / 2, z), new Vector3(0.05f, hgt, 0.02f), steel);
            int levels = hgt > 1.5f ? 5 : 4;
            float y0 = 0.115f, gap = (hgt - 0.05f - y0) / levels;
            foreach (int f in faces)
            {
                float side = two ? dep / 2 - 0.02f : dep - 0.04f;
                float frontX = two ? c.x + f * dep / 2 : c.x + f * dep / 2;
                string pname = f > 0 ? "Product_P" : "Product_N";
                string[][] plan = Plan(i, f);
                var right = new Vector3(0, 0, f > 0 ? -1 : 1) * -1f;   // 앞에서 볼 때 오른쪽
                right = Vector3.Cross(Vector3.up, new Vector3(-f, 0, 0));
                for (int lv = 0; lv < levels; lv++)
                {
                    float y = y0 + lv * gap, d = side - (lv >= levels - 2 ? 0.03f : 0f);     // 위 칸은 조금 얕다
                    float px = frontX - f * (side - d);
                    if (lv > 0) SceneBuilder.Box(shelf, "Shelf_Plate", new Vector3(px - f * d / 2, y - 0.012f, c.z), new Vector3(d, 0.02f, len - 0.05f), white);
                    Rail(shelf, "Shelf_Price", new Vector3(px + f * 0.004f, y - 0.018f, c.z), right, len - 0.05f, lv + i);
                    var start = new Vector3(px, y, c.z) - right * (len / 2 - 0.03f);
                    var space = Matrix4x4.TRS(start, Quaternion.LookRotation(new Vector3(f, 0, 0)), Vector3.one);
                    // LookRotation 의 지역 +x 가 앞에서 볼 때 왼쪽이면 방향을 뒤집는다
                    if (Vector3.Dot(space.MultiplyVector(Vector3.right), right) < 0) space = Matrix4x4.TRS(start + right * (len - 0.06f), Quaternion.LookRotation(new Vector3(f, 0, 0)), Vector3.one);
                    Fill(shelf, pname, len - 0.06f, d, lv == levels - 1 ? 0.34f : gap - 0.03f, space, Pick(plan[Mathf.Min(lv, plan.Length - 1)]), lv * 2 + (f > 0 ? 0 : 1), 0.07f);
                }
                // 구역 간판: 진열대 위에 앞쪽으로 세운 띠
                int sign = SignOf(i, f);
                SceneBuilder.Box(shelf, "Shelf_Header", new Vector3(backX + f * 0.02f, hgt + 0.055f, c.z), new Vector3(0.012f, 0.13f, Mathf.Min(len - 0.1f, 2.4f)), white).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                Sign(shelf, "Shelf_Sign", new Vector3(backX + f * 0.028f, hgt + 0.055f, c.z), right, Vector3.up, Mathf.Min(len - 0.12f, 1.6f), 0.125f, sign * 80, sign * 80 + 80, 0, 1);
            }
        }
    }

    // 구역 간판 칸 (signs.png 0 라면, 1 컵라면·즉석식품, 2 과자, 3 초콜릿·사탕, 4 간편식·생활용품)
    static int SignOf(int shelf, int f)
    {
        switch (shelf)
        {
            case 0: return 0;
            case 1: return f > 0 ? 2 : 1;
            case 2: return f > 0 ? 4 : 3;
            case 3: return f > 0 ? 2 : 0;
            default: return f > 0 ? 4 : 3;
        }
    }

    // 진열대 면마다 단별(아래→위) 구역. 왼쪽부터 통로를 따라:
    //   벽 = 라면 | C3 = 라면 ‖ 과자 | C1 = 컵라면 ‖ 과자 | 가운데 통로 | C2 = 초콜릿·사탕 ‖ 간편식 | C4 = 사탕·과자 ‖ 안주·간편식 | 냉장고(맥주 옆에 안주)
    static string[][] Plan(int shelf, int f)
    {
        switch (shelf)
        {
            case 0: return new[] { new[] { "ramen" }, new[] { "ramen" }, new[] { "ramen" }, new[] { "ramen" }, new[] { "cup" } };
            case 1: return f > 0 ? new[] { new[] { "snack" }, new[] { "snack" }, new[] { "snack" }, new[] { "snack" } } : new[] { new[] { "bowl" }, new[] { "bowl" }, new[] { "cup" }, new[] { "cup" } };
            case 2: return f > 0 ? new[] { new[] { "tissue" }, new[] { "can" }, new[] { "rice" }, new[] { "anju" } } : new[] { new[] { "sweetbox" }, new[] { "sweetbox" }, new[] { "choco" }, new[] { "candy" } };
            case 3: return f > 0 ? new[] { new[] { "snack" }, new[] { "snack" }, new[] { "sweetbox" }, new[] { "snack" } } : new[] { new[] { "ramen" }, new[] { "ramen" }, new[] { "ramen" }, new[] { "cup" } };
            default: return f > 0 ? new[] { new[] { "rice" }, new[] { "anju" }, new[] { "anju" }, new[] { "can" } } : new[] { new[] { "candy" }, new[] { "choco" }, new[] { "snack" }, new[] { "sweetbox" } };
        }
    }

    static List<Item> Pick(string[] names)
    {
        var l = new List<Item>();
        foreach (var n in names)
            switch (n)
            {
                case "bowl": l.AddRange(Ids("bowl_jja", "bowl_chz", "bowl_stir")); break;
                case "cup": l.AddRange(Ids("cup_fire", "cup_sea", "cup_kim", "cup_udon")); break;
                case "tissue": l.AddRange(Ids("bx_tis", "cn_ham", "bx_cur")); break;
                case "can": l.AddRange(Ids("cn_tuna", "cn_ham", "bw_rice")); break;
                case "rice": l.AddRange(Ids("bw_rice", "bx_cur", "cn_tuna")); break;
                case "anju": l.AddRange(Ids("bg_squ", "bg_sau", "bx_cur")); break;
                case "sweetbox": l.AddRange(Ids("bx_pie", "bx_coo", "bx_waf")); break;
                case "choco": l.AddRange(Ids("bx_sti", "bx_cho", "bx_coo")); break;
                case "candy": l.AddRange(Ids("bg_can", "bg_jel", "bx_cho")); break;
                default: l.AddRange(sections[n]); break;
            }
        return l;
    }

    // ------------------------------------------------------------ 냉장고 (유리문 6짝)

    public static void Fridge(Transform store, Material glassMat)
    {
        var fc = StoreLayout.FridgeCenter;
        float fl = StoreLayout.FridgeLength, ff = StoreLayout.FridgeFrontX, z0 = fc.z - fl / 2f, z1 = fc.z + fl / 2f, wallX = StoreLayout.HalfWidth;
        var fridge = new GameObject("Fridge").transform;
        fridge.SetParent(store);
        // 뒤판이 없다: 뒤는 워크인 냉장고 (StoreWalkIn). 안에서 상품을 채우고, 상품 사이로 매장이 보인다.
        // 받침·윗판·간판 상자는 양 끝판(Fridge_End) 바깥 면보다 3mm 짧게 (같은 평면이면 z-fighting, 12-16)
        SceneBuilder.Box(fridge, "Fridge_Bottom", new Vector3((ff + wallX) / 2 + 0.01f, 0.08f, fc.z), new Vector3(wallX - ff, 0.16f, fl - 0.006f), dark);
        SceneBuilder.Box(fridge, "Fridge_Top", new Vector3((ff + wallX) / 2, 2.03f, fc.z), new Vector3(wallX - ff, 0.06f, fl - 0.006f), dark);
        foreach (float z in new[] { z0 + 0.02f, z1 - 0.02f }) SceneBuilder.Box(fridge, "Fridge_End", new Vector3((ff + wallX) / 2, 1.05f, z), new Vector3(wallX - ff, 2.1f, 0.04f), dark);
        // 환기구
        for (int k = 0; k < 4; k++) SceneBuilder.Box(fridge, "Fridge_Vent", new Vector3(ff - 0.004f, 0.045f + k * 0.028f, fc.z), new Vector3(0.012f, 0.012f, fl - 0.3f), black);
        // 위 간판 상자 (불이 들어온다). 12-13 개편: 브랜드 남보라 상자에 같은 색 구역 간판 (Tools/store/brand_signs.py)
        SceneBuilder.Box(fridge, "Fridge_Canopy", new Vector3(ff + 0.10f, 2.20f, fc.z), new Vector3(0.24f, 0.28f, fl - 0.006f), SceneBuilder.Mat("Fridge_Canopy", new Color(0.16f, 0.14f, 0.42f), 0.45f));
        int[] doorSign = { 9, 10, 8, 7, 6, 5 };                       // 계산대 쪽부터: 맥주, 소주·막걸리, 우유, 커피, 탄산·주스, 생수
        string[][] stock =
        {
            new[] { "cn_be1", "cn_be2" }, new[] { "bt_soj", "bt_mak", "cn_be1" }, new[] { "ct_mil", "ct_ban", "ct_str" },
            new[] { "cn_cof", "cn_lat", "ct_ban" }, new[] { "pt_col", "pt_cid", "cn_ora", "cn_gra" }, new[] { "pt_wat", "pt_bar", "pt_gre", "pt_pea" },
        };
        var right = Vector3.Cross(Vector3.up, Vector3.right);          // 앞(-x)에서 볼 때 오른쪽
        for (int k = 0; k < 6; k++)
        {
            float a = z0 + 0.1f + 1.1f * k, b = a + 1.1f, mid = (a + b) / 2;
            Sign(fridge, "Fridge_Sign", new Vector3(ff - 0.024f, 2.20f, mid), right, Vector3.up, 1.04f, 0.20f, doorSign[k] * 80, doorSign[k] * 80 + 80, 0.1f, 0.9f);
            // 문틀, 손잡이, 안쪽 세로 LED
            // 문짝은 a 쪽 경첩으로 여닫는다 (StoreWorld.Shopping 이 Fridge_Door_{k} 를 돌린다). 이름이 Fridge_Front·Fridge_Handle 이면 굽지 않는다 (StoreLighting).
            var leaf = new GameObject("Fridge_Door_" + k).transform;
            leaf.SetParent(fridge, false);
            leaf.position = new Vector3(ff, 0, a);
            foreach (float z in new[] { a + 0.030f, b - 0.030f }) SceneBuilder.Box(leaf, "Fridge_FrontRail", new Vector3(0, 0, 0), new Vector3(0.045f, 1.84f, 0.044f), black).transform.position = new Vector3(ff, 1.08f, z);
            foreach (float y in new[] { 0.185f, 1.975f }) SceneBuilder.Box(leaf, "Fridge_FrontRail", new Vector3(0, 0, 0), new Vector3(0.044f, 0.05f, 1.05f), black).transform.position = new Vector3(ff, y, mid);
            SceneBuilder.Box(leaf, "Fridge_Handle", new Vector3(0, 0, 0), new Vector3(0.022f, 0.46f, 0.022f), steel).transform.position = new Vector3(ff - 0.05f, 1.1f, b - 0.07f);
            foreach (float y in new[] { 0.90f, 1.30f }) SceneBuilder.Box(leaf, "Fridge_Handle", new Vector3(0, 0, 0), new Vector3(0.05f, 0.022f, 0.02f), steel).transform.position = new Vector3(ff - 0.03f, y, b - 0.07f);
            // 문 사이 기둥 (문을 열어도 남는다)
            SceneBuilder.Box(fridge, "Fridge_Mullion", new Vector3(ff + 0.035f, 1.08f, a), new Vector3(0.03f, 1.80f, 0.05f), dark);
            SceneBuilder.Box(fridge, "Fridge_Led", new Vector3(ff + 0.045f, 1.08f, a + 0.018f), new Vector3(0.02f, 1.7f, 0.02f), glow).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var pane = SceneBuilder.Box(leaf, "Fridge_Front", Vector3.zero, new Vector3(0.008f, 1.74f, 1.01f), glassMat);
            pane.transform.position = new Vector3(ff, 1.08f, mid);
            pane.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var kinds = Ids(stock[k]);
            const int levels = 6;
            for (int lv = 0; lv < levels; lv++)
            {
                float gap = 0.292f, y = 0.215f + lv * gap;
                if (lv > 0) SceneBuilder.Box(fridge, "Fridge_Shelf", new Vector3((ff + 0.09f + wallX) / 2, y - 0.010f, mid), new Vector3(wallX - ff - 0.16f, 0.012f, 1.04f), steel);
                Rail(fridge, "Fridge_Price", new Vector3(ff + 0.075f, y - 0.014f, mid), right, 1.0f, lv + k);
                // 한 단에 한두 가지만: 단마다 다른 상품에서 시작한다
                var one = new List<Item> { kinds[lv % kinds.Count], kinds[(lv + 1) % kinds.Count] };
                var start = new Vector3(ff + 0.085f, y, mid);
                var q = Quaternion.LookRotation(Vector3.left);
                var space = Matrix4x4.TRS(start, q, Vector3.one);
                var dir = space.MultiplyVector(Vector3.right);
                space = Matrix4x4.TRS(start - dir * 0.5f, q, Vector3.one);
                Fill(fridge, "Fridge_Bottle", 1.0f, wallX - ff - 0.2f, gap - 0.03f, space, one, 0, 0.05f);
            }
        }
        for (int k = 0; k < 2; k++)
            SceneBuilder.NewLight(store, "FridgeLight", LightType.Point, new Vector3(ff - 0.75f, 2.62f, fc.z + (k == 0 ? -1.7f : 1.7f)), new Color(0.82f, 0.92f, 1f), 0.42f, 4.2f, LightShadows.None);
    }

    // ------------------------------------------------------------ 계산대 둘레

    // 담배 진열장: 계산대 뒤 벽. 갑을 칸칸이.
    public static void Cigarettes(Transform counter)
    {
        // 불이 켜진 진열장: 흰 뒤판, 어두운 옆 틀, 위에는 속에 불이 든 광고판, 칸마다 가격 띠 (12-09)
        var lit = M("Goods_SignsLit", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/signs.png"), 0.25f, new Color(0.5f, 0.5f, 0.5f));
        lit.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/signs.png"));
        SceneBuilder.Box(counter, "Cigarette_Rack", new Vector3(0, 1.5f, -1.93f), new Vector3(3f, 1.6f, 0.12f), white);
        foreach (float e in new[] { -1f, 1f })
            SceneBuilder.Box(counter, "Cigarette_Frame", new Vector3(e * 1.515f, 1.5f, -1.82f), new Vector3(0.03f, 1.6f, 0.30f), dark);
        SceneBuilder.Box(counter, "Cigarette_Frame", new Vector3(0, 0.69f, -1.82f), new Vector3(3.06f, 0.03f, 0.30f), dark);
        for (int r = 0; r < 6; r++)
        {
            float y = 0.80f + r * 0.235f;
            SceneBuilder.Box(counter, "Cigarette_Shelf", new Vector3(0, y - 0.012f, -1.80f), new Vector3(2.96f, 0.012f, 0.2f), steel);
            Rail(counter, "Cigarette_Price", new Vector3(0, y - 0.03f, -1.697f), Vector3.left, 2.96f, r);
            var g = new Geo();
            for (int k = 0; k < 42; k++)
            {
                if (rng.NextDouble() < 0.04) continue;
                int kind = (k / 3 + r * 5) % 16;
                float x = 1.42f - k * 0.0685f;
                float u0 = (kind * 64 + 2) / 1024f, u1 = (kind * 64 + 61) / 1024f, v0 = 1f - 1660 / 2048f, v1 = 1f - 1538 / 2048f;
                var lo = new Vector3(x - 0.028f, y, -1.80f);
                BoxGeo(g, lo, lo + new Vector3(0.056f, 0.088f, 0.095f), (f, u, v) => f == 0 ? new Vector2(Mathf.Lerp(u0, u1, u), Mathf.Lerp(v0, v1, v)) : new Vector2((u0 + u1) / 2, Mathf.Lerp(v0, v1, 0.5f)));
            }
            var go = new GameObject("Cigarette_Packs");
            go.transform.SetParent(counter, false);
            go.transform.position = new Vector3(0, y, -1.8f);
            for (int i = 0; i < g.v.Count; i++) g.v[i] -= go.transform.position;
            go.AddComponent<MeshFilter>().sharedMesh = g.ToMesh("Cigarette_Packs");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = signs;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }
        // 머리 광고판 (라이트 박스)과 그 밑의 LED 띠
        SceneBuilder.Box(counter, "Cigarette_Header", new Vector3(0, 2.36f, -1.80f), new Vector3(3.054f, 0.24f, 0.30f), dark);   // 양옆 기둥 바깥 면보다 3mm 안 (z-fighting, 12-16)
        Sign(counter, "Cigarette_Sign", new Vector3(0, 2.36f, -1.648f), Vector3.left, Vector3.up, 2.98f, 0.21f, 1664, 1740, 0, 1);
        counter.Find("Cigarette_Sign").GetComponent<Renderer>().sharedMaterial = lit;
        var led = SceneBuilder.Box(counter, "Cigarette_Led", new Vector3(0, 2.232f, -1.69f), new Vector3(2.9f, 0.012f, 0.03f), glow);
        led.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        foreach (float x in new[] { -0.8f, 0.8f })
            SceneBuilder.NewLight(counter, "CigaretteLight", LightType.Point, new Vector3(x, 1.75f, -1.25f), new Color(0.9f, 0.95f, 1f), 0.34f, 1.9f, LightShadows.None);
    }

    // 계산대 위 자잘한 것: 라이터 상자, 동전 모금함, 봉투 값 표지 (12-09). 손님 물건 자리와 그림자 단서(계산대 앞 바닥)는 건드리지 않는다.
    public static void CounterSmall(Transform counter)
    {
        float top = 0.96f;
        // 라이터 상자 (왼쪽 끝 앞)
        var box = new GameObject("Counter_Small_Lighters").transform;
        box.SetParent(counter, false);
        box.position = new Vector3(-1.44f, top, 0.40f); box.rotation = Quaternion.Euler(0, 188f, 0);   // 계산대 왼쪽 끝 손님 쪽: '낯선 물건' 이상현상 자리(x -1.15~-0.98, z 0.02~0.30 / -0.28~0.42)와 손님 소지품 자리를 피한다. 손님 쪽을 본다
        var card = SceneBuilder.Mat("Counter_Small_Card", new Color(0.93f, 0.82f, 0.2f), 0.2f);
        Local(box, "Counter_Small_Tray", new Vector3(0, 0.012f, 0), new Vector3(0.17f, 0.024f, 0.10f), card);
        Local(box, "Counter_Small_Back", new Vector3(0, 0.07f, -0.047f), new Vector3(0.17f, 0.14f, 0.006f), card);
        var cols = new[] { new Color(0.85f, 0.12f, 0.12f), new Color(0.1f, 0.35f, 0.8f), new Color(0.1f, 0.6f, 0.3f), new Color(0.95f, 0.55f, 0.1f), new Color(0.55f, 0.2f, 0.65f) };
        for (int i = 0; i < 12; i++)
        {
            if (i == 4 || i == 9) continue;   // 팔린 자리
            var m = SceneBuilder.Mat("Counter_Small_Lighter" + i % 5, cols[i % 5], 0.7f);
            float x = -0.066f + (i % 6) * 0.0265f, z = i < 6 ? 0.022f : -0.016f;
            Local(box, "Counter_Small_Lighter", new Vector3(x, 0.024f + 0.036f, z), new Vector3(0.021f, 0.072f, 0.011f), m).localRotation = Quaternion.Euler(-9f, (i * 37 % 9) - 4f, 0);
            Local(box, "Counter_Small_LighterCap", new Vector3(x, 0.024f + 0.078f, z - 0.012f), new Vector3(0.019f, 0.012f, 0.010f), steel).localRotation = Quaternion.Euler(-9f, 0, 0);
        }
        SignLocal(box, "Counter_Small_Label", new Vector3(0, 0.118f, -0.0435f), 0.16f, 0.03f, 1744, 1792, 0f, 0.25f);

        // 동전 모금함 (오른쪽 앞, 스캐너와 포스기 사이)
        var don = new GameObject("Counter_Small_Donation").transform;
        don.SetParent(counter, false);
        don.position = new Vector3(0.84f, top, 0.42f); don.rotation = Quaternion.Euler(0, -12f, 0);
        var acrylic = SceneBuilder.GlassMat("Counter_Small_Acrylic", new Color(0.85f, 0.92f, 0.96f, 0.22f));
        Local(don, "Counter_Small_Base", new Vector3(0, 0.008f, 0), new Vector3(0.115f, 0.016f, 0.095f), SceneBuilder.Mat("Counter_Small_Red", new Color(0.72f, 0.1f, 0.12f), 0.4f));
        Local(don, "Counter_Small_Box", new Vector3(0, 0.075f, 0), new Vector3(0.105f, 0.118f, 0.085f), acrylic).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        Local(don, "Counter_Small_Lid", new Vector3(0, 0.138f, 0), new Vector3(0.115f, 0.008f, 0.095f), SceneBuilder.Mat("Counter_Small_Red", new Color(0.72f, 0.1f, 0.12f), 0.4f));
        Local(don, "Counter_Small_Slot", new Vector3(0, 0.1425f, 0), new Vector3(0.04f, 0.002f, 0.006f), black);
        var coin = SceneBuilder.Mat("Device_Coin", new Color(0.72f, 0.7f, 0.66f), 0.7f);
        for (int i = 0; i < 14; i++)
            Local(don, "Counter_Small_Coin", new Vector3(-0.036f + (i * 29 % 13) * 0.006f, 0.019f + (i / 5) * 0.004f, -0.026f + (i * 17 % 11) * 0.005f), new Vector3(0.022f, 0.0035f, 0.022f), coin).localRotation = Quaternion.Euler((i * 7 % 5) * 3f, i * 40f, 0);
        SignLocal(don, "Counter_Small_Label", new Vector3(0, 0.075f, 0.0432f), 0.10f, 0.019f, 1744, 1792, 0.25f, 0.5f);

        // 봉투 값 표지: 계산대 손님 쪽 앞면
        Sign(counter, "Counter_Small_BagSign", new Vector3(-0.55f, 0.74f, 0.5065f), Vector3.right, Vector3.up, 0.26f, 0.049f, 1744, 1792, 0.5f, 0.75f);
        Sign(counter, "Counter_Small_CardSign", new Vector3(-0.55f, 0.68f, 0.5065f), Vector3.right, Vector3.up, 0.26f, 0.049f, 1744, 1792, 0.75f, 1f);
        foreach (var n in new[] { "Counter_Small_BagSign", "Counter_Small_CardSign" }) counter.Find(n).rotation = Quaternion.Euler(0, 180f, 0);
    }

    static Transform Local(Transform parent, string name, Vector3 local, Vector3 size, Material m)
    {
        var go = SceneBuilder.Box(parent, name, Vector3.zero, size, m);
        go.transform.localPosition = local; go.transform.localRotation = Quaternion.identity;
        return go.transform;
    }

    // 부모 기준 자리에 세운 작은 표지 (앞이 부모의 +z)
    static void SignLocal(Transform parent, string name, Vector3 local, float w, float h, float px0, float px1, float u0, float u1)
    {
        Sign(parent, name, Vector3.zero, Vector3.left, Vector3.up, w, h, px0, px1, u0, u1);
        var t = parent.GetChild(parent.childCount - 1); t.localPosition = local; t.localRotation = Quaternion.identity;
    }

    // 포스기·스캐너·카드 단말기·매트 (StoreDevices)
    public static void Pos(Transform counter) { StoreDevices.Pos(counter, signs); }

    public static void SignOn(Transform parent, string name, Vector3 center, Vector3 right, Vector3 up, float w, float h, float px0, float px1, float u0, float u1) { Sign(parent, name, center, right, up, w, h, px0, px1, u0, u1); parent.Find(name).rotation = Quaternion.identity; }   // 꼭짓점이 이미 돌아간 자리에 있다

    // 곤돌라 끝의 행사 매대 (계산대를 마주 본다). 자주 찾는 것을 모아 둬서 손님이 멀리 돌지 않는다 (StoreWorld.Shopping 이 같은 배치를 쓴다).
    public static void EndCaps(Transform store)
    {
        for (int side = 0; side < StoreLayout.EndCaps.Length; side++)
        {
            var at = StoreLayout.EndCaps[side];
            var t = new GameObject("Shelf_EndCap_" + side).transform;
            t.SetParent(store);
            float w = StoreLayout.EndCapWidth, d = StoreLayout.EndCapDepth, front = at.z - d, h = 1.40f;
            // 뒤판·발판은 양옆 기둥(Shelf_End_Post) 바깥 면보다 3mm 안 (같은 평면이면 z-fighting, 12-16)
            SceneBuilder.Box(t, "Shelf_End_Back", new Vector3(at.x, h / 2, at.z - 0.012f), new Vector3(w - 0.006f, h, 0.022f), white);
            SceneBuilder.Box(t, "Shelf_End_Kick", new Vector3(at.x, 0.05f, at.z - d / 2), new Vector3(w - 0.006f, 0.10f, d - 0.02f), dark);
            foreach (float e in new[] { -1f, 1f })
            {
                SceneBuilder.Box(t, "Shelf_End_Post", new Vector3(at.x + e * (w / 2 - 0.012f), h / 2, at.z - 0.02f), new Vector3(0.024f, h + 0.02f, 0.034f), steel);
                SceneBuilder.Box(t, "Shelf_End_Arm", new Vector3(at.x + e * (w / 2 - 0.008f), 0.06f, at.z - d / 2), new Vector3(0.014f, 0.10f, d), steel);
            }
            for (int lv = 0; lv < StoreLayout.EndCapTiers.Length; lv++)
            {
                float y = StoreLayout.EndCapTiers[lv], dd = d - 0.03f - lv * 0.022f;
                if (lv > 0)
                {
                    var plate = SceneBuilder.Box(t, "Shelf_End_Plate", new Vector3(at.x, y - 0.012f, at.z - 0.02f - dd / 2), new Vector3(w - 0.05f, 0.018f, dd), white);
                    plate.transform.rotation = Quaternion.Euler(lv == 2 ? 0.7f : -0.5f, 0, (lv * 7 % 5 - 2) * 0.22f);   // 조금 처진 선반
                }
                Rail(t, "Shelf_End_Price", new Vector3(at.x, y - 0.016f, at.z - 0.024f - dd), Vector3.right, w - 0.06f, lv + side * 2);
                var space = Matrix4x4.TRS(new Vector3(at.x + (w - 0.06f) / 2, y, at.z - 0.02f - dd), Quaternion.LookRotation(Vector3.back), Vector3.one);
                float clear = lv + 1 < StoreLayout.EndCapTiers.Length ? StoreLayout.EndCapTiers[lv + 1] - y - 0.03f : 0.33f;
                Fill(t, "Shelf_End_Item", w - 0.06f, dd, clear, space, Ids(StoreLayout.EndCapStock[side][lv]), 0, 0.10f);
            }
            SceneBuilder.Box(t, "Shelf_End_Header", new Vector3(at.x, h + 0.065f, at.z - 0.03f), new Vector3(w - 0.02f, 0.14f, 0.012f), white).transform.rotation = Quaternion.Euler(0, 0, (side % 2 == 0 ? 0.6f : -0.8f) * (side < 2 ? 1f : -0.7f));
        }
    }

    // 계산대 앞 껌·사탕 진열대
    public static void CounterRack(Transform store)
    {
        var rack = new GameObject("Counter_Rack").transform;
        rack.SetParent(store);
        var cr = StoreLayout.CounterRack;
        SceneBuilder.Box(rack, "Counter_Rack_Base", new Vector3(cr.x, 0.45f, cr.z - 0.06f), new Vector3(0.9f, 0.9f, 0.06f), dark);
        SceneBuilder.Box(rack, "Counter_Rack_Foot", new Vector3(cr.x, 0.05f, cr.z + 0.04f), new Vector3(0.9f, 0.10f, 0.24f), dark);
        for (int tier = 0; tier < 4; tier++)
        {
            float y = 0.16f + tier * 0.21f, z = cr.z + 0.16f - tier * 0.02f;
            SceneBuilder.Box(rack, "Counter_Rack_Plate", new Vector3(cr.x, y - 0.01f, (z + cr.z - 0.03f) / 2), new Vector3(0.88f, 0.014f, z - cr.z + 0.03f), steel);
            Rail(rack, "Counter_Rack_Price", new Vector3(cr.x, y - 0.012f, z + 0.004f), Vector3.left, 0.86f, tier);
            var sp = Matrix4x4.TRS(new Vector3(cr.x - 0.43f, y, z), Quaternion.identity, Vector3.one);
            Fill(rack, "Counter_Rack_Item", 0.86f, z - cr.z + 0.02f, 0.2f, sp, tier == 0 ? Ids("bx_cho", "bx_sti") : tier == 1 ? Ids("bg_can", "bg_jel") : tier == 2 ? Ids("gm_min", "bx_cho") : Ids("gm_min"), tier, 0.05f);
        }
    }

    // 온수기·전자레인지 조리대 (컵라면), 쓰레기통
    public static void Hotwater(Transform store)
    {
        var hw = StoreLayout.HotwaterStation;
        var s = new GameObject("Hotwater").transform;
        s.SetParent(store);
        SceneBuilder.Box(s, "Hotwater_Cabinet", new Vector3(hw.x, 0.42f, hw.z), new Vector3(1.6f, 0.84f, 0.56f), dark);
        SceneBuilder.Box(s, "Hotwater_Top", new Vector3(hw.x, 0.87f, hw.z), new Vector3(1.66f, 0.06f, 0.62f), white);
        foreach (float x in new[] { -0.4f, 0.4f }) SceneBuilder.Box(s, "Hotwater_Door", new Vector3(hw.x + x, 0.42f, hw.z + 0.285f), new Vector3(0.74f, 0.72f, 0.016f), steel);
        for (int k = 0; k < 2; k++)
        {
            var at = new Vector3(hw.x - 0.5f + k * 0.56f, 1.04f, hw.z - 0.04f);
            SceneBuilder.Box(s, "Hotwater_Microwave", at, new Vector3(0.5f, 0.28f, 0.38f), black);
            Sign(s, "Hotwater_MicrowaveFace", at + new Vector3(0, 0, 0.192f), Vector3.left, Vector3.up, 0.48f, 0.26f, 1792, 2048, 0.25f, 0.499f);
            SceneBuilder.Box(s, "Hotwater_MicrowaveHandle", at + new Vector3(-0.07f, 0, 0.21f), new Vector3(0.015f, 0.2f, 0.02f), steel);
        }
        var d = new Vector3(hw.x + 0.58f, 1.17f, hw.z - 0.06f);
        SceneBuilder.Box(s, "Hotwater_Dispenser", d, new Vector3(0.3f, 0.54f, 0.32f), steel);
        StoreExtras.Pic(s, "Hotwater_DispenserFace", "Dispenser_Front", d + new Vector3(0, 0, 0.1612f), Quaternion.Euler(0, 180f, 0), 0.29f, 0.53f, 0f);   // 표시창·꼭지 홈 (PLAN_REVIEW O6)
        SceneBuilder.Box(s, "Hotwater_Tray", d + new Vector3(0, -0.24f, 0.2f), new Vector3(0.28f, 0.03f, 0.12f), black);
        foreach (float x in new[] { -0.07f, 0.07f }) SceneBuilder.Box(s, "Hotwater_Tap", d + new Vector3(x, -0.06f, 0.19f), new Vector3(0.03f, 0.05f, 0.07f), black);
        Sign(s, "Hotwater_Warn", d + new Vector3(0, 0.15f, 0.162f), Vector3.left, Vector3.up, 0.26f, 0.065f, 1920, 2048, 0.5f, 1f);
        SceneBuilder.Box(s, "Hotwater_SignBoard", new Vector3(hw.x, 1.86f, hw.z - 0.2f), new Vector3(1.5f, 0.2f, 0.03f), white);
        Sign(s, "Hotwater_Sign", new Vector3(hw.x, 1.86f, hw.z - 0.183f), Vector3.left, Vector3.up, 1.4f, 0.17f, 13 * 80, 14 * 80, 0, 1);
        StoreDevices.Bin(s, new Vector3(hw.x - 1.12f, 0, hw.z - 0.12f), 3f, steel, 6);
        StoreDevices.Bin(s, new Vector3(hw.x - 1.14f, 0, hw.z + 0.27f), -5f, dark, 15);
    }

    // 아이스크림 냉동고: 유리 미닫이 뚜껑 아래 상품
    public static void Freezer(Transform store, Material glassMat)
    {
        var f = StoreLayout.Freezer;
        var t = new GameObject("Freezer").transform;
        t.SetParent(store);
        SceneBuilder.Box(t, "Freezer_Body", new Vector3(f.x, 0.36f, f.z), new Vector3(1.2f, 0.72f, 0.8f), white);
        foreach (float z in new[] { -0.385f, 0.385f }) SceneBuilder.Box(t, "Freezer_Wall", new Vector3(f.x, 0.79f, f.z + z), new Vector3(1.2f, 0.14f, 0.03f), steel);
        foreach (float x in new[] { -0.585f, 0.585f }) SceneBuilder.Box(t, "Freezer_Wall", new Vector3(f.x + x, 0.79f, f.z), new Vector3(0.03f, 0.14f, 0.8f), steel);
        var lid = SceneBuilder.Box(t, "Freezer_Lid", new Vector3(f.x, 0.865f, f.z), new Vector3(1.14f, 0.01f, 0.74f), glassMat);
        lid.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        SceneBuilder.Box(t, "Freezer_LidBar", new Vector3(f.x, 0.872f, f.z), new Vector3(0.03f, 0.02f, 0.76f), steel);
        var g = new Geo();
        string[] kinds = { "ic_bar", "bg_jel", "ic_bar", "bg_can" };
        for (int i = 0; i < 11; i++)
            for (int j = 0; j < 4; j++)
                for (int k = 0; k < 2; k++)
                {
                    var it = byId[kinds[(i / 3 + j) % 4]];
                    g.Add(Shape(it), Matrix4x4.TRS(new Vector3(f.x - 0.5f + i * 0.1f, 0.735f + k * 0.03f, f.z - 0.165f + j * 0.160f), Quaternion.Euler(-90f + (float)rng.NextDouble() * 10f, (float)rng.NextDouble() * 34f - 17f, 0) , Vector3.one * 0.95f));
                }
        Emit(t, "Freezer_Item", g);
        Sign(t, "Freezer_Sign", new Vector3(f.x, 0.5f, f.z - 0.402f), Vector3.right, Vector3.up, 1.0f, 0.16f, 12 * 80, 13 * 80, 0, 1);
    }

    // 도시락·삼각김밥 오픈 쇼케이스 (왼쪽 벽, 창고 문과 라면 진열대 사이)
    public static void FreshCase(Transform store)
    {
        var t = new GameObject("FreshCase").transform;
        t.SetParent(store);
        float x = -5.68f, z = 1.95f, len = 0.94f;
        // 받침·뒤판·윗판은 옆판(Fresh_Side) 바깥 면보다 3mm 짧게 (같은 평면이면 z-fighting, 12-16)
        SceneBuilder.Box(t, "Fresh_Base", new Vector3(x, 0.2f, z), new Vector3(0.6f, 0.4f, len - 0.006f), dark);
        SceneBuilder.Box(t, "Fresh_Back", new Vector3(x - 0.27f, 0.95f, z), new Vector3(0.04f, 1.5f, len - 0.006f), white);
        foreach (float e in new[] { -1f, 1f }) SceneBuilder.Box(t, "Fresh_Side", new Vector3(x - 0.03f, 0.92f, z + e * (len / 2 - 0.015f)), new Vector3(0.5f, 1.44f, 0.03f), white);
        SceneBuilder.Box(t, "Fresh_Top", new Vector3(x - 0.06f, 1.66f, z), new Vector3(0.46f, 0.08f, len - 0.006f), dark);
        SceneBuilder.Box(t, "Fresh_Led", new Vector3(x + 0.12f, 1.61f, z), new Vector3(0.03f, 0.02f, len - 0.1f), glow).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        var right = Vector3.Cross(Vector3.up, Vector3.left);
        Sign(t, "Fresh_Sign", new Vector3(x + 0.175f, 1.75f, z), right, Vector3.up, len - 0.04f, 0.12f, 11 * 80, 12 * 80, 0.1f, 0.9f);
        string[][] stock = { new[] { "lb_bul", "gb_rol" }, new[] { "gb_rol", "lb_bul" }, new[] { "sw_ham", "br_red" }, new[] { "tr_kim", "tr_jeo" } };
        for (int lv = 0; lv < 4; lv++)
        {
            float d = 0.5f - lv * 0.06f, y = 0.43f + lv * 0.29f, front = x - 0.25f + d;
            if (lv > 0) SceneBuilder.Box(t, "Fresh_Plate", new Vector3(x - 0.25f + d / 2, y - 0.012f, z), new Vector3(d, 0.018f, len - 0.06f), steel);
            Rail(t, "Fresh_Price", new Vector3(front + 0.004f, y - 0.018f, z), right, len - 0.06f, lv);
            var q = Quaternion.LookRotation(Vector3.right);
            var start = new Vector3(front, y, z);
            var dir = Matrix4x4.Rotate(q).MultiplyVector(Vector3.right);
            Fill(t, "Fresh_Item", len - 0.08f, d - 0.02f, 0.26f, Matrix4x4.TRS(start - dir * (len - 0.08f) / 2, q, Vector3.one), Ids(stock[lv]), 0, 0.08f);
        }
        SceneBuilder.NewLight(t, "FreshLight", LightType.Point, new Vector3(x + 0.12f, 1.52f, z), new Color(0.95f, 0.98f, 1f), 0.09f, 1.6f, LightShadows.None);
    }

    // 계산대에 올릴 상품 (StoreWorld.ShowItems 가 이름으로 꺼낸다)
    public static void ExportCounterItems()
    {
        if (!AssetDatabase.IsValidFolder(ResDir)) AssetDatabase.CreateFolder("Assets/Resources", "Goods");
        foreach (var it in byId.Values)
        {
            var go = new GameObject(it.id);
            go.AddComponent<MeshFilter>().sharedMesh = Shape(it).v.Count > 0 ? Shape(it).ToMesh("Item_" + it.id) : null;
            go.AddComponent<MeshRenderer>().sharedMaterial = goods;
            PrefabUtility.SaveAsPrefabAsset(go, ResDir + "/" + it.id + ".prefab");
            Object.DestroyImmediate(go);
        }
    }
}
