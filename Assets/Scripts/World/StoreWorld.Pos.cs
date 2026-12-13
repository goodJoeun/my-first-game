using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static SynthClips;

// 바코드 찍기: 손님이 계산대에 내려놓은 물건을 눌러 스캐너에 대고(삑) 점원 쪽으로 옮겨 둔다.
// 무엇을 얼마에 찍었는지(포스기 화면)는 GameController 가 맡고, 여기는 보이는 것과 소리만 맡는다.
public partial class StoreWorld
{
    static readonly Vector3 ScannerAt = new Vector3(0.54f, 1.03f, 0.10f);   // 계산대 위 바코드 스캐너 (StoreDevices.Scanner)
    AudioClip scanBeep;
    int scannedCount;   // 이번 손님에게서 찍어 옮겨 둔 수 (놓는 자리)

    TextMesh posTime;   // 계산대 포스기 모니터의 시계 (그림에 박힌 03:00 을 덮는다)

    // 포스기 모니터 아래쪽 시계 자리를 덮고 실제 시각을 띄운다 (수칙 R04B: 포스기 시계 ≠ 벽시계)
    void SetupPosScreen()
    {
        var screen = GameObject.Find("Register_ScreenGroup");
        if (screen == null) return;
        var t = screen.transform;
        const float w = 0.332f, h = 0.226f;
        var back = FlatQuad("Register_ClockBack", t, itemMaterial);
        back.transform.localPosition = new Vector3(0, -h * 0.41f, -0.0157f);
        back.transform.localRotation = Quaternion.identity;
        back.transform.localScale = new Vector3(w * 0.96f, h * 0.17f, 1f);
        var r = back.GetComponent<Renderer>();
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", new Color(0.02f, 0.025f, 0.03f));
        block.SetColor("_Color", new Color(0.02f, 0.025f, 0.03f));
        r.SetPropertyBlock(block);

        var go = new GameObject("Register_Clock");
        go.transform.SetParent(t, false);
        go.transform.localPosition = new Vector3(0, -h * 0.41f, -0.0160f);
        go.transform.localRotation = Quaternion.identity;
        posTime = go.AddComponent<TextMesh>();
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        posTime.font = font;
        go.GetComponent<MeshRenderer>().sharedMaterial = TextMaterial(font);
        posTime.fontSize = 64;
        posTime.characterSize = 0.0042f;
        posTime.anchor = TextAnchor.MiddleCenter;
        posTime.alignment = TextAlignment.Center;
        posTime.color = new Color(0.98f, 0.82f, 0.32f);
        posTime.text = "00:00";
        SetupPosAlert(t, w, h, font);   // 순찰 점검 알림 띠 (StoreWorld.PatrolLead.cs)
    }

    // 앞에 사람이나 물건이 있으면 가려지는 글자 재질. 기본 글꼴 재질은 포스기 뒤에 선 손님 얼굴 위로 시계가 비쳤다
    readonly Dictionary<Font, Material> textMaterials = new Dictionary<Font, Material>();

    Material TextMaterial(Font font)
    {
        if (font == null || font.material == null) return null;
        Material m;
        if (textMaterials.TryGetValue(font, out m) && m != null) return m;
        var shader = Resources.Load<Shader>("Shaders/WorldText");
        if (shader == null) return font.material;
        if (textMaterials.Count == 0) Font.textureRebuilt += TextTextureRebuilt;
        m = new Material(shader) { name = "WorldText", mainTexture = font.material.mainTexture };
        textMaterials[font] = m;
        return m;
    }

    void TextTextureRebuilt(Font font)
    {
        Material m;
        if (this == null) { Font.textureRebuilt -= TextTextureRebuilt; return; }
        if (font != null && textMaterials.TryGetValue(font, out m) && m != null) m.mainTexture = font.material.mainTexture;
    }

    // 포스기 시계가 벽시계보다 앞선 분 (보통 0, clock_off 손님이 있는 동안만 다르다)
    [System.NonSerialized] public int posClockOffset;

    // 포스기 시각 (시:분). 벽시계는 실제 시간 1초에 1초씩 가고, 포스기는 posClockOffset 만큼 앞선다.
    public string PosClockText { get { return MinutesText(CurrentClockMinutes() + posClockOffset); } }

    static string MinutesText(float minutes)
    {
        int t = ((int)minutes % 1440 + 1440) % 1440;
        return (t / 60).ToString("00") + ":" + (t % 60).ToString("00");
    }

    void UpdatePosScreen()
    {
        if (posTime == null) return;
        bool alert = PosAlertShowing;   // 순찰 점검 알림 (StoreWorld.PatrolLead.cs)
        string s = alert ? "CHECK" : PosClockText;
        if (posTime.text != s) { posTime.text = s; posTime.color = alert ? new Color(1f, 0.36f, 0.3f) : new Color(0.98f, 0.82f, 0.32f); }
        if (posAlertBand != null && posAlertBand.activeSelf != alert) posAlertBand.SetActive(alert);
    }

    public struct CounterItem { public string id, name; public bool scanned, extra, fetched; }   // extra: 행사로 하나 더 가져온 것, fetched: 창고에서 꺼내 온 것

    public int CounterCount { get { return onCounter.Count; } }

    public CounterItem CounterAt(int i)
    {
        var g = onCounter[i];
        return new CounterItem { id = g.id, name = g.name, scanned = g.scanned, extra = g.extra, fetched = g.fetched };
    }

    // 아직 찍지 않은 물건 수 (손님이 아직 내려놓는 중이면 손에 든 것은 세지 않는다)
    public int Unscanned
    {
        get
        {
            int n = 0;
            foreach (var g in onCounter) if (g.t != null && !g.scanned) n++;
            return n;
        }
    }

