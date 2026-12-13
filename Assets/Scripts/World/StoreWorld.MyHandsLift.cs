using UnityEngine;

// 잡무에서 상자·생수 묶음을 두 손으로 양옆을 잡고 옮긴다 (예전에는 빈손으로 시늉만 했다).
// 창고의 컵라면·생수는 그 자리에서 들어 옆으로 치우고, 택배는 안고 온 큰 상자를 보관 자리에 내려놓는다. 나머지는 잡무가 끝나면 쌓여 있다 (ChoreDone).
public partial class StoreWorld
{
    Transform fpLift, fpLiftFrom;      // 든 것 (원점이 물건 한가운데)과, 그동안 감춘 본디 물건
    Vector3 fpLiftAt, fpLiftHalf;      // 들기 전 자리, 내 앞에 반듯하게 든 크기의 반 (폭, 높이, 깊이)
    Quaternion fpLiftRot, fpLiftTurn;  // 들기 전 방향, 들었을 때 내 방향에서 돌아간 만큼 (90° 단위)

    void LiftHands(ProceduralWalk w, string key, Vector3 spot, Vector3 chest, Quaternion yawQ, float u)
    {
        if (fpLift == null && !TakeBox(key, spot, yawQ)) return;
        Vector3 right = yawQ * Vector3.right, fwd = yawQ * Vector3.forward;
        bool bring = key == "parcel.stack";
        var arms = chest + fwd * (fpLiftHalf.z + 0.03f) - Vector3.up * 0.06f;      // 품 앞
        var aside = arms + right * 0.80f - fwd * 0.10f - Vector3.up * 0.12f;       // 몸을 돌린 옆 (화면 밖)
        var level = yawQ * fpLiftTurn;
        bool hold;
        Vector3 p;
        Quaternion r;
        if (bring)
        {
            float come = Ease(u, 0f, 0.24f), down = Ease(u, 0.34f, 0.62f);
            p = Vector3.Lerp(Vector3.Lerp(aside, arms, come), fpLiftAt, down);
            r = Quaternion.Slerp(level, fpLiftRot, down);
            hold = u < 0.68f;
        }
        else
        {
            float up = Ease(u, 0.45f, 0.70f), off = Ease(u, 0.82f, 1f);   // 먼저 다가가 쪼그린다
            p = Vector3.Lerp(Vector3.Lerp(fpLiftAt, arms, up), aside, off);
            r = Quaternion.Slerp(fpLiftRot, level, up);
            hold = u > 0.32f;
        }
        fpLift.SetPositionAndRotation(p, r);
        if (fpFine != null) fpFine.box = hold ? fpLift : null;
        // 팔은 물건 양옆으로. 손이 겉에 딱 붙는 것은 FirstPersonHands 가 한다
        float gap = fpLiftHalf.x + (hold ? 0.03f : 0.09f);
        var back = -fwd * (fpLiftHalf.z * 0.5f + 0.05f) + Vector3.up * (hold ? 0f : 0.10f);
        var c = bring ? p : Vector3.Lerp(arms, p, Ease(u, 0.12f, 0.32f));       // 앉으면서 손을 뻗는다
        w.Reach(false, c + right * gap + back, 0.07f);
        w.Reach(true, c - right * gap + back, 0.07f);
        w.Clench(false, 20f); w.Clench(true, 20f);
    }

    // 바닥에 흩어진 생수 묶음 가운데 내게서 가장 가까운 것 (그 앞에 선다)
    Vector3 NearPack()
    {
        var at = ChoreSpotAt("backroom.water");
        var cam = Camera.main != null ? Camera.main.transform.position : at;
        float best = float.MaxValue;
        foreach (var t in storageWater)
        {
            if (t == null) continue;
            var c = PackCenter(t);
            c.y = cam.y;
            if ((c - cam).sqrMagnitude < best) { best = (c - cam).sqrMagnitude; at = new Vector3(c.x, 0.15f, c.z); }
        }
        return at;
    }

