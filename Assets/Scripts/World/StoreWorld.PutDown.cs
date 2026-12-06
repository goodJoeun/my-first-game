using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 계산대에 물건을 내려놓는 여러 가지 버릇과, 계산이 끝난 물건을 챙기는 모습 (StoreWorld.Shopping.cs 에 이어).
//   Careful 천천히 받쳐서   Plain 호를 그리며   Slide 앞에 놓고 밀어서   Drop 툭   Together 두 손 한꺼번에, 안은 것은 쏟듯이   Straighten 놓은 뒤 가지런히
public partial class StoreWorld
{
    readonly List<Goods> onCounter = new List<Goods>();
    AudioClip putDown;
    int lastPlaced;

    // 계산대 위의 자리 (itemsAnchor 기준, itemsAnchor 는 x -0.3, z 0.2). 손님 앞, 먼저 놓는 손 쪽부터.
    static Vector3 CounterSlot(int n, int total, bool mirror)
    {
        int cols = Mathf.Min(total, 4);
        float x = (n % 4 - (cols - 1) * 0.5f) * 0.145f;
        return new Vector3(0.225f + (mirror ? -x : x), 0.006f, 0.145f - (n / 4) * 0.15f);
    }

    // 들고 온 물건을 제 버릇대로 계산대에 놓는다.
    IEnumerator PutDown(GameObject c, List<Goods> list)
    {
        var w = c.GetComponentInChildren<ProceduralWalk>();
        var t = c.transform;
        var habit = HabitFor(t);
        w.handTempo = habit.tempo;
        ClearItems();
        int total = list.Count, n = 0;
        var how = habit.down;
        bool mirror = habit.left;

        // 두 손으로 든 큰 물건
        if (w.BothItem != null)
        {
            var g = Find(t, w.BothItem);
            if (g == null) yield break;
            var slot = itemsAnchor.TransformPoint(CounterSlot(0, total, mirror));
            float half = g.size.x * 0.5f + 0.012f, fall = 0.22f / habit.tempo;
            var rest = slot + Vector3.up * g.h * 0.5f;
            var edge = rest + new Vector3(0, 0, how == Down.Slide ? 0.10f : 0f);
            w.lookAt = slot;
            for (float s = 0f; s < 0.40f / habit.tempo; s += Time.deltaTime) { if (Gone(c)) yield break; w.ReachBoth(edge + Vector3.up * 0.07f, half, 0.11f); yield return null; }
            for (float s = 0f; s < fall; s += Time.deltaTime) { if (Gone(c)) yield break; w.ReachBoth(Vector3.Lerp(edge + Vector3.up * 0.07f, edge, s / fall), half, 0.05f); yield return null; }
            for (float s = 0f; how == Down.Slide && s < 0.22f; s += Time.deltaTime) { if (Gone(c)) yield break; w.ReachBoth(Vector3.Lerp(edge, rest, s / 0.22f), half, 0.04f); yield return null; }
            if (Gone(c)) yield break;
            w.ReleaseBoth();
            Settle(t, g, n++, how, false);
            Knock(slot, how == Down.Drop ? 0.8f : 0.45f);
            yield return new WaitForSeconds(0.10f);
            if (Gone(c)) yield break;
            FreeHands(w);
        }

        // 양손의 것을 한꺼번에
        if (w.Cradled == 0 && w.ItemIn(true) != null && w.ItemIn(false) != null && (how == Down.Together || (how != Down.Careful && how != Down.Slide && Random.value < 0.4f)))
        {
            Goods a = Find(t, w.ItemIn(false)), b = Find(t, w.ItemIn(true));
            if (a != null && b != null)
            {
                Vector3 sa = itemsAnchor.TransformPoint(CounterSlot(0, 2, false)), sb = itemsAnchor.TransformPoint(CounterSlot(1, 2, false));
                w.lookAt = (sa + sb) / 2;
                yield return Pair(c, w, sa + Vector3.up * (a.h * 0.5f + 0.07f), sb + Vector3.up * (b.h * 0.5f + 0.07f), 0.34f / habit.tempo, 0.10f);
                if (Gone(c)) yield break;
                yield return Pair(c, w, sa + Vector3.up * a.h * 0.5f, sb + Vector3.up * b.h * 0.5f, 0.20f / habit.tempo, 0.05f);
                if (Gone(c)) yield break;
                n += LetGo(t, w, false, n, how, total);
                n += LetGo(t, w, true, n, how, total);
                Knock(sa, 0.5f);
                yield return new WaitForSeconds(0.10f);
                if (Gone(c)) yield break;
                FreeHands(w);
            }
        }

        // 안고 온 것: 쏟듯이 내려놓기도 한다
        if (w.Cradled >= 2 && how != Down.Careful && how != Down.Straighten && Random.value < (how == Down.Drop || how == Down.Together ? 0.85f : 0.5f))
        {
            bool main = !w.cradleLeft;
            if (w.ItemIn(main) != null) { yield return Place(c, w, main, n, total, how, habit); n += lastPlaced; }
            if (Gone(c)) yield break;
            var mid = itemsAnchor.TransformPoint(new Vector3(0.22f, 0.05f, 0.16f));
            w.lookAt = mid;
            for (float s = 0f; s < 0.34f / habit.tempo; s += Time.deltaTime)
            {
                if (Gone(c)) yield break;
                w.Reach(w.cradleLeft, mid + t.right * (w.cradleLeft ? -0.06f : 0.06f), 0.11f);
                w.Reach(main, mid + Vector3.up * 0.07f + t.right * (main ? -0.12f : 0.12f), 0.12f);   // 다른 손으로 받친다
                yield return null;
            }
            while (!Gone(c) && w.Cradled > 0)
            {
                var item = w.Uncradle(w.Cradled - 1);
                var g = Find(t, item);
                if (g != null) { Settle(t, g, n, how == Down.Together ? Down.Plain : Down.Drop, true, total, mirror); Knock(item.position, 0.35f); n++; }
                yield return new WaitForSeconds(0.07f);
            }
            if (Gone(c)) yield break;
            yield return new WaitForSeconds(0.08f);
            if (Gone(c)) yield break;
            FreeHands(w);
        }

        // 하나씩
        bool presented = false;
        while (!Gone(c))
        {
            bool left;
            if (w.ItemIn(habit.left) != null) left = habit.left;
            else if (w.ItemIn(!habit.left) != null) left = !habit.left;
            else if (w.Cradled > 0)
            {
                // 안은 것을 다른 손으로 꺼낸다
                left = !w.cradleLeft;
                if (!presented)
                {
                    // 먼저 안은 팔을 계산대 위로 조금 내민다: 가슴에 안은 채로 꺼내면 다른 손이 가슴 앞을 가로질러 아래팔이 가슴을 뚫었다
                    presented = true;
                    float kk = w.height / 1.7f;
                    var hugAt = t.position + t.forward * (0.38f * kk) + t.right * ((w.cradleLeft ? -1f : 1f) * 0.06f * kk);
                    hugAt.y = itemsAnchor.position.y + 0.14f;
                    for (float s = 0f; s < 0.32f / habit.tempo; s += Time.deltaTime)
                    {
                        if (Gone(c)) yield break;
                        w.Reach(w.cradleLeft, hugAt, 0.12f);
                        yield return null;
                    }
                    if (Gone(c)) yield break;
                }
                int top = w.Cradled - 1;
                var item = w.CradledAt(top);
                var cg = Find(t, item);
                w.lookAt = item.position;
                yield return Reach(w, left, item.position + Vector3.up * (cg != null ? cg.h * 0.6f : 0.05f), 0.26f / habit.tempo, 0.07f);
                if (Gone(c)) yield break;
                w.Uncradle(top);
                if (cg == null) continue;
                w.Grip(left, item, cg.h, cg.r, Quaternion.identity);
                if (w.Cradled == 0) w.SetPose(w.cradleLeft, ProceduralWalk.Pose.Free, 0.25f);
            }
            else break;
            yield return Place(c, w, left, n, total, how, habit);
            n += lastPlaced;
            if (lastPlaced == 0) { w.Release(left); w.ReleaseExtra(left); }
        }
        if (Gone(c)) yield break;

        // 마무리 버릇
        if (how == Down.Straighten && onCounter.Count > 1)
        {
            // 가지런히 돌려 놓는다
            foreach (var g in new List<Goods>(onCounter))
            {
                if (g.t == null) continue;
                w.lookAt = g.t.position;
                yield return Reach(w, habit.left, g.t.position + Vector3.up * g.h * 0.7f, 0.17f, 0.06f);
                if (Gone(c)) yield break;
                if (g.t != null) StartCoroutine(Nudge(g.t, Quaternion.Euler(0, 180f, 0)));
            }
        }
        else if (Random.value < 0.22f && onCounter.Count > 0 && onCounter[onCounter.Count - 1].t != null)
        {
            // 점원 쪽으로 살짝 밀어 준다
            var g = onCounter[onCounter.Count - 1];
            yield return Reach(w, habit.left, g.t.position + new Vector3(0, g.h * 0.4f, 0.02f), 0.2f, 0.06f);
            Vector3 p0 = g.t != null ? g.t.localPosition : Vector3.zero, p1 = p0 + new Vector3(0, 0, -0.045f);
            for (float s = 0f; s < 0.18f && g.t != null && !Gone(c); s += Time.deltaTime)
            {
                g.t.localPosition = Vector3.Lerp(p0, p1, s / 0.18f);
                w.Reach(habit.left, g.t.position + new Vector3(0, g.h * 0.4f, 0.02f), 0.04f);
                yield return null;
            }
        }
        if (Gone(c)) yield break;
        FreeHands(w);
        yield return new WaitForSeconds(0.10f);
    }

