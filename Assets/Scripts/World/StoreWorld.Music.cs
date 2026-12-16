using System.Collections.Generic;
using UnityEngine;
using static SynthClips;

// 배경 소리 (PLAN_NEXT 5단계). 밤마다 낮은 드론 하나: 그날 브리핑 이벤트의 direction.bgm 이 그 밤의 분위기를 정한다
// (1일차 empty_store → missing_news → uneasy → tense → tense → blackout → 7일차 last_night), 정산 아침은 morning_birds.
// 손님 이벤트마다 적힌 bgm(사람 normal, 괴물 fade_to_silence 등)은 판별 답이 새므로 쓰지 않는다.
// 대신 어느 손님이든 계산대 앞에 서면 똑같이 잦아들고(무음 전환), 판단이 끝나면 돌아온다.
// Resources/Sounds/bgm_<이름> 파일이 있으면 합성음 대신 쓴다 (다른 소리와 같은 구조).
public partial class StoreWorld
{
    AudioSource musicA, musicB;       // 번갈아 쓰며 겹쳐 바꾼다
    string mood;
    float musicLevel, duck = 1f, duckWant = 1f, patrolLevel = 1f;
    const float MusicFade = 3f;
    static readonly Dictionary<string, AudioClip> moodClips = new Dictionary<string, AudioClip>();

    // blackout(6일차)은 12-16 에 가운데 음역 배음을 더했다(music_build_1211.py mid). 귀에 들리는 크기(A 가중)는 다른 밤과 같고
    // 남은 저음 때문에 평균 크기가 몇 dB 커서 조금 낮춘다 (0.22 → 0.2).
    static readonly Dictionary<string, float> MoodVolume = new Dictionary<string, float>
    {
        { "empty_store", 0.16f }, { "missing_news", 0.18f }, { "uneasy", 0.2f }, { "tense", 0.22f },
        { "blackout", 0.2f }, { "last_night", 0.24f }, { "morning_birds", 0.3f },
    };

    public string Mood { get { return mood; } }

    void SetupMusic()
    {
        musicA = MusicSource("MusicA");
        musicB = MusicSource("MusicB");
    }

    AudioSource MusicSource(string name)
    {
        var s = Mix.Route(new GameObject(name).AddComponent<AudioSource>(), Mix.Kind.Music);
        s.transform.SetParent(transform, false);
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.volume = 0f;
        return s;
    }

    // 그 밤의 분위기를 바꾼다 (모르는 이름이면 조용히). null 이면 끈다.
    public void SetMood(string name)
    {
        if (musicA == null) SetupMusic();
        if (!string.IsNullOrEmpty(name) && !MoodVolume.ContainsKey(name)) name = null;
        if (name == mood) return;
        mood = name;
        // 지금 소리 나는 쪽은 줄어들고, 다른 쪽에 새 소리를 건다
        var from = musicA.volume >= musicB.volume ? musicA : musicB;
        var to = from == musicA ? musicB : musicA;
        if (name == null) { to.Stop(); to.clip = null; musicLevel = 0f; return; }
        to.clip = MoodClip(name);
        to.volume = 0f;
        to.time = 0f;
        to.Play();
        musicLevel = MoodVolume[name];
    }

    void StopMusic()
    {
        mood = null;
        if (musicA != null) { musicA.Stop(); musicA.volume = 0f; }
        if (musicB != null) { musicB.Stop(); musicB.volume = 0f; }
    }

    // ------------------------------------------------------------ 놀람 앞뒤의 정적

    // 놀람이 시작될 때(시선을 붙잡을 때·센 놀람 소리를 낼 때) 배경 음악과 기계·바깥 소리를 0.3초 만에 HushFloor 로 줄이고,
    // hold 초 뒤 2.5초에 걸쳐 돌아온다 (Mix.SetHush). 12-16 재평가: 정적이 한 번도 없었고, 놀람 22번이 바탕에 묻혔다.
    const float HushFloor = 0.1f, HushDown = 0.3f, HushUp = 2.5f, HushMax = 7f;
    float hushUntil = -1f, hushLevel = 1f;

    public void Hush(float hold)
    {
        hushUntil = Mathf.Max(hushUntil, Time.time + Mathf.Min(hold, HushMax));
    }

    void UpdateHush()
    {
        bool on = Time.time < hushUntil;
        hushLevel = Mathf.MoveTowards(hushLevel, on ? HushFloor : 1f, Time.deltaTime * (1f - HushFloor) / (on ? HushDown : HushUp));
        Mix.SetHush(hushLevel);
    }

