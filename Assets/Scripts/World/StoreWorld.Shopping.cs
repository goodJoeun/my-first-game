using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static SynthClips;

// 손님이 물건을 고르고, 들고 오고, 계산대에 내려놓고, 계산이 끝나면 챙겨 나가는 모습.
// 사 갈 물건(EventData.items)이 놓인 진열대·냉장고·행사 매대로 걸어가 집는다. 계산대 위의 물건은 손이 내려놓은 순간부터 있다.
// 집는 법·드는 법·내려놓는 법은 사람마다 다르고(Habit: 나이·직업·성격), 같은 사람도 들를 때마다 조금씩 다르다 (내려놓기는 StoreWorld.PutDown.cs).
// 사람과 괴물(위장 단골 포함)이 똑같은 규칙으로 고르므로 판별 단서가 아니다.
public partial class StoreWorld
{
    // 손님이 들고 다니는 물건 하나
    class Goods
    {
        public string id, name, key;      // key: Resources/Goods 모델 이름 (없으면 민무늬 상자)
        public Transform t;
        public Vector3 size = new Vector3(0.07f, 0.1f, 0.07f);
        public float h { get { return size.y; } }
        public float r { get { return Mathf.Min(size.x, size.z) * 0.5f; } }
        // 쥘 때 몸에 대한 방향: 얇은 쪽이 손바닥이 보는 쪽(몸 옆)에 오게 세운다. r 이 그 쪽의 반 폭이라 손바닥에 맞닿는다.
        // 그대로 두면 넓은 쪽이 손바닥을 가로질러 손이 상자·봉지·신문 한가운데를 뚫는다
        public Quaternion Turn { get { return size.z < size.x ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity; } }
        // 납작한 것(신문·파스·장갑·간식 봉지): 말아 쥐면 손가락이 면을 뚫으니 손가락을 거의 펴서 면에 댄다
        public bool Flat { get { float a = Mathf.Min(size.x, size.z); return a < 0.035f && Mathf.Max(size.x, size.z) > a * 2.5f; } }
        public Spot spot;
        public bool scanned;              // 포스기로 바코드를 찍었다 (StoreWorld.Pos.cs)
        public bool extra;                // 행사(1+1·2+1)로 하나 더 가져온 것
        public bool lying;                // 계산대에 눕혀 놓았다 (StoreWorld.PlainGoods.cs). size 는 눕힌 크기, upright 는 세운 크기
        public Vector3 upright;
        public Rect place;                // 계산대에서 차지한 자리 (세계 x·z, StoreWorld.CounterSpace.cs)
        public float yaw;                 // 그 자리에서의 방향
        public Vector3 Standing { get { return lying ? upright : size; } }
        public bool fetched;              // 손님 부탁으로 창고에서 꺼내 온 것 (값을 받는다)
    }

    // 물건이 있는 자리
    class Spot
    {
        public int zone;                  // -1 왼쪽 통로, 0 가운데, 1 오른쪽 통로, 2 계산대 앞 진열대, 3 들고 들어온다, 4·5 왼쪽·오른쪽 행사 매대
        public Vector3 stand, item;
        public int door = -1;             // 냉장고 문
    }

    // 한 번에 집는 묶음: 하나, 또는 같은 물건 둘
    class Unit
    {
        public readonly List<Goods> goods = new List<Goods>();
        public Goods First { get { return goods[0]; } }
        public bool Big { get { return goods.Count == 1 && First.size.x > 0.17f; } }   // 두 손으로 드는 크기
    }

    // 손버릇
    class Habit
    {
        public bool left;                                 // 왼손잡이
        public float tempo = 1f;                          // 손놀림의 빠르기
        public float inspect, hesitate, deep, twoHands;   // 살펴보기, 망설이기, 뒷줄에서 꺼내기, 두 손으로
        public Down down = Down.Plain;                    // 내려놓는 버릇
        public int carry;                                 // 하나만 들 때의 버릇 0 앞에 1 팔을 내려 2 팔을 내려 (작은 것)
    }

    enum Down { Careful, Plain, Slide, Drop, Together, Straighten }

    // 1~4일차 (RunRules.QuickShopping): 플레이어가 장보기 동안 볼 것(CCTV·시계)이 없는 날. 여러 개를 사는 손님일수록 가까운 곳에서 집고 덜 망설인다.
    public bool QuickShopping;

    readonly Dictionary<Transform, List<Goods>> carrying = new Dictionary<Transform, List<Goods>>();
    readonly Dictionary<Transform, Habit> habits = new Dictionary<Transform, Habit>();
    readonly Dictionary<int, Transform> fridgeDoors = new Dictionary<int, Transform>();
    readonly Dictionary<int, float> doorWant = new Dictionary<int, float>(), doorNow = new Dictionary<int, float>();

    const float ShelfTop = 1.045f;        // 곤돌라 맨 위 칸의 바닥
    const float FridgeDoorWidth = 1.1f;
    const float CrossZ = 2.08f;           // 진열대와 계산대 사이 길

    // ------------------------------------------------------------ 손버릇

    static Habit HabitOf(EventData e)
    {
        // 사람마다 늘 같은 버릇 (위장한 괴물도 같은 사람의 버릇을 쓴다)
        var rng = new System.Random(((string.IsNullOrEmpty(e.npc) ? e.id : e.npc) + "/hand").GetHashCode());
        System.Func<float> r = () => (float)rng.NextDouble();
        var h = new Habit { left = r() < 0.14f, tempo = Mathf.Lerp(1.05f, 1.35f, r()), inspect = 0.16f, hesitate = 0.12f, deep = 0.14f, twoHands = 0.15f, down = (Down)rng.Next(0, 6), carry = rng.Next(0, 3) };
        int age = e.appearance != null ? e.appearance.age : 35;
        if (age >= 65) { h.tempo = 0.95f; h.twoHands = 0.8f; h.inspect = 0.3f; h.down = Down.Careful; h.carry = 0; }
        else if (age > 0 && age < 22) { h.tempo *= 1.1f; if (r() < 0.5f) h.down = Down.Drop; }
        switch (e.npc)
        {
            case "yoon": h.down = Down.Straighten; h.hesitate = 0.05f; h.deep = 0.4f; break;              // 간호사: 가지런히, 안쪽 것을
            case "park": h.down = Down.Together; h.tempo = 1.15f; break;
            case "choi": h.down = Down.Slide; h.carry = 1; break;                                           // 기사님: 쓱 밀어 준다
            case "drunk": h.down = Down.Drop; h.tempo = 0.88f; h.hesitate = 0.5f; break;
            case "rider": h.tempo = 1.4f; h.down = Down.Slide; h.inspect = 0.02f; h.hesitate = 0.02f; break;
            case "parcel": h.tempo = 1.25f; h.twoHands = 0.6f; break;
            case "grandma": h.down = Down.Careful; h.hesitate = 0.3f; break;
            case "student": case "highschooler": h.down = Down.Together; break;
        }
        // 들를 때마다 조금씩 다르게
        h.tempo *= Random.Range(0.94f, 1.08f);
        if (age < 65 && Random.value < 0.25f) h.down = (Down)Random.Range(0, 6);
        if (Random.value < 0.25f) h.carry = Random.Range(0, 3);
        return h;
    }

