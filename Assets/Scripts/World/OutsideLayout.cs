using UnityEngine;

// 매장 바깥 배치 (미터). SceneBuilder(OutsideBuilder)가 이 값으로 바깥을 짓고, 바깥 순찰 이상현상도 같은 값을 쓴다.
// 매장은 x -6~6, z -2~10 (StoreLayout). 바깥 순찰 동선은 U 자:
//   매장 앞 인도(z 10~13.6) · 도로(z 13.6~20.6) · 건너편 인도(z 20.6~23)
//   → 오른쪽 골목(x 6.2~9.5, z -8~10) → 매장 뒤 뒷마당(x -6.2~9.5, z -8~-2.2, 막다른 곳)
// 매장 위로는 3층 건물이 올라가 있고, 왼쪽·오른쪽·건너편은 다른 건물이다.
public static class OutsideLayout
{
    public const float SidewalkFar = 13.6f;     // 인도 끝 (연석)
    public const float RoadFar = 20.6f;         // 도로 끝 (건너편 인도 시작)
    public const float FarFacade = 23f;         // 건너편 건물 앞면
    public const float RoadY = -0.14f;          // 도로 높이 (인도보다 낮다)
    public const float LeftEnd = -10f, RightEnd = 18f;   // 걸어갈 수 있는 앞쪽 끝
    public const float AlleyLeft = 6.2f, AlleyRight = 9.5f;
    public const float BackFence = -8f;
    public const float StoreBack = -2.2f;       // 매장 뒷벽 바깥면
    public const float UpperTop = 9f;           // 매장 위 건물 높이

    // 바깥 순찰을 시작하는 자리 (출입문 밖, 눈높이)
    public static readonly Vector3 Start = new Vector3(0.6f, 1.62f, 11.2f);
    public const float StartYaw = 75f;   // 인도를 따라 골목 쪽을 본다

    // 가로등 (인도 끝, 도로 쪽으로 팔이 뻗는다)
    public static readonly Vector3[] Streetlights = { new Vector3(-7f, 0, 13.25f), new Vector3(4f, 0, 13.25f), new Vector3(15f, 0, 13.25f) };
    public const float StreetlightHeight = 6f;

    public static readonly Vector3 Payphone = new Vector3(-8.4f, 0, 10.17f);   // 왼쪽 옆 건물 앞벽 (벽걸이)
    public static readonly Vector3[] Manholes = { new Vector3(6.5f, RoadY, 17.2f), new Vector3(0.8f, 0, -5.4f) };
    public static readonly string[] ManholeWhere = { Lang.K("도로 위 맨홀"), Lang.K("뒷마당 맨홀") };

    // 셔터 내린 가게: 오른쪽 옆 건물 1층, 건너편 건물 1층
    public static readonly Vector3[] Shutters = { new Vector3(13f, 0, 10f), new Vector3(3f, 0, FarFacade) };
    public static readonly string[] ShutterWhere = { Lang.K("오른쪽 옆 가게 셔터"), Lang.K("길 건너편 가게 셔터") };

    // 어두운 창문 (중심, 바깥을 향하는 방향). 이상현상 '창문의 얼굴' 은 이 중 하나에 나온다.
    public static readonly Vector3[] Windows =
    {
        new Vector3(-3.5f, 4.6f, 10f), new Vector3(3.5f, 4.6f, 10f), new Vector3(-3.5f, 7.3f, 10f), new Vector3(3.5f, 7.3f, 10f),
        new Vector3(12f, 4.4f, 10f), new Vector3(16f, 4.4f, 10f),
        new Vector3(AlleyRight, 4.2f, 0.5f), new Vector3(AlleyRight, 4.2f, 5.5f),
        new Vector3(-6f, 4.2f, FarFacade), new Vector3(0f, 4.2f, FarFacade), new Vector3(8f, 4.2f, FarFacade), new Vector3(14f, 4.2f, FarFacade),
        new Vector3(-6f, 7f, FarFacade), new Vector3(8f, 7f, FarFacade),
    };
    public static readonly Vector3[] WindowNormals =
    {
        Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward,
        Vector3.forward, Vector3.forward,
        Vector3.left, Vector3.left,
        Vector3.back, Vector3.back, Vector3.back, Vector3.back,
        Vector3.back, Vector3.back,
    };
    public static readonly int[] LitWindows = { 3, 9 };   // 늘 불이 켜진 창 (사람 사는 느낌)