    void UpdateMusic()
    {
        UpdateHush();
        if (musicA == null) return;
        duckWant = customer != null && CustomerArrived ? 0.2f : 1f;   // 손님이 계산대 앞에 서 있는 동안 잦아든다 (모든 손님 똑같이)
        duck = Mathf.MoveTowards(duck, duckWant, Time.deltaTime / (duckWant < duck ? 1.6f : 3.5f));
        float want = patrolling || commuteStage != CommuteStage.Off ? 0.7f : 1f;   // 순찰·출근길은 조금 낮게
        patrolLevel = Mathf.MoveTowards(patrolLevel, want, Time.deltaTime / 2f);
        var cur = musicA.clip != null && musicA.isPlaying && musicA.clip == MoodClipOrNull(mood) ? musicA : musicB;
        var other = cur == musicA ? musicB : musicA;
        float target = mood != null ? musicLevel * duck * patrolLevel : 0f;
        cur.volume = Mathf.MoveTowards(cur.volume, target, Time.deltaTime / MusicFade);
        cur.pitch = other.pitch = MusicBend;   // 가끔 늘어지며 낮아진다 (StoreWorld.Scares.cs)
        other.volume = Mathf.MoveTowards(other.volume, 0f, Time.deltaTime / MusicFade);
        if (other.volume <= 0f && other.isPlaying && other.clip != cur.clip) other.Stop();
    }

    static AudioClip MoodClipOrNull(string name)
    {
        AudioClip c;
        return name != null && moodClips.TryGetValue(name, out c) ? c : null;
    }

    static AudioClip MoodClip(string name)
    {
        AudioClip c;
        if (moodClips.TryGetValue(name, out c) && c != null) return c;
        c = Sound("bgm_" + name) ?? SynthMood(name);
        moodClips[name] = c;
        return c;
    }

    // ------------------------------------------------------------ 합성 (24초 되풀이: 모든 주기가 24초에 딱 맞는다)

    const int MusicRate = 22050;
    const float LoopSec = 24f;

    static AudioClip SynthMood(string name)
    {
        int n = (int)(MusicRate * LoopSec);
        var d = new float[n];
        var rng = new System.Random(name.GetHashCode());
        switch (name)
        {
            case "empty_store":   // 빈 매장: 낮은 A 와 배음, 공기
                Drone(d, 55f, new[] { 1f, 2f, 3f }, new[] { 0.5f, 0.18f, 0.06f }, 2);
                Air(d, rng, 0.05f, 0.12f);
                break;
            case "missing_news":  // 실종 소식: 반음 위가 겹쳐 천천히 맥놀이
                Drone(d, 55f, new[] { 1f, 2f }, new[] { 0.45f, 0.15f }, 2);
                Drone(d, 58.25f, new[] { 1f }, new[] { 0.22f }, 3);
                Air(d, rng, 0.05f, 0.14f);
                break;
            case "uneasy":        // 불안: 트라이톤, 느린 흔들림
                Drone(d, 49f, new[] { 1f, 1.5f, 1.415f * 1.5f }, new[] { 0.45f, 0.16f, 0.08f }, 3);
                Air(d, rng, 0.06f, 0.16f);
                Swell(d, 1244.5f, 0.012f, 8f, 4.5f);
                break;
            case "tense":         // 긴장: 더 낮은 울림, 아주 옅은 높은 울음 (심장 박동 같은 쿵쿵거림은 12-12 에 뺐다: "너무 거슬린다")
                Drone(d, 41.25f, new[] { 1f, 2f, 2.5f }, new[] { 0.5f, 0.14f, 0.06f }, 4);
                Swell(d, 1760f, 0.010f, 12f, 6f);
                Air(d, rng, 0.06f, 0.18f);
                break;
            case "blackout":      // 정전 예감: 깊은 울림, 끊겼다 이어지는 전기 소리
                Drone(d, 36.75f, new[] { 1f, 2f }, new[] { 0.55f, 0.16f }, 3);
                Buzz(d, rng, 120f, 0.05f);
                Air(d, rng, 0.07f, 0.18f);
                break;
            case "last_night":    // 마지막 밤: 넓고 낮은 화음이 부풀었다 가라앉고, 가끔 내려가는 종소리
                Drone(d, 32.75f, new[] { 1f, 1.5f, 2f }, new[] { 0.5f, 0.22f, 0.14f }, 2);
                Drone(d, 49.125f, new[] { 1f }, new[] { 0.14f }, 3);
                Bells(d, new[] { 466.25f, 392f, 349.25f }, 8f, 0.06f);
                Air(d, rng, 0.06f, 0.16f);
                break;
            case "morning_birds": // 아침: 밝은 낮은 화음, 새소리, 먼 차 소리
                Drone(d, 110f, new[] { 1f, 1.25f, 1.5f }, new[] { 0.16f, 0.08f, 0.07f }, 2);
                Birds(d, rng);
                Air(d, rng, 0.04f, 0.2f);
                break;
        }
        Normalize(d, 0.8f);
        var clip = AudioClip.Create("bgm_" + name, n, 1, MusicRate, false);
        clip.SetData(d, 0);
        return clip;
    }

    // 주기가 24초에 맞게 주파수를 다듬는다
    static float Fit(float hz) { return Mathf.Round(hz * LoopSec) / LoopSec; }