    Habit HabitFor(Transform t) { Habit h; return t != null && habits.TryGetValue(t, out h) ? h : new Habit(); }

    // ------------------------------------------------------------ 어디에 있나

    // 행사 매대에 있으면 그 자리 (없으면 null)
    static Spot EndSpot(string key, int prefer)
    {
        if (key == null) return null;
        int n = StoreLayout.ShopEndCaps;                    // 가운데 통로 곤돌라 끝 둘 (바깥 줄 끝은 진열만)
        int first = prefer >= 4 ? prefer - 4 : Random.Range(0, n);
        for (int s = 0; s < n; s++)
        {
            int side = (first + s) % n;
            for (int lv = 0; lv < StoreLayout.EndCapStock[side].Length; lv++)
            {
                var row = StoreLayout.EndCapStock[side][lv];
                for (int i = 0; i < row.Length; i++)
                {
                    if (row[i] != key) continue;
                    var c = StoreLayout.EndCaps[side];
                    float x = c.x + StoreLayout.EndCapWidth * (0.5f - (i + 0.5f) / row.Length) * 0.8f;      // 선반은 +x 쪽부터 상품 순서대로 채운다
                    float z = c.z - StoreLayout.EndCapDepth + 0.05f + lv * 0.022f;
                    // 비스듬히 서서 집는다 (계산대에서 손과 물건이 보인다). 12-14 곤돌라 4줄: 행사 매대가 x ±1.4 로 가운데에 가까워져
                    // 오른쪽은 바깥(+x)에 선다: 안쪽에 서면 줄 선 손님 자리(QueueSpot x 0.78)와 겹친다
                    float inner = 0.40f;
                    return new Spot { zone = 4 + side, stand = new Vector3(c.x + inner + Random.Range(-0.08f, 0.08f), 0, z - 0.50f), item = new Vector3(x, StoreLayout.EndCapTiers[lv], z) };
                }
            }
        }
        return null;
    }

    // nearChance: 먼 곳에 들를 수 있어도 행사 매대에 있으면 거기서 집을 확률
    Spot SpotFor(string id, string key, bool far, int prefer, float nearChance = 0.35f)
    {
        float ff = StoreLayout.FridgeFrontX, z0 = StoreLayout.FridgeCenter.z - StoreLayout.FridgeLength / 2f + 0.1f;
        string[][] doors =
        {
            new[] { "cn_be1", "cn_be2" }, new[] { "bt_soj", "bt_mak", "cn_be1" }, new[] { "ct_mil", "ct_ban", "ct_str" },
            new[] { "cn_cof", "cn_lat", "ct_ban" }, new[] { "pt_col", "pt_cid", "cn_ora", "cn_gra" }, new[] { "pt_wat", "pt_bar", "pt_gre", "pt_pea" },
        };
        if (id == "parcel") return new Spot { zone = 3 };
        if (id == "cigarette") return null;                     // 점원이 뒤에서 꺼내 준다
        if (!far || Random.value < nearChance || prefer >= 4)
        {
            var end = EndSpot(key, prefer);
            if (end != null) return end;
        }
        if (id == "cheese" || id == "tofu" || id == "kimchi") return FridgeSpot(2, 1, ff, z0);
        if (id == "newspaper")
        {
            var m = StoreLayout.MagazineRack;
            return new Spot { zone = -1, stand = new Vector3(m.x + 0.15f, 0, m.z - 0.78f), item = new Vector3(m.x, 0.80f, m.z - 0.2f) };
        }
        if (key != null)
            for (int d = 0; d < doors.Length; d++)
                for (int i = 0; i < doors[d].Length; i++)
                    if (doors[d][i] == key) return FridgeSpot(d, i, ff, z0);
        if (id == "banana" || (key != null && (key.StartsWith("tr_") || key.StartsWith("gb_") || key.StartsWith("lb_") || key.StartsWith("br_") || key.StartsWith("sw_"))))
        {
            float z = 1.95f + Random.Range(-0.2f, 0.2f);
            bool top = key != null && key.StartsWith("tr_");
            return new Spot { zone = -1, stand = new Vector3(-4.95f, 0, z + 0.12f), item = new Vector3(top ? -5.58f : -5.52f, top ? 1.31f : 1.02f, z) };
        }
        if (key != null && key.StartsWith("gm_"))
            return new Spot { zone = 2, stand = new Vector3(StoreLayout.CounterRack.x + 0.08f, 0, 1.50f), item = new Vector3(StoreLayout.CounterRack.x + Random.Range(-0.25f, 0.1f), 0.79f, 0.80f) };
        // 곤돌라 면 앞: 상품은 면에서 0.08m 앞, 서는 자리는 0.58m 앞 (12-14 곤돌라 4줄: 면의 x 는 StoreLayout 에서 잰다)
        float at = Random.Range(3.40f, 4.2f);
        if (key != null && (key.StartsWith("cup_") || key.StartsWith("bowl_")))
            return FaceSpot(-1, 1, -1, at, ShelfTop);                                   // 왼쪽 안쪽 곤돌라(C1)의 안쪽 왼쪽 통로 면
        if (key != null && key.StartsWith("rb_"))
            return FaceSpot(-1, 3, -1, at + 0.3f, Random.value < 0.35f ? 0.424f : 0.733f);   // 봉지라면: 왼쪽 바깥 곤돌라(C3)의 벽 쪽 면 (맨 위 칸은 컵라면)
        if (key != null && key.StartsWith("sn_"))
            return FaceSpot(0, 1, 1, at + 0.4f, Random.value < 0.35f ? 0.424f : ShelfTop);   // 가운데 통로 면. 아래 칸 것을 쪼그려 앉아 집기도 한다
        if (key != null && (key == "bx_cho" || key == "bg_can" || key == "bg_jel"))
            return FaceSpot(0, 2, -1, at + 0.4f, ShelfTop);
        // 생활용품·안주·약: 오른쪽 안쪽 곤돌라(C2)의 바깥쪽 면
        return FaceSpot(1, 2, 1, at, Random.value < 0.3f ? 0.733f : ShelfTop);
    }

