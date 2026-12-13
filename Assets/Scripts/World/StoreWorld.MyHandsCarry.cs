using System.Collections.Generic;
using UnityEngine;

// 봉투에 담을 때 지금 내 오른손에 들린 물건 (FirstPersonHands.carried). 담는 동안 물건은 손이 아니라 ClerkPack(StoreWorld.Bag.cs)이 움직여서
// 손에 쥔 것으로 잡히지 않는다. 움직이는 것 가운데 손에 가장 가까운 것을 찾아 손가락이 감싸게 한다.
public partial class StoreWorld
{
    const float CarryCurl = 26f;                                  // 나르는 동안 ClerkPack 이 시키는 손가락 굽힘. 놓을 때는 8 이다
    Transform fpCarry;
    readonly Dictionary<Transform, Vector3> fpGoodsAt = new Dictionary<Transform, Vector3>();

    Transform FpCarried()
    {
        if (!packingNow || MyHands == null) { fpCarry = null; fpGoodsAt.Clear(); return null; }
        float dt = Mathf.Max(Time.deltaTime, 1e-4f), most = 0.02f;
        Transform best = null;
        foreach (var go in packing)
        {
            if (go == null || go.name == "Bag") continue;
            var t = go.transform;
            Vector3 last;
            var v = fpGoodsAt.TryGetValue(t, out last) ? (t.position - last) / dt : Vector3.zero;
            fpGoodsAt[t] = t.position;
            bool falling = v.y < -0.45f && Mathf.Abs(v.y) > new Vector2(v.x, v.z).magnitude;   // 봉투 속으로 떨어지는 중
            if (falling) { if (t == fpCarry) fpCarry = null; continue; }
            if (v.magnitude > most) { most = v.magnitude; best = t; }
        }
        if (Mathf.Abs(fpWalk.CurlWant(false) - CarryCurl) > 1f) fpCarry = null;
        else if (best != null) fpCarry = best;                    // 멈칫하는 사이(손에 받은 순간)에는 쥐고 있던 것을 그대로
        return fpCarry;
    }
}
