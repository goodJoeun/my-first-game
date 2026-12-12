using System.Collections;
using UnityEngine;

// 계산대에서 보이는 내 두 손 (12-12): 손님이 산 물건을 봉투에 담아 건넬 때 (StoreWorld.Bag.cs 의 ClerkPack).
// 순찰 때 쓰는 팔(StoreWorld.ChoreHands.cs 의 fpRoot·fpWalk)을 그대로 쓴다. 계산대는 순찰 때보다 손이 멀리 나가야 해서
// 몸을 눈보다 앞으로 내민다 (손님 쪽 계산대 끝까지 닿게). 잘린 위팔이 화면 아래로 들어오지 않도록 그만큼 낮춘다.
public partial class StoreWorld
{
    bool counterHands;
    float counterStep, counterX;
    Coroutine counterRun;

    // 지금 계산대에서 쓸 수 있는 내 손. 순찰을 나갔으면 null
    ProceduralWalk MyHands { get { return counterHands && fpWalk != null && (walker == null || !walker.enabled) ? fpWalk : null; } }

    // x: 몸을 옆으로 옮기는 정도 (일하는 곳 쪽으로)
    void CounterHandsOn(float x)
    {
        var cam = Camera.main;
        if (cam == null || patrolInput || fpRun != null || (walker != null && walker.enabled) || !EnsureFpArms()) return;
        if (counterRun != null) StopCoroutine(counterRun);
        FpClear();
        counterHands = true;
        counterStep = 0f;
        counterX = x;
        counterRun = StartCoroutine(CounterHandsRun(cam.transform.position));
    }

    // 건넬 때 몸을 앞으로 더 내민다
    void CounterHandsStep(float forward) { counterStep = forward; }

    void CounterHandsOff() { counterHands = false; }

    void CounterHandsReset()
    {
        if (counterRun != null) StopCoroutine(counterRun);
        counterRun = null;
        counterHands = false;
        if (fpRoot != null) FpEnd();
    }

    IEnumerator CounterHandsRun(Vector3 eye)
    {
        float down = 1f, step = 0f, k = fpWalk.height / 1.7f;
        fpRoot.gameObject.SetActive(true);
        while (walker == null || !walker.enabled)
        {
            down = Mathf.MoveTowards(down, counterHands ? 0f : 1f, Time.deltaTime / (counterHands ? 0.20f : 0.32f));
            step = Mathf.Lerp(step, counterStep, 1f - Mathf.Exp(-Time.deltaTime * 8f));
            float low = Mathf.SmoothStep(0f, 1f, down);
            fpRoot.SetPositionAndRotation(eye + new Vector3(counterX, -1.58f * k - 0.12f - step * 0.75f - low * 0.50f, -0.09f * k + 0.40f + step - low * 0.10f), Quaternion.identity);
            if (!counterHands)
            {
                fpWalk.Release(true); fpWalk.Release(false);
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
}
