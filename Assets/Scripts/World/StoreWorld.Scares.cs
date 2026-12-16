using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static SynthClips;

// 가끔 놀라는 일의 3D 쪽 (GameController.Scares.cs, RunRules.Scare*). 이상현상이 아니다: 판정 영역도 충돌체도 없고, 대개 흔적도 없다.
//  매장  can_fall      안 보는 진열대에서 캔이 떨어져 통로로 구른다 (멈춘 캔은 안 보는 사이 없어진다: 바닥은 늘 깨끗하다, R10)
//        ceiling       위층에서 쿵, 쿵 하고 무언가를 끄는 소리가 머리 위를 지나간다
//        storage_knock 창고 문 안쪽에서 똑똑똑 … 똑
//        freezer       안 보는 사이 아이스크림 냉동고 뚜껑이 혼자 밀렸다 닫히는 소리
//        curtain       워크인 문간 비닐 커튼이 안에서 누가 나온 것처럼 매장 쪽으로 젖혀진다 (보고 있을 때)
//        music_dip     배경 소리가 늘어지며 낮아졌다가 돌아온다
//        cctv_glimpse  (계산대) CCTV 모니터 화면 속 통로 끝에 누가 2~3초 서 있다. 모니터를 보면 지직, 없다 (눈앞의 통로는 비어 있다)
//  잡무 중 (RunRules.ScareChore: 하는 동안 고개를 돌릴 수 없다)
//        breath        바로 등 뒤에서 숨소리
//        shelf_spill · flicker · microwave   StoreWorld.Frights.cs
//  바깥  out_can       등 뒤에서 캔이 굴러와 발 옆을 지나간다
//        out_car       차 한 대가 지나간다 (5일차~ 가끔 매장 앞에서 걸음 속도로 늦췄다가 간다)
//        out_trash     골목 쓰레기 더미가 바스락거리고 캔이 굴러 나온다
//        out_steps     걸으면 뒤에서 한 박자 늦게 발소리가 따라온다. 멈추면 한 걸음 더 오고, 돌아보면 그친다
//        out_glass     아무도 없는 매장 안에서 유리창을 두드린다
//        out_store_dark 매장 안 불이 한꺼번에 꺼졌다 돌아온다 (StoreWorld.Frights.cs)
// 전화·출입문 차임·문 열림은 쓰지 않는다 (이상현상·위협·수칙 단서와 헷갈리지 않게). 형광등은 '다 함께 잠깐'만,
// 사람 모습은 '불이 깜빡이는 한순간'만 쓴다 (늘 꺼진 형광등 하나·가만히 선 사람인 이상현상과 다르다).
public partial class StoreWorld
{
    readonly List<GameObject> scareProps = new List<GameObject>();
    readonly List<Coroutine> scareRuns = new List<Coroutine>();
    float musicDipAt = -100f;
    static readonly Color FigureDark = new Color(0.05f, 0.05f, 0.06f);   // 검은 형체 (CCTV 속 사람·그림자 사람·스토커)
    Light carBeam;               // 바깥 순찰 동안 늘 켜 두는 차 전조등 (켜고 끄면 URP 조명 목록이 밀린다: Outside 의 손전등 주석)
    const float CarBeamOff = 0.001f;
    // 따라오는 발소리
    bool following;
    int followLeft, followPlayed;
    float followEnd, followLastStep;
    bool followStopped;
    Vector3 followPos;        // 방금 들린 발소리 자리 (돌아보면 그친다)
    readonly List<KeyValuePair<float, Vector3>> followQueue = new List<KeyValuePair<float, Vector3>>();
    static readonly string[] CanGoods = { "cn_cof", "cn_gra", "cn_lat", "cn_be1", "cn_tuna", "cn_ora" };

    public string LastScareNote { get; private set; }   // 봇·로그용: 방금 무엇을 어디서

