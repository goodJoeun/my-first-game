using UnityEngine;

// 다 보기 전에는 돌아가지 못한다 (12-14 사용자: "그걸 다 보기 전에는 R을 눌러도 '할 일이 남아서 아직 돌아가면 안된다'가 뜨도록").
// 고개를 돌려 보여 주는 쪽은 World/StoreWorld.Gaze.cs. 여기서는 R 을 막는 때와, 고개가 잡힌 동안 멈추는 것.
// 신고로 찾는 이상현상·등 뒤의 형체는 막지 않는다: 찾아내는 것(보지 않는 것)이 놀이라서 알려 주지 않는다.
// 순찰 제한 시간이 다 되면 그래도 끝난다 (갇히지 않는다).
public partial class GameController
{
    const float PhotoLookSec = 3.5f;   // photo_me: 받은 사진을 적어도 이만큼은 본다
    float stayAskedAt = -99f;

    bool GazeLocked { get { return world != null && world.GazeLocked; } }

    // 일어나는 중이거나, 신호가 나서 보러 가야 한다
    bool MustStay
    {
        get
        {
            if (world == null || Caught) return false;
            return world.MustWitness || setPieceStage == 1 && setPiece != "" || PrankCalling || slamNoteAt > 0f || PostersToSee
                   || GameTime.Now - setPiecePhotoAt < PhotoLookSec;
        }
    }

    // 워크인에서 두드리는 소리를 들었는데 유리의 전단을 아직 안 봤다
    bool PostersToSee
    {
        get
        {
            return postersKnocked && !postersSeenTold
                   && (postersKnockAt > 0f || patrolActive.ContainsKey("walkin_posters") || oddsPending.Exists(o => o.kind == "walkin_posters"));
        }
    }

    // R 을 눌렀다: 아직이면 한 줄과 함께 그쪽으로 고개를 돌려 준다
    bool StayToSee()
    {
        if (!MustStay) return false;
        if (GameTime.Now - stayAskedAt > 1.2f)
        {
            stayAskedAt = GameTime.Now;
            patrolMessage = Lang.T("할 일이 남아서 아직 돌아가면 안 된다.");
            shownPatrolMessage = null;   // 같은 문구여도 다시 띄운다
            world.PointAtWitness();
        }
        return true;
    }

    // Update 의 순찰 단계에서 (SetPatrolInput 바로 전)
    void UpdateWitness()
    {
        world.GazeHeld = notesOpen || phoneOpen || ChoreBusy || eatOpen || Caught;
        if (GazeLocked && chimeRung && !chimeLate) chimeDeadline += Time.deltaTime;
        // 보러 가야 하는 것: 가까이 가면 그쪽으로 고개가 돌아간다
        if (PostersToSee && patrolActive.ContainsKey("walkin_posters")) world.SeekMyPosters();
        if (prankStage == 1 || prankStage == 3 || prankStage == 5) world.SeekBell();
        if (setPieceStage == 1 && !ScareBlocked)
        {
            if (setPiece == "counter_me") world.SeekCounterMe();
            else if (setPiece == "out_glass_writing") world.SeekGlassWriting();
        }
    }
}