    // 묶음의 한가운데 (원점은 바닥 쪽이라 쓰러진 묶음은 끝에 있다)
    static Vector3 PackCenter(Transform t) { return t.TransformPoint(new Vector3(0f, 0.15f, 0f)); }

    // 바닥에서 들거나 바닥에 놓을 때는 깊이 쪼그린다 (덜 앉으면 팔이 안 닿아 어깨가 앞으로 끌려 나온다)
    static float LiftCrouch(string key, float u, float crouch)
    {
        const float Deep = 0.85f;
        if (key == "parcel.stack") return Mathf.Lerp(0.12f * Ease(u, 0f, 0.2f), Deep, Ease(u, 0.20f, 0.56f)) * (1f - Ease(u, 0.74f, 1f));
        if (key == "backroom.water") crouch = Deep;
        return Mathf.Lerp(crouch, crouch * 0.35f, Ease(u, 0.45f, 0.70f)) * Ease(u, 0f, 0.30f) * (1f - Ease(u, 0.82f, 1f));
    }

    static float Ease(float u, float from, float to) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, u)); }

    // 들 물건을 정해 똑같은 것을 하나 만든다 (본디 물건은 그동안 감춘다. 택배 더미는 계산대 끝에 그대로 둔다)
    bool TakeBox(string key, Vector3 spot, Quaternion yawQ)
    {
        Transform src = null;
        if (key == "parcel.stack") src = parcels.Count > 0 ? parcels[0] : null;
        else if (key == "backroom.cups") { if (storageNookCases.Count > 0 && storageNookCases[0] != null) src = storageNookCases[0].GetChild(storageNookCases[0].childCount - 1); }
        else if (key == "backroom.water")
        {
            float best = float.MaxValue;
            foreach (var t in storageWater) if (t != null && (PackCenter(t) - spot).sqrMagnitude < best) { best = (PackCenter(t) - spot).sqrMagnitude; src = t; }
        }
        if (src == null) return false;
        var b = FirstPersonHands.Extent(src);
        fpLift = new GameObject("Fp_Lift").transform;
        fpLift.SetParent(transform, false);
        fpLift.SetPositionAndRotation(src.position + src.rotation * b.center, src.rotation);
        var copy = Instantiate(src.gameObject, src.position, src.rotation);
        copy.transform.localScale = src.lossyScale;
        copy.transform.SetParent(fpLift, true);
        foreach (var c in copy.GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (var r in copy.GetComponentsInChildren<Renderer>()) r.gameObject.layer = HiddenFromCctvLayer;
        // 색은 속성 묶음에 있어 복사되지 않는다
        var from = src.GetComponentsInChildren<Renderer>(true);
        var to = copy.GetComponentsInChildren<Renderer>(true);
        var block = new MaterialPropertyBlock();
        for (int i = 0; i < Mathf.Min(from.Length, to.Length); i++) { from[i].GetPropertyBlock(block); to[i].SetPropertyBlock(block); }
        fpLiftAt = fpLift.position;
        fpLiftRot = fpLift.rotation;
        if (key == "parcel.stack") { fpLiftRot = Quaternion.Euler(0f, 92f, 0f) * src.localRotation; fpLiftAt = ParcelShelfAt + fpLiftRot * b.center; }   // 쌓일 자리 그대로 (ChoreDone)
        else { fpLiftFrom = src; src.gameObject.SetActive(false); }
        // 네 방향 가운데 가장 덜 돌리는 쪽으로 든다
        float least = float.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            var turn = Quaternion.Euler(0f, i * 90f, 0f);
            float a = Quaternion.Angle(yawQ * turn, fpLiftRot);
            if (a < least) { least = a; fpLiftTurn = turn; fpLiftHalf = i % 2 == 0 ? b.extents : new Vector3(b.extents.z, b.extents.y, b.extents.x); }
        }
        return true;
    }

    void DropLift()
    {
        if (fpFine != null) fpFine.box = null;
        if (fpLift != null) Destroy(fpLift.gameObject);
        if (fpLiftFrom != null) fpLiftFrom.gameObject.SetActive(true);
        fpLift = fpLiftFrom = null;
    }
}