    static void FreeHands(ProceduralWalk w)
    {
        foreach (bool left in new[] { false, true })
        {
            w.GripFrom(left, false);
            Rest(w, left);
        }
    }

    // 한 손에 쥔 것을 놓는다 (함께 쥔 둘째까지). 놓은 수는 lastPlaced.
    IEnumerator Place(GameObject c, ProceduralWalk w, bool left, int n, int total, Down how, Habit habit)
    {
        lastPlaced = 0;
        var g = Find(c.transform, w.ItemIn(left));
        if (g == null) yield break;
        var slot = itemsAnchor.TransformPoint(CounterSlot(n, total, habit.left));
        var rest = slot + Vector3.up * g.h * 0.5f;
        float tempo = habit.tempo * (1f + 0.08f * Mathf.Max(0, total - 1));      // 많으면 서두른다
        w.lookAt = slot;
        switch (how)
        {
            case Down.Drop:
                // 조금 위에서 놓는다: 통 튀고 흔들린다
                yield return Reach(w, left, rest + Vector3.up * Random.Range(0.025f, 0.055f), 0.40f / tempo, 0.085f);
                break;
            case Down.Slide:
                // 앞쪽 끝에 놓고 점원 쪽으로 민다
                yield return Reach(w, left, rest + new Vector3(0, 0.05f, 0.13f), 0.32f / tempo, 0.09f);
                if (Gone(c)) yield break;
                yield return Reach(w, left, rest + new Vector3(0, 0.002f, 0.12f), 0.14f / tempo, 0.05f);
                for (float s = 0f, dur = 0.20f / tempo; s < dur; s += Time.deltaTime)
                {
                    if (Gone(c)) yield break;
                    w.Reach(left, Vector3.Lerp(rest + new Vector3(0, 0, 0.12f), rest, Mathf.SmoothStep(0, 1, s / dur)), 0.035f);
                    yield return null;
                }
                break;
            case Down.Careful:
                // 천천히, 다른 손으로 밑을 받치며
                if (w.ItemIn(!left) == null && w.Cradled == 0) w.Reach(!left, rest + c.transform.right * (left ? 0.09f : -0.09f) + Vector3.up * 0.03f, 0.18f);
                yield return Reach(w, left, rest + Vector3.up * 0.08f, 0.46f / tempo, 0.13f);
                if (Gone(c)) yield break;
                yield return Reach(w, left, rest, 0.26f / tempo, 0.08f);
                break;
            default:
            {
                // 호를 그리며 내려놓는다
                var from = w.Palm(left);
                float lift = Random.Range(0.04f, 0.10f);
                for (float s = 0f, dur = 0.38f / tempo; s < dur; s += Time.deltaTime)
                {
                    if (Gone(c)) yield break;
                    float f = Mathf.SmoothStep(0, 1, s / dur);
                    w.Reach(left, Vector3.Lerp(from, rest, f) + Vector3.up * Mathf.Sin(f * Mathf.PI) * lift, 0.045f);
                    yield return null;
                }
                yield return Reach(w, left, rest, 0.10f, 0.035f);
                break;
            }
        }
        if (Gone(c)) yield break;
        lastPlaced = LetGo(c.transform, w, left, n, how, total);
        Knock(slot, how == Down.Drop ? 0.75f : how == Down.Careful ? 0.2f : 0.42f);
        yield return Reach(w, left, rest + new Vector3(0, 0.05f, 0.08f), 0.10f / tempo, 0.06f);   // 손을 뺀다
        if (Gone(c)) yield break;
        w.GripFrom(left, false);
        Rest(w, left);
        if (how == Down.Careful) Rest(w, !left);
    }