    // 진열대 shelf 의 f 쪽 면(+1 = +x) 앞에서 집는 자리
    static Spot FaceSpot(int zone, int shelf, int f, float z, float y)
    {
        float face = StoreLayout.ShelfCenters[shelf].x + f * StoreLayout.ShelfDepths[shelf] / 2f;
        return new Spot { zone = zone, stand = new Vector3(face + f * 0.58f, 0, z), item = new Vector3(face + f * 0.08f, y, z) };
    }

    static Spot FridgeSpot(int door, int kind, float ff, float z0)
    {
        float a = z0 + FridgeDoorWidth * door, b = a + FridgeDoorWidth;
        int count = door == 0 ? 2 : door <= 3 ? 3 : 4;
        var rows = new List<int>();
        foreach (int l in new[] { 3, 2, 4, 5, 1 }) if (l % count == kind) rows.Add(l);
        int lv = rows.Count > 1 && Random.value < 0.4f ? rows[1] : rows.Count > 0 ? rows[0] : 3;   // 눈높이, 가끔 위·아래 칸
        return new Spot { zone = 1, door = door, stand = new Vector3(ff - 0.74f, 0, b + 0.02f), item = new Vector3(ff + 0.11f, 0.220f + lv * 0.292f, b - 0.24f) };
    }

    // ------------------------------------------------------------ 물건 만들기

    List<Goods> MakeGoods(Item[] items)
    {
        var list = new List<Goods>();
        if (items == null) return list;
        int kinds = 0;
        foreach (var it in items) if (it.id != "cigarette") kinds++;
        // 먼 곳(냉장고·옆 통로)에는 많아야 한 번만 들른다. 나머지는 가까운 행사 매대나 가운데 통로에서.
        // 1~4일차는 여러 개를 살수록 먼 곳에 덜 간다 (PLAN_POLISH 3-4)
        bool far = Random.value < (QuickShopping ? (kinds <= 1 ? 0.2f : 0.08f) : (kinds <= 1 ? 0.45f : 0.28f));
        float nearChance = QuickShopping ? Mathf.Min(0.88f, 0.55f + 0.15f * kinds) : 0.35f;
        int prefer = -1;
        foreach (var it in items)
        {
            if (it.id == "cigarette") continue;
            string key = GoodsKey(it.id, it.name);
            var spot = SpotFor(it.id, key, far, prefer, nearChance);
            if (spot == null) continue;
            if (spot.zone == 1 || spot.zone == -1) far = false;
            if (spot.zone >= 4) prefer = spot.zone;                       // 한 매대에서 다 집는다
            for (int q = 0; q < Mathf.Min(it.qty, 3); q++)
                list.Add(new Goods { id = it.id, name = it.name, key = key, spot = q == 0 ? spot : new Spot { zone = spot.zone, door = spot.door, stand = spot.stand, item = spot.item + (spot.zone >= 4 ? new Vector3(0.05f, 0, 0) : new Vector3(0, 0, 0.05f)) * q } });
        }
        foreach (var g in list) Measure(g);
        return list;
    }

    static void Measure(Goods g)
    {
        var prefab = g.key != null && !OwnShape(g.id) ? Resources.Load<GameObject>("Goods/" + g.key) : null;
        if (prefab != null) { g.size = prefab.GetComponent<MeshFilter>().sharedMesh.bounds.size; return; }
        Color c;
        PlainBox(g.id, out g.size, out c);
    }

    // 같은 물건 둘은 한 손에 함께 쥐기도 한다 (캔·삼각김밥·껌처럼 작은 것)
    static List<Unit> Units(List<Goods> list)
    {
        var units = new List<Unit>();
        foreach (var g in list)
        {
            var last = units.Count > 0 ? units[units.Count - 1] : null;
            bool pair = list.Count >= HugFrom && last != null && last.goods.Count == 1 && last.First.id == g.id && last.First.name == g.name && g.r < 0.036f && g.size.x < 0.12f && g.spot.zone != 3;
            if (pair && Random.value < 0.8f) last.goods.Add(g);
            else { var u = new Unit(); u.goods.Add(g); units.Add(u); }
        }
        return units;
    }

    // 물건의 실물을 만든다 (집는 순간, 또는 계산대에 바로 놓을 때)
    void Spawn(Goods g, Transform parent, Transform owner)
    {
        var prefab = g.key != null && !OwnShape(g.id) ? Resources.Load<GameObject>("Goods/" + g.key) : null;
        if (prefab != null)
        {
            g.t = Instantiate(prefab, parent, false).transform;
            g.size = g.t.GetComponent<MeshFilter>().sharedMesh.bounds.size;
        }
        else
        {
            Color color;
            PlainBox(g.id, out g.size, out color);
            g.t = new GameObject("Item_" + g.id).transform;
            g.t.SetParent(parent, false);
            if (!PlainDress(g.t, g.id, g.size))   // 소금·고무장갑·진통제 … (StoreWorld.PlainGoods.cs)
            {
                var body = new GameObject("Body").transform;   // 눕혀 놓을 때 이 조각만 돌린다 (LayFlat)
                body.SetParent(g.t, false);
                SoftBox(body, g.size, color);
                if (g.id == "parcel") ParcelDress(body, g.size);   // 테이프와 송장 (StoreWorld.Props.cs)
                if (g.id == "newspaper") NewsDress(body, g.size);  // 1면 (제호·머리기사)
            }
        }
        // 들고 있는 동안은 손님과 똑같이: 그림자 없는 손님의 물건만 그림자를 드리우거나 CCTV 에 물건만 떠다니지 않게
        if (owner != null) WearLook(owner, g);
    }

    static void WearLook(Transform owner, Goods g)
    {
        var body = owner.GetComponentInChildren<SkinnedMeshRenderer>();
        if (body == null) return;
        foreach (var r in g.t.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = body.shadowCastingMode;
            r.gameObject.layer = body.gameObject.layer;
        }
    }

