using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 손에 드는 소품 (PLAN_POLISH 4-2). Appearance.prop 에 따라:
//   folding_helmet 접이식 헬멧 (최 기사 7번), umbrella_dry·umbrella_cane 접은 우산 (D1_06, D5_N64), holed_box 숨구멍 뚫린 상자 (D3_N54)
//   택배 상자(parcel_box)는 이미 물건(parcel)으로 들고 들어오므로 그 상자에 테이프와 송장을 붙인다 (ParcelDress).
// 소품은 물건을 안는 팔 쪽 손(잘 쓰지 않는 손)에 끈·손잡이를 쥐고 늘어뜨린다. 물건은 잘 쓰는 손이 집어 그 팔에 안긴다.
// 다만 지팡이 우산(umbrella_cane)은 잘 쓰는 손에 쥐고 걸을 때 바닥을 짚는다 (ProceduralWalk.Cane). 안는 팔에 걸면 늘 늘어져 짚지 못한다.
// 계산대 앞에서 물건을 다 내려놓은 뒤 소품을 계산대 왼쪽(물건 자리 바로 왼쪽, 손님 쪽 모서리)에 내려놓고, 나갈 때 비어 있는 손으로 다시 든다. 포스기로 찍는 물건이 아니다.
// 12-11 (사용자: "배달 기사가 헬멧 놓을 때 갑자기 먼 곳에 놔진다"): 자리가 손님에게서 1m 떨어진 계산대 왼쪽 끝(x -1.0)이라 손이 닿지 않은 채
//   헬멧만 그리로 순간 이동했다. 모니터가 안쪽(발 z -0.02~0.17)으로 들어가면서 비운 손님 쪽 앞자리(x -0.65~-0.4, z 0.28~0.53)로 옮기고,
//   손이 덜 닿아도 손에서 그 자리까지 짧게 옮겨 놓는다 (SetPropDown). 우산은 손잡이를 그 자리에 두고 왼쪽으로 눕힌다.
// 손님과 같은 그림자·CCTV 층을 쓴다 (그림자 없는 손님의 우산도 그림자가 없다, CCTV 에 비치지 않는 손님의 우산도 비치지 않는다).
public partial class StoreWorld
{
    class HeldProp
    {
        public Transform t;
        public bool hand;                 // 들고 있는 손 (true = 왼손)
        public float len, clear;          // 늘어뜨린 길이 (손잡이에서 무게중심까지), 몸 가운데에서 떨어질 거리
        public float cane;                // 지팡이로 짚는 길이 (0 이면 늘어뜨리기만)
        public Vector3 rest;              // 계산대 위에 내려놓을 자리 (itemsAnchor 기준)
        public Quaternion restRot;
        public bool down;                 // 계산대에 내려놓았다
    }

    readonly Dictionary<Transform, HeldProp> props = new Dictionary<Transform, HeldProp>();

    // 손님이 들어오기 전에 (Enter): 소품을 만들어 손에 늘어뜨린다
    void GiveProp(EventData e, GameObject c)
    {
        var ap = e.appearance;
        if (ap == null || string.IsNullOrEmpty(ap.prop)) return;
        var w = c.GetComponentInChildren<ProceduralWalk>();
        if (w == null || !w.HasHands) return;
        var habit = HabitFor(c.transform);
        w.cradleLeft = !habit.left;
        var p = new HeldProp { hand = !habit.left };
        switch (ap.prop)
        {
            case "folding_helmet":
                p.t = BuildHelmet(e.id.Contains("choi_fall"));
                p.len = 0.15f; p.clear = 0.25f;
                p.rest = new Vector3(-0.22f, -0.085f, 0.20f); p.restRot = Quaternion.Euler(180f, 20f, 0f);   // 정수리가 위로 (테가 계산대에 닿게). 세계 x -0.52, z 0.40
                break;
            case "umbrella_dry":
            case "umbrella_cane":
                bool cane = ap.prop == "umbrella_cane";
                p.t = BuildUmbrella(cane ? new Color(0.09f, 0.09f, 0.10f) : new Color(0.10f, 0.13f, 0.24f), cane);
                p.len = cane ? 0.43f : 0.36f; p.clear = 0.16f;
                p.rest = new Vector3(-0.11f, 0.03f, 0.27f); p.restRot = Quaternion.Euler(0f, -6f, -90f);   // 손잡이를 오른쪽(물건 자리 왼쪽 끝, 세계 x -0.41)에 두고 손님 쪽 모서리를 따라 왼쪽으로 눕힌다
                if (cane) { p.cane = UmbrellaLen * CaneStretch; p.hand = habit.left; p.rest.z += 0.03f; p.restRot = Quaternion.Euler(0f, -1f, -90f); }   // 긴 만큼 끝이 왼쪽 끝 라이터 진열대(z 0.35~0.45)에 닿지 않게 손님 쪽으로, 곧게
                break;
            case "holed_box":
                p.t = BuildPetBox();
                p.len = 0.14f; p.clear = 0.22f;
                p.rest = new Vector3(-0.22f, 0.225f, 0.19f); p.restRot = Quaternion.Euler(0f, 8f, 0f);
                break;
            default: return;
        }
        p.t.position = c.transform.position + Vector3.up * 0.7f;   // 손에 붙기 전 한 프레임도 엉뚱한 데 보이지 않게
        p.t.SetParent(c.transform, true);
        foreach (var r in p.t.GetComponentsInChildren<Renderer>()) WearLook(c.transform, r);
        props[c.transform] = p;
        HangProp(w, p.hand, p);
    }