    // 쥔 것을 놓아 계산대에 앉힌다. 놓은 수를 돌려준다.
    int LetGo(Transform who, ProceduralWalk w, bool left, int n, Down how, int total)
    {
        int placed = 0;
        var extra = w.ReleaseExtra(left);
        var g = Find(who, w.Release(left));
        if (g != null) { Settle(who, g, n + placed, how, false); placed++; }
        var e = Find(who, extra);
        if (e != null) { Settle(who, e, n + placed, how, true, Mathf.Max(total, n + placed + 1), HabitFor(who).left); placed++; }
        return placed;
    }

    // 두 손이 함께 움직인다
    IEnumerator Pair(GameObject c, ProceduralWalk w, Vector3 right, Vector3 left, float dur, float settle)
    {
        for (float s = 0f; s < dur; s += Time.deltaTime)
        {
            if (Gone(c)) yield break;
            w.Reach(false, right, settle);
            w.Reach(true, left, settle);
            yield return null;
        }
    }

    void Knock(Vector3 at, float volume) { if (putDown != null) AudioSource.PlayClipAtPoint(putDown, at, volume); }

    Goods Find(Transform who, Transform item)
    {
        List<Goods> l;
        return item != null && carrying.TryGetValue(who, out l) ? l.Find(x => x.t == item) : null;
    }

