using UnityEngine;

// 물류 입고 송장 (그리기). 규칙은 Core/GameController.Delivery.cs.
// 송장은 포스기 화면 자리(왼쪽 위)에 종이로 뜬다. 계산대 위 상자는 대화창 뒤에 있어서
// Q(계산대 보기)로 고개를 숙여 하나씩 눌러 센다 (물건 찍기와 같은 방식: CounterPicking).
public partial class GameController
{
    const float InvoiceW = 360f;

    // 계산대 위 상자를 눌러 셀 수 있는 때
    bool CanCount { get { return phase == Phase.Event && BoxesReady && DeliveryCounted < DeliveryBoxes && !notesOpen && !phoneOpen; } }

    void DrawInvoice(float W)
    {
        posRect = new Rect();
        if (!Delivering || !arrived || current.delivery == null || phoneOpen) return;
        var d = current.delivery;
        // 계산대 보기(고개를 숙임)에서는 접어서 왼쪽 상자를 가리지 않는다: 합계와 센 상자만
        var cam = CounterCam;
        bool folded = cam != null && cam.LookingDown;
        int rows = d.lines != null && !folded ? d.lines.Length : 0;
        const float x = 40f, y = 86f, rowH = 24f;
        float h = folded ? 16f + 30f + 8f + 26f + 14f
                         : 16f + 26f + 18f + 14f + 22f + rows * rowH + 10f + 30f + 12f + 26f + 40f + 14f;
        var r = new Rect(x, y, InvoiceW, Mathf.Min(h, DialogY - 26f - y));
        posRect = r;

        // 종이: 살짝 누런 감열지, 위쪽에 회사 띠
        Ui.Shadow(r, 14f, new Color(0f, 0f, 0f, 0.5f), 5f);
        Ui.Box(r, Ui.Paper, 4f);
        Ui.Box(new Rect(r.x, r.y, r.width, 8f), new Color(0.16f, 0.27f, 0.45f), new Vector4(4f, 4f, 0f, 0f));
        float ix = r.x + 18f, iw = r.width - 36f, ly = r.y + 16f;
        var head = Ui.St(17, true, TextAnchor.MiddleLeft, false, false);
        var small = Ui.St(12, false, TextAnchor.MiddleLeft, false, false);
        var smallR = Ui.St(12, true, TextAnchor.MiddleRight, false, false);
        var line = Ui.St(15, false, TextAnchor.MiddleLeft, false, false);
        var num = Ui.St(15, true, TextAnchor.MiddleRight, false, false);

        int counted = DeliveryCounted, boxes = DeliveryBoxes;
        if (folded)
        {
            Ui.Label(new Rect(ix, ly, iw, 30), Lang.T("물류 입고 송장"), head, Ui.Ink);
            Ui.Label(new Rect(ix, ly, iw, 30), Lang.F("합계 {0} 상자", d.Listed), Ui.St(17, true, TextAnchor.MiddleRight, false, false), Ui.Ink);
            ly += 30 + 8;
            Ui.Label(new Rect(ix, ly, iw, 26), CountStatus(d, counted, boxes, out var fc), Ui.St(13, true, TextAnchor.MiddleLeft, false, false), fc);
            return;
        }
        Ui.Label(new Rect(ix, ly, iw, 26), Lang.T("물류 입고 송장"), head, Ui.Ink);
        Ui.Label(new Rect(ix, ly, iw, 26), currentTime, Ui.St(14, true, TextAnchor.MiddleRight, false, false), Ui.InkSoft);
        ly += 26;
        Ui.Label(new Rect(ix, ly, iw, 18), Lang.F("{0}  ·  야간 정기 배송", StoreName), small, Ui.InkSoft);
        ly += 18 + 6;
        Ui.HLine(ix, ly, iw, Ui.A(Ui.Ink, 0.35f));
        ly += 8;
        Ui.Label(new Rect(ix, ly, iw, 22), Lang.T("품목"), Ui.St(12, true, TextAnchor.MiddleLeft, false, false), Ui.InkSoft);
        Ui.Label(new Rect(ix, ly, iw, 22), Lang.T("상자"), smallR, Ui.InkSoft);
        ly += 22;
        for (int i = 0; i < rows; i++)
        {
            var l = d.lines[i];
            Ui.Label(new Rect(ix, ly, iw - 60, rowH), l.name, line, Ui.Ink);
            Ui.Label(new Rect(ix, ly, iw, rowH), l.boxes.ToString(), num, Ui.Ink);
            ly += rowH;
        }
        ly += 4;
        Ui.HLine(ix, ly, iw, Ui.A(Ui.Ink, 0.35f));
        ly += 6;
        Ui.Label(new Rect(ix, ly, iw, 30), Lang.T("합계"), Ui.St(15, true, TextAnchor.MiddleLeft, false, false), Ui.InkSoft);
        Ui.Label(new Rect(ix, ly, iw, 30), Lang.F("{0} 상자", d.Listed), Ui.St(20, true, TextAnchor.MiddleRight, false, false), Ui.Ink);
        ly += 30 + 12;

        // 센 상자
        Color sc;
        string status = CountStatus(d, counted, boxes, out sc);
        Ui.Label(new Rect(ix, ly, iw, 26), status, Ui.St(13, true, TextAnchor.MiddleLeft, false, false), sc);
        ly += 26 + 6;

        // 검수자 서명란 (서명하면 판단이 끝난다)
        Ui.Label(new Rect(ix, ly, 90, 30), Lang.T("검수자 서명"), small, Ui.InkSoft);
        Ui.HLine(ix + 82, ly + 24, iw - 82, Ui.A(Ui.Ink, 0.55f));
    }

    string CountStatus(DeliveryData d, int counted, int boxes, out Color c)
    {
        if (!BoxesReady) { c = Ui.InkSoft; return Lang.T("기사가 상자를 계산대에 올리는 중"); }
        if (counted < boxes)
        {
            c = Color.Lerp(new Color(0.55f, 0.32f, 0.05f), new Color(0.75f, 0.45f, 0.08f), Ui.Pulse(4f));
            return Lang.F("센 상자 {0}  ·  계산대 위 상자를 눌러 세세요", counted);
        }
        if (counted == d.Listed) { c = new Color(0.12f, 0.42f, 0.32f); return Lang.F("센 상자 {0}  ·  송장과 맞습니다", counted); }
        c = new Color(0.62f, 0.14f, 0.10f);
        return Lang.F("센 상자 {0}  ·  송장은 {1}상자", counted, d.Listed);
    }
}
