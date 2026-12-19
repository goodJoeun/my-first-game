using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static SynthClips;

// 깜짝 놀라는 일의 3D 쪽 (JumpRules, 12-15). 예고 없이, 크게, 가까이서. 판정 영역이 없고 끝나면 모두 제자리로 돌아온다.
// 계산대 쪽(desk_rise)은 StoreWorld.CounterPiece.cs, 다가오는 것은 StoreWorld.Creeper.cs.
public partial class StoreWorld
{
    string jumpNote;
    Vector3? jumpCarAt;              // 흔들리는 차의 원래 자리
    Transform jumpCar;
    readonly List<KeyValuePair<Renderer, Material>> jumpLamps = new List<KeyValuePair<Renderer, Material>>();
    readonly List<Renderer> jumpHidden = new List<Renderer>();   // 움직이는 대역으로 바꾼 동안 감춘 것
    readonly List<Material> jumpMats = new List<Material>();
    Transform jumpBag;
    Vector3 jumpBagAt;
    Quaternion jumpBagRot;
    int jumpDoor = -1;
    bool jumpTorchOff;
    float jumpTorchCap = 1f;                                      // 코앞의 얼굴을 비출 때 손전등을 줄인다 (StoreWorld.Outside.cs)
    readonly List<Transform> jumpFlares = new List<Transform>();  // 켜진 전조등의 눈부심

    public string TakeJumpNote() { var n = jumpNote; jumpNote = null; return n; }

    // kind 를 지금 해 본다. 내가 그 앞에 있지 않으면 false
    public bool Jump(string kind, int level)
    {
        var cam = Camera.main;
        if (cam == null || storeRoot == null || walker == null || !patrolling || darkScare != 0) return false;
        switch (kind)
        {
            case "out_bag_lunge": return BagLunge(cam, level);
            case "out_car_start": return CarStart(cam, level);
            case "out_door_bang": return DoorBang(cam, level);
            case "cooler_burst": return CoolerBurst(cam, level);
            case "neck_turn": case "rush_prints": case "freeze_behind":
            case "glass_lag": case "phone_front": case "silent_knob": return JumpMore(kind, level, cam);   // StoreWorld.JumpMore.cs
        }
        return false;
    }

    // EndScares 에서
    void EndJump()
    {
        EndCreeper();
        EndJumpMore();
        if (jumpBag != null) jumpBag.SetPositionAndRotation(jumpBagAt, jumpBagRot);
        jumpBag = null;
        foreach (var kv in jumpLamps) if (kv.Key != null) kv.Key.sharedMaterial = kv.Value;
        jumpLamps.Clear();
        if (jumpCar != null && jumpCarAt.HasValue) { jumpCar.position = jumpCarAt.Value; jumpCar.rotation = Quaternion.identity; }
        jumpCar = null;
        jumpCarAt = null;
        foreach (var r in jumpHidden) if (r != null) r.enabled = true;
        jumpHidden.Clear();
        foreach (var m in jumpMats) if (m != null) Destroy(m);
        jumpMats.Clear();
        if (jumpDoor >= 0) SetFridgeDoor(jumpDoor, 0f);
        jumpDoor = -1;
        jumpTorchCap = 1f;
        foreach (var f in jumpFlares) if (f != null) Destroy(f.gameObject);
        jumpFlares.Clear();
        if (jumpTorchOff) { jumpTorchOff = false; SetFlashlight(true); }
        jumpNote = null;
    }

    // 놀라는 순간: 배경 소리를 잠깐 죽인다. 예전엔 jump_hit(쿵 + 어긋난 높은 음)도 냈으나 12-19 뺐다
    // (TV 예능 효과음 같다는 평가). 놀람은 그 장면 자체의 소리(유리 두드림·쾅 등)와 정적으로 낸다. volume 은 이제 안 쓴다.
    void JumpHit(float volume) { Hush(2.5f); }

    // ------------------------------------------------------------ 쓰레기봉투가 튄다

    bool BagLunge(Camera cam, int level)
    {
        if (!outsideMode || jumpBag != null) return false;
        var eye = cam.transform.position;
        Transform bag = null;
        float best = 3.1f;
        foreach (var t in storeRoot.GetComponentsInChildren<Transform>())
        {
            if (t.name != "Prop_Trash") continue;
            float d = Flat(eye, t.position);
            if (d < 1.5f || d >= best || !OnScreen(cam, t.position + Vector3.up * 0.3f, 0.06f, 0.02f) || !LineClear(eye, t.position + Vector3.up * 0.5f, 0.6f)) continue;
            best = d;
            bag = t;
        }
        if (bag == null) return false;
        jumpBag = bag;
        jumpBagAt = bag.position;
        jumpBagRot = bag.rotation;
        Run(BagLungeRun(bag, level));
        LastScareNote = "out_bag_lunge@" + level + " d=" + best.ToString("F1");
        return true;
    }

