using System.Collections.Generic;
using UnityEngine;

// 워크인 냉장고 (PLAN_NEXT 4단계 잡무), 3D 쪽 런타임. 공간은 Editor/StoreWalkIn.cs 가 짓는다 (좌표 StoreLayout.WalkIn*).
//  - 냉장고 칸 뒤는 보이게 열려 있지만 걸어서 지나갈 수는 없다 (보이지 않는 막이 냉장고 뒤에 있다).
//  - 문간의 비닐 커튼은 지나가면 젖혀졌다 돌아온다.
//  - 안에는 냉장실 압축기 소리가 깔린다.
public partial class StoreWorld
{
    readonly List<Transform> walkInStrips = new List<Transform>();
    readonly List<float> walkInStripAngles = new List<float>();

    // 순찰 중 플레이어가 워크인 냉장고 안에 있다
    public bool InWalkIn { get { return patrolling && walker != null && StoreLayout.InWalkIn(walker.transform.position); } }

    void SetupWalkIn()
    {
        if (storeRoot == null) return;
        // 냉장고 칸 뒤의 막: 상품 사이로 보이기만 한다 (매장 쪽에서는 유리문·상품이 먼저 막는다)
        var back = new GameObject("Fridge_BackBlocker");
        back.transform.SetParent(storeRoot, false);
        back.transform.position = new Vector3(StoreLayout.HalfWidth, 1.2f, StoreLayout.FridgeCenter.z);
        back.AddComponent<BoxCollider>().size = new Vector3(0.1f, 2.4f, StoreLayout.FridgeLength);

        walkInStrips.Clear();
        walkInStripAngles.Clear();
        foreach (var t in storeRoot.GetComponentsInChildren<Transform>())
            if (t.name == "WalkIn_StripPivot") { walkInStrips.Add(t); walkInStripAngles.Add(0f); }
        if (walkInStrips.Count > 0)
            Hum("fridge_hum", new Vector3((StoreLayout.HalfWidth + StoreLayout.WalkInInnerX) / 2f, 2.0f, (StoreLayout.WalkInZ0 + StoreLayout.WalkInZ1) / 2f), 0.5f, 4.5f);
    }

    // UpdatePatrol 에서: 플레이어가 비닐 커튼을 지나가면 젖힌다 (나가는 쪽으로)
    void UpdateWalkIn(Vector3 player)
    {
        for (int i = 0; i < walkInStrips.Count; i++)
        {
            var p = walkInStrips[i];
            if (p == null) continue;
            float dz = Mathf.Abs(player.z - p.position.z), dx = player.x - p.position.x;
            float target = 0f;
            if (dz < 0.42f && Mathf.Abs(dx) < 0.45f)
            {
                float push = (1f - dz / 0.42f) * (1f - Mathf.Abs(dx) / 0.45f * 0.5f);
                target = -Mathf.Sign(dx == 0f ? 1f : dx) * Mathf.Lerp(10f, 72f, push);
            }
            float a = Mathf.MoveTowards(walkInStripAngles[i], target, (target == 0f ? 90f : 260f) * Time.deltaTime);
            walkInStripAngles[i] = a;
            p.localRotation = Quaternion.Euler(0, 0, a);
        }
    }

    // 매장 쪽 출입문 차임 (워크인 안에서 듣는다: 멀고 작게)
    public void DoorChimeFar()
    {
        if (chime != null) audioSource.PlayOneShot(chime, 0.32f);
    }
}
