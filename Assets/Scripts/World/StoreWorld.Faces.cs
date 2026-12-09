using System.Collections.Generic;
using UnityEngine;

// 실제 사람 모델(Resources/Characters)의 얼굴 단서와 신분증 사진.
// 점·흉터·안경은 텍스처에 그려 넣지 않고 여기서 붙인다. 같은 NPC 라도 이벤트마다 단서가 다를 수 있고,
// 신분증 사진에는 손님 얼굴과 다른 점(card.marks)이 찍혀야 하기 때문이다.
// 자리는 머리 뼈(Humanoid 의 Head, 아니면 이름이 Head 로 끝나는 뼈)와 키에서 성인 평균 얼굴로 어림한다.
// 모델마다 정확히 맞추려면 프리팹에 아래 이름의 자식을 둔다 (메뉴 Tools > 손님 모델 > 얼굴 단서 자리 만들기 가 어림한 자리에 만들어 준다):
//   FaceAnchor          머리 뼈 밑. 눈높이의 머리 한가운데(양 귀 사이), +z 가 얼굴 정면, +x 가 손님의 오른쪽
//   mole_left_cheek …   단서 이름과 같은 자식을 얼굴 표면에 두면 그 자리에 붙는다
//   Glasses             안경 모델. 있으면 켜고 끄고, 없으면 안경테를 만들어 씌운다
//   Hair_long / Hair_short   신분증에 머리 길이를 따로 적은 이벤트(card.hair)는 사진을 찍을 때 그 머리만 켠다
public partial class StoreWorld
{
    const float AdultHeight = 1.7f;
    const int PhotoW = 224, PhotoH = 280;                         // 신분증 사진 비율 (96×120 과 같다)
    static readonly Vector3 PhotoBooth = new Vector3(0, -500f, 0);  // 매장 조명이 닿지 않는 곳
    static readonly Color MoleColor = new Color(0.29f, 0.175f, 0.13f);   // 새까만 점은 스티커처럼 보인다: 짙은 갈색
    static readonly Color MoleEdge = new Color(0.40f, 0.26f, 0.20f);     // 점 둘레의 옅은 테 (살색과 점 사이)
    static readonly Color ScarColor = new Color(0.62f, 0.37f, 0.34f);

    // 키 1.7m 성인 기준, FaceAnchor 에서 잰 단서 자리 (m). 손님의 왼쪽이 -x.
    static readonly Dictionary<string, Vector3> FaceSpots = new Dictionary<string, Vector3>
    {
        { "mole_left_cheek",  new Vector3(-0.042f, -0.03f, 0.085f) },
        { "mole_right_cheek", new Vector3(0.042f, -0.03f, 0.085f) },
        { "mole_left_brow",   new Vector3(-0.03f, 0.028f, 0.097f) },
        { "mole_right_brow",  new Vector3(0.03f, 0.028f, 0.097f) },
        { "mole_chin",        new Vector3(0f, -0.1f, 0.085f) },
        { "scar_left_brow",   new Vector3(-0.032f, 0.02f, 0.1f) },
        { "scar_right_brow",  new Vector3(0.032f, 0.02f, 0.1f) },
    };

    // ------------------------------------------------------------ 얼굴 단서

    // 실제 모델에 점·흉터·안경을 붙인다. marks 는 손님 얼굴(appearance) 또는 신분증 사진(card)의 단서.
    void AddModelFace(Transform model, Bounds bounds, string[] marks, bool glasses)
    {
        float k = bounds.size.y / AdultHeight;
        Transform frame = null;
        if (marks != null)
            foreach (var m in marks)
            {
                Vector3 at;
                if (!FaceSpots.TryGetValue(m, out at)) continue;
                var parent = FindDeep(model, m);   // 프리팹에서 맞춘 자리
                if (parent != null) at = Vector3.zero;
                else parent = frame = frame ?? FaceFrame(model, bounds);

                bool scar = m.StartsWith("scar");
                var part = Part(PrimitiveType.Sphere, parent,   // 흉터도 끝이 가늘어지게 길쭉한 공으로
                     Vector3.zero, Vector3.one, customerMaterial, scar ? ScarColor : MoleColor);
                part.transform.localRotation = scar ? Quaternion.Euler(0, 0, m.Contains("left") ? -30f : 30f) : Quaternion.identity;
                part.transform.localPosition = at;
                // 계산대(약 2m)에서도 알아보게 실제보다 조금 크게. 점은 반듯한 검은 원이면 스티커 같다:
                // 조금 작고 길쭉하게 기울이고, 밑에 옅고 넓은 테를 깔아 가장자리가 번져 보이게 한다.
                if (scar) { SetWorldScale(part.transform, new Vector3(0.0036f, 0.030f, 0.0016f) * k); continue; }
                float tilt = ((m.Length * 5 + m[m.Length - 1]) % 7 - 3) * 14f;   // 단서마다 정해진 기울기
                part.transform.localRotation = Quaternion.Euler(0, 0, tilt);
                SetWorldScale(part.transform, new Vector3(0.0064f, 0.0054f, 0.0016f) * k);
                var edge = Part(PrimitiveType.Sphere, parent, Vector3.zero, Vector3.one, customerMaterial, MoleEdge);
                edge.transform.localRotation = Quaternion.Euler(0, 0, tilt);
                edge.transform.localPosition = at;
                SetWorldScale(edge.transform, new Vector3(0.0076f, 0.0066f, 0.0010f) * k);
            }

        var own = FindDeep(model, "Glasses");
        if (own != null) own.gameObject.SetActive(glasses);
        else if (glasses) AddGlassesFrame(model, frame ?? FaceFrame(model, bounds));
    }

