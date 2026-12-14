using System.Collections.Generic;
using UnityEngine;

// 게임이 코드로 만드는 소리 (12-11, StoreWorld 의 여러 파일에서 모았다).
// 소리 하나에 이름 하나: Resources/Sounds/<이름> 녹음본이 있으면 그것을 쓰고(PLAN_STEAM 3-1), 없으면 합성한다.
// 같은 이름은 한 번만 만든다. 녹음본이 있으면 합성하지 않는다.
// StoreWorld 파일들은 `using static SynthClips;` 로 이름만 불러 쓴다 (BreathClip(), DoorKnock() …).
public static class SynthClips
{
    const string SoundDir = "Sounds/";

    // 녹음본은 합성본과 평균 크기(RMS)를 맞춰 넣는다 (Tools/portraits/sounds.py, 기준은 SoundDump 가 꺼낸 합성본):
    // 부르는 곳마다 준 볼륨이 그대로 맞는다.
    static readonly Dictionary<string, AudioClip> recorded = new Dictionary<string, AudioClip>();
    static readonly Dictionary<string, AudioClip> made = new Dictionary<string, AudioClip>();
    // SoundDump(에디터): 녹음본이 있어도 합성본을 만든다 (만든 것을 담아 두지도 않는다)
    public static bool SynthOnly;

    // 녹음본으로 바꿀 수 있는 합성음 이름. PLAN_STEAM 3-3 의 차례(1차 가장 자주·가장 센 공포 소리, 2차 놀람·연출, 3차 일상 소리).
    // DataCheck 가 Resources/Sounds 의 파일 이름을 이것과 맞춰 보고(오타 막기) 몇 개가 녹음본인지 센다. SoundDump 가 이 목록대로 꺼낸다.
    public static readonly string[][] SynthSoundTiers =
    {
        new[] { "breath", "lunge_shriek", "glass_slam", "glass_knock", "door_knock", "door_knock1", "stalker_catch" },
        new[] { "cctv_static", "ballast_buzz", "tube_tink", "nail_scratch", "nail_scrape", "glass_squeak", "bone_crack", "shutter_rattle",
                "ceiling_drag", "ceiling_thud", "tag_slide", "tag_door_thud", "parcel_knock", "phone_buzz", "desk_bell", "paper_slap",
                "jump_hit", "car_start", "metal_bang", "body_fall" },
        new[] { "can_hit", "can_roll", "car_hum", "lid_thump", "goods_thud", "breaker_clunk", "freezer_slide", "keypad", "bus_engine", "bus_door",
                "box_thud", "box_knock", "box_tick", "queue_cough", "stay_slurp", "stay_pour", "stay_clink", "microwave_hum", "put_down",
                "bag_rustle_0", "bag_rustle_1", "bag_rustle_2", "bag_rustle_3" },
    };
    // 녹음본 이름 가운데 합성음 목록 밖의 것: 매장 소리(없으면 Tone·Wind 로 합성하는 것 포함), 앞자리 step_·cane_·bgm_
    public static readonly string[] OtherSoundNames = { "alarm", "beep", "chime", "ring", "ding", "fridge_door", "fridge_hum", "neon_buzz", "vent", "outside_ambience", "payphone_ring" };
    public static bool KnownSoundName(string n)
    {
        if (n.StartsWith("step_") || n.StartsWith("cane_") || n.StartsWith("bgm_")) return true;
        if (System.Array.IndexOf(OtherSoundNames, n) >= 0) return true;
        foreach (var t in SynthSoundTiers) if (System.Array.IndexOf(t, n) >= 0) return true;
        return false;
    }

    internal static AudioClip Sound(string name) { return Resources.Load<AudioClip>(SoundDir + name); }

    // 녹음본 (없으면 null)
    internal static AudioClip Recorded(string name)
    {
        if (SynthOnly) return null;
        AudioClip c;
        if (!recorded.TryGetValue(name, out c)) { c = Sound(name); recorded[name] = c; }
        return c;
    }

    // 이름의 소리: 이미 만들었으면 그것, 녹음본이 있으면 녹음본, 없으면 synth() 의 샘플(모노)로 만든다.
    // normalize 면 가장 큰 값을 0.8 에 맞춘다 (놀람·연출 소리).
    static AudioClip Synth(string name, System.Func<float[]> synth, int rate = 44100, bool normalize = true)
    {
        AudioClip c;
        if (!SynthOnly && made.TryGetValue(name, out c) && c != null) return c;
        c = Recorded(name);
        if (c == null)
        {
            var data = synth();
            if (normalize)
            {
                float peak = 1e-4f;
                foreach (var x in data) peak = Mathf.Max(peak, Mathf.Abs(x));
                for (int i = 0; i < data.Length; i++) data[i] = data[i] / peak * 0.8f;
            }
            c = AudioClip.Create(name, data.Length, 1, rate, false);
            c.SetData(data, 0);
        }
        if (!SynthOnly) made[name] = c;
        return c;
    }

    // ------------------------------------------------------------ 둔탁한 소리 (Thud) 들

    internal static AudioClip GoodsThud() => Thud("goods_thud", 1, 0.3f, 120f, 1.5f, 1f);
    internal static AudioClip BreakerClunk() => Thud("breaker_clunk", 1, 0.3f, 62f, 1.8f, 1f);
    internal static AudioClip CeilingThud() => Thud("ceiling_thud", 2, 0.62f, 48f, 1.2f, 1f);
    internal static AudioClip DoorKnock() => Thud("door_knock", 3, 0.3f, 150f, 0.6f, 0.95f);
    internal static AudioClip DoorKnock1() => Thud("door_knock1", 1, 0.3f, 135f, 0.5f, 0.85f);
    internal static AudioClip LidThump() => Thud("lid_thump", 1, 0.3f, 95f, 0.45f, 0.55f);
    internal static AudioClip ParcelKnockClip() => Thud("parcel_knock", 1, 0.3f, 230f, 0.75f, 0.8f);
    internal static AudioClip TagDoorThud() => Thud("tag_door_thud", 1, 0.3f, 88f, 0.7f, 1f);
    internal static AudioClip VendClunk() => Thud("vend_clunk", 1, 0.3f, 85f, 1.4f, 1f);
    internal static AudioClip BoxThud() => Thud("box_thud", 1, 0f, 105f, 0.55f, 0.9f);
    internal static AudioClip BoxKnock() => Thud("box_knock", 3, 0.17f, 72f, 0.35f, 1f);
    internal static AudioClip BoxTick() => Thud("box_tick", 1, 0f, 1500f, 0.9f, 0.35f);

    // 비닐 바스락거리는 소리: 0 펼치기, 1·2 넣기, 3 들어 올리기
    internal static AudioClip Rustle(int kind)
    {
        float len = kind == 0 ? 0.55f : kind == 3 ? 0.42f : 0.28f;
        int bursts = kind == 0 ? 64 : kind == 3 ? 34 : 22;
        return RustleClip("bag_rustle_" + kind, 41 + kind * 17, len, bursts);
    }

