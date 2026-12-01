using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Unity -batchmode -executeMethod CharacterCheck.Run -quit   (그래픽 필요, -nographics 금지)
// 신분증 사진으로 만든 3D 손님(Resources/Characters/*.bytes)을 모두 세워 앞·3/4·뒤·걷는 옆모습을 찍어 Logs/characters.png 로 모은다.
// 얼굴 확대(점·흉터 자리 포함)는 Logs/characters_faces.png. 로그: CHARCHECK made=… failed=…
public static class CharacterCheck
{
    const int W = 220, H = 400, FW = 200, FH = 240;

    [MenuItem("Tools/손님 모델/3D 손님 확인")]
    public static void Run()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.47f);
        var sun = new GameObject("Key").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.1f;
        sun.transform.rotation = Quaternion.Euler(30, 150, 0);
        var baseMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Customer.mat");
        if (baseMat == null) { Debug.LogError("CHARCHECK Customer.mat 없음"); return; }

        var faces = new List<string>();
        foreach (var f in Directory.GetFiles("Assets/Resources/Characters", "*.bytes"))
            faces.Add(Path.GetFileNameWithoutExtension(f));
        faces.Sort();

        var cam = new GameObject("Cam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.8f, 0.8f, 0.8f);
        cam.fieldOfView = 30;
        var rt = new RenderTexture(W, H, 24);
        var frt = new RenderTexture(FW, FH, 24);
        int views = 5;
        var sheet = new Texture2D(W * views, H * Mathf.Max(1, faces.Count), TextureFormat.RGB24, false);
        var fsheet = new Texture2D(FW * 2, FH * Mathf.Max(1, faces.Count), TextureFormat.RGB24, false);
        int made = 0; var failed = new List<string>();
        for (int i = 0; i < faces.Count; i++)
        {
            var t = CharacterModels.Template(faces[i], baseMat);
            if (t == null) { failed.Add(faces[i]); continue; }
            var m = Object.Instantiate(t);
            m.SetActive(true);
            var walk = m.GetComponent<ProceduralWalk>();
            float h = walk.height;
            // 점·흉터 자리에 빨간 점을 찍어 본다 (실제 게임은 이벤트의 단서만 붙인다)
            foreach (var tr in m.GetComponentsInChildren<Transform>())
                if (tr.name.StartsWith("mole_") || tr.name.StartsWith("scar_"))
                {
                    var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.DestroyImmediate(dot.GetComponent<Collider>());
                    dot.transform.SetParent(tr, false); dot.transform.localScale = Vector3.one * 0.012f;
                    dot.GetComponent<Renderer>().sharedMaterial = new Material(baseMat) { color = tr.name.StartsWith("scar") ? Color.magenta : Color.red };
                }
            walk.speed = 0; walk.Step(0.016f, 0);
            for (int v = 0; v < views; v++)
            {
                float yaw = new[] { 180f, 140f, 0f, 90f, 180f }[v];   // 카메라가 서는 방향 (180 = 손님 앞)
                if (v == 3) { walk.speed = 1.1f; for (int k = 0; k < 40; k++) walk.Step(0.02f, k * 0.02f); }
                var dir = Quaternion.Euler(0, yaw, 0) * Vector3.back;
                var center = new Vector3(0, h * 0.5f, 0);
                cam.transform.position = center - dir * (h * 2.1f);
                cam.transform.LookAt(center);
                if (v == 4)   // 걷는 앞모습
                {
                    cam.transform.position = center + Vector3.forward * h * 2.1f;
                    cam.transform.LookAt(center);
                }
                var ice = Frozen(m);
                Grab(cam, rt, sheet, v * W, (faces.Count - 1 - i) * H);
                Object.DestroyImmediate(ice);
            }
            // 얼굴 확대: 서 있는 앞, 3/4
            walk.speed = 0; for (int k = 0; k < 60; k++) walk.Step(0.05f, 0);
            var head = Find(m.transform, "FaceAnchor");
            var hc = head != null ? head.position + Vector3.forward * 0.05f : new Vector3(0, h * 0.93f, 0);
            for (int v = 0; v < 2; v++)
            {
                var d = Quaternion.Euler(0, v == 0 ? 0 : 35, 0) * Vector3.forward;
                cam.transform.position = hc + d * 0.9f;
                cam.transform.LookAt(hc);
                cam.fieldOfView = 18;
                var ice = Frozen(m);
                Grab(cam, frt, fsheet, v * FW, (faces.Count - 1 - i) * FH);
                Object.DestroyImmediate(ice);
                cam.fieldOfView = 30;
            }
            Object.DestroyImmediate(m);
            made++;
            Debug.Log("CHARCHECK " + faces[i] + " height=" + h.ToString("0.00") + " spots=" + Count(t.transform));
        }
        Directory.CreateDirectory("Logs");
        File.WriteAllBytes("Logs/characters.png", sheet.EncodeToPNG());
        File.WriteAllBytes("Logs/characters_faces.png", fsheet.EncodeToPNG());
        Debug.Log("CHARCHECK made=" + made + " failed=" + string.Join(",", failed));
    }

    // Unity -batchmode -executeMethod CharacterCheck.Counter -quit
    // 실제 매장 장면의 계산대 시점: 계산대 앞에 3D 손님(박 대리 f_02, 점 mole_left_brow)과 뒤에 걷는 손님 둘. → Logs/characters_counter.png
    public static void Counter()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowDistance = 20f;
        var world = Object.FindFirstObjectByType<StoreWorld>();
        var add = typeof(StoreWorld).GetMethod("AddModelFace", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var cam = Camera.main;
        var spot = world.counterSpot.position;
        var toCam = cam.transform.position - spot; toCam.y = 0;
        var face = Quaternion.LookRotation(toCam.normalized);
        Place(world, add, "f_02", spot, face, 0f, new[] { "mole_left_brow" });
        Place(world, add, "f_24", spot + face * new Vector3(-1.6f, 0, -2.2f), face * Quaternion.Euler(0, 70, 0), 1.0f, null);
        Place(world, add, "f_44", spot + face * new Vector3(1.4f, 0, -3.2f), face * Quaternion.Euler(0, -100, 0), 1.0f, null);

        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        for (int i = 0; i < 4; i++) cam.Render();
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        RenderTexture.active = null; cam.targetTexture = null;
        File.WriteAllBytes("Logs/characters_counter.png", tex.EncodeToPNG());
        Debug.Log("CHARCHECK counter done");
    }

    // Unity -batchmode -executeMethod CharacterCheck.Gait -quit
    // 걸음 한 주기를 옆·앞에서 8장씩: 걷기, 뛰기, 노인 → Logs/gait.png. 디딘 발의 미끄러짐도 잰다.
    public static void Gait()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.57f);
        var sun = new GameObject("Key").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.1f;
        sun.transform.rotation = Quaternion.Euler(35, 215, 0);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.position = new Vector3(0, -0.05f, 0); floor.transform.localScale = new Vector3(6, 0.1f, 6);
        var baseMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Customer.mat");
        floor.GetComponent<Renderer>().sharedMaterial = new Material(baseMat) { color = new Color(0.4f, 0.4f, 0.42f) };
        var cam = new GameObject("Cam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.8f, 0.8f, 0.8f); cam.fieldOfView = 24;
        var rt = new RenderTexture(W, H, 24);
        string[] who = { "f_02", "f_02", "f_17", "f_27", "f_22", "f_30", "clerk" };
        float[] v = { 1.4f, 3.4f, 3.4f, 1.6f, 1.4f, 1.0f, 1.8f };
        var sheet = new Texture2D(W * 8, H * 2 * who.Length, TextureFormat.RGB24, false);
        for (int i = 0; i < who.Length; i++)
        {
            var t = CharacterModels.Template(who[i], baseMat);
            if (t == null) continue;
            var m = Object.Instantiate(t); m.SetActive(true);
            var w = m.GetComponent<ProceduralWalk>();
            if (who[i] == "f_30") { w.strideScale = 0.68f; w.stoop = 11f; w.armScale = 0.5f; }
            w.speed = v[i];
            var fc = typeof(ProceduralWalk).GetField("cycle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            for (int k = 0; k < 200; k++) w.Step(0.01f, k * 0.01f);
            float c0 = (float)fc.GetValue(w); w.Step(0.01f, 2f); float perSec = ((float)fc.GetValue(w) - c0) / 0.01f;   // 1초에 몇 주기
            fc.SetValue(w, 0f);
            var fl = Find(m.transform, "Foot_L"); float worst = 0, low = 9; int n = 0; float prev = float.NaN;
            for (int k = 0; k < 160; k++) { float dt = 1f / perSec / 160f; w.Step(dt, 2f); }
            for (int f = 0; f < 8; f++)
            {
                var ice = Frozen(m);
                for (int view = 0; view < 2; view++)
                {
                    var c = new Vector3(0, w.height * 0.5f, 0);
                    cam.transform.position = c + (view == 0 ? Vector3.right : new Vector3(0.35f, 0, 1f).normalized) * w.height * 2.7f;
                    cam.transform.LookAt(c);
                    Grab(cam, rt, sheet, f * W, (who.Length * 2 - 1 - i * 2 - view) * H);
                }
                Object.DestroyImmediate(ice);
                for (int k = 0; k < 20; k++)
                {
                    float dt = 1f / perSec / 160f; w.Step(dt, 2f + f);
                    float cyc = (float)fc.GetValue(w); cyc -= Mathf.Floor(cyc);
                    var sole = fl.position; low = Mathf.Min(low, sole.y);
                    if (cyc > 0.13f && cyc < (w.Running ? 0.18f : 0.30f)) { if (!float.IsNaN(prev)) { worst = Mathf.Max(worst, Mathf.Abs(sole.z - prev + v[i] * dt) / dt); n++; } prev = sole.z; } else prev = float.NaN;
                }
            }
            Debug.Log("GAIT " + who[i] + " v=" + v[i] + " steps/s=" + (perSec * 2f).ToString("0.00") + " spread=" + w.armSpread.ToString("0.0") + " slide=" + (worst / v[i] * 100f).ToString("0.0") + "% n=" + n + " ankleLow=" + low.ToString("0.000"));
            Object.DestroyImmediate(m);
        }
        File.WriteAllBytes("Logs/gait.png", sheet.EncodeToPNG());
        Debug.Log("GAIT done");
    }

    static void Place(StoreWorld world, System.Reflection.MethodInfo add, string face, Vector3 at, Quaternion rot, float speed, string[] marks)
    {
        var t = CharacterModels.Template(face, world.customerMaterial);
        var m = Object.Instantiate(t);
        m.SetActive(true);
        m.transform.SetPositionAndRotation(at, rot);
        var walk = m.GetComponent<ProceduralWalk>();
        walk.speed = speed;
        for (int k = 0; k < 30; k++) walk.Step(0.02f, k * 0.02f);
        var bounds = new Bounds(m.transform.position + Vector3.up * walk.height / 2, new Vector3(0.5f, walk.height, 0.3f));
        add.Invoke(world, new object[] { m.transform, bounds, marks, false });
    }

    // 배치 모드에서는 한 프레임 안에서 스킨이 다시 계산되지 않는다: 지금 자세를 굳은 메시로 구워 그린다
    static GameObject Frozen(GameObject m)
    {
        var skin = m.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var mesh = new Mesh();
        skin.BakeMesh(mesh);
        var go = new GameObject("Frozen");
        go.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = skin.sharedMaterial;
        skin.enabled = false;
        return go;
    }

    static void Grab(Camera cam, RenderTexture rt, Texture2D sheet, int x, int y)
    {
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        sheet.ReadPixels(new Rect(0, 0, rt.width, rt.height), x, y);
        RenderTexture.active = null;
        cam.targetTexture = null;
    }

    static Transform Find(Transform t, string n)
    {
        foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == n) return c;
        return null;
    }

    static int Count(Transform t)
    {
        int n = 0;
        foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name.StartsWith("mole_") || c.name.StartsWith("scar_")) n++;
        return n;
    }
}