    // 나를 향해 hop 높이로 튀어 stop 앞까지
    IEnumerator BagHop(Transform bag, float stop, float far, float sec)
    {
        var cam = Camera.main;
        if (cam == null || bag == null) yield break;
        var from = bag.position;
        var to = cam.transform.position - from;
        to.y = 0f;
        float go = Mathf.Clamp(to.magnitude - stop, 0.15f, far);
        var dir = to.normalized;
        var axis = Vector3.Cross(Vector3.up, dir);
        var rot = bag.rotation;
        for (float t = 0f; t < sec && bag != null; t += Time.deltaTime)
        {
            float k = t / sec, e = 1f - (1f - k) * (1f - k);
            bag.position = from + dir * go * e + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.26f;
            bag.rotation = Quaternion.AngleAxis(Mathf.Sin(k * Mathf.PI) * 26f, axis) * rot;
            yield return null;
        }
        if (bag == null) yield break;
        bag.position = from + dir * go;
        bag.rotation = Quaternion.AngleAxis(6f, axis) * rot;
        ScareSound(bag.position, Rustle(2), 0.8f, 1.5f, 16f).pitch = 0.8f;
    }

    // 안에서 무언가 몸부림친다
    IEnumerator BagWrithe(Transform bag, float sec)
    {
        if (bag == null) yield break;
        var at = bag.position;
        var rot = bag.rotation;
        float next = 0f;
        for (float t = 0f; t < sec && bag != null; t += Time.deltaTime)
        {
            float a = 1f - t / sec;
            bag.rotation = rot * Quaternion.Euler(Mathf.Sin(t * 41f) * 9f * a, Mathf.Sin(t * 29f + 1f) * 7f * a, Mathf.Sin(t * 35f + 2f) * 9f * a);
            bag.position = at + new Vector3(Mathf.Sin(t * 53f), 0f, Mathf.Cos(t * 47f)) * 0.018f * a;
            if (t >= next) { next = t + 0.22f; ScareSound(at, Rustle(Random.Range(0, 3)), 0.55f * a + 0.15f, 1.2f, 12f).pitch = Random.Range(0.9f, 1.25f); }
            yield return null;
        }
        if (bag != null) bag.SetPositionAndRotation(at, rot);
    }

    IEnumerator BagLungeRun(Transform bag, int level)
    {
        ScareSound(bag.position + Vector3.up * 0.3f, Rustle(1), 1f, 2.5f, 20f).pitch = 1.1f;
        JumpHit(0.85f);
        yield return BagHop(bag, 0.95f, 1.1f, 0.17f);
        Gaze(() => bag != null ? bag.position + Vector3.up * 0.3f : jumpBagAt, 1.4f, () => bag != null && !scareLetGo, 7f);
        yield return BagWrithe(bag, 1.3f);
        if (level >= 2)
        {
            // 조용하다. 끝난 줄 알았을 때 한 번 더
            yield return new WaitForSeconds(Random.Range(1.5f, 2.3f));
            ScareSound(bag.position + Vector3.up * 0.3f, Rustle(1), 1f, 2.5f, 20f).pitch = 1.3f;
            JumpHit(0.7f);
            yield return BagHop(bag, 0.62f, 0.9f, 0.13f);
            yield return BagWrithe(bag, 0.5f);
        }
        LetGo();
        jumpNote = level >= 2
            ? Lang.T("쓰레기봉투가 발치까지 두 번 튀어 왔다. 묶은 매듭은 그대로다.")
            : Lang.T("쓰레기봉투가 나를 향해 튀었다. 쥐였을 거다. …쥐치고는 컸다.");
        // 눈을 떼면 제자리로
        uneaseRuns.Add(StartCoroutine(BagBack(bag)));
    }

    IEnumerator BagBack(Transform bag)
    {
        for (float away = 0f; away < 2f && bag != null;)
        {
            var cam = Camera.main;
            away = cam == null || !OnScreen(cam, bag.position, -0.15f, -0.15f) && !OnScreen(cam, jumpBagAt, -0.15f, -0.15f) ? away + Time.deltaTime : 0f;
            yield return null;
        }
        if (bag != null && bag == jumpBag) bag.SetPositionAndRotation(jumpBagAt, jumpBagRot);
        jumpBag = null;
    }

    // ------------------------------------------------------------ 뒷마당 차에 시동이 걸린다

