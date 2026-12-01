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

        var r = new BinaryReader(new MemoryStream(data.bytes));
        if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "CHR1") { Debug.LogWarning("손님 모델 형식이 다름: " + face); return null; }
        int nv = r.ReadInt32(), nt = r.ReadInt32(), nb = r.ReadInt32(), ns = r.ReadInt32();
        var pos = new Vector3[nv]; var nrm = new Vector3[nv]; var uv = new Vector2[nv];
        for (int i = 0; i < nv; i++) pos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        for (int i = 0; i < nv; i++) nrm[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        for (int i = 0; i < nv; i++) uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
        var bi = r.ReadBytes(nv * 4);
        var weights = new BoneWeight[nv];
        for (int i = 0; i < nv; i++)
            weights[i] = new BoneWeight
            {
                boneIndex0 = bi[i * 4], boneIndex1 = bi[i * 4 + 1], boneIndex2 = bi[i * 4 + 2], boneIndex3 = bi[i * 4 + 3],
                weight0 = r.ReadSingle(), weight1 = r.ReadSingle(), weight2 = r.ReadSingle(), weight3 = r.ReadSingle(),
            };
        var tris = new int[nt * 3];
        for (int i = 0; i < tris.Length; i++) tris[i] = r.ReadInt32();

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

        var mesh = new Mesh { name = face };
        if (nv > 65535) mesh.indexFormat = IndexFormat.UInt32;
        mesh.vertices = pos; mesh.normals = nrm; mesh.uv = uv; mesh.triangles = tris;
        mesh.boneWeights = weights;
        var bind = new Matrix4x4[nb];
        for (int i = 0; i < nb; i++) bind[i] = Matrix4x4.Translate(-at[i]);   // 뼈는 돌지 않은 채 모델 공간에 있다
        mesh.bindposes = bind;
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
        var mat = new Material(baseMaterial) { name = "Character_" + face, color = Color.white, mainTexture = tex };
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.12f);
        skin.sharedMaterial = mat;

        // 팔을 내렸을 때 손이 허벅지·옷에 파묻히지 않게 벌릴 각도: 손 높이에서 몸통이 얼마나 나왔는지로 정한다
        float spread = 6f;
        {
            int up = System.Array.FindIndex(bones, t => t.name == "UpperArm_R"), hand = System.Array.FindIndex(bones, t => t.name == "Hand_R");
            if (up >= 0 && hand >= 0)
            {
                float len = Vector3.Distance(at[up], at[hand]), lowY = at[up].y - len * 1.25f, highY = at[up].y - len * 0.55f, wide = 0f;
                for (int i = 0; i < nv; i++)
                {
                    string n = bones[weights[i].boneIndex0].name;
                    if (n.Contains("Arm") || n.StartsWith("Hand") || pos[i].y < lowY || pos[i].y > highY) continue;
                    float depth = at[up].y - pos[i].y;
                    wide = Mathf.Max(wide, Mathf.Atan2(Mathf.Abs(pos[i].x) + 0.030f - at[up].x, depth) * Mathf.Rad2Deg);
                }
                spread = Mathf.Clamp(wide, 4f, 15f);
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
            // 안경테가 FaceAnchor 앞 0.108k 에 걸린다 → 눈보다 1.2cm 앞
            anchor.position = new Vector3(mid.x, mid.y, mid.z - 0.096f * k);
            anchor.localScale = Vector3.one * k;
            foreach (var s in spots)
            {
                if (s.Key.StartsWith("eye_")) continue;
                var spot = new GameObject(s.Key).transform;
                spot.SetParent(head, false);
                spot.position = s.Value + Vector3.forward * 0.002f;
            }
        }
        if (IdPhoto.PaintedGlasses(face))
        {
            // 텍스처에 안경이 그려져 있다: 빈 Glasses 를 두어 안경테를 덧씌우지 않게 한다
            var g = new GameObject("Glasses").transform;
            g.SetParent(head != null ? head : root.transform, false);
        }
        var walk = root.AddComponent<ProceduralWalk>();
        walk.height = height;
        walk.armSpread = spread;
        return root;
    }
}