    // 진열대 상품이 아닌 물건의 크기 (포장 그림은 StoreWorld.PlainGoods.cs). 색은 그림을 못 읽었을 때의 민무늬 상자
    static void PlainBox(string id, out Vector3 size, out Color color)
    {
        switch (id)
        {
            case "parcel": size = new Vector3(0.27f, 0.17f, 0.20f); color = new Color(0.62f, 0.46f, 0.30f); return;
            case "painkiller": size = new Vector3(0.10f, 0.055f, 0.03f); color = new Color(0.88f, 0.90f, 0.92f); return;
            case "bandage": size = new Vector3(0.085f, 0.06f, 0.025f); color = new Color(0.90f, 0.78f, 0.60f); return;
            case "pas": size = new Vector3(0.10f, 0.14f, 0.012f); color = new Color(0.35f, 0.60f, 0.45f); return;
            case "lighter": size = new Vector3(0.024f, 0.08f, 0.012f); color = new Color(0.75f, 0.16f, 0.14f); return;
            case "match": size = new Vector3(0.055f, 0.036f, 0.016f); color = new Color(0.70f, 0.20f, 0.15f); return;
            case "lipbalm": size = new Vector3(0.018f, 0.068f, 0.018f); color = new Color(0.85f, 0.50f, 0.55f); return;
            case "candle": size = new Vector3(0.05f, 0.16f, 0.05f); color = new Color(0.93f, 0.90f, 0.82f); return;
            case "umbrella": size = new Vector3(0.045f, 0.55f, 0.045f); color = new Color(0.80f, 0.86f, 0.90f); return;
            case "newspaper": size = new Vector3(0.20f, 0.27f, 0.012f); color = new Color(0.78f, 0.77f, 0.74f); return;
            case "wine": size = new Vector3(0.074f, 0.30f, 0.074f); color = new Color(0.12f, 0.06f, 0.08f); return;
            case "gloves": size = new Vector3(0.14f, 0.22f, 0.025f); color = new Color(0.85f, 0.35f, 0.45f); return;
            case "salt": size = new Vector3(0.12f, 0.17f, 0.05f); color = new Color(0.86f, 0.88f, 0.92f); return;
            case "banana": size = new Vector3(0.16f, 0.06f, 0.06f); color = new Color(0.90f, 0.78f, 0.25f); return;
            case "kimchi": size = new Vector3(0.13f, 0.11f, 0.09f); color = new Color(0.72f, 0.22f, 0.12f); return;
            case "tofu": size = new Vector3(0.13f, 0.05f, 0.09f); color = new Color(0.92f, 0.90f, 0.84f); return;
            case "cheese": size = new Vector3(0.10f, 0.10f, 0.025f); color = new Color(0.92f, 0.75f, 0.28f); return;
            case "cattreat": size = new Vector3(0.10f, 0.16f, 0.015f); color = new Color(0.55f, 0.35f, 0.60f); return;
            case "cigarette": size = new Vector3(0.056f, 0.088f, 0.024f); color = new Color(0.85f, 0.85f, 0.88f); return;
        }
        var rng = new System.Random(id.GetHashCode());
        size = new Vector3(0.09f, 0.10f, 0.05f);
        color = Color.HSVToRGB((float)rng.NextDouble(), 0.25f, 0.8f);
    }

    // ------------------------------------------------------------ 고르러 다니기

