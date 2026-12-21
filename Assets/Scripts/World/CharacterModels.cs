using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

// 신분증 사진으로 만든 3D 손님 (Resources/Characters/{얼굴ID}.bytes + {얼굴ID}_tex.jpg, Tools/portraits/build_npc.py 가 만든다).
// .bytes 에는 메시(정점·법선·UV·삼각형), 뼈 가중치(정점마다 4개), 뼈 17개의 자리, 얼굴의 점·흉터 자리가 들어 있다.
// 얼굴마다 숨긴 본보기를 한 번 만들어 두고, StoreWorld 가 프리팹처럼 Instantiate 한다.
// 좌표: 발이 원점, 앞이 +z, 손님의 오른쪽이 +x (StoreWorld.Faces.cs 의 FaceAnchor 규칙과 같다).
public static class CharacterModels
{
    const string Dir = "Characters/";
    static readonly Dictionary<string, GameObject> templates = new Dictionary<string, GameObject>();

    // 안경테 (StoreWorld.Faces.cs): 1.7m 성인 기준 FaceAnchor 좌표(m). 렌즈 높이, 코 옆 안쪽 끝, 코 쪽 아래 모서리를 깎는 길이,
    // 얼굴이 납작할 때 테 자리(눈 앞면 0.096 보다 5mm 앞), 코걸이 높이
    public const float LensH = 0.031f, LensInner = 0.009f, LensCut = 0.010f, LensZ = 0.101f, BridgeY = 0.006f;

    // 사진에 안경이 있었지만 3D 모델 텍스처에서는 테를 지운 얼굴 (Tools/portraits/unglass.py). 그려진 테는 옆에서 보면 뺨에
    // 인쇄한 것처럼 납작해서, 이 얼굴들은 안경 쓴 손님이면 3D 안경테를 씌운다. 신분증 사진(IdPhoto)은 원래 사진 그대로다.
    static readonly HashSet<string> GlassesErased = new HashSet<string> { "f_20", "f_34", "manager" };

    // 얼굴 ID 의 본보기 (없으면 null). baseMaterial 은 복제해 텍스처를 입힌다.
    public static GameObject Template(string face, Material baseMaterial)
    {
        if (string.IsNullOrEmpty(face)) return null;
        GameObject t;
        if (templates.TryGetValue(face, out t) && t != null) return t;
        t = Build(face, baseMaterial);
        templates[face] = t;   // 없는 것도 기억한다
        return t;
    }