    bool CarStart(Camera cam, int level)
    {
        if (!outsideMode || propsRoot == null) return false;
        var car = propsRoot.Find("Prop_Car");
        if (car == null) return false;
        var eye = cam.transform.position;
        var b = CarBounds();
        // 차 앞쪽(+x, 골목에서 들어오는 길)이나 옆을 지날 때. 차가 화면 가장자리에라도 있어야 한다
        float d = Vector3.Distance(new Vector3(eye.x, 0f, eye.z), b.ClosestPoint(new Vector3(eye.x, b.min.y, eye.z)));
        if (eye.z > OutsideLayout.StoreBack || d > 3.4f || d < 0.4f || !OnScreen(cam, b.center, -0.1f, -0.2f) || !LineClear(eye, new Vector3(b.max.x - 0.3f, 1.5f, b.center.z), 0.6f)) return false;
        Run(CarStartRun(car, b, level));
        LastScareNote = "out_car_start@" + level + " d=" + d.ToString("F1");
        return true;
    }

    void CarLamps(Transform car, bool on)
    {
        if (jumpLamps.Count == 0)
        {
            var head = Glow(new Color(1f, 0.96f, 0.85f), 3.6f);   // 7 이면 번짐(bloom)이 차 앞을 덮었다 (12-16)
            var tail = Glow(new Color(0.9f, 0.05f, 0.03f), 2.4f);
            jumpMats.Add(head);
            jumpMats.Add(tail);
            foreach (var r in car.GetComponentsInChildren<Renderer>())
                if (r.name == "Car_Light") jumpLamps.Add(new KeyValuePair<Renderer, Material>(r, r.sharedMaterial));
        }
        foreach (var kv in jumpLamps)
            if (kv.Key != null) kv.Key.sharedMaterial = !on ? kv.Value : jumpMats[kv.Key.bounds.center.x > car.position.x ? 0 : 1];
        CarFlares(on, 1f);
    }

    const float CarStartBeamScale = 0.5f;
    static Texture2D flareTex;
    // 12-16 평가: 가장 큰 겹(4.4m, 0.45)이 차 앞쪽을 하얗게 덮어 차 모양이 안 보였다. 번짐을 줄여 차체가 남게
    static readonly Vector2[] FlareSize = { new Vector2(0.42f, 0.36f), new Vector2(1.05f, 0.85f), new Vector2(2.1f, 1.45f) };
    static readonly float[] FlareAlpha = { 0.95f, 0.5f, 0.18f };

