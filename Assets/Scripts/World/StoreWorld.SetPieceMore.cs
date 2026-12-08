using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 공포 연출 더 (PLAN_STEAM 2-3, 12-07). StoreWorld.SetPiece.cs 와 같은 규칙: 판정 영역도 충돌체도 없고, 보고 나면 남는 것이 없다 (EndScares 가 치운다).
// 셋 다 안 보는 사이 소리(신호)가 나고, 보러 가면 드러난다. 드러난 뒤 글은 setPieceNote 로 넘긴다.
//  cctv_me   CctvMe: 계산대 쪽 CCTV 모니터가 지직거린다(안 보는 동안 계속). 모니터를 앞에서 보면 화면이 걷히고, 화면 속 내가
//            (늘 나를 따라 걷고 내가 보는 쪽으로 몸을 돌리는 CCTV 속 나, StoreWorld.cs BuildClerk) 나를 따라 하지 않고 멈춰 선다.
//            천천히 CCTV 카메라 쪽으로 돌아서서 렌즈를 올려다본다. 단계 2: 그리고 화면이 튈 때마다 카메라에 더 가까이 서 있다
//            (가운데쯤 → 카메라 바로 밑에서 렌즈를 올려다본다. 계산대 끝이 막고 있어 걸어오게 하지 않았다).
//            지직, 하고 다시 내 자리에서 나를 따라 한다. 사람을 더 세우지 않는다: 이상현상 'CCTV에만 보이는 사람'(cctv_figure)과 다르다
//            (그 이상현상이 있는 순찰엔 고르지 않는다, RunRules.SetPieceClash).
//  tag_door  TagDoor: 창고 문 밑에서 플라스틱이 바닥을 긁는 소리. 가 보면 문 밑으로 내 사원증이 반쯤 밀려 나와 있다
//            (Resources/Anomaly/name_tag.png, Tools/story/setpiece_art.py: 내 사진, 이름 칸은 손톱으로 긁혔다).
//            주우려고 다가가면(1.5m, 본 지 1.8초 뒤부터) 또는 5초 보고 있으면 문 밑으로 홱 끌려 들어간다. 단계 2: 그리고 문 안쪽에서 쿵, 쿵 (문이 들썩인다).
//            보지 않으면 45초 뒤 조용히 들어간다.
//  out_bus   DarkBus: 정류장 쪽을 안 보는 사이 불이 다 꺼진 버스가 선다 (치익, 낮은 공회전). 출근길 버스(StoreWorld.Bus.cs)와 같은 차를
//            불을 모두 끄고 세운다 (조명은 지운다: 바깥 순찰 중에 조명을 늘리면 URP 조명 목록이 밀린다, Scares.cs carBeam).
//            보면 버스 안 불이 한순간 켜진다: 창가 자리마다 얼굴 없는 사람이 이쪽을 보고 앉아 있고, 내 앞 창에는 초록 조끼를 입은 내가
//            (Resources/Vehicles/bus_pane_*). 꺼졌다 다시 한순간 켜지면 비어 있다. 단계 2: 다시 켜지면 빈자리 없이 꽉 차 이쪽을 본다.
//            그리고 불 꺼진 채 문 닫는 소리를 내고 떠난다. 안 보면 40초 뒤 그냥 떠난다.
public partial class StoreWorld
{
    bool clerkHeld;                      // cctv_me: CCTV 속 내가 나를 따라 하지 않는다 (StoreWorld.cs·Patrol.cs 가 본다)
    GameObject tagCard;
    bool doorSaved;
    Vector3 doorLocalPos;
    Quaternion doorLocalRot;
    Transform darkBus;
    readonly List<Material> darkBusMats = new List<Material>();
    static AudioClip tagSlide, tagDoorThud;

    public bool ClerkHeld { get { return clerkHeld; } }