    // 문을 들어선 뒤 물건이 있는 곳을 돌며 집고, 계산대 앞으로 온다. (계산대 자리까지는 Enter 가 걷게 한다)
    IEnumerator Shop(GameObject c, List<Goods> list, float speed, float jog)
    {
        var w = c.GetComponentInChildren<ProceduralWalk>();
        var t = c.transform;
        var habit = HabitFor(t);
        speed = Mathf.Min(2.2f, Mathf.Max(speed, 1.45f) * (QuickShopping ? 1.36f : 1.28f));   // 살 것을 알고 온 손님: 기다림이 길어지지 않게 조금 서두른다 (1~4일차는 더)
        if (QuickShopping)   // 1~4일차: 덜 살펴보고 덜 망설인다. 여럿을 사는 손님은 손도 빠르다 (PLAN_POLISH 3-4)
        {
            habit.inspect *= 0.4f;
            habit.hesitate *= 0.4f;
            habit.tempo = Mathf.Max(habit.tempo, list.Count >= 2 ? 1.25f : 1.15f);
        }
        w.handTempo = habit.tempo;
        w.cradleLeft = !habit.left;
        w.elbowOut = Mathf.Lerp(0.25f, 0.8f, Random.value);

        var units = Units(list);
        int total = list.Count, taken = 0;   // 물건 수: 셋 이상이면 모두 팔에 안는다 (HugFrom). 하나·둘은 손에 든다
        // 같은 자리끼리 묶는다
        var stops = new List<List<Unit>>();
        foreach (var u in units)
        {
            if (u.First.spot.zone == 3) { taken += u.goods.Count; continue; }      // 이미 들고 왔다
            var found = stops.Find(s => (s[0].First.spot.stand - u.First.spot.stand).sqrMagnitude < 0.04f || (s[0].First.spot.zone == u.First.spot.zone && u.First.spot.zone >= 4));
            if (found != null) found.Add(u); else stops.Add(new List<Unit> { u });
        }
        bool left = stops.Exists(s => s[0].First.spot.zone == -1), right = stops.Exists(s => s[0].First.spot.zone == 1);
        float front = StoreLayout.FrontZ;
        int first = 0;                                               // 문에서 먼저 가는 옆 통로
        if (left || right)
        {
            float lz = -9f, rz = -9f;
            foreach (var s in stops) { if (s[0].First.spot.zone == -1) lz = Mathf.Max(lz, s[0].First.spot.stand.z); if (s[0].First.spot.zone == 1) rz = Mathf.Max(rz, s[0].First.spot.stand.z); }
            first = lz > rz ? -1 : 1;
            if (Mathf.Max(lz, rz) < 5.0f) first = 0;                 // 계산대에 가까우면 가운데로 들어와 아래쪽에서 들어간다
        }
        var order = new List<List<Unit>>();
        System.Comparison<List<Unit>> far = (a, b) => b[0].First.spot.stand.z.CompareTo(a[0].First.spot.stand.z), near = (a, b) => a[0].First.spot.stand.z.CompareTo(b[0].First.spot.stand.z);
        System.Action<int, System.Comparison<List<Unit>>> add = (zone, by) =>
        {
            var l = stops.FindAll(s => s[0].First.spot.zone == zone);
            l.Sort(by);
            order.AddRange(l);
        };
        if (first != 0) { add(first, far); add(0, near); add(first > 0 ? 5 : 4, near); add(first > 0 ? 4 : 5, near); add(-first, near); }
        else
        {
            add(0, far);
            if (right) { add(1, near); add(5, near); add(4, near); add(-1, near); }
            else if (left) { add(5, near); add(-1, near); add(4, near); }
            else if (Random.value < 0.5f) { add(5, near); add(4, near); }
            else { add(4, near); add(5, near); }
        }
        add(2, near);

        int zoneNow = 0;                                             // 지금 있는 통로 (4·5·2 는 진열대와 계산대 사이 길)
        bool top = true;                                             // 문 쪽에 있다
        for (int i = 0; i < order.Count; i++)
        {
            var spot = order[i][0].First.spot;
            float pace = jog > 0f && i == 0 ? jog : speed;
            bool cross = InCross(spot.zone);
            if (top && i == 0 && (first != 0 || cross))
            {
                if (cross)
                {
                    // 가운데 통로를 비스듬히 내려온다. 자기 몸이 발자국을 가리지 않게 옆으로 휘어서 (R05·R08 단서)
                    float bow = Random.value < 0.75f ? -1f : 1f;
                    // 12-14 곤돌라 4줄: 행사 매대가 가운데 통로 바로 옆(x ±1.4)이라 비스듬히 곧장 가면 곤돌라 모서리를 스친다. 늘 가운데(0, 2.5)를 거친다
                    bool over = true;
                    yield return Walk(t, new Vector3(bow * Random.Range(0.62f, 0.80f), 0, Random.Range(3.5f, 4.4f)), pace, false, over ? new Vector3(0f, 0, 2.5f) : spot.stand);   // 가운데 통로 반 너비 1.1m 안
                    if (Gone(c)) yield break;
                    if (over) { yield return Walk(t, new Vector3(0f, 0, 2.5f), speed, false, spot.stand); if (Gone(c)) yield break; }
                }
                else
                {
                    // 곤돌라 줄 위(출입문 쪽 끝과 냉동고 사이)를 가로질러 그 통로로 들어간다 (12-14: 유리 앞 길로 돌면 신문 진열대·냉동고에 걸린다)
                    var top0 = new Vector3(first * 0.6f, 0, StoreLayout.ShelfTopLaneZ);
                    var turn = new Vector3(StoreLayout.AisleAt(spot.stand.x), 0, StoreLayout.ShelfTopLaneZ);
                    yield return Walk(t, top0, pace, false, turn);
                    if (Gone(c)) yield break;
                    yield return Walk(t, turn, pace, false, spot.stand);
                }
            }
            else if ((spot.zone != zoneNow && !(InCross(zoneNow) && cross))
                     || (!top && (spot.zone == 1 || spot.zone == -1) && StoreLayout.AisleAt(spot.stand.x) != StoreLayout.AisleAt(t.position.x)))   // 같은 쪽 다른 통로 (곤돌라 4줄)
            {
                // 다른 통로로: 진열대와 계산대 사이 길로 돌아간다
                float fromX = zoneNow == 0 ? Mathf.Clamp(t.position.x, -0.7f, 0.7f) : StoreLayout.AisleAt(t.position.x);
                float toX = spot.zone == 0 ? Mathf.Clamp(spot.stand.x, -0.7f, 0.7f) : StoreLayout.AisleAt(spot.stand.x);
                var to = new Vector3(toX, 0, CrossZ);
                if (!InCross(zoneNow)) { yield return Walk(t, new Vector3(fromX, 0, CrossZ), speed, false, cross ? spot.stand : to); if (Gone(c)) yield break; }
                if (!cross) yield return Walk(t, to, speed, false, spot.stand);
            }
            if (Gone(c)) yield break;
            zoneNow = spot.zone;
            top = false;
            yield return Walk(t, spot.stand, i == 0 ? Mathf.Min(pace, 2.3f) : speed, false);
            if (Gone(c)) yield break;
            yield return Pick(c, w, order[i], taken, total, habit);
            if (Gone(c)) yield break;
            foreach (var u in order[i]) taken += u.goods.Count;
        }
        w.crouch = 0f;
        var at = counterSpot.position;   // 이어서 계산대로 간다 (Enter)
        // 계산대로: 옆 통로에서는 마지막 발자국이 계산대나 관찰 패널에 가리지 않게 가운데로 나와서 온다
        if (zoneNow == 1 || zoneNow == -1)
        {
            var mid = zoneNow < 0 ? new Vector3(-0.75f, 0, 2.42f) : new Vector3(0.6f, 0, 2.42f);   // 곤돌라 끝 행사 매대(z 2.7~3.0) 앞을 몸 하나 띄우고
            yield return Walk(t, new Vector3(StoreLayout.AisleAt(t.position.x), 0, CrossZ + 0.1f), speed, false, mid);
            if (Gone(c)) yield break;
            if (zoneNow < 0) yield return Walk(t, mid, speed, false, at);
            else
            {
                var last = new Vector3(-0.6f, 0, 2.95f);
                yield return Walk(t, mid, speed, false, last);
                if (Gone(c)) yield break;
                yield return Walk(t, last, speed, false, at);
            }
        }
        else if (zoneNow == 0 && order.Count > 0)
            yield return Walk(t, new Vector3(-0.75f, 0, 2.9f), speed, false, at);
    }

    static bool InCross(int zone) { return zone >= 4 || zone == 2; }

    bool Gone(GameObject c) { return c == null || (c != customer && c != queued); }   // 계산대 손님도 줄 선 손님도 아니게 됐다

    // ------------------------------------------------------------ 집기

