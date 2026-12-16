using System.Collections;
using UnityEngine;
using static SynthClips;

// 계산대 연출 둘째 묶음 (RunRules.CounterPieces, 12-16 "비슷한 아이디어도 다 넣어줘"). 손님을 보낸 뒤 대화창을 내린 틈.
//  under_hand    발끝을 누가 톡톡 친다. 내려다보면 계산대 밑 틈으로 하얀 손이 쑥 들어간다 (2: 한 번 더, 이번엔 발목을 잡아당긴다)
//  twin_queue    모르는 손님이 와서 지갑을 찾는다. 그 손님 뒤 줄에 그 손님과 똑같은 사람이 서서 나를 본다. 눈을 떼었다 보면 없다
//                (2: 사라졌던 그것이 손님 어깨 바로 뒤에 붙어 있다. 불이 깜빡이면 없다)
//  repeat_visit  손님이 "화장실 좀 써도 돼요?" 묻고 나간다. 곧 같은 손님이 들어와 똑같이 묻는다. 고개가 조금 더 꺾여 있다
//                (2: 세 번째. 고개가 크게 꺾인 채 나가지 않고 나를 본다. 불이 깜빡이면 없다)
public partial class StoreWorld
{
    float underPitchMax = float.NaN;   // under_hand 가 잠깐 늘린 계산대 시점의 아래 한계 (끝나면 되돌린다)

    // EndCounterPiece 에서
    void CounterMoreEnd()
    {
        var cam = Camera.main;
        var eyes = cam != null ? cam.GetComponent<CounterCamera>() : null;
        if (eyes != null && !float.IsNaN(underPitchMax)) eyes.pitchMax = underPitchMax;
        underPitchMax = float.NaN;
    }

    // ------------------------------------------------------------ 계산대 밑 손

    // 하얀 손 (손바닥·손가락 넷·엄지, 팔뚝은 계산대 밑 어둠 속으로). 손끝이 +z 쪽
    Transform PaleHand()
    {
        var root = new GameObject("Scare_Hand").transform;
        root.SetParent(storeRoot, true);
        scareProps.Add(root.gameObject);
        var skin = new Color(0.6f, 0.57f, 0.55f);   // 핏기 없는 잿빛 (흰 바닥 위에서도 보이게)
        var mat = skinMaterial != null ? skinMaterial : customerMaterial;
        var arm = Part(PrimitiveType.Capsule, root, new Vector3(0f, 0.016f, -0.33f), new Vector3(0.075f, 0.3f, 0.065f), mat, skin);
        arm.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Part(PrimitiveType.Sphere, root, new Vector3(0f, 0.012f, 0.0f), new Vector3(0.085f, 0.028f, 0.1f), mat, skin);
        for (int i = 0; i < 4; i++)
        {
            float x = -0.03f + 0.02f * i, len = i == 0 || i == 3 ? 0.07f : 0.085f;
            var f = Part(PrimitiveType.Capsule, root, new Vector3(x, 0.008f, 0.05f + len / 2f), new Vector3(0.017f, len / 2f, 0.016f), mat, skin);
            f.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            f.name = "Finger";
        }
        var th = Part(PrimitiveType.Capsule, root, new Vector3(0.05f, 0.008f, 0.02f), new Vector3(0.019f, 0.035f, 0.018f), mat, skin);
        th.transform.localRotation = Quaternion.Euler(90f, 50f, 0f);
        foreach (var r in root.GetComponentsInChildren<Renderer>()) r.gameObject.layer = ScareLayer;   // 그림자는 남긴다: 바닥에 붙어 보이게
        root.localScale = Vector3.one * 1.25f;
        return root;
    }