    // 배음 묶음. 각 배음의 세기가 느리게(24초에 lfo 번) 숨 쉰다.
    static void Drone(float[] d, float f0, float[] ratios, float[] amps, int lfo)
    {
        for (int k = 0; k < ratios.Length; k++)
        {
            float f = Fit(f0 * ratios[k]), ph = k * 1.3f;
            float lf = lfo / LoopSec;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)MusicRate;
                float a = amps[k] * (0.7f + 0.3f * Mathf.Sin(2 * Mathf.PI * lf * t + ph));
                d[i] += Mathf.Sin(2 * Mathf.PI * f * t + ph) * a;
            }
        }
    }

    // 낮게 거른 잡음 (방 안 공기). 끝과 처음을 겹쳐 이음매를 없앤다.
    static void Air(float[] d, System.Random rng, float amp, float cut)
    {
        var a = new float[d.Length];
        float lp = 0f, lp2 = 0f;
        for (int i = 0; i < a.Length; i++)
        {
            lp += ((float)(rng.NextDouble() * 2 - 1) - lp) * cut;
            lp2 += (lp - lp2) * cut;
            a[i] = lp2;
        }
        int x = MusicRate;   // 1초를 겹친다
        for (int i = 0; i < x; i++)
        {
            float w = i / (float)x;
            a[i] = a[i] * w + a[a.Length - x + i] * (1f - w);
        }
        for (int i = 0; i < d.Length; i++) d[i] += a[i] * amp * 6f;
    }

    // 높은 음이 period 초마다 len 초 동안 부풀었다 사라진다
    static void Swell(float[] d, float hz, float amp, float period, float len)
    {
        float f = Fit(hz);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)MusicRate, u = (t % period) / len;
            if (u > 1f) continue;
            d[i] += Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Sin(Mathf.PI * u) * amp;
        }
    }

    // 끊겼다 이어지는 형광등 전기 소리
    static void Buzz(float[] d, System.Random rng, float hz, float amp)
    {
        float on = 0f, want = 0f;
        int next = 0;
        for (int i = 0; i < d.Length; i++)
        {
            if (i >= next) { want = rng.NextDouble() < 0.55 ? 1f : 0f; next = i + (int)(MusicRate * (0.05 + rng.NextDouble() * 0.9)); }
            if (i > d.Length - MusicRate) want = 0f;   // 끝은 조용히 (되풀이 이음매)
            on += (want - on) * 0.002f;
            float t = i / (float)MusicRate;
            float saw = 2f * ((hz * t) % 1f) - 1f;
            d[i] += saw * on * amp;
        }
    }

    // 종소리: period 초마다 notes 를 차례로 하나씩
    static void Bells(float[] d, float[] notes, float period, float amp)
    {
        int count = (int)(LoopSec / period);
        for (int b = 0; b < count; b++)
        {
            float f = notes[b % notes.Length];
            int start = (int)(MusicRate * (b * period + 1.5f));
            for (int i = 0; start + i < d.Length && i < MusicRate * 5; i++)
            {
                float t = i / (float)MusicRate;
                float e = Mathf.Exp(-t * 0.9f);
                d[start + i] += (Mathf.Sin(2 * Mathf.PI * f * t) + 0.4f * Mathf.Sin(2 * Mathf.PI * f * 2.76f * t) * Mathf.Exp(-t * 2f)) * e * amp;
            }
        }
    }

    // 새소리: 짧게 올라갔다 내려가는 지저귐 묶음
    static void Birds(float[] d, System.Random rng)
    {
        for (int k = 0; k < 14; k++)
        {
            int start = (int)(MusicRate * (0.5 + rng.NextDouble() * (LoopSec - 2.0)));
            int chirps = 2 + rng.Next(4);
            float f0 = 2600f + (float)rng.NextDouble() * 2200f;
            for (int c = 0; c < chirps; c++)
            {
                int s0 = start + (int)(MusicRate * c * (0.09 + rng.NextDouble() * 0.05));
                float len = 0.06f + (float)rng.NextDouble() * 0.05f;
                float ph = 0f;
                for (int i = 0; s0 + i < d.Length && i < MusicRate * len; i++)
                {
                    float u = i / (MusicRate * len);
                    float f = f0 * (1f + 0.35f * Mathf.Sin(Mathf.PI * u)) * (c % 2 == 0 ? 1f : 0.85f);
                    ph += 2 * Mathf.PI * f / MusicRate;
                    d[s0 + i] += Mathf.Sin(ph) * Mathf.Sin(Mathf.PI * u) * 0.12f;
                }
            }
        }
    }

    static void Normalize(float[] d, float peak)
    {
        float m = 0f;
        for (int i = 0; i < d.Length; i++) m = Mathf.Max(m, Mathf.Abs(d[i]));
        if (m <= 0f) return;
        float k = peak / m;
        for (int i = 0; i < d.Length; i++) d[i] *= k;
    }
}