    public static readonly Vector3 BackDoor = new Vector3(-3f, 1.05f, StoreBack);
    public static readonly Vector3 CoveredCar = new Vector3(3.4f, 0, -5.6f);

    // 쓰레기 더미 (골목 가운데, 뒷마당 구석)
    public static readonly Vector3[] TrashPiles = { new Vector3(8.85f, 0, 2.8f), new Vector3(8.4f, 0, -7.1f) };
    public static readonly string[] TrashWhere = { Lang.K("골목 가운데 쓰레기 더미"), Lang.K("뒷마당 구석 쓰레기 더미") };

    public static readonly Vector3 Vend = new Vector3(-3.2f, 0, FarFacade - 0.42f);   // 길 건너 자판기 (몸통 가운데 바닥, 앞면은 -z: 매장 쪽)

    // 문밖 파라솔 탁자 (오른쪽 앞 유리 앞). 머무는 손님(취객)이 앉는다. 손님이 걷는 인도 줄(z 11.75~)보다 유리 쪽.
    public static readonly Vector3 ParasolTable = new Vector3(2.5f, 0, 10.95f);
    public static readonly Vector3 ParasolSeat = new Vector3(2.5f, 0, 11.45f);   // 매장을 보고 앉는 의자
    public const float ParasolRadius = 0.95f;   // 걸을 수 없는 둘레 (의자 포함)

    // 출근길 (1·4·7일차, StoreWorld.Commute.cs): 건너편 인도 버스 정류장에서 내려 매장 앞 횡단보도를 건너 출입문까지 걷는다.
    public static readonly Vector3 BusStop = new Vector3(14.2f, 0, 21.2f);            // 정류장 표지판 기둥 (연석 쪽)
    public static readonly Vector3 CommuteStart = new Vector3(13.4f, 1.62f, 21.75f);  // 버스에서 막 내린 자리 (눈높이)
    public const float CommuteYaw = 245f;                                             // 길 건너 편의점 간판 쪽
    public static readonly Vector3 DoorFront = new Vector3(0, 0, 10.75f);              // 여기 닿으면 문을 연다
    // 정류장 벽의 실종 전단 (12-12): 버스에서 내린 자리 바로 뒤 건너편 건물 벽. 출근길이 이 앞에서 시작한다 (전단을 먼저 본다).
    // (x, y): 벽면(z FarFacade) 위의 가운데. 앞에서부터 붙는다. 3번부터는 4일차의 새 전단(겹쳐 붙는다)
    public static readonly Vector2[] BoardSpots =
    {
        new Vector2(12.93f, 1.56f), new Vector2(13.33f, 1.60f), new Vector2(13.73f, 1.55f),
        new Vector2(13.12f, 1.47f), new Vector2(13.56f, 1.43f), new Vector2(12.62f, 1.12f), new Vector2(14.05f, 1.15f),
    };
    public static readonly Vector3 BoardLook = new Vector3(13.33f, 1.5f, FarFacade);   // 전단을 볼 때 눈이 가는 곳
    // 1일차 점장이 기다리는 자리 (문 왼쪽 앞). 바깥으로 열린 유리문 끝이 z 10.82 라, 어느 쪽에서 만나든 손을 들거나 노트를 내미는 팔이
    // 문짝을 지나지 않게 문 끝에서 한 팔 길이 넘게 떨어진다 (예전 z 10.9 는 24cm 옆이라 각도에 따라 팔·노트가 문을 뚫었다, 12-13).
    public static readonly Vector3 ManagerWait = new Vector3(-1.1f, 0, 11.65f);
    public const float BusLaneZ = 18.6f;                                               // 버스가 서 있다 떠나는 차로

