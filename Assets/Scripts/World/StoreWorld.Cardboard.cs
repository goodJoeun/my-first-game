using System.Collections.Generic;
using UnityEngine;

// 골판지 상자 (물류 입고 상자·택배 더미 공용, 12-19).
// 예전에는 민색 정육면체에 흰 조각·검은 조각을 붙여 송장을 흉내 냈다 (점검: "민무늬 상자에 송장이 거친 픽셀로 보인다").
// 이제 면마다 그림 한 칸을 입힌다: 골판지 결, 테이프, 운송장, 취급 표시 (Tools/store/box_textures.py → Resources/Props/box_atlas).
// 그림은 숫자·영문 기호뿐이라 언어별로 따로 없다.
public partial class StoreWorld
{
    Material cardMat;
    readonly Dictionary<string, Mesh> cardMeshes = new Dictionary<string, Mesh>();

    // 그림 칸 (box_textures.py 의 순서)
    const int CardTapeBill = 0, CardTape = 1, CardMarks = 2, CardPlain = 3, CardTop = 4, CardTopBill = 5, CardTopBlack = 6, CardTapeBlack = 7,
              CardMarks2 = 8, CardTopBill2 = 9, CardTapeBill2 = 10, CardCreased = 11;

    Material CardMat()
    {
        if (cardMat == null)
        {
            cardMat = new Material(itemMaterial != null ? itemMaterial : customerMaterial);
            var tex = Resources.Load<Texture2D>("Props/box_atlas");
            cardMat.mainTexture = tex;
            if (cardMat.HasProperty("_BaseMap")) cardMat.SetTexture("_BaseMap", tex);
            cardMat.color = Color.white;
            if (cardMat.HasProperty("_BaseColor")) cardMat.SetColor("_BaseColor", Color.white);
            if (cardMat.HasProperty("_Smoothness")) cardMat.SetFloat("_Smoothness", 0.10f);
        }
        return cardMat;
    }

    // 상자 하나. center·size 는 parent 좌표. tapeAxis: 윗면 테이프가 달리는 가로축 (0 = x, 2 = z).
    // cells: { 테이프가 내려오는 면 +, 그 면 −, 옆면 +, 옆면 −, 윗면, 밑면 } 의 그림 칸.
    GameObject CardBox(Transform parent, Vector3 center, Vector3 size, int tapeAxis, int[] cells, Color tint)
    {
        string key = size.x.ToString("F3") + "," + size.y.ToString("F3") + "," + size.z.ToString("F3") + "," + tapeAxis + ":" + string.Join(",", cells);
        Mesh m;
        if (!cardMeshes.TryGetValue(key, out m) || m == null)
        {
            var b = new RoundMesh.Builder();
            RoundMesh.Box(b, Vector3.zero, size, 0.004f, 2, null, f => 0, (f, p) => CardUv(f, p, size, tapeAxis, cells), 10f);
            cardMeshes[key] = m = b.ToMesh("CardBox");
        }
        var go = new GameObject("CardBox");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var rend = go.AddComponent<MeshRenderer>();
        rend.sharedMaterial = CardMat();
        var block = new MaterialPropertyBlock();
        block.SetColor("_Color", tint);
        block.SetColor("_BaseColor", tint);
        rend.SetPropertyBlock(block);
        return go;
    }

    // 면 f (RoundMesh.Box: 축 = f / 2, 짝수가 + 쪽) 위의 점 → 그림 칸 안의 자리. 밖에서 볼 때 글이 뒤집히지 않게 가로를 맞춘다.
    static Vector2 CardUv(int f, Vector3 p, Vector3 size, int tapeAxis, int[] cells)
    {
        int a = f / 2;
        bool plus = f % 2 == 0;
        float u, v;
        int cell;
        if (a == 1)
        {
            int o = tapeAxis == 2 ? 0 : 2;
            cell = cells[plus ? 4 : 5];
            u = p[o] / size[o] + 0.5f;
            v = p[tapeAxis] / size[tapeAxis] + 0.5f;
        }
        else
        {
            int o = a == 0 ? 2 : 0;
            float s = (a == 0) == plus ? 1f : -1f;
            cell = cells[(a == tapeAxis ? 0 : 2) + (plus ? 0 : 1)];
            u = s * p[o] / size[o] + 0.5f;
            v = p.y / size.y + 0.5f;
        }
        const float cw = 512f / 2048f, ch = 340f / 1024f, pu = 2f / 512f, pv = 2f / 340f;
        u = Mathf.Lerp(pu, 1f - pu, Mathf.Clamp01(u));
        v = Mathf.Lerp(pv, 1f - pv, Mathf.Clamp01(v));
        return new Vector2((cell % 4 + u) * cw, 1f - (cell / 4 + 1f - v) * ch);
    }
}
