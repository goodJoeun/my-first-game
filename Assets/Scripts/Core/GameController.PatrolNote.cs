using UnityEngine;

// 순찰 중 이상한 일의 글 (12-10 사용자: "이상현상이 일어나는 것과 동시에 대화창에 그 내용이 나와서 긴장감이 덜하다").
// 일어나는 동안에는 아무 글도 띄우지 않는다. 확실히 끝나고(소리·깜빡임·형체가 다 사라지고) 잠깐 조용해진 뒤에
// '방금 그것을 알아챘다'는 짧은 한 줄만 띄운다. 한 일에 글이 여럿이면(신호 → 드러남) 나중 것이 앞의 것을 덮는다.
// 호출벨·출입문 차임·남은 시간처럼 지금 해야 할 일을 알리는 글은 여기를 거치지 않는다 (곧바로 띄운다).
public partial class GameController
{
    string patrolNote;              // 띄울 글
    float patrolNoteQuietAt;        // 마지막으로 무슨 일이 있었던 때 (Time.time). 조용한 틈은 여기서부터 센다
    float patrolNoteSince;          // 글이 처음 생긴 때: 너무 오래 끝나지 않으면 그래도 띄운다
    const float PatrolNoteQuietSec = 2.2f, PatrolNoteMaxHoldSec = 40f;

    // 이상한 일이 있었다: 끝나면 띄울 글
    void PatrolNote(string s)
    {
        if (string.IsNullOrEmpty(s)) return;
        if (patrolNote == null) patrolNoteSince = Time.time;
        patrolNote = s;
        patrolNoteQuietAt = Time.time;
    }

    void PatrolNoteClear() { patrolNote = null; }

    // 아직 끝나지 않았다: 연출이 드러나기를 기다리는 중(보러 오면 무언가 있다), 받은 사진을 보는 중, 매장 번호 전화가 울리는 중,
    // 3D 쪽 놀람·연출이 돌고 있다(불이 꺼졌다·형체가 서 있다·버스가 서 있다 …)
    bool PatrolNoteHeld
    {
        get
        {
            if (setPiece != "" && setPieceStage == 1) return true;
            if (GameTime.Now - setPiecePhotoAt < PhotoShowSec) return true;
            if (world != null && (world.ScareShowing || world.GazeLocked)) return true;
            return false;
        }
    }

    // Update 의 순찰 단계에서 (UpdateSetPiece 다음)
    void UpdatePatrolNote()
    {
        if (patrolNote == null) return;
        if (Caught || ChoreBusy || Time.time - setPieceFreeSince < 0.7f) return;   // 일을 마치고 고개를 돌릴 틈을 준 뒤
        bool old = Time.time - patrolNoteSince > PatrolNoteMaxHoldSec;
        if (PatrolNoteHeld && !old) { patrolNoteQuietAt = Time.time; return; }
        if (Time.time - patrolNoteQuietAt < PatrolNoteQuietSec) return;
        patrolMessage = patrolNote;
        patrolNote = null;
    }
}
