using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using static SynthClips;

// 붙잡히는 장면 (PLAN_STEAM 1-2, 12-07). 전에는 화면이 검게 번쩍이기만 해서 무엇에 잡혔는지 보이지 않았다.
// 등 뒤의 형체(StoreWorld.Stalker.cs)·달려든 사람(StoreWorld.OutsideFear.cs)이 붙잡으면 CatchSceneSec 동안
// 그것이 얼굴을 화면 가까이 들이댄다. 그동안 고개·걸음은 내 것이 아니다(GameController 가 입력을 끈다).
//  매장: 어깨 너머에서. 형체가 있는 쪽으로 고개가 반쯤 돌아가고, 그 앞에 새카만 얼굴이 있다. 귓가에 숨소리.
//        매장 불이 지지직 거의 꺼진 채 깜빡인다: 밝은 형광등 밑에서는 새카만 얼굴이 마네킹처럼 보였다. 깜빡일 때마다 더 가까이, 눈만 하얗다.
//  바깥: 정면에서. 달려든 얼굴이 손전등 불빛 속으로 고개를 꺾은 채 더 들어온다.
// 끝나는 순간 GameController 가 화면을 검게 끊고 순찰을 끝낸다(계산대에서 정신을 차린다, GameController.Threat.cs).
// 모델은 이상현상에서 떼어 와 이 장면이 갖는다(판정 영역·충돌체는 없앤다). 순찰이 끝날 때 치운다 (EndPatrol → EndCatchScene).
// PLAN_NEXT 7-2 '번쩍임 줄이기' 설정이 생기면 이 장면도 따라야 한다 (떨림·검은 끊김).
public partial class StoreWorld
{
    public const float CatchSceneSec = 1.3f;
    Transform catchFig;
    Coroutine catchRun;
    AudioSource catchBreath;
    bool catchDim;   // 매장 불을 이 장면이 낮췄다 (darkScare 1: 그동안 다른 것은 불을 건드리지 않는다)

    public bool CatchScenePlaying { get { return catchRun != null; } }

    // 다가오는 것(StoreWorld.Creeper)의 붙잡는 모습 (12-16 평가: "멀리서는 무섭지만 붙잡히는 순간에는 흰 점 둘 달린 실루엣뿐이다.
    // 2·4·6일차에 같은 모습으로 되풀이된다"). 새카만 머리 앞에 잿빛 얼굴 그림(Anomaly/creeper_face)을 붙이고,
    // 무릎까지 오는 긴 팔의 손(Anomaly/reach_hand)이 화면 안으로 들어온다. 날마다 다르게 (CreeperStyle):
    //  0 (2일차) 얼굴이 들이닥치고, 두 손이 아래 양쪽에서 올라와 어깨를 움켜쥔다.
    //  1 (4일차) 먼저 차가운 두 손이 눈을 가린다. 손가락이 벌어지면 그 사이로 거꾸로 뒤집힌 얼굴.
    //  2 (6일차) 얼굴이 아래에서 천천히 올라와 눈높이에 선다. 위에서 손 하나가 내려와 얼굴을 덮는다.
    // 그림은 Sprites/Default(빛을 받지 않음)라 매장 불이 깜빡이는 세기에 맞춰 직접 밝기를 바꾼다.
    public const float CreeperCatchSec = 2.0f;
    int catchStyle = -1;
    readonly System.Collections.Generic.List<GameObject> catchExtras = new System.Collections.Generic.List<GameObject>();
    readonly System.Collections.Generic.List<Material> catchMats = new System.Collections.Generic.List<Material>();
    static Texture2D artCreeperFace;
    public static int CreeperStyle(int day) { return day <= 2 ? 0 : day <= 4 ? 1 : 2; }

    // behind: 등 뒤에서(어깨 너머) / 정면에서. style: 다가오는 것의 모습 (−1 이면 예전 그대로: 등 뒤의 형체·달려든 사람)
    void BeginCatchScene(Transform fig, bool behind, int style = -1)
    {
        EndCatchScene();
        catchStyle = style;
        if (fig == null) return;
        fig.SetParent(null, true);
        foreach (var c in fig.GetComponentsInChildren<Collider>(true)) Destroy(c);   // 판정 영역·충돌체: 걷기·조준에 걸리지 않게
        foreach (var r in fig.GetComponentsInChildren<Renderer>(true))
        {
            r.gameObject.layer = ScareLayer;
            r.shadowCastingMode = ShadowCastingMode.Off;   // 얼굴 앞에 제 그림자를 드리우지 않게
        }
        catchFig = fig;
        catchRun = StartCoroutine(CatchSceneRun(fig, behind));
    }