    // kind 를 지금 해 본다. 조건이 안 맞으면(볼 수 있는 자리가 없다, 잡무 중이 아니다 …) false.
    // busy: 잡무를 하는 중, counter: 계산대 일을 하는 중 (순찰이 아니다)
    public bool Scare(string kind, bool busy, bool counter = false)
    {
        var cam = Camera.main;
        if (cam == null || storeRoot == null) return false;
        var eye = cam.transform.position;
        LastScareNote = null;
        switch (kind)
        {
            case "can_fall": return ScareCanFall(eye, counter);
            case "ceiling":
            {
                var at = new Vector3(eye.x, StoreLayout.Height + 0.6f, eye.z);
                if (InWalkIn) at.y = StoreLayout.WalkInHeight + 0.5f;
                if (InStorage) at.y = StoreLayout.StorageHeight + 0.5f;
                Run(CeilingScare(at));
                LastScareNote = "ceiling @" + at.ToString("F1");
                return true;
            }
            case "storage_knock":
            {
                float d = Flat(eye, StoreLayout.StorageDoor);
                if (d < 2.5f || d > 15f || storageOpen || storageMoving || InStorage) return false;   // 창고 정리로 문을 열어 둔 동안은 없다 (StoreWorld.Storage.cs)
                Run(KnockScare(StoreLayout.StorageDoor + new Vector3(0.08f, 0.25f, 0f)));
                LastScareNote = "storage_knock d=" + d.ToString("F1");
                return true;
            }
            case "freezer":
            {
                var at = StoreLayout.Freezer + new Vector3(0, 0.9f, 0);
                float d = Flat(eye, at);
                if (d < 3.5f || d > 13f || ScareSeen(at) || !LineClear(eye, at, 0.5f)) return false;   // 고개를 돌리면 보이는 자리에서만
                Run(FreezerScare(at));
                LastScareNote = "freezer d=" + d.ToString("F1");
                return true;
            }
            case "curtain":
            {
                if (walkInStrips.Count == 0 || InWalkIn) return false;
                var door = new Vector3(StoreLayout.HalfWidth, 1.2f, (StoreLayout.WalkInDoorZ0 + StoreLayout.WalkInDoorZ1) / 2f);
                float d = Flat(eye, door);
                if (d < 2.5f || d > 10f || !ScareSeen(door)) return false;
                Run(CurtainScare(door));
                LastScareNote = "curtain d=" + d.ToString("F1");
                return true;
            }
            case "breath":
            {
                if (!busy) return false;
                var at = eye - cam.transform.forward * 0.42f + Vector3.up * 0.04f;
                var s = ScareSound(at, BreathClip(), 0.6f, 0.35f, 5f);
                s.spatialBlend = 0.85f;
                GazeBehind(1.1f);   // 일이 끝나자마자 돌아본다: 아무도 없다
                LastScareNote = "breath";
                return true;
            }
            case "cctv_glimpse":   // 계산대에서만: CCTV 화면 속 통로에 누가 잠깐 서 있다 (12-10)
                if (!counter || cctvMonitor == null || cctvCamera == null || BellGhostOn) return false;
                Run(CctvGlimpse());
                return true;
            case "music_dip":
                if (Mood == null || (musicA != null && musicB != null && musicA.volume + musicB.volume < 0.02f)) return false;
                musicDipAt = Time.time;
                LastScareNote = "music_dip";
                return true;
            case "shelf_spill": return !outsideMode && ScareShelfSpill(eye);   // StoreWorld.Frights.cs
            case "flicker": return ScareFlicker(eye);
            case "microwave": return ScareMicrowave(eye);
            case "out_store_dark": return ScareStoreDark(eye);
            case "out_can": return outsideMode && ScareRollingCan(eye);
            case "out_car":
                if (!outsideMode) return false;
                Run(CarScare(eye));
                return true;
            case "out_trash":
            {
                if (!outsideMode) return false;
                var pile = OutsideLayout.TrashPiles[0];
                float d = Flat(eye, pile);
                if (d < 4f || d > 16f) return false;
                Run(TrashScare(pile, eye));
                LastScareNote = "out_trash d=" + d.ToString("F1");
                return true;
            }
            case "out_steps":
                if (!outsideMode || following) return false;
                following = true;
                followStopped = false;
                followLeft = Random.Range(7, 11);
                followPlayed = 0;
                followEnd = Time.time + 16f;
                followLastStep = Time.time;
                followQueue.Clear();
                LastScareNote = "out_steps";
                return true;
            case "out_glass":
            {
                if (!outsideMode) return false;
                float x = eye.x < 0f ? Random.Range(-4.4f, -1.8f) : Random.Range(1.8f, 4.4f);
                var at = new Vector3(x, 1.35f, StoreLayout.FrontZ - 0.06f);
                float d = Vector3.Distance(eye, at);
                if (d < 4f || d > 20f || eye.z < StoreLayout.FrontZ - 1f) return false;
                Run(GlassScare(at));
                LastScareNote = "out_glass d=" + d.ToString("F1");
                return true;
            }
        }
        return false;
    }

    // 순찰이 끝날 때(·새 순찰을 시작할 때): 떨어진 캔, 지나가던 차, 따라오던 발소리를 치운다
    public void EndScares()
    {
        foreach (var c in scareRuns) if (c != null) StopCoroutine(c);
        scareRuns.Clear();
        scareRunning = 0;
        foreach (var g in scareProps) if (g != null) Destroy(g);
        scareProps.Clear();
        following = false;
        followQueue.Clear();
        EndGaze();           // 그쪽으로 돌린 고개 (StoreWorld.Gaze.cs)
        LidRestore();
        musicDipAt = -100f;
        EndAlarmReveal();    // 비상벨에 정체를 드러내던 괴물 (StoreWorld.AlarmReveal.cs)
        EndDarkScare();
        RestoreCctvFeed();   // 호출벨 뒤 CCTV 지직거림 (StoreWorld.BellTrace.cs)
        EndSetPieceMore();   // CCTV 속 나·창고 문·불 꺼진 버스 (StoreWorld.SetPieceMore.cs)
        EndAlleyCam();       // 골목 방범 카메라 (StoreWorld.SetPieceOutside.cs)
        EndShadowMe();       // 등 뒤 그림자: 등의 그림자를 원래대로 (StoreWorld.ShadowMe.cs)
        EndJump();           // 튀는 봉투·시동 걸린 차·다가오는 것 (StoreWorld.Jump.cs, StoreWorld.Creeper.cs)
        EndUnease();         // 불쾌한 일상: 감춘 상품·옮긴 의자·벨 (StoreWorld.Unease.cs)
        EndCounterPiece();   // 계산대 연출 (StoreWorld.CounterPiece.cs)
        EndVend();           // 자판기 불을 원래대로 (StoreWorld.Vend.cs)
        if (carBeam != null) { carBeam.intensity = CarBeamOff; carBeam.transform.position = new Vector3(0, -50f, 0); }
    }

    void Run(IEnumerator e) { scareLetGo = false; scareRuns.Add(StartCoroutine(Counted(e))); }

    // CCTV 에서만 보이는 자리 (가운데 통로 끝·냉장고 앞 통로·왼쪽 끝 통로). 계산대에서 곧장 보이는 곳이지만 눈앞엔 없다
    static readonly Vector3[] GlimpseSpots = { new Vector3(0.9f, 0f, 8.2f), new Vector3(StoreLayout.RightAisleX, 0f, 6.4f), new Vector3(StoreLayout.LeftAisleX, 0f, 6.8f) };

    IEnumerator CctvGlimpse()
    {
        var cam = Camera.main;
        var mon = cctvMonitor.bounds.center;
        var at = GlimpseSpots[Random.Range(0, GlimpseSpots.Length)];
        var ghost = CctvGhost(at, 180f + Random.Range(-25f, 25f));
        LastScareNote = "cctv_glimpse @" + at.ToString("F1");
        float seen = 0f;
        for (float end = Time.time + Random.Range(2.4f, 3.4f); Time.time < end && cam != null;)
        {
            seen = MonitorLooked(cam, mon) ? seen + Time.deltaTime : 0f;
            if (seen > 0.35f) break;   // 보면 없어진다
            yield return null;
        }
        var hiss = ScareSound(mon, StaticClip(), 0.32f, 0.5f, 7f, true);
        yield return CctvStatic(0.3f, hiss);
        ClearCctvGhost(ghost);
        if (hiss != null) Destroy(hiss.gameObject);
    }

