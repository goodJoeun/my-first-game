using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static SynthClips;

// 길 건너 자판기 (12-10 사용자: "거리에 있는 자판기를 통한 요소도 추가해 줘"). 자판기는 OutsideLayout.Vend (Editor/StoreExtras.Outside).
//  out_vend       공포 연출 (RunRules.SetPieceOutside). 바깥 순찰 중 자판기 쪽을 안 보는 사이 '덜컹' — 캔 떨어지는 소리가 이어진다.
//                 보면 자판기 불빛 앞에 누가 등을 지고 서서 버튼을 누르고 있다. 1: 계속 보면 자판기 불이 깜빡, 아무도 없다.
//                 2: 깜빡일 때마다 돌아서 있고, 다음엔 길 한가운데로 다가와 있고, 마지막에 없다. 그리고 발치로 캔이 굴러온다.
//  out_vend_cans  이상현상 A24. 자판기 앞에서 캔이 똑바로 한 줄로 서서 매장 쪽으로 도로를 건너온다 (어제 놓쳤으면 매장 앞 연석까지).
public partial class StoreWorld
{
    Renderer vendFace;

    static Vector3 VendFront { get { return OutsideLayout.Vend + new Vector3(0f, 0f, -0.36f); } }   // 자판기 앞면 바닥
    static Vector3 VendEye { get { return OutsideLayout.Vend + new Vector3(0f, 1.1f, -0.5f); } }     // 보는 자리 (앞에 선 사람의 등)

    Renderer VendFaceRenderer()
    {
        if (vendFace == null) { var g = GameObject.Find("Vend_Face"); if (g != null) vendFace = g.GetComponent<Renderer>(); }
        return vendFace;
    }

    void VendDrop(float vol)
    {
        ScareSound(VendFront + Vector3.up * 0.35f, VendClunk(), vol, 2f, 26f);
        ScareSound(VendFront + Vector3.up * 0.3f, CanHit(), vol * 0.45f, 2f, 22f);
    }

    // 지금 자판기 쪽을 보고 있다 (화면 가운데 가까이, 18m 안)
    bool VendLooked(Camera cam, Vector3 at, float angle)
    {
        if (cam == null) return false;
        var to = at - cam.transform.position;
        return to.magnitude < 18f && Vector3.Angle(cam.transform.forward, to) < angle && ScareSeen(at);
    }

    // ------------------------------------------------------------ out_vend (공포 연출)

    public bool VendFigure(int level)
    {
        var cam = Camera.main;
        if (cam == null || !outsideMode || VendFaceRenderer() == null) return false;
        var eye = cam.transform.position;
        float d = Flat(eye, OutsideLayout.Vend);
        if (eye.z < StoreLayout.FrontZ + 0.3f || d < 6f || d > 16f) return false;   // 매장 앞 인도·도로에서, 길 건너가 보이는 거리
        if (Vector3.Angle(cam.transform.forward, VendEye - eye) < 55f) return false;   // 안 보는 사이에
        Run(VendRun(level));
        LastScareNote = "out_vend L" + level + " d=" + d.ToString("F1");
        return true;
    }

