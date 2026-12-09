using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 대기 줄 (PLAN_NEXT 3-4). 앞 손님을 보고 있는 동안 다음 손님이 들어와 그 뒤(QueueSpot)에 선다.
//  - 줄 선 손님은 다음 이벤트의 손님이다. 차례가 되면(BeginEvent) 새로 만들지 않고 그 손님이 계산대로 걸어온다.
//  - 발자국은 손님마다 따로: 줄 선 손님 것은 계산대 앞에 설 때까지 흐리게 둔다 (앞 손님 것과 섞여 헷갈리지 않게).
//    차례가 되면 진하게 바뀌고, 앞 손님 것은 지운다.
//  - 오래 기다리면 헛기침하고 발을 구른다. 사람 손님은 더 오래 끌면 물건을 바닥에 두고 나간다 (GameController.Queue.cs).
// 사람과 괴물은 같은 규칙으로 줄을 선다. 줄 선 모습도 판별 단서는 아니다 (발밑·CCTV 를 미리 볼 수 있을 뿐).
public partial class StoreWorld
{
    // 계산대 손님(z 0.98) 바로 뒤, 가운데 통로 입구 조금 오른쪽. 나가는 손님이 왼쪽으로 지나갈 수 있다.
    public static readonly Vector3 QueueSpot = new Vector3(0.78f, 0f, 2.25f);
    const float FaintPrint = 0.3f;   // 줄 선 손님 발자국의 진하기

    GameObject queued;
    EventData queuedEvent;
    List<Goods> queuedGoods;
    readonly List<GameObject> queuedPrints = new List<GameObject>();
    static AudioClip coughClip;
    MaterialPropertyBlock faintBlock;

    public bool HasQueue { get { return queued != null; } }
    public bool QueueReady { get; private set; }     // 줄에 섰다
    public float QueueSince { get; private set; }    // 줄에 선 시각 (Time.time)

    // 다음 손님을 줄 세운다 (앞 손님이 계산대 앞에 서 있을 때)
    public void QueueNext(EventData e)
    {
        if (queued != null || customer == null || e == null) return;
        queuedEvent = e;
        queued = BuildCustomer(e);
        var t = queued.transform;
        paces[t] = PaceOf(e);
        habits[t] = HabitOf(e);
        if (RunsIn(e)) runners.Add(t);
        walkerSteps[t] = HasFx(e, "no_footsteps") ? "none" : StepRole(e);
        QueueReady = false;
        StartCoroutine(Enter(e, queued, true));
    }

    // BeginEvent: 줄 선 손님의 차례면 그 손님을 계산대 손님으로 올린다
    bool PromoteQueued(EventData e)
    {
        if (queued == null || queuedEvent == null || e == null || queuedEvent.id != e.id) return false;
        ClearCustomer();       // 앞 손님이 계산대에 두고 간 물건도 치운다 (줄 선 손님이 든 물건은 손에 있다)
        ClearFootprints();     // 앞 손님 발자국
        customer = queued;
        queued = null;
        queuedEvent = null;
        foreach (var p in queuedPrints) if (p != null) { Faint(p, false); footprints.Add(p); }
        queuedPrints.Clear();
        var goods = queuedGoods;
        queuedGoods = null;
        CustomerArrived = false;
        flicker = false;
        sway = HasFx(e, "light_sway");
        if (HasFx(e, "clock_stop")) { SetClock(null); clockStopped = true; }
        if (QueueReady) StartCoroutine(StepUp(e, customer, goods ?? new List<Goods>()));
        // 줄에 서기 전이면 Enter 가 그대로 계산대까지 데려온다
        QueueReady = false;
        BeginLurk();
        return true;
    }

    // 줄에서 계산대로 한 걸음
    IEnumerator StepUp(EventData e, GameObject c, List<Goods> goods)
    {
        yield return new WaitForSeconds(Random.Range(0.3f, 0.7f));
        if (Gone(c)) yield break;
        var prints = HasFx(e, "no_footprints") ? null : StartCoroutine(LeaveFootprints(c.transform, HasFx(e, "reversed_footprints")));
        yield return Walk(c.transform, counterSpot.position, Pace(c.transform) * 0.9f, false);
        if (prints != null) StopCoroutine(prints);
        if (Gone(c)) yield break;
        yield return FaceSlow(c.transform, counterSpot.position + counterSpot.forward);
        if (Gone(c)) yield break;
        var body = c.GetComponentInChildren<ProceduralWalk>();
        if (goods.Count > 0) yield return PutDown(c, goods);
        else if (body == null || !body.HasHands) ShowItems(e.items);
        if (Gone(c)) yield break;
        yield return SetPropDown(c);   // StoreWorld.Props.cs
        if (Gone(c)) yield break;
        var eye = Camera.main;
        if (body != null && eye != null) body.lookAt = eye.transform.position;
        CustomerArrived = true;
    }

    void ClearQueue()
    {
        if (queued != null) Destroy(queued);
        queued = null;
        queuedEvent = null;
        queuedGoods = null;
        QueueReady = false;
        foreach (var p in queuedPrints) if (p != null) Destroy(p);
        queuedPrints.Clear();
    }