    // 안경테. 렌즈 자리는 비워 눈이 보이게 한다. frame 은 FaceAnchor 크기라 m 는 1.7m 성인 기준이다 (눈 앞면이 z 0.096).
    // 모델이 머리 옆면 자리(Temple_L/R, EarTop_L/R)와 렌즈 자리(LensIn/LensOut_L/R, CharacterModels)를 주면
    // 테 너비와 앞뒤 깊이를 얼굴에 맞추고(콧대 옆은 앞으로, 바깥 끝은 뒤로 감싼다), 다리가 관자놀이를 지나 귀 위에 걸친다.
    // 없으면 보통 어른 머리로 어림한다. 테는 눈썹 높이.
    void AddGlassesFrame(Transform model, Transform frame)
    {
        var c = new Color(0.08f, 0.08f, 0.09f);
        // 가는 테(1.8mm)에 둥근 렌즈 (PLAN_POLISH 4-6: 굵은 네모 테가 고글처럼 보였다). 깊이(zi·zo)는 예전 렌즈 자리를 그대로 쓴다.
        const float t = 0.0018f, inner = CharacterModels.LensInner;
        var bridge = new Vector3[2];
        foreach (int s in new[] { -1, 1 })
        {
            string side = s < 0 ? "_L" : "_R";
            var tp = FindDeep(model, "Temple" + side);
            var ep = FindDeep(model, "EarTop" + side);
            var li = FindDeep(model, "LensIn" + side);
            var lo = FindDeep(model, "LensOut" + side);
            var temple = tp != null ? frame.InverseTransformPoint(tp.position) : new Vector3(s * 0.072f, 0f, 0.066f);
            var ear = ep != null ? frame.InverseTransformPoint(ep.position) : new Vector3(s * 0.080f, -0.006f, 0.001f);
            // 테의 바깥 끝: 관자놀이보다 조금 안쪽 (테가 얼굴보다 좁으면 다리가 뺨을 뚫고 들어가 테만 떠 보인다)
            float outer = lo != null ? Mathf.Abs(frame.InverseTransformPoint(lo.position).x) : Mathf.Clamp(Mathf.Abs(temple.x) - 0.007f, 0.054f, 0.068f);
            float zi = li != null ? frame.InverseTransformPoint(li.position).z : CharacterModels.LensZ;
            float zo = lo != null ? frame.InverseTransformPoint(lo.position).z : CharacterModels.LensZ;
            System.Func<float, float, Vector3> at = (x, y) => new Vector3(s * x, y, Mathf.Lerp(zi, zo, (x - inner) / (outer - inner)));
            // 렌즈 테: 둥근 테 (가로 4.4cm 안팎, 세로 3.6cm). 아래쪽 코 옆은 둥글게 비켜 간다
            float cx = (inner + outer) / 2f, rx = Mathf.Min((outer - inner) / 2f, 0.022f), ry = 0.018f;
            const int seg = 16;
            var rim = new Vector3[seg];
            for (int i = 0; i < seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                rim[i] = at(cx + Mathf.Cos(a) * rx, 0.001f + Mathf.Sin(a) * ry);
            }
            for (int i = 0; i < rim.Length; i++) Bar(frame, rim[i], rim[(i + 1) % rim.Length], t, c);
            bridge[s < 0 ? 0 : 1] = at(cx - rx, CharacterModels.BridgeY);
            // 다리: 테 끝의 경첩에서 관자놀이 옆을 지나 귀 위로 (머리 면에서 1.5mm 떨어져)
            var end = at(cx + rx, 0.008f);
            var hinge = end - new Vector3(0, 0, 0.008f);
            var by = new Vector3(s * Mathf.Max(Mathf.Abs(temple.x) + 0.0015f, outer), 0.006f, temple.z);
            // 귀 위 끝: 귀가 바깥으로 벌어져 있어도 다리는 귀가 머리에 붙은 자리에 걸친다 (앞에서 날개처럼 벌어져 보이지 않게)
            var tip = new Vector3(s * Mathf.Clamp(Mathf.Abs(ear.x) + 0.0015f, Mathf.Abs(by.x), Mathf.Abs(by.x) + 0.008f), ear.y, ear.z);
            Bar(frame, end, hinge, t, c);
            Bar(frame, hinge, by, t, c);
            Bar(frame, by, tip, t, c);
        }
        Bar(frame, bridge[0], bridge[1], t, c);   // 코걸이
    }