    public void EndCatchScene()
    {
        if (catchRun != null) StopCoroutine(catchRun);
        catchRun = null;
        if (catchBreath != null) Destroy(catchBreath.gameObject);
        catchBreath = null;
        if (catchFig != null) Destroy(catchFig.gameObject);
        catchFig = null;
        foreach (var g in catchExtras) if (g != null) Destroy(g);
        catchExtras.Clear();
        foreach (var m in catchMats) if (m != null) Destroy(m);
        catchMats.Clear();
        if (catchDim)
        {
            catchDim = false;
            if (!blackout) SetLights(1f);
            darkScare = 0;
        }
    }

    IEnumerator CatchSceneRun(Transform fig, bool behind)
    {
        var cam = Camera.main;
        if (cam == null) { catchRun = null; yield break; }
        var walk = fig.GetComponentInChildren<ProceduralWalk>(true);
        var head = FindBone(fig, "Head");
        var anchor = head != null ? FindBone(head, "FaceAnchor") : null;
        var eye = cam.transform.position;
        float yaw0 = patrolYaw, pitch0 = patrolPitch, yaw1, pitch1, faceYaw;

        // 얼굴의 앞쪽 (머리뼈 기준): 지금 모델이 보는 쪽
        var faceFwdLocal = head != null ? head.InverseTransformDirection(fig.forward) : Vector3.forward;
        var faceRightLocal = head != null ? head.InverseTransformDirection(fig.right) : Vector3.right;   // 고개가 꺾여도 두 눈을 따라가게
        float scale = anchor != null ? anchor.lossyScale.x : 1f;
        if (behind)
        {
            // 형체가 있는 쪽 어깨 너머로 고개가 반쯤 돌아간다 (끝까지 돌아보지는 못한다). 얼굴은 그 시선보다 조금 더 바깥쪽
            var to = fig.position - eye; to.y = 0f;
            float side = Vector3.Dot(to, cam.transform.right) >= 0f ? 1f : -1f;
            yaw1 = yaw0 + side * 96f;
            faceYaw = yaw0 + side * 112f;
            pitch1 = -3f;
        }
        else
        {
            var hp = anchor != null ? anchor.position : fig.position + Vector3.up * 1.55f;
            var d = hp - eye;
            yaw1 = faceYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            pitch1 = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -20f, 20f);
        }
        float turn = behind ? 0.32f : 0.1f;

        // 소리: 귓가의 숨 (붙잡힌 '쿵'은 이미 났다)
        var breathAt = eye + Quaternion.Euler(0f, faceYaw, 0f) * Vector3.forward * 0.3f;
        catchBreath = ScareSound(breathAt, BreathClip(), 1f, 0.6f, 6f);
        catchBreath.pitch = behind ? 0.82f : 0.95f;
        catchBreath.spatialBlend = 0.7f;
        scareProps.Remove(catchBreath.gameObject);

        // 다가오는 것: 얼굴 그림과 손 (없으면 예전처럼 눈 두 점)
        int style = catchStyle;
        Renderer faceCard = null;
        Renderer[] hands = null;
        var faceUpLocal = head != null ? head.InverseTransformDirection(fig.up) : Vector3.up;
        if (style >= 0)
        {
            var tex = Art("creeper_face", ref artCreeperFace);
            if (tex != null && head != null)
            {
                faceCard = CatchCard(ArtGlow(tex, Color.clear), new Vector2(CreeperFaceSize, CreeperFaceSize));
                var handTex = Art("reach_hand", ref artHand);
                if (handTex != null)
                {
                    hands = new Renderer[style == 2 ? 1 : 2];
                    for (int i = 0; i < hands.Length; i++)
                        hands[i] = CatchCard(ArtGlow(handTex, Color.clear), new Vector2(HandLen * 0.66f * (i == 1 ? -1f : 1f), HandLen));   // 오른손은 뒤집어 엄지가 안쪽
                }
            }
            else style = -1;
        }
        float sec = style >= 0 ? CreeperCatchSec : CatchSceneSec;
        float lit = 1f;   // 지금 매장 불 세기 (그림 밝기)