    static GameObject Build(string face, Material baseMaterial)
    {
        var data = Resources.Load<TextAsset>(Dir + face);
        var tex = Resources.Load<Texture2D>(Dir + face + "_tex");
        if (data == null || tex == null) return null;

        // 12-12 (사용자: "다음 손님이 올 때 화면이 잠깐 멈춘다"): 처음 보는 얼굴을 만드는 데 50~130ms 걸렸다. 정점 배열을 값 하나씩
        // ReadSingle 로 읽던 것(18~40ms)을 한꺼번에 복사하고, 정점마다 뼈 이름(Transform.name, 매번 새 문자열)을 묻던 것을 한 번만 묻는다.
        // 오늘 나올 얼굴은 하루를 시작할 때 미리 만들어 둔다 (StoreWorld.PreloadModels).
        var bytes = data.bytes;
        if (bytes.Length < 20 || Encoding.ASCII.GetString(bytes, 0, 4) != "CHR1") { Debug.LogWarning("손님 모델 형식이 다름: " + face); return null; }
        int nv = System.BitConverter.ToInt32(bytes, 4), nt = System.BitConverter.ToInt32(bytes, 8), nb = System.BitConverter.ToInt32(bytes, 12), ns = System.BitConverter.ToInt32(bytes, 16);
        int off = 20;
        var fl = new float[nv * 4];
        var pos = new Vector3[nv]; var nrm = new Vector3[nv]; var uv = new Vector2[nv];
        System.Buffer.BlockCopy(bytes, off, fl, 0, nv * 12); off += nv * 12;
        for (int i = 0; i < nv; i++) pos[i] = new Vector3(fl[i * 3], fl[i * 3 + 1], fl[i * 3 + 2]);
        System.Buffer.BlockCopy(bytes, off, fl, 0, nv * 12); off += nv * 12;
        for (int i = 0; i < nv; i++) nrm[i] = new Vector3(fl[i * 3], fl[i * 3 + 1], fl[i * 3 + 2]);
        System.Buffer.BlockCopy(bytes, off, fl, 0, nv * 8); off += nv * 8;
        for (int i = 0; i < nv; i++) uv[i] = new Vector2(fl[i * 2], fl[i * 2 + 1]);
        int bi = off; off += nv * 4;
        System.Buffer.BlockCopy(bytes, off, fl, 0, nv * 16); off += nv * 16;
        var weights = new BoneWeight[nv];
        for (int i = 0; i < nv; i++)
            weights[i] = new BoneWeight
            {
                boneIndex0 = bytes[bi + i * 4], boneIndex1 = bytes[bi + i * 4 + 1], boneIndex2 = bytes[bi + i * 4 + 2], boneIndex3 = bytes[bi + i * 4 + 3],
                weight0 = fl[i * 4], weight1 = fl[i * 4 + 1], weight2 = fl[i * 4 + 2], weight3 = fl[i * 4 + 3],
            };
        var tris = new int[nt * 3];
        System.Buffer.BlockCopy(bytes, off, tris, 0, nt * 12); off += nt * 12;
        var r = new BinaryReader(new MemoryStream(bytes, off, bytes.Length - off));

        var root = new GameObject("Model_" + face);
        root.SetActive(false);
        if (Application.isPlaying) Object.DontDestroyOnLoad(root);
        else root.hideFlags = HideFlags.HideAndDontSave;

        var bones = new Transform[nb];
        var at = new Vector3[nb];
        for (int i = 0; i < nb; i++)
        {
            string name = Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte()));
            int parent = r.ReadInt32();
            at[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            bones[i] = new GameObject(name).transform;
            bones[i].SetParent(parent >= 0 ? bones[parent] : root.transform, false);
            bones[i].localPosition = at[i] - (parent >= 0 ? at[parent] : Vector3.zero);
        }
        var spots = new Dictionary<string, Vector3>();
        for (int i = 0; i < ns; i++)
        {
            string name = Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte()));
            spots[name] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        }
        // 머리카락 (heads.py): 정점마다 머리카락인 정도, 긴 머리의 가닥 카드
        byte[] hairy = null;
        var hairColor = new Color(0.06f, 0.05f, 0.05f);
        HairCards cards = null;
        if (r.BaseStream.Length - r.BaseStream.Position >= 16 + nv && Encoding.ASCII.GetString(r.ReadBytes(4)) == "HAIR")
        {
            hairColor = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            hairy = r.ReadBytes(nv);
            if (r.BaseStream.Length - r.BaseStream.Position >= 12 && Encoding.ASCII.GetString(r.ReadBytes(4)) == "LOCK") cards = HairCards.Read(r);
        }

        // 가슴·배의 앞면 (물건을 안거나 들 때 손이 옷에 파묻히지 않게)
        float front = 0.1f, frontHigh = 0.1f, top = 0f;
        foreach (var p in pos) top = Mathf.Max(top, p.y);
        var boneName = System.Array.ConvertAll(bones, t => t.name);
        for (int i = 0; i < nv; i++)
        {
            string n = boneName[weights[i].boneIndex0];
            if ((n == "Spine" || n == "Chest") && pos[i].y > 0.56f * top && pos[i].y < 0.72f * top && Mathf.Abs(pos[i].x) < 0.16f) front = Mathf.Max(front, pos[i].z);
            // 가슴 위쪽 (키 큰 과자 봉지의 윗부분이 닿는 곳): 두꺼운 옷·가슴은 배보다 앞으로 나온다
            if (n == "Chest" && pos[i].y >= 0.72f * top && pos[i].y < 0.82f * top && Mathf.Abs(pos[i].x) < 0.15f) frontHigh = Mathf.Max(frontHigh, pos[i].z);
        }
        AddFingers(ref bones, ref at, pos, weights, top);
        nb = bones.Length;

        var mesh = new Mesh { name = face };
        if (nv > 65535) mesh.indexFormat = IndexFormat.UInt32;
        mesh.vertices = pos; mesh.normals = nrm; mesh.uv = uv; mesh.triangles = tris;
        // 처음 자세의 자리를 둘째 좌표로 싣는다 (감은 눈 그림 _lid.jpg, Tools/portraits/lidtex.py): 셰이더가 픽셀마다 가까운 눈에서
        // 잰 자리를 계산해 눈꺼풀을 그린다. 텍스처 지도는 조각나 있어 눈 둘레를 지도 좌표로는 따라갈 수 없고, 정점에서 미리
        // 눈 기준으로 바꿔 실으면 미간을 건너는 삼각형에서 두 눈의 좌표가 섞여 콧등에 눈꺼풀 조각이 떴다.
        mesh.SetUVs(1, pos);
        Vector3 eyeL, eyeR;
        bool eyes = spots.TryGetValue("eye_left", out eyeL) & spots.TryGetValue("eye_right", out eyeR);
        float[] fix;
        if (eyes && LidEyes().TryGetValue(face, out fix)) { eyeL += new Vector3(fix[0], fix[1], 0f); eyeR += new Vector3(fix[2], fix[3], 0f); }
        mesh.boneWeights = weights;
        var bind = new Matrix4x4[nb];
        for (int i = 0; i < nb; i++) bind[i] = Matrix4x4.Translate(-at[i]);   // 뼈는 돌지 않은 채 모델 공간에 있다
        mesh.bindposes = bind;
        mesh.RecalculateTangents();   // 노멀맵용 (maps.py 도 같은 식으로 계산한다)
        mesh.RecalculateBounds();

        var skin = new GameObject("Body").AddComponent<SkinnedMeshRenderer>();
        skin.transform.SetParent(root.transform, false);
        skin.sharedMesh = mesh;
        skin.bones = bones;
        skin.rootBone = bones[0];
        var b = mesh.bounds;
        b.center -= at[0];
        b.Expand(new Vector3(0.6f, 0.4f, 1.2f));   // 걸을 때 팔다리가 나가는 만큼
        skin.localBounds = b;
        skin.sharedMaterial = SkinMaterial(face, tex, baseMaterial);
        if (eyes && skin.sharedMaterial.HasProperty("_EyeL")) { skin.sharedMaterial.SetVector("_EyeL", eyeL); skin.sharedMaterial.SetVector("_EyeR", eyeR); }
        else if (skin.sharedMaterial.HasProperty("_HasLid")) skin.sharedMaterial.SetFloat("_HasLid", 0f);
        AddHair(root, skin, face, tex, hairColor, hairy, cards, pos, nrm, uv, tris, weights, bones, bind);

        // 팔을 내렸을 때 손이 허벅지·옷에 파묻히지 않게 벌릴 각도: 손 높이에서 몸통이 얼마나 나왔는지로 정한다
        float spread = 6f;
        {
            int up = System.Array.FindIndex(bones, t => t.name == "UpperArm_R"), hand = System.Array.FindIndex(bones, t => t.name == "Hand_R");
            if (up >= 0 && hand >= 0)
            {
                var boneName2 = System.Array.ConvertAll(bones, t => t.name);   // 손가락 마디를 더한 뒤
                float len = Vector3.Distance(at[up], at[hand]), lowY = at[up].y - len * 1.25f, highY = at[up].y - len * 0.55f, wide = 0f;
                for (int i = 0; i < nv; i++)
                {
                    string n = boneName2[weights[i].boneIndex0];
                    if (n.Contains("Arm") || n.StartsWith("Hand") || n.StartsWith("Fingers") || n.StartsWith("Tips") || pos[i].y < lowY || pos[i].y > highY) continue;
                    float depth = at[up].y - pos[i].y;
                    wide = Mathf.Max(wide, Mathf.Atan2(Mathf.Abs(pos[i].x) + 0.030f - at[up].x, depth) * Mathf.Rad2Deg);
                }
                spread = Mathf.Clamp(wide * 0.85f, 4f, 9f);   // 두꺼운 옷이라고 너무 벌리면 팔을 든 채 서 있는 것처럼 보인다
            }
        }

        // 얼굴: 점·흉터 자리(이름이 단서 이름)와 FaceAnchor. 머리 뼈를 따라 움직인다.
        var head = System.Array.Find(bones, t => t.name == "Head");
        float height = Mathf.Max(mesh.bounds.size.y, 0.5f);
        float k = height / 1.7f;
        Vector3 le, re;
        if (head != null && spots.TryGetValue("eye_left", out le) && spots.TryGetValue("eye_right", out re))
        {
            var mid = (le + re) / 2;
            var anchor = new GameObject("FaceAnchor").transform;
            anchor.SetParent(head, false);
            // 눈 앞면이 FaceAnchor 앞 0.096k. 안경테는 LensIn/LensOut 이 잡은 깊이에 걸린다
            anchor.position = new Vector3(mid.x, mid.y, mid.z - 0.096f * k);
            anchor.localScale = Vector3.one * k;
            foreach (var s in spots)
            {
                if (s.Key.StartsWith("eye_")) continue;
                var spot = new GameObject(s.Key).transform;
                spot.SetParent(head, false);
                spot.position = s.Value + Vector3.forward * 0.002f;
            }
            // 안경다리가 걸치는 머리 옆면: 눈높이에서 눈꼬리 뒤(관자놀이)와 귀 위. 안경테 너비와 다리를 머리에 맞춘다 (StoreWorld.Faces.cs)
            for (int s = -1; s <= 1; s += 2)
            {
                float zt = mid.z - 0.03f * k, ze = mid.z - 0.095f * k, xt = 0f, xe = 0f;
                for (int i = 0; i < nv; i++)
                {
                    var p = pos[i];
                    if (Mathf.Abs(p.y - mid.y) > 0.012f * k) continue;
                    float sx = (p.x - mid.x) * s;
                    if (sx <= 0f) continue;
                    if (Mathf.Abs(p.z - zt) < 0.008f * k) xt = Mathf.Max(xt, sx);
                    if (Mathf.Abs(p.z - ze) < 0.010f * k) xe = Mathf.Max(xe, sx);
                }
                string side = s < 0 ? "_L" : "_R";
                if (xt > 0.05f * k && xt < 0.11f * k)
                {
                    var g = new GameObject("Temple" + side).transform;
                    g.SetParent(head, false);
                    g.position = new Vector3(mid.x + s * xt, mid.y, zt);
                }
                if (xe > 0.05f * k && xe < 0.12f * k)
                {
                    var g = new GameObject("EarTop" + side).transform;
                    g.SetParent(head, false);
                    g.position = new Vector3(mid.x + s * xe, mid.y - 0.006f * k, ze);
                }
                // 렌즈 자리: 테 바깥 끝(관자놀이보다 조금 안쪽)과, 테가 콧대·눈 밑 살에 묻히지 않을 앞뒤 깊이 (코 옆과 바깥 끝 따로 → 얼굴을 감싸는 테)
                float outer = Mathf.Clamp((xt > 0.05f * k && xt < 0.11f * k ? xt / k : 0.072f) - 0.007f, 0.054f, 0.068f), zi, zo;
                LensDepth(pos, hairy, mid, k, s, outer, out zi, out zo);
                var lin = new GameObject("LensIn" + side).transform;
                lin.SetParent(head, false);
                lin.position = new Vector3(mid.x + s * LensInner * k, mid.y, mid.z + (zi - 0.096f) * k);
                var lout = new GameObject("LensOut" + side).transform;
                lout.SetParent(head, false);
                lout.position = new Vector3(mid.x + s * outer * k, mid.y, mid.z + (zo - 0.096f) * k);
            }
        }
        if (IdPhoto.PaintedGlasses(face) && !GlassesErased.Contains(face))
        {
            // 텍스처에 안경이 그려져 있다: 빈 Glasses 를 두어 안경테를 덧씌우지 않게 한다
            var g = new GameObject("Glasses").transform;
            g.SetParent(head != null ? head : root.transform, false);
        }
        var walk = root.AddComponent<ProceduralWalk>();
        walk.height = height;
        walk.armSpread = spread;
        walk.front = front;
        walk.frontHigh = Mathf.Max(front, frontHigh);
        walk.skin = skin;
        return root;
    }

    // ------------------------------------------------------------ 재질

    [System.Serializable] class Lid { public string id; public float[] rgb; public float[] eyes; }
    [System.Serializable] class Lids { public Lid[] lids; }
    static Dictionary<string, float[]> lidEyes;

    // 입 자리 (mouths.json, Tools/portraits/mouthtex.py): 입 가운데(입술 사이 선, 처음 자세 미터)와 k(키/1.7), 그림 칸
    [System.Serializable] class MouthRow { public string id; public float[] mouth; public float k; }
    [System.Serializable] class Mouths { public float[] rect; public MouthRow[] mouths; }
    static Dictionary<string, Vector4> mouths;
    static Vector4 mouthRect;

    static bool MouthOf(string face, out Vector4 at)
    {
        if (mouths == null)
        {
            mouths = new Dictionary<string, Vector4>();
            var json = Resources.Load<TextAsset>(Dir + "mouths");
            var data = json != null ? JsonUtility.FromJson<Mouths>(json.text) : null;
            if (data != null && data.mouths != null && data.rect != null && data.rect.Length == 3)
            {
                mouthRect = new Vector4(data.rect[0], data.rect[1], data.rect[2], 0f);
                foreach (var m in data.mouths)
                    if (m.mouth != null && m.mouth.Length == 3 && m.k > 0.1f) mouths[m.id] = new Vector4(m.mouth[0], m.mouth[1], m.mouth[2], m.k);
            }
        }
        return mouths.TryGetValue(face, out at);
    }

    // 눈 자리 고침 (lids.json 의 eyes: 왼쪽 x·y, 오른쪽 x·y 미터). 눈 자리가 사진의 눈과 어긋난 얼굴만 0 이 아니다 (lidtex.py 의 FIX)
    static Dictionary<string, float[]> LidEyes()
    {
        if (lidEyes != null) return lidEyes;
        lidEyes = new Dictionary<string, float[]>();
        var json = Resources.Load<TextAsset>(Dir + "lids");
        var data = json != null ? JsonUtility.FromJson<Lids>(json.text) : null;
        if (data != null && data.lids != null)
            foreach (var l in data.lids) if (l.eyes != null && l.eyes.Length == 4) lidEyes[l.id] = l.eyes;
        return lidEyes;
    }

    // 피부·옷·머리카락이 다르게 빛을 받는 재질 (NightCharacter.shader, 지도는 Tools/portraits/maps.py).
    // 셰이더가 없으면 예전처럼 baseMaterial 에 텍스처만 입힌다.
    static Material SkinMaterial(string face, Texture2D tex, Material baseMaterial)
    {
        var shader = Resources.Load<Shader>(Dir + "NightCharacter");
        Texture2D normal = Resources.Load<Texture2D>(Dir + face + "_nrm"), mask = Resources.Load<Texture2D>(Dir + face + "_msk");
        bool night = shader != null && shader.isSupported;
        var mat = night ? new Material(shader) : new Material(baseMaterial);
        mat.name = "Character_" + face;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (!night)
        {
            mat.mainTexture = tex;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.12f);
            return mat;
        }
        if (normal != null && mask != null)
        {
            mat.SetTexture("_NormalMap", normal);
            mat.SetTexture("_MaskMap", mask);
            mat.SetFloat("_HasMaps", 1f);
        }
        // 감은 눈 그림 (lidtex.py). 없으면 눈을 깜빡이지 않는다
        var lid = Resources.Load<Texture2D>(Dir + face + "_lid");
        if (lid != null) { mat.SetTexture("_LidMap", lid); mat.SetFloat("_HasLid", 1f); }
        // 입 둘레 정면 그림 (mouthtex.py): 비상벨에 정체를 드러내며 웃는 손님 (StoreWorld.AlarmReveal.cs RevealGrin)
        Vector4 mouth;
        var mouthMap = Resources.Load<Texture2D>(Dir + face + "_mouth");
        if (mouthMap != null && MouthOf(face, out mouth) && mat.HasProperty("_MouthMap"))
        {
            mat.SetTexture("_MouthMap", mouthMap);
            mat.SetVector("_Mouth", mouth);
            mat.SetVector("_MouthRect", mouthRect);
        }
        return mat;
    }

    // ------------------------------------------------------------ 머리카락

    class HairCards
    {
        public Vector3[] pos, nrm;
        public Vector2[] uv;
        public int[] tris;
        public BoneWeight[] weights;

        public static HairCards Read(BinaryReader r)
        {
            int n = r.ReadInt32(), t = r.ReadInt32();
            var c = new HairCards { pos = new Vector3[n], nrm = new Vector3[n], uv = new Vector2[n], tris = new int[t * 3], weights = new BoneWeight[n] };
            for (int i = 0; i < n; i++) c.pos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < n; i++) c.nrm[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < n; i++) c.uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < t * 3; i++) c.tris[i] = r.ReadInt32();
            var bi = r.ReadBytes(n * 4);
            for (int i = 0; i < n; i++)
                c.weights[i] = new BoneWeight { boneIndex0 = bi[i * 4], boneIndex1 = bi[i * 4 + 1], boneIndex2 = bi[i * 4 + 2], weight0 = r.ReadSingle(), weight1 = r.ReadSingle(), weight2 = r.ReadSingle(), weight3 = r.ReadSingle() };
            return c;
        }
    }

    // 안경 한쪽 렌즈 자리에서 얼굴 살이 테보다 앞으로 나오지 않게 하는 테의 깊이 (FaceAnchor 좌표, 1.7m 기준).
    // zi 는 코 옆(LensInner), zo 는 바깥 끝(outer) 깊이이고 그 사이는 곧게 잇는다. 렌즈 네모(코 쪽 아래 모서리는 깎음)와 코걸이 자리를 본다.
    static void LensDepth(Vector3[] pos, byte[] hairy, Vector3 mid, float k, int s, float outer, out float zi, out float zo)
    {
        const float clear = 0.003f;   // 테 굵기 반 + 1.5mm
        zi = zo = LensZ;
        var need = new List<Vector2>();   // (안쪽 0 ~ 바깥 1, 필요한 깊이)
        for (int i = 0; i < pos.Length; i++)
        {
            if (hairy != null && hairy[i] > 0) continue;   // 앞머리는 테 앞으로 내려온다
            var q = (pos[i] - mid) / k;
            float sx = q.x * s, dy = q.y, z = q.z + 0.096f + clear;
            if (z <= LensZ) continue;
            bool lens = sx >= LensInner - 0.0025f && sx <= outer + 0.002f && Mathf.Abs(dy) <= LensH / 2 + 0.002f
                        && (sx - LensInner) + (dy + LensH / 2) >= LensCut - 0.001f;
            bool bridge = sx >= -0.001f && sx < LensInner - 0.0025f && Mathf.Abs(dy - BridgeY) <= 0.003f;
            if (!lens && !bridge) continue;
            float u = Mathf.Clamp01((sx - LensInner) / (outer - LensInner));
            need.Add(new Vector2(u, z));
            if (u <= 0.5f) zi = Mathf.Max(zi, z); else zo = Mathf.Max(zo, z);
        }
        float extra = 0f;
        foreach (var n in need) extra = Mathf.Max(extra, n.y - Mathf.Lerp(zi, zo, n.x));
        zi += extra; zo += extra;
    }

    const int Shells = 12;
    const float ShellLength = 0.0085f;

    // 타래마다 다른 머리 길이 (0.5 ~ 2.7배, 가장 긴 곳 2cm 남짓): 층 길이가 어디나 같으면 윤곽이 매끈한 반구가 되어 옆·뒤에서 헬멧처럼 보였다 (12-21).
    // 타래는 너비 2.5cm 남짓에 아래로 길다. 헤어라인 가까이는 그대로 (턱이 지지 않게)
    static float Tuft(Vector3 p)
    {
        float a = Mathf.PerlinNoise(p.x * 38f + 11.3f, p.y * 15f + p.z * 9f + 4.1f), b = Mathf.PerlinNoise(p.z * 38f + 27.7f, p.y * 15f - p.x * 9f + 8.6f);
        float c = Mathf.PerlinNoise(p.x * 95f + p.z * 61f + 3.3f, p.y * 34f + 17.9f);
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.36f, 0.70f, a * 0.42f + b * 0.42f + c * 0.16f));
    }
    const float HairFringe = 0.016f;
    const float TuftBump = 1.2f;

    // 정점마다 헤어라인까지의 거리 (m, 면을 따라 잰다): 머리카락 안쪽은 +, 바깥 살은 -. -0.03 ~ 0.03 으로 자른다.
    // 머리카락 영역이 헤어라인에서 칼같이 끊겨 옆·뒤에서 가발처럼 보였다 (12-19): 이 거리로 층을 짧게·성기게 한다 (NightHair.shader)
    static float[] HairEdge(byte[] hairy, Vector3[] pos, Vector3[] nrm, int[] tris)
    {
        int nv = pos.Length;
        // 같은 자리의 정점(UV 이음매)은 하나로 본다
        var weld = new int[nv];
        var at = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < nv; i++)
        {
            var key = Vector3Int.RoundToInt(pos[i] * 10000f);
            int j;
            if (!at.TryGetValue(key, out j)) { j = i; at[key] = i; }
            weld[i] = j;
        }
        var hair = new bool[nv];
        for (int i = 0; i < nv; i++) if (hairy[i] > 0) hair[weld[i]] = true;
        const float far = 0.03f;
        var din = new float[nv]; var dout = new float[nv];   // 살까지, 머리카락까지
        for (int i = 0; i < nv; i++) { din[i] = hair[i] ? far : 0f; dout[i] = hair[i] ? 0f : far; }
        for (int pass = 0; pass < 16; pass++)
        {
            bool moved = false;
            for (int i = 0; i < tris.Length; i += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = weld[tris[i + k]], b = weld[tris[i + (k + 1) % 3]];
                    float d = Vector3.Distance(pos[a], pos[b]);
                    if (din[a] + d < din[b]) { din[b] = din[a] + d; moved = true; }
                    if (din[b] + d < din[a]) { din[a] = din[b] + d; moved = true; }
                    if (dout[a] + d < dout[b]) { dout[b] = dout[a] + d; moved = true; }
                    if (dout[b] + d < dout[a]) { dout[a] = dout[b] + d; moved = true; }
                }
            if (!moved) break;
        }
        var e = new float[nv];
        for (int i = 0; i < nv; i++)
        {
            int j = weld[i];
            // 바깥 잔머리는 뒤를 보는 면(목덜미)에만: 이마와 귀에서는 떠 있는 검은 조각으로 보였다
            e[i] = hair[j] ? din[j] : -dout[j] * Mathf.Lerp(1f, 8f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.45f, -0.1f, nrm[j].z)));
        }
        return e;
    }

    // 머리 면을 조금씩 부풀린 잔머리 층과 긴 머리의 가닥 카드 (NightHair.shader). 매끈한 덩어리처럼 보이지 않게 한다.
    static void AddHair(GameObject root, SkinnedMeshRenderer body, string face, Texture2D tex, Color color, byte[] hairy, HairCards cards,
        Vector3[] pos, Vector3[] nrm, Vector2[] uv, int[] tris, BoneWeight[] weights, Transform[] bones, Matrix4x4[] bind)
    {
        var shader = Resources.Load<Shader>(Dir + "NightHair");
        if (hairy == null || shader == null || !shader.isSupported) return;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var layer = new List<Vector3>(); var rest = new List<Vector3>(); var w = new List<BoneWeight>(); var t = new List<int>();

        // 머리카락 삼각형과, 헤어라인 바깥으로 1cm 남짓의 살 (잔머리가 성기게 덮는다)
        var edge = HairEdge(hairy, pos, nrm, tris);
        var map = new Dictionary<int, int>();
        var used = new List<int>();
        var hairTris = new List<int>();
        for (int i = 0; i < tris.Length; i += 3)
        {
            if (Mathf.Min(edge[tris[i]], Mathf.Min(edge[tris[i + 1]], edge[tris[i + 2]])) <= -HairFringe) continue;
            for (int k = 0; k < 3; k++)
            {
                int id;
                if (!map.TryGetValue(tris[i + k], out id)) { id = used.Count; map[tris[i + k]] = id; used.Add(tris[i + k]); }
                hairTris.Add(id);
            }
        }
        // 타래의 굴곡을 빛도 따르게 한다: 길이만 달라서는 윤곽만 울퉁불퉁하고 안쪽은 여전히 한 덩어리로 보였다 (12-22).
        // 노멀을 타래 높이의 기울기만큼 눕히고 (bump), 타래 높이를 셰이더에 넘겨 골을 어둡게 한다 (layer.z, NightHair.shader)
        var tuft = new float[pos.Length];
        var bump = new Vector3[pos.Length];
        foreach (int i in used)
        {
            float wgt = Mathf.InverseLerp(0.004f, 0.028f, edge[i]);
            tuft[i] = Mathf.Lerp(1f, Mathf.Lerp(0.5f, 2.7f, Tuft(pos[i])), wgt);
            var nn = nrm[i];
            var t1 = Vector3.Cross(nn, Mathf.Abs(nn.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            var t2 = Vector3.Cross(nn, t1);
            const float d = 0.004f;
            float g1 = (Tuft(pos[i] + t1 * d) - Tuft(pos[i] - t1 * d)) / (2f * d), g2 = (Tuft(pos[i] + t2 * d) - Tuft(pos[i] - t2 * d)) / (2f * d);
            bump[i] = (nn - (t1 * g1 + t2 * g2) * (ShellLength * 0.75f * 2.2f * TuftBump * wgt)).normalized;
        }
        for (int s = 1; s <= Shells; s++)
        {
            float h = s / (float)Shells;
            int b = v.Count;
            foreach (int i in used)
            {
                // 아래로 빗은 방향: 위쪽은 면을 따라 눕고 끝이 처진다
                var down = Vector3.down + nrm[i] * nrm[i].y;
                // 헤어라인으로 갈수록 짧다: 끝까지 같은 두께면 모자 챙처럼 턱이 진다
                float hv = hairy[i] > 0 ? hairy[i] / 255f : 0.8f;
                float len = ShellLength * (0.35f + 0.65f * hv) * Mathf.Lerp(0.3f, 1f, Mathf.InverseLerp(-HairFringe, 0.015f, edge[i])) * tuft[i];
                v.Add(pos[i] + (nrm[i] * h * 0.75f + down * (h * h * 0.8f)) * len);
                n.Add(Vector3.Slerp(nrm[i], bump[i], h)); u.Add(uv[i]); layer.Add(new Vector3(h + (1f - hv) * 0.5f, 0.25f + edge[i] * 8f, tuft[i])); rest.Add(pos[i]); w.Add(weights[i]);
            }
            foreach (int i in hairTris) t.Add(b + i);
        }
        if (cards != null)
        {
            int b = v.Count;
            for (int i = 0; i < cards.pos.Length; i++) { v.Add(cards.pos[i]); n.Add(cards.nrm[i]); u.Add(cards.uv[i]); layer.Add(new Vector3(0f, 1f, 1f)); rest.Add(cards.pos[i]); w.Add(cards.weights[i]); }
            foreach (int i in cards.tris) t.Add(b + i);
        }
        if (t.Count == 0) return;

        var mesh = new Mesh { name = face + "_hair" };
        if (v.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, u); mesh.SetUVs(1, layer); mesh.SetUVs(2, rest); mesh.SetTriangles(t, 0);
        mesh.boneWeights = w.ToArray();
        mesh.bindposes = bind;
        mesh.RecalculateBounds();
        var mat = new Material(shader) { name = "Hair_" + face };
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_HairColor", color);
        if (cards != null)
        {
            // 가닥 뿌리가 놓인 높이 (모델 좌표): 그 아래의 잔머리 층은 셰이더가 솎는다
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i < cards.pos.Length; i++)
                if (cards.uv[i].y < 0.001f) { lo = Mathf.Min(lo, cards.pos[i].y); hi = Mathf.Max(hi, cards.pos[i].y); }
            if (hi > lo) mat.SetVector("_LockY", new Vector4(lo, hi, 0f, 0f));
        }
        var r = new GameObject("Hair").AddComponent<SkinnedMeshRenderer>();
        r.transform.SetParent(root.transform, false);
        r.sharedMesh = mesh;
        r.bones = bones;
        r.rootBone = bones[0];
        r.localBounds = body.localBounds;
        r.sharedMaterial = mat;
    }

    // ------------------------------------------------------------ 손가락

    // 손 하나에 마디 두 개(손가락, 끝마디)를 더한다. 네 손가락이 함께 굽는다: 물건을 쥐고, 힘을 뺀 손은 조금 말린다.
    // 손(make_hand): 손목이 원점, 손끝이 팔 방향, 엄지가 +z. 손가락 뿌리는 키의 4.7%, 가운데 마디는 6.5%.
    static void AddFingers(ref Transform[] bones, ref Vector3[] at, Vector3[] pos, BoneWeight[] weights, float top)
    {
        var names = new List<Transform>(bones);
        var places = new List<Vector3>(at);
        foreach (var side in new[] { "L", "R" })
        {
            int hand = names.FindIndex(t => t.name == "Hand_" + side), low = names.FindIndex(t => t.name == "LowerArm_" + side);
            if (hand < 0 || low < 0) continue;
            Vector3 o = places[hand], dir = (places[hand] - places[low]).normalized;
            // 손의 앞뒤 가운데: 엄지가 없는 손끝 쪽에서 잰다
            float z = 0f; int n = 0;
            for (int i = 0; i < pos.Length; i++)
                if (weights[i].boneIndex0 == hand && Vector3.Dot(pos[i] - o, dir) > 0.070f * top) { z += pos[i].z; n++; }
            if (n < 10) continue;
            z /= n;
            int f1 = names.Count, f2 = names.Count + 1;
            for (int j = 0; j < 2; j++)
            {
                var b = new GameObject((j == 0 ? "Fingers_" : "Tips_") + side).transform;
                var p = o + dir * ((j == 0 ? 0.046f : 0.064f) * top);
                p.z = z;
                b.SetParent(j == 0 ? names[hand] : names[f1], false);
                b.localPosition = p - (j == 0 ? o : places[f1]);
                names.Add(b);
                places.Add(p);
            }
            for (int i = 0; i < pos.Length; i++)
            {
                if (weights[i].boneIndex0 != hand) continue;
                float d = Vector3.Dot(pos[i] - o, dir) / top;
                if (d < 0.038f || (pos[i].z - z) / top > 0.0275f) continue;   // 손바닥, 엄지
                float a = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.039f, 0.053f, d)), b = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.058f, 0.070f, d));
                weights[i] = new BoneWeight { boneIndex0 = hand, weight0 = 1 - a, boneIndex1 = f1, weight1 = a * (1 - b), boneIndex2 = f2, weight2 = a * b };
            }
        }
        bones = names.ToArray();
        at = places.ToArray();
    }
}