    // a 에서 b 까지 굵기 t 인 막대 (frame 의 좌표)
    void Bar(Transform frame, Vector3 a, Vector3 b, float t, Color c)
    {
        var d = b - a;
        if (d.sqrMagnitude < 1e-8f) return;
        var bar = Part(PrimitiveType.Cube, frame, (a + b) / 2f, new Vector3(t, t, d.magnitude + t), customerMaterial, c);
        bar.transform.localRotation = Quaternion.LookRotation(d);
    }

    // 단서를 붙일 틀: FaceAnchor(없으면 머리 뼈) 밑에서 함께 움직이고, 크기는 키에 맞춘다.
    static Transform FaceFrame(Transform model, Bounds bounds)
    {
        var head = HeadBone(model);
        Vector3 pos; Quaternion rot;
        FacePose(model, head, bounds, out pos, out rot);
        var anchor = FindDeep(model, "FaceAnchor");
        var f = new GameObject("FaceMarks").transform;
        f.SetParent(anchor != null ? anchor : head != null ? head : model, false);
        f.SetPositionAndRotation(pos, rot);
        // FaceAnchor 는 이미 머리 크기에 맞춰져 있다. 렌더러 경계(bounds)는 팔·머리카락이 화면 밖에서 잘리지 않게
        // 크게 잡혀 있어(CharacterModels) 키로 쓰면 안경이 20% 넘게 커지고 얼굴에서 떠 버린다.
        if (anchor != null) f.localScale = Vector3.one;
        else SetWorldScale(f, Vector3.one * (bounds.size.y / AdultHeight));
        return f;
    }

    // 얼굴 기준 자리: FaceAnchor 가 있으면 그것. 없으면 높이는 키(눈높이 ≈ 키의 93.6%), 앞뒤·좌우는 머리 뼈를 따른다.
    static void FacePose(Transform model, Transform head, Bounds bounds, out Vector3 pos, out Quaternion rot)
    {
        var anchor = FindDeep(model, "FaceAnchor");
        if (anchor != null) { pos = anchor.position; rot = anchor.rotation; return; }
        rot = model.rotation;
        var over = head != null ? head.position : model.position;
        pos = new Vector3(over.x, bounds.min.y + bounds.size.y * 0.936f, over.z) + model.forward * (0.01f * bounds.size.y / AdultHeight);
    }

    // 머리 뼈: Humanoid 면 Head, 아니면 이름의 마지막 마디가 Head 인 뼈 (CC_Base_Head, mixamorig:Head …).
    static Transform HeadBone(Transform model)
    {
        foreach (var a in model.GetComponentsInChildren<Animator>())
            if (a.isHuman)
            {
                var h = a.GetBoneTransform(HumanBodyBones.Head);
                if (h != null) return h;
            }
        foreach (var t in model.GetComponentsInChildren<Transform>())
        {
            var n = t.name;
            int cut = Mathf.Max(n.LastIndexOf(':'), n.LastIndexOf('_'));
            if (string.Equals(n.Substring(cut + 1), "head", System.StringComparison.OrdinalIgnoreCase)) return t;
        }
        return null;
    }

    static Transform FindDeep(Transform t, string name)
    {
        foreach (var c in t.GetComponentsInChildren<Transform>(true))
            if (c.name == name) return c;
        return null;
    }

    static void SetWorldScale(Transform t, Vector3 s)
    {
        var p = t.parent != null ? t.parent.lossyScale : Vector3.one;
        t.localScale = new Vector3(s.x / Nonzero(p.x), s.y / Nonzero(p.y), s.z / Nonzero(p.z));
    }

    static float Nonzero(float v) { return Mathf.Abs(v) < 1e-6f ? 1e-6f : v; }

