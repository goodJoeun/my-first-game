using System.Collections.Generic;
using UnityEngine;

// 계산대 위 자리 찾기 (12-12): 물건을 놓을 때·찍어 옮길 때 실제 크기로 빈자리를 찾는다.
// 예전에는 14.5cm·11cm 간격의 정해진 칸이라, 넓은 물건(신문·고무장갑)이나 네 번째 물건이 옆 물건·카드 단말기와 겹쳤다.
// 계산대: 손님이 놓는 곳 x -0.39~0.16 (벨과 카드 단말기 사이), 찍은 것은 x 0.32~0.77 손님 쪽 (단말기와 모금함 사이).
public partial class StoreWorld
{
    readonly List<Goods> laid = new List<Goods>();   // 자리를 잡은 물건 (놓으러 가는 중인 것까지). Goods.place 가 그 자리
    List<Bounds> counterFixed;                       // 계산대에 늘 있는 것: 벨·단말기·모니터·전화기 …

    List<Bounds> CounterFixed()
    {
        if (counterFixed != null) return counterFixed;
        counterFixed = new List<Bounds>();
        if (storeRoot == null || itemsAnchor == null) return counterFixed;
        float top = itemsAnchor.position.y;
        foreach (var r in storeRoot.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer || r.transform.IsChildOf(itemsAnchor)) continue;
            var b = r.bounds;
            if (b.min.y < top - 0.03f || b.min.y > top + 0.55f || b.max.y < top + 0.02f) continue;      // 고무판·전선처럼 납작한 것은 바닥으로 친다
            if (b.center.x < -1.7f || b.center.x > 1.7f || b.center.z < -0.3f || b.center.z > 0.6f) continue;
            if (r.name == "Counter_Top" || r.name == "Counter_Body") continue;
            counterFixed.Add(b);
        }
        return counterFixed;
    }

    // 계산대에 놓였을 때 차지하는 넓이 (x, z). 납작한 것은 눕힌 크기
    static Vector2 FootOf(Goods g, float yaw)
    {
        var u = g.Standing;
        var s = !LiesDown(g.id) ? u : g.id == "umbrella" ? new Vector3(u.y, u.x, u.z) : new Vector3(u.x, u.z, u.y);
        if (g.id == "banana") s.z = 0.10f;   // 잡는 굵기(size)는 한 개, 놓이면 부챗살로 벌어진다
        if (Mathf.Abs(s.x - s.z) < 0.004f) return new Vector2(s.x, s.z);   // 병·캔
        float a = yaw * Mathf.Deg2Rad, c = Mathf.Abs(Mathf.Cos(a)), n = Mathf.Abs(Mathf.Sin(a));
        return new Vector2(s.x * c + s.z * n, s.x * n + s.z * c);
    }

    bool SpotFree(Rect at, float height, Goods self)
    {
        const float gap = 0.004f;
        var b = new Rect(at.x - gap, at.y - gap, at.width + gap * 2f, at.height + gap * 2f);
        foreach (var g in laid) if (g != self && g.t != null && g.place.width > 0f && g.place.Overlaps(b)) return false;
        float top = itemsAnchor.position.y;
        foreach (var o in CounterFixed()) if (o.min.y < top + height && b.Overlaps(Flatten(o))) return false;
        foreach (var kv in props)
            if (kv.Value.down && kv.Value.t != null)
                foreach (var r in kv.Value.t.GetComponentsInChildren<Renderer>()) if (b.Overlaps(Flatten(r.bounds))) return false;
        return true;
    }

    static Rect Flatten(Bounds b) { return Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z); }

    // prefer 에서 가장 가까운 빈자리. area 안에 없으면 false
    bool FindSpot(Goods g, Vector3 prefer, float yaw, Rect area, out Vector3 at)
    {
        const float step = 0.015f;
        var f = FootOf(g, yaw);
        float best = float.MaxValue, h = Mathf.Min(f.x, f.y) < 0.001f ? 0.1f : g.Standing.y;
        at = new Vector3(prefer.x, itemsAnchor.position.y + 0.006f, prefer.z);
        float x0 = area.xMin + f.x * 0.5f, x1 = area.xMax - f.x * 0.5f, z0 = area.yMin + f.y * 0.5f, z1 = area.yMax - f.y * 0.5f;
        if (x1 < x0 || z1 < z0) return false;
        // 바라는 자리를 먼저 보고, 거기서부터 촘촘히
        var first = new Vector2(Mathf.Clamp(prefer.x, x0, x1), Mathf.Clamp(prefer.z, z0, z1));
        for (int i = -1; i < 4000; i++)
        {
            int nx = Mathf.FloorToInt((x1 - x0) / step) + 1;
            var p = i < 0 ? first : new Vector2(x0 + (i % nx) * step, z0 + (i / nx) * step);
            if (p.y > z1 + 1e-4f) break;
            float d = (p - new Vector2(prefer.x, prefer.z)).sqrMagnitude;
            if (d >= best || !SpotFree(new Rect(p.x - f.x * 0.5f, p.y - f.y * 0.5f, f.x, f.y), h, g)) continue;
            best = d;
            at = new Vector3(p.x, at.y, p.y);
            if (i < 0) break;
        }
        return best < float.MaxValue;
    }

    void Reserve(Goods g, Vector3 at, float yaw)
    {
        var f = FootOf(g, yaw);
        g.place = new Rect(at.x - f.x * 0.5f, at.z - f.y * 0.5f, f.x, f.y);
        g.yaw = yaw;
        if (!laid.Contains(g)) laid.Add(g);
    }

    static readonly Rect CustomerSide = Rect.MinMaxRect(-0.39f, 0.15f, 0.165f, 0.532f), ScannedSide = Rect.MinMaxRect(0.32f, 0.327f, 0.77f, 0.536f), ScannedMore = Rect.MinMaxRect(0.32f, 0.235f, 0.77f, 0.536f);

    // 손님이 n 번째 물건을 놓을 자리 (세계 좌표). 한 번 정하면 그대로
    Vector3 LaySpot(Goods g, int n, int total, bool mirror, Down how)
    {
        if (laid.Contains(g)) return new Vector3(g.place.center.x, itemsAnchor.position.y + 0.006f, g.place.center.y);
        float loose = LiesDown(g.id) ? 0.35f : how == Down.Drop ? 2.2f : how == Down.Straighten ? 0.4f : 1f;
        float yaw = 180f + (g.id == "umbrella" ? 2f : (n * 37 % 30 - 15) * loose);
        return LayNear(g, g.id == "umbrella" ? new Vector3(-0.130f, 0f, 0.50f) : itemsAnchor.TransformPoint(CounterSlot(n, total, mirror)), yaw);
    }

    Vector3 LayNear(Goods g, Vector3 prefer, float yaw)
    {
        Vector3 at;
        if (!FindSpot(g, prefer, yaw, CustomerSide, out at) && !FindSpot(g, prefer, yaw = 180f, CustomerSide, out at)) FindSpot(g, prefer, yaw, ScannedMore, out at);
        Reserve(g, at, yaw);
        return at;
    }

    // 찍은 물건을 밀어 둘 자리: 손님 쪽 앞줄 왼쪽부터 차곡차곡, 앞면이 나를 보게. 우산은 있던 자리 그대로
    Vector3 ScanSpot(Goods g, int k)
    {
        if (g.id == "umbrella" && g.place.width > 0f) return new Vector3(g.place.center.x, itemsAnchor.position.y + 0.006f, g.place.center.y);
        float tilt = k * 29 % 12 - 6;
        var prefer = new Vector3(0.30f, 0f, 0.56f);
        Vector3 at;
        float yaw = 180f;
        bool ok = false;
        foreach (var area in new[] { ScannedSide, ScannedMore, CustomerSide })
        {
            foreach (float y in new[] { 180f + tilt, 180f, 90f }) { yaw = y; ok = FindSpot(g, prefer, y, area, out at); if (ok) { Reserve(g, at, yaw); return at; } }
        }
        // 정말 자리가 없으면 가장 넓은 물건 위에
        Goods under = null;
        foreach (var o in laid) if (o != g && o.scanned && o.t != null && o.h < 0.12f && (under == null || o.place.width * o.place.height > under.place.width * under.place.height)) under = o;
        at = under != null ? new Vector3(under.place.center.x, under.t.position.y + under.h, under.place.center.y) : new Vector3(0.54f, itemsAnchor.position.y + 0.006f, 0.43f);
        g.place = default(Rect);
        g.yaw = 180f + tilt;
        return at;
    }
}
