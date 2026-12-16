using UnityEngine;
using UnityEngine.Audio;

// 소리 크기 (PLAN_STEAM 6-3, 12-08). Resources/Audio/Mixer.mixer (Editor/MakeMixer.cs 가 만든다):
// Master 아래 Music·Sfx·Amb 그룹, 네 볼륨을 "Master"·"Music"·"Sfx"·"Amb"(dB) 로 내놓았다.
//  - 소리를 내는 AudioSource 는 만들 때 Route 로 그룹을 붙인다. AudioSource.PlayClipAtPoint 대신 Mix.At 을 쓴다 (그룹을 붙일 수 없어서).
//  - Music: 밤의 배경 소리(StoreWorld.Music). Amb: 계속 도는 기계·바깥 소리(Hum, 바깥 바람, 전자레인지, 버스 엔진). Sfx: 나머지 전부 (UI 포함).
public static class Mix
{
    public enum Kind { Music, Sfx, Amb }
    static readonly string[] Names = { "Music", "Sfx", "Amb" };

    static AudioMixer mixer;
    static AudioMixerGroup[] groups;
    static bool tried;

    static void Load()
    {
        if (tried) return;
        tried = true;
        mixer = Resources.Load<AudioMixer>("Audio/Mixer");
        if (mixer == null) { Debug.LogWarning("Mix: Resources/Audio/Mixer 가 없어 소리 크기 설정이 듣지 않습니다."); return; }
        groups = new AudioMixerGroup[Names.Length];
        for (int i = 0; i < Names.Length; i++)
        {
            var found = mixer.FindMatchingGroups("Master/" + Names[i]);
            if (found.Length == 0) found = mixer.FindMatchingGroups(Names[i]);
            groups[i] = found.Length > 0 ? found[0] : null;
        }
    }

    public static AudioSource Route(AudioSource s, Kind kind)
    {
        Load();
        if (s != null && groups != null) s.outputAudioMixerGroup = groups[(int)kind];
        return s;
    }

    // AudioSource.PlayClipAtPoint 와 같다 (효과음 그룹으로)
    public static AudioSource At(AudioClip clip, Vector3 pos, float volume = 1f)
    {
        if (clip == null) return null;
        var go = new GameObject("One shot audio");
        go.transform.position = pos;
        var s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.spatialBlend = 1f;
        s.volume = volume;
        Route(s, Kind.Sfx);
        s.Play();
        Object.Destroy(go, clip.length * (Time.timeScale < 0.01f ? 0.01f : Time.timeScale));
        return s;
    }

    // 설정의 크기(0~1)를 믹서에 넣는다. 믹서가 깨어난 뒤(Start 이후)에 불러야 듣는다.
    public static void Apply()
    {
        Load();
        if (mixer == null) return;
        mixer.SetFloat("Master", Db(GameSettings.Master));
        mixer.SetFloat("Music", Db(GameSettings.Music * hush));
        mixer.SetFloat("Sfx", Db(GameSettings.Sfx));
        mixer.SetFloat("Amb", Db(GameSettings.Amb * hush));
    }

    // 놀람 앞뒤의 정적 (12-16 재평가: 83분 동안 −50dB 밑으로 내려간 때가 한 번도 없었다). 배경 음악과 기계·바깥 소리(Music·Amb)를
    // 이 배로 줄인다. 효과음은 그대로라 놀람 소리가 빈 데서 난다 (StoreWorld.Hush 가 매 프레임 넣는다).
    static float hush = 1f;
    public static void SetHush(float h)
    {
        h = Mathf.Clamp01(h);
        if (Mathf.Abs(h - hush) < 0.002f) return;
        hush = h;
        Load();
        if (mixer == null) return;
        mixer.SetFloat("Music", Db(GameSettings.Music * hush));
        mixer.SetFloat("Amb", Db(GameSettings.Amb * hush));
    }

    static float Db(float v) { return v <= 0.0001f ? -80f : Mathf.Max(-80f, 20f * Mathf.Log10(v)); }

    // 그룹이 없는 소리 수 (봇이 본다: 새로 만든 소리에 Route 를 잊었는지)
    public static int Unrouted()
    {
        Load();
        if (groups == null) return 0;
        int n = 0;
        foreach (var s in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude))
            if (s.outputAudioMixerGroup == null) n++;
        return n;
    }
}