    // 지금 놀람·연출이 돌고 있다 (불이 꺼져 있거나 형체·버스가 서 있거나 소리가 이어지는 중). 순찰 글은 이것이 끝난 뒤에 띄운다
    // (GameController.PatrolNote.cs, 12-10). EndScares 가 멈추면 0으로.
    int scareRunning;
    public bool ScareShowing { get { return scareRunning > 0 || darkScare != 0; } }
    IEnumerator Counted(IEnumerator e)
    {
        scareRunning++;
        var f = Flattened(e);
        while (f.MoveNext()) yield return f.Current;
        scareRunning = Mathf.Max(0, scareRunning - 1);
    }

    // 안에서 yield return 한 IEnumerator(CctvStatic·FlickerOut …)도 이 코루틴 안에서 돌린다. Unity 에 넘기면 따로 돌아서
    // 바깥 것을 멈춰도(EndScares·EndCounterPiece) 안의 것은 계속된다: 다 돈 FlickerOut 이 불을 끈 채로 남긴다
    static IEnumerator Flattened(IEnumerator e)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(e);
        while (stack.Count > 0)
        {
            var top = stack.Peek();
            if (!top.MoveNext()) { stack.Pop(); continue; }
            var inner = top.Current as IEnumerator;
            if (inner != null) stack.Push(inner);
            else yield return top.Current;
        }
    }

    // 매장 불이 sec 초 동안 떨리다 꺼진다 (안정기 소리와 함께, 꺼지면 소리도 뚝)
    IEnumerator FlickerOut(Vector3 above, float sec)
    {
        var buzz = ScareSound(above, BallastBuzzClip(), 0.7f, 2.5f, 22f, true);
        for (float end = Time.time + sec; Time.time < end;)
        {
            bool off = Random.value < 0.6f;
            SetLights(off ? Random.Range(0.02f, 0.12f) : Random.Range(0.55f, 1f));
            if (buzz != null) buzz.volume = off ? 0.25f : 0.75f;
            yield return new WaitForSeconds(off ? Random.Range(0.04f, 0.1f) : Random.Range(0.03f, 0.08f));
        }
        SetLights(0f);
        if (buzz != null) Destroy(buzz.gameObject);
    }

    static float Flat(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }

    // 그 점이 지금 화면에 보이고 가리는 것이 없는지
    bool ScareSeen(Vector3 p)
    {
        var cam = Camera.main;
        return cam != null && OnScreen(cam, p, -0.05f, -0.05f) && LineClear(cam.transform.position, p, 0.2f);
    }

    // 놀람 소리. 12-16 재평가 녹음에서 놀람 88번 가운데 22번이 바탕보다 4dB 도 안 올랐다: 몇 m 떨어진 데서 나면
    // minDistance(1~1.5m)부터 로그로 줄어 거의 안 들렸다(바깥 쓰레기 더미 10m 면 −16dB). 들으라고 낸 소리(minD 1 이상)는
    // 매장 안 ScareMinD·바깥 ScareMinDOut 까지는 줄지 않게 한다. 센 소리(volume 0.5~)는 바탕 소리를 잠깐 죽인다(Hush).
    const float ScareMinD = 2.4f, ScareMinDOut = 4.5f;

    AudioSource ScareSound(Vector3 at, AudioClip clip, float volume, float minD, float maxD, bool loop = false, bool hush = true)
    {
        if (minD >= 1f) minD = Mathf.Max(minD, outsideMode ? ScareMinDOut : ScareMinD);
        if (hush && volume >= 0.5f && clip != null) Hush(loop ? 4f : clip.length + 1f);
        var go = new GameObject("Scare_Sound");
        go.transform.position = at;
        var s = Mix.Route(go.AddComponent<AudioSource>(), Mix.Kind.Sfx);
        s.clip = clip;
        s.volume = volume;
        s.spatialBlend = 1f;
        s.minDistance = minD;
        s.maxDistance = maxD;
        s.rolloffMode = AudioRolloffMode.Logarithmic;
        s.dopplerLevel = 0f;
        s.loop = loop;
        s.pitch = Random.Range(0.95f, 1.05f);
        s.Play();
        if (!loop) Destroy(go, clip.length / 0.94f + 0.2f);
        else scareProps.Add(go);
        return s;
    }

    // 소리를 gain 배로 키운 사본 (AudioSource.volume 은 1 이 끝이라). 넘치는 봉우리는 tanh 로 눌러 담는다.
    // 녹음본은 Decompress On Load 라 읽을 수 있다. 못 읽으면 원본 그대로.
    static readonly Dictionary<string, AudioClip> loudClips = new Dictionary<string, AudioClip>();
    static AudioClip Loud(AudioClip clip, float gain)
    {
        if (clip == null || gain <= 1f) return clip;
        string key = clip.name + "*" + gain.ToString("0.00");
        AudioClip c;
        if (loudClips.TryGetValue(key, out c) && c != null) return c;
        if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
        var d = new float[clip.samples * clip.channels];
        if (!clip.GetData(d, 0)) return clip;
        for (int i = 0; i < d.Length; i++) { float v = d[i] * gain; d[i] = v > 0.8f || v < -0.8f ? Mathf.Sign(v) * (0.8f + 0.2f * (float)System.Math.Tanh((Mathf.Abs(v) - 0.8f) / 0.2f)) : v; }
        c = AudioClip.Create(key, clip.samples, clip.channels, clip.frequency, false);
        c.SetData(d, 0);
        loudClips[key] = c;
        return c;
    }

    // 배경 소리의 높이 (StoreWorld.Music 이 쓴다): 늘어지며 낮아졌다가 천천히 돌아온다
    float MusicBend
    {
        get
        {
            float t = Time.time - musicDipAt;
            if (t < 0f || t > 4.2f) return 1f;
            if (t < 0.7f) return Mathf.Lerp(1f, 0.58f, Mathf.SmoothStep(0f, 1f, t / 0.7f));
            if (t < 2.0f) return 0.58f + 0.025f * Mathf.Sin(t * 9f);
            return Mathf.Lerp(0.58f, 1f, Mathf.SmoothStep(0f, 1f, (t - 2.0f) / 2.2f));
        }
    }

    // ------------------------------------------------------------ 캔

    // 캔 하나 (가운데가 피벗, 충돌체 없음). radius·half 는 누운 캔의 반지름·반 길이.
    Transform ScareCan(out float radius, out float half)
    {
        var root = new GameObject("Scare_Can").transform;
        scareProps.Add(root.gameObject);
        radius = 0.033f; half = 0.06f;
        var g = Good(root, CanGoods[Random.Range(0, CanGoods.Length)], Vector3.zero, Quaternion.identity);
        if (g == null)
        {
            var c = Part(PrimitiveType.Cylinder, root, Vector3.zero, new Vector3(0.066f, 0.06f, 0.066f), itemMaterial, new Color(0.7f, 0.15f, 0.12f));
            c.name = "Scare_CanBody";
            return root;
        }
        foreach (var col in g.GetComponentsInChildren<Collider>(true)) Destroy(col);
        foreach (var rb in g.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
        var rs = g.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            g.position -= b.center - root.position;   // 몸통 가운데가 피벗
            radius = Mathf.Max(0.02f, Mathf.Min(b.extents.x, b.extents.z));
            half = Mathf.Max(0.03f, b.extents.y);
        }
        return root;
    }

    // 진열대에서 떨어질 자리: 곤돌라 네 줄의 양면과 왼쪽 벽 진열대 앞면. (자리, 통로 쪽 방향)
    List<KeyValuePair<Vector3, Vector3>> CanDropSpots()
    {
        var list = new List<KeyValuePair<Vector3, Vector3>>();
        float[] tiers = { 0.78f, 1.08f };
        for (int s = 1; s < StoreLayout.ShelfCenters.Length; s++)
        {
            float cx = StoreLayout.ShelfCenters[s].x, half = StoreLayout.ShelfLengths[s] / 2f - 0.3f, dep = StoreLayout.ShelfDepths[s] / 2f;
            for (float z = StoreLayout.ShelfCenters[s].z - half; z <= StoreLayout.ShelfCenters[s].z + half; z += 0.8f)
                foreach (float side in new[] { -1f, 1f })
                    list.Add(new KeyValuePair<Vector3, Vector3>(new Vector3(cx + side * (dep - 0.04f), tiers[Random.Range(0, 2)], z), new Vector3(side, 0, 0)));
        }
        {
            float cx = StoreLayout.ShelfCenters[0].x + StoreLayout.ShelfDepths[0] / 2f - 0.04f, half = StoreLayout.ShelfLengths[0] / 2f - 0.4f;
            for (float z = StoreLayout.ShelfCenters[0].z - half; z <= StoreLayout.ShelfCenters[0].z + half; z += 0.9f)
                list.Add(new KeyValuePair<Vector3, Vector3>(new Vector3(cx, tiers[Random.Range(0, 2)], z), Vector3.right));
        }
        return list;
    }

    bool ScareCanFall(Vector3 eye, bool counter)
    {
        var spots = CanDropSpots();
        var ok = new List<KeyValuePair<Vector3, Vector3>>();
        var open = new List<KeyValuePair<Vector3, Vector3>>();   // 고개를 돌리면 곧장 보이는 자리
        foreach (var s in spots)
        {
            float d = Flat(eye, s.Key);
            if (d < (counter ? 3f : 1.4f) || d > (counter ? 9f : 7.5f) || !FaceStocked(s.Key, s.Value)) continue;
            var floor = new Vector3(s.Key.x + s.Value.x * 0.5f, 0.3f, s.Key.z);
            if (ScareSeen(s.Key) || ScareSeen(floor)) continue;   // 떨어지는 것을 보지 못한 채 소리만 듣는다
            ok.Add(s);
            if (LineClear(eye, s.Key + s.Value * 0.12f, 0.1f)) open.Add(s);
        }
        if (ok.Count == 0) return false;
        if (!counter) { if (open.Count == 0) return false; ok = open; }   // 진열대에 가려 못 볼 자리면 이번에는 없다
        var pick = ok[Random.Range(0, ok.Count)];
        Run(CanFall(pick.Key, pick.Value, counter));
        LastScareNote = "can_fall @" + pick.Key.ToString("F1");
        return true;
    }

    // 선반 끝에서 넘어져 떨어지고, 두어 번 튄 다음 통로로 구른다
    IEnumerator CanFall(Vector3 shelfEdge, Vector3 outward, bool counter)
    {
        float r, half;
        var can = ScareCan(out r, out half);
        var rollDir = (outward + new Vector3(0, 0, Random.Range(-0.5f, 0.5f))).normalized;
        var axis = Vector3.Cross(Vector3.up, rollDir).normalized;
        var lying = Quaternion.FromToRotation(Vector3.up, axis) * Quaternion.Euler(0, Random.Range(0f, 360f), 0);
        can.position = shelfEdge + Vector3.up * half;
        can.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
        var startRot = can.rotation;
        if (!counter)
        {
            // 선반에서 밀리는 소리에 고개를 돌리면, 눈앞에서 떨어진다
            ScareSound(shelfEdge, FreezerSlideClip(), 0.4f, 1.2f, 14f).pitch = 1.5f;
            var last = shelfEdge;
            Gaze(() => { if (can != null) last = can.position; return last; }, 1.4f, ScareGoing, 5f);
            yield return new WaitForSeconds(0.55f);
            if (can == null) yield break;
        }
        // 넘어지기 (0.18초)
        for (float t = 0; t < 0.18f && can != null; t += Time.deltaTime)
        {
            can.position += outward * (0.35f * Time.deltaTime);
            can.rotation = Quaternion.Slerp(startRot, lying, t / 0.18f * 0.5f);
            yield return null;
        }
        if (can == null) yield break;
        var vel = outward * 0.75f + Vector3.up * 0.3f;
        int bounces = 0;
        var tumble = Random.onUnitSphere * 720f;
        while (can != null)
        {
            vel += Vector3.down * 9.8f * Time.deltaTime;
            can.position += vel * Time.deltaTime;
            can.Rotate(tumble * Time.deltaTime, Space.World);
            if (can.position.y <= r && vel.y < 0f)
            {
                can.position = new Vector3(can.position.x, r, can.position.z);
                ScareSound(can.position, CanHit(), bounces == 0 ? 0.95f : 0.5f, 1.4f, counter ? 22f : 18f);
                vel.y = -vel.y * 0.32f;
                tumble *= 0.4f;
                bounces++;
                if (bounces >= 2 || vel.y < 0.5f) break;
            }
            yield return null;
        }
        if (can == null) yield break;
        can.rotation = lying;
        yield return RollCan(can, r, rollDir, Random.Range(0.9f, 1.35f), 0.75f, false, 0.55f);
    }

    // 캔을 굴린다 (바닥 높이를 따라간다: 바깥은 연석·도로가 낮다). 막히면 살짝 튕겨 멈춘다.
    IEnumerator RollCan(Transform can, float r, Vector3 dir, float speed, float decel, bool ground, float vol)
    {
        dir.y = 0;
        dir.Normalize();
        var axis = Vector3.Cross(Vector3.up, dir).normalized;
        var roll = ScareSound(can.position, CanRollClip(), 0f, 1.2f, 16f, true);
        roll.transform.SetParent(can, true);
        bool bounced = false;
        while (can != null && speed > 0.04f)
        {
            float step = speed * Time.deltaTime;
            var probe = can.position + Vector3.up * 0.0f;
            RaycastHit h;
            if (Physics.SphereCast(probe, r * 0.9f, dir, out h, step + 0.01f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && h.collider != walker)
            {
                if (!bounced) ScareSound(can.position, CanHit(), 0.3f, 1.2f, 14f);
                bounced = true;
                dir = Vector3.Reflect(dir, new Vector3(h.normal.x, 0, h.normal.z).normalized);
                axis = Vector3.Cross(Vector3.up, dir).normalized;
                speed *= 0.3f;
            }
            var pos = can.position + dir * step;
            if (ground)
            {
                RaycastHit g;
                if (Physics.Raycast(pos + Vector3.up * 0.6f, Vector3.down, out g, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && g.collider != walker)
                    pos.y = Mathf.MoveTowards(can.position.y, g.point.y + r, 3f * Time.deltaTime);
            }
            can.position = pos;
            can.Rotate(axis, step / r * Mathf.Rad2Deg, Space.World);
            if (roll != null) roll.volume = vol * Mathf.Clamp01(speed / 1.1f);
            speed -= decel * Time.deltaTime;
            yield return null;
        }
        if (roll != null) Destroy(roll.gameObject);
        // 멈춘 캔은 1.5초 넘게 안 보는 사이 없어진다 (바닥에 남으면 '바닥 깨끗함'과 어긋난다).
        // 치우기를 기다리는 동안은 '일어나는 중'이 아니다: 따로 돌려 ScareShowing 을 붙잡지 않는다 (봇 12-10: 발치의 캔을 보고 있으니
        // 자판기 연출의 글이 다음 연출이 올 때까지 안 떴다)
        if (can != null) scareRuns.Add(StartCoroutine(ClearCanUnseen(can)));
    }

    IEnumerator ClearCanUnseen(Transform can)
    {
        float unseen = 0f;
        while (can != null)
        {
            unseen = ScareSeen(can.position) ? 0f : unseen + Time.deltaTime;
            if (unseen > 1.5f) { Destroy(can.gameObject); yield break; }
            yield return null;
        }
    }

    // 바깥: 등 뒤 4~5m 에서 캔이 굴러와 발 옆을 지나간다
    bool ScareRollingCan(Vector3 eye)
    {
        var cam = Camera.main;
        var f = cam.transform.forward; f.y = 0; f.Normalize();
        var right = Vector3.Cross(Vector3.up, f);
        var feet = new Vector3(eye.x, 0, eye.z);
        for (int tries = 0; tries < 6; tries++)
        {
            float side = Random.value < 0.5f ? -1f : 1f;
            var start = feet - f * Random.Range(3.8f, 5f) + right * side * Random.Range(0.3f, 1.4f);
            var pass = feet + right * side * Random.Range(0.7f, 1.0f) + f * 1.5f;
            var dir = (pass - start).normalized;
            bool clear = OutsideLayout.Walkable(start) && OutsideLayout.Walkable(pass) && OutsideLayout.Walkable(start + dir * 2f);
            if (!clear) continue;
            // 굴러갈 길에 의자·탁자·벽이 없게 (발목 높이)
            RaycastHit h;
            float len = Vector3.Distance(start, pass) + 2f;
            if (Physics.SphereCast(start + Vector3.up * 0.15f, 0.06f, dir, out h, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && h.collider != walker) continue;
            Run(OutsideCan(start, dir, 0.7f));
            LastScareNote = "out_can";
            return true;
        }
        return false;
    }

    IEnumerator OutsideCan(Vector3 start, Vector3 dir, float vol)
    {
        float r, half;
        var can = ScareCan(out r, out half);
        float y = 0f;
        RaycastHit g;
        if (Physics.Raycast(start + Vector3.up * 1f, Vector3.down, out g, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && g.collider != walker) y = g.point.y;
        can.position = new Vector3(start.x, y + r, start.z);
        can.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Cross(Vector3.up, dir).normalized);
        ScareSound(can.position, CanHit(), 0.85f, 1.4f, 18f);   // 무언가 걷어찬 듯
        var at = can.position;
        Gaze(() => { if (can != null) at = can.position; return at; }, 1.6f, ScareGoing, 4.5f);
        yield return RollCan(can, r, dir, Random.Range(2.0f, 2.5f), 0.36f, true, vol);
    }

    IEnumerator TrashScare(Vector3 pile, Vector3 eye)
    {
        var at = pile + new Vector3(0, 0.45f, 0);
        Gaze(at, 1f, ScareGoing);
        ScareSound(at, Loud(Rustle(0), 1.8f), 1f, 1.5f, 20f);   // 4~16m 밖이라 +2.4dB 였다 (12-16 재평가)
        yield return new WaitForSeconds(0.55f);
        ScareSound(at, Loud(Rustle(3), 1.6f), 1f, 1.5f, 20f);
        yield return new WaitForSeconds(0.25f);
        var to = new Vector3(eye.x, 0, eye.z) - new Vector3(pile.x, 0, pile.z);
        var dir = (to.normalized + new Vector3(Random.Range(-0.3f, 0.3f), 0, Random.Range(-0.3f, 0.3f))).normalized;
        yield return OutsideCan(pile + dir * 0.55f, dir, 0.6f);
    }

    // ------------------------------------------------------------ 소리만

    IEnumerator CeilingScare(Vector3 at)
    {
        ScareSound(at, CeilingThud(), 1f, 3f, 14f).pitch = Random.Range(0.85f, 1f);
        // 천장을 올려다보고, 끌려가는 소리를 눈으로 쫓는다 (머리 바로 위로는 고개가 휙 돌지 않게 조금 앞쪽을)
        var up = at + (Camera.main != null ? FlatDir(Camera.main.transform.forward) : Vector3.forward) * 1.7f;
        Gaze(() => up, 1.5f, ScareGoing, 6f);
        yield return new WaitForSeconds(1.9f);
        // 무언가를 끌고 머리 위를 지나간다
        var cam = Camera.main;
        var f = cam != null ? cam.transform.forward : Vector3.forward;
        f.y = 0; f.Normalize();
        var side = Vector3.Cross(Vector3.up, f) * (Random.value < 0.5f ? -1f : 1f);
        var from = at - side * 2.5f - f * 1f;
        var to = at + side * 3f + f * 0.5f;
        var s = ScareSound(from, CeilingDrag(), 0.85f, 3f, 14f);
        float len = s.clip.length;
        for (float t = 0; t < len && s != null; t += Time.deltaTime)
        {
            s.transform.position = Vector3.Lerp(from, to, t / len);
            up = s.transform.position + f * 2.2f;
            yield return null;
        }
    }

    IEnumerator KnockScare(Vector3 at)
    {
        ScareSound(at, DoorKnock(), 0.95f, 2.2f, 22f);
        Gaze(at, 1.5f, ScareGoing, 6f);   // 문을 보고 있는데 한 번 더
        yield return new WaitForSeconds(Random.Range(2.6f, 3.6f));
        ScareSound(at, DoorKnock1(), 0.7f, 2.2f, 22f).pitch = 0.92f;
        // 마지막은 문이 들썩인다
        if (storageDoor != null && !storageOpen && !storageMoving && !doorSaved)
        {
            doorSaved = true; doorLocalPos = storageDoor.localPosition; doorLocalRot = storageDoor.localRotation;
            yield return Jolt(storageDoor, 0.22f, 1.2f);
            doorSaved = false;
        }
        yield return new WaitForSeconds(0.7f);
    }

    IEnumerator FreezerScare(Vector3 at)
    {
        ScareSound(at, FreezerSlideClip(), 0.75f, 1.8f, 16f);
        Gaze(at, 1.6f, ScareGoing, 6f);
        yield return SlideLid(0f, 0.7f, 0.9f);
        yield return new WaitForSeconds(0.9f);
        ScareSound(at, FreezerSlideClip(), 0.6f, 1.8f, 16f).pitch = 1.15f;
        yield return SlideLid(0.7f, 0f, 0.45f);
        ScareSound(at, LidThump(), 0.7f, 1.8f, 16f);
        yield return new WaitForSeconds(0.6f);
    }

    // 냉동고 유리 뚜껑이 혼자 밀린다 (고개를 돌려 보게 되면서 눈에도 보이게, 12-14). a·b: 열린 정도 0~1 (StoreWorld.ChoreTools.cs LidAt)
    IEnumerator SlideLid(float a, float b, float sec)
    {
        if (freezerLid == null) LidFind();
        var main = Camera.main;
        float sx = main != null && main.transform.position.x < StoreLayout.Freezer.x ? -1f : 1f;
        for (float t = 0f; t < sec; t += Time.deltaTime) { LidAt(sx, Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t / sec))); yield return null; }
        LidAt(sx, b);
        if (b == 0f) LidRestore();
    }

    IEnumerator CurtainScare(Vector3 door)
    {
        ScareSound(door, Rustle(0), 0.75f, 1.5f, 14f);
        if (!InWalkIn && gazeAt == null) Gaze(door, 1.5f);
        var want = new float[walkInStrips.Count];
        for (int i = 0; i < want.Length; i++) want[i] = -Random.Range(42f, 66f);
        // 한가운데부터 바깥쪽으로 차례로 젖혀진다 (누가 몸으로 밀고 나온 것처럼)
        float t = 0f;
        while (t < 0.55f)
        {
            t += Time.deltaTime;
            for (int i = 0; i < walkInStrips.Count; i++)
            {
                float mid = (walkInStrips.Count - 1) / 2f;
                float delay = Mathf.Abs(i - mid) * 0.05f;
                float k = Mathf.Clamp01((t - delay) / 0.18f);
                if (k > 0f && t < 0.35f + delay) walkInStripAngles[i] = Mathf.Min(walkInStripAngles[i], want[i] * k);
            }
            yield return null;
        }
        // 돌아올 때 몇 번 흔들린다 (UpdateWalkIn 이 0 으로 천천히 돌린다)
        yield return new WaitForSeconds(0.5f);
        for (int i = 0; i < walkInStrips.Count; i++) walkInStripAngles[i] += Random.Range(8f, 18f);
    }

    IEnumerator GlassScare(Vector3 at)
    {
        ScareSound(at, GlassKnockClip(), 0.9f, 2.5f, 30f);
        Gaze(at, 1.5f, ScareGoing, 6f);
        yield return new WaitForSeconds(GlassKnockClip().length + Random.Range(1.6f, 2.4f));
        var s = ScareSound(at + new Vector3(Random.Range(-0.6f, 0.6f), 0.15f, 0), GlassKnockClip(), 0.65f, 2.5f, 30f);
        s.pitch = 0.88f;
        yield return new WaitForSeconds(GlassKnockClip().length + 0.4f);
    }

    // ------------------------------------------------------------ 따라오는 발소리

    // UpdatePatrol 에서 내 발소리가 날 때마다: 한 박자 늦게 등 뒤에서 똑같이 한 걸음
    void ScarePlayerStep(Vector3 player)
    {
        if (!following || followStopped) return;
        var cam = Camera.main;
        if (cam == null) return;
        var f = cam.transform.forward; f.y = 0; f.Normalize();
        followQueue.Add(new KeyValuePair<float, Vector3>(Time.time + Random.Range(0.28f, 0.36f), player - f * 3.6f));
        followLastStep = Time.time;
    }

    // UpdatePatrol 에서 (매 프레임)
    void UpdateScares(Vector3 player)
    {
        if (!following) return;
        var cam = Camera.main;
        for (int i = followQueue.Count - 1; i >= 0; i--)
            if (Time.time >= followQueue[i].Key)
            {
                followPos = followQueue[i].Value;
                PlayFoot("labor", followPos, 0.62f);
                followQueue.RemoveAt(i);
                followLeft--;
                followPlayed++;
            }
        if (followStopped) { if (followQueue.Count == 0) { following = false; Gaze(followPos + Vector3.up * 1.4f, 1.1f); } return; }
        // 몇 걸음 따라오면 홱 돌아본다 (그러면 바로 아래에서 그친다)
        if (followPlayed >= 4 && gazeAt == null) Gaze(followPos + Vector3.up * 1.4f, 1.1f);
        // 돌아보면 그친다 (그 발소리가 난 쪽을 보면)
        if (cam != null && followPlayed > 0)
        {
            var f = cam.transform.forward; f.y = 0;
            var to = followPos - player; to.y = 0;
            if (f.sqrMagnitude > 1e-4f && to.sqrMagnitude > 1e-4f && Vector3.Dot(f.normalized, to.normalized) > 0.45f)
            {
                following = false;
                followQueue.Clear();
                return;
            }
        }
        // 내가 멈추면 한 걸음만 더 오고 그친다
        if (followPlayed >= 1 && Time.time - followLastStep > 0.9f)
        {
            var f = cam != null ? cam.transform.forward : Vector3.forward;
            f.y = 0; f.Normalize();
            followQueue.Add(new KeyValuePair<float, Vector3>(Time.time + 0.4f, player - f * 3.0f));
            followStopped = true;
            return;
        }
        if (followLeft <= 0 || Time.time > followEnd) following = false;
    }

    // ------------------------------------------------------------ 지나가는 차

    // Outside 를 준비할 때 한 번: 늘 켜 둔 채 멀리 둔다
    void EnsureCarBeam()
    {
        if (carBeam != null) return;
        var go = new GameObject("Scare_CarBeam");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(0, -50f, 0);
        carBeam = go.AddComponent<Light>();
        carBeam.type = LightType.Spot;
        carBeam.color = new Color(1f, 0.93f, 0.8f);
        carBeam.range = 26f;
        carBeam.spotAngle = 62f;
        carBeam.innerSpotAngle = 30f;
        carBeam.intensity = CarBeamOff;
        carBeam.shadows = LightShadows.None;
    }

    IEnumerator CarScare(Vector3 eye)
    {
        bool near = Random.value < 0.5f;
        float z = near ? 15.3f : 18.9f;
        float dirX = near ? 1f : -1f;
        float x0 = -46f * dirX, x1 = 46f * dirX;
        bool creep = Random.value < 0.4f && Day >= 5;
        var car = BuildCar(dirX);
        scareProps.Add(car.gameObject);
        AddVehicle(car, 2.25f, 0.92f);   // 뚫고 지나가지 못한다 (StoreWorld.Bodies.cs)
        car.position = new Vector3(x0, OutsideLayout.RoadY, z);
        var hum = ScareSound(car.position + Vector3.up * 0.5f, CarHumClip(), 0.75f, 3f, 55f, true);
        hum.transform.SetParent(car, true);
        hum.dopplerLevel = 0.5f;
        EnsureCarBeam();
        LastScareNote = "out_car" + (creep ? " creep" : "") + " z=" + z;
        float speed = 12.5f, x = x0, crawlLeft = Random.Range(4f, 6f);
        float blocked = 0f, honkAt = 0f, dark = 0f;   // 누가 앞을 막아섰다
        bool watched = false;
        while (car != null && (x - x1) * dirX < 0f)
        {
            float target = 12.5f;
            if (creep && Mathf.Abs(x - 0f) < 10f && crawlLeft > 0f) { target = 1.8f; if (speed < 2.5f) crawlLeft -= Time.deltaTime; }
            // 내가 차로에 서 있으면 경적을 울리며 선다. 비키지 않으면 전조등이 꺼지고, 잠시 뒤 켜지며 길게 울린다
            float room = RoadAhead(car.position, dirX, 2.25f, 0.92f);
            bool stop = room < 26f;
            if (stop)
            {
                target = BrakeFor(room, speed, target);
                if (Time.time > honkAt && dark <= 0f) { honkAt = Time.time + (speed > 1f ? 1.4f : 6f); ScareSound(car.position + new Vector3(dirX * 2f, 0.7f, 0f), HornClip(), 0.8f, 4f, 60f); }
                if (speed < 0.3f) blocked += Time.deltaTime;
                if (blocked > 9f && dark <= 0f) { blocked = -30f; dark = 3.2f; LastScareNote = "out_car blocked dark"; }
            }
            speed = Mathf.MoveTowards(speed, target, (target < speed ? (stop ? 16f : 6f) : 4f) * Time.deltaTime);
            x += dirX * Mathf.Min(speed * Time.deltaTime, Mathf.Max(0f, room - 0.35f));
            if (dark > 0f)
            {
                dark -= Time.deltaTime;
                if (hum != null) hum.volume = dark > 0f ? 0f : 0.75f;
                if (dark <= 0f) ScareSound(car.position + new Vector3(dirX * 2f, 0.7f, 0f), HornClip(), 1f, 5f, 60f);
            }
            car.position = new Vector3(x, OutsideLayout.RoadY, z);
            // 가까이 오면 눈으로 쫓는다 (걸음 속도로 늦추는 차는 더 오래). 지나가면 놓아 준다
            float gone = patrolling && Camera.main != null ? (x - Camera.main.transform.position.x) * dirX : 0f;
            if (!watched && gone > -17f) { watched = true; Gaze(() => car != null ? car.position + Vector3.up * 0.8f : new Vector3(x, 0.8f, z), creep ? 3.6f : 2.2f); }
            if (gone > 8f) LetGo();
            if (hum != null) hum.pitch = 0.75f + speed / 25f;
            foreach (Transform w in car) if (w.name == "Car_Wheel") w.Rotate(Vector3.up, -speed / 0.32f * Mathf.Rad2Deg * Time.deltaTime * dirX, Space.Self);
            if (carBeam != null)
            {
                carBeam.transform.position = car.position + new Vector3(dirX * 2.3f, 0.75f, 0);
                carBeam.transform.rotation = Quaternion.LookRotation(new Vector3(dirX, -0.1f, 0f));
                carBeam.intensity = dark > 0f ? CarBeamOff : 9f;
            }
            yield return null;
        }
        if (carBeam != null) { carBeam.intensity = CarBeamOff; carBeam.transform.position = new Vector3(0, -50f, 0); }
        if (car != null) Destroy(car.gameObject);
    }

    // 승용차 하나 (둥근 차체·창 띠·바퀴·전조등·미등). dirX 쪽이 앞.
    Transform BuildCar(float dirX)
    {
        var root = new GameObject("Scare_Car").transform;
        making = root.gameObject.AddComponent<OwnedAssets>();   // 재질·메시는 차와 함께 지운다
        var colors = new[] { new Color(0.12f, 0.12f, 0.13f), new Color(0.55f, 0.56f, 0.58f), new Color(0.78f, 0.78f, 0.76f), new Color(0.16f, 0.2f, 0.3f) };
        var paint = BusWorn(null, colors[Random.Range(0, colors.Length)], 0.72f, 0.12f, 0.45f, 0.35f, 0.25f);
        var glass = BusLit(new Color(0.02f, 0.025f, 0.03f), 0.93f);
        var tire = BusLit(new Color(0.035f, 0.035f, 0.035f), 0.25f);
        var head = Own(Glow(new Color(1f, 0.95f, 0.82f), 3f));
        var tail = Own(Glow(new Color(0.9f, 0.05f, 0.03f), 2.2f));
        var b = new RoundMesh.Builder { groundY = 0f, dirtHeight = 0.5f };
        // 아래 차체 (둥근 상자), 위 유리 칸: 앞유리·뒷유리가 비스듬한 사다리꼴 (지붕만 칠)
        RoundMesh.Box(b, new Vector3(0, 0.57f, 0), new Vector3(4.45f, 0.76f, 1.8f), 0.18f, 3, null, f => 0, (f, p) => Vector2.zero, 0.5f);
        float by = 0.94f, ty = 1.42f, bx0 = -1.6f, bx1 = 1.0f, tx0 = -0.95f, tx1 = 0.28f, bz = 0.8f, tz = 0.67f;
        var uv0 = Vector2.zero; var uv1 = Vector2.one;
        RoundMesh.Quad(b, 1, new Vector3(bx1, by, -bz), new Vector3(bx1, by, bz), new Vector3(tx1, ty, tz), new Vector3(tx1, ty, -tz), new Vector3(0.54f, 0.84f, 0).normalized, uv0, uv1);   // 앞유리
        RoundMesh.Quad(b, 1, new Vector3(bx0, by, bz), new Vector3(bx0, by, -bz), new Vector3(tx0, ty, -tz), new Vector3(tx0, ty, tz), new Vector3(-0.6f, 0.8f, 0).normalized, uv0, uv1);  // 뒷유리
        foreach (float sz in new[] { -1f, 1f })   // 옆 유리 (위로 갈수록 안쪽으로)
            RoundMesh.Quad(b, 1, new Vector3(bx0, by, bz * sz), new Vector3(bx1, by, bz * sz), new Vector3(tx1, ty, tz * sz), new Vector3(tx0, ty, tz * sz), new Vector3(0, 0.26f, sz).normalized, uv0, uv1);
        RoundMesh.Quad(b, 0, new Vector3(tx0, ty, -tz), new Vector3(tx1, ty, -tz), new Vector3(tx1, ty, tz), new Vector3(tx0, ty, tz), Vector3.up, uv0, uv1);   // 지붕
        var go = new GameObject("Car_Body");
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = Own(b.ToMesh("Scare_Car"));
        go.AddComponent<MeshRenderer>().sharedMaterials = new[] { paint, glass };
        go.transform.localRotation = Quaternion.Euler(0, dirX > 0 ? 0f : 180f, 0);
        var body = go.transform;
        // 바퀴 (메시 하나를 넷이 쓴다)
        var wb = new RoundMesh.Builder();
        RoundMesh.Lathe(wb, 0, Vector3.zero, Quaternion.identity, RoundMesh_Prof(0.2f, -0.1f, 0.29f, -0.105f, 0.32f, -0.07f, 0.32f, 0.07f, 0.29f, 0.105f, 0.2f, 0.1f, 0.0f, 0.1f), 18);
        var wheel = Own(wb.ToMesh("Car_Wheel"));
        foreach (float wx in new[] { -1.38f, 1.38f })
            foreach (float wz in new[] { -0.82f, 0.82f })
            {
                var w = new GameObject("Car_Wheel").transform;
                w.SetParent(root, false);
                w.localPosition = body.localRotation * new Vector3(wx, 0.32f, wz);
                w.localRotation = Quaternion.Euler(wz > 0 ? 90f : -90f, 0, 0);
                var wg = new GameObject("Car_WheelMesh");
                wg.transform.SetParent(w, false);
                wg.AddComponent<MeshFilter>().sharedMesh = wheel;
                wg.AddComponent<MeshRenderer>().sharedMaterial = tire;
            }
        // 전조등·미등 (앞 +x)
        foreach (float lz in new[] { -0.62f, 0.62f })
        {
            var h = Part(PrimitiveType.Cube, body, new Vector3(2.215f, 0.72f, lz), new Vector3(0.04f, 0.12f, 0.3f), head, Color.white);
            h.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var t = Part(PrimitiveType.Cube, body, new Vector3(-2.215f, 0.78f, lz), new Vector3(0.04f, 0.1f, 0.34f), tail, Color.white);
            t.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        making = null;
        return root;
    }

    int Day { get { return scareDay; } }
    int scareDay;
    public void SetScareDay(int day) { scareDay = day; }
}
