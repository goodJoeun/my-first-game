using UnityEngine;

// 매장 배치 (미터). SceneBuilder 가 이 값으로 매장을 짓고, 순찰 이상현상도 같은 값을 쓴다.
// 플레이어는 계산대 뒤 z=-0.9 에서 +z(출입문) 쪽을 본다.
//   뒷벽 z -2    계산대 z -0.2 ~ 0.5 (앞에 껌·사탕 진열대)    손님 자리 z 0.98    진열대 z 2.5 ~ 8.5    유리벽·출입문 z 10
//   왼쪽 벽 진열대 | 왼쪽 통로 | 곤돌라 | 가운데 통로 | 곤돌라 | 오른쪽 통로 | 냉장고(유리문, 음료)
public static class StoreLayout
{
    public const float HalfWidth = 6f;     // x -6 ~ 6
    public const float BackZ = -2f;
    public const float FrontZ = 10f;
    public const float Height = 3f;
    public const float MidZ = (BackZ + FrontZ) / 2f;
    public const float Depth = FrontZ - BackZ;

    public const float DoorSillX = 0.715f;   // 출입구 반 너비 (문설주 안쪽): 앞벽 밑단은 여기서 끊긴다
    public static readonly Vector3 DoorOutside = new Vector3(0, 0, FrontZ + 1.3f);
    public static readonly Vector3 CounterSpot = new Vector3(0, 0, 0.98f);   // 계산대에 물건을 내려놓을 수 있는 거리 (플레이어와 1.9m)
    public static readonly Vector3 WindowSpot = new Vector3(-3.3f, 0, FrontZ + 0.7f);
    public static readonly Vector3 Clock = new Vector3(0, 2.62f, FrontZ - 0.07f);          // 출입문 위
    // CCTV: 계산대 뒤 왼쪽 위 구석에서 출입문 쪽을 내려다본다 (들어오는 손님, 가운데 통로, 계산대, 점원이 한 화면에)
    public static readonly Vector3 CctvCamera = new Vector3(-5.5f, 2.85f, BackZ + 0.4f);
    public static readonly Vector3 CctvLookAt = new Vector3(0.3f, 0.3f, 5.0f);

    // 진열대: 왼쪽 벽 진열대(L, 한 면)와 가운데 곤돌라 두 줄(C1, C2, 양면). 너무 빽빽하지 않게, 넘겨다볼 수 있는 높이.
    public static readonly string[] ShelfNames = { "Shelf_L", "Shelf_C1", "Shelf_C2" };
    public static readonly Vector3[] ShelfCenters = { new Vector3(-5.75f, 0, 5.5f), new Vector3(-2.4f, 0, 5.0f), new Vector3(2.4f, 0, 5.0f) };
    public static readonly float[] ShelfLengths = { 6.0f, 4.0f, 4.0f };
    public static readonly float[] ShelfHeights = { 1.6f, 1.4f, 1.4f };
    public static readonly float[] ShelfDepths = { 0.5f, 0.6f, 0.6f };
    public static readonly bool[] ShelfDoubleSided = { false, true, true };

    // 곤돌라 끝(계산대 쪽)의 행사 매대. x, 뒷면 z. 단마다 놓인 상품 (Resources/Goods 이름)
    public const float EndCapWidth = 0.64f, EndCapDepth = 0.30f;
    public static readonly Vector3[] EndCaps = { new Vector3(-2.4f, 0, 3.0f), new Vector3(2.4f, 0, 3.0f) };
    public static readonly float[] EndCapTiers = { 0.115f, 0.43f, 0.76f, 1.06f };
    public static readonly string[][][] EndCapStock =
    {
        new[] { new[] { "pt_wat", "pt_bar" }, new[] { "sn_shr", "sn_corn" }, new[] { "cup_fire", "cup_sea" }, new[] { "cn_cof", "cn_gra", "cn_lat" } },
        new[] { new[] { "bx_tis" }, new[] { "bt_soj", "bt_mak" }, new[] { "pt_wat", "pt_col" }, new[] { "cn_be1", "bx_cho" } },
    };

    public const float LeftAisleX = -4.1f, RightAisleX = 4.0f;

