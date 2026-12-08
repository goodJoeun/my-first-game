using UnityEngine;

// 업적 (PLAN_STEAM 6-6, 12-08). 게임은 Unlock 만 부른다. Steam 에 올리는 것은 Steamworks.NET 이 들어온 뒤(STEAMWORKS_NET 기호)다.
// 그 전에는 아무것도 하지 않는다 (한 번 연 업적을 다시 불러도 괜찮다: Steam 도 같다).
// id (Steamworks 파트너 사이트의 업적 API 이름과 같게):
//   END_SUSPENSION · END_TAKEOVER · END_FIRED · END_RECEIVER · END_MANAGER · END_REGULARS · END_HAPPY · END_ORDINARY (엔딩 8개)
//   END_BAD (위험도 10) · ALL_ENDINGS (9개 모두) · FIRST_NIGHT (1일차 정산을 마쳤다)
public static class Achievements
{
    public const string AllEndings = "ALL_ENDINGS", FirstNight = "FIRST_NIGHT";

    public static string ForEnding(string endingId) { return "END_" + (endingId ?? "").ToUpperInvariant(); }

    public static void Unlock(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
#if STEAMWORKS_NET && !DISABLESTEAMWORKS
        if (SteamManager.Initialized)
        {
            Steamworks.SteamUserStats.SetAchievement(id);
            Steamworks.SteamUserStats.StoreStats();
        }
#endif
    }
}