    IEnumerator UnderHand(int level)
    {
        for (float w = 0f; w < 10f && LeaverInside(0.5f); w += Time.deltaTime) yield return null;
        if (LeaverInside(0.5f) || customer != null && customer.activeInHierarchy && Flat(customer.transform.position, StoreLayout.CounterSpot) < 1.5f) { CounterPieceAbort(); yield break; }
        var cam = Camera.main;
        var eyes = cam != null ? cam.GetComponent<CounterCamera>() : null;
        if (eyes == null) { CounterPieceAbort(); yield break; }
        var eye = cam.transform.position;
        const float baseZ = -0.17f;   // 계산대 몸통 안쪽 면 (Counter_Body z -0.2) 바로 안
        var toe = new Vector3(eye.x + 0.06f, 0.035f, eye.z + 0.2f);
        var hidden = new Vector3(toe.x, 0.035f, baseZ + 0.45f);   // 손끝까지 계산대 밑 속에
        var hand = PaleHand();
        hand.SetPositionAndRotation(hidden, Quaternion.LookRotation(Vector3.back));
        yield return new WaitForSeconds(1.4f);
        LastScareNote = "counter_under_hand@" + level;

        // 바닥을 기어 내 발끝까지 (보이지 않는다: 계산대 시점은 발밑까지 숙여지지 않는다)
        var outAt = toe + new Vector3(0f, 0f, 0.08f);
        for (float t = 0f; t < 2.2f && hand != null; t += Time.deltaTime) { hand.position = Vector3.Lerp(hidden, outAt, Mathf.SmoothStep(0f, 1f, t / 2.2f)); yield return null; }
        // 톡, 톡
        for (int i = 0; i < 2; i++)
        {
            for (float t = 0f; t < 0.16f && hand != null; t += Time.deltaTime) { hand.rotation = Quaternion.LookRotation(Vector3.back) * Quaternion.Euler(-14f * Mathf.Sin(t / 0.16f * Mathf.PI), 0f, 0f); yield return null; }
            var s = ScareSound(toe, ParcelKnockClip(), 0.42f, 0.3f, 4f);
            s.pitch = 1.7f;
            eyes.shake = Mathf.Max(eyes.shake, 0.5f);
            yield return new WaitForSeconds(0.45f);
        }
        Hush(5f);
        yield return new WaitForSeconds(0.5f);

        // 내려다본다: 하얀 손이 계산대 밑으로 쑥 들어간다
        underPitchMax = eyes.pitchMax;
        eyes.pitchMax = 78f;
        eyes.LookAt(0f, 72f);
        yield return new WaitForSeconds(0.38f);
        LastScareNote = "counter_under_hand_seen@" + level;
        for (float t = 0f; t < 0.17f && hand != null; t += Time.deltaTime) { hand.position = Vector3.Lerp(outAt, hidden, t / 0.17f); yield return null; }
        if (hand != null) hand.position = hidden;
        yield return new WaitForSeconds(1.5f);
        eyes.LookAt(0f, CounterCamera.CounterPitch);
        yield return new WaitForSeconds(level >= 2 ? 2.4f : 1.2f);

        if (level >= 2 && hand != null)
        {
            // 발목을 잡아당긴다
            hand.position = outAt + new Vector3(0f, 0.05f, -0.05f);
            foreach (var f in hand.GetComponentsInChildren<Transform>()) if (f.name == "Finger") f.localRotation = Quaternion.Euler(150f, 0f, 0f);   // 움켜쥔다
            JumpHit(0.85f);
            eyes.shake = 2.4f;
            eyes.LookAt(0f, 74f);
            LastScareNote = "counter_under_hand_grab@" + level;
            for (int i = 0; i < 2; i++)
            {
                for (float t = 0f; t < 0.22f && hand != null; t += Time.deltaTime) { hand.position = outAt + new Vector3(0f, 0.05f, -0.05f - 0.07f * Mathf.Sin(t / 0.22f * Mathf.PI)); yield return null; }
                eyes.shake = Mathf.Max(eyes.shake, 1.2f);
                ScareSound(toe, ParcelKnockClip(), 0.5f, 0.3f, 4f).pitch = 1.2f;
            }
            yield return new WaitForSeconds(0.6f);
            var from = hand != null ? hand.position : hidden;
            for (float t = 0f; t < 1.5f && hand != null; t += Time.deltaTime) { hand.position = Vector3.Lerp(from, hidden, Mathf.SmoothStep(0f, 1f, t / 1.5f)); yield return null; }   // 이번엔 천천히
            yield return new WaitForSeconds(0.8f);
            eyes.LookAt(0f, CounterCamera.CounterPitch);
            yield return new WaitForSeconds(0.6f);
        }
        if (hand != null) Destroy(hand.gameObject);
        CounterMoreEnd();
        CounterPieceFinish(level >= 2
            ? Lang.T("…계산대 밑에서 하얀 손이 발끝을 두드리더니, 발목을 잡아당겼다.")
            : Lang.T("…누가 발끝을 톡톡 쳤다. 내려다보자 하얀 손이 계산대 밑으로 들어갔다."));
    }

    // ------------------------------------------------------------ 줄에 선 같은 사람

