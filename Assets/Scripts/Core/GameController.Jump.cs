using UnityEngine;

// 깜짝 놀라는 일 (JumpRules, 3D 쪽 World/StoreWorld.Jump.cs · StoreWorld.Creeper.cs). 12-15
// 무엇이 어느 날 나오는지는 회차 씨앗과 배치로 하루를 시작할 때 정한다 (저장 파일은 그대로). 여기서는 언제 할지만.
// 내가 그 앞까지 가야 일어나므로, 안 가면 그날은 없다. 하나가 나오면 그 순찰의 다른 놀람 하나를 뺀다 (전체 양은 그대로).
public partial class GameController
{
    JumpRules.Day jumpToday = new JumpRules.Day();
    string jumpLeft = "";        // 이번 순찰에 아직 안 한 것 ("kind:level")
    string jumpExtra = "";       // 매장 덧 (JumpRules.InsideExtra): 이번 순찰에 아직 안 한 것
    float jumpExtraAt;
    bool jumpExtraNow;           // 봇이 시켰다: 다른 놀람이 끝나기를 기다리지 않는다
    string jumpForce;            // 봇·검사용: 순찰 중 이것을 곧바로
    float jumpTryAt;
    int jumpChores;              // 이번 순찰에서 마친 잡무 단계 (다가오는 것은 하나를 마친 뒤부터)

    // StartDay 에서 (UneaseStartDay 다음)
    void JumpStartDay()
    {
        var days = JumpRules.Plan(state.rackSeed, state.plan, PatrolKinds, UneaseRules.Plan(state.rackSeed, state.plan, PatrolKinds));
        jumpToday = state.day > 0 && state.day < days.Length ? days[state.day] : new JumpRules.Day();
        jumpLeft = "";
        jumpExtra = "";
        Debug.Log("[jump] D" + state.day + " inside=" + jumpToday.inside + " outside=" + jumpToday.outside + " extra=" + jumpToday.extra);
    }

    // BeginPatrol 에서 (UneaseBeginPatrol 다음)
    void JumpBeginPatrol()
    {
        jumpLeft = patrolOutside ? jumpToday.outside : jumpToday.inside;
        jumpTryAt = JumpRules.PatrolFirstSec;
        jumpChores = 0;
        jumpExtra = patrolOutside ? "" : jumpToday.extra;
        jumpExtraAt = JumpRules.ExtraFirstSec + Random.Range(0f, 25f);
        if (jumpExtra != "" && JumpRules.ExtraClash(UneaseRules.Kind(jumpExtra), jumpLeft, patrolActive.Keys)) jumpExtra = "";
        // 같은 것을 쓰는 매장 연출이 있는 날: 휴대폰 사진(photo_me)·창고 문 두드림(tag_door)
        string xk = UneaseRules.Kind(jumpExtra);
        if (xk == "phone_front" && setPiece == "photo_me" || xk == "silent_knob" && setPiece == "tag_door") jumpExtra = "";
        if (jumpLeft == "") return;
        // 전날 놓친 이상현상이 더해졌을 수 있다
        string kind = UneaseRules.Kind(jumpLeft);
        if (patrolOutside && JumpRules.Clash(kind, setPiece, patrolActive.Keys, uneaseToday.outside)) jumpLeft = "";
        if (kind == "cooler_burst" && patrolActive.ContainsKey("fridge_open")) jumpLeft = "";
        if (kind == "creeper" && (patrolActive.ContainsKey("standing_figure") || patrolActive.ContainsKey("unseen_steps"))) jumpLeft = "";
    }