    // 한 자리에서: (냉장고면 문을 열고) 묶음마다 제 버릇대로 집는다.
    IEnumerator Pick(GameObject c, ProceduralWalk w, List<Unit> units, int taken, int total, Habit habit)
    {
        var t = c.transform;
        var spot = units[0].First.spot;
        var face = spot.door >= 0 ? new Vector3(spot.item.x, 0, spot.item.z + 0.12f) : spot.item;
        w.lookAt = spot.item + Vector3.up * Random.Range(-0.25f, 0.15f) + new Vector3(0, 0, Random.Range(-0.2f, 0.2f));
        var turn = StartCoroutine(FaceSlow(t, face));
        // 몸이 어느 정도 돌면 손이 먼저 나간다
        for (float s = 0f; s < 0.8f && !Gone(c) && AngleTo(t, face) > 40f; s += Time.deltaTime) yield return null;
        if (Gone(c)) yield break;
        if (Random.value < 0.4f / habit.tempo) yield return new WaitForSeconds(Random.Range(0.08f, 0.35f));      // 무엇을 살지 본다
        if (Gone(c)) yield break;

        if (spot.door >= 0)
        {
            bool hand = PickHand(w, taken, total, habit);
            yield return Reach(w, hand, DoorHandle(spot.door), 0.40f, 0.10f);
            if (Gone(c)) yield break;
            if (fridgeDoor != null) Mix.At(fridgeDoor, new Vector3(StoreLayout.FridgeFrontX, 1.2f, spot.item.z), 0.5f);
            doorWant[spot.door] = 56f;
            for (float s = 0f; s < 0.40f; s += Time.deltaTime)
            {
                w.Reach(hand, DoorHandle(spot.door), 0.05f);
                yield return null;
                if (Gone(c)) { doorWant[spot.door] = 0f; yield break; }
            }
            Rest(w, hand);
            if (turn != null) StopCoroutine(turn);
            yield return Walk(t, new Vector3(StoreLayout.FridgeFrontX - 0.46f, 0, spot.stand.z - 0.06f), 1.3f, false);
            if (Gone(c)) { doorWant[spot.door] = 0f; yield break; }
            turn = StartCoroutine(FaceSlow(t, spot.item));
        }

        foreach (var u in units)
        {
            if (Gone(c)) yield break;
            yield return Grab(c, w, u, taken, total, total >= HugFrom, habit);
            taken += u.goods.Count;
        }
        if (turn != null) StopCoroutine(turn);
        if (Gone(c)) yield break;
        SetSpeed(t, 0f);
        w.crouch = 0f;
        w.lookAt = null;
        if (spot.door >= 0)
        {
            doorWant[spot.door] = 0f;                                    // 놓으면 스스로 닫힌다
            yield return Walk(t, new Vector3(StoreLayout.FridgeFrontX - 1.0f, 0, spot.stand.z - 0.05f), 1.6f, false);   // 12-14: 냉장고 앞 통로 1.46m (오른쪽 바깥 곤돌라 면 x 3.8)
        }
    }

    static float AngleTo(Transform t, Vector3 p)
    {
        var d = p - t.position;
        d.y = 0;
        return d.sqrMagnitude < 1e-5f ? 0f : Vector3.Angle(t.forward, d);
    }

    // 묶음 하나를 집는다
    IEnumerator Grab(GameObject c, ProceduralWalk w, Unit u, int taken, int total, bool cradle, Habit habit)
    {
        var t = c.transform;
        var g = u.First;
        var at = g.spot.item;
        bool hand = PickHand(w, taken, total, habit);
        bool both = !cradle && total == 1 && (u.Big || (u.goods.Count == 1 && Random.value < habit.twoHands && g.size.x > 0.06f));
        bool topGrip = !both && (g.h < 0.075f || (g.key != null && g.key.StartsWith("tr_") && Random.value < 0.6f));
        w.GripFrom(hand, topGrip);
        // 낮은 칸은 쪼그려 앉는다
        float low = Mathf.InverseLerp(0.85f, 0.35f, at.y + g.h * 0.5f);
        w.crouch = low > 0.05f ? Mathf.Lerp(0.35f, 1f, low) : 0f;
        if (w.crouch > 0.5f) yield return new WaitForSeconds(0.14f);
        var mid = at + Vector3.up * (topGrip ? g.h * 0.85f : Mathf.Min(g.h * 0.5f, 0.12f));
        w.lookAt = at + Vector3.up * 0.08f;

        // 망설임: 옆의 것을 건드렸다가 고쳐 집는다
        if (Random.value < habit.hesitate)
        {
            float off = Random.value < 0.5f ? 0.15f : -0.15f;
            yield return Reach(w, hand, mid + (Mathf.Abs(t.forward.x) > 0.7f ? new Vector3(0, 0, off) : new Vector3(off, 0, 0)), 0.36f, 0.11f);
            if (Gone(c)) yield break;
            yield return new WaitForSeconds(Random.Range(0.05f, 0.2f));
        }
        // 안쪽 줄: 더 깊이 뻗고 다른 손은 선반을 짚는다
        bool deep = !both && taken == 0 && Random.value < habit.deep;
        if (deep) w.Reach(!hand, mid - Vector3.up * 0.06f + t.right * (hand ? 0.22f : -0.22f) - t.forward * 0.03f, 0.16f);
        foreach (var x in u.goods) { Spawn(x, null, t); x.t.gameObject.SetActive(false); }

        if (both)
        {
            float half = g.size.x * 0.5f;
            for (float s = 0f; s < 0.55f / habit.tempo; s += Time.deltaTime)
            {
                if (Gone(c)) { DestroyUnit(u); yield break; }
                w.ReachBoth(mid, half + 0.012f, 0.11f);
                yield return null;
                if (s > 0.18f && (w.BothPalm - mid).magnitude < 0.045f) break;
            }
            if (Gone(c)) { DestroyUnit(u); yield break; }
            g.t.gameObject.SetActive(true);
            Track(t, g);
            w.GripBoth(g.t, g.h, half, Quaternion.identity);
            yield return new WaitForSeconds(0.22f);
            if (!Gone(c)) w.crouch = 0f;
            yield break;
        }

        yield return Reach(w, hand, deep ? mid + t.forward * 0.08f : mid, 0.55f / habit.tempo, 0.105f);
        if (Gone(c)) { DestroyUnit(u); yield break; }
        g.t.gameObject.SetActive(true);
        Track(t, g);
        GripGoods(w, hand, g, topGrip);
        if (u.goods.Count > 1)
        {
            u.goods[1].t.gameObject.SetActive(true);
            Track(t, u.goods[1]);
            // 둘이 서로 파고들지 않게 나란히 (둘째는 비스듬히 놓여 네모난 갑은 더 벌려야 한다, ProceduralWalk.Place)
            bool boxy = g.key != null && (g.key.StartsWith("ct_") || g.key.StartsWith("bx_"));
            w.GripExtra(hand, u.goods[1].t, Mathf.Max(0.04f, g.r * (boxy ? 2.7f : 2.2f)));
        }
        yield return new WaitForSeconds(0.09f / habit.tempo);                // 쥔다
        if (Gone(c)) yield break;
        w.crouch = 0f;
        if (deep) w.SetPose(!hand, w.ItemIn(!hand) != null ? ProceduralWalk.Pose.Front : ProceduralWalk.Pose.Free, 0.2f);
        // 뒤로 빼낸다: 먼저 곧장 앞으로 꺼내고, 칸을 벗어난 다음에 올린다 (바로 올리면 윗선반과 옆 상품을 뚫고 나왔다, 12-13)
        yield return Reach(w, hand, mid - t.forward * (0.10f + g.r) + Vector3.up * 0.012f, 0.16f / habit.tempo, 0.06f);
        if (Gone(c)) yield break;
        yield return Reach(w, hand, Vector3.Lerp(mid, t.position + Vector3.up * 1.12f, 0.34f) + Vector3.up * 0.04f, 0.20f / habit.tempo, 0.09f);
        if (Gone(c)) yield break;

        // 살펴보기: 얼굴 앞에서 돌려 본다 (날짜·값)
        if (!topGrip && u.goods.Count == 1 && Random.value < habit.inspect)
        {
            w.SetPose(hand, ProceduralWalk.Pose.Face, 0.14f);
            float dur = Random.Range(0.55f, 0.95f);
            for (float s = 0f; s < dur; s += Time.deltaTime)
            {
                if (Gone(c)) yield break;
                w.lookAt = g.t.position + Vector3.up * g.h * 0.5f;
                w.Turn(hand, Quaternion.Euler(-14f, 180f + Mathf.Sin(s / dur * Mathf.PI) * 55f, 0));
                yield return null;
            }
            w.Turn(hand, Quaternion.identity);
        }

        // 팔이 다 찼으면 마지막 것은 쥔 손에 그대로 든다
        if (cradle && taken + u.goods.Count >= total && u.goods.Count == 1 && w.CradleFull(g.size)) cradle = false;
        if (cradle)
        {
            // 여럿이면 모두 다른 팔에 안는다: 쥔 손이 팔 안쪽으로 가져가 놓는다
            w.SetPose(w.cradleLeft, ProceduralWalk.Pose.Cradle);
            yield return Reach(w, hand, w.CradleMouth(), 0.30f / habit.tempo, 0.09f);
            if (Gone(c)) yield break;
            var extra = w.ReleaseExtra(hand);
            w.Release(hand);
            w.Cradle(g.t, g.size, Quaternion.identity);
            if (extra != null && u.goods.Count > 1) w.Cradle(extra, u.goods[1].size, Quaternion.identity);
            w.GripFrom(hand, false);
            FreeHand(w, hand, 0.2f);
        }
        else
        {
            // 하나·둘(둘이면 한 손에 하나씩), 또는 팔이 다 차서 남은 것: 그냥 손에 든다 (작은 것은 팔을 내리고, 큰 것이나 버릇이면 팔꿈치를 굽혀 앞에)
            w.GripFrom(hand, false);
            bool small = g.r < 0.05f && g.h < 0.24f;
            bool beside = w.Cradled > 0 && hand != w.cradleLeft || w.HangIn(hand) != null;   // 다른 팔에 안은 것이 있으면 몸 옆에 (X자로 엇갈리지 않게, PLAN_POLISH 4-1). 소품을 늘어뜨린 손도 (앞으로 들면 상자가 걷는 다리를 뚫는다, 12-13)
            w.SetPose(hand, beside || (habit.carry != 0 && small) ? ProceduralWalk.Pose.Free : ProceduralWalk.Pose.Front, 0.18f);
        }
    }

