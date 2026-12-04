using System.Collections;
using UnityEngine;

// 퇴근길·집의 소리 (GameController.Home.cs). 화면은 글과 휴대폰뿐이라 발소리만 낸다.
//  follow: 내 발소리(운동화) 뒤로 조금 늦게 구두 소리가 따라오고, 내가 멈춘 뒤에 한 걸음 더 난다.
//  door  : 문밖 복도에서 구두 소리가 다가와 멈춘다.
public partial class StoreWorld
{
    Coroutine homeSteps;

    public void HomeSteps(string kind)
    {
        if (homeSteps != null) { StopCoroutine(homeSteps); homeSteps = null; }
        if (kind == "follow") homeSteps = StartCoroutine(HomeFollow());
        else if (kind == "door") homeSteps = StartCoroutine(HomeDoor());
    }

    IEnumerator HomeFollow()
    {
        var cam = Camera.main;
        if (cam == null) yield break;
        yield return new WaitForSecondsRealtime(1.2f);
        var t = cam.transform;
        for (int i = 0; i < 14; i++)
        {
            PlayFoot("plain", t.position + t.forward * 0.4f, 0.3f);
            yield return new WaitForSecondsRealtime(0.29f + Random.value * 0.03f);
            if (i >= 3) PlayFoot("office", t.position - t.forward * (5.5f - i * 0.15f), 0.22f + i * 0.01f);   // 조금 늦게, 조금씩 가까이
            yield return new WaitForSecondsRealtime(0.27f);
        }
        yield return new WaitForSecondsRealtime(0.9f);
        PlayFoot("office", t.position - t.forward * 3.2f, 0.36f);   // 내가 멈춘 뒤 한 걸음 더
        homeSteps = null;
    }

    IEnumerator HomeDoor()
    {
        var cam = Camera.main;
        if (cam == null) yield break;
        yield return new WaitForSecondsRealtime(2.4f);
        var t = cam.transform;
        for (int i = 0; i < 9; i++)
        {
            PlayFoot("office", t.position + t.right * (6f - i * 0.6f) + t.forward * 1.5f, 0.14f + i * 0.025f);
            yield return new WaitForSecondsRealtime(0.62f);
        }
        homeSteps = null;
    }
}
