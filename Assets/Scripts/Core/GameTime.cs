using UnityEngine;

// 일시정지 (PLAN_STEAM 6-3, 12-08).
//  - 멈추면 Time.timeScale = 0 (Time.time·deltaTime·WaitForSeconds 가 선다)과 AudioListener.pause (UI 소리만 ignoreListenerPause 로 난다).
//  - Time.unscaledTime 을 쓰던 게임 시간(타자 효과, 경찰·하은의 말 간격, 붙잡힌 장면, 출근길 등)은 GameTime.Now 로 바꿨다:
//    unscaledTime 에서 멈춰 있던 동안을 뺀 값이라, 풀면 멈춘 자리에서 이어 간다.
//  - UI 자체의 깜빡임·마우스 올림 효과(NightUi)는 그대로 unscaledTime 이다 (일시정지 메뉴도 움직여야 하니까).
public static class GameTime
{
    static float pausedTotal, pausedAt = -1f, scaleBefore = 1f;

    public static bool Paused { get { return pausedAt >= 0f; } }

    // 멈춘 동안은 늘지 않는 실제 시간 (초)
    public static float Now { get { return (Paused ? pausedAt : Time.unscaledTime) - pausedTotal; } }

    // 멈춘 동안은 0 인 실제 프레임 시간
    public static float Delta { get { return Paused ? 0f : Time.unscaledDeltaTime; } }

    public static void Pause(bool on)
    {
        if (on == Paused) return;
        if (on)
        {
            pausedAt = Time.unscaledTime;
            scaleBefore = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }
        else
        {
            pausedTotal += Time.unscaledTime - pausedAt;
            pausedAt = -1f;
            Time.timeScale = scaleBefore > 0f ? scaleBefore : 1f;   // 봇이 빠르게 돌리던 배율도 되돌린다
            AudioListener.pause = false;
        }
    }
}