    // 안지 않은 손: 든 것이 있으면 앞에, 없으면 걸음에 맞춰 흔든다.
    // 다른 팔에 안은 것이 있으면 든 것도 몸 옆에 내려 든다: 앞으로 들면 안은 팔과 X자로 엇갈렸다 (PLAN_POLISH 4-1)
    static void FreeHand(ProceduralWalk w, bool left, float settle)
    {
        bool front = w.ItemIn(left) != null && w.HangIn(left) == null && !(w.Cradled > 0 && left != w.cradleLeft);
        w.SetPose(left, front ? ProceduralWalk.Pose.Front : ProceduralWalk.Pose.Free, settle);
    }

    static void DestroyUnit(Unit u) { foreach (var g in u.goods) if (g.t != null) Destroy(g.t.gameObject); }

    // 물건 하나를 손에 쥔다 (12-12 사용자: "신문을 든 손님의 손이 신문을 뚫는다. 몸을 뚫는 경우를 모두 확인"). top: 위에서 집는다 (낮은 것)
    //   얇은 쪽을 손바닥에 댄다 (Goods.Turn).
    //   납작한 것·손가락이 끝까지 못 감싸는 긴 상자와 봉지(빵·소시지·과자·휴지): 손가락을 거의 펴서 옆면에 댄다. 굽힌 손가락 끝이
    //   손바닥보다 1cm 쯤 안쪽으로 들어오므로 그만큼 띄운다 (예전에는 말아 쥐어 손가락이 봉지 속으로 들어갔다)
    //   둥근 것(캔·병·우유갑): 겉을 따라 감싼다 (WrapCurl). 위에서 집은 것은 윗면이 손바닥에 닿게 (예전에는 높이의 35% 자리를 쥐어
    //   윗부분이 손바닥 속에 묻혔다), 손가락은 윗면에 얹는다
    // FlatCurl 이 음수인 까닭: 손 모델의 손가락이 기준 자세에서 이미 굽어 있어 0° 로는 손끝이 신문·봉지 속으로 들어갔다
    const float FlatCurl = -24f, FlatGap = 0.009f, TopCurl = 12f, WrapReach = 0.045f;
    void GripGoods(ProceduralWalk w, bool left, Goods g, bool top = false)
    {
        LayFlat(g, false, 0.12f);   // 눕혀 둔 것은 들면서 세운다
        float k = w.height / 1.7f, along = Mathf.Max(g.size.x, g.size.z) * 0.5f;   // 손가락이 감싸야 할 반 폭
        // 같은 손에 소품(숨구멍 상자·헬멧)을 늘어뜨리고 있으면 물건의 아래쪽을 쥔다: 가운데를 쥐면 병 밑동이 상자 속에 들어갔다 (12-13 봇)
        float h = w.HangIn(left) != null ? Mathf.Min(g.h, 0.09f) : g.h;
        if (top) w.Grip(left, g.t, h, g.h * 0.5f + 0.003f * k, Quaternion.identity, TopCurl);
        else if (g.Flat || along > WrapReach * k) w.Grip(left, g.t, h, g.r + FlatGap * k, g.Turn, FlatCurl);
        else w.Grip(left, g.t, h, g.r + 0.003f * k, g.Turn, WrapCurl(g.r));
    }

