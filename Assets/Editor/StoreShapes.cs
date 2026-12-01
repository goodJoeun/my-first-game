using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 모서리가 둥근 물건을 만드는 도형: 둥근 상자(Slab, Bevel), 길을 따라 잇는 관(Sweep), 회전체(Lathe), 글자판(Plate).
// 실물은 완벽하게 각지지 않다. 모서리에 빛이 걸리고 닳은 자국이 생기도록 상자도 모두 둥글린다 (StoreLighting 이 Bevel 로 바꾼다).
public static class StoreShapes
{
    // ------------------------------------------------------------ 메시

    public class Geo
    {
        public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<Color> color = new List<Color>();   // r: 모서리(닳는 곳) g: 바닥에 닿는 곳(때)
        public readonly List<int> t = new List<int>();

        public void Add(Geo g, Matrix4x4 m)
        {
            int k = v.Count;
            while (color.Count < v.Count) color.Add(Color.clear);
            for (int i = 0; i < g.v.Count; i++)
            {
                v.Add(m.MultiplyPoint3x4(g.v[i]));
                n.Add(m.MultiplyVector(g.n[i]).normalized);
                uv.Add(g.uv[i]);
                color.Add(i < g.color.Count ? g.color[i] : Color.clear);
            }
            foreach (int i in g.t) t.Add(k + i);
        }

        // 격자 면: 꼭짓점을 이어 부드러운 법선을 계산한다
        public void Grid(Vector3[,] p, bool loopV, Vector2? flat = null)
        {
            int a = p.GetLength(0), b = p.GetLength(1), k = v.Count;
            var nn = new Vector3[a, b];
            for (int i = 0; i + 1 < a; i++)
                for (int j = 0; j < (loopV ? b : b - 1); j++)
                {
                    int j2 = (j + 1) % b;
                    var f = Vector3.Cross(p[i + 1, j] - p[i, j], p[i, j2] - p[i, j]) + Vector3.Cross(p[i, j2] - p[i + 1, j2], p[i + 1, j] - p[i + 1, j2]);
                    f *= 1e6f;   // 1cm 안쪽의 작은 면은 normalized 가 0 이 된다
                    nn[i, j] += f; nn[i + 1, j] += f; nn[i, j2] += f; nn[i + 1, j2] += f;
                }
            for (int i = 0; i < a; i++)
                for (int j = 0; j < b; j++) { v.Add(p[i, j]); n.Add(nn[i, j].normalized); uv.Add(flat ?? Vector2.zero); }
            for (int i = 0; i + 1 < a; i++)
                for (int j = 0; j < (loopV ? b : b - 1); j++)
                {
                    int j2 = (j + 1) % b, q = k + i * b + j, r = k + (i + 1) * b + j, s = k + (i + 1) * b + j2, u = k + i * b + j2;
                    t.AddRange(new[] { q, r, s, q, s, u });
                }
        }