    // 실종 전단 자리 (가운데, 붙은 면이 보는 쪽). 일차마다 앞에서부터 늘어난다. 0번이 '편의점 앞 전봇대'(3일차 브리핑)로 길 쪽을 본다.
    // 1·2번은 정류장에서 횡단보도까지 걷는 건너편 건물 벽 (걸으며 오른쪽에 보인다).
    public static readonly Vector3[] PosterSpots =
    {
        new Vector3(4f, 1.55f, 13.25f + 0.085f), new Vector3(9.5f, 1.6f, FarFacade - 0.02f), new Vector3(5.6f, 1.55f, FarFacade - 0.02f),
        new Vector3(10.8f, 1.6f, 10.02f), new Vector3(13f, 1.25f, 10.07f), new Vector3(12.4f, 1.6f, FarFacade - 0.02f),
        new Vector3(-7f, 1.55f, 13.25f + 0.085f), new Vector3(-6.9f, 1.6f, 10.02f), new Vector3(16.6f, 1.45f, FarFacade - 0.02f),
        new Vector3(2.6f, 1.5f, FarFacade - 0.02f), new Vector3(4f, 1.1f, 13.25f - 0.085f),
    };
    public static readonly Vector3[] PosterNormals =
    {
        Vector3.forward, Vector3.back, Vector3.back,
        Vector3.forward, Vector3.forward, Vector3.back,
        Vector3.forward, Vector3.forward, Vector3.back,
        Vector3.back, Vector3.back,
    };

    public static readonly Vector3 AlleyLight = new Vector3(AlleyLeft, 2.7f, 0.2f);   // 골목 보안등 (매장 오른쪽 벽, 워크인 별채 앞)
    public static readonly Vector3 BackLight = new Vector3(-3f, 2.7f, StoreBack);     // 뒷문 위 보안등

    // 걸어 다닐 수 있는 바깥인지 (순찰 검사의 시점 고르기에 쓴다)
    public static bool Walkable(Vector3 p)
    {
        bool front = p.z > StoreLayout.FrontZ + 0.3f && p.z < FarFacade - 0.3f && p.x > LeftEnd + 0.3f && p.x < RightEnd - 0.3f;
        if (front && new Vector2(p.x - ParasolTable.x, p.z - ParasolTable.z).magnitude < ParasolRadius) front = false;   // 파라솔 탁자
        if (front && new Vector2(p.x - BusStop.x, p.z - BusStop.z).magnitude < 0.35f) front = false;   // 정류장 표지판
        bool alley = p.x > AlleyLeft + 0.3f && p.x < AlleyRight - 0.3f && p.z > BackFence + 0.3f && p.z < StoreLayout.FrontZ + 0.5f;
        if (alley && p.x < StoreLayout.WalkInOuterX + 0.3f && p.z > StoreLayout.WalkInZ0 - 0.4f && p.z < StoreLayout.WalkInZ1 + 0.4f) alley = false;   // 워크인 별채
        bool back = p.z > BackFence + 0.3f && p.z < StoreBack - 0.3f && p.x > -StoreLayout.HalfWidth && p.x < AlleyRight - 0.3f;
        return front || alley || back;
    }

    // 바깥 위치를 말로
    public static string Area(Vector3 p)
    {
        if (p.z < StoreBack) return Lang.T("매장 뒷마당");
        if (p.x > AlleyLeft - 0.1f && p.z < StoreLayout.FrontZ) return Lang.T("매장 오른쪽 골목");
        if (p.z > RoadFar) return Lang.T("길 건너편");
        if (p.z > SidewalkFar) return Lang.T("도로 위");
        return p.x < -6.2f ? Lang.T("매장 왼쪽 인도") : p.x > AlleyLeft ? Lang.T("매장 오른쪽 인도") : Lang.T("매장 앞 인도");
    }
}