    // 계산대 앞 껌·사탕 진열대, 계산대 오른쪽 온수기·전자레인지, 출입문 쪽 아이스크림 냉동고와 신문 진열대
    public static readonly Vector3 CounterRack = new Vector3(-0.95f, 0, 0.7f);
    public static readonly Vector3 HotwaterStation = new Vector3(4.3f, 0, 0.0f);
    public static readonly Vector3 Freezer = new Vector3(-2.4f, 0, 8.4f);
    public static readonly Vector3 MagazineRack = new Vector3(-5.3f, 0, FrontZ - 0.5f);

    // 오른쪽 벽 냉장고
    public static readonly Vector3 FridgeCenter = new Vector3(5.62f, 1.05f, 5.4f);
    public const float FridgeLength = 6.8f;
    public const float FridgeFrontX = 5.26f;

    // 워크인 냉장고: 오른쪽 벽 냉장고 뒤편의 좁은 냉장실 (x 6.0 ~ 7.3, z 0.7 ~ 8.9, 천장 2.4m).
    // 냉장고 칸 뒤가 열려 있어서 안에서 상품 사이로 매장이 보인다. 문은 냉장고 줄이 시작하는 곳 앞 (오른쪽 벽 z 0.8 ~ 1.75).
    // 바깥으로는 골목 쪽으로 튀어나온 별채다 (OutsideBuilder, 바깥면 x 7.56).
    public const float WalkInInnerX = 7.3f, WalkInZ0 = 0.7f, WalkInZ1 = 8.9f, WalkInHeight = 2.4f;
    public const float WalkInOuterX = 7.56f;
    public const float WalkInDoorZ0 = 0.8f, WalkInDoorZ1 = 1.75f;
    public static bool InWalkIn(Vector3 p) { return p.x > HalfWidth - 0.02f && p.x < WalkInInnerX && p.z > WalkInZ0 && p.z < WalkInZ1; }
    // 냉장고 문 k (0 = 계산대 쪽 맥주) 의 가운데 z
    public static float FridgeDoorZ(int k) { return FridgeCenter.z - FridgeLength / 2f + 0.1f + 1.1f * k + 0.55f; }

    // 왼쪽 벽 안쪽 창고 문 (z 0.4 ~ 1.4)
    public static readonly Vector3 StorageDoor = new Vector3(-5.96f, 1.05f, 0.9f);
    public const float StorageDoorZ0 = 0.4f, StorageDoorZ1 = 1.4f, StorageDoorH = 2.1f;
    // 창고 (12-10): 창고 문 너머의 좁은 방 (x -8.4 ~ -6.1, z -1.7 ~ 3.3, 천장 2.5m). 왼쪽 옆 건물 안으로 들어간다
    // (OutsideBuilder 가 옆 건물에서 이 자리를 비운다). 안쪽 벽을 따라 앵글 선반, 오른쪽 끝은 가로지른 선반 뒤 구석, 왼쪽 끝은 사물함·의자.
    // 문은 잠겨 있지 않지만 '창고 정리' 잡무가 있는 순찰에만 연다 (StoreWorld.Storage.cs).
    public const float StorageInnerX = -8.4f, StorageWallX = -6.1f, StorageZ0 = -1.7f, StorageZ1 = 3.3f, StorageHeight = 2.5f;
    public const float StorageNookZ = 2.2f;     // 가로지른 선반(z 1.75 ~ 2.2) 뒤가 구석이다
    public static bool InStorageNook(Vector3 p) { return InStorage(p) && p.z > StorageNookZ; }
    public static bool InStorage(Vector3 p) { return p.x < StorageWallX + 0.02f && p.x > StorageInnerX && p.z > StorageZ0 && p.z < StorageZ1; }

    // 매장 형광등: 통로 세 줄 위에 줄지어 달린 매입등. '꺼진 형광등' 이상현상은 이 중 하나를 끈다.
    public static readonly Vector3[] StoreLights =
    {
        new Vector3(LeftAisleX, 2.8f, 8.6f), new Vector3(0, 2.8f, 8.6f), new Vector3(RightAisleX, 2.8f, 8.6f),
        new Vector3(LeftAisleX, 2.8f, 6.5f), new Vector3(0, 2.8f, 6.5f), new Vector3(RightAisleX, 2.8f, 6.5f),
        new Vector3(LeftAisleX, 2.8f, 4.4f), new Vector3(0, 2.8f, 4.4f), new Vector3(RightAisleX, 2.8f, 4.4f),
        new Vector3(LeftAisleX, 2.8f, 2.3f), new Vector3(RightAisleX, 2.8f, 2.3f),
    };
}
