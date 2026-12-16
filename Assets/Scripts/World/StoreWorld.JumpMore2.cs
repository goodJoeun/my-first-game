using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using static SynthClips;

// 매장 덧 놀람 둘째 묶음 (JumpRules.InsideExtra, 12-16 "비슷한 아이디어도 다 넣어줘"). StoreWorld.JumpMore.cs 와 같은 칸이다.
//  glass_lag    냉장고 유리에 내가 비친다. 처음엔 똑같이 움직이다가 반 박자씩 늦게 따라온다. 그러다 혼자 고개를 돌려 내 등 뒤를 본다
//               (뒤에서 발 끄는 소리). 돌아봤다 다시 유리를 보면 유리 속 내가 나를 보고 씨익 웃고 있다. 불이 깜빡이면 그냥 유리다
//               (2: 돌아본 사이 유리 속 내가 유리 바로 앞까지 와 있다. 안에서 유리를 두드린다)
//  phone_front  주머니 속 휴대폰이 떤다. 모르는 번호가 보낸 사진: 지금 내 얼굴, 바로 앞에서 찍었다. 앞에는 아무도 없다
//               (2: 한 장 더. 얼굴에 닿을 만큼 가까이서. 코앞에서 숨소리)
//  silent_knob  매장 소리가 다 잦아든다. 창고 문 손잡이가 천천히 끝까지 내려갔다가 놓인다. 아무 소리도 없다
//               (2: 한 번 더 내려가 한참 그대로 있다가, 쾅 하고 놓인다)
public partial class StoreWorld
{
    // phone_front 가 찍은 사진. GameController 가 seq 가 바뀌면 가져가 휴대폰 화면으로 띄운다 (사진은 그쪽이 지운다)
    [System.NonSerialized] public Texture2D ExtraPhoto;
    [System.NonSerialized] public int ExtraPhotoSeq;

    bool JumpMore2(string kind, int level, Camera cam)
    {
        switch (kind)
        {
            case "glass_lag": return GlassLag(cam, level);
            case "phone_front": return PhoneFront(cam, level);
            case "silent_knob": return SilentKnob(cam, level);
        }
        return false;
    }

    // ------------------------------------------------------------ 유리 속 내가 늦게 따라온다

    const int FridgeDoors = 6;
    const float MirrorW = 0.98f, MirrorY0 = 0.22f, MirrorY1 = 1.94f;

    bool GlassLag(Camera cam, int level)
    {
        var eye = cam.transform.position;
        float ff = StoreLayout.FridgeFrontX;
        if (eye.x < ff - 4.2f || eye.x > ff - 0.9f) return false;
        int best = -1;
        float bd = 1.3f;
        for (int k = 0; k < FridgeDoors; k++)
        {
            float dz = Mathf.Abs(StoreLayout.FridgeDoorZ(k) - eye.z);
            if (dz < bd) { bd = dz; best = k; }
        }
        if (best < 0 || storeRoot == null) return false;
        var leaf = FindDeep(storeRoot, "Fridge_Door_" + best);
        if (leaf == null || Quaternion.Angle(leaf.localRotation, Quaternion.identity) > 1f) return false;   // 문이 열려 있다
        var pane = FindDeep(leaf, "Fridge_Front");
        var paneR = pane != null ? pane.GetComponent<Renderer>() : null;
        if (paneR == null) return false;
        float mid = StoreLayout.FridgeDoorZ(best);
        var glassAt = new Vector3(ff - 0.1f, eye.y - 0.1f, mid);
        if (!LineClear(eye, glassAt, 0.2f)) return false;
        Run(GlassLagRun(best, mid, paneR, level));
        LastScareNote = "glass_lag@" + level + " door=" + best;
        return true;
    }