    IEnumerator VendRun(int level)
    {
        var cam = Camera.main;
        var face = VendFaceRenderer();
        // 등을 지고 자판기 앞에 선다 (자판기 불빛에 검게 비친다)
        var ghost = Figure(storeRoot, VendFront + new Vector3(0.05f, 0f, -0.42f), 0f, FigureDark, ScareLayer);
        foreach (var c in ghost.GetComponentsInChildren<Collider>()) Destroy(c);
        scareProps.Add(ghost.gameObject);
        VendDrop(0.85f);
        // 덜컹, 덜컹 … 보러 올 때까지 (안 보면 20초 뒤 그친다)
        float seen = 0f, nextDrop = Time.time + Random.Range(1.6f, 2.4f);
        bool saw = false;
        for (float end = Time.time + 60f; Time.time < end && cam != null;)
        {
            Seek(VendEye, 17f, 1.2f, ScareGoing, 11f, 1f);
            seen = VendLooked(cam, VendEye, 16f) ? seen + Time.deltaTime : 0f;
            if (seen > 0.9f) { saw = true; break; }
            if (Time.time > nextDrop) { VendDrop(0.7f); nextDrop = Time.time + Random.Range(1.8f, 2.8f); }
            yield return null;
        }
        if (!saw)
        {
            if (ghost != null) Destroy(ghost.gameObject);
            setPieceNote = Lang.T("길 건너 자판기에서 캔 떨어지는 소리가 한참 났었다.");
            yield break;
        }
        LastScareNote = "out_vend_seen L" + level;
        var eyes = VendEye;
        Gaze(() => { if (ghost != null) eyes = ghost.position + Vector3.up * 1.3f; return eyes; }, 1.2f, ScareGoing, 11f);
        if (level < 2)
        {
            // 한참 보면 자판기 불이 깜빡, 없다. 덜컹 — 그리고 길 건너에서 캔 하나가 굴러와 발치에서 멈춘다
            yield return new WaitForSeconds(1.4f);
            yield return VendBlink(face, 0.22f);
            if (ghost != null) Destroy(ghost.gameObject);
            VendDrop(0.6f);
            yield return new WaitForSeconds(1.0f);
            bool rolled1 = false;
            yield return VendCanToFeet(cam, new Vector3(VendFront.x, 0f, VendFront.z), r => rolled1 = r);
            setPieceNote = rolled1
                ? Lang.T("자판기 앞에서 누가 버튼을 누르고 있었다. 깜빡하자 없었고, 캔이 굴러왔다.")
                : Lang.T("자판기 앞에서 누가 버튼을 누르고 있었다. 깜빡하자 없었다.");
            yield break;
        }
        // 2: 깜빡일 때마다 → 돌아서 나를 본다 → 길 한가운데 → 없다. 발치로 캔
        var me = cam.transform.position;
        yield return new WaitForSeconds(1.1f);
        yield return VendBlink(face, 0.2f);
        if (ghost != null) ghost.rotation = Quaternion.LookRotation(new Vector3(me.x - ghost.position.x, 0f, me.z - ghost.position.z));
        LastScareNote = "out_vend_turned L" + level;
        for (float w = 0f; w < 2.2f; w += Time.deltaTime) yield return null;
        yield return VendBlink(face, 0.26f);
        me = cam.transform.position;
        var road = Vector3.Lerp(new Vector3(VendFront.x, 0f, VendFront.z), new Vector3(me.x, 0f, me.z), 0.5f);
        road.z = Mathf.Clamp(road.z, OutsideLayout.SidewalkFar + 1.2f, OutsideLayout.RoadFar - 0.8f);
        road.y = road.z > OutsideLayout.SidewalkFar && road.z < OutsideLayout.RoadFar ? OutsideLayout.RoadY : 0f;
        if (ghost != null)
        {
            ghost.position = road;
            ghost.rotation = Quaternion.LookRotation(new Vector3(me.x - road.x, 0f, me.z - road.z));
        }
        LastScareNote = "out_vend_road L" + level;
        ScareSound(road + Vector3.up * 1.4f, BreathClip(), 0.55f, 1f, 14f);
        for (float w = 0f; w < 1.8f; w += Time.deltaTime) yield return null;
        yield return VendBlink(face, 0.3f);
        if (ghost != null) Destroy(ghost.gameObject);
        VendDrop(0.6f);
        yield return new WaitForSeconds(0.9f);
        bool rolled = false;
        yield return VendCanToFeet(cam, road, r => rolled = r);
        setPieceNote = rolled
            ? Lang.T("자판기 앞의 사람이 깜빡일 때마다 다가왔다. 그리고 캔이 굴러왔다.")
            : Lang.T("자판기 앞의 사람이 깜빡일 때마다 다가왔다. 마지막엔 없었다.");
    }

