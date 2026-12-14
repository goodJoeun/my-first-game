using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static SynthClips;

// 창고 (12-10, '창고 정리' 잡무), 3D 쪽 런타임. 방은 Editor/StoreStorage.cs 가 짓는다 (좌표 StoreLayout.Storage*).
//  - 문은 평소 닫혀 있다. '창고 정리' 잡무가 있는 매장 순찰에만 문을 겨누면 "F: 창고 문 열기"가 뜬다 (StorageDoorKey, UpdateChoreAim).
//    열면 문이 매장 쪽으로 활짝 열리고, 잠깐 어둡다가 형광등이 틱, 틱 하고 들어온다. 순찰이 끝나면 닫히고 불이 꺼진다 (EndChores).
//  - 문간에는 보이지 않는 막이 있다: 잡무로 열지 않았을 때(이상현상 '열린 창고 문', 창고 심부름) 열린 문으로 들어가지 못한다.
//  - 이상 변형 storage_figure: 재고를 세고 눈을 뗀 사이 선반 뒤 구석에 누가 구석을 보고 서 있다 (신고). 한 번 보고 눈을 떼면 다음엔 이쪽을 보고 있다.
//  - 이상 변형 door (5일차~, 판정 영역·위험도 없음): 창고 안에서 일을 시작하면 조금 뒤 등 뒤에서 문이 쾅 닫히고 불이 나간다.
//    어둠 속에서 문 바깥을 두 번 두드린다. 3초쯤 뒤 불이 다시 들어오고, 문은 안에서 F 로 연다.
public partial class StoreWorld
{
    public const string StorageDoorKey = "storage.door";
    const float StorageDoorOpenDeg = -95f;   // 경첩(문의 출입문 쪽 끝)을 축으로 매장 쪽으로 (순찰의 '열린 창고 문'과 같은 쪽)

    Vector3 storageDoorPos;
    Quaternion storageDoorRot;
    bool storageDoorSaved;
    BoxCollider storageBlocker;
    Light storageSpot, storageFill;
    float storageSpotBase, storageFillBase;
    Renderer storageTube;
    AudioSource storageBuzz;
    float storageLight = -1f, storageLightShown = -1f;   // 형광등 (0 꺼짐 ~ 1), 마지막으로 그린 값 (매장 조명 lightK 를 곱한다)
    Coroutine storageRun;
    bool storageChore, storageOpen, storageMoving;
    float storageAngle;   // 지금 문이 열린 각도
    readonly List<Transform> storageNookCases = new List<Transform>();   // 구석의 컵라면 상자 (잡무 cups)
    readonly List<Transform> storageWater = new List<Transform>();       // 흩어진 생수 묶음 (잡무 water)

    // 지금 창고 안에 있다 (순찰 중)
    public bool InStorage { get { return patrolling && walker != null && StoreLayout.InStorage(walker.transform.position); } }
    public bool StorageOpen { get { return storageOpen; } }
    public bool StorageMoving { get { return storageMoving; } }

    // SetupWalkable 에서
    void SetupStorage()
    {
        if (storeRoot == null) return;
        foreach (var l in storeRoot.GetComponentsInChildren<Light>(true))
        {
            if (l.name == "StorageLight") storageSpot = l;
            else if (l.name == "StorageFill") storageFill = l;
        }
        foreach (var r in storeRoot.GetComponentsInChildren<Renderer>(true))
            if (r.name == "Tube_Storage") storageTube = r;
        if (storageSpot != null) storageSpotBase = storageSpot.intensity;
        if (storageFill != null) storageFillBase = storageFill.intensity;
        if (storageDoor != null && !storageDoorSaved)
        {
            storageDoorSaved = true;
            storageDoorPos = storageDoor.position;
            storageDoorRot = storageDoor.rotation;
            // 손잡이·표지판을 문짝에 붙인다 (12-11 전에 지은 장면은 형제였다: 문이 열려도 떠 있었다. 정적 묶음이면 그림은 그대로지만 막지는 않는다)
            var group = storageDoor.parent;
            if (group != null)
                for (int i = group.childCount - 1; i >= 0; i--)
                {
                    var c = group.GetChild(i);
                    if (c != storageDoor && (c.name == "Storage_Handle" || c.name.StartsWith("Storage_Sign"))) c.SetParent(storageDoor, true);
                }
        }
        float dz0 = StoreLayout.StorageDoorZ0, dz1 = StoreLayout.StorageDoorZ1;
        var b = new GameObject("Storage_Blocker");
        b.transform.SetParent(storeRoot, false);
        b.transform.position = new Vector3(StoreLayout.StorageWallX + 0.05f, StoreLayout.StorageDoorH / 2f, (dz0 + dz1) / 2f);
        storageBlocker = b.AddComponent<BoxCollider>();
        storageBlocker.size = new Vector3(0.1f, StoreLayout.StorageDoorH, dz1 - dz0);
        SetStorageLight(0f);
    }

