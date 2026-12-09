using UnityEngine;

// 데모 끝 화면 (PLAN_STEAM 7단계, 12-08). 데모(RunRules.Demo)에서 DemoLastDay 일차 정산을 마치면, 그리고 이어하기로 그 뒤 날을 열면 나온다.
//  - 한 일(누적 급여·위험도), 4~7일차 예고 셋, 찜하기 단추, 처음으로.
//  - 예고: Resources/Demo/teaser_1..3 그림과 한 줄 (12-09, 봇 글 없는 화면에서 Tools/store/make_teasers.py). 그림이 하나도 없으면 글 칸만.
//  - 찜하기: RunRules.StoreAppId 가 정해지면 나온다 (Steam 이 켜져 있으면 오버레이, 아니면 브라우저로 상점 페이지).
//  - 데모 저장은 정식판에서 이어 하지 않는다 (결정 7): 데모 빌드는 제품 이름이 달라 저장 폴더가 따로다 (Editor/BuildGame.cs).
public partial class GameController
{
    static readonly string[] DemoTeasers =
    {
        Lang.K("4일차부터 · 신고는 기록만 남는다. 맞았는지는 아침에야 안다"),
        Lang.K("5일차 · 단골 한 사람이 보이지 않는다. 경찰이 찾아온다"),
        Lang.K("7일차 · 마지막 밤, 마지막 손님"),
    };
    Texture2D[] demoPics;

    bool DemoLocked { get { return RunRules.DemoLocked(state.day); } }

    void DrawDemoEnd(float W, float H)
    {
        Backdrop(W, H, new Color(0f, 0f, 0f, 0.9f));
        float a = Ui.Appear(GameTime.Now - phaseAt, 0.8f);
        GUI.color = new Color(1f, 1f, 1f, a);
        Ui.Label(new Rect(0, 88, W, 22), Lang.F("{0}일차 근무 종료", RunRules.DemoLastDay), Ui.St(15, true, TextAnchor.MiddleCenter, false, false), Ui.Accent);
        Ui.LabelShadow(new Rect(0, 112, W, 64), Lang.T("여기까지 플레이 가능합니다"), Ui.St(44, true, TextAnchor.MiddleCenter, true, false), Ui.Text);
        Ui.Label(new Rect(0, 180, W, 24), Lang.T("정식판에서는 7일째 밤까지 이어집니다."), Ui.St(17, false, TextAnchor.MiddleCenter, false, false), Ui.Dim);

        if (demoPics == null)
        {
            demoPics = new Texture2D[DemoTeasers.Length];
            for (int i = 0; i < demoPics.Length; i++) demoPics[i] = Resources.Load<Texture2D>("Demo/teaser_" + (i + 1));
        }
        bool anyPic = false;
        foreach (var p in demoPics) anyPic |= p != null;
        // 그림이 하나도 없으면 큰 검은 칸 대신 글 칸만 그리고 아래를 그만큼 올린다 (PLAN_RELEASE 3-4)
        const float cw = 300f, gap = 20f;
        float ih = anyPic ? 169f : 0f, lift = anyPic ? 0f : 169f;
        float x0 = W / 2 - (cw * 3 + gap * 2) / 2, y0 = 224f;
        for (int i = 0; i < DemoTeasers.Length; i++)
        {
            var card = new Rect(x0 + i * (cw + gap), y0, cw, ih + 58f);
            Ui.Panel(card);
            if (anyPic)
            {
                var pic = new Rect(card.x + 1, card.y + 1, cw - 2, ih);
                if (demoPics[i] != null) Ui.Image(pic, demoPics[i], Color.white, 7f);
                else Ui.Box(pic, new Color(0.02f, 0.02f, 0.03f, 1f), 7f);
            }
            Ui.Label(new Rect(card.x + 12, card.y + ih + 8, cw - 24, 44), Lang.T(DemoTeasers[i]), Ui.St(14, false, TextAnchor.UpperLeft, false, true), Ui.Text);
        }

        Ui.Label(new Rect(0, 470 - lift, W, 22), Lang.F("누적 급여 {0}  ·  위험도 {1} / {2}", Won(state.money), state.risk, RiskLimit),
            Ui.St(15, false, TextAnchor.MiddleCenter, false, false), Ui.Dim);
        GUI.color = Color.white;

        float y = 508 - lift;
        if (RunRules.StoreAppId != 0)
        {
            if (Ui.Button(new Rect(W / 2 - 160, y, 320, 54), Lang.T("찜하기 (Steam)"), Ui.Look.Primary, "Enter")) OpenStorePage();
            y += 66;
        }
        if (Ui.Button(new Rect(W / 2 - 160, y, 320, 48), Lang.T("처음으로"), RunRules.StoreAppId != 0 ? Ui.Look.Secondary : Ui.Look.Primary)) phase = Phase.Title;
    }

    // 상점 페이지 (찜하기). Steamworks.NET 이 들어오면 오버레이로 연다
    static void OpenStorePage()
    {
        if (RunRules.StoreAppId == 0) return;
#if STEAMWORKS_NET && !DISABLESTEAMWORKS
        if (SteamManager.Initialized && Steamworks.SteamUtils.IsOverlayEnabled())
        {
            Steamworks.SteamFriends.ActivateGameOverlayToStore(new Steamworks.AppId_t(RunRules.StoreAppId), Steamworks.EOverlayToStoreFlag.k_EOverlayToStoreFlag_None);
            return;
        }
#endif
        Application.OpenURL("https://store.steampowered.com/app/" + RunRules.StoreAppId + "/");
    }
}