    // EndScares 에서: CCTV 속 나를 다시 나를 따라 하게, 창고 문을 제자리에 (치운 소품은 scareProps 가 지운다)
    void EndSetPieceMore()
    {
        if (clerkHeld && clerk != null)
        {
            var walk = clerk.GetComponentInChildren<ProceduralWalk>();
            if (walk != null) walk.lookAt = null;
            SetSpeed(clerk, 0f);
        }
        clerkHeld = false;
        tagCard = null;
        if (doorSaved && storageDoor != null) { storageDoor.localPosition = doorLocalPos; storageDoor.localRotation = doorLocalRot; }
        doorSaved = false;
        darkBus = null;
        foreach (var m in darkBusMats) if (m != null) Destroy(m);
        darkBusMats.Clear();
    }

    // 그 점이 지금 화면 안에 있는가 (가리는 것은 보지 않는다: 몸을 돌리면 보일 곳)
    bool InFrame(Vector3 p, float margin)
    {
        var cam = Camera.main;
        if (cam == null) return false;
        var v = cam.WorldToViewportPoint(p);
        return v.z > 0.1f && v.x > -margin && v.x < 1f + margin && v.y > -margin && v.y < 1f + margin;
    }

    // ------------------------------------------------------------ cctv_me

    public bool CctvMe(int level)
    {
        var cam = Camera.main;
        if (cam == null || storeRoot == null || outsideMode || cctvMonitor == null || cctvCamera == null || clerk == null) return false;
        if (BellGhostOn || clerkHeld) return false;
        Run(CctvMeRun(level));
        LastScareNote = "cctv_me L" + level;
        return true;
    }

    // 모니터를 앞에서 보고 있는가 (호출벨 뒤 CCTV 와 같다: 계산대 앞에서는 모니터 뒤판만 보인다)
    bool MonitorWatched()
    {
        var cam = Camera.main;
        if (cam == null || cctvMonitor == null) return false;
        var mon = cctvMonitor.bounds.center;
        bool front = Vector3.Dot(cam.transform.position - mon, -cctvMonitor.transform.forward) > 0.05f;
        return front && Vector3.Distance(cam.transform.position, mon) < 3.2f && ScareSeen(mon);
    }

