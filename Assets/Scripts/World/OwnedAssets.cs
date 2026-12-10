using System.Collections.Generic;
using UnityEngine;

// 실행 중에 만든 재질·메시를 이 물체와 함께 지운다 (12-11). 이 물체가 지워질 때 Add 한 것도 지운다.
// 장면을 다시 읽지 않으므로 그냥 두면 하루하루 쌓인다 (출근길 버스, 어두운 버스 연출, 지나가는 차).
public class OwnedAssets : MonoBehaviour
{
    readonly List<Object> owned = new List<Object>();

    public T Add<T>(T o) where T : Object
    {
        if (o != null) owned.Add(o);
        return o;
    }

    void OnDestroy()
    {
        foreach (var o in owned) if (o != null) Destroy(o);
        owned.Clear();
    }
}