        // 창백한 눈 두 점 (새카만 얼굴에서 눈만 보이게)
        Transform[] glints = null;
        if (anchor != null && glowMaterial != null && style < 0)
        {
            glints = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var g = Part(PrimitiveType.Sphere, fig, Vector3.zero, Vector3.one * 0.0065f * scale, glowMaterial, new Color(0.86f, 0.88f, 0.84f) * 1.35f);
                g.layer = ScareLayer;
                g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                glints[i] = g.transform;
            }
        }

        // 매장 불: 붙잡힌 순간 뚝 떨어지고, 거의 꺼진 채 지지직 깜빡인다
        bool dim = behind && !outsideMode && !blackout && darkScare == 0;
        float nextFlick = 0f;
        if (dim)
        {
            darkScare = 1;
            catchDim = true;
            ScareSound(eye + Vector3.up * 1.2f, TubeTinkClip(), 0.55f, 2f, 16f).pitch = 0.8f;
        }

        float t = 0f;
        while (t < sec && fig != null)
        {
            float dt = Time.deltaTime;
            t += dt;
            if (dim && t >= nextFlick)
            {
                bool up = t > 0.2f && Random.value < (style >= 0 ? 0.5f : 0.4f);
                lit = up ? Random.Range(0.22f, 0.4f) : Random.Range(0.03f, 0.1f);
                SetLights(lit);
                nextFlick = t + (up ? Random.Range(0.03f, 0.07f) : Random.Range(0.07f, 0.16f));
            }
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / turn));
            float after = Mathf.Clamp01((t - turn) / 0.2f);
            // 고개: 끌려가듯 돌아가고, 다 돈 뒤로는 잘게 떨린다
            patrolYaw = Mathf.LerpAngle(yaw0, yaw1, k) + after * (Mathf.Sin(t * 47f) * 0.35f + Mathf.Sin(t * 83f) * 0.2f);
            patrolPitch = Mathf.Lerp(pitch0, pitch1, k) + after * Mathf.Sin(t * 61f) * 0.3f;
            cam.transform.rotation = Quaternion.Euler(patrolPitch, patrolYaw, 0f);
            eye = cam.transform.position;

            // 얼굴: 시선 앞으로 점점 다가온다 (0.6m → 0.24m), 고개는 갈수록 꺾인다
            float near = Mathf.SmoothStep(0f, 1f, t / sec);
            float dist = Mathf.Lerp(behind ? 0.5f : 0.58f, style >= 0 ? 0.3f : 0.24f, near);
            float rise = style == 2 ? Mathf.Lerp(30f, 0f, Mathf.SmoothStep(0f, 1f, t / (sec * 0.7f))) : 0f;   // 아래에서 올라온다
            var dir = Quaternion.Euler((behind ? 4f : pitch1 * 0.5f) + rise, faceYaw, 0f) * Vector3.forward;
            var want = eye + dir * dist + Vector3.up * -0.015f;
            var flat = eye - want; flat.y = 0f;
            if (flat.sqrMagnitude > 1e-4f) fig.rotation = Quaternion.LookRotation(flat);
            if (walk != null)
            {
                walk.speed = 0f;
                walk.breath = 2.2f;
                walk.lookAt = eye;
                walk.Step(dt, Time.time);
            }
            if (head != null) head.localRotation *= Quaternion.Euler(0f, 0f, (behind ? -1f : 1f) * Mathf.Lerp(behind ? 8f : 26f, behind ? 30f : 38f, near));
            if (head != null && style == 1) head.localRotation *= Quaternion.Euler(0f, 0f, 172f);   // 거꾸로 뒤집힌 얼굴
            // 눈 사이(얼굴 앞면)가 want 에 오게 몸을 옮긴다
            var front = FaceFront(head, anchor, faceFwdLocal, scale, fig);
            fig.position += want - front;
            if (glints != null)
            {
                var ff = head.TransformDirection(faceFwdLocal).normalized;
                var right = head.TransformDirection(faceRightLocal).normalized;
                var mid = FaceFront(head, anchor, faceFwdLocal, scale, fig) + ff * 0.002f * scale;
                for (int i = 0; i < 2; i++)
                {
                    var g = mid + (i == 0 ? -right : right) * 0.032f * scale;
                    // 고개가 꺾이면 안쪽 눈이 광대 뒤로 숨는다: 내 쪽으로 2cm 당겨 둔다 (이 거리에서는 화면 속 자리가 거의 그대로)
                    glints[i].position = g + (eye - g).normalized * 0.02f * scale;
                }
            }
            if (faceCard != null)
            {
                float glow = (outsideMode || !dim ? 1f : Mathf.Lerp(0.45f, 1.2f, Mathf.InverseLerp(0.03f, 0.4f, lit)));
                var ff = FaceFront(head, anchor, faceFwdLocal, scale, fig);
                var toEye = (eye - ff).normalized;
                faceCard.transform.SetPositionAndRotation(ff + toEye * CreeperFaceLift + head.TransformDirection(faceUpLocal) * -0.016f * scale,   // 그림의 눈(위에서 0.42)이 모델 눈 자리에
                    Quaternion.LookRotation(-toEye, head.TransformDirection(faceUpLocal)));
                Tint(faceCard, new Color(glow * 0.92f, glow * 0.94f, glow * 0.9f, Mathf.Clamp01(t / 0.12f)));
                if (hands != null) PlaceCatchHands(hands, style, t, sec, cam.transform, glow);
            }
            yield return null;
        }
        // 마지막 모습 그대로 둔다: 화면이 검게 끊긴 뒤 순찰이 끝나며 치운다 (불도 그때 돌아온다)
        if (catchBreath != null) Destroy(catchBreath.gameObject);
        catchBreath = null;
        catchRun = null;
    }

    const float CreeperFaceSize = 0.2f;   // 얼굴 그림 한 변 (m): 머리 앞면을 덮고 가장자리는 어둠으로 녹는다 (눈 사이가 사람보다 조금 넓다)
    const float CreeperFaceLift = 0.08f;  // 눈 앞면에서 내 쪽으로: 모델의 코·이마(새카맣다)가 그림을 가리지 않게

    Renderer CatchCard(Material m, Vector2 size)
    {
        var q = Card(null, Vector3.zero, Quaternion.identity, size, m);
        q.layer = ScareLayer;
        q.name = "Catch_Card";
        catchExtras.Add(q);
        catchMats.Add(m);   // 재질은 장면이 끝날 때 카드와 함께 지운다
        return q.GetComponent<Renderer>();
    }

    // 손: 눈앞 0.2~0.35m 에 카메라를 향해 놓는다 (그림은 손가락이 아래, 손목이 위로 가며 어둠에 녹는다).
    //  roll: 손가락이 가리키는 쪽. 0 이면 아래, 143 이면 왼쪽 아래에서 오른쪽 위로.
    void PlaceCatchHands(Renderer[] hands, int style, float t, float sec, Transform cam, float glow)
    {
        for (int i = 0; i < hands.Length; i++)
        {
            float side = i == 0 ? -1f : 1f;
            Vector3 at; float roll, alpha = 1f;
            if (style == 0)
            {
                // 아래 양쪽에서 올라와 어깨를 움켜쥔다
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.25f) / 0.5f));
                at = new Vector3(side * Mathf.Lerp(0.36f, 0.2f, k), Mathf.Lerp(-0.42f, -0.13f, k), 0.3f);
                roll = side < 0f ? 150f : -150f;
                alpha = Mathf.Clamp01((t - 0.2f) / 0.15f);
            }
            else if (style == 1)
            {
                // 처음엔 두 손이 눈을 가리고, 손가락이 벌어지며 양옆으로 물러난다
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.55f) / 0.55f));
                at = new Vector3(side * Mathf.Lerp(0.045f, 0.2f, k), Mathf.Lerp(0.06f, 0.1f, k), 0.17f);
                roll = side * Mathf.Lerp(8f, 32f, k);
            }
            else
            {
                // 위에서 손 하나가 내려와 얼굴을 덮는다 (끝에 화면을 거의 가린다)
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - sec * 0.55f) / (sec * 0.4f)));
                at = new Vector3(Mathf.Lerp(0.2f, 0.03f, k), Mathf.Lerp(0.42f, 0.12f, k), Mathf.Lerp(0.34f, 0.2f, k));
                roll = Mathf.Lerp(-35f, -8f, k);
                alpha = Mathf.Clamp01((t - sec * 0.5f) / 0.12f);
            }
            hands[i].transform.SetPositionAndRotation(cam.position + cam.rotation * at, cam.rotation * Quaternion.Euler(0f, 0f, roll));
            float g = glow * 0.9f;
            Tint(hands[i], new Color(g, g * 0.97f, g * 0.94f, alpha));
        }
    }

    // 눈 앞면 가운데 (FaceAnchor 앞 0.096k, CharacterModels). FaceAnchor 가 없는 모델은 머리뼈 앞 10cm 위 6cm
    static Vector3 FaceFront(Transform head, Transform anchor, Vector3 faceFwdLocal, float scale, Transform fig)
    {
        if (head == null) return fig.position + Vector3.up * 1.58f + fig.forward * 0.1f;
        var ff = head.TransformDirection(faceFwdLocal).normalized;
        if (anchor != null) return anchor.position + ff * 0.096f * scale;
        return head.position + ff * 0.1f + Vector3.up * 0.06f;
    }
}
