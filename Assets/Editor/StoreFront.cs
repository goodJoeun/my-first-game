using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 매장 앞 유리 (PLAN_POLISH 4-4): 투명한 판만 있어서 밖에서 보면 유리가 없는 것 같았다.
//  - 알루미늄 세로 창살: 유리를 칸으로 나눈다. 왼쪽 유리는 지켜보는 것들(StoreWorld.Watchers)이 서는 자리 앞(x -0.85~-4.2)을 비운다.
//  - 유리에 붙인 포스터 (Tools/story/outside_pics.py): 밖으로 인쇄면, 안에서는 종이 너머로 비친 뒤집힌 그림이 어둡게 보인다.
//    지켜보는 것들·창가에 선 미믹(StoreLayout.WindowSpot)·출입문 앞 형체를 가리지 않게 오른쪽 유리와 왼쪽 끝, 맨 위 띠에만.
//    이름이 Glass_ 로 시작해서 굽지 않고(StoreLighting) 조준 보조에는 '유리창'이다. 이상현상 '유리창 손자국'은 흰 손바닥이라 헷갈리지 않는다.
public static class StoreFront
{
    public static void Build(Transform store, Material frame)
    {
        float front = StoreLayout.FrontZ;
        foreach (float x in new[] { -4.75f, 2.6f, 4.4f })
            SceneBuilder.Box(store, "Front_Mullion", new Vector3(x, 1.45f, front + 0.05f), new Vector3(0.07f, 2.3f, 0.13f), frame);

        Poster(store, "Promo", new Vector3(2.05f, 1.0f, front), 0.52f, 0.715f);
        Poster(store, "Parcel", new Vector3(5.15f, 1.0f, front), 0.5f, 0.586f);
        Poster(store, "Job", new Vector3(-5.3f, 1.1f, front), 0.44f, 0.59f);
        Poster(store, "Open24", new Vector3(3.5f, 2.36f, front), 0.9f, 0.176f);

        // 문 옆 작은 스티커 (12-09). 지켜보는 것들이 문 오른쪽(x 1.1)에도 서므로 허리 아래와 맨 위 띠에만 붙인다.
        Poster(store, "S_Tobacco", new Vector3(1.22f, 2.36f, front), 0.30f, 0.17f);
        Poster(store, "S_NoMinor", new Vector3(1.12f, 0.80f, front), 0.30f, 0.20f);
        Poster(store, "S_Cctv", new Vector3(1.48f, 0.82f, front), 0.17f, 0.17f);
        Poster(store, "S_Card", new Vector3(1.20f, 0.56f, front), 0.30f, 0.10f);
        Poster(store, "S_Atm", new Vector3(1.50f, 0.58f, front), 0.17f, 0.17f);
        EatBar(store);
    }

