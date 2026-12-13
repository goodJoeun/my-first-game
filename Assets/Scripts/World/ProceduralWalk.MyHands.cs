using UnityEngine;

// 1인칭 손(FirstPersonHands.cs)이 이 몸의 팔 뼈와 쥔 것을 읽어 간다. 팔을 움직이는 일은 지금처럼 ProceduralWalk.Hands.cs 가 한다.
public partial class ProceduralWalk
{
    public bool ArmBones(bool left, out Transform up, out Transform low, out Transform end, out Vector3 a, out Vector3 b, out float lower)
    {
        if (!ready) Init();   // 첫 걸음(Step) 전에도 부른다
        var l = left ? armL : armR;
        up = low = end = null;
        a = b = Vector3.down;
        lower = 0.272f;
        if (l == null || l.up == null || l.low == null || l.end == null) return false;
        up = l.up; low = l.low; end = l.end;
        a = l.a.normalized; b = l.b.normalized;
        lower = Mathf.Max(0.05f, l.lb);
        return true;
    }

    // 손가락을 굽힌 정도 (도): 8 편 손, 16 힘 뺀 손, 64 움켜쥔 손
    public float CurlNow(bool left) { var h = Hand(left); return h != null ? h.curl : 16f; }

    // 손가락을 굽히려는 정도 (지금 무엇을 하는 중인지 안다)
    public float CurlWant(bool left) { var h = Hand(left); return h != null ? h.curlWant : 16f; }

    // 손바닥에 닿아 있는 물건 (손가락이 그 겉에서 멈춘다). 손잡이를 쥐고 늘어뜨린 봉투는 아니다
    public Transform HeldNow(bool left)
    {
        var h = Hand(left);
        if (h == null) return null;
        if (h.item != null) return h.item;
        return h.pose == Pose.Both ? bothItem : null;
    }
}
