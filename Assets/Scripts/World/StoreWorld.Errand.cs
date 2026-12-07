using System.Collections;
using UnityEngine;

// 손님의 부탁 (PLAN_NEXT 3-3), 3D 쪽.
//  - 전자레인지: 계산대 오른쪽 온수기 위 전자레인지에 불이 들어오고 웅웅거리다 '띵' 한다.
//  - 창고: 순찰 걷기를 그대로 써서 왼쪽 안쪽 창고 문까지 걸어갔다 온다. 문 앞에서 E 로 꺼낸다.
//  - 괴물의 부탁을 들어주고 돌아보면 그 손님이 계산대 안쪽, 점원 바로 옆에 서 있다.
//    잠깐 뒤 형광등이 깜빡이면 원래 자리(계산대 앞)에 서 있다. (수칙 R06B)
// 계산·급여·위험도는 GameController.Request.cs 가 정한다.
public partial class StoreWorld
{
    // 온수기 위 전자레인지 두 대 가운데 계산대 쪽 (StoreGoods.Hotwater 와 같은 자리)
    static readonly Vector3 MicrowaveAt = new Vector3(StoreLayout.HotwaterStation.x - 0.5f, 1.04f, StoreLayout.HotwaterStation.z - 0.04f);
    // 계산대 안쪽, 점원 바로 왼쪽 앞 (계산대 몸체 z -0.2 보다 안쪽)
    public static readonly Vector3 InsideCounterSpot = new Vector3(-0.52f, 0f, -0.42f);
    const float FetchRange = 1.8f;    // 창고 문에서 이만큼 안이면 꺼낼 수 있다
    const float BackRange = 0.7f;     // 계산대 자리로 이만큼 돌아오면 끝
    const float FetchSec = 1.5f;

    Light microwaveLight;
    AudioSource microwaveSource;
    AudioClip microwaveDing;
    bool errandWalking, fetching;
    Vector3 errandPos;
    Quaternion errandRot;

    public bool ErrandWalking { get { return errandWalking; } }
    public bool ErrandFetched { get; private set; }
    public bool Fetching { get { return fetching; } }

    static float FlatDistance(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }

    public bool NearStorage
    {
        get { return errandWalking && walker != null && FlatDistance(walker.transform.position, StoreLayout.StorageDoor) < FetchRange; }
    }

    public bool ErrandBackAtCounter
    {
        get { return errandWalking && ErrandFetched && walker != null && FlatDistance(walker.transform.position, errandPos) < BackRange; }
    }

    // ------------------------------------------------------------ 전자레인지

    public void RunMicrowave(float sec) { StartCoroutine(Microwave(sec)); }

    IEnumerator Microwave(float sec)
    {
        if (microwaveLight == null)
        {
            microwaveLight = new GameObject("MicrowaveLight").AddComponent<Light>();
            microwaveLight.type = LightType.Point;
            microwaveLight.color = new Color(1f, 0.76f, 0.42f);
            microwaveLight.range = 0.9f;
            microwaveLight.shadows = LightShadows.None;
            microwaveLight.transform.position = MicrowaveAt + new Vector3(0f, 0f, 0.32f);
            microwaveSource = new GameObject("MicrowaveSound").AddComponent<AudioSource>();
            microwaveSource.transform.position = MicrowaveAt;
            microwaveSource.clip = Hum();
            microwaveSource.loop = true;
            microwaveSource.spatialBlend = 0.6f;
            microwaveSource.volume = 0.3f;
            microwaveDing = Sound("ding") ?? Tone("microwave_ding", new[] { 1760f, 0f }, 0.45f, false);
        }
        microwaveLight.intensity = 1.6f;
        microwaveLight.enabled = true;
        microwaveSource.Play();
        yield return new WaitForSeconds(sec);
        microwaveSource.Stop();
        microwaveLight.enabled = false;
        if (microwaveDing != null) AudioSource.PlayClipAtPoint(microwaveDing, MicrowaveAt, 0.7f);
    }

