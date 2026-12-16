using UnityEngine;

// 일어나는 일 쪽으로 고개를 돌려 끝까지 보게 한다 (12-14 사용자: "R누르면 바로 자리로 돌아와서 확인을 못하는 현상이 생겨.
// 그런 현상이 발생하면 그 쪽으로 시선을 돌리게 하고, 직접 볼 수밖에 없도록 강제해줘").
//  Gaze: 순찰 중에만. 고개가 그쪽으로 빠르게 돌아가고, 마주 본 채로 hold 초(keep 이 참인 동안은 더, 길어야 max 초)가 지나야 놓아 준다.
//    그동안 걸음·시점·신고·잡무·돌아가기는 되지 않고 순찰 시간도 가지 않는다 (GameController.Witness.cs).
//    잡무 중이거나 노트를 보는 동안(GazeHeld)은 기다렸다가, 끝나자마자 돌린다.
//  Seek: 보러 오기를 기다리는 연출(CCTV 모니터·사원증·버스 …)의 대기 줄에서 매 프레임. 가까이에서 트여 보이면 그쪽으로 돌린다.
//  MustWitness: 아직 덜 봤다 → R 을 막는다. 다 보여 주고 뒷정리만 남은 것(떠나는 버스·걷히는 글씨)은 LetGo 로 놓아 준다.
public partial class StoreWorld
{
    System.Func<Vector3> gazeAt, witnessAt;   // 지금 볼 곳, 마지막으로 보여 준 곳 (R 을 막을 때 그쪽을 한 번 더 가리킨다)
    System.Func<bool> gazeKeep;
    float gazeHold, gazeMax, gazeSeen, gazeAge, gazeYawV, gazePitchV, gazeSeekAt;
    bool scareLetGo;
    const float GazeSmooth = 0.15f, GazeTurn = 460f, GazeFacing = 9f, GazeSeekGap = 5f;

    public bool GazeHeld;   // GameController: 잡무 중·노트·고르는 창·붙잡힘 (고개를 돌릴 수 없다)
    public bool GazeLocked { get { return gazeAt != null && patrolling && !GazeHeld; } }

    void Gaze(Vector3 at, float hold, System.Func<bool> keep = null, float max = 8f) { Gaze(() => at, hold, keep, max); }

    void Gaze(System.Func<Vector3> at, float hold, System.Func<bool> keep = null, float max = 8f)
    {
        if (!patrolling) return;
        Hush(hold + 1.5f);   // 무서운 일을 보여 주는 동안 바탕 소리를 죽인다 (StoreWorld.Music.cs)
        if (gazeAt == null) gazeYawV = gazePitchV = 0f;
        gazeAt = witnessAt = at;
        gazeHold = hold;
        gazeKeep = keep;
        gazeMax = Mathf.Max(max, hold + 1.5f);
        gazeSeen = gazeAge = 0f;
    }

    // 바로 등 뒤를 돌아본다 (그 자리엔 아무도 없다)
    void GazeBehind(float hold)
    {
        var cam = Camera.main;
        if (cam == null) return;
        var f = cam.transform.forward;
        f.y = 0f;
        Gaze(cam.transform.position - f.normalized * 3f - Vector3.up * 0.15f, hold);
    }

    // 지금 놀람·연출이 하나라도 돌고 있다 (Gaze 의 keep 으로)
    bool ScareGoing() { return scareRunning > 0; }

    // 보러 오기를 기다린다: maxDist 안에서 가리는 것이 없으면 그쪽으로 고개를 돌린다
    bool Seek(Vector3 at, float maxDist, float hold, System.Func<bool> keep = null, float max = 8f, float shortBy = 0.25f)
    {
        var cam = Camera.main;
        if (cam == null || !patrolling || GazeHeld || gazeAt != null || Time.time < gazeSeekAt) return false;
        var eye = cam.transform.position;
        if (Flat(eye, at) > maxDist || !LineClear(eye, at, shortBy)) return false;
        gazeSeekAt = Time.time + GazeSeekGap;
        Gaze(at, hold, keep, max);
        return true;
    }

    // 다 보여 주었다. 남은 것은 뒷정리뿐이라 돌아가도 된다
    void LetGo() { scareLetGo = true; }

    // 덜 본 것이 있다
    public bool MustWitness
    {
        get { return gazeAt != null || (scareRunning > 0 && !scareLetGo) || darkScare != 0 || (following && followPlayed > 0) || RunnerComing; }
    }

    // R 을 막았을 때: 봐야 할 쪽으로 고개를 한 번 돌려 준다
    public void PointAtWitness()
    {
        if (gazeAt == null && witnessAt != null) Gaze(witnessAt, 0.5f);
    }

    public void StopGaze()
    {
        gazeAt = null;
        gazeKeep = null;
    }

    // EndScares 에서
    void EndGaze()
    {
        StopGaze();
        witnessAt = null;
        gazeSeekAt = 0f;
        scareLetGo = false;
    }

    // UpdatePatrol 에서, 고개를 정하기 전에
    void UpdateGaze(Vector3 eye)
    {
        if (!GazeLocked) return;
        var to = gazeAt() - eye;
        var flat = new Vector2(to.x, to.z);
        float yaw = flat.sqrMagnitude > 0.01f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : patrolYaw;
        float pitch = Mathf.Clamp(-Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg, -60f, 60f);
        patrolYaw = Mathf.SmoothDampAngle(patrolYaw, yaw, ref gazeYawV, GazeSmooth, GazeTurn);
        patrolPitch = Mathf.SmoothDampAngle(patrolPitch, pitch, ref gazePitchV, GazeSmooth, GazeTurn);
        gazeAge += Time.deltaTime;
        if (Mathf.Abs(Mathf.DeltaAngle(patrolYaw, yaw)) < GazeFacing && Mathf.Abs(patrolPitch - pitch) < GazeFacing) gazeSeen += Time.deltaTime;
        if (gazeAge > gazeMax || (gazeSeen >= gazeHold && (gazeKeep == null || !gazeKeep()))) StopGaze();
    }
}