    // 순찰을 시작할 때 (BeginChores): 오늘 창고 정리가 있으면 문을 열 수 있고, 할 일이 눈에 보이게 놓는다
    void BeginStorage(ICollection<string> keys)
    {
        storageChore = false;
        foreach (var k in keys) if (k.StartsWith("backroom.")) storageChore = true;
        if (keys.Contains("backroom.cups")) NookCases(false);
        if (keys.Contains("backroom.water")) WaterPacks(false);
    }

    // 순찰이 끝날 때 (EndChores): 문을 닫고 불을 끈다
    void EndStorage()
    {
        if (storageRun != null) StopCoroutine(storageRun);
        storageRun = null;
        storageChore = storageOpen = storageMoving = false;
        if (storageDoorSaved && storageDoor != null && storageAngle != 0f) storageDoor.SetPositionAndRotation(storageDoorPos, storageDoorRot);
        storageAngle = 0f;
        if (storageBlocker != null) storageBlocker.enabled = true;
        SetStorageLight(0f);
        if (storageBuzz != null) storageBuzz.Stop();
        storageNookCases.Clear();
        storageWater.Clear();
        EndStorageFigure();
    }

    // 문을 겨눌 수 있나: 잡무가 있는 날, 문이 닫혀 쉬고 있을 때
    // 이상현상 '열린 창고 문'이 켜져 있으면 열지 않는다 (창고 정리 날에는 배치·다시 나오기에서 빼지만, 예전 저장 파일을 위해)
    bool StorageDoorAimable { get { return storageChore && !storageOpen && !storageMoving && storageDoor != null && patrolling && !outsideMode && !anomalies.ContainsKey("storage_door_open"); } }

    // F: 창고 문 열기 (GameController.TryChore)
    public void OpenStorageDoor()
    {
        if (!StorageDoorAimable) return;
        storageRun = StartCoroutine(OpenStorageRun(storageLight < 0.5f));
    }

    IEnumerator OpenStorageRun(bool lightUp)
    {
        storageMoving = true;
        if (fridgeDoor != null) Mix.At(fridgeDoor, StoreLayout.StorageDoor, 0.55f);
        yield return SwingStorageDoor(StorageDoorOpenDeg, 0.75f, false);
        storageOpen = true;
        if (storageBlocker != null) storageBlocker.enabled = false;
        if (lightUp)
        {
            yield return new WaitForSeconds(0.5f);   // 스위치를 더듬는 동안 어둡다
            yield return StorageFlickerOn();
        }
        storageMoving = false;
        storageRun = null;
    }

    // 형광등이 들어온다: 틱 … 틱, 깜빡 … 켜짐. 켜지면 안정기가 낮게 윙윙거린다.
    IEnumerator StorageFlickerOn()
    {
        var at = StorageTubeAt;
        float[] seq = { 0.55f, 0f, 0.8f, 0f, 1f };
        float[] hold = { 0.07f, 0.28f, 0.09f, 0.45f, 0f };
        for (int i = 0; i < seq.Length; i++)
        {
            SetStorageLight(seq[i]);
            if (seq[i] > 0f) ScareSound(at, TubeTinkClip(), 0.42f, 1.2f, 9f);
            if (hold[i] > 0f) yield return new WaitForSeconds(hold[i] * Random.Range(0.8f, 1.3f));
        }
        StorageBuzz(true);
    }

    Vector3 StorageTubeAt { get { return new Vector3((StoreLayout.StorageWallX + StoreLayout.StorageInnerX) / 2f, StoreLayout.StorageHeight - 0.1f, 0.65f); } }