    static void HangProp(ProceduralWalk w, bool hand, HeldProp p)
    {
        if (p.cane > 0f) w.Cane(hand, p.t, p.len, p.clear, p.cane);
        else w.Hang(hand, p.t, p.len, p.clear);
    }

    static void WearLook(Transform owner, Renderer r)
    {
        var body = owner.GetComponentInChildren<SkinnedMeshRenderer>();
        if (body == null) return;
        r.shadowCastingMode = body.shadowCastingMode;
        r.gameObject.layer = body.gameObject.layer;
    }

    // 물건을 다 내려놓은 뒤 (Enter·StepUp): 소품을 계산대 왼쪽 끝에 놓는다
    IEnumerator SetPropDown(GameObject c)
    {
        HeldProp p;
        if (c == null || itemsAnchor == null || !props.TryGetValue(c.transform, out p) || p.down || p.t == null) yield break;
        var w = c.GetComponentInChildren<ProceduralWalk>();
        if (w == null) yield break;
        bool hand = w.HangIn(p.hand) == p.t ? p.hand : !p.hand;
        var at = itemsAnchor.TransformPoint(p.rest);
        var rot = itemsAnchor.rotation * p.restRot;
        yield return Reach(w, hand, at + Vector3.up * 0.12f, 0.6f, 0.10f);
        if (Gone(c) || p.t == null) yield break;
        w.ReleaseHang(hand);
        p.t.SetParent(itemsAnchor, true);
        // 손에 늘어뜨린 모습에서 내려놓은 모습으로 짧게 옮긴다 (헬멧은 뒤집어 정수리가 위로). 손은 소품을 따라간다.
        // 손이 덜 닿았어도 손 밑에서 그 자리까지 미끄러지듯 가서, 멀리 순간 이동하지 않는다.
        Vector3 p0 = p.t.position;
        Quaternion r0 = p.t.rotation;
        float dur = Mathf.Lerp(0.22f, 0.4f, Mathf.InverseLerp(0.05f, 0.35f, Vector3.Distance(p0, at)));
        for (float s = 0f; s < dur; s += Time.deltaTime)
        {
            if (Gone(c) || p.t == null) yield break;
            float k = Mathf.SmoothStep(0f, 1f, s / dur);
            p.t.SetPositionAndRotation(Vector3.Lerp(p0, at, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.04f, Quaternion.Slerp(r0, rot, k));
            w.Reach(hand, p.t.position + Vector3.up * 0.09f, 0.06f);
            yield return null;
        }
        if (Gone(c) || p.t == null) yield break;
        p.t.SetPositionAndRotation(at, rot);
        p.down = true;
        if (putDown != null) Mix.At(putDown, at, 0.35f);
        Rest(w, hand);
        yield return new WaitForSeconds(0.12f);
    }

    // 나갈 때: 산 물건(takes)과 계산대에 내려놓은 소품을 챙긴다.
    // 소품은 물건을 안을 팔 쪽 손에 드니 소품을 먼저 든다. 물건을 안은 뒤에 그 팔을 계산대 끝으로 뻗으면 안은 물건째 옆으로 뻗은 채 걸어 나간다.
    // 봉투에 담아 가는 손님은 봉투를 그 손에 쥐므로 봉투를 먼저 들고, 소품은 비어 있는 다른 손에.
    IEnumerator TakeAll(GameObject c, bool takes)
    {
        bool bagFirst = takes && c != null && bagFor.Contains(c.transform) && FitsBag(onCounter.FindAll(g => g.t != null));
        if (takes && bagFirst) yield return TakeBack(c);
        if (c == null) yield break;
        yield return TakePropBack(c);
        if (c == null) yield break;
        if (takes && !bagFirst) yield return TakeBack(c);
    }

    // 계산대의 소품을 비어 있는 손으로 다시 든다 (봉투는 잘 쓰지 않는 손에 들므로 그때는 다른 손)
    IEnumerator TakePropBack(GameObject c)
    {
        HeldProp p;
        if (c == null || !props.TryGetValue(c.transform, out p) || !p.down || p.t == null) yield break;
        var w = c.GetComponentInChildren<ProceduralWalk>();
        if (w == null) yield break;
        bool hand = w.HangIn(p.hand) == null ? p.hand : !p.hand;
        yield return Reach(w, hand, p.t.position + Vector3.up * 0.08f, 0.4f, 0.10f);
        if (c == null || p.t == null) yield break;
        p.t.SetParent(c.transform, true);
        p.down = false;
        p.hand = hand;
        HangProp(w, hand, p);
        if (hand == w.cradleLeft && w.Cradled > 0) w.SetPose(hand, ProceduralWalk.Pose.Cradle, 0.25f);   // 안은 팔을 뻗었으면 다시 가슴으로
        else FreeHand(w, hand, 0.2f);
    }

    // 손님이 없어진 뒤 남은 소품 (계산대에 두고 사라진 것 포함)을 치운다
    void TidyProps()
    {
        var gone = new List<Transform>();
        foreach (var kv in props)
            if (kv.Key == null || (kv.Key.gameObject != customer && kv.Key.gameObject != queued && !leavers.Contains(kv.Key.gameObject) && !dayObjects.Contains(kv.Key.gameObject)))   // 창밖에서 지켜보는 것도 든 채로
            {
                if (kv.Value.t != null) Destroy(kv.Value.t.gameObject);
                gone.Add(kv.Key);
            }
        foreach (var k in gone) props.Remove(k);
    }

    // ------------------------------------------------------------ 모양 (원점이 손잡이, 몸통은 그 아래 -y 쪽)

    Renderer PropMesh(Transform parent, RoundMesh.Builder b, string name, params Color[] colors)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = b.ToMesh(name);
        var r = go.AddComponent<MeshRenderer>();
        var mats = new Material[colors.Length];
        for (int i = 0; i < mats.Length; i++) mats[i] = itemMaterial;
        r.sharedMaterials = mats;
        for (int i = 0; i < colors.Length; i++)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", itemMaterial.color * colors[i]);
            block.SetColor("_Color", itemMaterial.color * colors[i]);
            r.SetPropertyBlock(block, i);
        }
        return r;
    }

    // 접이식 헬멧: 턱끈을 쥐고 늘어뜨리면 정수리가 아래, 입구가 위를 본다. 테 반지름 12.5cm, 깊이 13cm, 앞에 짧은 챙.
    Transform BuildHelmet(bool cracked)
    {
        var root = new GameObject("Prop_Helmet").transform;
        var b = new RoundMesh.Builder();
        var shell = RoundMesh_Prof(0.125f, 0f, 0.123f, 0.03f, 0.114f, 0.06f, 0.098f, 0.088f, 0.074f, 0.11f, 0.042f, 0.125f, 0f, 0.13f);
        var flip = Quaternion.Euler(180f, 0f, 0f);
        var rim = new Vector3(0f, -0.085f, 0f);
        RoundMesh.Lathe(b, 0, rim, flip, shell, 24);
        // 안쪽 스펀지: 같은 옆선을 거꾸로 (법선이 안을 본다)
        var lining = new Vector2[shell.Length];
        for (int i = 0; i < shell.Length; i++) lining[i] = new Vector2(shell[shell.Length - 1 - i].x * 0.9f, shell[shell.Length - 1 - i].y * 0.9f);
        RoundMesh.Lathe(b, 1, rim, flip, lining, 24);
        // 테두리 띠 (입구 쪽, 위를 본다)
        var inner = new List<Vector3>(); var outer = new List<Vector3>();
        for (int k = 0; k <= 24; k++)
        {
            float a = k / 24f * Mathf.PI * 2f;
            var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            inner.Add(rim + d * 0.1125f); outer.Add(rim + d * 0.125f);
        }
        RoundMesh.Strip(b, 1, inner, outer, Vector3.up, q => new Vector2(q.x, q.z));
        var shellColor = new Color(0.13f, 0.13f, 0.14f);
        PropMesh(root, b, "Helmet_Shell", shellColor, new Color(0.05f, 0.05f, 0.05f));
        // 챙과 턱끈
        Part(PrimitiveType.Cube, root, rim + new Vector3(0f, -0.012f, 0.128f), new Vector3(0.13f, 0.008f, 0.045f), itemMaterial, shellColor * 0.8f);
        foreach (float sx in new[] { -1f, 1f })
        {
            var from = rim + new Vector3(sx * 0.118f, 0f, 0f);
            var strap = Part(PrimitiveType.Cube, root, from * 0.5f, new Vector3(0.014f, from.magnitude, 0.004f), itemMaterial, new Color(0.06f, 0.06f, 0.07f));
            strap.transform.localRotation = Quaternion.FromToRotation(Vector3.up, -from.normalized);
        }
        if (cracked)   // D2_N35: 넘어져서 금이 갔다 (정수리 쪽 비뚤한 금)
        {
            var dark = new Color(0.02f, 0.02f, 0.02f);
            var c1 = Part(PrimitiveType.Cube, root, rim + new Vector3(0.03f, -0.118f, 0.05f), new Vector3(0.004f, 0.004f, 0.07f), itemMaterial, dark);
            c1.transform.localRotation = Quaternion.Euler(-40f, 25f, 0f);
            var c2 = Part(PrimitiveType.Cube, root, rim + new Vector3(0.05f, -0.10f, 0.09f), new Vector3(0.004f, 0.004f, 0.045f), itemMaterial, dark);
            c2.transform.localRotation = Quaternion.Euler(-55f, -20f, 0f);
        }
        return root;
    }

    // 접은 우산: 손잡이(원점)에서 아래로 손잡이 11cm, 접힌 천 55cm(가운데가 조금 불룩, 끈으로 묶었다), 쇠 꼭지 4cm. 모두 70cm.
    // cane: 지팡이 삼아 짚는 할아버지 우산 (나무 손잡이). 손에서 바닥까지 닿게 긴 우산(85cm)으로 늘인다.
    const float UmbrellaLen = 0.702f, CaneStretch = 1.22f;
    Transform BuildUmbrella(Color cloth, bool cane)
    {
        var root = new GameObject("Prop_Umbrella").transform;
        if (cane) root.localScale = new Vector3(1f, CaneStretch, 1f);
        var handle = cane ? new Color(0.36f, 0.22f, 0.12f) : new Color(0.07f, 0.07f, 0.08f);
        Part(PrimitiveType.Cylinder, root, new Vector3(0f, -0.055f, 0f), new Vector3(0.026f, 0.055f, 0.026f), itemMaterial, handle);
        var b = new RoundMesh.Builder();
        RoundMesh.Lathe(b, 0, new Vector3(0f, -0.11f, 0f), Quaternion.Euler(180f, 0f, 0f),
            RoundMesh_Prof(0.008f, 0f, 0.016f, 0.02f, 0.030f, 0.08f, 0.036f, 0.20f, 0.032f, 0.34f, 0.022f, 0.46f, 0.010f, 0.54f, 0.005f, 0.55f), 14);
        PropMesh(root, b, "Umbrella_Cloth", cloth);
        Part(PrimitiveType.Cylinder, root, new Vector3(0f, -0.33f, 0f), new Vector3(0.074f, 0.009f, 0.074f), itemMaterial, cloth * 0.7f);   // 묶은 끈
        Part(PrimitiveType.Cylinder, root, new Vector3(0f, -0.68f, 0f), new Vector3(0.008f, 0.022f, 0.008f), itemMaterial, new Color(0.55f, 0.55f, 0.56f));
        return root;
    }

    // 숨구멍이 뚫린 동물 운반 상자 (햄스터): 위에 접어 올린 손잡이. 원점이 손잡이 끝, 상자는 그 6~22cm 아래.
    Transform BuildPetBox()
    {
        var root = new GameObject("Prop_PetBox").transform;
        var size = new Vector3(0.24f, 0.16f, 0.17f);
        var body = new GameObject("Box").transform;
        body.SetParent(root, false);
        body.localPosition = new Vector3(0f, -0.06f - size.y, 0f);
        var kraft = new Color(0.66f, 0.50f, 0.33f);
        SoftBox(body, size, kraft);
        // 손잡이: 위 뚜껑을 접어 올린 판 (가운데 손 구멍)
        Part(PrimitiveType.Cube, root, new Vector3(0f, -0.03f, 0f), new Vector3(0.14f, 0.06f, 0.006f), itemMaterial, kraft * 0.92f);
        Part(PrimitiveType.Cube, root, new Vector3(0f, -0.022f, 0f), new Vector3(0.07f, 0.02f, 0.008f), itemMaterial, new Color(0.12f, 0.09f, 0.06f));
        // 숨구멍: 앞뒤에 세 개씩 두 줄, 양 끝에 하나씩
        var hole = new Color(0.07f, 0.05f, 0.04f);
        float cy = -0.06f - size.y * 0.5f;
        foreach (float sz in new[] { -1f, 1f })
            for (int i = -1; i <= 1; i++)
                for (int j = 0; j < 2; j++)
                {
                    var h = Part(PrimitiveType.Cylinder, root, new Vector3(i * 0.06f, cy + (j - 0.5f) * 0.05f, sz * (size.z * 0.5f + 0.0015f)), new Vector3(0.016f, 0.0015f, 0.016f), itemMaterial, hole);
                    h.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }
        foreach (float sx in new[] { -1f, 1f })
        {
            var h = Part(PrimitiveType.Cylinder, root, new Vector3(sx * (size.x * 0.5f + 0.0015f), cy, 0f), new Vector3(0.016f, 0.0015f, 0.016f), itemMaterial, hole);
            h.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }
        return root;
    }

    // 택배 상자 (물건 parcel): 갈색 상자 위에 테이프 한 줄, 윗면 한쪽에 흰 송장
    void ParcelDress(Transform item, Vector3 size)
    {
        var tape = new Color(0.78f, 0.66f, 0.45f);
        Part(PrimitiveType.Cube, item, new Vector3(0f, size.y + 0.0008f, 0f), new Vector3(size.x + 0.002f, 0.0016f, 0.048f), itemMaterial, tape);
        foreach (float sx in new[] { -1f, 1f })
            Part(PrimitiveType.Cube, item, new Vector3(sx * (size.x * 0.5f + 0.0008f), size.y - 0.03f, 0f), new Vector3(0.0016f, 0.06f, 0.048f), itemMaterial, tape);
        Part(PrimitiveType.Cube, item, new Vector3(size.x * 0.22f, size.y + 0.0012f, size.z * 0.27f), new Vector3(0.09f, 0.0016f, 0.06f), itemMaterial, new Color(0.93f, 0.93f, 0.90f));
    }

    static Material newsMaterial;

    // 잡지대 맨 위 단의 신문 표지(장면에 구운 재질 Pic_News_k, SceneBuilder) 가운데 이야기에 닿는 머리기사 둘을 영어판으로 (12-19).
    // 0: 심야 실종 신고 잇따라 (손님이 사 가는 신문과 같은 1면) / 4: 병원 야간 근무자 또 연락 두절. 나머지(경제·스포츠·동네)는 간판처럼 한국어로 둔다.
    // 언어를 바꾸면 다시 시작해야 바뀌는 것은 다른 글과 같다 (Lang.cs).
    void NewsEnglish()
    {
        if (Lang.Korean) return;
        var swap = new Dictionary<string, Material>();
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (r.name != "Magazine_Cover" || r.sharedMaterial == null) continue;
            string mat = r.sharedMaterial.name, res = mat == "Pic_News_0" ? "Goods/newspaper_face_en" : mat == "Pic_News_4" ? "Goods/news_rack_4_en" : null;
            if (res == null) continue;
            Material m;
            if (!swap.TryGetValue(mat, out m))
            {
                var tex = Resources.Load<Texture2D>(res);
                if (tex == null) continue;
                m = new Material(r.sharedMaterial) { name = mat + "_en" };
                m.SetTexture("_BaseMap", tex);
                swap[mat] = m;
            }
            r.sharedMaterial = m;
        }
    }

    // 신문: 글씨 없는 흰 종이로 보이지 않게 앞뒤에 1면 그림 (Tools/story/news_art.py)
    void NewsDress(Transform item, Vector3 size)
    {
        if (newsMaterial == null)
        {
            var tex = Resources.Load<Texture2D>(Lang.Res("Goods/newspaper_face"));   // 영어면 _en (12-19, Tools/story/news_art.py)
            if (tex == null) return;
            newsMaterial = new Material(itemMaterial) { name = "Newspaper" };
            newsMaterial.SetTexture("_BaseMap", tex);
            newsMaterial.mainTexture = tex;
        }
        for (int s = -1; s <= 1; s += 2)
        {
            var q = FlatQuad("News_Face", item, newsMaterial);
            q.transform.localPosition = new Vector3(0f, size.y * 0.5f, -s * (size.z * 0.5f + 0.0006f));
            q.transform.localRotation = Quaternion.Euler(0f, s > 0 ? 0f : 180f, 0f);
            q.transform.localScale = new Vector3(size.x - 0.004f, size.y - 0.004f, 1f);
            var r = q.GetComponent<Renderer>();
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", new Color(0.80f, 0.80f, 0.78f));
            r.SetPropertyBlock(block);
        }
    }
}
