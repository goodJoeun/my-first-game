using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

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

    // behind: 등 뒤에서(어깨 너머) / 정면에서
    void BeginCatchScene(Transform fig, bool behind)
    {
        EndCatchScene();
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

        // 창백한 눈 두 점 (새카만 얼굴에서 눈만 보이게)
        Transform[] glints = null;
        if (anchor != null && glowMaterial != null)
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
            if (tubeTink == null) tubeTink = TubeTinkClip();
            ScareSound(eye + Vector3.up * 1.2f, tubeTink, 0.55f, 2f, 16f).pitch = 0.8f;
        }

        float t = 0f;
        while (t < CatchSceneSec && fig != null)
        {
            float dt = Time.deltaTime;
            t += dt;
            if (dim && t >= nextFlick)
            {
                bool up = t > 0.2f && Random.value < 0.4f;
                SetLights(up ? Random.Range(0.22f, 0.4f) : Random.Range(0.03f, 0.1f));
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
            float near = Mathf.SmoothStep(0f, 1f, t / CatchSceneSec);
            float dist = Mathf.Lerp(behind ? 0.5f : 0.58f, 0.24f, near);
            var dir = Quaternion.Euler(behind ? 4f : pitch1 * 0.5f, faceYaw, 0f) * Vector3.forward;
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
            yield return null;
        }
        // 마지막 모습 그대로 둔다: 화면이 검게 끊긴 뒤 순찰이 끝나며 치운다 (불도 그때 돌아온다)
        if (catchBreath != null) Destroy(catchBreath.gameObject);
        catchBreath = null;
        catchRun = null;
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
