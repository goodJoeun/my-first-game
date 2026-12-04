using UnityEditor;

// 플레이 중에 스크립트가 바뀌어도(파일을 고치거나 git 으로 바꾸거나) 플레이가 끝날 때까지 다시 불러오지 않는다.
// 플레이 중에 어셈블리를 다시 불러오면 직렬화되지 않는 필드(DataRepository, 걷기의 다리 정보 등)가 모두 null 이 되어
// 그 뒤로 매 프레임 NullReferenceException 이 난다 (2026-12-04 1일차 퇴근하기에서 본 오류의 원인).
[InitializeOnLoad]
static class PlayModeReloadGuard
{
    static bool held;

    static PlayModeReloadGuard()
    {
        EditorApplication.playModeStateChanged += OnPlayMode;
        if (EditorApplication.isPlaying) Hold(true);   // 플레이 중에 이 스크립트가 처음 불렸을 때
    }

    static void OnPlayMode(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.EnteredPlayMode) Hold(true);
        else if (s == PlayModeStateChange.ExitingPlayMode || s == PlayModeStateChange.EnteredEditMode) Hold(false);
    }

    static void Hold(bool on)
    {
        if (on == held) return;
        held = on;
        if (on) EditorApplication.LockReloadAssemblies();
        else EditorApplication.UnlockReloadAssemblies();
    }
}