    // 둥근 것을 감싸는 손가락 굽힘. 손가락은 뿌리 마디·끝 마디 둘로 굽는데, 뿌리가 굵기만큼 다 굽으면 손가락이 물건 속으로
    // 파고든다 (계산대에서 병·우유갑 앞면에 손가락이 묻혀 보였다). 겉을 따라가도록 덜 굽힌다
    static float WrapCurl(float r) { return 0.65f * Mathf.Lerp(70f, 22f, Mathf.InverseLerp(0.010f, 0.075f, r)); }

    // 이만큼 이상 사면 모두 한 팔에 안는다. 하나·둘은 그냥 집어 손에 들고 온다 (둘이면 한 손에 하나씩)
    public const int HugFrom = 3;

    // 집는 손: 늘 쓰는 손 (true = 왼손). 둘이면 두 번째는 다른 손. 셋 이상이면 쓰는 손으로 집어 다른 팔에 안는다 (cradleLeft = 쓰지 않는 손).
    static bool HandFor(int taken, int total, Habit habit) { return total == 2 && taken >= 1 ? !habit.left : habit.left; }

    // 둘을 사는 손님: 빈손으로 집는다. 두 손이 다 비었으면 소품(헬멧·우산)을 들지 않은 손으로
    static bool PickHand(ProceduralWalk w, int taken, int total, Habit habit)
    {
        bool hand = HandFor(taken, total, habit);
        if (total != 2 || w == null) return hand;
        bool freeA = w.ItemIn(hand) == null, freeB = w.ItemIn(!hand) == null;
        if (!freeA && freeB) return !hand;
        if (freeA && freeB && w.HangIn(hand) != null && w.HangIn(!hand) == null) return !hand;
        return hand;
    }

    static void Rest(ProceduralWalk w, bool left)
    {
        if (left == w.cradleLeft && w.Cradled > 0) w.SetPose(left, ProceduralWalk.Pose.Cradle);
        else FreeHand(w, left, 0.2f);
    }

    // 손을 뻗어 닿을 때까지 (길어도 max 초)
    IEnumerator Reach(ProceduralWalk w, bool left, Vector3 at, float max, float settle)
    {
        for (float s = 0f; s < max; s += Time.deltaTime)
        {
            if (w == null) yield break;
            w.Reach(left, at, settle);
            yield return null;
            if (s > 0.12f && w != null && (w.Palm(left) - at).magnitude < 0.035f) yield break;
        }
    }

    void Track(Transform who, Goods g)
    {
        List<Goods> l;
        if (!carrying.TryGetValue(who, out l)) carrying[who] = l = new List<Goods>();
        if (!l.Contains(g)) l.Add(g);
        if (g.t.parent != who) g.t.SetParent(who, true);                 // 손님이 사라지면 든 물건도 사라진다
    }

    // 밖에서 들고 들어오는 물건 (택배)
    void BringIn(GameObject c, List<Goods> list)
    {
        var w = c.GetComponentInChildren<ProceduralWalk>();
        if (w == null) return;
        var habit = HabitFor(c.transform);
        w.cradleLeft = !habit.left;
        int taken = 0;
        foreach (var g in list)
        {
            if (g.spot.zone != 3) continue;
            Spawn(g, null, c.transform);
            Track(c.transform, g);
            if (list.Count == 1 && g.size.x > 0.17f) w.GripBoth(g.t, g.h, g.size.x * 0.5f, Quaternion.identity);
            else if (list.Count >= HugFrom) w.Cradle(g.t, g.size, Quaternion.identity);
            else
            {
                bool hand = HandFor(taken, list.Count, habit);
                GripGoods(w, hand, g);
                w.SetPose(hand, ProceduralWalk.Pose.Front);
            }
            taken++;
        }
    }

    // ------------------------------------------------------------ 냉장고 문

    void SetupFridgeDoors()
    {
        putDown = PutDownClip();
        var root = GameObject.Find("Store");
        if (root == null) return;
        foreach (var t in root.GetComponentsInChildren<Transform>())
        {
            int k;
            if (t.name.StartsWith("Fridge_Door_") && int.TryParse(t.name.Substring(12), out k)) { fridgeDoors[k] = t; doorWant[k] = doorNow[k] = 0f; }
        }
    }

    // 손잡이의 지금 자리
    Vector3 DoorHandle(int k)
    {
        Transform t;
        var local = new Vector3(-0.05f, 1.12f, FridgeDoorWidth - 0.07f);
        if (fridgeDoors.TryGetValue(k, out t)) return t.TransformPoint(local);
        return new Vector3(StoreLayout.FridgeFrontX, 0, StoreLayout.FridgeCenter.z - StoreLayout.FridgeLength / 2f + 0.1f + FridgeDoorWidth * k) + local;
    }

    void UpdateFridgeDoors()
    {
        foreach (var kv in fridgeDoors)
        {
            float want = doorWant[kv.Key], now = doorNow[kv.Key];
            if (Mathf.Abs(want - now) < 0.01f) continue;
            now = want > now ? Mathf.MoveTowards(now, want, 150f * Time.deltaTime) : Mathf.MoveTowards(now, want, (14f + now * 1.7f) * Time.deltaTime);
            doorNow[kv.Key] = now;
            kv.Value.localRotation = Quaternion.Euler(0, -now, 0);
        }
    }

    // 순찰 이상현상: 냉장고 문을 바로 연다 / 닫는다
    void SetFridgeDoor(int k, float angle)
    {
        Transform t;
        if (!fridgeDoors.TryGetValue(k, out t)) return;
        doorWant[k] = doorNow[k] = angle;
        t.localRotation = Quaternion.Euler(0, -angle, 0);
    }

    void ResetShopping()
    {
        carrying.Clear();
        bagFor.Clear();
        BagWanted = false;
        habits.Clear();
        onCounter.Clear();
        if (itemsAnchor != null) foreach (Transform t in itemsAnchor) Destroy(t.gameObject);
        foreach (var kv in fridgeDoors)
        {
            doorWant[kv.Key] = doorNow[kv.Key] = 0f;
            if (kv.Value != null) kv.Value.localRotation = Quaternion.identity;
        }
    }
}
