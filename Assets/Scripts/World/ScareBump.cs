using UnityEngine;

// 놀람용 물건(쏟아진 상품)이 부딪힐 때 소리 (StoreWorld.Frights.cs). 세게 부딪힐수록 크게, 너무 잦지 않게.
public class ScareBump : MonoBehaviour
{
    public AudioClip clip;
    public float volume = 0.8f;
    float last = -1f;

    void OnCollisionEnter(Collision c)
    {
        if (clip == null) return;
        float v = c.relativeVelocity.magnitude;
        if (v < 0.4f || Time.time - last < 0.09f) return;
        last = Time.time;
        var go = new GameObject("Scare_Bump");
        go.transform.position = transform.position;
        var s = Mix.Route(go.AddComponent<AudioSource>(), Mix.Kind.Sfx);
        s.clip = clip;
        s.volume = volume * Mathf.Clamp01(v / 2.6f);
        s.pitch = Random.Range(0.9f, 1.12f);
        s.spatialBlend = 1f;
        s.minDistance = 1.2f;
        s.maxDistance = 18f;
        s.rolloffMode = AudioRolloffMode.Logarithmic;
        s.dopplerLevel = 0f;
        s.Play();
        Destroy(go, clip.length / 0.88f + 0.1f);
    }
}
