using UnityEngine;

// 보이는지·트였는지 (12-11, 연출 파일마다 따로 있던 것을 모았다)
public partial class StoreWorld
{
    static RaycastHit[] rayHits = new RaycastHit[16];

    // 그 점이 카메라 화면 안에 있는가. mx·my 는 가장자리에서 안쪽으로 둘 여유 (음수면 그만큼 화면 밖까지 친다), z 는 카메라 앞 거리
    static bool OnScreen(Camera cam, Vector3 p, float mx, float my, float minZ = 0.1f, float maxZ = float.MaxValue)
    {
        var v = cam.WorldToViewportPoint(p);
        return v.z > minZ && v.z < maxZ && v.x > mx && v.x < 1f - mx && v.y > my && v.y < 1f - my;
    }

    // from 에서 dir(단위 벡터)로 dist 까지 걸리는 것 (트리거는 빼고). rayHits 의 앞 n 개, 순서는 없다.
    // 매번 새 배열을 받는 RaycastAll 대신 (보는지 판정은 매 프레임 돈다). 다 차면 늘려서 다시 잰다
    static int RayHits(Vector3 from, Vector3 dir, float dist)
    {
        int n;
        while ((n = Physics.RaycastNonAlloc(from, dir, rayHits, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == rayHits.Length)
            rayHits = new RaycastHit[rayHits.Length * 2];
        return n;
    }

    // from → to 사이를 가리는 것이 없는가 (나 = walker 는 빼고). to 앞 shortBy 만큼은 보지 않는다 (그 자리의 사람·물건 자신).
    // seeThrough 가 true 인 것도 빼고 본다 (워크인의 냉장고 유리처럼)
    bool LineClear(Vector3 from, Vector3 to, float shortBy, System.Func<Collider, bool> seeThrough = null)
    {
        var dir = to - from;
        float len = dir.magnitude;
        if (len < 0.01f) return true;
        int n = RayHits(from, dir / len, Mathf.Max(0f, len - shortBy));
        for (int i = 0; i < n; i++)
        {
            var c = rayHits[i].collider;
            if (c != walker && (seeThrough == null || !seeThrough(c))) return false;
        }
        return true;
    }
}