    static Texture2D FlareTex()
    {
        if (flareTex != null) return flareTex;
        const int s = 128;
        flareTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "JumpFlare" };
        var px = new Color32[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                px[y * s + x] = new Color32(255, 255, 255, (byte)(Mathf.Pow(a, 2.2f) * 255f));
            }
        flareTex.SetPixels32(px);
        flareTex.Apply(false);
        return flareTex;
    }

    // 어둠에 익은 눈에 정면으로 들어오는 전조등: 등마다 번지는 빛 세 겹 (앞에서 볼 때만)
    void CarFlares(bool on, float k)
    {
        if (jumpFlares.Count == 0)
        {
            if (!on) return;
            foreach (var kv in jumpLamps)
            {
                if (kv.Key == null || kv.Key.bounds.center.x < jumpCarAt.Value.x) continue;
                for (int i = 0; i < FlareSize.Length; i++)
                {
                    var m = new Material(Shader.Find("Sprites/Default")) { mainTexture = FlareTex(), name = "JumpFlare" };
                    jumpMats.Add(m);
                    var q = FlatQuad("JumpFlare", storeRoot, m).transform;
                    q.position = kv.Key.bounds.center + Vector3.right * 0.07f;
                    q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    m.color = new Color(1f, 0.97f, 0.88f, FlareAlpha[i]);
                    jumpFlares.Add(q);
                }
            }
        }
        var cam = Camera.main;
        for (int i = 0; i < jumpFlares.Count; i++)
        {
            var q = jumpFlares[i];
            if (q == null || cam == null) continue;
            var to = cam.transform.position - q.position;
            float face = Mathf.Clamp01(to.normalized.x * 2.2f);
            q.gameObject.SetActive(on && face > 0.02f);
            q.rotation = Quaternion.LookRotation(-to);
            q.localScale = (Vector3)FlareSize[i % FlareSize.Length] * Mathf.Max(0.05f, face * k) + Vector3.forward;
        }
    }

    // 전조등 빛: 앞범퍼에서 나 있는 쪽으로 (내가 앞에 없으면 곧장 앞)
    void CarBeam(Transform car, bool on, float power)
    {
        EnsureCarBeam();
        if (!on) { carBeam.intensity = CarBeamOff; carBeam.transform.position = new Vector3(0, -50f, 0); return; }
        var from = car.position + new Vector3(2.25f, 0.72f, 0f);
        var cam = Camera.main;
        var dir = cam != null ? cam.transform.position - from : Vector3.right;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.04f ? dir.normalized : Vector3.right;
        if (dir.x < 0.45f) dir = new Vector3(0.75f, 0f, dir.z >= 0f ? 0.66f : -0.66f);
        // 눈높이로 곧장 쏘면 화면이 하얗게 날아간다 (12-16): 내 발치 앞 바닥을 비추고, 세기도 반쯤
        carBeam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(dir + Vector3.down * 0.2f));
        carBeam.intensity = power * CarStartBeamScale;
    }

    IEnumerator CarStartRun(Transform car, Bounds b, int level)
    {
        jumpCar = car;
        jumpCarAt = car.position;
        var hood = new Vector3(b.max.x - 0.5f, 0.8f, b.center.z);
        // 시동 모터 소리 0.5초 (무슨 소리인지 알아차리는 순간)
        var crank = ScareSound(hood, CarStartClip(), 0.75f, 4f, 45f);   // 경적과 겹쳐 찢어졌다 (12-16 재평가)
        crank.pitch = 1f;
        yield return new WaitForSeconds(0.5f);
        // 걸렸다: 전조등·경적·떨림이 한꺼번에
        CarLamps(car, true);
        CarBeam(car, true, 13f);
        var horn = ScareSound(hood, HornClip(), 0.7f, 5f, 60f, true);
        horn.pitch = 0.94f;
        JumpHit(0.8f);
        Gaze(() => hood + Vector3.up * 0.2f, 1.6f, () => !scareLetGo, 9f);
        float run = level >= 2 ? 1.7f : 2.1f;
        for (float t = 0f; t < run && car != null; t += Time.deltaTime)
        {
            car.position = jumpCarAt.Value + new Vector3(0f, Mathf.Abs(Mathf.Sin(t * 38f)) * 0.008f, Mathf.Sin(t * 44f) * 0.006f);
            car.rotation = Quaternion.Euler(Mathf.Sin(t * 31f) * 0.5f, 0f, Mathf.Sin(t * 27f + 1f) * 0.35f);
            CarBeam(car, true, 13f * (0.85f + 0.15f * Mathf.Sin(t * 23f)));
            CarFlares(true, 0.92f + 0.08f * Mathf.Sin(t * 23f));
            yield return null;
        }
        // 뚝
        if (horn != null) Destroy(horn.gameObject);
        if (crank != null) crank.Stop();
        ScareSound(hood, BreakerClunk(), 0.7f, 2f, 18f);
        CarLamps(car, false);
        CarBeam(car, false, 0f);
        if (car != null) { car.position = jumpCarAt.Value; car.rotation = Quaternion.identity; }
        bool who = false;
        if (level >= 2)
        {
            // 깜깜하고 조용하다. 전조등이 한 번 더: 차와 나 사이에 누가 서 있다
            if (FlashlightLit) { jumpTorchOff = true; SetFlashlight(false); }
            yield return new WaitForSeconds(Random.Range(1.5f, 2.1f));
            var cam = Camera.main;
            if (cam != null)
            {
                var eye = cam.transform.position;
                var nose = new Vector3(b.max.x + 0.3f, 0f, b.center.z);
                var to = FlatDir(nose - eye);
                float gap = Flat(eye, nose);
                var at = new Vector3(eye.x, 0f, eye.z) + to * Mathf.Clamp(gap * 0.55f, 1.15f, 2.2f);
                var fig = Figure(storeRoot, at, 0f, FigureDark, ScareLayer);
                foreach (var c in fig.GetComponentsInChildren<Collider>(true)) Destroy(c);
                scareProps.Add(fig.gameObject);
                FaceMe(fig, eye);
                GlintEyes(fig, 0.011f);
                who = true;
                Gaze(at + Vector3.up * 1.5f, 0.3f);
                CarLamps(car, true);
                CarBeam(car, true, 15f);
                ScareSound(at + Vector3.up * 1.5f, LungeShriekClip(), 0.8f, 2f, 20f);
                JumpHit(0.9f);
                LastScareNote = "out_car_start_who";
                yield return new WaitForSeconds(0.42f);
                CarLamps(car, false);
                CarBeam(car, false, 0f);
                Destroy(fig.gameObject);
                yield return new WaitForSeconds(0.4f);
            }
            if (jumpTorchOff) { jumpTorchOff = false; SetFlashlight(true); }
        }
        LetGo();
        jumpNote = who
            ? Lang.T("전조등이 꺼지기 직전, 차와 나 사이에 누가 서 있었다.")
            : Lang.T("뒷마당 차에 혼자 시동이 걸렸다 꺼졌다. 운전석은 비어 있다.");
    }

    // ------------------------------------------------------------ 뒷문을 안에서 친다

    bool DoorBang(Camera cam, int level)
    {
        if (!outsideMode || outsideRoot == null) return false;
        var eye = cam.transform.position;
        var door = OutsideLayout.BackDoor;
        float d = Flat(eye, door);
        if (eye.z > OutsideLayout.StoreBack || d > 2.9f || !OnScreen(cam, door, -0.15f, -0.2f)) return false;
        var src = FindNamed("Back_Door");
        if (src == null) return false;
        Run(DoorBangRun(src, level));
        LastScareNote = "out_door_bang@" + level + " d=" + d.ToString("F1");
        return true;
    }

    Renderer FindNamed(string name)
    {
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.name == name) return r;
        return null;
    }

    IEnumerator DoorBangRun(Renderer src, int level)
    {
        // 장면의 문은 한 덩어리로 합쳐져 있어(정적 배칭) 움직이지 않는다: 같은 크기의 대역을 세우고 감춘다
        var b = src.bounds;
        var hinge = new GameObject("Scare_BackDoor").transform;
        scareProps.Add(hinge.gameObject);
        hinge.position = new Vector3(b.min.x, b.center.y, b.center.z);
        var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        Destroy(leaf.GetComponent<Collider>());
        leaf.SetParent(hinge, false);
        leaf.position = b.center;
        leaf.localScale = b.size;
        leaf.GetComponent<Renderer>().sharedMaterial = src.sharedMaterial;
        var hole = Part(PrimitiveType.Quad, hinge, Vector3.zero, new Vector3(b.size.x * 0.97f, b.size.y * 0.98f, 1f), glowMaterial, Color.black);
        hole.transform.position = new Vector3(b.center.x, b.center.y, b.max.z - 0.008f);
        hole.transform.SetParent(null, true);
        scareProps.Add(hole);
        jumpHidden.Add(src);
        src.enabled = false;
        var knob = FindNamed("Back_Door_Handle");
        if (knob != null)
        {
            var k = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            Destroy(k.GetComponent<Collider>());
            k.SetParent(hinge, false);
            k.position = knob.bounds.center;
            k.localScale = knob.bounds.size;
            k.GetComponent<Renderer>().sharedMaterial = knob.sharedMaterial;
            jumpHidden.Add(knob);
            knob.enabled = false;
        }
        var at = b.center;
        Gaze(at + Vector3.up * 0.35f, 1.3f, () => !scareLetGo, 9f);
        float[] gaps = { 0.3f, 0.2f, 0.24f, 0.15f, 0.5f };
        for (int i = 0; i < gaps.Length; i++)
        {
            ScareSound(at, MetalBangClip(), 1f, 4f, 40f).pitch = 0.92f + 0.05f * (i % 3);
            if (i == 0) JumpHit(0.75f);
            for (float t = 0f; t < gaps[i]; t += Time.deltaTime)
            {
                hinge.localRotation = Quaternion.Euler(0f, 7f * Mathf.Exp(-t * 16f) * Mathf.Cos(t * 60f), 0f);
                yield return null;
            }
        }
        hinge.localRotation = Quaternion.identity;
        if (level >= 2)
        {
            // 조용하다. 문이 스르르 열린다. 안은 깜깜하다 … 쾅
            yield return new WaitForSeconds(1.4f);
            ScareSound(at, NailScrapeClip(), 0.35f, 2f, 18f).pitch = 0.5f;
            for (float t = 0f; t < 2.3f; t += Time.deltaTime) { hinge.localRotation = Quaternion.Euler(0f, 38f * Mathf.SmoothStep(0f, 1f, t / 2.3f), 0f); yield return null; }
            ScareSound(at, BreathClip(), 0.8f, 1.5f, 12f).pitch = 0.8f;
            yield return new WaitForSeconds(1.2f);
            for (float t = 0f; t < 0.09f; t += Time.deltaTime) { hinge.localRotation = Quaternion.Euler(0f, 38f * (1f - t / 0.09f), 0f); yield return null; }
            hinge.localRotation = Quaternion.identity;
            ScareSound(at, MetalBangClip(), 1f, 5f, 45f).pitch = 0.8f;
            JumpHit(1f);
            yield return new WaitForSeconds(0.7f);
        }
        Destroy(hinge.gameObject);
        Destroy(hole);
        foreach (var r in jumpHidden) if (r != null) r.enabled = true;
        jumpHidden.Clear();
        LetGo();
        jumpNote = level >= 2
            ? Lang.T("뒷문이 혼자 열렸다 닫혔다. 늘 잠가 두는 문이다.")
            : Lang.T("잠긴 뒷문을 안에서 누가 쳤다. 매장엔 나뿐인데.");
    }

    // ------------------------------------------------------------ 냉장고 문이 안에서 걷어차인다

    bool CoolerBurst(Camera cam, int level)
    {
        if (outsideMode || InWalkIn || InStorage || jumpDoor >= 0) return false;
        var eye = cam.transform.position;
        float front = StoreLayout.FridgeFrontX - eye.x;
        if (front < 0.7f || front > 2.2f) return false;
        int k = -1;
        float best = 0.75f;
        foreach (var kv in fridgeDoors)
        {
            float dz = Mathf.Abs(StoreLayout.FridgeDoorZ(kv.Key) - eye.z);
            if (dz < best && doorNow[kv.Key] < 1f) { best = dz; k = kv.Key; }
        }
        if (k < 0) return false;
        var mid = new Vector3(StoreLayout.FridgeFrontX, 1.2f, StoreLayout.FridgeDoorZ(k));
        if (!OnScreen(cam, mid, 0.08f, 0.02f) || Vector3.Angle(FlatDir(cam.transform.forward), Vector3.right) > 55f) return false;
        jumpDoor = k;
        Run(CoolerBurstRun(k, mid, level));
        LastScareNote = "cooler_burst@" + level + " door " + k;
        return true;
    }

    IEnumerator CoolerBurstRun(int k, Vector3 mid, int level)
    {
        bool dark = level >= 2 && !blackout;
        ScareSound(mid, GlassSlamClip(), 1f, 3f, 25f);
        JumpHit(0.9f);
        if (dark) { darkScare = 1; SetLights(0.05f); }
        var cans = new List<Transform>();
        var rolls = new List<Coroutine>();
        for (int i = 0; i < 6; i++)
        {
            float r, half;
            var can = ScareCan(out r, out half);
            can.position = mid + new Vector3(0.08f, (i % 3 - 1) * 0.3f, Random.Range(-0.28f, 0.28f));
            can.rotation = Random.rotation;
            cans.Add(can);
            scareRuns.Add(StartCoroutine(FlyCan(can, r, new Vector3(-Random.Range(1.5f, 3.1f), Random.Range(0.4f, 1.9f), Random.Range(-0.9f, 0.9f)), i < 3)));
        }
        for (float t = 0f; t < 0.11f; t += Time.deltaTime) { SetFridgeDoor(k, 74f * t / 0.11f); yield return null; }
        SetFridgeDoor(k, 74f);
        Gaze(mid, 1.2f, () => !scareLetGo, 6f);
        if (dark)
        {
            yield return new WaitForSeconds(0.4f);
            SetLights(1f);
            ScareSound(mid + Vector3.up, TubeTinkClip(), 0.5f, 2f, 16f);
            darkScare = 0;
        }
        yield return new WaitForSeconds(1.3f);
        // 되튄 문이 천천히 닫힌다
        for (float t = 0f; t < 1.8f; t += Time.deltaTime) { SetFridgeDoor(k, 74f * (1f - Mathf.SmoothStep(0f, 1f, t / 1.8f))); yield return null; }
        SetFridgeDoor(k, 0f);
        jumpDoor = -1;
        ScareSound(mid, LidThump(), 0.5f, 1.5f, 12f);
        LetGo();
        jumpNote = Lang.T("냉장고 문이 안에서 걷어찬 듯 열렸다. 유리 뒤는 음료 줄뿐이다.");
    }

    // 튀어나와 바닥에 두어 번 튄 다음 구른다
    IEnumerator FlyCan(Transform can, float r, Vector3 vel, bool loud)
    {
        var spin = Random.onUnitSphere * 900f;
        int bounces = 0;
        for (float t = 0f; t < 2.5f && can != null; t += Time.deltaTime)
        {
            vel += Vector3.down * 9.8f * Time.deltaTime;
            can.position += vel * Time.deltaTime;
            can.Rotate(spin * Time.deltaTime, Space.World);
            if (can.position.y <= r && vel.y < 0f)
            {
                can.position = new Vector3(can.position.x, r, can.position.z);
                if (loud || bounces == 0) ScareSound(can.position, CanHit(), bounces == 0 ? 0.8f : 0.4f, 1.4f, 16f);
                vel = new Vector3(vel.x * 0.7f, -vel.y * 0.3f, vel.z * 0.7f);
                spin *= 0.4f;
                if (++bounces >= 2) break;
            }
            yield return null;
        }
        if (can == null) yield break;
        vel.y = 0f;
        var dir = vel.sqrMagnitude > 0.01f ? vel.normalized : Vector3.left;
        can.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Cross(Vector3.up, dir).normalized);
        var roll = RollCan(can, r, dir, Random.Range(0.5f, 1.1f), 0.8f, false, 0.25f);
        while (roll.MoveNext()) yield return roll.Current;
    }

    // ------------------------------------------------------------ 창에서 떨어진다 (out_window_face, StoreWorld.OutsideFear.UpdateWindow)

    // 올려다보던 창에 불이 꺼진 다음, 그 밑 내 앞에 떨어진다. 엎어진 채 있다가 고개를 홱 들고, 손전등이 깜빡이자 없다
    bool WindowFall(Vector3 window, Vector3 normal, Vector3 me)
    {
        var feet = new Vector3(window.x, 0f, window.z) + FlatDir(normal) * 1.5f;
        if (!OutsideLayout.Walkable(feet)) return false;
        float d = Flat(feet, me);
        if (d < 1.3f) feet += FlatDir(feet - me) * (1.3f - d);   // 머리 위로 떨어지지 않게
        if (!OutsideLayout.Walkable(feet) || Flat(feet, me) < 1.1f) return false;
        feet.y = FootGround(feet);
        Run(WindowFallRun(new Vector3(feet.x, Mathf.Max(feet.y + 1.2f, window.y - 0.9f), feet.z), feet));   // 발이 아니라 몸 가운데가 창 높이에서 시작
        return true;
    }

    IEnumerator WindowFallRun(Vector3 from, Vector3 to)
    {
        var fig = Figure(storeRoot, from, 0f, FigureDark * 3f, ScareLayer);
        foreach (var c in fig.GetComponentsInChildren<Collider>(true)) Destroy(c);
        scareProps.Add(fig.gameObject);
        var cam = Camera.main;
        if (cam == null) yield break;
        var away = FlatDir(cam.transform.position - to);
        // 엎드린 채 (얼굴이 바닥, 머리가 내 쪽)
        var lie = Quaternion.LookRotation(Vector3.down, away);
        var side = Vector3.Cross(Vector3.up, away);
        Gaze(() => fig != null ? fig.position + away * 0.6f + Vector3.up * 0.2f : to, 2.4f, () => !scareLetGo, 7f);
        float vy = 0f, y = from.y;
        while (y > to.y + 0.14f)
        {
            vy += 15f * Time.deltaTime;
            y = Mathf.Max(to.y + 0.14f, y - vy * Time.deltaTime);
            float k = Mathf.InverseLerp(from.y, to.y, y);
            fig.rotation = Quaternion.AngleAxis((1f - k) * -55f, side) * lie;
            fig.position = new Vector3(to.x, y, to.z) - away * 0.85f;
            yield return null;
        }
        ScareSound(to + Vector3.up * 0.2f, BodyFallClip(), 0.75f, 4f, 40f);   // 회차에서 가장 큰 소리였다 (12-16 재평가)
        JumpHit(0.75f);
        LastScareNote = "out_window_fall";
        yield return new WaitForSeconds(1.5f);
        // 고개만 홱 든다
        var head = FindBone(fig, "Head");
        ScareSound(to + Vector3.up * 0.3f, BoneCrackClip(), 1f, 2f, 18f);
        if (head != null)
        {
            var was = head.localRotation;
            for (float t = 0f; t < 0.1f; t += Time.deltaTime) { head.localRotation = was * Quaternion.Euler(-72f * t / 0.1f, 0f, 0f); yield return null; }
            head.localRotation = was * Quaternion.Euler(-72f, 0f, 24f);
        }
        yield return new WaitForSeconds(0.75f);
        bool lit = FlashlightLit;
        if (lit) { jumpTorchOff = true; SetFlashlight(false); }
        ScareSound(to + Vector3.up * 0.3f, LungeShriekClip(), 0.5f, 2f, 16f);
        if (fig != null) Destroy(fig.gameObject);
        yield return new WaitForSeconds(0.45f);
        if (jumpTorchOff) { jumpTorchOff = false; SetFlashlight(true); }
        LetGo();
        jumpNote = Lang.T("위층 창에서 사람이 떨어졌다. …바닥엔 아무것도 없다.");
    }

    // 몸이 숙여져도 얼굴은 나를 본다 (roll 도 꺾인 채)
    static void FaceCam(Transform fig, Transform head, Camera cam, float roll)
    {
        if (head == null || cam == null) return;
        var walk = fig.GetComponentInChildren<ProceduralWalk>(true);
        var to = cam.transform.position - head.position - Vector3.up * 0.07f;
        if (to.sqrMagnitude < 0.01f) return;
        var body = walk != null ? walk.transform : fig;
        // 머리뼈의 기준 자세(몸과 나란할 때)에서 앞이 to 를 향하게
        if (!headRest.ContainsKey(head)) { headRest.Clear(); headRest[head] = Quaternion.Inverse(body.rotation) * head.rotation; }
        head.rotation = Quaternion.LookRotation(to) * Quaternion.Euler(0f, 0f, roll) * headRest[head];
    }
    static readonly Dictionary<Transform, Quaternion> headRest = new Dictionary<Transform, Quaternion>();

    // ------------------------------------------------------------ 계산대 밑에서 솟는다 (계산대 연출 desk_rise)

    // 손톱 긁는 소리와 똑똑. 한참 조용하다. 바로 앞에서 벌떡 (2: 깜깜해졌다 켜지면 계산대 위로 더 가까이)
    IEnumerator DeskRise(int level)
    {
        for (float w = 0f; w < 10f && LeaverInside(0.5f); w += Time.deltaTime) yield return null;
        if (LeaverInside(0.5f) || customer != null && customer.activeInHierarchy && Flat(customer.transform.position, StoreLayout.CounterSpot) < 1.5f) { CounterPieceAbort(); yield break; }
        var cam = Camera.main;
        if (cam == null) { CounterPieceAbort(); yield break; }
        var under = new Vector3(0.05f, 0.45f, 0.62f);
        yield return new WaitForSeconds(1.2f);
        LastScareNote = "counter_desk_rise@" + level;
        ScareSound(under, NailScratchClip(), 0.4f, 0.8f, 8f);
        yield return new WaitForSeconds(1.6f);
        ScareSound(under, DoorKnock1(), 0.45f, 0.8f, 8f);
        yield return new WaitForSeconds(0.9f);
        ScareSound(under, DoorKnock1(), 0.5f, 0.8f, 8f);
        yield return new WaitForSeconds(Random.Range(1.7f, 3.2f));
        if (cam == null) { CounterPieceFinish(null); yield break; }

        var spot = new Vector3(Mathf.Clamp(cam.transform.forward.x * 1.2f, -0.35f, 0.35f), 0f, 0.80f);
        var fig = Figure(storeRoot, spot - Vector3.up * 1.4f, 180f, FigureDark, ScareLayer);
        foreach (var c in fig.GetComponentsInChildren<Collider>(true)) Destroy(c);
        scareProps.Add(fig.gameObject);
        var head = FindBone(fig, "Head");
        var above = new Vector3(0f, StoreLayout.Height - 0.1f, 0.6f);
        var eyes = cam.GetComponent<CounterCamera>();
        var rot = Quaternion.LookRotation(Vector3.back);
        SetLights(0.35f);
        JumpHit(1f);
        audioSource.PlayOneShot(LungeShriekClip(), 0.5f);
        if (eyes != null) { eyes.LookAt(0f, 0f); eyes.shake = 2.2f; }
        LastScareNote = "counter_desk_rise_up@" + level;
        GlintEyes(fig, 0.011f);
        for (float t = 0f; t < 0.11f; t += Time.deltaTime)
        {
            float k = t / 0.11f;
            fig.SetPositionAndRotation(spot + Vector3.up * Mathf.Lerp(-1.4f, 0f, k), rot * Quaternion.Euler(Mathf.Lerp(0f, 6f, k), 0f, 0f));
            FaceCam(fig, head, cam, 14f);
            yield return null;
        }
        // 0.45초 똑바로 본다. 그다음 계산대 위로 몸을 던진다
        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            fig.SetPositionAndRotation(spot + new Vector3(Mathf.Sin(t * 71f) * 0.006f, 0f, 0f), rot * Quaternion.Euler(6f, 0f, 0f));
            FaceCam(fig, head, cam, 14f + t * 30f);
            yield return null;
        }
        audioSource.PlayOneShot(CatchHitClip(), 0.8f);
        for (float t = 0f; t < 0.26f; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / 0.12f);
            fig.SetPositionAndRotation(spot + new Vector3(0f, 0.16f * k, -0.12f * k), rot * Quaternion.Euler(Mathf.Lerp(6f, 33f, k), 0f, 0f));
            FaceCam(fig, head, cam, 30f);
            yield return null;
        }
        SetLights(0f);
        if (level >= 2)
        {
            fig.gameObject.SetActive(false);
            yield return new WaitForSeconds(0.6f);
            fig.gameObject.SetActive(true);
            SetLights(0.45f);
            ScareSound(above, TubeTinkClip(), 0.6f, 2f, 18f);
            JumpHit(0.8f);
            if (eyes != null) eyes.shake = 1.5f;
            // 코앞: 얼굴이 화면 한가운데 0.42m
            for (float t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                fig.rotation = rot * Quaternion.Euler(20f, 0f, 0f);
                FaceCam(fig, head, cam, 26f + Mathf.Sin(t * 60f) * 2f);
                var at = head != null ? head.position + Vector3.up * 0.07f : fig.position + Vector3.up * 1.6f;
                fig.position += cam.transform.position + cam.transform.forward * Mathf.Lerp(0.6f, 0.45f, t / 0.45f) - at;
                yield return null;
            }
            SetLights(0f);
        }
        Destroy(fig.gameObject);
        yield return new WaitForSeconds(0.5f);
        SetLights(1f);
        ScareSound(above, TubeTinkClip(), 0.5f, 2f, 18f).pitch = 1.1f;
        yield return new WaitForSeconds(0.8f);
        CounterPieceFinish(Lang.T("…계산대 밑에서 무언가 벌떡 일어섰다. 불이 들어오자 아무도 없다."));
    }
}