    // 편집기 메뉴용: FaceAnchor 와 단서 자리 빈 오브젝트를 어림한 자리에 만든다. 이미 있는 것은 그대로 둔다. 만든 개수를 돌려준다.
    public static int MakeFaceSpots(Transform model)
    {
        int made = 0;
        var bounds = ModelBounds(model.gameObject);
        var anchor = FindDeep(model, "FaceAnchor");
        if (anchor == null)
        {
            var head = HeadBone(model);
            Vector3 pos; Quaternion rot;
            FacePose(model, head, bounds, out pos, out rot);
            anchor = new GameObject("FaceAnchor").transform;
            anchor.SetParent(head != null ? head : model, false);
            anchor.SetPositionAndRotation(pos, rot);
            SetWorldScale(anchor, Vector3.one * (bounds.size.y / AdultHeight));
            made++;
        }
        foreach (var s in FaceSpots)
        {
            if (FindDeep(model, s.Key) != null) continue;
            var t = new GameObject(s.Key).transform;
            t.SetParent(anchor, false);
            t.localPosition = s.Value;   // FaceAnchor 의 크기가 키에 맞춰져 있다
            made++;
        }
        return made;
    }

    // ------------------------------------------------------------ 신분증 사진

    // 손님 모델을 매장 밖 먼 곳에 따로 세워 정면에서 찍는다. 사진 속 점·흉터는 신분증에 적힌 것(card.marks)이라 손님 얼굴과 다를 수 있다.
    // 실제 모델이 없으면 null (그림 사진을 쓴다). 카메라를 돌리므로 OnGUI 가 아니라 Update 에서 부른다.
    public Texture2D TakeIdPhoto(EventData e, IdCard card)
    {
        var prefab = ModelFor(e);
        if (prefab == null || card == null) return null;

        var booth = new GameObject("IdPhotoBooth").transform;
        booth.position = PhotoBooth;
        try
        {
            var model = SpawnModel(prefab, booth);
            SetSpeedParam(model.transform, 0f);
            foreach (var a in model.GetComponentsInChildren<Animator>()) a.Update(0f);   // 처음 자세(T 자) 대신 서 있는 자세로
            if (e.card != null && !string.IsNullOrEmpty(e.card.hair)) WearHair(model.transform, card.hair);

            var bounds = ModelBounds(model);
            AddModelFace(model.transform, bounds, card.marks, IdCards.Glasses(e));
            Vector3 face; Quaternion rot;
            FacePose(model.transform, HeadBone(model.transform), bounds, out face, out rot);
            float k = bounds.size.y / AdultHeight;
            Vector3 up = rot * Vector3.up, fwd = rot * Vector3.forward, right = rot * Vector3.right;
            var center = face - up * (0.05f * k);   // 정수리 위 여백부터 어깨까지

            PhotoLight(booth, center + (fwd * 0.9f + up * 0.45f + right * 0.35f) * k, 1.6f);   // 앞 위에서 고르게
            PhotoLight(booth, center + (fwd * 0.9f - right * 0.5f) * k, 0.7f);

            var cam = new GameObject("IdPhotoCamera").AddComponent<Camera>();
            cam.transform.SetParent(booth, false);
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = IdPhoto.Background;
            cam.orthographic = true;
            cam.orthographicSize = 0.22f * k;
            cam.nearClipPlane = 0.05f * k;
            cam.farClipPlane = 3f * k;
            cam.transform.SetPositionAndRotation(center + fwd * (1.2f * k), Quaternion.LookRotation(-fwd, up));

            // 두 배로 찍어 줄인다 (테두리가 깔끔하게)
            var rt = RenderTexture.GetTemporary(PhotoW * 2, PhotoH * 2, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            for (int i = 0; i < 2; i++) cam.Render();   // URP 는 첫 장이 덜 준비될 때가 있다
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var big = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            big.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = prev;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);

            var src = big.GetPixels();
            Destroy(big);
            var px = new Color[PhotoW * PhotoH];
            for (int y = 0; y < PhotoH; y++)
                for (int x = 0; x < PhotoW; x++)
                {
                    int i = y * 2 * PhotoW * 2 + x * 2;
                    px[y * PhotoW + x] = (src[i] + src[i + 1] + src[i + PhotoW * 2] + src[i + PhotoW * 2 + 1]) * 0.25f;
                }
            if (card.old_photo) IdPhoto.Fade(px);

            var tex = new Texture2D(PhotoW, PhotoH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
        finally
        {
            DestroyImmediate(booth.gameObject);   // 바로 치운다 (한 프레임에 여러 장을 찍어도 겹치지 않게)
        }
    }

    static void PhotoLight(Transform parent, Vector3 at, float intensity)
    {
        var l = new GameObject("IdPhotoLight").AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.transform.position = at;
        l.type = LightType.Point;
        l.range = 4f;
        l.intensity = intensity;
        l.color = new Color(1f, 0.98f, 0.95f);
        l.shadows = LightShadows.None;
    }

    // Hair_ 로 시작하는 자식 가운데 Hair_{hair} 하나만 켠다. 그 머리가 없으면 그대로 둔다.
    static void WearHair(Transform model, string hair)
    {
        var want = FindDeep(model, "Hair_" + hair);
        if (want == null) return;
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("Hair_")) t.gameObject.SetActive(t == want);
    }
}
