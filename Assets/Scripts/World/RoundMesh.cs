using System.Collections.Generic;
using UnityEngine;

// 실행 중에 만드는 둥근 물건 (Editor/StoreShapes 는 편집기 전용이라 출근길 버스처럼 그때그때 만드는 물건은 이것을 쓴다).
//  - Box: 모서리가 둥근 상자. 면마다 따로 그림을 입힐 수 있고(submesh), 한쪽 면을 평평하게 두어 다른 조각과 이을 수 있다.
//  - Lathe: 축(y)을 따라 도는 회전체 (바퀴·등).
//  - Plate: 평면 위의 다각형 띠 (바퀴 아치 둘레처럼 곡선과 직선 사이).
// 정점 색은 NightWorn.shader 의 사용감용: r 모서리(닳음), g 바닥 가까운 곳(때), b 0 (정점 색이 있음).
public static class RoundMesh
{
    public class Builder
    {
        public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<Color> c = new List<Color>();
        public readonly List<List<int>> subs = new List<List<int>>();
        public float groundY = -10f, dirtHeight = 0.6f;

        public List<int> Sub(int i) { while (subs.Count <= i) subs.Add(new List<int>()); return subs[i]; }

        public int Add(Vector3 p, Vector3 nn, Vector2 u, float edge)
        {
            v.Add(p); n.Add(nn); uv.Add(u);
            float dirt = groundY > -9f ? Mathf.Clamp01(1f - (p.y - groundY) / dirtHeight) : 0f;
            c.Add(new Color(Mathf.Clamp01(edge), dirt, 0f, 1f));
            return v.Count - 1;
        }

        // 바깥을 보는 쪽으로 감기게 (법선과 비교)
        public void Tri(int sub, int a, int b, int d)
        {
            var f = Vector3.Cross(v[b] - v[a], v[d] - v[a]);
            var list = Sub(sub);
            if (Vector3.Dot(f, n[a] + n[b] + n[d]) >= 0f) { list.Add(a); list.Add(b); list.Add(d); }
            else { list.Add(a); list.Add(d); list.Add(b); }
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(c);
            m.subMeshCount = Mathf.Max(1, subs.Count);
            for (int i = 0; i < subs.Count; i++) m.SetTriangles(subs[i], i);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }
    }

    // 면 번호: 0 +x, 1 -x, 2 +y, 3 -y, 4 +z, 5 -z
    static readonly Vector3[] FaceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

    // 한 축의 표본 자리: 둥근 구간은 각도가 고르게, 평평한 구간은 step 마다
    static List<float> Samples(float lo, float hi, float rLo, float rHi, float r, int seg, float step)
    {
        var s = new List<float>();
        if (rLo > 0f) for (int k = seg; k >= 1; k--) s.Add(lo - r * Mathf.Tan(Mathf.PI / 4f * k / seg));
        int cuts = Mathf.Max(1, Mathf.CeilToInt((hi - lo) / Mathf.Max(0.05f, step)));
        for (int k = 0; k <= cuts; k++) s.Add(Mathf.Lerp(lo, hi, k / (float)cuts));
        if (rHi > 0f) for (int k = 1; k <= seg; k++) s.Add(hi + r * Mathf.Tan(Mathf.PI / 4f * k / seg));
        return s;
    }