        public Mesh ToMesh(string name, string path, ref Object container)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            while (color.Count < v.Count) color.Add(Color.clear);
            m.SetColors(color);
            m.RecalculateBounds();
            if (container == null) { AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path); container = m; }
            else AssetDatabase.AddObjectToAsset(m, container);
            return m;
        }
    }

    // 둥근 사각형 단면 (x, z) 의 점들. 반시계·시계는 Grid 의 감는 쪽에 맞춘다.
    public static List<Vector2> Round(float hw, float hd, float r, int seg)
    {
        var l = new List<Vector2>();
        r = Mathf.Min(r, Mathf.Min(hw, hd) * 0.999f);
        for (int c = 0; c < 4; c++)
        {
            float cx = c == 0 || c == 3 ? hw - r : -hw + r, cz = c < 2 ? hd - r : -hd + r;
            for (int i = 0; i <= seg; i++)
            {
                float a = (c * 90f + i * 90f / seg) * Mathf.Deg2Rad;
                l.Add(new Vector2(cx + Mathf.Cos(a) * r, cz + Mathf.Sin(a) * r));
            }
        }
        return l;
    }

    // 윗면이 기울 수 있는 둥근 상자. top(x, z): 윗면 높이. bevel: 위 모서리 둥글림, round: 옆 모서리 둥글림.
    public static void Slab(Geo g, float hw, float hd, float round, float bevel, float y0, System.Func<float, float, float> top, int seg = 6, int bev = 4)
    {
        var rows = new List<Vector3[]>();
        System.Action<float, System.Func<float, float, float>> ring = (inset, y) =>
        {
            var o = Round(hw - inset, hd - inset, Mathf.Max(0.0004f, round - inset), seg);
            var r = new Vector3[o.Count];
            for (int i = 0; i < o.Count; i++) r[i] = new Vector3(o[i].x, y(o[i].x, o[i].y), o[i].y);
            rows.Add(r);
        };
        ring(0, (x, z) => y0);
        for (int i = 0; i <= bev; i++)
        {
            float a = i / (float)bev * Mathf.PI / 2f, inset = bevel * (1 - Mathf.Cos(a)), down = bevel * (1 - Mathf.Sin(a));
            ring(inset, (x, z) => top(x, z) - down);
        }
        // 윗면: 가운데로 모은다
        for (int k = 1; k <= 8; k++)
        {
            float f = 1f - k / 8f;
            var last = rows[bev + 1];
            var r = new Vector3[last.Length];
            for (int i = 0; i < r.Length; i++) { float x = last[i].x * f, z = last[i].z * f; r[i] = new Vector3(x, top(x, z), z); }
            rows.Add(r);
        }
        // 옆면과 윗면 (옆면은 법선을 따로 둬서 모서리가 또렷하게)
        Rows(g, rows, 0, 2);
        Rows(g, rows, 1, rows.Count);
    }

    public static void Rows(Geo g, List<Vector3[]> rows, int from, int to)
    {
        int b = rows[0].Length;
        var p = new Vector3[to - from, b];
        for (int i = from; i < to; i++) for (int j = 0; j < b; j++) p[i - from, j] = rows[i][j];
        g.Grid(p, true);
    }

    // 길을 따라 둥근 단면을 잇는다. radius(t): 반폭·반높이
    public static void Sweep(Geo g, IList<Vector3> path, System.Func<float, Vector2> radius, int sides, float square, Vector3 upHint)
    {
        int n = path.Count;
        var p = new Vector3[n + 2, sides];
        var up = upHint;
        for (int i = 0; i < n; i++)
        {
            var dir = (path[Mathf.Min(i + 1, n - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
            up = (up - dir * Vector3.Dot(up, dir)).normalized;
            var side = Vector3.Cross(up, dir);
            var r = radius(i / (float)(n - 1));
            for (int k = 0; k < sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides, c = Mathf.Cos(a), s = Mathf.Sin(a);
                // 초타원: square 1 = 원, 클수록 네모
                float e = 2f / (1f + square);
                float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e) * r.x, y = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e) * r.y;
                p[i + 1, k] = path[i] + side * x + up * y;
            }
        }
        for (int k = 0; k < sides; k++) { p[0, k] = path[0]; p[n + 1, k] = path[n - 1]; }
        g.Grid(p, true);
    }

    // 윗면 위의 글자판: 텍스처의 (u0,v0)~(u1,v1) (픽셀, 위가 0)
    public static Geo Plate(float w, float h, float px0, float py0, float px1, float py1)
    {
        var g = new Geo();
        foreach (var c in new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) })
        {
            g.v.Add(new Vector3(c.x * w / 2, 0, c.y * h / 2));
            g.n.Add(Vector3.up);
            g.uv.Add(new Vector2(Mathf.Lerp(px0, px1, (c.x + 1) / 2) / 512f, 1f - Mathf.Lerp(py1, py0, (c.y + 1) / 2) / 512f));
        }
        g.t.AddRange(new[] { 0, 1, 2, 0, 2, 3 });
        return g;
    }

    public static List<Vector3> Curve(Vector3[] k, int n)
    {
        var o = new List<Vector3>();
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n * (k.Length - 1);
            int a = Mathf.Min((int)t, k.Length - 2);
            float f = t - a;
            Vector3 p0 = k[Mathf.Max(a - 1, 0)], p1 = k[a], p2 = k[a + 1], p3 = k[Mathf.Min(a + 2, k.Length - 1)];
            o.Add(0.5f * (2f * p1 + (p2 - p0) * f + (2f * p0 - 5f * p1 + 4f * p2 - p3) * f * f + (3f * p1 - p0 - 3f * p2 + p3) * f * f * f));
        }
        return o;
    }

    // 회전체: 옆선(반지름, 높이)을 돌린다. smooth 면 옆선을 따라 법선을 잇는다.
    public static void Lathe(Geo g, IList<Vector2> prof, int sides = 24)
    {
        var p = new Vector3[prof.Count, sides];
        for (int i = 0; i < prof.Count; i++)
            for (int k = 0; k < sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                p[i, k] = new Vector3(Mathf.Cos(a) * prof[i].x, prof[i].y, Mathf.Sin(a) * prof[i].x);
            }
        g.Grid(p, true);
    }

    public static Vector2[] Prof(params float[] f) { var o = new Vector2[f.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = new Vector2(f[i * 2], f[i * 2 + 1]); return o; }

    // ------------------------------------------------------------ 모서리를 둥글린 상자

    // 가운데가 원점인 상자. r: 모서리 둥글림, wear: 모서리에서 안쪽으로 닳는 띠의 폭 (정점 색 r), 바닥 쪽 띠는 때 (정점 색 g).
    // uv 는 면마다 미터 단위 (StoreSurfaces 의 타일 크기), uv2 는 여섯 면을 겹치지 않게 펼친 라이트맵 자리.
    public static Mesh Bevel(Vector3 size, float r, int seg, float wear)
    {
        var h = size / 2f;
        float min = Mathf.Min(h.x, Mathf.Min(h.y, h.z));
        r = Mathf.Min(r, min * 0.98f);
        wear = Mathf.Max(wear, 0.010f);
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var uv2 = new List<Vector2>(); var col = new List<Color>(); var t = new List<int>();
        // 여섯 면: 바깥쪽, 가로, 세로
        Vector3[] N = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };
        Vector3[] U = { Vector3.right, Vector3.right, Vector3.forward, Vector3.forward, Vector3.right, Vector3.right };
        Vector3[] V = { Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.forward, Vector3.forward };
        // 라이트맵: 두 줄로 놓는다 (앞 뒤 | 옆 옆 / 위 아래)
        float pad = Mathf.Max(0.01f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * 0.03f);
        Vector2[] at = new Vector2[6];
        at[0] = new Vector2(pad, pad); at[1] = new Vector2(size.x + pad * 2, pad);
        at[2] = new Vector2(pad, size.y + pad * 2); at[3] = new Vector2(size.z + pad * 2, size.y + pad * 2);
        at[4] = new Vector2(pad, size.y * 2 + pad * 3); at[5] = new Vector2(size.x + pad * 2, size.y * 2 + pad * 3);
        float span = Mathf.Max(Mathf.Max(size.x, size.z) * 2 + pad * 3, size.y * 2 + size.z + pad * 4);
        for (int f = 0; f < 6; f++)
        {
            float hu = Mathf.Abs(Vector3.Dot(U[f], h)), hv = Mathf.Abs(Vector3.Dot(V[f], h)), hn = Mathf.Abs(Vector3.Dot(N[f], h));
            var lu = Lines(hu, r, seg, wear); var lv = Lines(hv, r, seg, wear);
            int b = v.Count, w = lu.Count;
            foreach (float y in lv)
                foreach (float x in lu)
                {
                    var p = N[f] * hn + U[f] * x + V[f] * y;
                    var inner = new Vector3(Mathf.Clamp(p.x, -(h.x - r), h.x - r), Mathf.Clamp(p.y, -(h.y - r), h.y - r), Mathf.Clamp(p.z, -(h.z - r), h.z - r));
                    var d = p - inner;
                    var nn = d.sqrMagnitude > 1e-14f ? d.normalized : N[f];
                    v.Add(inner + nn * r);
                    n.Add(nn);
                    float au = Mathf.Abs(x), av = Mathf.Abs(y);
                    float eu = Edge(au, hu, r, wear), ev = Edge(av, hv, r, wear);
                    // 바닥 쪽 때: 옆면의 아래 띠와 밑면
                    float low = f == 5 ? 1f : f == 4 ? 0f : Mathf.Clamp01((-y - (hv - Mathf.Max(r + wear, hv * 0.25f))) / Mathf.Max(r + wear, hv * 0.25f));
                    col.Add(new Color(Mathf.Clamp01(Mathf.Max(eu, ev) + eu * ev * 0.5f), low, 0f, 1f));
                    uv.Add(new Vector2(x, y));
                    uv2.Add((at[f] + new Vector2(x + hu, y + hv)) / span);
                }
            // 감는 방향: 바깥에서 볼 때 시계 방향 (Unity)
            bool flip = Vector3.Dot(Vector3.Cross(U[f], V[f]), N[f]) > 0f;
            for (int j = 0; j + 1 < lv.Count; j++)
                for (int i = 0; i + 1 < w; i++)
                {
                    int q = b + j * w + i;
                    if (flip) t.AddRange(new[] { q, q + 1, q + w + 1, q, q + w + 1, q + w });
                    else t.AddRange(new[] { q, q + w + 1, q + 1, q, q + w, q + w + 1 });
                }
        }
        var m = new Mesh();
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetUVs(1, uv2); m.SetColors(col); m.SetTriangles(t, 0);
        m.RecalculateBounds();
        m.RecalculateTangents();
        return m;
    }

    static float Edge(float a, float h, float r, float wear)
    {
        if (a >= h - r - 1e-5f) return Mathf.Lerp(0.8f, 1f, Mathf.InverseLerp(h - r, h, a));
        float w = Mathf.Min(wear, (h - r) * 0.6f);
        return w > 1e-5f ? Mathf.Clamp01(1f - (h - r - a) / w) * 0.8f : 0f;
    }

    static List<float> Lines(float h, float r, int seg, float wear)
    {
        var l = new List<float>();
        float inner = h - r;
        for (int i = 0; i < seg; i++) l.Add(-(inner + r * Mathf.Cos(i * Mathf.PI * 0.5f / seg) * 1f));
        if (inner > 1e-5f)
        {
            l.Add(-inner);
            float w = Mathf.Min(wear, inner * 0.6f);
            if (w > 0.0005f) l.Add(-(inner - w));
        }
        else l.Add(0f);
        int k = l.Count;
        for (int i = k - 1; i >= 0; i--) if (Mathf.Abs(l[i]) > 1e-6f) l.Add(-l[i]);
        l.Sort();
        // 같은 값 정리
        for (int i = l.Count - 1; i > 0; i--) if (l[i] - l[i - 1] < 1e-6f) l.RemoveAt(i);
        return l;
    }

    // ------------------------------------------------------------ 물건으로 만들기

    static Object container;
    const string MeshPath = "Assets/Art/Meshes/StoreDevices.asset";
    public static void Begin() { container = null; }

    public static GameObject Make(Transform parent, string name, Geo g, Material m, Vector3 pos, Quaternion rot)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.AddComponent<MeshFilter>().sharedMesh = g.ToMesh(name, MeshPath, ref container);
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
        return go;
    }

    // 둥근 상자 하나 (가운데가 원점)
    public static Geo Box(Vector3 size, float round, float bevel)
    {
        var g = new Geo();
        Slab(g, size.x / 2, size.z / 2, round, bevel, -size.y / 2, (x, z) => size.y / 2, 6, 4);
        var bottom = new Geo();
        Slab(bottom, size.x / 2, size.z / 2, round, bevel * 0.5f, -size.y / 2, (x, z) => -size.y / 2 + 0.0005f, 6, 1);
        return g;
    }
}