    // from 쪽(길 건너·도로)에서 캔 하나가 굴러와 발치에서 멈춘다. 굴러갈 자리가 없으면 굴리지 않는다
    IEnumerator VendCanToFeet(Camera cam, Vector3 from, System.Action<bool> done)
    {
        var me = cam.transform.position;
        var feet = new Vector3(me.x, 0f, me.z);
        var dir = new Vector3(from.x - feet.x, 0f, from.z - feet.z).normalized;
        var start = feet + dir * 3.2f;
        bool ok = OutsideLayout.Walkable(start) && OutsideLayout.Walkable(feet + dir * 1.5f);
        done(ok);
        if (ok) yield return OutsideCan(start, -dir, 0.75f);
    }

    // 자판기 앞면 불이 꺼졌다 켜진다 (한 번)
    IEnumerator VendBlink(Renderer face, float off)
    {
        VendLight(false);
        ScareSound(VendFront + Vector3.up * 1.2f, TubeTinkClip(), 0.4f, 1.5f, 20f);
        yield return new WaitForSeconds(off);
        VendLight(true);
    }

    void EndVend()
    {
        VendLight(true);
    }

    // 자판기 불: 스스로 빛나는 것(뒤판·형광등 띠·음료·가격표·버튼·아래 판)의 빛만 끈다. 음료와 선반은 어둠 속에 그대로 있다.
    // 12-12 에 앞면이 그림 한 장에서 입체 진열창으로 바뀌어 (Editor/StoreExtras.Vend) 그림 하나를 끄던 것을 바꿨다.
    List<Renderer> vendLit;
    MaterialPropertyBlock vendDark;
    void VendLight(bool on)
    {
        if (vendLit == null)
        {
            vendLit = new List<Renderer>();
            var face = VendFaceRenderer();
            var root = face != null ? face.transform.parent : null;
            if (root != null)
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    if (r.sharedMaterial != null && r.sharedMaterial.IsKeywordEnabled("_EMISSION")) vendLit.Add(r);
            vendDark = new MaterialPropertyBlock();
            vendDark.SetColor("_EmissionColor", Color.black);
        }
        foreach (var r in vendLit)
            if (r != null) r.SetPropertyBlock(on ? null : vendDark);
    }

    // ------------------------------------------------------------ out_vend_cans (이상현상 A24)

    // StoreWorld.Outside 의 이상현상 배치에서. 캔은 anomaly root 에 둔다 (놀람 소품처럼 순찰 시작 때 치우지 않게)
    void VendCans(string kind, Anomaly a, Transform root, bool back)
    {
        var from = new Vector3(VendFront.x + 0.05f, 0f, VendFront.z - 0.35f);
        var to = new Vector3(from.x + (back ? 2.4f : 1.1f), 0f, back ? OutsideLayout.SidewalkFar + 0.3f : 17.2f);   // 매장 출입문 쪽으로 조금 기울어
        float len = Vector3.Distance(from, to);
        int n = Mathf.Max(8, Mathf.RoundToInt(len / 0.42f));
        var dir = (to - from).normalized;
        for (int i = 0; i < n; i++)
        {
            var p = Vector3.Lerp(from, to, i / (float)(n - 1));
            float y = p.z > OutsideLayout.SidewalkFar && p.z < OutsideLayout.RoadFar ? OutsideLayout.RoadY : 0f;
            float r, half;
            var can = ScareCan(out r, out half);
            scareProps.Remove(can.gameObject);
            can.SetParent(root, true);
            can.position = new Vector3(p.x, y + half, p.z);
            can.rotation = Quaternion.LookRotation(-dir) * Quaternion.Euler(0f, Random.Range(-4f, 4f), 0f);   // 상표가 모두 매장 쪽
        }
        var mid = (from + to) / 2f;
        var tgt = Target(kind, a, root, new Vector3(mid.x, OutsideLayout.RoadY + 0.12f, mid.z), new Vector3(0.8f, 0.4f, len + 0.8f), Lang.T("캔"));
        tgt.transform.rotation = Quaternion.LookRotation(dir);
    }
}