    // Update 의 순찰 단계에서 (UpdateUnease 다음)
    void UpdateJump()
    {
        if (phase != Phase.Patrol || world == null || Caught) return;
        if (world.TakeCreeperCatch())
        {
            // 정신을 차려 보니 시간이 지나 있다 (그것 때문에 순찰이 바로 끝나지는 않게 15초는 남긴다)
            patrolElapsed = Mathf.Max(patrolElapsed, Mathf.Min(patrolElapsed + JumpRules.CreeperLoseSec, PatrolLimit - 15f));
            Dip();
            JumpDid();
            PatrolNote(Lang.T("정신을 차리니 바닥에 주저앉아 있었다. 시간이 꽤 지났다."));
        }
        var note = world.TakeJumpNote();
        if (note != null) PatrolNote(note);
        bool forced = !string.IsNullOrEmpty(jumpForce);
        if (forced && JumpRules.IsExtra(jumpForce)) { jumpExtra = jumpForce; jumpForce = null; jumpExtraAt = 0f; jumpExtraNow = true; forced = false; }
        if (forced) { jumpLeft = jumpForce; jumpForce = null; jumpTryAt = 0f; jumpChores = 1; }
        UpdateJumpExtra();
        if (jumpLeft == "" || (patrolElapsed < jumpTryAt && !forced)) return;
        jumpTryAt = patrolElapsed + 0.1f;
        if (ChoreBusy || !SetPieceCalm || (setPiece != "" && setPieceStage == 1)) return;
        string kind = UneaseRules.Kind(jumpLeft);
        if (kind == "creeper")
        {
            // 하나를 마쳤고 할 일이 더 남았을 때, 끝나기 한참 전에만
            if (jumpChores < 1 || PatrolLeft < 45f || !ChoresLeftHere()) return;
            if (!world.BeginCreeper(UneaseRules.Level(jumpLeft))) return;
        }
        else if (!world.Jump(kind, UneaseRules.Level(jumpLeft))) return;
        Debug.Log("[jump] D" + state.day + " " + jumpLeft + " t=" + patrolElapsed.ToString("F0") + " " + world.LastScareNote);
        jumpLeft = "";
        JumpDid();
    }

    // 매장 덧: 잡무 중이 아닐 때, 다른 놀람과 띄워서, 다가오는 것이 없을 때
    int extraPhotoSeq;

    void UpdateJumpExtra()
    {
        // phone_front: 사진이 오면 photo_me 와 같은 휴대폰 화면으로 띄운다 (GameController.SetPiece DrawSetPiecePhoto)
        if (world.ExtraPhotoSeq != extraPhotoSeq && world.ExtraPhoto != null)
        {
            extraPhotoSeq = world.ExtraPhotoSeq;
            if (setPiecePhoto != null && setPiecePhoto != world.ExtraPhoto) Destroy(setPiecePhoto);
            setPiecePhoto = world.ExtraPhoto;
            setPiecePhotoAt = GameTime.Now;
        }
        if (jumpExtra == "" || patrolElapsed < jumpExtraAt) return;
        jumpExtraAt = patrolElapsed + 0.15f;
        if (ChoreBusy || notesOpen || !SetPieceCalm || (setPiece != "" && setPieceStage == 1) || world.CreeperActive || world.ScareShowing || GazeLocked) return;
        if (!jumpExtraNow && patrolElapsed < scareQuietUntil) return;
        if (PatrolLeft < 25f && !jumpExtraNow) { jumpExtra = ""; return; }
        if (!world.Jump(UneaseRules.Kind(jumpExtra), UneaseRules.Level(jumpExtra))) return;
        Debug.Log("[jump] D" + state.day + " extra " + jumpExtra + " t=" + patrolElapsed.ToString("F0") + " " + world.LastScareNote);
        jumpExtra = "";
        jumpExtraNow = false;
        JumpDid();
    }

    void JumpDid()
    {
        scareLastAt = patrolElapsed;
        scareQuietUntil = Mathf.Max(scareQuietUntil, patrolElapsed + UneaseRules.QuietSec);
        if (scareTimes.Count > 0) scareTimes.RemoveAt(0);
    }

    // 매장 안(워크인·창고 밖)에 남은 일이 있다
    bool ChoresLeftHere()
    {
        foreach (var run in choresToday)
        {
            if (run.data.id == "walkin" || run.data.id == "backroom") continue;
            foreach (var d in run.done) if (!d) return true;
        }
        return false;
    }

    // E 로 다가오는 것을 겨눴다: 신고가 아니다. 적느라 눈을 뗀 사이 더 가까워진다. 신고 횟수도 쓰지 않는다
    bool ReportCreeper()
    {
        if (!world.CreeperAimed) return false;
        world.CreeperCloser();
        patrolMessage = Lang.T("적으려고 고개를 숙였다 들었다. …더 가까이 있다.");
        return true;
    }
}