    void StorageBuzz(bool on)
    {
        if (!on) { if (storageBuzz != null) storageBuzz.Stop(); return; }
        if (storageBuzz == null)
        {
            storageBuzz = Mix.Route(new GameObject("Storage_Buzz").AddComponent<AudioSource>(), Mix.Kind.Amb);
            storageBuzz.transform.SetParent(transform, false);
            storageBuzz.transform.position = StorageTubeAt;
            storageBuzz.clip = BallastBuzzClip();
            storageBuzz.loop = true;
            storageBuzz.volume = 0.05f;
            storageBuzz.spatialBlend = 1f;
            storageBuzz.minDistance = 0.8f;
            storageBuzz.maxDistance = 5f;
            storageBuzz.rolloffMode = AudioRolloffMode.Linear;
        }
        if (!storageBuzz.isPlaying) storageBuzz.Play();
    }

    // 문을 deg 까지 sec 동안 돌린다 (slam: 끝으로 갈수록 빨라진다)
    IEnumerator SwingStorageDoor(float deg, float sec, bool slam)
    {
        if (storageDoor == null || !storageDoorSaved) yield break;
        float from = storageAngle;
        for (float t = 0f; t < sec; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / sec);
            k = slam ? k * k : 1f - (1f - k) * (1f - k);
            PoseStorageDoor(Mathf.Lerp(from, deg, k));
            yield return null;
        }
        PoseStorageDoor(deg);
    }

    void PoseStorageDoor(float deg)
    {
        storageAngle = deg;
        storageDoor.SetPositionAndRotation(storageDoorPos, storageDoorRot);
        if (deg != 0f) storageDoor.RotateAround(storageDoorPos + new Vector3(0, 0, 0.5f), Vector3.up, deg);
    }

    // 형광등 세기 (0 ~ 1). 매장 정전·깜빡임(lightK)도 같이 받는다.
    void SetStorageLight(float k)
    {
        storageLight = k;
        ApplyStorageLight();
    }

    void ApplyStorageLight()
    {
        float k = Mathf.Max(0f, storageLight) * Mathf.Clamp01(lightK);
        if (Mathf.Approximately(k, storageLightShown)) return;
        storageLightShown = k;
        if (storageSpot != null) { storageSpot.intensity = storageSpotBase * k; storageSpot.enabled = k > 0.001f; }
        if (storageFill != null) { storageFill.intensity = storageFillBase * k; storageFill.enabled = k > 0.001f; }
        if (storageTube != null) TubeGlow(storageTube, k);
    }

    // UpdatePatrol 에서
    void UpdateStorage(Vector3 player)
    {
        ApplyStorageLight();
        UpdateStorageFigure(player);
    }

    // ------------------------------------------------------------ 이상 변형 door: 등 뒤에서 닫히는 문

    // 창고 안 깊숙이 있을 때만 (문 쪽으로 반 걸음 넘게 들어와 있어야 문이 사람을 치지 않는다)
    public bool StorageSlamReady
    {
        get
        {
            if (!storageOpen || storageMoving || walker == null || !patrolling) return false;
            var p = walker.transform.position;
            return StoreLayout.InStorage(p) && p.x < StoreLayout.StorageWallX - 0.35f;
        }
    }

    public void StorageSlam()
    {
        if (!StorageSlamReady) return;
        storageRun = StartCoroutine(StorageSlamRun());
        Gaze(StoreLayout.StorageDoor + Vector3.up * 0.3f, 1.5f, () => storageMoving, 6f);   // 어둠 속에서 문을 본다
    }

    IEnumerator StorageSlamRun()
    {
        storageMoving = true;
        var door = StoreLayout.StorageDoor;
        // 문이 경첩 소리 없이 등 뒤에서 닫힌다
        yield return SwingStorageDoor(0f, 0.32f, true);
        storageOpen = false;
        if (storageBlocker != null) storageBlocker.enabled = true;
        ScareSound(door + new Vector3(-0.1f, 0f, 0f), TagDoorThud(), 1f, 2.5f, 24f).pitch = Random.Range(0.92f, 1.0f);
        // 그 바람에 형광등이 나간다 (지직, 팍)
        yield return new WaitForSeconds(0.12f);
        SetStorageLight(0.35f);
        yield return new WaitForSeconds(0.08f);
        SetStorageLight(0f);
        StorageBuzz(false);
        yield return new WaitForSeconds(1.1f);
        // 어둠 속에서 문 바깥(매장 쪽)을 두 번 두드린다
        var outside = door + new Vector3(0.12f, 0.25f, 0f);
        ScareSound(outside, DoorKnock1(), 0.8f, 2.2f, 18f).pitch = 0.9f;
        yield return new WaitForSeconds(0.75f);
        ScareSound(outside, DoorKnock1(), 0.85f, 2.2f, 18f).pitch = 0.86f;
        yield return new WaitForSeconds(Random.Range(1.6f, 2.2f));
        yield return StorageFlickerOn();
        storageMoving = false;
        storageRun = null;
    }

    // ------------------------------------------------------------ 잡무 소품

    // 구석의 컵라면 상자 넷 (moved: 문 옆 안쪽으로 옮겨 쌓았다)
    void NookCases(bool moved)
    {
        foreach (var c in storageNookCases) if (c != null) Destroy(c.gameObject);
        storageNookCases.Clear();
        var root = new GameObject("Chore_NookCases").transform;
        // 처음: 구석 끝 벽 앞 (가로지른 선반 뒤). 옮긴 뒤: 문 안쪽 오른편 (가로지른 선반 앞)
        root.position = moved ? new Vector3(StoreLayout.StorageWallX - 0.36f, 0, 1.56f) : new Vector3(-6.95f, 0, StoreLayout.StorageZ1 - 0.3f);
        root.rotation = Quaternion.Euler(0, moved ? 0f : Random.Range(-6f, 6f), 0);
        choreObjects.Add(root.gameObject);
        storageNookCases.Add(root);
        var body = new Color(0.86f, 0.83f, 0.76f);
        var red = new Color(0.74f, 0.13f, 0.1f);
        for (int i = 0; i < 4; i++)
        {
            var lp = new Vector3((i % 2 == 0 ? -0.01f : 0.02f) + (moved ? 0f : Random.Range(-0.02f, 0.02f)), 0.15f + i * 0.3f, 0f);
            var box = Part(PrimitiveType.Cube, root, Vector3.zero, new Vector3(0.52f, 0.29f, 0.36f), itemMaterial, body);
            box.name = "Chore_CupCase";
            box.transform.localPosition = lp;
            box.transform.localRotation = Quaternion.Euler(0, (i % 2 == 0 ? 2f : -3f) + (moved ? 0f : Random.Range(-5f, 5f)), 0);
            box.AddComponent<BoxCollider>();
            var band = Part(PrimitiveType.Cube, box.transform, Vector3.zero, Vector3.one, itemMaterial, red);
            band.transform.localPosition = new Vector3(0, 0.12f, 0);
            band.transform.localScale = new Vector3(1.01f, 0.28f, 1.01f);
            band.transform.localRotation = Quaternion.identity;
        }
    }

    // 생수 묶음 넷 (6병 묶음). stacked: 사물함 옆에 가지런히
    void WaterPacks(bool stacked)
    {
        foreach (var w in storageWater) if (w != null) Destroy(w.gameObject);
        storageWater.Clear();
        var clear = new Color(0.72f, 0.82f, 0.88f);
        var label = new Color(0.12f, 0.36f, 0.72f);
        for (int i = 0; i < 4; i++)
        {
            var t = new GameObject("Chore_WaterPack").transform;
            choreObjects.Add(t.gameObject);
            storageWater.Add(t);
            if (stacked)
            {
                t.position = new Vector3(StoreLayout.StorageInnerX + 0.95f + (i % 2) * 0.27f, (i / 2) * 0.31f, StoreLayout.StorageZ0 + 0.72f);
                t.rotation = Quaternion.Euler(0, 90f, 0);
            }
            else
            {
                var p = new Vector3(-7.25f + Random.Range(-0.35f, 0.35f), 0, -0.62f + Random.Range(-0.3f, 0.3f) + (i - 1.5f) * 0.12f);
                bool tipped = i == 1 || Random.value < 0.25f;
                t.position = p + (tipped ? Vector3.up * 0.135f : Vector3.zero);
                t.rotation = Quaternion.Euler(tipped ? 90f : 0f, Random.Range(0f, 360f), 0);
            }
            // 묶음 몸통 (병 여섯이 비닐에 싸인 덩어리) + 상표 띠 + 손잡이
            var body = Part(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.25f, 0.3f, 0.17f), itemMaterial, clear);
            body.transform.localPosition = new Vector3(0, 0.15f, 0);
            body.transform.localRotation = Quaternion.identity;
            var band = Part(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.252f, 0.07f, 0.172f), itemMaterial, label);
            band.transform.localPosition = new Vector3(0, 0.17f, 0);
            band.transform.localRotation = Quaternion.identity;
            body.AddComponent<BoxCollider>();
        }
    }

    // ChoreDone 에서
    void StorageChoreDone(string key)
    {
        switch (key)
        {
            case "backroom.cups": NookCases(true); break;
            case "backroom.water": WaterPacks(true); break;
        }
    }

    // ------------------------------------------------------------ 이상 변형 storage_figure: 선반 뒤 구석의 사람

    Transform sfFigure;
    bool sfSeen, sfTurned;
    float sfSeenFor, sfUnseenFor;
    static Vector3 StorageFigureAt { get { return new Vector3(-7.1f, 0, 2.52f); } }

    bool ActivateStorageFigure(string kind, Anomaly a, Transform root)
    {
        var p = StorageFigureAt + new Vector3(Random.Range(-0.12f, 0.12f), 0, Random.Range(-0.03f, 0.05f));
        var fig = Figure(root, p, Random.Range(-14f, 10f), new Color(0.14f, 0.15f, 0.17f), 0);   // 구석(+z, 상자 쪽)을 보고 선다
        sfFigure = fig;
        sfSeen = sfTurned = false;
        sfSeenFor = sfUnseenFor = 0f;
        Target(kind, a, root, p + new Vector3(0, 0.95f, 0), new Vector3(0.9f, 1.9f, 0.8f), Lang.T("사람"));
        where[kind] = Lang.T("창고 선반 뒤 구석");
        StartCoroutine(StorageShuffle(p));   // 들어설 때 구석에서 질질, 질질 (단서: 구석을 봐야 한다)
        return true;
    }

    AudioClip sfStep;

    IEnumerator StorageShuffle(Vector3 p)
    {
        if (sfStep == null) sfStep = Step("slippers", 11);
        for (int i = 0; i < 2; i++)
        {
            ScareSound(p + Vector3.up * 0.05f, sfStep, 0.34f, 1f, 9f).pitch = Random.Range(0.84f, 0.94f);
            yield return new WaitForSeconds(Random.Range(0.55f, 0.75f));
        }
    }

    void UpdateStorageFigure(Vector3 player)
    {
        if (sfFigure == null || sfTurned) return;
        bool seen = SeenThroughFridge(sfFigure.position);
        if (seen) { sfSeenFor += Time.deltaTime; sfUnseenFor = 0f; if (sfSeenFor > 0.8f) sfSeen = true; }
        else sfUnseenFor += Time.deltaTime;
        // 한 번 똑똑히 보고 눈을 떼면, 다음에 볼 때는 이쪽을 보고 서 있다
        if (sfSeen && sfUnseenFor > 0.5f)
        {
            sfTurned = true;
            var to = player - sfFigure.position;
            sfFigure.rotation = Quaternion.Euler(0, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + Random.Range(-6f, 6f), 0);
        }
    }

    void EndStorageFigure()
    {
        sfFigure = null;
        sfSeen = sfTurned = false;
    }

    // OddSpotInView 에서: 구석이 보이는가 (가까이 있어도 본 것으로)
    bool StorageNookInView()
    {
        var cam = Camera.main;
        if (cam == null) return false;
        var at = StorageFigureAt + Vector3.up * 1.1f;
        if (StoreLayout.InStorageNook(cam.transform.position)) return true;
        // 선반·합판 너머는 안 보인다
        return OnScreen(cam, at, -0.15f, -0.15f, 0f, 14f) && LineClear(cam.transform.position, at, 0.4f);
    }
}