    // 손을 떠난 물건을 계산대 위에 앉힌다. toSlot 이면 제자리로 옮기며, 아니면 놓은 그 자리에.
    void Settle(Transform who, Goods g, int n, Down how, bool toSlot, int total = 1, bool mirror = false)
    {
        List<Goods> l;
        if (carrying.TryGetValue(who, out l)) l.Remove(g);
        g.t.SetParent(itemsAnchor, true);
        float yaw = 180f + (n * 37 % 30 - 15) * (how == Down.Drop ? 2.2f : how == Down.Straighten ? 0.4f : 1f);
        Vector3? slot = toSlot ? (Vector3?)CounterSlot(n, total, mirror) : null;
        StartCoroutine(Seat(g.t, slot, Quaternion.Euler(0, yaw, 0), how == Down.Drop));
        foreach (var r in g.t.GetComponentsInChildren<Renderer>())
        {
            r.gameObject.layer = 0;
            r.shadowCastingMode = ShadowCastingMode.On;
        }
        spawned.Add(g.t.gameObject);
        onCounter.Add(g);
    }

    // 내려앉는 모습: 살며시, 또는 떨어져 통 튀고 흔들리다 선다
    IEnumerator Seat(Transform t, Vector3? slot, Quaternion turn, bool bounce)
    {
        Vector3 p0 = t.localPosition;
        Quaternion r0 = t.localRotation;
        var p1 = slot ?? new Vector3(p0.x, 0.006f, p0.z);
        p1.y = 0.006f;
        float dur = bounce ? 0.11f : slot.HasValue ? 0.16f : 0.10f, hop = slot.HasValue ? 0.03f : 0f;
        for (float s = 0f; s < dur; s += Time.deltaTime)
        {
            if (t == null) yield break;
            float f = s / dur;
            t.localPosition = Vector3.Lerp(p0, p1, bounce ? f * f : f) + Vector3.up * Mathf.Sin(f * Mathf.PI) * hop;
            t.localRotation = Quaternion.Slerp(r0, turn, f);
            yield return null;
        }
        if (bounce)
        {
            var tip = new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f)).normalized;
            for (float s = 0f; s < 0.34f; s += Time.deltaTime)
            {
                if (t == null) yield break;
                float k = 1f - s / 0.34f;
                t.localPosition = p1 + Vector3.up * Mathf.Abs(Mathf.Sin(s * 26f)) * 0.010f * k * k;
                t.localRotation = Quaternion.AngleAxis(Mathf.Sin(s * 38f) * 6f * k, tip) * turn;
                yield return null;
            }
        }
        if (t == null) yield break;
        t.localPosition = p1;
        t.localRotation = turn;
    }

    IEnumerator Nudge(Transform t, Quaternion to)
    {
        var from = t.localRotation;
        for (float s = 0f; s < 0.12f; s += Time.deltaTime)
        {
            if (t == null) yield break;
            t.localRotation = Quaternion.Slerp(from, to, s / 0.12f);
            yield return null;
        }
        if (t != null) t.localRotation = to;
    }

    // 담배: 점원이 꺼내 손님 앞에 놓는다
    public void ShowCigarettes(int qty)
    {
        for (int i = 0; i < Mathf.Clamp(qty, 1, 3); i++)
        {
            var g = new Goods { id = "cigarette", name = "담배", key = null };
            Spawn(g, itemsAnchor, null);
            g.t.localPosition = new Vector3(0.20f + i * 0.066f, 0.006f, -0.02f);
            g.t.localRotation = Quaternion.Euler(0, 180f + i * 7f, 0);
            spawned.Add(g.t.gameObject);
            onCounter.Add(g);
        }
    }

    // ------------------------------------------------------------ 챙겨 나가기

    // 계산이 끝난 물건을 집어 든다 (Leave 앞에서)
    IEnumerator TakeBack(GameObject c)
    {
        var w = c != null ? c.GetComponentInChildren<ProceduralWalk>() : null;
        var goods = new List<Goods>(onCounter);
        onCounter.Clear();
        goods.RemoveAll(g => g.t == null);
        foreach (var g in goods) spawned.Remove(g.t.gameObject);
        bool bagged = c != null && bagFor.Remove(c.transform);
        if (w == null || !w.HasHands) { foreach (var g in goods) Destroy(g.t.gameObject); yield break; }
        var habit = HabitFor(c.transform);
        if (bagged && FitsBag(goods))
        {
            yield return BagUp(c, w, goods, habit);   // 봉투를 펴서 담아 든다 (StoreWorld.Bag.cs)
            foreach (var g in goods) if (g.t != null && (c == null || g.t.parent != c.transform)) Destroy(g.t.gameObject);
            if (w != null) w.lookAt = null;
            yield break;
        }
        int total = goods.Count, taken = 0;
        if (total == 1 && goods[0].size.x > 0.17f)
        {
            var g = goods[0];
            var mid = g.t.position + Vector3.up * g.h * 0.5f;
            w.lookAt = mid;
            for (float s = 0f; s < 0.36f && c != null; s += Time.deltaTime) { w.ReachBoth(mid, g.size.x * 0.5f + 0.012f, 0.10f); yield return null; }
            if (c != null && g.t != null) { Track(c.transform, g); WearLook(c.transform, g); w.GripBoth(g.t, g.h, g.size.x * 0.5f, Quaternion.identity); taken++; }
        }
        else
        {
            w.cradleLeft = !habit.left;
            if (total >= HugFrom) w.SetPose(w.cradleLeft, ProceduralWalk.Pose.Cradle, 0.2f);
            // 둘이면 한 손에 하나씩: 쓰는 손 쪽에 놓인 것을 쓰는 손으로 먼저 (두 팔이 엇갈려 뻗지 않게)
            if (total == 2 && goods[0].t != null && goods[1].t != null && Vector3.Dot(goods[0].t.position - goods[1].t.position, c.transform.right) * (habit.left ? -1f : 1f) < 0f)
                goods.Reverse();
            foreach (var g in goods)
            {
                if (c == null || g.t == null) break;
                bool hand = PickHand(w, taken, total, habit);
                w.lookAt = g.t.position;
                yield return Reach(w, hand, g.t.position + Vector3.up * (g.h * 0.5f), (taken == 0 ? 0.40f : 0.24f) / habit.tempo, 0.07f);
                if (c == null || g.t == null) break;
                Track(c.transform, g);
                WearLook(c.transform, g);
                w.Grip(hand, g.t, g.h, g.r, Quaternion.identity);
                if (total >= HugFrom && !(taken == total - 1 && w.CradleFull(g.size)))   // 팔이 다 찼으면 마지막 것은 손에
                {
                    // 여럿: 하나씩 집어 다른 팔에 안는다
                    yield return Reach(w, hand, w.CradleMouth(), 0.22f / habit.tempo, 0.07f);
                    if (c == null || w == null) break;
                    w.Release(hand);
                    w.Cradle(g.t, g.size, Quaternion.identity);
                    FreeHand(w, hand, 0.2f);
                }
                else
                {
                    // 하나·둘(한 손에 하나씩), 또는 팔이 다 차서 남은 것: 그냥 손에 든다. 작은 것은 팔을 내려 걷고, 큰 것이나 소중히 드는 버릇이면 앞에.
                    // 팔이 다 차서 남은 것은 몸 옆에 내려 든다: 앞으로 들면 안은 팔과 X자로 엇갈렸다 (PLAN_POLISH 4-1)
                    bool small = g.r < 0.05f && g.h < 0.24f;
                    bool beside = w.Cradled > 0 && hand != w.cradleLeft;
                    w.SetPose(hand, beside || (small && habit.carry != 0 && total <= 2) ? ProceduralWalk.Pose.Free : ProceduralWalk.Pose.Front, 0.2f);
                }
                taken++;
            }
        }
        // 다음 손님이 와서 손님이 먼저 사라졌으면 남은 물건도 치운다
        for (int i = taken; i < goods.Count; i++) if (goods[i].t != null && (c == null || goods[i].t.parent != c.transform)) Destroy(goods[i].t.gameObject);
        if (w != null) w.lookAt = null;
    }

    // ------------------------------------------------------------ 포장 그림이 없는 물건의 모양

    static readonly Dictionary<Vector3, Mesh> softBoxes = new Dictionary<Vector3, Mesh>();

    // 모서리가 둥근 상자. 바닥 가운데가 원점.
    void SoftBox(Transform parent, Vector3 size, Color color)
    {
        Mesh m;
        if (!softBoxes.TryGetValue(size, out m) || m == null) softBoxes[size] = m = SoftMesh(size, Mathf.Min(0.006f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.3f));
        var go = new GameObject("Box");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.up * size.y * 0.5f;
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = itemMaterial;
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", itemMaterial.color * color);
        block.SetColor("_Color", itemMaterial.color * color);
        r.SetPropertyBlock(block);
    }

    // 둥근 상자 메시 (가운데가 원점). 편집기의 StoreShapes.Bevel 을 작게 줄인 것.
    static Mesh SoftMesh(Vector3 size, float r)
    {
        var h = size / 2f;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
        Vector3[] N = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };
        for (int f = 0; f < 6; f++)
        {
            var u = Mathf.Abs(N[f].y) > 0.5f ? Vector3.right : Vector3.up;
            var w = Vector3.Cross(N[f], u);
            float hu = Mathf.Abs(Vector3.Dot(u, h)), hw = Mathf.Abs(Vector3.Dot(w, h)), hn = Mathf.Abs(Vector3.Dot(N[f], h));
            float[] lu = { -hu, -(hu - r * 0.4f), -(hu - r), hu - r, hu - r * 0.4f, hu }, lw = { -hw, -(hw - r * 0.4f), -(hw - r), hw - r, hw - r * 0.4f, hw };
            int b = v.Count;
            foreach (float y in lw)
                foreach (float x in lu)
                {
                    var p = N[f] * hn + u * x + w * y;
                    var inner = new Vector3(Mathf.Clamp(p.x, -(h.x - r), h.x - r), Mathf.Clamp(p.y, -(h.y - r), h.y - r), Mathf.Clamp(p.z, -(h.z - r), h.z - r));
                    var d = (p - inner).normalized;
                    v.Add(inner + d * r);
                    n.Add(d);
                }
            bool flip = Vector3.Dot(Vector3.Cross(u, w), N[f]) > 0f;
            for (int j = 0; j < 5; j++)
                for (int i = 0; i < 5; i++)
                {
                    int q = b + j * 6 + i;
                    if (flip) t.AddRange(new[] { q, q + 1, q + 7, q, q + 7, q + 6 });
                    else t.AddRange(new[] { q, q + 7, q + 1, q, q + 6, q + 7 });
                }
        }
        var m = new Mesh { name = "SoftBox", hideFlags = HideFlags.HideAndDontSave };
        m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return m;
    }

    // 물건을 내려놓는 '톡' 소리 (put_down 녹음이 없을 때)
    static AudioClip Thud()
    {
        const int rate = 44100;
        var data = new float[rate / 8];
        var rng = new System.Random(3);
        float n = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate;
            n = n * 0.82f + ((float)rng.NextDouble() * 2f - 1f) * 0.18f;
            data[i] = Mathf.Clamp((Mathf.Sin(2 * Mathf.PI * 210f * t) * Mathf.Exp(-t * 60f) * 0.45f + n * Mathf.Exp(-t * 110f) * 1.3f) * 0.7f, -1f, 1f);
        }
        var clip = AudioClip.Create("put_down", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