    IEnumerator GlassLagRun(int door, float mid, Renderer paneR, int level)
    {
        var cam = Camera.main;
        float ff = StoreLayout.FridgeFrontX;
        var glassMid = new Vector3(ff, (MirrorY0 + MirrorY1) / 2f, mid);

        // 유리 위에 비친 모습 (거울 카메라가 유리 뒤 '내 눈의 거울 자리'에서 유리 모양 그대로 찍는다)
        var rt = new RenderTexture(320, 560, 24, RenderTextureFormat.ARGB32) { name = "GlassLag" };
        var camGo = new GameObject("Scare_GlassLagCam");
        jumpMore.Add(camGo);
        var mc = camGo.AddComponent<Camera>();
        mc.targetTexture = rt;
        mc.clearFlags = CameraClearFlags.SolidColor;
        mc.backgroundColor = Color.black;
        mc.cullingMask = (cam.cullingMask | (1 << OnlyCctvLayer)) & ~(1 << HiddenFromCctvLayer);   // 내 손과 거울 판은 빼고, 내 몸(점원)은 넣는다
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(quad.GetComponent<Collider>());
        quad.name = "Scare_GlassLag";
        quad.layer = HiddenFromCctvLayer;
        jumpMore.Add(quad);
        quad.transform.SetPositionAndRotation(new Vector3(ff - 0.012f, (MirrorY0 + MirrorY1) / 2f, mid), Quaternion.Euler(0f, 90f, 0f));
        quad.transform.localScale = new Vector3(MirrorW, MirrorY1 - MirrorY0, 1f);
        var mat = new Material(paneR.sharedMaterial);
        mat.SetTexture("_BaseMap", rt);
        mat.mainTexture = rt;
        mat.SetTextureScale("_BaseMap", new Vector2(-1f, 1f));   // 거울: 좌우가 바뀐다
        mat.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
        var qr = quad.GetComponent<Renderer>();
        qr.sharedMaterial = mat;
        qr.shadowCastingMode = ShadowCastingMode.Off;
        System.Action<float> glassAlpha = a => { var c = new Color(1.35f, 1.35f, 1.35f, a); mat.SetColor("_BaseColor", c); mat.color = c; };
        glassAlpha(0f);

        // 내 몸 (점원 모델). 내 눈에는 안 보이고 거울 카메라에만 (OnlyCctvLayer)
        var eye0 = cam.transform.position;
        var me = MeFigure(new Vector3(eye0.x, 0f, eye0.z), eye0 + FlatDir(cam.transform.forward) * 3f);
        scareProps.Remove(me.gameObject);
        jumpMore.Add(me.gameObject);
        foreach (var r in me.GetComponentsInChildren<Renderer>(true)) { r.gameObject.layer = OnlyCctvLayer; r.shadowCastingMode = ShadowCastingMode.Off; }
        me.gameObject.SetActive(true);
        var walk = me.GetComponentInChildren<ProceduralWalk>(true);
        var head = FindBone(me, "Head");
        var anchor = head != null ? FindBone(head, "FaceAnchor") : null;

        // 지난 내 모습을 쌓아 둔다 (반 박자 늦게 따라오게)
        var hist = new System.Collections.Generic.List<(float t, Vector3 feet, float yaw, Vector3 look)>();
        float lag = 0f;
        bool follow = true;                 // false: 유리 속 내가 제 마음대로 움직인다
        Vector3 ownLook = Vector3.zero;     // 그때 보는 곳
        Vector3 ownFeet = Vector3.zero;
        bool alive = true;
        float lookingGlass = 0f;
        System.Func<bool> seesGlass = () => cam != null && Vector3.Angle(cam.transform.forward, glassMid + Vector3.up * 0.3f - cam.transform.position) < 26f;

        // 매 프레임: 거울 카메라를 내 눈의 거울 자리에, 유리 모양 그대로의 투영. 몸은 기록대로
        IEnumerator Drive()
        {
            while (alive && cam != null && me != null)
            {
                var eye = cam.transform.position;
                hist.Add((Time.time, new Vector3(eye.x, 0f, eye.z), cam.transform.eulerAngles.y, eye + cam.transform.forward * 3f));
                while (hist.Count > 2 && hist[1].t < Time.time - 2f) hist.RemoveAt(0);
                var p = new Vector3(2f * ff - eye.x, eye.y, eye.z);
                camGo.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.left));
                float d = p.x - ff, n = d + 0.045f, s = n / d;
                mc.nearClipPlane = n;
                mc.farClipPlane = 30f;
                mc.projectionMatrix = Matrix4x4.Frustum((mid - MirrorW / 2f - p.z) * s, (mid + MirrorW / 2f - p.z) * s, (MirrorY0 - p.y) * s, (MirrorY1 - p.y) * s, n, 30f);
                if (follow)
                {
                    var h = hist[hist.Count - 1];
                    for (int i = hist.Count - 1; i >= 0; i--) if (hist[i].t <= Time.time - lag) { h = hist[i]; break; }
                    me.SetPositionAndRotation(h.feet, Quaternion.Euler(0f, h.yaw, 0f));
                    if (walk != null) walk.lookAt = h.look;
                }
                else
                {
                    me.position = Vector3.MoveTowards(me.position, ownFeet, Time.deltaTime * 1.1f);
                    if (walk != null) walk.lookAt = ownLook;
                }
                if (walk != null) { walk.speed = 0f; walk.Step(Time.deltaTime, Time.time); }
                lookingGlass = seesGlass() ? lookingGlass + Time.deltaTime : 0f;
                yield return null;
            }
        }
        Run(Drive());

        // 유리를 보게 한다. 비친 내가 서서히 또렷해진다 (똑같이 움직인다)
        Gaze(() => glassMid + Vector3.up * 0.35f, 1f, () => alive && lag < 0.01f, 3f);
        for (float t = 0f; t < 1.4f; t += Time.deltaTime) { glassAlpha(Mathf.Lerp(0f, 0.7f, t / 1.4f)); yield return null; }
        LastScareNote = "glass_lag_sync@" + level;
        yield return new WaitForSeconds(1.6f);
        // 반 박자씩 늦는다. 내가 고개를 움직이면 비친 내가 늦게 따라온다
        LastScareNote = "glass_lag_late@" + level;
        for (float t = 0f; t < 4.5f; t += Time.deltaTime) { lag = Mathf.Lerp(0f, 0.55f, t / 1.2f); yield return null; }

        // 혼자 고개를 돌려 내 등 뒤를 본다. 등 뒤에서 발 끄는 소리
        var eyeNow = cam.transform.position;
        var behind = new Vector3(eyeNow.x, 1.4f, eyeNow.z) - FlatDir(cam.transform.forward) * 3.2f;
        ownFeet = me.position;
        ownLook = behind;
        follow = false;
        LastScareNote = "glass_lag_turn@" + level;
        yield return new WaitForSeconds(1.3f);
        PlayFoot("shuffle", behind - Vector3.up * 1.4f, 0.5f);
        // 내가 돌아보는 동안 (또는 그냥 보고 있어도 몇 초 뒤) 유리 속 나는 나를 향해 돌아서 웃는다
        for (float w = 0f; w < 5f && seesGlass(); w += Time.deltaTime) yield return null;
        var mirrorEye = new Vector3(2f * ff - eyeNow.x, eyeNow.y, eyeNow.z);   // 거울 속 내 눈 = 유리 속 내가 나를 보는 곳
        ownLook = mirrorEye;
        me.rotation = Quaternion.LookRotation(FlatDir(mirrorEye - me.position));
        if (level >= 2) ownFeet = new Vector3(ff - 0.42f, 0f, Mathf.Clamp(me.position.z, mid - 0.25f, mid + 0.25f));   // 유리 바로 앞까지 온다
        Transform grin = null;
        RevealRig rig = null;
        if (head != null && anchor != null)
        {
            rig = new RevealRig { fig = me, head = head, anchor = anchor, scale = anchor.lossyScale.x, skins = me.GetComponentsInChildren<SkinnedMeshRenderer>(true) };
            rig.fwd = head.InverseTransformDirection(me.forward);
            rig.right = head.InverseTransformDirection(me.right);
            var keep = alarmGrin;
            grin = MakeGrin(rig);
            alarmGrin = keep;
            foreach (var r in grin.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = OnlyCctvLayer;
            SetGrin(grin, rig.scale * 1.15f, 1f);
        }
        LastScareNote = "glass_lag_grin@" + level;
        // 다시 유리를 보면: 웃고 있다
        for (float w = 0f; w < 8f && lookingGlass < 0.25f; w += Time.deltaTime) yield return null;
        bool saw = lookingGlass >= 0.25f;
        if (saw)
        {
            LastScareNote = "glass_lag_seen@" + level;
            ScareSound(glassMid, GiggleClip(), 0.4f, 1f, 10f).pitch = 0.8f;
            if (level >= 2)
            {
                yield return new WaitForSeconds(0.7f);
                for (int i = 0; i < 3; i++) { ScareSound(glassMid + Vector3.up * 0.4f, GlassKnockClip(), 0.9f, 1.5f, 14f).pitch = 0.9f + 0.06f * i; if (i == 0) JumpHit(0.8f); yield return new WaitForSeconds(0.32f); }
            }
            yield return new WaitForSeconds(1.4f);
        }
        // 불이 깜빡이면 그냥 유리다
        if (darkScare == 0 && !blackout)
        {
            darkScare = 1;
            ScareSound(glassMid + Vector3.up, TubeTinkClip(), 0.5f, 1f, 12f);
            SetLights(0.03f);
            yield return new WaitForSeconds(GameSettings.ReduceFlash ? 0.45f : 0.22f);
            alive = false;
            SetLights(1f);
            darkScare = 0;
        }
        alive = false;
        if (me != null) Destroy(me.gameObject);
        if (quad != null) Destroy(quad);
        if (camGo != null) Destroy(camGo);
        rt.Release();
        Destroy(rt);
        Destroy(mat);
        LetGo();
        jumpNote = level >= 2
            ? Lang.T("냉장고 유리 속 내가 늦게 따라오더니, 유리 바로 앞까지 와서 웃으며 두드렸다.")
            : Lang.T("냉장고 유리 속 내가 반 박자 늦게 움직였다. 내 등 뒤를 보더니, 나를 보고 웃었다.");
    }

    // ------------------------------------------------------------ 앞에서 찍은 내 얼굴

    bool PhoneFront(Camera cam, int level)
    {
        if (storeRoot == null) return false;
        var eye = cam.transform.position;
        var fwd = FlatDir(cam.transform.forward);
        var feet = new Vector3(eye.x, 0f, eye.z);
        if (!LineClear(eye, eye + fwd * 1.15f, 0.25f) || !SpotFree(feet + fwd * 0.95f)) return false;
        Run(PhoneFrontRun(level));
        LastScareNote = "phone_front@" + level;
        return true;
    }

    IEnumerator PhoneFrontRun(int level)
    {
        var cam = Camera.main;
        PhoneBuzz();
        yield return new WaitForSeconds(0.25f);
        PhoneBuzz();
        yield return new WaitForSeconds(0.7f);
        if (cam == null) yield break;
        var shot = PhotoFront(cam, 0.95f);
        if (shot != null) { ExtraPhoto = shot; ExtraPhotoSeq++; }
        LastScareNote = "phone_front_photo@" + level;
        float wait = 5.5f;
        if (level >= 2)
        {
            yield return new WaitForSeconds(4.2f);
            PhoneBuzz();
            yield return new WaitForSeconds(0.6f);
            if (cam == null) yield break;
            var close = PhotoFront(cam, 0.3f);
            if (close != null) { ExtraPhoto = close; ExtraPhotoSeq++; }
            LastScareNote = "phone_front_close@" + level;
            yield return new WaitForSeconds(1.1f);
            var eye = cam.transform.position;
            var b = ScareSound(eye + FlatDir(cam.transform.forward) * 0.35f, BreathClip(), 0.85f, 0.3f, 4f);
            b.spatialBlend = 1f;
            b.pitch = 0.85f;
            Hush(4f);
            wait = 3f;
        }
        yield return new WaitForSeconds(wait);
        jumpNote = level >= 2
            ? Lang.T("모르는 번호가 보낸 내 얼굴 사진. 두 번째는 코에 닿을 만큼 가까웠다.")
            : Lang.T("모르는 번호가 보낸 사진. 지금 내 얼굴이었다. 바로 앞에서 찍었다.");
    }

    // 지금 내 눈앞 dist m 에서 나를 찍은 세로 사진 (카메라를 돌리므로 그 프레임에 바로)
    Texture2D PhotoFront(Camera main, float dist)
    {
        var eye = main.transform.position;
        var fwd = FlatDir(main.transform.forward);
        var feet = new Vector3(eye.x, 0f, eye.z);
        var shot = eye + fwd * dist + Vector3.up * 0.03f;
        var me = MeFigure(feet, shot);   // 렌즈를 본다
        scareProps.Remove(me.gameObject);
        me.gameObject.SetActive(true);
        var head = FindBone(me, "Head");
        var aim = head != null ? head.position + Vector3.up * 0.02f - fwd * 0.02f : eye;
        if (dist > 0.6f) aim -= Vector3.up * 0.16f;   // 멀면 어깨까지

        var camGo = new GameObject("Photo_Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.enabled = false;
        cam.fieldOfView = dist > 0.6f ? 58f : 72f;
        cam.nearClipPlane = 0.03f;
        cam.farClipPlane = 30f;
        cam.cullingMask = main.cullingMask & ~(1 << HiddenFromCctvLayer) | (1 << ScareLayer);   // 내 손은 빼고
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.transform.SetPositionAndRotation(shot, Quaternion.LookRotation(aim - shot));
        var rt = RenderTexture.GetTemporary(SnapW, SnapH, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        for (int i = 0; i < 2; i++) cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(SnapW, SnapH, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, SnapW, SnapH), 0, 0);
        RenderTexture.active = prev;
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        DestroyImmediate(camGo);
        DestroyImmediate(me.gameObject);

        // 플래시 없이 어둡게 찍은 휴대폰 사진: 노이즈, 가장자리 어둡게
        var px = tex.GetPixels();
        var rng = new System.Random(Time.frameCount);
        for (int y = 0; y < SnapH; y++)
            for (int x = 0; x < SnapW; x++)
            {
                int i = y * SnapW + x;
                float u = x / (float)SnapW - 0.5f, v = y / (float)SnapH - 0.5f;
                float vig = Mathf.Clamp01(1.12f - (u * u + v * v) * 1.8f);
                float n = ((float)rng.NextDouble() - 0.5f) * 0.11f;
                var c = px[i];
                px[i] = new Color((c.r * 0.98f + n) * vig, (c.g * 1.0f + n) * vig, (c.b * 0.92f + n) * vig);
            }
        tex.SetPixels(px);
        tex.Apply(false);
        tex.wrapMode = TextureWrapMode.Clamp;
        return tex;
    }

    // ------------------------------------------------------------ 소리 없이 돌아가는 손잡이

    bool SilentKnob(Camera cam, int level)
    {
        if (storageDoor == null || storageOpen || storageMoving) return false;
        var handle = FindDeep(storageDoor, "Storage_Handle");
        var hr = handle != null ? handle.GetComponent<Renderer>() : null;
        if (hr == null || !hr.enabled) return false;
        var eye = cam.transform.position;
        var at = hr.bounds.center;
        float d = Flat(eye, at);
        if (d < 2f || d > 7.5f || eye.x < StoreLayout.StorageWallX + 0.5f) return false;
        if (!LineClear(eye, at + Vector3.right * 0.08f, 0.1f)) return false;
        Run(SilentKnobRun(hr, level));
        LastScareNote = "silent_knob@" + level + " d=" + d.ToString("F1");
        return true;
    }

    IEnumerator SilentKnobRun(Renderer hr, int level)
    {
        // 손잡이 대역: 출입문 쪽 끝(z 가 큰 쪽)을 축으로 바깥 끝이 아래로 내려간다
        var b = hr.bounds;
        var pivot = new GameObject("Scare_Knob").transform;
        jumpMore.Add(pivot.gameObject);
        pivot.position = new Vector3(b.max.x - 0.01f, b.center.y, b.max.z - 0.012f);
        var lever = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        Destroy(lever.GetComponent<Collider>());
        lever.SetParent(pivot, false);
        lever.position = b.center;
        lever.localScale = Vector3.Scale(b.size, new Vector3(1f, 1.3f, 1.45f));   // 몇 걸음 떨어져서도 움직임이 보이게 조금 크게, 조금 밝게
        var lr = lever.GetComponent<Renderer>();
        lr.sharedMaterial = hr.sharedMaterial;
        var blk = new MaterialPropertyBlock();
        blk.SetColor("_BaseColor", new Color(0.32f, 0.32f, 0.34f));
        blk.SetColor("_Color", new Color(0.32f, 0.32f, 0.34f));
        lr.SetPropertyBlock(blk);
        hr.enabled = false;
        var at = b.center;
        System.Action<float> turn = a => { if (pivot != null) pivot.rotation = Quaternion.AngleAxis(-a, Vector3.right); };

        // 모든 소리가 잦아든다
        Hush(7f);
        yield return new WaitForSeconds(1.2f);
        bool going = true;
        // 손잡이 위쪽·문 가운데 쪽을 본다: 조준점과 '창고 문' 이름표가 손잡이를 가리지 않게
        Gaze(() => at + new Vector3(0f, 0.2f, 0.15f), 1.1f, () => going, 14f);
        yield return new WaitForSeconds(0.9f);
        LastScareNote = "silent_knob_turn@" + level;
        for (float t = 0f; t < 2.2f; t += Time.deltaTime) { Hush(7f); turn(58f * Mathf.SmoothStep(0f, 1f, t / 2.2f)); yield return null; }
        for (float t = 0f; t < 1f; t += Time.deltaTime) { Hush(7f); turn(58f + Mathf.Sin(t * 41f) * 0.6f); yield return null; }   // 끝까지 내린 채 잠깐 (누가 쥐고 있다)
        for (float t = 0f; t < 0.6f; t += Time.deltaTime) { Hush(7f); turn(58f * (1f - Mathf.SmoothStep(0f, 1f, t / 0.6f))); yield return null; }
        turn(0f);
        if (level >= 2)
        {
            yield return new WaitForSeconds(1.3f);
            LastScareNote = "silent_knob_again@" + level;
            for (float t = 0f; t < 0.7f; t += Time.deltaTime) { Hush(7f); turn(62f * Mathf.SmoothStep(0f, 1f, t / 0.7f)); yield return null; }
            for (float t = 0f; t < 2.6f; t += Time.deltaTime) { Hush(7f); turn(62f); yield return null; }
            turn(0f);
            ScareSound(at, BreakerClunk(), 1f, 2f, 30f).pitch = 1.25f;   // 쾅
            ScareSound(at, DoorKnock1(), 0.8f, 2f, 20f);
            JumpHit(0.7f);
            LastScareNote = "silent_knob_slam@" + level;
            yield return new WaitForSeconds(1.2f);
        }
        else yield return new WaitForSeconds(1.8f);
        going = false;
        if (hr != null) hr.enabled = true;
        if (pivot != null) Destroy(pivot.gameObject);
        LetGo();
        jumpNote = level >= 2
            ? Lang.T("창고 문 손잡이가 소리 없이 두 번 내려가더니, 쾅 하고 놓였다.")
            : Lang.T("창고 문 손잡이가 끝까지 천천히 내려갔다가 놓였다. 아무 소리도 없었다.");
    }
}