    IEnumerator TwinQueue(int level)
    {
        for (float w = 0f; w < 9f && LeaverInside(0.8f); w += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(1f);
        var cam = Camera.main;
        var c = SpawnVisitor(new Vector3(-7.9f, 0f, 12f), true);
        if (c == null || cam == null) { CounterPieceAbort(); yield break; }
        var body = c.GetComponentInChildren<ProceduralWalk>();
        yield return VisitorEnters(c);
        if (c == null) { CounterPieceAbort(); yield break; }
        float pace = Pace(c.transform);
        yield return Walk(c.transform, new Vector3(-0.72f, 0f, 4.4f), pace, false, counterSpot.position);
        if (c == null) { CounterPieceAbort(); yield break; }
        yield return Walk(c.transform, counterSpot.position, pace, false);
        if (c == null) { CounterPieceAbort(); yield break; }
        yield return FaceSlow(c.transform, counterSpot.position + counterSpot.forward);
        if (c == null) { CounterPieceAbort(); yield break; }
        if (body != null) { body.lookAt = c.transform.position + c.transform.forward * 0.4f + Vector3.up * 0.9f; body.lookTarget = null; }   // 주머니를 뒤진다
        LastScareNote = "counter_twin_queue@" + level;
        CounterPieceSay = Lang.T("잠깐만요, 지갑이…");

        // 그 뒤 줄에 똑같은 사람. 차임도 발소리도 없이 이미 서 있다
        var queue = counterSpot.position + new Vector3(0.38f, 0f, 1.35f);
        var twin = SpawnVisitor(queue, false);
        if (twin == null) { DropVisitor(c); CounterPieceAbort(); yield break; }
        twin.name = "Unease_Twin";
        Face(twin.transform, new Vector3(cam.transform.position.x, 0f, cam.transform.position.z));
        var tw = twin.GetComponentInChildren<ProceduralWalk>();
        if (tw != null) { tw.lookAt = null; tw.lookTarget = cam.transform; tw.breath = 0f; }
        walkerSteps.Remove(twin.transform);
        var twinHead = Bone(twin, "Head");
        System.Func<Vector3> twinAt = () => twinHead != null ? twinHead.position : (twin != null ? twin.transform.position + Vector3.up * 1.55f : queue);
        System.Func<bool> onTwin = () => cam != null && twin != null && Vector3.Angle(cam.transform.forward, twinAt() - cam.transform.position) < 20f;

        // 눈을 떼었다가 다시 보면 없다 (오래 보고만 있으면 불이 깜빡이고 없다)
        float seen = 0f, off = 0f;
        for (float w = 0f; w < 12f; w += Time.deltaTime)
        {
            if (onTwin()) { seen += Time.deltaTime; off = 0f; }
            else if (seen > 0.6f) { off += Time.deltaTime; if (off > 0.35f) break; }
            yield return null;
        }
        LastScareNote = "counter_twin_gone@" + level;
        if (level >= 2 && twin != null && c != null)
        {
            // 손님 어깨 바로 뒤에 붙어 있다. 고개를 꺾어 넘겨다본다
            twin.transform.position = c.transform.position + new Vector3(-0.24f, 0f, 0.42f);
            Face(twin.transform, new Vector3(cam.transform.position.x, 0f, cam.transform.position.z));
            if (tw != null) tw.headRoll = 24f;
            for (float w = 0f; w < 7f && !onTwin(); w += Time.deltaTime) yield return null;
            LastScareNote = "counter_twin_shoulder@" + level;
            ScareSound(twinAt(), BreathClip(), 0.5f, 0.5f, 5f).pitch = 0.9f;
            yield return new WaitForSeconds(1.4f);
            if (darkScare == 0 && !blackout)
            {
                darkScare = 1;
                SetLights(0.03f);
                ScareSound(twinAt(), TubeTinkClip(), 0.45f, 1f, 10f);
                yield return new WaitForSeconds(GameSettings.ReduceFlash ? 0.45f : 0.22f);
                DropVisitor(twin);
                SetLights(1f);
                darkScare = 0;
            }
        }
        DropVisitor(twin);
        yield return new WaitForSeconds(1.2f);
        if (c == null) { CounterPieceFinish(null); yield break; }
        CounterPieceSay = Lang.T("…아니에요. 다음에 올게요.");
        if (body != null) { body.lookAt = null; body.lookTarget = cam.transform; }
        yield return new WaitForSeconds(2.4f);
        CounterPieceSay = null;
        if (body != null) body.lookTarget = null;
        yield return FaceSlow(c.transform, doorOutside.position);
        if (c != null) StartCoroutine(WalkOut(c, pace));
        for (float w = 0f; w < 12f && c != null && c.transform.position.z < StoreLayout.FrontZ + 1.2f; w += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(1.2f);
        CounterPieceFinish(level >= 2
            ? Lang.T("…손님 뒤에 똑같은 사람이 서 있었다. 눈을 떼자 손님 어깨 바로 뒤에 붙어 있었다.")
            : Lang.T("…지갑을 찾던 손님 뒤 줄에, 그 손님과 똑같은 사람이 서 있었다."));
    }

    // ------------------------------------------------------------ 또 온 손님

    IEnumerator RepeatVisit(int level)
    {
        for (float w = 0f; w < 9f && LeaverInside(0.8f); w += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(1f);
        var cam = Camera.main;
        if (cam == null) { CounterPieceAbort(); yield break; }
        int loops = level >= 2 ? 3 : 2;
        float[] rolls = { 0f, 17f, 40f };
        string ask = Lang.T("화장실 좀 써도 돼요?"), none = Lang.T("…아, 없구나.");
        for (int i = 0; i < loops; i++)
        {
            GameObject c = SpawnVisitor(new Vector3(-7.9f, 0f, 12f), true);
            if (c == null) { CounterPieceAbort(); yield break; }
            var body = c.GetComponentInChildren<ProceduralWalk>();
            // 문 바로 왼쪽 어둠에서 (매번 같은 자리, 방금 나간 그 자리)
            c.transform.position = doorOutside.position + new Vector3(-1.9f, 0f, 0.5f);
            float pace = Pace(c.transform) * 1.15f;
            yield return Walk(c.transform, doorOutside.position, pace, false, doorOutside.position + Vector3.back * 2f);
            if (c != null) PlayOnce(chime);
            if (c == null) { CounterPieceAbort(); yield break; }
            if (body != null) body.headRoll = rolls[i];
            yield return Walk(c.transform, new Vector3(-0.72f, 0f, 4.4f), pace, false, counterSpot.position);
            if (c == null) { CounterPieceAbort(); yield break; }
            yield return Walk(c.transform, counterSpot.position, pace, false);
            if (c == null) { CounterPieceAbort(); yield break; }
            yield return FaceSlow(c.transform, counterSpot.position + counterSpot.forward);
            if (c == null) { CounterPieceAbort(); yield break; }
            if (body != null) { body.lookAt = null; body.lookTarget = cam.transform; body.headRoll = rolls[i]; }
            LastScareNote = "counter_repeat_visit" + i + "@" + level;
            CounterPieceSay = ask;   // 매번 똑같은 말투, 똑같은 말
            yield return new WaitForSeconds(2.5f);
            CounterPieceSay = null;
            yield return new WaitForSeconds(1.1f);
            CounterPieceSay = none;
            yield return new WaitForSeconds(1.9f);
            CounterPieceSay = null;
            if (i == loops - 1 && level >= 2)
            {
                // 이번엔 나가지 않는다. 꺾인 고개로 나를 본다
                LastScareNote = "counter_repeat_visit_stay@" + level;
                yield return new WaitForSeconds(3f);
                if (darkScare == 0 && !blackout)
                {
                    darkScare = 1;
                    SetLights(0.03f);
                    ScareSound(c.transform.position + Vector3.up * 1.5f, TubeTinkClip(), 0.45f, 1f, 10f);
                    yield return new WaitForSeconds(GameSettings.ReduceFlash ? 0.45f : 0.22f);
                    DropVisitor(c);
                    SetLights(1f);
                    darkScare = 0;
                }
                DropVisitor(c);
                yield return new WaitForSeconds(1.2f);
                break;
            }
            if (body != null) body.lookTarget = null;
            yield return FaceSlow(c.transform, doorOutside.position);
            if (c == null) break;
            yield return Walk(c.transform, doorOutside.position, pace, false);
            if (c != null) PlayOnce(chime);
            if (c != null) yield return Walk(c.transform, doorOutside.position + new Vector3(-1.9f, 0f, 0.5f), pace, false);
            DropVisitor(c);
            yield return new WaitForSeconds(i == loops - 1 ? 1.2f : 1.8f);
        }
        CounterPieceFinish(level >= 2
            ? Lang.T("…같은 손님이 세 번 와서 똑같이 물었다. 마지막엔 고개가 꺾인 채 나가지 않았다.")
            : Lang.T("…같은 손님이 또 와서 똑같이 물었다. 고개가 조금 더 꺾여 있었다."));
    }
}
