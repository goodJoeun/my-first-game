using UnityEngine;

// 효과음 미리 풀기 (12-17, Steam 출시 전 최적화 점검)
// 녹음본 효과음(Resources/Sounds, Decompress On Load, Preload Audio Data 끔)은 처음 울릴 때 그 자리에서 압축을 풀어, 처음 보는 놀람의
// 소리가 나는 프레임이 늘어졌다. 게임을 켤 때 소리 목록만 읽어 두고(LoadAll: 머리만, 금방이다), 제목 화면부터 프레임마다 3ms 안에서
// 몇 개씩 미리 푼다. 다 풀면 메모리에 10MB 안팎 (어차피 한 회차 동안 대부분 울린다). 배경 음악(bgm_)은 Compressed In Memory 라 그대로.
public static class SoundWarm
{
    static AudioClip[] clips;
    static int next;

    public static void Begin()
    {
        if (clips != null) return;
        clips = Resources.LoadAll<AudioClip>("Sounds");
        next = 0;
    }

    // GameController.Update 에서
    public static void Step()
    {
        if (clips == null || next >= clips.Length) return;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (next < clips.Length && sw.Elapsed.TotalMilliseconds < 3.0)
        {
            var c = clips[next++];
            if (c != null && c.loadType == AudioClipLoadType.DecompressOnLoad && c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
        }
        if (next >= clips.Length) Debug.Log("효과음 미리 풂: " + clips.Length + "개");
    }
}
