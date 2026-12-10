using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// 순찰 앞의 계산대 장면 (12-10 사용자: "순찰에 개연성을. 지금은 갑자기 돌아야 하는 것 같다").
// 포스기가 '삐빅' 하고 점검 알림을 띄운다: 모니터의 시계 자리가 CHECK 와 시각으로 번갈아 깜빡인다.
// 늦은 날에는 알림과 함께 이유가 하나 더 붙는다: CCTV 한 칸이 지직거리거나, 매장 안쪽·바깥에서 툭 소리가 난다.
// 글은 GameController.PatrolLead.cs 가 띄운다.
public partial class StoreWorld
{
    public const int LeadPos = 0, LeadCctv = 1, LeadThudInside = 2, LeadThudOutside = 3;

    float posAlertUntil = -1f;   // 이때까지 포스기 시계가 CHECK 로 깜빡인다 (UpdatePosScreen)
    static AudioClip posAlert;

    public void PatrolCall(int cue)
    {
        posAlertUntil = Time.time + 9f;
        if (posAlert == null) posAlert = Recorded("pos_alert") ?? Tone("pos_alert", new[] { 1568f, 0f, 1568f, 0f }, 0.075f, true);
        if (posTime != null) PlayAt(posAlert, posTime.transform.position, 0.55f);
        if (cue == LeadCctv) StartCoroutine(LeadCctvGlitch());
        else if (cue == LeadThudInside) StartCoroutine(LeadThud(new Vector3(StoreLayout.LeftAisleX + 0.6f, 0.4f, 6.8f)));
        else if (cue == LeadThudOutside) StartCoroutine(LeadThud(StoreLayout.DoorOutside + new Vector3(3.2f, 0.3f, 1.2f)));
    }

    // 알림을 받고 계산대를 떠나면 깜빡임도 그친다
    public void PatrolCallEnd() { posAlertUntil = -1f; }

    // 포스기 화면 위쪽(로고 자리)에 덮는 빨간 CHECK 띠. 시계 자리는 계산대 정면에서 반응 화면의 단추에 가려 안 보여서(봇 12-10)
    // 화면 위쪽에도 크게 띄운다. 시계와 같이 0.5초마다 깜빡인다
    GameObject posAlertBand;

    void SetupPosAlert(Transform screen, float w, float h, Font font)
    {
        posAlertBand = new GameObject("Register_AlertBand");
        posAlertBand.transform.SetParent(screen, false);
        posAlertBand.transform.localPosition = new Vector3(0, h * 0.17f, -0.0157f);
        posAlertBand.transform.localRotation = Quaternion.identity;
        var back = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(back.GetComponent<Collider>());
        back.name = "Register_AlertBack";
        back.transform.SetParent(posAlertBand.transform, false);
        back.transform.localScale = new Vector3(w * 0.96f, h * 0.44f, 1f);
        var r = back.GetComponent<Renderer>();
        r.sharedMaterial = itemMaterial;
        r.shadowCastingMode = ShadowCastingMode.Off;
        var block = new MaterialPropertyBlock();
        var c = new Color(0.32f, 0.03f, 0.02f);
        block.SetColor("_BaseColor", c);
        block.SetColor("_Color", c);
        r.SetPropertyBlock(block);
        var go = new GameObject("Register_AlertText");
        go.transform.SetParent(posAlertBand.transform, false);
        go.transform.localPosition = new Vector3(0, 0, -0.0004f);
        var tm = go.AddComponent<TextMesh>();
        tm.font = font;
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        tm.fontSize = 64;
        tm.characterSize = 0.0095f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(1f, 0.62f, 0.55f);
        tm.text = "CHECK";
        posAlertBand.SetActive(false);
    }

    // 포스기 시계 자리: 알림 중에는 0.5초마다 CHECK ↔ 시각
    bool PosAlertShowing { get { return Time.time < posAlertUntil && Mathf.Repeat(Time.time, 1f) < 0.5f; } }

    IEnumerator LeadCctvGlitch()
    {
        yield return new WaitForSeconds(1.1f);
        if (cctvMonitor == null) yield break;
        var hiss = ScareSound(cctvMonitor.bounds.center, StaticClip(), 0.3f, 0.5f, 7f, true);
        yield return CctvStatic(0.45f, hiss);
        yield return new WaitForSeconds(0.35f);
        yield return CctvStatic(0.25f, hiss);
        if (hiss != null) Destroy(hiss.gameObject);
    }

    IEnumerator LeadThud(Vector3 at)
    {
        yield return new WaitForSeconds(1.3f);
        if (goodsThud == null) goodsThud = Thud("goods_thud", 1, 0.3f, 120f, 1.5f, 1f);
        PlayAt(goodsThud, at, 0.9f);
    }
}