    // 창가 취식대 (오른쪽 유리 안쪽, 창살 2.6~4.4 사이): 컵라면을 먹는 긴 선반과 둥근 의자 둘. 이름 Eat_* (조준 이름표 '취식대').
    static void EatBar(Transform store)
    {
        float front = StoreLayout.FrontZ, x0 = 2.72f, x1 = 4.28f, z = front - 0.20f;
        var t = new GameObject("Eat_Bar").transform;
        t.SetParent(store, false);
        var top = SceneBuilder.Mat("Eat_Top", new Color(0.86f, 0.85f, 0.82f), 0.55f);
        var steel = SceneBuilder.Mat("Fixture_Steel", new Color(0.62f, 0.64f, 0.66f), 0.62f);
        var seat = SceneBuilder.Mat("Eat_Seat", new Color(0.10f, 0.36f, 0.30f), 0.35f);
        SceneBuilder.Box(t, "Eat_Top", new Vector3((x0 + x1) / 2f, 1.0f, z), new Vector3(x1 - x0, 0.04f, 0.32f), top);
        foreach (float x in new[] { x0 + 0.06f, (x0 + x1) / 2f, x1 - 0.06f })
        {
            SceneBuilder.Box(t, "Eat_Leg", new Vector3(x, 0.64f, z + 0.11f), new Vector3(0.035f, 0.68f, 0.035f), steel);
            SceneBuilder.Box(t, "Eat_Bracket", new Vector3(x, 0.965f, z), new Vector3(0.03f, 0.03f, 0.28f), steel);
        }
        foreach (float x in new[] { 3.1f, 3.9f })
        {
            // 옆선은 아래에서 위로 적는다: 거꾸로 적으면 안팎이 뒤집혀, 바닥에 붙은 밑면이 위를 보고 바닥과 겹쳐 깜빡인다 (12-14)
            var s = new StoreShapes.Geo();
            StoreShapes.Lathe(s, StoreShapes.Prof(0.0f, 0.59f, 0.15f, 0.59f, 0.165f, 0.61f, 0.165f, 0.64f, 0.15f, 0.66f, 0.0f, 0.66f), 20);
            StoreShapes.Make(t, "Eat_Stool", s, seat, new Vector3(x, 0, z - 0.33f), Quaternion.identity);
            var l = new StoreShapes.Geo();
            StoreShapes.Lathe(l, StoreShapes.Prof(0.0f, 0.0f, 0.17f, 0.0f, 0.17f, 0.02f, 0.022f, 0.05f, 0.022f, 0.59f), 16);
            StoreShapes.Make(t, "Eat_Stool", l, steel, new Vector3(x, 0, z - 0.33f), Quaternion.identity);
        }
        // 선반 위: 나무젓가락 통, 냅킨, 누가 두고 간 빈 컵
        SceneBuilder.Box(t, "Eat_Sticks", new Vector3(x0 + 0.16f, 1.07f, z + 0.06f), new Vector3(0.09f, 0.10f, 0.09f), SceneBuilder.Mat("Eat_Tin", new Color(0.55f, 0.56f, 0.56f), 0.6f));
        SceneBuilder.Box(t, "Eat_Napkin", new Vector3(x0 + 0.32f, 1.045f, z + 0.07f), new Vector3(0.12f, 0.05f, 0.10f), SceneBuilder.Mat("Eat_Paper", new Color(0.9f, 0.9f, 0.87f), 0.1f));
        var cup = new StoreShapes.Geo();
        StoreShapes.Lathe(cup, StoreShapes.Prof(0.0f, 0.0f, 0.036f, 0.0f, 0.048f, 0.105f, 0.044f, 0.105f, 0.034f, 0.006f, 0.0f, 0.006f), 16);
        StoreShapes.Make(t, "Eat_Cup", cup, SceneBuilder.Mat("Eat_CupPaper", new Color(0.85f, 0.25f, 0.2f), 0.25f), new Vector3(3.75f, 1.02f, z - 0.02f), Quaternion.identity);
    }

    // 유리 바깥면(front+0.07)에 인쇄면, 안쪽면(front+0.03)에 비친 뒷면
    static void Poster(Transform store, string name, Vector3 at, float w, float h)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Outside/Poster_" + name + ".png");
        var outside = SceneBuilder.Mat("Glass_Poster_" + name, Color.white, 0.25f, new Color(0.22f, 0.22f, 0.22f));   // 매장 불빛이 뒤에서 비친다
        var inside = SceneBuilder.Mat("Glass_PosterBack_" + name, new Color(0.62f, 0.6f, 0.56f), 0.15f);
        if (tex != null)
        {
            outside.SetTexture("_BaseMap", tex);
            outside.SetTexture("_EmissionMap", tex);
            inside.SetTexture("_BaseMap", tex);
            EditorUtility.SetDirty(outside);
            EditorUtility.SetDirty(inside);
        }
        Quad(store, "Glass_Poster_" + name, new Vector3(at.x, at.y, at.z + 0.072f), Quaternion.Euler(0, 180f, 0), new Vector3(w, h, 1f), outside);
        Quad(store, "Glass_Poster_" + name, new Vector3(at.x, at.y, at.z + 0.028f), Quaternion.identity, new Vector3(-w, h, 1f), inside);   // 거울처럼 뒤집힌 뒷면
    }

    static void Quad(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material m)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        q.transform.SetPositionAndRotation(pos, rot);
        q.transform.localScale = scale;
        var r = q.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }
}
