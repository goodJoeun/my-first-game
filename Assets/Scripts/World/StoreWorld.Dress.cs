using System.Collections.Generic;
using UnityEngine;

// 관찰 글에 적힌 차림이 모델에 실제로 보이게 한다 (PLAN_REVIEW C6). 이벤트 JSON 의 appearance.dress 로 고른다.
//   stain / blood / zombie   손님별 덧칠 지도 Resources/Characters/{얼굴}_ov_{이름}.png (Tools/portraits/dress.py) 를 셰이더의 _OverMap 에 건다
//   wet                      머리카락과 어깨가 젖어 어둡고 번들거린다 (_Wet)
//   ghost                    머리부터 어깨·가슴까지 덮는 흰 천. 눈구멍 두 개.
// 같은 얼굴 모델을 여러 이벤트가 함께 쓰므로 재질은 건드리지 않고 손님마다 MaterialPropertyBlock 으로 켠다
// (눈 깜빡임도 같은 블록에 값을 더해 쓴다: ProceduralWalk.Blink).
public partial class StoreWorld
{
    static readonly Color SheetColor = new Color(0.80f, 0.80f, 0.78f), SheetHole = new Color(0.02f, 0.02f, 0.025f);

    void Dress(EventData e, GameObject model)
    {
        string dress = e != null && e.appearance != null ? e.appearance.dress : null;
        if (string.IsNullOrEmpty(dress) || model == null) return;
        if (dress == "ghost") { AddSheet(model.transform); return; }

        foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r.name != "Body" && r.name != "Hair") continue;
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            if (dress == "wet") block.SetFloat("_Wet", 1f);
            else if (r.name == "Body")
            {
                var over = Resources.Load<Texture2D>("Characters/" + e.appearance.face + "_ov_" + dress);
                if (over == null) { Debug.LogWarning("덧칠 지도가 없음: " + e.appearance.face + "_ov_" + dress); continue; }
                block.SetTexture("_OverMap", over);
                block.SetFloat("_Over", 1f);
            }
            r.SetPropertyBlock(block);
        }
    }

    // 유령 분장의 흰 천. 머리 위는 머리 뼈를, 어깨 아래는 가슴 뼈를 따라 고개를 돌려도 어깨 자락이 같이 돌지 않는다.
    // 자리는 FaceAnchor(눈높이의 머리 한가운데, 1.7m 어른 기준 m) 로 잰다.
    void AddSheet(Transform model)
    {
        Transform anchor = FindDeep(model, "FaceAnchor"), head = FindDeep(model, "Head"), chest = FindDeep(model, "Chest");
        if (anchor == null || head == null || chest == null) return;

        // (높이, 좌우 반지름, 앞뒤 반지름): 정수리에서 내려와 얼굴 앞에서 곧게 떨어지고 어깨에서 퍼진다
        var rings = new[]
        {
            new Vector3(0.178f, 0.015f, 0.015f), new Vector3(0.164f, 0.070f, 0.075f), new Vector3(0.125f, 0.110f, 0.118f), new Vector3(0.050f, 0.128f, 0.138f),
            new Vector3(-0.050f, 0.134f, 0.146f), new Vector3(-0.120f, 0.152f, 0.152f), new Vector3(-0.180f, 0.202f, 0.162f), new Vector3(-0.240f, 0.252f, 0.174f),
            new Vector3(-0.320f, 0.288f, 0.188f), new Vector3(-0.420f, 0.306f, 0.202f),
        };
        const int seg = 56;
        var v = new List<Vector3>(); var w = new List<BoneWeight>(); var t = new List<int>();
        var toRoot = model.worldToLocalMatrix * anchor.localToWorldMatrix;
        for (int i = 0; i < rings.Length; i++)
        {
            float down = Mathf.InverseLerp(0.05f, -0.42f, rings[i].x);   // 아래로 갈수록 주름이 깊다
            for (int j = 0; j <= seg; j++)
            {
                float a = j / (float)seg * Mathf.PI * 2f, s = Mathf.Sin(a), c = Mathf.Cos(a);
                float fold = 1f + down * (0.050f * Mathf.Sin(a * 9f + 0.7f) + 0.028f * Mathf.Sin(a * 17f + 2.1f));
                float y = rings[i].x;
                if (i == rings.Length - 1) y += 0.11f * Mathf.Max(0f, c) * Mathf.Max(0f, c) + 0.012f * Mathf.Sin(a * 9f + 2.2f);   // 앞자락은 짧다: 안은 물건이 천을 뚫지 않게
                else if (i == rings.Length - 2) y += 0.045f * Mathf.Max(0f, c) * Mathf.Max(0f, c);
                v.Add(toRoot.MultiplyPoint3x4(new Vector3(rings[i].y * s * fold, y, rings[i].z * c * fold)));
                float body = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.10f, -0.20f, rings[i].x));
                w.Add(new BoneWeight { boneIndex0 = 0, weight0 = 1f - body, boneIndex1 = 1, weight1 = body });
            }
        }
        int row = seg + 1;
        for (int i = 0; i + 1 < rings.Length; i++)
            for (int j = 0; j < seg; j++)
            {
                int a = i * row + j, b = a + 1, c = a + row, d = c + 1;
                t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c);
            }
        // 안쪽 면 (자락 밑으로 들여다보일 때)
        int n = v.Count, tris = t.Count;
        for (int i = 0; i < n; i++) { v.Add(v[i]); w.Add(w[i]); }
        for (int i = 0; i < tris; i += 3) { t.Add(n + t[i]); t.Add(n + t[i + 2]); t.Add(n + t[i + 1]); }

        var mesh = new Mesh { name = "GhostSheet" };
        mesh.SetVertices(v); mesh.SetTriangles(t, 0);
        mesh.boneWeights = w.ToArray();
        mesh.bindposes = new[] { head.worldToLocalMatrix * model.localToWorldMatrix, chest.worldToLocalMatrix * model.localToWorldMatrix };
        mesh.RecalculateNormals(); mesh.RecalculateBounds();

        var r = new GameObject("Sheet").AddComponent<SkinnedMeshRenderer>();
        r.transform.SetParent(model, false);
        r.sharedMesh = mesh;
        r.bones = new[] { head, chest };
        r.rootBone = chest;
        var bounds = mesh.bounds;
        bounds.center = chest.InverseTransformPoint(model.TransformPoint(bounds.center));
        bounds.Expand(0.5f);
        r.localBounds = bounds;
        r.sharedMaterial = customerMaterial;
        var block = new MaterialPropertyBlock();
        block.SetColor("_Color", customerMaterial.color * SheetColor);
        block.SetColor("_BaseColor", customerMaterial.color * SheetColor);
        r.SetPropertyBlock(block);

        // 눈구멍: 눈 앞의 천에 검은 타원 둘
        for (int s = -1; s <= 1; s += 2)
        {
            var hole = Part(PrimitiveType.Sphere, anchor, new Vector3(s * 0.033f, 0.004f, 0.1335f), new Vector3(0.036f, 0.046f, 0.010f), customerMaterial, SheetHole);
            hole.name = "SheetHole";
            hole.transform.localRotation = Quaternion.Euler(0, s * 14f, s * -6f);
            hole.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
