using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 순찰 이상현상 unseen_steps (12-08, A23 '혼자 찍히는 발자국'): 아무도 없는데 구두 소리와 함께 발자국이 하나씩 찍혀 나간다.
//  - 왼쪽·오른쪽 통로 하나를 계산대 쪽 ↔ 출입문 쪽으로 오간다. 끝에 닿으면 잠깐 서 있다가 돌아선다.
//    어제 놓쳤으면(Returning) 계산대 바로 앞 손님 자리를 오간다.
//  - 늘 열한 걸음쯤만 남는다: 오래된 자국일수록 옅어지고 가장 오래된 것은 지워진다. 발소리는 손님 구두 소리(office)와 같다.
//  - 내가 1.3m 안에 서 있으면 그 앞에서 멈춘다. 잠깐 서 있다가 돌아서 간다 (나를 지나가지 않는다).
//  - 판정 영역은 오가는 길 전체의 바닥이다 (지금 자국이 없는 곳을 겨눠도 맞다). 신고하면 자국이 지워지고 소리가 멎는다.
//  - 젖은 발자국(wet_footprints)·대걸레 자국·신발 잡무 변형과는 같은 날 나오지 않는다 (RunRules.AnomalyClash·ChoreOddClash).
public partial class StoreWorld
{
    const int UnseenKeep = 11;
    const float UnseenStride = 0.6f, UnseenStepSec = 0.62f, UnseenStopDist = 1.3f;

    void UnseenSteps(Anomaly a, Transform root, string kind)
    {
        Vector3 from, to;
        if (Returning(kind))
        {
            from = new Vector3(-3.0f, 0f, 1.55f);
            to = new Vector3(-1.0f, 0f, 1.55f);
            where[kind] = Lang.T("계산대 앞 손님 자리");
        }
        else
        {
            // 옆 통로 넷 중 하나 (12-14 곤돌라 4줄). 안쪽 통로는 출입문 쪽 끝에 아이스크림 냉동고가 있어 조금 일찍 끝난다
            var sides = new[] { StoreLayout.LeftAisleX, StoreLayout.LeftInnerAisleX, StoreLayout.RightInnerAisleX, StoreLayout.RightAisleX };
            float x = sides[Random.Range(0, sides.Length)];
            bool inner = x == StoreLayout.LeftInnerAisleX || x == StoreLayout.RightInnerAisleX;
            from = new Vector3(x, 0f, 2.2f);
            to = new Vector3(x, 0f, inner ? 7.5f : 8.0f);
            if (Random.value < 0.5f) { var t = from; from = to; to = t; }   // 출입문 쪽에서 걸어오기도 한다
            where[kind] = AisleName(x);
        }
        var dir = (to - from).normalized;
        var box = Target(kind, a, root, (from + to) / 2f + Vector3.up * 0.1f, new Vector3(0.8f, 0.3f, Vector3.Distance(from, to) + 0.8f), Lang.T("바닥"));
        box.transform.rotation = Quaternion.LookRotation(dir);
        StartCoroutine(UnseenWalk(root, from, to));
    }

    IEnumerator UnseenWalk(Transform root, Vector3 from, Vector3 to)
    {
        var prints = new List<Renderer>();
        var block = new MaterialPropertyBlock();
        Vector3 pos = from;
        bool forward = true, left = Random.value < 0.5f;
        int n = 0;
        yield return new WaitForSeconds(Random.Range(0.4f, 2.0f));
        while (root != null)
        {
            var goal = forward ? to : from;
            var d = goal - pos;
            d.y = 0f;
            if (d.magnitude < UnseenStride * 0.5f)
            {
                yield return new WaitForSeconds(Random.Range(1.4f, 2.8f));   // 끝에서 잠깐 서 있다가 돌아선다
                forward = !forward;
                continue;
            }
            var step = d.normalized;
            var next = pos + step * Mathf.Min(UnseenStride, d.magnitude);
            var me = Camera.main;
            if (me != null && Flat(me.transform.position, next) < UnseenStopDist)
            {
                yield return new WaitForSeconds(1.8f);   // 내 바로 앞에서 멈춘다
                me = Camera.main;
                if (root == null) yield break;
                if (me != null && Flat(me.transform.position, next) < UnseenStopDist) forward = !forward;   // 비키지 않으면 돌아선다
                continue;
            }
            pos = next;
            var side = Vector3.Cross(Vector3.up, step) * (left ? -0.11f : 0.11f);
            var at = new Vector3(pos.x + side.x, 0.0055f + (n % 4) * 0.0004f, pos.z + side.z);   // 오가며 겹쳐 찍혀도 깜빡이지 않게 높이를 조금씩
            var go = Print(root, "shoe", at, Quaternion.Euler(0f, left ? -5f : 5f, 0f) * step, left, 1f);
            PlayFoot("office", pos, 1f);
            prints.Add(go.GetComponent<Renderer>());
            if (prints.Count > UnseenKeep) { if (prints[0] != null) Destroy(prints[0].gameObject); prints.RemoveAt(0); }
            for (int i = 0; i < prints.Count; i++)
            {
                var r = prints[i];
                if (r == null || r.sharedMaterial == null) continue;
                float age = (prints.Count - 1 - i) / (float)UnseenKeep;   // 0 = 막 찍힌 자국
                var c = r.sharedMaterial.HasProperty("_BaseColor") ? r.sharedMaterial.GetColor("_BaseColor") : Color.black;
                c.a *= Mathf.Pow(1f - age, 1.4f);
                block.SetColor("_BaseColor", c);
                block.SetColor("_Color", c);
                r.SetPropertyBlock(block);
            }
            left = !left;
            n++;
            yield return new WaitForSeconds(UnseenStepSec * Random.Range(0.92f, 1.1f));
        }
    }
}