    // 손님이 물건을 다 내려놓았는지 (내려놓는 중에는 찍을 수 없다)
    public bool CounterReady { get { return CustomerArrived; } }

    // 화면 좌표(GUI: 왼쪽 위가 원점, 픽셀)에 있는 계산대 위 물건. 찍은 것은 고르지 않는다. 없으면 -1.
    public int PickCounterItem(Vector2 guiPx, out Rect guiRect)
    {
        guiRect = new Rect();
        var cam = Camera.main;
        if (cam == null || !CounterReady) return -1;
        int best = -1;
        float bestD = float.MaxValue;
        for (int i = 0; i < onCounter.Count; i++)
        {
            var g = onCounter[i];
            if (g.t == null || g.scanned) continue;
            Rect r;
            if (!ScreenRect(cam, g.t, out r)) continue;
            var pad = new Rect(r.x - 8, r.y - 8, r.width + 16, r.height + 16);   // 작은 물건도 누르기 쉽게
            if (!pad.Contains(guiPx)) continue;
            float d = (r.center - guiPx).sqrMagnitude;
            if (d < bestD) { bestD = d; best = i; guiRect = r; }
        }
        return best;
    }

    // 물건이 화면에서 차지하는 사각형 (GUI 좌표). 카메라 뒤에 있으면 false.
    static bool ScreenRect(Camera cam, Transform t, out Rect rect)
    {
        rect = new Rect();
        var rs = t.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return false;
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int k = 0; k < 8; k++)
        {
            var c = b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
            var s = cam.WorldToScreenPoint(c);
            if (s.z <= 0.01f) return false;
            float gy = Screen.height - s.y;
            x0 = Mathf.Min(x0, s.x); x1 = Mathf.Max(x1, s.x);
            y0 = Mathf.Min(y0, gy); y1 = Mathf.Max(y1, gy);
        }
        rect = Rect.MinMaxRect(x0, y0, x1, y1);
        return true;
    }

    // 찍는다: 스캐너에 대고 삑(beeps 번), 점원 쪽 빈자리로 옮긴다.
    // 바코드 없이 포스기만 삑 (교통카드 충전)
    public void ScanBeep()
    {
        if (scanBeep == null) scanBeep = Sound("beep") ?? Tone("scan_beep", new[] { 2350f }, 0.075f, true);
        if (scanBeep != null) audioSource.PlayOneShot(scanBeep, 0.32f);
    }

    public void ScanItem(int i, int beeps)
    {
        if (i < 0 || i >= onCounter.Count) return;
        var g = onCounter[i];
        if (g.t == null || g.scanned) return;
        g.scanned = true;
        StartCoroutine(ScanMove(g, scannedCount++, beeps));
    }

    IEnumerator ScanMove(Goods g, int k, int beeps)
    {
        var t = g.t;
        if (scanBeep == null) scanBeep = Sound("beep") ?? Tone("scan_beep", new[] { 2350f }, 0.075f, true);
        Vector3 from = t.position, over = ScannerAt + Vector3.up * g.h * 0.5f;
        // 찍은 물건은 손님 쪽으로 밀어 둔다 (빈자리는 StoreWorld.CounterSpace.cs).
        // 12-12 (사용자: "계산하고 나서는 물건이 손님 쪽에 가깝게. 지금은 너무 알바 쪽에 가깝다"): 예전에는 z -0.10·-0.22 로 점원 앞에 쌓였다
        var slot = ScanSpot(g, k);
        Quaternion r0 = t.rotation, r1 = Quaternion.Euler(0, g.yaw, 0);
        for (float s = 0f, dur = 0.22f; s < dur; s += Time.deltaTime)
        {
            if (t == null) yield break;
            float f = Mathf.SmoothStep(0, 1, s / dur);
            t.position = Vector3.Lerp(from, over, f) + Vector3.up * Mathf.Sin(f * Mathf.PI) * 0.06f;
            t.rotation = Quaternion.Slerp(r0, r1, f);
            yield return null;
        }
        for (int b = 0; b < Mathf.Max(1, beeps); b++)
        {
            if (scanBeep != null) audioSource.PlayOneShot(scanBeep, 0.32f);
            yield return new WaitForSeconds(0.13f);
        }
        if (t == null) yield break;
        from = t.position;
        for (float s = 0f, dur = 0.2f; s < dur; s += Time.deltaTime)
        {
            if (t == null) yield break;
            float f = Mathf.SmoothStep(0, 1, s / dur);
            t.position = Vector3.Lerp(from, slot, f) + Vector3.up * Mathf.Sin(f * Mathf.PI) * 0.09f;
            yield return null;
        }
        if (t != null) t.position = slot;
        Knock(slot, 0.25f);
    }

    // 행사 상품 하나를 더 가져왔다: 계산대 손님 쪽 빈자리에 놓는다 (찍지 않은 채로)
    public void AddCounterItem(string id, string name, bool fetched = false)
    {
        if (itemsAnchor == null) return;
        var g = new Goods { id = id, name = name, key = GoodsKey(id, name), extra = !fetched, fetched = fetched };
        Spawn(g, itemsAnchor, null);
        int n = 0;
        foreach (var o in onCounter) if (o.t != null && !o.scanned) n++;
        g.t.position = LayNear(g, new Vector3(-0.20f + (n % 4) * 0.12f, 0f, 0.48f), 180f + n * 5f % 15f);
        g.t.localRotation = Quaternion.Euler(0, g.yaw, 0);
        LayFlat(g, true, 0f);
        foreach (var r in g.t.GetComponentsInChildren<Renderer>()) r.gameObject.layer = 0;
        spawned.Add(g.t.gameObject);
        onCounter.Add(g);
        Knock(g.t.position, 0.4f);
    }
}
