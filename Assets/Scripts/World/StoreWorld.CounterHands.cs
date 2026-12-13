using System.Collections;
using UnityEngine;

// 계산대에서 보이는 내 두 손 (12-12): 손님이 산 물건을 봉투에 담아 건넬 때 (StoreWorld.Bag.cs 의 ClerkPack).
// 순찰 때 쓰는 팔(StoreWorld.ChoreHands.cs 의 fpRoot·fpWalk)을 그대로 쓴다. 계산대는 순찰 때보다 손이 멀리 나가야 해서
// 몸을 눈보다 앞으로 내민다 (손님 쪽 계산대 끝까지 닿게). 잘린 위팔이 화면 아래로 들어오지 않도록 그만큼 낮춘다.
// 이 팔은 CCTV 에 안 비치므로, CCTV 속 나(clerk)도 같은 때에 계산대로 다가서서 두 손을 똑같이 움직인다
// (12-13 사용자: "봉투에 담아 건넬 때 CCTV 에는 내가 가만히 있다").
public partial class StoreWorld
{
    bool counterHands;
    float counterStep, counterX;
    Coroutine counterRun;

    // 지금 계산대에서 쓸 수 있는 내 손. 순찰을 나갔으면 null
    ProceduralWalk MyHands { get { return counterHands && fpWalk != null && (walker == null || !walker.enabled) ? fpWalk : null; } }

    // x: 몸을 옆으로 옮기는 정도 (일하는 곳 쪽으로), look: CCTV 속 내가 보는 곳
    void CounterHandsOn(float x, Vector3 look)
    {
        var cam = Camera.main;
        if (cam == null || patrolInput || fpRun != null || (walker != null && walker.enabled) || !EnsureFpArms()) return;
        if (counterRun != null) StopCoroutine(counterRun);
        FpClear();
        counterHands = true;
        counterStep = 0f;
        counterX = x;
        counterRun = StartCoroutine(CounterHandsRun(cam.transform.position));
        clerkLook = look;
        if (!ClerkFree) return;
        if (clerkRun != null) StopCoroutine(clerkRun); else clerkHome = clerk.position;   // 물러서던 중이면 처음 자리를 그대로 둔다
        clerkRun = StartCoroutine(ClerkPackRun(x));
    }

    // 건넬 때 몸을 앞으로 더 내민다. look: CCTV 속 내가 보는 곳 (손님의 얼굴)
    void CounterHandsStep(float forward, Vector3 look) { counterStep = forward; clerkLook = look; }

    void CounterHandsOff() { counterHands = false; counterStep = 0f; }

    void CounterHandsReset()
    {
        if (counterRun != null) StopCoroutine(counterRun);
        counterRun = null;
        counterHands = false;
        if (fpRoot != null) FpEnd();
        if (clerkRun == null) return;
        StopCoroutine(clerkRun);
        ClerkPackEnd(true);
    }