    // 발자국 하나를 그 손님 몫으로 (줄 선 손님 것은 흐리게 따로 모은다)
    void AddPrint(Transform owner, GameObject print)
    {
        if (queued != null && owner == queued.transform)
        {
            Faint(print, true);
            queuedPrints.Add(print);
        }
        else
        {
            footprints.Add(print);
            if (print != null) print.AddComponent<PrintDry>();   // 시간이 지나면 마르며 옅어진다
        }
    }

    void Faint(GameObject print, bool on)
    {
        var r = print != null ? print.GetComponent<MeshRenderer>() : null;
        if (r == null) return;
        var dry = print.GetComponent<PrintDry>();
        if (dry != null) dry.enabled = !on;
        if (!on) { r.SetPropertyBlock(null); return; }
        if (faintBlock == null) faintBlock = new MaterialPropertyBlock();
        var c = r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor") ? r.sharedMaterial.GetColor("_BaseColor") : Color.black;
        c.a *= FaintPrint;
        faintBlock.SetColor("_BaseColor", c);
        r.SetPropertyBlock(faintBlock);
    }

    // ------------------------------------------------------------ 재촉하기

    // 헛기침하고 발을 구른다 (no_footsteps 손님은 발소리가 없다)
    public void QueueFidget()
    {
        if (queued == null) return;
        if (coughClip == null) coughClip = Cough();
        Mix.At(coughClip, queued.transform.position + Vector3.up * 1.5f, 0.55f);
        StartCoroutine(Stomp(queued.transform));
    }

    IEnumerator Stomp(Transform t)
    {
        yield return new WaitForSeconds(0.7f);
        for (int i = 0; i < 4 && t != null; i++)
        {
            PlayStep(t, i % 2 == 0);
            yield return new WaitForSeconds(0.32f);
        }
    }

    // 헛기침: 걸걸한 잡음 두 번
    static AudioClip Cough()
    {
        var rec = Recorded("queue_cough");
        if (rec != null) return rec;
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
        var clip = AudioClip.Create("queue_cough", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 사람 손님: 기다리다 지쳐 물건을 바닥에 내려놓고 나간다
    public void QueueGiveUp()
    {
        if (queued == null) return;
        var c = queued;
        var goods = queuedGoods;
        queued = null;
        queuedEvent = null;
        queuedGoods = null;
        QueueReady = false;
        foreach (var p in queuedPrints) if (p != null) footprints.Add(p);   // 흐린 채로 남았다가 다음 손님 때 지운다
        queuedPrints.Clear();
        if (goods != null)
            for (int i = 0; i < goods.Count; i++)
            {
                var g = goods[i];
                if (g == null || g.t == null) continue;
                g.t.SetParent(null, true);
                g.t.position = c.transform.position + new Vector3(-0.18f + 0.16f * (i % 3), 0.002f, 0.25f + 0.12f * (i / 3));
                g.t.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
                spawned.Add(g.t.gameObject);   // 다음 손님 때 치운다
            }
        StartCoroutine(GiveUp(c));
    }

    IEnumerator GiveUp(GameObject c)
    {
        leavers.Add(c);
        var body = c.GetComponentInChildren<ProceduralWalk>();
        if (body != null) body.lookAt = null;
        yield return new WaitForSeconds(0.6f);
        if (c == null) yield break;
        yield return FaceSlow(c.transform, doorOutside.position);
        if (c == null) yield break;
        var exit = ExitRoute();
        float speed = Pace(c.transform) * 1.05f;
        yield return Walk(c.transform, doorOutside.position, speed, false, exit.Count > 0 ? exit[0] : (Vector3?)null);
        for (int i = 0; i < exit.Count; i++)
        {
            if (c == null) yield break;
            yield return Walk(c.transform, exit[i], speed, false, i + 1 < exit.Count ? exit[i + 1] : (Vector3?)null);
        }
        leavers.Remove(c);
        if (c != null) Destroy(c);
    }
}

// 젖은 발자국이 마른다: 찍히고 12초 뒤부터 50초에 걸쳐 0.55배까지 옅어진다 (다 사라지지는 않는다 — 판별 단서).
public class PrintDry : MonoBehaviour
{
    float born, shown = 1f;
    MeshRenderer r;
    MaterialPropertyBlock block;

    void Awake() { born = Time.time; r = GetComponent<MeshRenderer>(); }
    void OnEnable() { shown = 1f; }   // 흐림(Faint)이 풀리면 재질 값으로 돌아가 있다

    void Update()
    {
        float k = Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(12f, 62f, Time.time - born));
        if (r == null || r.sharedMaterial == null || Mathf.Abs(k - shown) < 0.01f) return;
        shown = k;
        if (block == null) block = new MaterialPropertyBlock();
        var c = r.sharedMaterial.HasProperty("_BaseColor") ? r.sharedMaterial.GetColor("_BaseColor") : Color.black;
        c.a *= k;
        block.SetColor("_BaseColor", c);
        r.SetPropertyBlock(block);
    }
}