    // 전자레인지 웅웅 소리 (2초, 120Hz 가 딱 맞아 떨어져서 이어 붙여도 튀지 않는다)
    static AudioClip Hum()
    {
        var rec = Recorded("microwave_hum");
        if (rec != null) return rec;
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
        var clip = AudioClip.Create("microwave_hum", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // ------------------------------------------------------------ 창고 왕복 (순찰 걷기를 그대로 쓴다)

    public void BeginErrandWalk()
    {
        var main = Camera.main;
        if (main == null) return;
        errandPos = main.transform.position;
        errandRot = main.transform.rotation;
        var look = main.GetComponent<CounterCamera>();
        if (look != null) look.enabled = false;
        EnsureWalker(main);
        walker.enabled = true;
        patrolYaw = main.transform.eulerAngles.y;
        patrolPitch = 0;
        fallSpeed = walked = 0;
        aimLabel = null;
        ErrandFetched = fetching = false;
        errandWalking = patrolling = patrolInput = true;
    }

    public void EndErrandWalk()
    {
        if (!errandWalking) return;
        errandWalking = patrolling = fetching = false;
        aimLabel = null;
        if (walker != null) walker.enabled = false;
        var main = Camera.main;
        if (main != null)
        {
            main.transform.SetPositionAndRotation(errandPos, errandRot);
            var look = main.GetComponent<CounterCamera>();
            if (look != null) look.enabled = true;
        }
        if (clerk != null) clerk.position = new Vector3(errandPos.x, 0, errandPos.z);
        SetSpeed(clerk, 0f);
    }

    // 창고 문 앞에서 E: 문을 열고 잠깐 뒤져서 꺼낸다
    public void TryFetch()
    {
        if (!errandWalking || ErrandFetched || fetching || !NearStorage) return;
        StartCoroutine(Fetch());
    }

    IEnumerator Fetch()
    {
        fetching = true;
        Vector3 pos = Vector3.zero;
        Quaternion rot = Quaternion.identity;
        GameObject dark = null;
        if (storageDoor != null)
        {
            pos = storageDoor.position;
            rot = storageDoor.rotation;
            storageDoor.RotateAround(pos + new Vector3(0, 0, 0.5f), Vector3.up, -70f);
            // 문 안쪽은 불 꺼진 창고 (순찰의 '열린 창고 문'과 같이)
            dark = Part(PrimitiveType.Quad, storeRoot, new Vector3(-StoreLayout.HalfWidth + 0.01f, pos.y, pos.z), new Vector3(1.0f, 2.1f, 1f), itemMaterial, Color.black);
            dark.transform.rotation = Quaternion.Euler(0, -90f, 0);
            if (fridgeDoor != null) AudioSource.PlayClipAtPoint(fridgeDoor, pos, 0.5f);
        }
        yield return new WaitForSeconds(FetchSec);
        if (dark != null) Destroy(dark);
        if (storageDoor != null)
        {
            storageDoor.SetPositionAndRotation(pos, rot);
            if (putDown != null) AudioSource.PlayClipAtPoint(putDown, pos, 0.4f);
        }
        fetching = false;
        ErrandFetched = true;
    }

    // ------------------------------------------------------------ 괴물: 돌아보면 계산대 안쪽에

    // 지금 계산대 손님을 계산대 안쪽 바로 옆에 세운다. hold 초 뒤 형광등이 깜빡이면 제자리로.
    public bool PeekInsideCounter(float hold)
    {
        if (customer == null) return false;
        StartCoroutine(InsidePeek(customer.transform, hold));
        return true;
    }

    IEnumerator InsidePeek(Transform t, float hold)
    {
        var pos = t.position;
        var rot = t.rotation;
        var cam = Camera.main != null ? Camera.main.transform : null;
        var body = t.GetComponentInChildren<ProceduralWalk>();
        var oldLook = body != null ? body.lookAt : null;
        t.position = InsideCounterSpot;
        // 바로 뒤 계산대 등이 0.7m 앞의 얼굴·옷을 하얗게 띄워 목 이음매까지 드러났다 (PLAN_POLISH 2-5): 엿보는 동안만 낮춘다.
        // 계산대 등은 lights[0] 이라 끝의 SetLights(1f) 가 원래 세기로 되돌린다
        float keep = counterLight != null ? counterLight.intensity : 0f;
        if (counterLight != null) counterLight.intensity = keep * 0.35f;
        if (cam != null)
        {
            var to = cam.position - InsideCounterSpot;
            to.y = 0;
            if (to.sqrMagnitude > 0.001f) t.rotation = Quaternion.LookRotation(to);
            if (body != null) body.lookAt = cam.position;
        }
        yield return new WaitForSeconds(hold);
        SetLights(0.03f);
        yield return new WaitForSeconds(0.14f);
        if (t != null)
        {
            t.SetPositionAndRotation(pos, rot);
            if (body != null) body.lookAt = oldLook;
        }
        yield return new WaitForSeconds(0.08f);
        if (!blackout) SetLights(1f);
    }
}