    IEnumerator CounterHandsRun(Vector3 eye)
    {
        float down = 1f, step = 0f, back = 0f, k = fpWalk.height / 1.7f;
        fpWalk.elbowDrop = 0.25f;
        fpWalk.elbowOut = 0.9f;
        fpRoot.gameObject.SetActive(true);
        while (walker == null || !walker.enabled)
        {
            // 다 건넨 손은 먼저 계산대 위로 거두어 들인 다음 내린다 (바로 내리면 두 팔이 윗판을 뚫고 내려갔다, 12-13 사용자)
            back = counterHands ? 0f : Mathf.MoveTowards(back, 1f, Time.deltaTime / 0.30f);
            if (counterHands || back >= 1f) down = Mathf.MoveTowards(down, counterHands ? 0f : 1f, Time.deltaTime / (counterHands ? 0.20f : 0.32f));
            step = Mathf.Lerp(step, counterStep, 1f - Mathf.Exp(-Time.deltaTime * 8f));
            float low = Mathf.SmoothStep(0f, 1f, down);
            fpRoot.SetPositionAndRotation(eye + new Vector3(counterX, -1.58f * k - 0.12f - step * 0.75f - low * 0.50f, -0.09f * k + 0.40f + step - low * 0.10f), Quaternion.identity);
            if (!counterHands)
            {
                fpWalk.Release(true); fpWalk.Release(false);
                foreach (bool l in new[] { true, false })
                {
                    fpWalk.Clench(l, 12f);
                    fpWalk.Reach(l, fpRoot.TransformPoint(new Vector3(l ? -0.17f : 0.17f, 1.20f, 0.16f)), 0.07f);
                }
                if (down >= 1f) break;
            }
            yield return null;
        }
        counterRun = null;
        counterHands = false;
        if (fpRun != null) yield break;   // 순찰 잡무가 팔을 이어받았다
        FpClear();
        fpRoot.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------ CCTV 속 나

    const float ClerkWorkZ = -0.51f;     // 계산대 안쪽 끝(z -0.245)에 배와 무릎이 닿기 직전
    float clerkWork;                     // 계산대를 보고 선 정도 (0 이면 평소처럼 내가 보는 쪽으로 돈다, StoreWorld.cs Update)
    Vector3 clerkHome, clerkLook;
    Coroutine clerkRun;

    bool ClerkFree { get { return clerk != null && !clerkHeld && !patrolling && (walker == null || !walker.enabled); } }

    // 계산대로 한 걸음 다가서서 화면 앞의 내 두 손을 따라 하고, 다 건네면 손을 내리고 제자리로 물러선다
    IEnumerator ClerkPackRun(float x)
    {
        var body = clerk.GetComponentInChildren<ProceduralWalk>();
        var work = new Vector3(clerkHome.x + x, clerkHome.y, ClerkWorkZ);
        float pace = 0f;
        bool freed = false;
        if (body != null) { body.follow = fpWalk; body.elbowDrop = 0.35f; body.elbowOut = 0.8f; }
        while (ClerkFree)
        {
            bool busy = counterHands;
            var to = busy ? work : clerkHome;
            float left = Flat(clerk.position, to);
            if (body != null && busy) body.lookAt = clerkLook;
            else if (body != null && !freed)
            {
                // 손은 가슴 앞으로 거두며 물러서고, 계산대에서 떨어진 다음에 내린다 (바로 내리면 아래팔이 윗판을 뚫고 지나갔다)
                body.follow = null;
                foreach (bool l in new[] { true, false })
                {
                    body.Clench(l, 0f);
                    body.Reach(l, clerk.TransformPoint(new Vector3(l ? -0.16f : 0.16f, 1.10f, 0.24f)), 0.07f);
                }
                if (left < 0.22f) { freed = true; ClerkHandsFree(body); }
            }
            // 다가설 때는 성큼, 물러설 때는 천천히
            float want = Mathf.Min(busy ? 1.5f : 0.8f, 0.15f + left * 6f);
            pace = left < 0.004f ? 0f : Mathf.MoveTowards(pace, want, Time.deltaTime * 9f);
            clerk.position = Vector3.MoveTowards(clerk.position, to, pace * Time.deltaTime);
            SetSpeed(clerk, pace);
            clerkWork = Mathf.MoveTowards(clerkWork, busy ? 1f : 0f, Time.deltaTime / (busy ? 0.25f : 0.6f));
            if (!busy && left < 0.004f && clerkWork <= 0f) break;
            yield return null;
        }
        ClerkPackEnd(ClerkFree);   // 순찰을 나갔거나 다른 연출이 몸을 가져갔으면 자리는 그쪽이 정한다
    }

    void ClerkPackEnd(bool home)
    {
        clerkRun = null;
        clerkWork = 0f;
        if (clerk == null) return;
        ClerkHandsFree(clerk.GetComponentInChildren<ProceduralWalk>());
        if (!home) return;
        clerk.position = clerkHome;
        SetSpeed(clerk, 0f);
    }

    static void ClerkHandsFree(ProceduralWalk body)
    {
        if (body == null) return;
        body.follow = null;
        body.lookAt = null;
        body.elbowDrop = 1f;
        body.elbowOut = 0.45f;
        foreach (bool l in new[] { true, false }) { body.Clench(l, 0f); body.SetPose(l, ProceduralWalk.Pose.Free, 0.2f); }
    }
}
