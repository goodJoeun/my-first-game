using UnityEngine;

// 마지막 소리에 거는 리미터 (12-16 재평가 녹음: 83분에 0.999 를 넘는 샘플 1050개, 네 군데가 찢어졌다 —
// 비상벨 뼈 꺾임, 다가오는 것이 등 뒤에, 바깥 셔터, 시동 거는 차). 효과음이 겹칠 때 합이 1 을 넘었다.
// AudioListener 가 붙은 물체에 붙인다 (StoreWorld.SetupLimiter): 리스너의 필터는 믹서를 지난 전체 소리에 걸린다.
//  - 전체를 Makeup(+3dB) 키운다: 바탕 중앙값이 −35dB 로 작아 플레이어가 볼륨을 올리게 되고, 그러면 찢어지는 곳이 더 거슬렸다.
//  - 봉우리가 Ceiling 을 넘으면 그 샘플에서 바로 줄이고(넘지 않게), Release 초에 걸쳐 돌아온다.
public class MasterLimiter : MonoBehaviour
{
    const float Makeup = 1.41f, Ceiling = 0.89f, Release = 0.35f;
    float gain = 1f, rel;

    void Awake()
    {
        int sr = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
        rel = 1f - Mathf.Exp(-1f / (Release * sr));
    }

    void OnAudioFilterRead(float[] data, int channels)
    {
        float g = gain;
        for (int i = 0; i + channels <= data.Length; i += channels)
        {
            float p = 0f;
            for (int c = 0; c < channels; c++) { float a = data[i + c]; if (a < 0f) a = -a; if (a > p) p = a; }
            p *= Makeup;
            float want = p * g > Ceiling ? Ceiling / p : 1f;
            if (want < g) g = want; else g += (1f - g) * rel;
            float k = Makeup * g;
            for (int c = 0; c < channels; c++) data[i + c] *= k;
        }
        gain = g;
    }
}