    // 둥근 상자. center·size 는 이 메시 좌표. flat: 면마다 평평하게 둘지 (그 면의 모서리는 각지게 다른 조각과 붙는다).
    // faceSub(면) → submesh, faceUv(면, 점) → uv. step: 평평한 면을 나누는 간격 (정점 색의 때가 높이를 따라 바뀌게).
    public static void Box(Builder b, Vector3 center, Vector3 size, float r, int seg, bool[] flat,
                           System.Func<int, int> faceSub, System.Func<int, Vector3, Vector2> faceUv, float step = 0.35f)
    {
        var h = size * 0.5f;
        r = Mathf.Min(r, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.98f);
        var rLo = new Vector3(Fl(flat, 1) ? 0 : r, Fl(flat, 3) ? 0 : r, Fl(flat, 5) ? 0 : r);
        var rHi = new Vector3(Fl(flat, 0) ? 0 : r, Fl(flat, 2) ? 0 : r, Fl(flat, 4) ? 0 : r);
        var lo = -h + rLo;
        var hi = h - rHi;
        for (int f = 0; f < 6; f++)
        {
            var fn = FaceN[f];
            int a = f / 2, bAx = (a + 1) % 3, cAx = (a + 2) % 3;
            bool plus = f % 2 == 0;
            bool isFlat = Fl(flat, f);
            var sb = Samples(lo[bAx], hi[bAx], rLo[bAx], rHi[bAx], r, seg, step);
            var sc = Samples(lo[cAx], hi[cAx], rLo[cAx], rHi[cAx], r, seg, step);
            int nb = sb.Count, nc = sc.Count;
            var idx = new int[nb, nc];
            for (int i = 0; i < nb; i++)
                for (int j = 0; j < nc; j++)
                {
                    var p = Vector3.zero;
                    p[a] = plus ? h[a] : -h[a];
                    p[bAx] = sb[i];
                    p[cAx] = sc[j];
                    var q = new Vector3(Mathf.Clamp(p.x, lo.x, hi.x), Mathf.Clamp(p.y, lo.y, hi.y), Mathf.Clamp(p.z, lo.z, hi.z));
                    var d = p - q;
                    Vector3 pos, nn;
                    float edge = 0f;
                    if (d.sqrMagnitude < 1e-10f) { pos = p; nn = fn; }
                    else
                    {
                        nn = d.normalized;
                        pos = q + nn * r;
                        if (isFlat) { pos[a] = p[a]; nn = fn; }   // 평평한 면: 둘레만 둥근 윤곽을 따른다
                        else
                        {
                            float m = Mathf.Max(Mathf.Abs(nn.x), Mathf.Max(Mathf.Abs(nn.y), Mathf.Abs(nn.z)));
                            edge = (1f - m) / 0.293f;
                        }
                    }
                    idx[i, j] = b.Add(center + pos, nn, faceUv(f, center + pos), edge);
                }
            int sub = faceSub(f);
            for (int i = 0; i + 1 < nb; i++)
                for (int j = 0; j + 1 < nc; j++)
                {
                    b.Tri(sub, idx[i, j], idx[i + 1, j], idx[i + 1, j + 1]);
                    b.Tri(sub, idx[i, j], idx[i + 1, j + 1], idx[i, j + 1]);
                }
        }
    }

    static bool Fl(bool[] flat, int f) { return flat != null && f < flat.Length && flat[f]; }

    // 회전체: prof 는 (반지름, 높이) 쌍. 축은 y. 끝이 반지름 0 이 아니면 열린 채로 둔다.
    public static void Lathe(Builder b, int sub, Vector3 center, Quaternion rot, Vector2[] prof, int sides)
    {
        int rows = prof.Length;
        var idx = new int[rows, sides + 1];
        for (int i = 0; i < rows; i++)
        {
            // 옆선의 기울기로 법선
            var dPrev = i > 0 ? prof[i] - prof[i - 1] : prof[i + 1] - prof[i];
            var dNext = i + 1 < rows ? prof[i + 1] - prof[i] : dPrev;
            var t = (dPrev.normalized + dNext.normalized);
            if (t.sqrMagnitude < 1e-6f) t = dNext;
            var n2 = new Vector2(t.y, -t.x).normalized;   // (dr, dy) 의 바깥쪽
            for (int k = 0; k <= sides; k++)
            {
                float ang = k / (float)sides * Mathf.PI * 2f;
                float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                var p = new Vector3(prof[i].x * cs, prof[i].y, prof[i].x * sn);
                var nn = new Vector3(n2.x * cs, n2.y, n2.x * sn);
                idx[i, k] = b.Add(center + rot * p, (rot * nn).normalized, new Vector2(k / (float)sides, i / (float)(rows - 1)), 0f);
            }
        }
        for (int i = 0; i + 1 < rows; i++)
            for (int k = 0; k < sides; k++)
            {
                b.Tri(sub, idx[i, k], idx[i + 1, k], idx[i + 1, k + 1]);
                b.Tri(sub, idx[i, k], idx[i + 1, k + 1], idx[i, k + 1]);
            }
    }

    // 평면 띠: 두 줄의 점(inner[i], outer[i])을 잇는다. 법선은 nn 하나.
    public static void Strip(Builder b, int sub, IList<Vector3> inner, IList<Vector3> outer, Vector3 nn, System.Func<Vector3, Vector2> uvOf, float edge = 0f)
    {
        int prevA = -1, prevB = -1;
        for (int i = 0; i < inner.Count; i++)
        {
            int ia = b.Add(inner[i], nn, uvOf(inner[i]), edge);
            int ib = b.Add(outer[i], nn, uvOf(outer[i]), edge);
            if (i > 0) { b.Tri(sub, prevA, ia, ib); b.Tri(sub, prevA, ib, prevB); }
            prevA = ia; prevB = ib;
        }
    }

    // 사각 판 (네 점, 법선 nn)
    public static void Quad(Builder b, int sub, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 nn, Vector2 uv0, Vector2 uv1)
    {
        int a = b.Add(p0, nn, new Vector2(uv0.x, uv0.y), 0f);
        int c = b.Add(p1, nn, new Vector2(uv1.x, uv0.y), 0f);
        int d = b.Add(p2, nn, new Vector2(uv1.x, uv1.y), 0f);
        int e = b.Add(p3, nn, new Vector2(uv0.x, uv1.y), 0f);
        b.Tri(sub, a, c, d);
        b.Tri(sub, a, d, e);
    }
}