    IEnumerator CctvMeRun(int level)
    {
        var mon = cctvMonitor.bounds.center;
        var hiss = ScareSound(mon, StaticClip(), 0.55f, 1.5f, 22f, true);
        if (cctvNoise == null) cctvNoise = NoiseTexture();
        var mat = cctvMonitor.material;
        if (cctvFeed == null) cctvFeed = mat.mainTexture;
        // 안 보는 동안 계속 지직거린다. 앞에서 0.4초 보면 화면이 걷힌다
        float end = Time.time + 45f, seen = 0f;
        bool looked = false;
        while (Time.time < end)
        {
            mat.mainTexture = Random.value < 0.85f ? (Texture)cctvNoise : cctvFeed;
            mat.mainTextureOffset = new Vector2(Random.value, Random.value);
            seen = MonitorWatched() ? seen + Time.deltaTime : 0f;
            if (seen > 0.4f) { looked = true; break; }
            yield return null;
        }
        RestoreCctvFeed();
        if (!looked || clerk == null)
        {
            if (hiss != null) Destroy(hiss.gameObject);
            LastScareNote = "cctv_me unseen";
            yield break;
        }
        if (hiss != null) hiss.volume = 0.1f;
        // 화면 속 나는 내 자리에 서 있다가, 나를 따라 하지 않는다
        clerkHeld = true;
        SetSpeed(clerk, 0f);
        var walk = clerk.GetComponentInChildren<ProceduralWalk>();
        var lens = cctvCamera.transform.position;
        yield return new WaitForSeconds(0.9f);
        // 천천히 카메라 쪽으로 돌아선다
        var from = clerk.rotation;
        var toCam = lens - clerk.position;
        toCam.y = 0f;
        var to = toCam.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCam) : from;
        for (float t = 0f; t < 1.7f && clerk != null; t += Time.deltaTime)
        {
            clerk.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t / 1.7f));
            if (t > 0.9f && walk != null) walk.lookAt = lens;   // 다 돌아설 즈음 렌즈를 올려다본다
            yield return null;
        }
        if (clerk == null) yield break;
        clerk.rotation = to;
        if (walk != null) walk.lookAt = lens;
        yield return new WaitForSeconds(1.5f);
        bool came = false;
        if (level >= 2)
        {
            // 화면이 튈 때마다 카메라에 더 가까이 서 있다 (가운데쯤 → 카메라 바로 밑). 걸어오지 않는다:
            // 계산대 안에서 카메라까지는 계산대 끝이 막고 있고, 화면 밖으로 걸어 나가 버린다
            var spots = new List<Vector3>();
            var mid = CctvMeSpot(3.2f, 4.8f);
            var near = CctvMeSpot(1.6f, 2.6f);
            if (mid.HasValue) spots.Add(mid.Value);
            if (near.HasValue) spots.Add(near.Value);
            foreach (var p in spots)
            {
                if (hiss != null) hiss.volume = 0.75f;
                clerk.position = p;
                var look = lens - p;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) clerk.rotation = Quaternion.LookRotation(look);
                if (walk != null) walk.lookAt = lens;
                yield return CctvStatic(0.32f, hiss);
                if (hiss != null) hiss.volume = 0.1f;
                came = p == (near ?? Vector3.zero) || came;
                yield return new WaitForSeconds(p == (near ?? Vector3.zero) ? 1.8f : 1.2f);
            }
        }
        // 지직, 하고 다시 나를 따라 한다
        if (hiss != null) hiss.volume = 0.75f;
        yield return CctvStatic(0.45f, hiss);
        if (walk != null) walk.lookAt = null;
        clerkHeld = false;
        if (hiss != null) Destroy(hiss.gameObject);
        LastScareNote = "cctv_me_seen L" + level + (came ? " came" : "");
        setPieceNote = level >= 2 && came
            ? Lang.T("…화면 속 내가 나를 따라 하지 않았다. 멈춰 서서 카메라 쪽으로 돌아서더니 렌즈를 올려다봤다. 화면이 튈 때마다 카메라에 더 가까이 서 있었다. 마지막엔 카메라 바로 밑에서 렌즈를 올려다보고 있었다. 지직— 화면 속 나는 다시 내 자리에 있다.")
            : Lang.T("…화면 속 내가 나를 따라 하지 않았다. 멈춰 서서 천천히 카메라 쪽으로 돌아서더니 렌즈를 올려다봤다. 나는 모니터를 보고 있는데. 지직— 화면 속 나는 다시 나를 따라 한다.");
    }

    // CCTV 카메라 앞 dMin~dMax m 에서 CCTV 속 내가 설 수 있고 머리가 화면 안에 드는 자리 (카메라가 보는 쪽에 가까운 것부터)
    Vector3? CctvMeSpot(float dMin, float dMax)
    {
        if (cctvCamera == null) return null;
        var lens = cctvCamera.transform.position;
        var floor = new Vector3(lens.x, 0f, lens.z);
        var fwd = cctvCamera.transform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) return null;
        fwd.Normalize();
        foreach (float off in new[] { 0f, 6f, -6f, 12f, -12f, 18f, -18f, 24f, -24f })
            for (float d = dMin; d <= dMax + 0.01f; d += 0.2f)
            {
                var p = floor + Quaternion.Euler(0f, off, 0f) * fwd * d;
                var v = cctvCamera.WorldToViewportPoint(p + Vector3.up * 1.55f);
                if (v.z < 0.3f || v.x < 0.22f || v.x > 0.78f || v.y < 0.2f || v.y > 0.92f) continue;
                if (ClerkClear(p)) return p;
            }
        return null;
    }

    // CCTV 속 내가 설 수 있는 자리 (StandClear 와 같다. 나와 CCTV 속 나 자신은 빼고)
    bool ClerkClear(Vector3 floor)
    {
        foreach (var c in Physics.OverlapCapsule(floor + Vector3.up * 0.35f, floor + Vector3.up * 1.6f, 0.22f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (c != walker && !c.transform.IsChildOf(clerk)) return false;
        return floor.x > -StoreLayout.HalfWidth + 0.3f && floor.x < StoreLayout.HalfWidth - 0.3f && floor.z > StoreLayout.BackZ + 0.3f && floor.z < StoreLayout.FrontZ - 0.3f;
    }

    // ------------------------------------------------------------ tag_door

    // 문 밑으로 반쯤 나온 사원증 (윗부분은 문 밑에 들어가 있다). 문은 매장 쪽(+x)을 본다
    // 목줄 달린 사원증 케이스 크기 (멀리서도 바닥의 하얀 카드로 보이게 실제보다 조금 크다)
    static readonly Vector3 TagAt = new Vector3(StoreLayout.StorageDoor.x + 0.095f, 0.004f, StoreLayout.StorageDoor.z + 0.1f);
    static readonly Vector2 TagSize = new Vector2(0.15f, 0.24f);

    // 창고 문 밑이 안 보일 때 (3.5~14m) 사원증을 밀어 내는 소리와 함께 놓는다
    public bool TagDoor(int level)
    {
        var cam = Camera.main;
        if (cam == null || storeRoot == null || outsideMode || InWalkIn || tagCard != null) return false;
        float d = Flat(cam.transform.position, TagAt);
        if (d < 3.5f || d > 14f || ScareSeen(TagAt + Vector3.up * 0.04f)) return false;
        var tex = Resources.Load<Texture2D>("Anomaly/name_tag");
        if (tex == null) return false;
        tex.wrapMode = TextureWrapMode.Clamp;
        var holder = new GameObject("Scare_NameTag").transform;
        holder.SetParent(storeRoot, true);
        tagCard = holder.gameObject;
        scareProps.Add(tagCard);
        // 바닥에 눕혀(앞면이 위) 윗부분(목줄 구멍)이 문 쪽(-x)으로
        var rot = Quaternion.Euler(90f, -90f + Random.Range(-14f, 14f), 0f);
        var q = Card(holder, TagAt, rot, TagSize, ArtGlow(tex, new Color(0.78f, 0.78f, 0.76f, 1f)));
        q.layer = ScareLayer;
        foreach (var c in q.GetComponentsInChildren<Collider>(true)) Destroy(c);
        Run(TagDoorRun(level));
        LastScareNote = "tag_door L" + level + " d=" + d.ToString("F1");
        return true;
    }

    IEnumerator TagDoorRun(int level)
    {
        if (tagSlide == null) tagSlide = TagSlideClip();
        ScareSound(TagAt + Vector3.up * 0.05f, tagSlide, 0.9f, 1.5f, 18f);
        float end = Time.time + 45f, seen = 0f, seenAt = -1f;
        bool noted = false;
        while (Time.time < end && tagCard != null)
        {
            var cam = Camera.main;
            if (cam == null) break;
            float d = Flat(cam.transform.position, TagAt);
            bool look = d < 4.5f && ScareSeen(TagAt + Vector3.up * 0.04f);
            if (!noted)
            {
                seen = look ? seen + Time.deltaTime : 0f;
                if (seen > 0.6f)
                {
                    noted = true;
                    seenAt = Time.time;
                    setPieceNote = Lang.T("창고 문 밑으로 사원증 하나가 반쯤 밀려 나와 있다. …내 사진이다. 이름 칸은 손톱으로 긁혀 있다.");
                    LastScareNote = "tag_door_seen d=" + d.ToString("F1");
                }
            }
            else if ((d < 1.5f && Time.time - seenAt > 1.8f) || Time.time - seenAt > 5f) break;   // 주우려고 다가가거나 한참 보고 있으면 (글을 읽을 틈은 준다)
            yield return null;
        }
        if (tagCard == null) yield break;
        var tr = tagCard.transform;
        if (!noted)
        {
            // 보지 않았으면 조용히 들어간다
            Destroy(tagCard);
            tagCard = null;
            LastScareNote = "tag_door unseen";
            yield break;
        }
        // 홱: 문 밑으로 끌려 들어간다
        var s = ScareSound(TagAt + Vector3.up * 0.05f, tagSlide, 1f, 1f, 14f);
        s.pitch = 1.4f;
        var from = tr.position;
        var to = from + Vector3.left * 0.34f;
        for (float t = 0f; t < 0.15f && tr != null; t += Time.deltaTime)
        {
            tr.position = Vector3.Lerp(from, to, t * t / (0.15f * 0.15f));
            yield return null;
        }
        if (tagCard != null) Destroy(tagCard);
        tagCard = null;
        if (level >= 2)
        {
            yield return new WaitForSeconds(0.6f);
            if (tagDoorThud == null) tagDoorThud = Thud("tag_door_thud", 1, 0.3f, 88f, 0.7f, 1f);
            if (storageDoor != null && !doorSaved) { doorSaved = true; doorLocalPos = storageDoor.localPosition; doorLocalRot = storageDoor.localRotation; }
            for (int i = 0; i < 2; i++)
            {
                ScareSound(StoreLayout.StorageDoor + new Vector3(-0.05f, -0.1f, 0f), tagDoorThud, 1f, 2.5f, 24f).pitch = Random.Range(0.9f, 1.0f);
                if (storageDoor != null) Run(Jolt(storageDoor, 0.24f, 1.8f));
                yield return new WaitForSeconds(0.55f);
            }
            setPieceNote = Lang.T("…다가가자 사원증이 문 밑으로 홱 끌려 들어갔다. 그리고 문 안쪽에서 쿵, 쿵. 문이 들썩였다.");
        }
        else setPieceNote = Lang.T("…다가가자 사원증이 문 밑으로 홱 끌려 들어갔다. 안쪽에서 누가 목줄을 잡아당긴 것처럼.");
        LastScareNote = "tag_door_pulled L" + level;
    }

    // ------------------------------------------------------------ out_bus

    // 앞 인도에 있고 정류장 쪽을 안 보고 있을 때, 불 꺼진 버스를 정류장에 세운다 (출근길 버스와 같은 자리)
    public bool DarkBus(int level)
    {
        var cam = Camera.main;
        if (cam == null || !outsideMode || darkBus != null) return false;
        var eye = cam.transform.position;
        if (eye.z < StoreLayout.FrontZ + 0.3f || eye.z > OutsideLayout.SidewalkFar + 0.6f || eye.x < OutsideLayout.LeftEnd || eye.x > OutsideLayout.RightEnd) return false;
        var at = new Vector3(OutsideLayout.CommuteStart.x - 2.0f, OutsideLayout.RoadY, OutsideLayout.BusLaneZ + 0.55f);
        float d = Flat(eye, at);
        if (d < 9f || d > 36f) return false;
        foreach (float x in new[] { BusX0, 0f, BusX1 })
            if (InFrame(at + new Vector3(x, 1.8f, -BusW / 2f), 0.15f)) return false;
        darkBus = BuildBus();
        darkBus.name = "Scare_DarkBus";
        darkBus.position = at;
        scareProps.Add(darkBus.gameObject);
        // 불을 다 끈다: 조명은 지우고, 빛나는 판은 꺼진 검은 유리로
        foreach (var l in darkBus.GetComponentsInChildren<Light>(true)) { l.enabled = false; Destroy(l.gameObject); }
        foreach (var c in darkBus.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (var r in darkBus.GetComponentsInChildren<Renderer>(true))
        {
            r.gameObject.layer = ScareLayer;
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null || !m.HasProperty("_EmissionColor") || !m.IsKeywordEnabled("_EMISSION")) continue;
                m = new Material(m);
                darkBusMats.Add(m);
                m.SetColor("_EmissionColor", Color.black);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.025f, 0.027f, 0.03f));
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.9f);
                mats[i] = m;
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
        Run(DarkBusRun(darkBus, level));
        LastScareNote = "out_bus L" + level + " d=" + d.ToString("F1");
        return true;
    }

    IEnumerator DarkBusRun(Transform bus, int level)
    {
        var engine = Mix.Route(bus.gameObject.AddComponent<AudioSource>(), Mix.Kind.Amb);
        engine.clip = busEngineClip ?? (busEngineClip = BusEngine());
        engine.loop = true;
        engine.spatialBlend = 1f;
        engine.rolloffMode = AudioRolloffMode.Linear;
        engine.minDistance = 4f;
        engine.maxDistance = 60f;
        engine.volume = 0.55f;
        engine.pitch = 0.62f;   // 낮은 공회전
        engine.dopplerLevel = 0f;
        engine.Play();
        var brake = ScareSound(bus.position + new Vector3(0f, 0.6f, 0f), busDoorClip ?? (busDoorClip = BusDoor()), 0.85f, 4f, 60f);
        brake.pitch = 0.72f;   // 치익— 서는 소리
        // 왼쪽(매장 쪽) 창 칸마다 한순간 켜질 그림. 첫 칸(운전석)과 끝 칸(좁다)은 빈 실내만
        float[][] left = { new[] { -5.20f, -4.20f }, new[] { -4.12f, -2.68f }, new[] { -2.60f, -1.16f }, new[] { -1.08f, 0.36f }, new[] { 0.44f, 1.88f }, new[] { 1.96f, 3.40f }, new[] { 3.48f, 4.70f }, new[] { 4.78f, 5.15f } };
        var empty = busWindowTex != null ? ArtGlow(busWindowTex, new Color(1f, 0.95f, 0.82f, 1f)) : null;
        var people = new Material[3];
        for (int i = 0; i < 3; i++)
        {
            var tex = Resources.Load<Texture2D>("Vehicles/bus_pane_person_" + i);
            if (tex != null) { tex.wrapMode = TextureWrapMode.Clamp; people[i] = ArtGlow(tex, Color.white); }
        }
        var meTex = Resources.Load<Texture2D>("Vehicles/bus_pane_me");
        if (meTex != null) meTex.wrapMode = TextureWrapMode.Clamp;
        var meMat = meTex != null ? ArtGlow(meTex, Color.white) : null;
        float z = -(BusW / 2f + 0.012f), y = (BusBand0 + BusBand1) / 2f, h = BusBand1 - BusBand0;

        // 보는가 (45m 안, 가리지 않고 화면 안에서 1초)
        float end = Time.time + 40f, seen = 0f;
        bool looked = false;
        while (Time.time < end && bus != null)
        {
            var cam = Camera.main;
            if (cam == null) break;
            var mid = bus.position + new Vector3(0f, 1.9f, -BusW / 2f - 0.2f);
            bool look = Flat(cam.transform.position, mid) < 45f && ScareSeen(mid);
            seen = look ? seen + Time.deltaTime : 0f;
            if (seen > 1.0f) { looked = true; break; }
            yield return null;
        }
        if (bus == null) yield break;

        if (looked)
        {
            yield return new WaitForSeconds(0.35f);
            // 내 앞 창 (운전석·끝 칸 빼고 내게 가장 가까운 칸)
            var cam = Camera.main;
            float myX = cam != null ? cam.transform.position.x - bus.position.x : 0f;
            int mine = 1;
            for (int i = 1; i <= 6; i++)
                if (Mathf.Abs((left[i][0] + left[i][1]) / 2f - myX) < Mathf.Abs((left[mine][0] + left[mine][1]) / 2f - myX)) mine = i;
            var seat = new List<int>();
            for (int i = 1; i <= 6; i++) if (i != mine) seat.Add(i);
            for (int i = seat.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); int t = seat[i]; seat[i] = seat[j]; seat[j] = t; }
            var first = new HashSet<int>(seat.GetRange(0, Mathf.Min(3, seat.Count)));
            if (tubeTink == null) tubeTink = TubeTinkClip();
            var lampAt = bus.position + new Vector3(0f, 2.6f, 0f);
            // 첫 번째: 창가마다 사람, 내 앞 창에 나
            var a = BusPanes(bus, left, z, y, h, k => k == mine ? meMat : first.Contains(k) ? people[k % 3] : empty);
            ScareSound(lampAt, tubeTink, 0.7f, 4f, 40f).pitch = 0.9f;
            yield return new WaitForSeconds(0.17f);
            Destroy(a);
            yield return new WaitForSeconds(1.25f);
            // 두 번째: 단계 1 은 비었다, 단계 2 는 빈자리 없이 꽉 찼다 (모두 이쪽을 본다)
            var b = BusPanes(bus, left, z, y, h, k => level >= 2 && k >= 1 && k <= 6 ? (k == mine ? meMat : people[(k + 1) % 3]) : empty);
            ScareSound(lampAt, tubeTink, 0.7f, 4f, 40f).pitch = 0.96f;
            yield return new WaitForSeconds(level >= 2 ? 0.4f : 0.3f);
            Destroy(b);
            setPieceNote = level >= 2
                ? Lang.T("…불 꺼진 버스 안에 불이 한순간 켜졌다. 창가 자리마다 얼굴 없는 사람이, 내 앞 창에는 초록 조끼를 입은 내가 앉아 이쪽을 보고 있었다. …다시 켜졌을 땐 빈자리가 없었다. 전부 이쪽을 보고 있었다.")
                : Lang.T("…불 꺼진 버스 안에 불이 한순간 켜졌다. 창가 자리마다 얼굴 없는 사람이 앉아 이쪽을 보고 있었다. 내 앞 창에는 초록 조끼를 입은 내가. …다시 켜졌을 땐 아무도 없었다.");
            LastScareNote = "out_bus_seen L" + level + " pane=" + mine;
            yield return new WaitForSeconds(1.1f);
        }
        else LastScareNote = "out_bus unseen";

        // 불 꺼진 채 문 닫는 소리를 내고 떠난다
        if (bus == null) yield break;
        ScareSound(bus.position + new Vector3(-4.6f, 1.2f, BusW / 2f), busDoorClip, 0.6f, 3f, 50f);
        yield return new WaitForSeconds(1.0f);
        float v = 0f;
        while (bus != null && bus.position.x > -40f)
        {
            v = Mathf.Min(9f, v + 1.6f * Time.deltaTime);
            bus.position += Vector3.left * v * Time.deltaTime;
            if (engine != null) engine.pitch = 0.62f + v * 0.05f;
            foreach (Transform wheel in bus)
                if (wheel.name == "Bus_Wheel") wheel.Rotate(Vector3.forward, v / BusWheelR * Mathf.Rad2Deg * Time.deltaTime, Space.World);
            yield return null;
        }
        if (bus != null) Destroy(bus.gameObject);
        if (darkBus == bus) darkBus = null;
        foreach (var m in darkBusMats) if (m != null) Destroy(m);
        darkBusMats.Clear();
    }

    // 왼쪽 창 칸마다 그림 한 장 (빛을 받지 않고 스스로 보인다: 켜진 실내). 하나로 묶어 한 번에 지운다
    GameObject BusPanes(Transform bus, float[][] panes, float z, float y, float h, System.Func<int, Material> pick)
    {
        var holder = new GameObject("Scare_BusPanes").transform;
        holder.SetParent(bus, false);
        for (int k = 0; k < panes.Length; k++)
        {
            var m = pick(k);
            if (m == null) continue;
            float x0 = panes[k][0], x1 = panes[k][1];
            var q = Card(holder, bus.TransformPoint(new Vector3((x0 + x1) / 2f, y, z)), bus.rotation, new Vector2(x1 - x0, h), m);
            q.layer = ScareLayer;
            foreach (var c in q.GetComponentsInChildren<Collider>(true)) Destroy(c);
        }
        return holder.gameObject;
    }

    // ------------------------------------------------------------ 합성음

    // 플라스틱 카드가 바닥 타일을 긁으며 미끄러지는 소리 (줄눈을 넘을 때 덜컥)
    static AudioClip TagSlideClip()
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.55f)];
        var rng = new System.Random(19);
        float lp = 0f, hp = 0f, prev = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float x = (float)(rng.NextDouble() * 2 - 1);
            lp += (x - lp) * 0.35f;
            hp = 0.9f * (hp + lp - prev);
            prev = lp;
            float env = Mathf.Min(1f, t * 30f) * Mathf.Pow(Mathf.Max(0f, 1f - t / 0.55f), 1.3f);
            float chatter = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 38f * t + Mathf.Sin(t * 9f) * 2f);
            float tick = rng.NextDouble() < 0.0015 ? (float)(rng.NextDouble() * 2 - 1) * 0.7f : 0f;
            d[i] = (hp * 0.9f * chatter + tick) * env;
        }
        return MakeClip("tag_slide", d);
    }
}
