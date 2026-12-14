using UnityEngine;
using UnityEngine.Rendering;
using static StoreShapes;

// 문밖 파라솔 탁자 (오른쪽 앞 유리 앞, OutsideLayout.ParasolTable). 둥근 플라스틱 탁자, 맥주 회사 초록 파라솔, 의자 둘.
// 머무는 손님(취객, EventData.stay "parasol")이 매장 쪽을 보고 앉는다 (StoreWorld.Stay.cs). 계산대에서 앞 유리 너머로 보인다.
// 바깥 순찰의 '평소 모습'에 든다(수칙 R11). 이름 Parasol_* 은 조준 이름표 '파라솔 탁자'.
public static class StoreParasol
{
    public static void Build(Transform root, Transform props)
    {
        var at = OutsideLayout.ParasolTable;
        var set = new GameObject("Parasol").transform;
        set.SetParent(root, false);
        set.position = at;

        var white = SceneBuilder.Mat("Parasol_Plastic", new Color(0.86f, 0.86f, 0.83f), 0.35f);
        var green = SceneBuilder.Mat("Parasol_Canvas", new Color(0.10f, 0.36f, 0.20f), 0.2f);
        var rim = SceneBuilder.Mat("Parasol_Rim", new Color(0.88f, 0.86f, 0.78f), 0.2f);
        var pole = SceneBuilder.Mat("Parasol_Pole", new Color(0.55f, 0.56f, 0.57f), 0.55f);

        // 탁자: 둥근 상판(가장자리가 살짝 말림), 가운데 기둥, 무거운 받침
        var top = new Geo();
        Lathe(top, Prof(0.012f, 0.69f, 0.395f, 0.685f, 0.41f, 0.695f, 0.405f, 0.715f, 0.38f, 0.725f, 0.012f, 0.725f), 32);
        Make(set, "Parasol_TableTop", top, white, Vector3.zero, Quaternion.identity);
        var stem = new Geo();
        Lathe(stem, Prof(0.26f, 0.0f, 0.27f, 0.02f, 0.26f, 0.05f, 0.06f, 0.10f, 0.055f, 0.40f, 0.05f, 0.69f), 20);
        Make(set, "Parasol_TableBase", stem, white, Vector3.zero, Quaternion.identity);

        // 파라솔: 기둥과 두 겹(안·밖) 천, 흰 테두리 띠
        var shaft = new Geo();
        Lathe(shaft, Prof(0.018f, 0.0f, 0.018f, 2.40f, 0.0f, 2.42f), 12);
        Make(set, "Parasol_Pole", shaft, pole, Vector3.zero, Quaternion.identity);
        var outer = Prof(0.95f, 1.98f, 0.70f, 2.12f, 0.35f, 2.27f, 0.03f, 2.36f);
        var inner = new Vector2[outer.Length];
        for (int i = 0; i < outer.Length; i++) inner[i] = outer[outer.Length - 1 - i] - new Vector2(0, 0.006f);
        var canopy = new Geo();
        Lathe(canopy, outer, 8);   // 팔각 천
        Lathe(canopy, inner, 8);   // 밑에서 올려다볼 때
        var c = Make(set, "Parasol_Canopy", canopy, green, Vector3.zero, Quaternion.identity);
        var band = new Geo();
        Lathe(band, Prof(0.955f, 1.90f, 0.955f, 1.985f), 8);
        Lathe(band, Prof(0.95f, 1.985f, 0.95f, 1.90f), 8);
        Make(set, "Parasol_Valance", band, rim, Vector3.zero, Quaternion.identity);
        c.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.TwoSided;

        // 의자 둘: 하나는 매장을 보고(유리 반대편), 하나는 탁자 왼쪽에서 탁자를 본다. 모델의 앞은 yaw 0 에서 +z 다
        // (12-13: 앞을 -x 로 알고 놓아 둘 다 옆으로 앉아 있었다. 앉은 사람이 팔걸이를 뚫었다)
        StoreProps.Place(props, "plastic_monobloc_chair_01", "ParasolChair", OutsideLayout.ParasolSeat + new Vector3(0, 0, 0.13f), 180f);
        StoreProps.Place(props, "plastic_monobloc_chair_01", "ParasolChair", at + new Vector3(-0.68f, 0, 0.02f), 90f);

        // 걸어서 지나갈 수 없게 (순찰 걷기). 조준 보조는 이 상자로 '파라솔 탁자'를 잡는다.
        var col = new GameObject("Parasol_Bounds");
        col.transform.SetParent(set, false);
        col.transform.localPosition = new Vector3(-0.15f, 0.5f, 0.2f);
        col.AddComponent<BoxCollider>().size = new Vector3(1.55f, 1.0f, 1.35f);
    }
}