    // ------------------------------------------------------------ 놀람·연출 소리 (가장 큰 값을 0.8 에 맞춘다)

    // 형광등 안정기가 지지직: 120Hz 윙윙 위에 거친 방전 딱딱이 (되풀이)
    internal static AudioClip BallastBuzzClip() => Synth("ballast_buzz", () =>
    {
        const int rate = 44100;
        var d = new float[rate];
        var rng = new System.Random(41);
        float crack = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float hum = Mathf.Sin(2 * Mathf.PI * 120f * t) * 0.35f + Mathf.Sin(2 * Mathf.PI * 240f * t) * 0.22f + Mathf.Sin(2 * Mathf.PI * 360f * t) * 0.12f;
            hum = Mathf.Clamp(hum * 2.2f, -0.6f, 0.6f);   // 찌그러진 윙윙
            if (rng.NextDouble() < 0.0012) crack = 1f;
            crack *= 0.993f;
            float n = ((float)rng.NextDouble() * 2f - 1f) * crack;
            d[i] = hum * 0.6f + n * 0.9f;
        }
        return d;
    });

    // 형광등이 들어오는 '팅'
    internal static AudioClip TubeTinkClip() => Synth("tube_tink", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.35f)];
        var rng = new System.Random(17);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            d[i] = Mathf.Sin(2 * Mathf.PI * 2950f * t) * Mathf.Exp(-t * 22f) * 0.6f
                 + Mathf.Sin(2 * Mathf.PI * 4410f * t) * Mathf.Exp(-t * 30f) * 0.3f
                 + ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 160f) * 0.5f;
        }
        return d;
    });

    // 전자레인지 단추 세 번 (삑 삑 삑) 과 시작 '삐-'
    internal static AudioClip KeypadClip() => Synth("keypad", () =>
    {
        const int rate = 44100;
        float[] at = { 0f, 0.22f, 0.41f, 0.78f };
        float[] len = { 0.07f, 0.07f, 0.07f, 0.32f };
        var d = new float[(int)(rate * 1.15f)];
        for (int k = 0; k < at.Length; k++)
        {
            int st = (int)(rate * at[k]);
            int n = (int)(rate * len[k]);
            for (int i = 0; i < n && st + i < d.Length; i++)
            {
                float t = i / (float)rate;
                float s = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 2730f * t)) * 0.4f;
                float env = Mathf.Clamp01(i / 120f) * Mathf.Clamp01((n - i) / 200f);
                d[st + i] = s * env;
            }
        }
        return d;
    });

    // 손바닥으로 종이를 유리에 붙이는 소리: 판유리가 낮게 '퉁' + 종이가 눌리며 바스락
    internal static AudioClip PaperSlapClip() => Synth("paper_slap", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.34f)];
        var rng = new System.Random(57);
        float prev = 0f, hp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float w = (float)rng.NextDouble() * 2f - 1f;
            hp = 0.6f * hp + (w - prev); prev = w;
            float thump = Mathf.Sin(2 * Mathf.PI * 92f * t) * Mathf.Exp(-t * 26f) * 0.9f + Mathf.Sin(2 * Mathf.PI * 205f * t) * Mathf.Exp(-t * 38f) * 0.45f;
            float ring = Mathf.Sin(2 * Mathf.PI * 1580f * t) * Mathf.Exp(-t * 32f) * 0.12f;
            float paper = hp * (Mathf.Exp(-t * 70f) * 0.5f + Mathf.Exp(-Mathf.Abs(t - 0.07f) * 90f) * 0.18f);
            d[i] = thump + ring + paper;
        }
        return d;
    });

    // 유리창을 몸으로 쾅: 낮은 쿵 + 유리가 떨며 우는 소리
    internal static AudioClip GlassSlamClip() => Synth("glass_slam", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 1.1f)];
        var rng = new System.Random(61);
        float lp = 0f;
        float[] f = { 870f, 1630f, 2480f, 3390f };
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float thump = Mathf.Sin(2 * Mathf.PI * (70f + 40f * Mathf.Exp(-t * 30f)) * t) * Mathf.Exp(-t * 9f);
            float ring = 0f;
            for (int j = 0; j < f.Length; j++) ring += Mathf.Sin(2 * Mathf.PI * f[j] * t + j) * Mathf.Exp(-t * (5f + j * 3f)) / (j + 1.5f);
            ring *= 0.75f + 0.25f * Mathf.Sin(2 * Mathf.PI * 31f * t);   // 창틀에서 떨리는 소리
            lp = lp * 0.7f + ((float)rng.NextDouble() * 2f - 1f) * 0.3f;
            d[i] = thump * 1.2f + ring * 0.8f + lp * Mathf.Exp(-t * 45f) * 1.4f;
        }
        return d;
    });

    // 철 셔터가 덜컹덜컹 흔들리는 소리 (골판 철판이 여러 번 부딪는다)
    internal static AudioClip ShutterRattleClip() => Synth("shutter_rattle", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 1.4f)];
        var rng = new System.Random(23);
        float at = 0f;
        float[] f = { 410f, 760f, 1240f, 1980f };
        while (at < 1.05f)
        {
            int st = (int)(at * rate);
            float a = Mathf.Lerp(1f, 0.45f, at / 1.05f) * (0.7f + 0.3f * (float)rng.NextDouble());
            float shift = 0.9f + 0.2f * (float)rng.NextDouble();
            for (int i = 0; st + i < d.Length && i < rate * 0.3f; i++)
            {
                float t = i / (float)rate, s = 0f;
                for (int j = 0; j < f.Length; j++) s += Mathf.Sin(2 * Mathf.PI * f[j] * shift * t) * Mathf.Exp(-t * (18f + j * 9f)) / (j + 1f);
                s += Mathf.Sin(2 * Mathf.PI * 95f * t) * Mathf.Exp(-t * 14f) * 0.8f;
                s += ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 120f) * 0.7f;
                d[st + i] += s * a;
            }
            at += Random.Range(0.035f, 0.09f);
        }
        return d;
    });

    // 손톱으로 바닥을 긁는 소리
    internal static AudioClip NailScrapeClip() => Synth("nail_scrape", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.65f)];
        var rng = new System.Random(37);
        float prev = 0f, hp = 0f, grain = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float w = (float)rng.NextDouble() * 2f - 1f;
            hp = 0.82f * (hp + w - prev); prev = w;
            if (rng.NextDouble() < 0.004) grain = 1f;
            grain *= 0.996f;
            float env = Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((0.65f - t) / 0.2f);
            float squeal = Mathf.Sin(2 * Mathf.PI * (3100f + 400f * Mathf.Sin(t * 9f)) * t) * 0.18f;
            d[i] = (hp * (0.35f + grain) + squeal) * env;
        }
        return d;
    });

    // 목이 꺾이는 소리 (뚝, 뚜둑)
    internal static AudioClip BoneCrackClip() => Synth("bone_crack", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.4f)];
        var rng = new System.Random(19);
        float[] at = { 0f, 0.055f, 0.085f, 0.16f };
        for (int k = 0; k < at.Length; k++)
        {
            int st = (int)(at[k] * rate);
            float a = k == 0 ? 1f : 0.6f;
            for (int i = 0; st + i < d.Length && i < rate * 0.06f; i++)
            {
                float t = i / (float)rate;
                d[st + i] += (((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 600f) + Mathf.Sin(2 * Mathf.PI * 1650f * t) * Mathf.Exp(-t * 140f) * 0.6f
                             + Mathf.Sin(2 * Mathf.PI * 240f * t) * Mathf.Exp(-t * 60f) * 0.5f) * a;
            }
        }
        return d;
    });

    // 덮칠 때의 비명 (거칠게 찢어지며 내려간다)
    internal static AudioClip LungeShriekClip() => Synth("lunge_shriek", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.75f)];
        var rng = new System.Random(8);
        float ph = 0f, n = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float f0 = Mathf.Lerp(640f, 300f, t / 0.75f) * (1f + 0.04f * Mathf.Sin(t * 70f));
            ph += f0 / rate;
            float saw = 2f * (ph - Mathf.Floor(ph)) - 1f;
            n = n * 0.5f + ((float)rng.NextDouble() * 2f - 1f) * 0.5f;
            float env = Mathf.Clamp01(t / 0.02f) * Mathf.Clamp01((0.75f - t) / 0.25f);
            float s = saw * 0.8f + n * 0.7f + Mathf.Sin(2 * Mathf.PI * f0 * 2.03f * t) * 0.4f;
            d[i] = (float)System.Math.Tanh(s * 2.6f) * env;
        }
        return d;
    });

    // 빈 캔이 바닥에 부딪는 소리: 서로 어긋난 높은 울림 몇 개 + 짧은 잡음
    internal static AudioClip CanHit() => Synth("can_hit", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.55f)];
        var rng = new System.Random(77);
        float[] f = { 1240f, 2290f, 3510f, 4870f, 6620f };
        float[] k = { 16f, 22f, 30f, 42f, 55f };
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate, s = 0f;
            for (int j = 0; j < f.Length; j++) s += Mathf.Sin(2 * Mathf.PI * f[j] * t) * Mathf.Exp(-k[j] * t) / (j + 1.2f);
            s += ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 90f) * 0.9f;
            // 두 번째 작은 되튐
            float t2 = t - 0.11f;
            if (t2 > 0f) s += Mathf.Sin(2 * Mathf.PI * 2290f * t2) * Mathf.Exp(-40f * t2) * 0.35f;
            d[i] = s;
        }
        return d;
    });

    // 캔이 구르는 소리 (되풀이): 거친 바닥을 긁는 낮은 잡음과 이음매가 닿는 작은 딸깍
    internal static AudioClip CanRollClip() => Synth("can_roll", () =>
    {
        const int rate = 44100;
        var d = new float[rate];
        var rng = new System.Random(91);
        float lp = 0f, prev = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float w = (float)rng.NextDouble() * 2f - 1f;
            float hp = w - prev; prev = w;
            lp = lp * 0.6f + hp * 0.4f;
            float tick = 0f;
            float ph = (t * 9f) % 1f;
            if (ph < 0.02f) tick = Mathf.Sin(2 * Mathf.PI * 2600f * t) * (1f - ph / 0.02f);
            d[i] = lp * (0.55f + 0.25f * Mathf.Sin(t * 2 * Mathf.PI * 9f)) + tick * 0.35f;
        }
        return d;
    });

    // 위층에서 무거운 것을 끄는 소리 (낮은 잡음 + 삐걱)
    internal static AudioClip CeilingDrag() => Synth("ceiling_drag", () =>
    {
        const int rate = 44100;
        float len = 2.1f;
        var d = new float[(int)(rate * len)];
        var rng = new System.Random(5);
        float lp = 0f, lp2 = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float w = (float)rng.NextDouble() * 2f - 1f;
            lp = lp * 0.985f + w * 0.015f;
            lp2 = lp2 * 0.9f + lp * 0.1f;
            float env = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((len - t) / 0.5f) * (0.7f + 0.3f * Mathf.Sin(t * 7.3f));
            float creak = 0f;
            if (t > 0.6f && t < 1.05f) creak = Mathf.Sin(2 * Mathf.PI * (118f + 40f * (t - 0.6f)) * t) * Mathf.Sin(Mathf.PI * (t - 0.6f) / 0.45f) * 0.25f;
            d[i] = lp2 * 14f * env + creak;
        }
        return d;
    });

    // 유리를 손가락 마디로 두드리는 소리 (세 번)
    internal static AudioClip GlassKnockClip() => Synth("glass_knock", () =>
    {
        const int rate = 44100;
        float gap = 0.27f;
        var d = new float[(int)(rate * (gap * 2 + 0.4f))];
        var rng = new System.Random(13);
        for (int k = 0; k < 3; k++)
        {
            int st = (int)(rate * gap * k);
            float a = k == 2 ? 0.8f : 1f;
            for (int i = 0; st + i < d.Length && i < rate * 0.35f; i++)
            {
                float t = i / (float)rate;
                float s = Mathf.Sin(2 * Mathf.PI * 185f * t) * Mathf.Exp(-t * 34f)
                          + 0.45f * Mathf.Sin(2 * Mathf.PI * 1930f * t) * Mathf.Exp(-t * 48f)
                          + 0.25f * Mathf.Sin(2 * Mathf.PI * 3170f * t) * Mathf.Exp(-t * 60f)
                          + ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 140f) * 0.5f;
                d[st + i] += s * a;
            }
        }
        return d;
    });

    // 바로 등 뒤의 숨소리: 들이쉬고(높은 잡음이 차오른다) 내쉬기(낮게 빠진다) 두 번
    internal static AudioClip BreathClip() => Synth("breath", () =>
    {
        const int rate = 44100;
        float cyc = 1.75f;
        var d = new float[(int)(rate * cyc * 2f)];
        var rng = new System.Random(29);
        float bp1 = 0f, bp2 = 0f, lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate, c = t % cyc;
            float w = (float)rng.NextDouble() * 2f - 1f;
            // 들숨: 약한 대역 잡음 (0~0.75s), 내숨: 더 낮고 긴 잡음 (0.85~1.65s)
            bp1 = bp1 * 0.86f + w * 0.14f;
            bp2 = bp2 * 0.55f + (w - bp2) * 0.2f;
            lp = lp * 0.93f + w * 0.07f;
            float inhale = c < 0.75f ? Mathf.Sin(Mathf.PI * c / 0.75f) * Mathf.Clamp01(c / 0.5f) : 0f;
            float exhale = c > 0.85f && c < 1.65f ? Mathf.Sin(Mathf.PI * (c - 0.85f) / 0.8f) : 0f;
            d[i] = (bp1 - bp2 * 0.5f) * inhale * 0.7f + lp * 3.2f * exhale * (t > cyc ? 1.15f : 1f);
        }
        return d;
    });

    // 소리 없이 웃는 숨 (비상벨 grin, 12-12): 다문 이 사이로 숨이 다섯 번 끊어져 새어 나온다 (흐, 흐, 흐…). 점점 약해진다.
    // 숨(대역 잡음)에 콧소리처럼 낮게 울리는 성대 울림을 조금 섞는다. 웃음소리가 크게 나면 우스꽝스러워 낮고 짧게.
    internal static AudioClip GiggleClip() => Synth("giggle", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 1.35f)];
        var rng = new System.Random(71);
        float[] at = { 0.02f, 0.25f, 0.47f, 0.73f, 0.99f }, amp = { 1f, 0.9f, 0.78f, 0.6f, 0.42f };
        float lp1 = 0f, lp2 = 0f, hp = 0f, prev = 0f, ph = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float env = 0f, f0 = 0f;
            for (int k = 0; k < at.Length; k++)
            {
                float u = t - at[k];
                if (u < 0f || u > 0.2f) continue;
                float e = Mathf.Clamp01(u / 0.012f) * Mathf.Exp(-u / 0.055f) * amp[k];
                if (e > env) { env = e; f0 = Mathf.Lerp(205f, 170f, u / 0.2f) * (1f - 0.04f * k); }
            }
            float w = (float)rng.NextDouble() * 2f - 1f;
            lp1 = lp1 * 0.72f + w * 0.28f;          // 숨: 높은 쪽을 깎고
            hp = lp1 - prev; prev = lp1;            // 낮은 쪽도 깎아 '흐' 소리 대역만
            lp2 = lp2 * 0.6f + hp * 0.4f;
            ph += 2f * Mathf.PI * f0 / rate;
            float voice = (Mathf.Sin(ph) + 0.45f * Mathf.Sin(2f * ph) + 0.2f * Mathf.Sin(3f * ph)) * 0.16f;   // 코로 새는 낮은 울림
            d[i] = (lp2 * 2.6f + voice) * env;
        }
        return d;
    });

    // 지나가는 승용차 (되풀이): 낮은 엔진 울림 + 젖은 도로의 타이어 소리
    internal static AudioClip CarHumClip() => Synth("car_hum", () =>
    {
        const int rate = 44100;
        var d = new float[rate * 2];
        var rng = new System.Random(3);
        float lp = 0f, hiss = 0f, prev = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float w = (float)rng.NextDouble() * 2f - 1f;
            lp = lp * 0.97f + w * 0.03f;
            float hp = w - prev; prev = w;
            hiss = hiss * 0.7f + hp * 0.3f;
            float eng = Mathf.Sin(2 * Mathf.PI * 41f * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * 82f * t) * 0.3f + Mathf.Sin(2 * Mathf.PI * 123f * t) * 0.12f;
            d[i] = eng * 0.5f + lp * 6f + hiss * 0.45f;
        }
        // 고리 이음매가 튀지 않게 앞뒤를 겹친다
        int fade = rate / 10;
        for (int i = 0; i < fade; i++)
        {
            float k = i / (float)fade;
            d[i] = d[i] * k + d[d.Length - fade + i] * (1f - k);
        }
        System.Array.Resize(ref d, d.Length - fade);
        return d;
    });

    // 주머니 속 진동: 부웅 — 부웅
    internal static AudioClip PhoneBuzzClip() => Synth("phone_buzz", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 1.15f)];
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            bool on = t < 0.42f || (t > 0.62f && t < 1.04f);
            if (!on) continue;
            float local = t < 0.5f ? t : t - 0.62f;
            float env = Mathf.Clamp01(local / 0.02f) * Mathf.Clamp01((0.42f - local) / 0.03f);
            float w = Mathf.Sin(2 * Mathf.PI * 172f * t);
            float rattle = Mathf.Sign(w) * 0.35f + w * 0.5f + Mathf.Sin(2 * Mathf.PI * 344f * t) * 0.15f;
            d[i] = rattle * env * 0.8f;
        }
        return d;
    });

    // 젖은 손가락으로 유리를 문지르는 소리: 붙었다 미끄러졌다 하며(스틱-슬립) 끼이익
    internal static AudioClip GlassSqueakClip() => Synth("glass_squeak", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.62f)];
        var rng = new System.Random(91);
        float ph = 0f, slip = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Clamp01(t / 0.04f) * Mathf.Clamp01((0.62f - t) / 0.12f);
            float f = Mathf.Lerp(980f, 1320f, t / 0.62f) + Mathf.Sin(t * 37f) * 60f;
            ph += 2 * Mathf.PI * f / rate;
            slip += (38f + Mathf.Sin(t * 9f) * 8f) / rate;
            float pulse = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * slip)), 6f);
            float tone = Mathf.Sin(ph) * 0.6f + Mathf.Sin(ph * 2f) * 0.25f + Mathf.Sin(ph * 3f) * 0.12f;
            float n = (float)rng.NextDouble() * 2f - 1f;
            d[i] = env * (tone * (0.45f + 0.55f * pulse) + n * 0.04f);
        }
        return d;
    });

    // 골판지 안쪽을 손톱으로 긁는 소리
    internal static AudioClip NailScratchClip() => Synth("nail_scratch", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 1.1f)];
        var rng = new System.Random(23);
        float hp = 0f, prev = 0f, bp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float w = (float)rng.NextDouble() * 2f - 1f;
            hp = 0.7f * hp + (w - prev); prev = w;
            bp = 0.55f * bp + 0.45f * hp;
            // 세 번 긁는다, 손톱 끝이 걸렸다 풀리며 드르륵
            float strokes = Mathf.Max(0f, Mathf.Sin(2 * Mathf.PI * 2.7f * t));
            float chatter = 0.55f + 0.45f * Mathf.Sin(2 * Mathf.PI * 31f * t);
            float env = Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((1.1f - t) / 0.2f);
            d[i] = bp * strokes * chatter * env;
        }
        return d;
    });

    // 플라스틱 카드가 바닥 타일을 긁으며 미끄러지는 소리 (줄눈을 넘을 때 덜컥)
    internal static AudioClip TagSlideClip() => Synth("tag_slide", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.55f)];
        var rng = new System.Random(19);
        float lp = 0f, hp = 0f, prev = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float x = (float)(rng.NextDouble() * 2 - 1);
            lp += (x - lp) * 0.35f;
            hp = 0.9f * (hp + lp - prev);
            prev = lp;
            float env = Mathf.Min(1f, t * 30f) * Mathf.Pow(Mathf.Max(0f, 1f - t / 0.55f), 1.3f);
            float chatter = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 38f * t + Mathf.Sin(t * 9f) * 2f);
            float tick = rng.NextDouble() < 0.0015 ? (float)(rng.NextDouble() * 2 - 1) * 0.7f : 0f;
            d[i] = (hp * 0.9f * chatter + tick) * env;
        }
        return d;
    });

    // 작은 모터가 도는 소리 (되풀이): 높은 윙 소리와 기어 떨림
    internal static AudioClip ServoClip() => Synth("servo", () =>
    {
        const int rate = 44100;
        var d = new float[rate];
        var rng = new System.Random(41);
        float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float w = (float)rng.NextDouble() * 2f - 1f;
            lp = lp * 0.8f + w * 0.2f;
            float whine = Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.12f;
            float gear = Mathf.Sin(2f * Mathf.PI * 52f * t) > 0.6f ? 0.5f : 0.2f;
            d[i] = (whine + lp * 0.6f) * gear;
        }
        return d;
    });

    // 영수증 프린터: 한 줄마다 찌익, 짧게 끊어진다 (감열 헤드의 높은 떨림 + 종이 미는 모터). 12-13
    internal static AudioClip ReceiptPrintClip() => Synth("receipt_print", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 1.7f)];
        var rng = new System.Random(57);
        float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate, u = t / 0.105f, f = u - Mathf.Floor(u);
            float line = Mathf.Clamp01(f * 14f) * Mathf.Clamp01((0.78f - f) * 12f);
            lp += ((float)rng.NextDouble() * 2f - 1f - lp) * 0.55f;
            float saw = 2f * (t * 620f - Mathf.Floor(t * 620f)) - 1f, saw2 = 2f * (t * 1243f - Mathf.Floor(t * 1243f)) - 1f;
            d[i] = (saw * 0.22f + saw2 * 0.16f + lp * 0.5f) * line * Mathf.Clamp01((1.7f - t) * 10f);
        }
        return d;
    });

    // ------------------------------------------------------------ 매장·바깥·사람 소리

    // 모니터 스피커의 지직거림: 흰 소음에 탁탁 튀는 소리
    internal static AudioClip StaticClip() => Synth("cctv_static", () =>
    {
        const int rate = 44100;
        int n = rate * 2;
        var d = new float[n];
        var rnd = new System.Random(7);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
            lp += (w - lp) * 0.45f;
            float crack = rnd.NextDouble() < 0.0009 ? (float)(rnd.NextDouble() * 2.0 - 1.0) * 0.9f : 0f;
            d[i] = lp * 0.32f + crack;
        }
        return d;
    }, normalize: false);

    // 냉동고 유리 뚜껑을 미는 소리 (드르륵)
    internal static AudioClip FreezerSlideClip() => Synth("freezer_slide", () =>
    {
        const int rate = 44100;
        int n = (int)(rate * 0.7f);
        var d = new float[n];
        var rng = new System.Random(23);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            lp += ((float)(rng.NextDouble() * 2 - 1) - lp) * 0.25f;
            float rattle = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 38f * i / rate) * Mathf.Sin(2f * Mathf.PI * 7f * i / rate);
            d[i] = lp * rattle * Mathf.Clamp01(t * 12f) * Mathf.Clamp01((1f - t) * 6f) * 0.8f;
        }
        return d;
    }, normalize: false);

    internal static AudioClip BusEngine() => Synth("bus_engine", () =>
    {
        const int rate = 22050;
        int n = rate * 2;
        var d = new float[n];
        var rng = new System.Random(11);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            lp += ((float)(rng.NextDouble() * 2 - 1) - lp) * 0.04f;
            float throb = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 12f * t);
            d[i] = (0.3f * Mathf.Sin(2f * Mathf.PI * 41f * t) + 0.18f * Mathf.Sin(2f * Mathf.PI * 82f * t) + 0.08f * Mathf.Sin(2f * Mathf.PI * 123f * t)) * throb + lp * 0.9f;
        }
        return d;
    }, 22050, normalize: false);

    // 문 닫히는 공기 소리 (치익)
    internal static AudioClip BusDoor() => Synth("bus_door", () =>
    {
        const int rate = 22050;
        int n = (int)(rate * 0.9f);
        var d = new float[n];
        var rng = new System.Random(5);
        float hp = 0f, prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float x = (float)(rng.NextDouble() * 2 - 1);
            hp = 0.85f * (hp + x - prev);
            prev = x;
            float env = Mathf.Min(1f, t * 25f) * Mathf.Pow(1f - t, 1.6f);
            d[i] = hp * env * 0.5f + (t > 0.82f ? Mathf.Sin(2f * Mathf.PI * 70f * t) * (1f - t) * 3f : 0f);
        }
        return d;
    }, 22050, normalize: false);

    // 전자레인지 웅웅 소리 (2초, 120Hz 가 딱 맞아 떨어져서 이어 붙여도 튀지 않는다)
    internal static AudioClip MicrowaveHumClip() => Synth("microwave_hum", () =>
    {
        const int rate = 22050;
        int n = rate * 2;
        var data = new float[n];
        var rng = new System.Random(7);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            data[i] = 0.22f * Mathf.Sin(2f * Mathf.PI * 120f * t) + 0.1f * Mathf.Sin(2f * Mathf.PI * 240f * t)
                    + 0.04f * (float)(rng.NextDouble() * 2.0 - 1.0);
        }
        return data;
    }, 22050, normalize: false);

    // 헛기침: 걸걸한 잡음 두 번
    internal static AudioClip Cough() => Synth("queue_cough", () =>
    {
        const int rate = 22050;
        int n = (int)(rate * 0.62f);
        var data = new float[n];
        var rng = new System.Random(11);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float a = t < 0.22f ? t / 0.22f : (t - 0.22f) / 0.4f;
            float env = t < 0.22f ? Mathf.Sin(a * Mathf.PI) * Mathf.Exp(-a * 1.5f) : t > 0.3f ? Mathf.Sin(Mathf.Clamp01((t - 0.3f) / 0.26f) * Mathf.PI) * 0.75f : 0f;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.18f;   // 낮은 쪽만 남겨 목에서 나는 소리처럼
            data[i] = (lp * 1.6f + 0.25f * Mathf.Sin(2f * Mathf.PI * 140f * t) * lp) * env;
        }
        return data;
    }, 22050, normalize: false);

    // 낮은 '쿵-쿵' 한 번(1.05초, 되풀이). 작은 스피커에서도 들리게 두 배 음을 조금 섞는다
    internal static AudioClip HeartClip() => Synth("heartbeat", () =>
    {
        const int rate = 44100;
        int n = (int)(rate * 1.05f);
        var d = new float[n];
        var rnd = new System.Random(11);
        foreach (var beat in new[] { new Vector2(0f, 1f), new Vector2(0.27f, 0.62f) })
        {
            int s0 = (int)(beat.x * rate);
            float ph = 0f, lp = 0f;
            for (int i = 0; i < (int)(0.24f * rate) && s0 + i < n; i++)
            {
                float t = i / (float)rate;
                ph += 2f * Mathf.PI * Mathf.Lerp(64f, 40f, Mathf.Clamp01(t / 0.12f)) / rate;
                float env = (1f - Mathf.Exp(-t * 380f)) * Mathf.Exp(-t * 21f);
                lp += ((float)(rnd.NextDouble() * 2.0 - 1.0) - lp) * 0.02f;
                d[s0 + i] += beat.y * env * (Mathf.Sin(ph) * 0.8f + Mathf.Sin(ph * 2f) * 0.25f + lp * 1.4f);
            }
        }
        float peak = 0.0001f;
        foreach (var v in d) peak = Mathf.Max(peak, Mathf.Abs(v));
        for (int i = 0; i < n; i++) d[i] *= 0.9f / peak;
        return d;
    }, normalize: false);

    // 손으로 누르는 은색 호출벨: 높은 기본음과 어긋난 배음 둘, 짧은 '딱'
    internal static AudioClip DeskBellClip() => Synth("desk_bell", () =>
    {
        const int rate = 44100;
        int n = (int)(rate * 1.9f);
        var data = new float[n];
        var rng = new System.Random(7);
        const float f = 2093f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float s = Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t * 1.9f)
                    + 0.45f * Mathf.Sin(2 * Mathf.PI * f * 2.32f * t) * Mathf.Exp(-t * 3.4f)
                    + 0.22f * Mathf.Sin(2 * Mathf.PI * f * 4.07f * t) * Mathf.Exp(-t * 7f);
            if (t < 0.006f) s += (float)(rng.NextDouble() * 2 - 1) * (1f - t / 0.006f) * 0.8f;
            data[i] = s * 0.42f * Mathf.Clamp01(t / 0.0015f);
        }
        return data;
    }, normalize: false);

    // 붙잡힐 때: 낮은 쿵과 숨 같은 잡음
    internal static AudioClip CatchHitClip() => Synth("stalker_catch", () =>
    {
        const int rate = 44100;
        int n = (int)(rate * 1.2f);
        var data = new float[n];
        var rng = new System.Random(11);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float thump = Mathf.Sin(2 * Mathf.PI * (44f + 30f * Mathf.Exp(-t * 18f)) * t) * Mathf.Exp(-t * 5f);
            lp += ((float)(rng.NextDouble() * 2 - 1) - lp) * 0.08f;   // 낮게 거른 잡음 (숨)
            float breath = lp * 2.4f * Mathf.Exp(-t * 2.6f) * Mathf.Clamp01(t / 0.04f);
            data[i] = Mathf.Clamp(thump * 0.85f + breath, -1f, 1f);
        }
        return data;
    }, normalize: false);

    // 깜짝 놀라는 순간 (12-15): 낮은 쿵 위에 어긋난 높은 음들이 한꺼번에 긋고 빠르게 사라진다. 짧다
    internal static AudioClip JumpHitClip() => Synth("jump_hit", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 1.1f)];
        var rng = new System.Random(23);
        float[] f = { 587f, 622f, 932f, 988f, 1397f, 1480f };
        float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate, s = 0f;
            float bend = 1f - 0.05f * Mathf.Clamp01(t / 0.5f);
            for (int j = 0; j < f.Length; j++)
            {
                float ph = f[j] * bend * t * (1f + 0.004f * Mathf.Sin(t * (31f + j * 3f)));
                s += (2f * (ph - Mathf.Floor(ph)) - 1f) / (j * 0.35f + 1.4f);
            }
            lp += (((float)rng.NextDouble() * 2f - 1f) - lp) * 0.35f;
            float strings = s * 0.42f * Mathf.Clamp01(t / 0.006f) * Mathf.Exp(-t * 5.5f);
            float thump = Mathf.Sin(2 * Mathf.PI * (52f + 60f * Mathf.Exp(-t * 26f)) * t) * Mathf.Exp(-t * 7f) * 1.1f;
            d[i] = (float)System.Math.Tanh((strings + thump + lp * Mathf.Exp(-t * 38f) * 1.4f) * 1.5f);
        }
        return d;
    });

    // 낡은 차 시동: 모터가 세 번 갸르륵 (0.5초) → 걸리며 부르릉, 거칠게 돈다
    internal static AudioClip CarStartClip() => Synth("car_start", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 3.4f)];
        var rng = new System.Random(29);
        float lp = 0f, ph = 0f, ph2 = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            lp += (((float)rng.NextDouble() * 2f - 1f) - lp) * 0.12f;
            if (t < 0.5f)
            {
                float beat = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Mathf.PI * t / 0.083f));
                ph += (148f + 26f * beat) / rate;
                float saw = 2f * (ph - Mathf.Floor(ph)) - 1f;
                d[i] = (saw * 0.35f + lp * 1.2f) * beat * Mathf.Clamp01(t / 0.02f) * 0.6f;
                continue;
            }
            float u = t - 0.5f;
            float rpm = u < 0.28f ? Mathf.Lerp(38f, 118f, u / 0.28f) : 62f + 56f * Mathf.Exp(-(u - 0.28f) * 2.6f);
            rpm *= 1f + 0.03f * Mathf.Sin(u * 21f);
            ph2 += rpm / rate;
            float w = ph2 - Mathf.Floor(ph2), w2 = ph2 * 0.5f - Mathf.Floor(ph2 * 0.5f);
            float e = Mathf.Exp(-w * 5f) * 1.5f - 0.35f + (w2 < 0.5f ? 0.18f : -0.12f) + Mathf.Sin(2 * Mathf.PI * ph2 * 2f) * 0.3f;
            d[i] = (float)System.Math.Tanh((e * 0.9f + lp * 2.2f * Mathf.Exp(-w * 3f)) * 1.3f) * Mathf.Clamp01((3.4f - t) / 0.4f) * Mathf.Clamp01(u / 0.01f);
        }
        return d;
    });

    // 철문을 어깨로 들이받는 소리: 판이 우르릉 울린다
    internal static AudioClip MetalBangClip() => Synth("metal_bang", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.95f)];
        var rng = new System.Random(31);
        float[] f = { 83f, 141f, 197f, 318f, 471f, 733f, 1090f };
        float[] k = { 6f, 7f, 8.5f, 11f, 14f, 20f, 30f };
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate, s = 0f;
            for (int j = 0; j < f.Length; j++) s += Mathf.Sin(2 * Mathf.PI * f[j] * t + j * 1.7f) * Mathf.Exp(-k[j] * t) / (1f + j * 0.3f);
            float rattle = ((float)rng.NextDouble() * 2f - 1f) * (Mathf.Exp(-t * 85f) * 1.6f + 0.22f * Mathf.Exp(-t * 9f) * Mathf.Max(0f, Mathf.Sin(2 * Mathf.PI * 27f * t)));
            d[i] = (float)System.Math.Tanh((s * 0.8f + rattle) * 1.4f);
        }
        return d;
    });

    // 사람이 높은 데서 떨어져 바닥에 부딪는 소리: 둔한 쿵, 한 박자 늦게 팔다리
    internal static AudioClip BodyFallClip() => Synth("body_fall", () =>
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.9f)];
        var rng = new System.Random(37);
        float[] at = { 0f, 0.055f, 0.13f }, amp = { 1f, 0.55f, 0.32f };
        for (int n = 0; n < at.Length; n++)
        {
            float lp = 0f;
            for (int i = (int)(at[n] * rate); i < d.Length; i++)
            {
                float t = i / (float)rate - at[n];
                lp += (((float)rng.NextDouble() * 2f - 1f) - lp) * 0.09f;
                d[i] += amp[n] * (Mathf.Sin(2 * Mathf.PI * (46f + 70f * Mathf.Exp(-t * 30f)) * t) * Mathf.Exp(-t * 9f) + lp * 3f * Mathf.Exp(-t * 24f));
            }
        }
        for (int i = 0; i < d.Length; i++) d[i] = (float)System.Math.Tanh(d[i] * 1.5f);
        return d;
    });

    // 후루룩: 높아지며 짧게 두세 번 빨아들이는 잡음
    internal static AudioClip Slurp() => Synth("stay_slurp", () =>
    {
        const int rate = 44100;
        var data = new float[(int)(rate * 0.9f)];
        var rng = new System.Random(11);
        float lp = 0f, bp = 0f;
        for (int k = 0; k < 3; k++)
        {
            int start = (int)(rate * (0.05f + k * 0.26f));
            float len = 0.2f - k * 0.03f;
            for (int i = 0; start + i < data.Length && i < rate * len; i++)
            {
                float t = i / (float)rate, u = t / len;
                float n = (float)(rng.NextDouble() * 2 - 1);
                float cut = Mathf.Lerp(0.08f, 0.35f, u);
                lp += (n - lp) * cut;
                bp += (lp - bp) * 0.25f;
                float env = Mathf.Sin(Mathf.PI * u) * (1f - k * 0.2f);
                data[start + i] += (lp - bp) * env * 1.4f + Mathf.Sin(2 * Mathf.PI * (300f + 500f * u) * t) * env * 0.04f;
            }
        }
        return data;
    }, normalize: false);

    // 온수기 물 붓는 소리: 졸졸 흐르는 잡음, 컵이 차며 음이 올라간다
    internal static AudioClip Pour() => Synth("stay_pour", () =>
    {
        const int rate = 44100;
        float len = 2.6f;
        var data = new float[(int)(rate * len)];
        var rng = new System.Random(7);
        float lp = 0f, ph = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate, u = t / len;
            float n = (float)(rng.NextDouble() * 2 - 1);
            lp += (n - lp) * 0.35f;
            ph += 2 * Mathf.PI * (520f + 900f * u + 40f * Mathf.Sin(t * 37f)) / rate;
            float env = Mathf.Clamp01(t * 12f) * Mathf.Clamp01((len - t) * 6f);
            data[i] = (lp * 0.35f + Mathf.Sin(ph) * 0.05f * (0.5f + 0.5f * Mathf.PerlinNoise(t * 30f, 0.3f))) * env;
        }
        return data;
    }, normalize: false);

    // 병·컵을 내려놓는 소리
    internal static AudioClip Clink() => Synth("stay_clink", () =>
    {
        const int rate = 44100;
        var data = new float[(int)(rate * 0.25f)];
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate;
            data[i] = (Mathf.Sin(2 * Mathf.PI * 2300f * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * 3700f * t) * 0.3f) * Mathf.Exp(-t * 32f) * 0.35f;
        }
        return data;
    }, normalize: false);

    // 물건을 내려놓는 '톡' 소리 (put_down 녹음이 없을 때)
    internal static AudioClip PutDownClip() => Synth("put_down", () =>
    {
        const int rate = 44100;
        var data = new float[rate / 8];
        var rng = new System.Random(3);
        float n = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate;
            n = n * 0.82f + ((float)rng.NextDouble() * 2f - 1f) * 0.18f;
            data[i] = Mathf.Clamp((Mathf.Sin(2 * Mathf.PI * 210f * t) * Mathf.Exp(-t * 60f) * 0.45f + n * Mathf.Exp(-t * 110f) * 1.3f) * 0.7f, -1f, 1f);
        }
        return data;
    }, normalize: false);

    // 바람 소리: 낮게 깔린 잡음이 천천히 커졌다 작아진다 (끝과 처음을 겹쳐 이음매 없이 돈다)
    internal static AudioClip WindClip() => Synth("outside_ambience", () =>
    {
        const int rate = 22050, len = rate * 8, fade = rate / 2;
        var raw = new float[len];
        var rng = new System.Random(5);
        float brown = 0, low = 0, peak = 0.0001f;
        for (int i = 0; i < len; i++)
        {
            float white = (float)rng.NextDouble() * 2f - 1f;
            brown = (brown + 0.02f * white) / 1.02f;
            low += (brown - low) * 0.06f;
            float t = i / (float)len;
            float mod = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * (t * 2f + 0.15f * Mathf.Sin(2f * Mathf.PI * t * 3f)));
            raw[i] = low * mod;
            peak = Mathf.Max(peak, Mathf.Abs(raw[i]));
        }
        var data = new float[len - fade];
        for (int i = 0; i < data.Length; i++)
        {
            float v = raw[i];
            if (i < fade) { float k = i / (float)fade; v = raw[i] * k + raw[len - fade + i] * (1f - k); }
            data[i] = v / peak * 0.5f;
        }
        return data;
    }, 22050, normalize: false);

    // 공중전화 벨: 쇠 상자 속 기계식 벨. 망치가 쇠 종 둘을 1초에 20번 번갈아 때린다 (1.15초 울리고 2초 남짓 쉰다, 3.2초 고리).
    // 12-12 사용자: "집 전화기 소리다" — 예전 것은 440+480Hz 전자식 벨이었다. 녹음본(Resources/Sounds/payphone_ring.wav,
    // Tools/portraits/payphone_ring.py 로 만든 같은 소리)이 있으면 그것을 쓴다.
    internal static AudioClip PayphoneRingClip() => Synth("payphone_ring", () =>
    {
        const int rate = 22050;
        var data = new float[(int)(rate * 3.2f)];
        float[] modes = { 1f, 1.594f, 2.136f, 2.296f, 2.653f, 2.918f, 3.156f };
        float[] amps = { 1f, 0.75f, 0.55f, 0.3f, 0.42f, 0.25f, 0.22f };
        float[] decay = { 0.42f, 0.3f, 0.22f, 0.2f, 0.16f, 0.13f, 0.11f };
        var rng = new System.Random(12);
        int strikes = (int)(1.15f * 19.5f);
        for (int k = 0; k < strikes; k++)
        {
            float g = k % 2 == 0 ? 1180f : 1365f;
            bool last = k >= strikes - 2;
            float hit = (0.8f + 0.2f * (float)rng.NextDouble()) * Mathf.Min(1f, (k + 1) / 2.5f);
            int start = (int)(k / 19.5f * rate), n = (int)(rate * (last ? 0.9f : 0.3f));
            for (int i = 0; i < n && start + i < data.Length; i++)
            {
                float t = i / (float)rate, v = 0f;
                for (int m = 0; m < modes.Length; m++) v += amps[m] * Mathf.Sin(2f * Mathf.PI * g * modes[m] * t + m * 1.7f + (k % 2) * 0.9f) * Mathf.Exp(-t / (decay[m] * (last ? 0.8f : 0.28f)));
                v += ((float)rng.NextDouble() * 2f - 1f) * 0.9f * Mathf.Exp(-t / 0.0025f);   // 망치가 닿는 '틱'
                data[start + i] += v * hit * 0.08f;
            }
        }
        return data;
    }, 22050, normalize: false);

    // 둔탁한 소리: 낮은 울림 + 짧은 잡음. knocks 번을 gap 초 간격으로.
    internal static AudioClip Thud(string name, int knocks, float gap, float freq, float noise, float amp) => Synth(name, () =>
    {
        const int rate = 44100;
        float len = gap * (knocks - 1) + 0.28f;
        var data = new float[(int)(rate * len)];
        var rng = new System.Random(name.GetHashCode());
        float lp = 0f;
        for (int k = 0; k < knocks; k++)
        {
            int start = (int)(rate * gap * k);
            float a = amp * (k == knocks - 1 ? 0.8f : 1f);
            for (int i = 0; start + i < data.Length && i < rate * 0.28f; i++)
            {
                float t = i / (float)rate;
                lp = lp * 0.82f + (float)(rng.NextDouble() * 2 - 1) * 0.18f;
                float s = Mathf.Sin(2 * Mathf.PI * freq * t * (1f - t * 0.8f)) * Mathf.Exp(-t * 26f)
                          + lp * noise * 3f * Mathf.Exp(-t * 70f);
                data[start + i] += s * a * 0.6f;
            }
        }
        return data;
    }, normalize: false);

    // 비닐 소리 하나: seed 로 바스락 위치가 정해진다
    internal static AudioClip RustleClip(string name, int seed, float len, int bursts) => Synth(name, () =>
    {
        const int rate = 44100;
        int n = (int)(rate * len);
        var data = new float[n];
        var env = new float[n];
        var rng = new System.Random(seed);
        // 짧게 바스락: 가운데에 몰린 수십 번의 작은 꺾임
        for (int b = 0; b < bursts; b++)
        {
            int at = (int)((rng.NextDouble() + rng.NextDouble()) * 0.5 * n);
            float amp = 0.25f + 0.75f * (float)(rng.NextDouble() * rng.NextDouble());
            int dur = (int)(rate * (0.003 + 0.015 * rng.NextDouble()));
            for (int i = 0; i < dur && at + i < n; i++) env[at + i] += amp * Mathf.Exp(-4f * i / dur);
        }
        float prev = 0f, lp = 0f, peak = 1e-4f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float white = (float)rng.NextDouble() * 2f - 1f;
            float hp = white - prev;   // 높은 소리만
            prev = white;
            lp = lp * 0.35f + hp * 0.65f;
            data[i] = lp * (env[i] + 0.10f * Mathf.Sin(Mathf.PI * t));
            peak = Mathf.Max(peak, Mathf.Abs(data[i]));
        }
        for (int i = 0; i < n; i++)
            data[i] = data[i] / peak * 0.7f * Mathf.Clamp01(i / (rate * 0.008f)) * Mathf.Clamp01((n - i) / (rate * 0.03f));
        return data;
    }, normalize: false);

    // ------------------------------------------------------------ 이름을 부르는 쪽이 정하는 소리 (부르는 쪽이 담아 둔다)

    // 사운드 파일이 없을 때 쓰는 합성음
    internal static AudioClip Tone(string name, float[] notes, float noteLen, bool square)
    {
        const int rate = 44100;
        int per = (int)(rate * noteLen);
        var data = new float[per * notes.Length];
        for (int n = 0; n < notes.Length; n++)
            for (int i = 0; i < per; i++)
            {
                float t = i / (float)rate;
                float s = Mathf.Sin(2 * Mathf.PI * notes[n] * t);
                if (square) s = Mathf.Sign(s) * 0.5f;
                float env = Mathf.Exp(-t * (square ? 2f : 6f));
                data[n * per + i] = s * env * 0.6f;
            }
        var clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 발소리: 신발마다 '쿵' 하는 몸통 소리, 잡음, 딱 소리의 비율을 다르게 섞는다.
    //   plain    부드러운 쿵 (운동화)          shoes    또렷한 똑 + 쿵 (구두, 뚜벅뚜벅)
    //   heels    높고 짧은 딱 (또각또각)       boots    무거운 쿵 + 거친 자갈 소리 (저벅저벅)
    //   slippers 천천히 끌리는 쓱 (질질)
    internal static AudioClip Step(string kind, int seed)
    {
        const int rate = 44100;
        float len = 0.12f, thump = 100f, thumpDecay = 45f, thumpAmp = 0.7f;
        float noiseAmp = 0.8f, noiseDecay = 60f, noiseSmooth = 0.85f, attack = 0f;
        float click = 0f, clickFreq = 0f, clickDecay = 0f;
        switch (kind)
        {
            case "plain": len = 0.10f; thump = 85f; thumpDecay = 40f; thumpAmp = 0.6f; noiseAmp = 0.35f; noiseSmooth = 0.93f; break;
            case "shoes": len = 0.13f; thump = 180f; thumpDecay = 38f; thumpAmp = 0.6f; noiseAmp = 0.5f; noiseDecay = 90f; noiseSmooth = 0.5f; click = 0.5f; clickFreq = 900f; clickDecay = 120f; break;
            case "heels": len = 0.08f; thump = 320f; thumpDecay = 70f; thumpAmp = 0.25f; noiseAmp = 0.45f; noiseDecay = 200f; noiseSmooth = 0.1f; click = 0.8f; clickFreq = 2600f; clickDecay = 90f; break;
            case "boots": len = 0.24f; thump = 70f; thumpDecay = 25f; thumpAmp = 0.8f; noiseAmp = 0.9f; noiseDecay = 16f; noiseSmooth = 0.6f; break;
            case "slippers": len = 0.20f; thump = 0f; thumpAmp = 0f; noiseAmp = 0.7f; noiseDecay = 14f; noiseSmooth = 0.75f; attack = 0.04f; break;
        }
        int n = (int)(rate * len);
        var data = new float[n];
        var rng = new System.Random(seed * 31 + kind.Length);
        float pitch = seed == 1 ? 1f : 0.9f;   // 왼발·오른발을 살짝 다르게
        float noise = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float env = attack > 0 ? Mathf.Min(1f, t / attack) : 1f;
            noise = noise * noiseSmooth + ((float)rng.NextDouble() * 2f - 1f) * (1f - noiseSmooth);
            float grit = kind == "boots" ? (rng.NextDouble() < 0.08 ? 1.8f : 1f) : 1f;   // 저벅저벅: 자갈 밟는 알갱이
            float v = Mathf.Sin(2 * Mathf.PI * thump * pitch * t) * Mathf.Exp(-t * thumpDecay) * thumpAmp
                    + noise * grit * Mathf.Exp(-t * noiseDecay) * noiseAmp * env * 3f;
            if (click > 0) v += Mathf.Sin(2 * Mathf.PI * clickFreq * pitch * t) * Mathf.Exp(-t * clickDecay) * click;
            data[i] = Mathf.Clamp(v * 0.7f, -1f, 1f);
        }
        var clip = AudioClip.Create("step_" + kind + seed, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
