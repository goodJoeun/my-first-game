using System;
using System.Collections.Generic;

// JSON 스키마는 D:\firstDay.pdf 의 이벤트 템플릿을 따른다.
// 필드 이름은 JSON 키(snake_case)와 동일하게 두었다. (JsonUtility 사용)

[Serializable]
public class Condition
{
    public int day;          // 0 이면 제한 없음
    public string flag;      // 이전 선택의 플래그
    public int risk_min;     // 위험도 하한
    public int day_max;      // 0 이면 상한 없음 (무작위 배치에서 이 날까지만 나온다)

    // d 일차가 day ~ day_max 안인가 (조건이 없으면 늘)
    public static bool InDays(Condition c, int d) { return c == null || (c.day <= d && (c.day_max <= 0 || d <= c.day_max)); }
}

[Serializable]
public class Appearance
{
    public string face;
    public string prop;
    public string steps;      // 발소리: plain(운동화) / shoes(구두) / heels(하이힐) / boots(작업화·장화) / slippers(슬리퍼). 비우면 plain
    public string sex;        // m / f (신분증 사진·주민번호)
    public int age;           // 대략 나이. 신분증을 따로 정하지 않으면 이 나이로 만든다
    public string[] marks;    // 얼굴의 점·흉터 (손님 기준 좌우): mole_left_cheek, mole_right_brow, scar_left_brow, mole_chin …
    public bool glasses;
    public string[] fx;
    public string dress;      // 눈에 보이는 차림 (StoreWorld.Dress.cs): stain(셔츠 얼룩) / blood(소매·바지의 피) / zombie(회색 분장) / wet(젖은 머리) / ghost(흰 천)
}

// 신분증. 비워 두면 손님 외형(나이·성별·점)으로 정상 신분증을 만든다 (IdCards.For).
// 판별 단서는 여기에 직접 넣는다: 존재하지 않는 생년월일, 사진 속 점 위치가 다름, 미성년자 생년.
[Serializable]
public class IdCard
{
    public string type;       // 주민등록증(기본) / 학생증
    public string name;
    public string birth;      // "1985.02.30" — 존재하지 않는 날짜도 그대로 적는다
    public string address;
    public string issued;     // "2019.05.14"
    public string school;     // 학생증
    public string[] marks;    // 사진 속 점·흉터. 비우면 손님 얼굴과 같다
    public string hair;       // short / long (비우면 성별 기본)
    public bool old_photo;    // 오래된 사진 (빛바램)
}

[Serializable]
public class Item
{
    public string id;
    public string name;
    public int qty;
    public bool restricted;  // 술·담배 (미성년자 판매 금지)
}

[Serializable]
public class Dialogue
{
    public string enter;
    public string pay;        // 계산 시작 시
    public string ask_id;     // 신분증을 요청하면
    public string stare_3s;
    public string idle_10s;
    public string on_sell;
    public string on_refuse;
    public string on_alarm;
    public string on_answer;  // 전화 등 이벤트용
    public string on_ignore;
    public string ask_last;   // '지난번에 뭐 사셨죠?' 대답. 비우면 실제 지난 구매로 대답한다 (진짜 단골)
    public AskLine[] ask;     // '말 걸기' 질문의 대답 (이 변형만). 없으면 NPC 기본 대답 (NpcData.ask)
}

// 손님의 부탁. 사람·괴물이 똑같이 한다. 사람의 부탁은 거절해도 대가가 없고, 괴물의 부탁을 들어주면 위험도 +
// 그리고 돌아보면 계산대 안쪽에 서 있다 (수칙 R06B).
// kind: microwave(전자레인지를 보고 기다림) / storage(창고 문까지 걸어갔다 옴) / key(화장실 열쇠) / charger(충전기)
//       — key·charger 는 계산대 밑 서랍을 내려다보며 찾는다 / transit(교통카드 충전, 금액을 직접 입력. 현금 손님만)
// 잡무 (Data/chores/*.json, PLAN_NEXT 4단계). 순찰하며 하는 일: 자리마다 F 로 일한다.
// 회차 배치(RunPlanner)가 날마다 두 개를 고르고, 가끔 이상 변형(odd)을 켠다.
[Serializable]
public class ChoreData
{
    public string id;
    public string label;        // 할 일 목록에 보이는 이름
    public int from_day;
    public string where;        // patrol: 매장 순찰 중
    public int pick;            // 날마다 steps 중 이만큼만 고른다 (0 이면 모두). 같은 잡무라도 날마다 하는 일이 다르다
    public bool ordered;        // 단계를 순서대로만 할 수 있다 (폐기: 빼야 등록, 택배: 확인해야 옮김)
    public ChoreStep[] steps;
    public ChoreOdd[] odds;
}

[Serializable]
public class ChoreStep
{
    public string id;
    public string label;        // 할 일 목록의 한 줄
    public string verb;         // 겨눴을 때 보이는 동작 (F: …)
    public float sec;
    public string busy;         // 하는 동안 보이는 글
    public int from_day;        // 이 날부터 고를 수 있다 (0 이면 잡무와 같이)
}

[Serializable]
public class ChoreOdd
{
    public string id;
    public int from_day;
    public string kind;         // 순찰 신고로 찾는 이상 변형 (StoreWorld.Activate). 비어 있으면 다른 방식 (폐기의 유통기한)
    public string label;        // 신고했을 때 보이는 이름
    public string text;         // 놓쳤을 때 정산 문구
    public string[] needs;      // 이 변형이 나오려면 그날 골라야 하는 단계 (pick 이 있는 잡무)
}

// 교대·인수인계 (Data/chores/handover.json): 출근 화면의 전 타임 알바의 말과 손글씨 메모 (12-11: 금고 시재 세기는 뺐다)
[Serializable]
public class HandoverData { public HandoverDay[] days; }

[Serializable]
public class HandoverDay
{
    public int day;
    public bool senior;         // 전 타임 알바가 있다 (말을 건넨다)
    public string[] lines;      // 전 타임 알바가 하는 말
    public string absent;       // 없을 때 한 줄
    public string memo;         // 인수인계 메모
    public string hand;         // 메모 글씨: senior(평소) / other(바뀐 글씨)
    public string sign;
    public bool wet;            // 메모 끝이 젖어 번져 있다
}

// 출근길 (Data/story/commute.json, PLAN_NEXT 5단계). 1·4·7일차는 버스 정류장에서 매장 문까지 걸어서 하루를 시작한다.
// 이야기 장치라 판단 근거가 아니다: 급여·위험도·엔딩과 상관없다.
[Serializable]
public class CommuteData { public CommuteDay[] days; }

[Serializable]
public class CommuteDay
{
    public int day;
    public string time;         // 화면 위에 보이는 시각 (23:48)
    public string caption;      // 걷기 시작할 때 한 줄 (속말)
    public string intro;        // 내리자마자 정류장 벽의 실종 전단을 보며 하는 한 줄 (12-12, 없으면 곧바로 걷는다)
    public int board;           // 정류장 벽 전단 수 (OutsideLayout.BoardSpots 앞에서부터)
    public float introSec;      // 전단 앞에 서 있는 시간 (초, 0 이면 5.5)
    public string arrive;       // 문 앞에 닿았을 때 한 줄 (없으면 바로 들어간다)
    public int posters;         // 실종 전단 수 (OutsideLayout.PosterSpots 앞에서부터)
    public bool posterSenior;   // 첫 전단이 전 타임 알바(하은)의 것
    public int[] lit;           // 불 켜진 창 (OutsideLayout.Windows 번호)
    public float fog;           // 안개 짙기 (0 이면 기본)
    public bool passerby;       // 길을 지나가는 사람이 있다
    public bool watcher;        // 길 건너편 불 켜진 창에 누가 서서 내려다본다
    public bool follower;       // 뒤에서 누가 따라온다 (볼 때는 멈춘다)
    public bool manager;        // 문 앞에서 점장이 수칙 노트를 건넨다
    public bool senior;         // 유리문 너머 계산대 안에 전 타임 알바(하은)가 있다
    public string[] lines;      // 점장이 하는 말
    public int give;            // 이 번호의 말이 나올 때 노트를 내민다
}

// 퇴근길·집 (Data/story/home.json, PLAN_NEXT 5단계). 정산 뒤 1~6일차의 짧은 장면. 급여·위험도·엔딩과 상관없다.
[Serializable]
public class HomeData
{
    public HomeDay[] days;
}

[Serializable]
public class HomeDay
{
    public int day;
    public string time;         // 화면 위 시각
    public string place;        // road(퇴근길) / room(집)
    public string[] lines;      // 속말
    public string[] mom;        // 엄마 문자
    public int missed;          // 엄마 부재중 전화
    public string reply;        // 내가 보내는 답 (비우면 답하지 않는다)
    public string steps;        // "" / follow(뒤에서 따라온다) / door(문밖에서 멈춘다)
}

// 점장 메신저 (Data/chores/messenger.json, PLAN_NEXT 4단계). 근무 중 휴대폰으로 점장 문자가 온다.
[Serializable]
public class MessengerData { public MessengerDay[] days; }

[Serializable]
public class MessengerDay
{
    public int day;
    public bool reads;          // 점장이 내 문자를 읽는다 (4일차부터 읽지 않는다: "1" 이 남는다)
    public string scold;        // 손님 앞에서 휴대폰을 오래 보면 오는 문자
    public MessengerMsg[] messages;
}

[Serializable]
public class MessengerMsg
{
    public string id;
    public string at;           // start / after:N / patrol / outside / patrol_end / outside_end / patrol_skip / outside_skip (둘러보지 않고 돌아옴) / neglect (손님을 그냥 두어 보냄) / queue / delivery / police
    public float delay;         // 그때부터 이만큼 뒤에 온다 (초)
    public string text;         // 비어 있으면 내가 먼저 보내는 문자 (replies 가 보낼 말)
    public string if_anomaly;   // 오늘 이 이상현상(kind)이 있을 때만
    public bool if_undone;      // 어제 남긴 잡무가 있을 때만
    public int life;            // 답할 수 있는 동안 (손님 수·순찰 수, 0 이면 2). 1 이면 지금 앞에 있는 손님 얘기다: 늦어지면 아예 오지 않는다
    public string cctv;         // 이 문자가 올 때 CCTV 에 비치는 것 (behind: 계산대 안쪽 내 뒤에 사람, StoreWorld.BellTrace.cs)
    public string answer;       // 내가 답하면 오는 점장 답장 (reply.answer 가 먼저)
    public MessengerReply[] replies;
}

[Serializable]
public class MessengerReply
{
    public string text;
    public string when;         // reported / clean: 방금 순찰에서 신고했을 때만·안 했을 때만 보낼 수 있는 말
    public int risk;            // 점장 번호로 온 이상한 문자를 따랐다 (수칙 R03)
    public string flag;
    public string answer;
}

[Serializable]
public class RequestData
{
    public string kind;
    public string line;      // 계산대 앞에 서자마자 하는 부탁
    public string done;      // 들어준 뒤
    public string refused;   // 거절하거나 모른 척 계산했을 때
    public string wrong;     // 교통카드: 금액을 틀렸을 때
    public int amount;       // 교통카드 충전 금액 (원)
    public Item item;        // 창고에서 꺼내 올 물건 (계산대에 놓여 찍어야 한다)
}

// '말 걸기' 질문 하나에 대한 대답. q: where(어디 다녀오세요?) / rain(밖에 비 와요?) / time(늘 이 시간에 오세요?)
[Serializable]
public class AskLine
{
    public string q;
    public string a;
}

[Serializable]
public class Kindness
{
    public string label;      // 버튼 문구 (예: 따뜻한 캔커피 건네기)
    public string text;       // 손님 반응
}

[Serializable]
public class Clue
{
    public string kind;       // appearance / id / item / dialogue / cctv / sound / time
    public string target;
    public string rule;       // 연결된 수칙 ID
    public int visibility;    // 1(숨은 단서) ~ 3(아주 분명)
    public string text;       // 관찰 패널에 보이는 문구
}

[Serializable]
public class Outcome
{
    public int risk;          // 위험도 증감
    public string[] flags;
    public bool correct;
}

[Serializable]
public class Outcomes
{
    public Outcome sell;
    public Outcome refuse;
    public Outcome alarm;
    public Outcome answer;
    public Outcome ignore;
    public Outcome see_off;   // 5일차 경찰을 배웅한다 (GameController.Police.cs)

    public Outcome Get(string choice)
    {
        switch (choice)
        {
            case "sell": return sell;
            case "refuse": return refuse;
            case "alarm": return alarm;
            case "answer": return answer;
            case "ignore": return ignore;
            case "see_off": return see_off;
        }
        return null;
    }
}

[Serializable]
public class Replay
{
    public string text;
}

[Serializable]
public class Direction
{
    public string bgm;
    public string idle_10s_fx;
}

[Serializable]
public class TextVariant
{
    public string flag;       // 비어 있으면 기본 문구
    public string served;     // 이 단골(npc)이 그날 진짜로 와서 계산까지 했을 때만 (위장은 안 친다, 12-19 스토리 점검)
    public string text;
}

[Serializable]
public class EventData
{
    public string id;               // D{날}_{순번}_{이름}
    public string type;             // normal / regular / trap / mimic / disguise / event / briefing / settle
    public string truth;            // human / mimic / none
    public string label;            // 화면에 표시되는 이름 (정체를 드러내지 않는다)
    public string npc;              // 이 대사 변형의 주인 NPC (Data/npcs). 비면 고정 이벤트
    public bool trap;               // 함정: 수상해 보이지만 사람
    public bool minor;              // 미성년자
    public bool suspicious;         // 받으면 안 되는 전화
    public Kindness kindness;       // 친절 행동 (윤 간호사)
    public string[] tags;           // 풀 슬롯 선택용
    public Condition condition;
    public Appearance appearance;
    public string[] look;           // 외형 설명 (관찰 패널)
    public Item[] items;
    public string payment;
    public string cash;             // "same_serial": 낸 지폐의 일련번호가 모두 같다 (Banknotes, 수칙 R04)
    public IdCard card;             // 신분증 (비우면 외형으로 만든다)
    public bool no_id;              // 신분증을 보여 주지 않는다 (집에 두고 옴 등)
    public Dialogue dialogue;
    public Clue[] clues;
    public string[] choices;
    public Outcomes outcomes;
    public Replay replay;
    public Direction direction;
    public string cctv;
    public string answer_label;     // 전화가 아닌 이벤트의 선택지 글 (비우면 "전화 받기" / "무시하기")
    public string ignore_label;
    // 포스기 단서 (6일차부터, 수칙 R04B): zero_price(찍으면 0원) / double_scan(한 번 찍었는데 두 번 찍힘) / clock_off(포스기 시계가 벽시계와 다름)
    public string pos;
    // 손님의 부탁 (PLAN_NEXT 3-3). 비어 있으면(kind 없음) 부탁하지 않는다.
    public RequestData request;
    // 물류 입고 (type "delivery", PLAN_NEXT 4단계): 송장 줄과 송장에 없는 상자 수
    public DeliveryData delivery;
    // 머무는 손님 (PLAN_NEXT 4단계): 팔고 나면 바로 나가지 않는다. ramen: 온수기 앞에 서서 컵라면을 먹는다 / parasol: 문밖 파라솔 탁자에 앉아 술을 마신다.
    // 사람만, 정답이 판매인 손님만 (StoreWorld.Stay.cs, RunRules.StayCustomers). 판단·엔딩에는 상관없다.
    public string stay;

    // briefing
    public string narration;
    public string memo;
    public string radio;

    // settle
    public TextVariant[] manager_texts;
    public string regular_news;
    // 12-19: 그날 온 단골에 따라 고르는 단골 근황·정산 나레이션 (앞에서부터 맞는 첫 것). 없으면 regular_news·narration 그대로
    public TextVariant[] regular_texts;
    public TextVariant[] narration_texts;
}

[Serializable]
public class Slot
{
    public string time;
    public string @fixed;      // 고정 슬롯
    public string[] choice;    // 골라 쓰는 슬롯: 회차 배치가 이 가운데 하나를 고른다 (1일차, 12-10). 같은 이벤트·같은 NPC 는 하루에 한 번
    public string pool;        // 풀 슬롯 (손님 유형)
    public string[] tags;
}

[Serializable]
public class Difficulty
{
    public int customers;
    public int mimics;          // 닮은 것 수 (하한)
    public int mimics_max;      // 0 이면 mimics 와 같다
    public int traps;           // 함정 수 (하한)
    public int traps_max;       // 0 이면 traps 와 같다
    public int clue_visibility; // 1(미묘함) ~ 3(아주 분명). 단서 표시의 상한으로 쓴다
    public int anomalies;       // 순찰 때 이상현상 수 (하한)
    public int anomalies_max;   // 0 이면 anomalies 와 같다
    public int outside;         // 바깥 순찰 때 이상현상 수 (하한)
    public int outside_max;     // 0 이면 outside 와 같다

    // 상한 (…_max 가 0 이거나 하한보다 작으면 하한)
    public int MimicsMax { get { return Math.Max(mimics, mimics_max); } }
    public int TrapsMax { get { return Math.Max(traps, traps_max); } }
    public int AnomaliesMax { get { return Math.Max(anomalies, anomalies_max); } }
    public int OutsideMax { get { return Math.Max(outside, outside_max); } }
}

// 순찰 때 찾아야 하는 이상현상. 연출은 StoreWorld.Patrol 의 kind 별 코드가 맡는다.
[Serializable]
public class AnomalyData
{
    public string id;
    public string kind;         // RunRules.AnomalyKinds (매장) 또는 OutsideKinds (바깥) 중 하나
    public string area;         // "outside" 면 바깥 순찰, 비어 있으면 매장 순찰
    public int day;             // 이 날부터 나온다
    public string label;        // 신고했을 때 보이는 이름
    public string text;         // 놓쳤을 때 정산 리플레이 문구
}

[Serializable]
public class DayData
{
    public int day;
    public string briefing;
    public Difficulty difficulty;
    public Slot[] slots;
    public string[] finale;    // 모든 슬롯 뒤에 오는 마지막 손님 후보 (회차마다 그중 하나). 회차 배치(RunPlanner)에는 들어가지 않는다
    public string settle;
}

[Serializable]
public class RuleData
{
    public string id;
    public int day;
    public string title;      // 수칙 노트에 보이는 짧은 제목
    public string act;        // 무엇을 하는 수칙인지: alarm(비상벨) / refuse(벨 없이 거절) / nosale(판매 금지) / ignore(받지 않음) / patrol(순찰 기준) / note
    public string kind;       // 수칙 노트의 쪽: rule(살아남는 수칙: 판별·전화·마지막 밤) / duty(하는 일: 순찰·잡무·물류·교대) (PLAN_STEAM 5-2)
    public string[] points;   // 짧은 항목들 (<b> 로 핵심 낱말을 굵게)
    public string[] cues;     // 간단히 보기(수칙 노트 기본)의 더 짧은 항목들. 없으면 points. 판단에 필요한 조건은 빼지 않는다
    public int[] pointDays;   // points 의 줄마다 노트에 나오기 시작하는 날 (없거나 0 이면 수칙의 day). 그 줄이 가리키는 일이 처음 생기는 날보다 늦으면 안 된다 (DataCheck, PLAN_RELEASE 3-3)
    public int[] cueDays;     // cues 의 줄마다 같은 것
    public string text;       // 원문 (요약의 바탕, 화면에는 나오지 않는다)
    public bool hidden;

    // 줄 i 가 노트에 나오기 시작하는 날
    public int LineDay(bool cue, int i)
    {
        var d = cue ? cueDays : pointDays;
        return d != null && i < d.Length && d[i] > day ? d[i] : day;
    }
}

[Serializable]
public class NpcData
{
    public string id;
    public string label;
    public string kind;         // regular / minor / trap / normal / monster
    public string recall;       // 단골: '지난번에 뭐 사셨죠?' 대답. {items} 자리에 지난 구매 품목
    public string recall_refused; // 지난번에 거절당했을 때
    public AskLine[] ask;         // '말 걸기' 기본 대답 (사람처럼. 괴물의 말실수는 GameController.Talk 가 정한다)
}

[Serializable]
public class EndingData
{
    public string id;           // suspension / takeover / fired / receiver / manager / regulars / happy / ordinary
    public string title;
    public string text;
    public string hint;
}

// 포스기 가격표 (Data/goods/prices.json). 품목 이름(name)이 맞는 줄이 먼저, 없으면 id 가 같은 줄.
[Serializable]
public class GoodsPrice
{
    public string id;
    public string name;       // 비우면 그 id 의 모든 이름
    public int price;
    public string promo;      // "1+1" / "2+1" / 비우면 행사 없음
}

[Serializable]
public class GoodsPriceList
{
    public GoodsPrice[] goods;
}

// 담배 진열장의 담배 (가상의 상표). 같은 상표(family) 안에서는 갑 색(color)이 서로 다르다.
[Serializable]
public class CigaretteBrand
{
    public string family;     // 한강
    public string variant;    // 블루
    public string color;      // 파란 (손님이 '한강 중에 파란 갑'처럼 말한다)
    public float r, g, b;     // 갑 색
}

[Serializable]
public class CigaretteList
{
    public CigaretteBrand[] brands;
}

[Serializable]
public class DeliveryLine
{
    public string name;       // 송장의 품목 ("음료")
    public int boxes;         // 상자 수
}

[Serializable]
public class DeliveryData
{
    public DeliveryLine[] lines;
    public int extra;         // 송장에 없는 상자 (안에서 소리가 난다, 수칙 R14)
    public int Listed { get { int n = 0; if (lines != null) foreach (var l in lines) n += l.boxes; return n; } }
}

[Serializable]
public class DayPlan
{
    public int day;
    public List<string> customers = new List<string>();
    public string phone;
    public List<string> anomalies = new List<string>();   // 순찰 때 나올 이상현상 ID
    public bool empty_store, empty_outside;               // 이상 없는 순찰 (그 순찰엔 이상현상이 없다. 예전 저장 파일은 false)
    public List<string> chores = new List<string>();      // 순찰 때 할 잡무 ID (이상 변형이 있으면 "waste:back")
    public string delivery;                               // 물류 입고 이벤트 ID (3일차부터 하루 한 번, 손님 슬롯과 따로)
    // 그 날 슬롯을 채울 순서 (이벤트 ID, 순찰은 "@patrol"). 시간대는 날짜 JSON 의 슬롯 시간을 순서대로 쓴다.
    // 비어 있으면 날짜 JSON 의 슬롯 순서를 그대로 쓴다 (예전 저장 파일).
    public List<string> sequence = new List<string>();
    // 공포 연출 (12-07, PLAN_STEAM 2-1): 회차를 새로 시작할 때 RunRules.PlanSetPieces 가 7일치를 한 번에 정한다 ("" 이면 그 순찰엔 없다).
    // setpiece_planned 가 false 면 예전 저장 파일이라 그날그날 RunRules.SetPiece 로 고른다 (JsonUtility 는 null 문자열도 "" 로 남겨 따로 둔다)
    public string setpiece_store = "", setpiece_outside = "";
    public bool setpiece_planned;
}

[Serializable]
public class NpcMemory
{
    public string npc;
    public int day;
    public string items;
    public bool sold;
}

[Serializable]
public class GameState
{
    public int day = 1;
    public int risk;
    public List<string> flags = new List<string>();
    public List<string> followups = new List<string>();

    // 7일 회차: 날마다 나올 손님과 전화 (새로 시작할 때 RunPlanner 가 정한다)
    public List<DayPlan> plan = new List<DayPlan>();
    public List<NpcMemory> memories = new List<NpcMemory>();

    // 엔딩 판정용 누적 값 (RunTracker 가 갱신한다)
    public int customers_met;
    public int customers_wrong;
    public int monsters_met;
    public int monster_served_count;
    public int misjudged_human_count;
    public int suspicious_calls_answered;
    public bool minor_restricted_sale;   // 한 번이라도 (엔딩은 minor_restricted_sales 로 센다)
    public int minor_restricted_sales;
    public int regulars_met;
    public int regulars_wrong;
    public string yoon_gift;       // 진짜 윤 간호사에게 마지막으로 건넨 것 (핫팩·캔커피). 5일차 경찰이 꺼낸다
    public string ending;
    public List<string> returning = new List<string>();   // 놓친 이상현상 ID: 다음 날 같은 순찰에 다시 나온다 (RunRules.ReturnMax)
    public List<string> undone = new List<string>();      // 어제 남긴 잡무 ID (GameController.PatrolSkip.cs)
    public int rackSeed;           // 담배 진열장 배치 (날마다 이 값과 날짜로 섞는다)
    // 놀람 (12-07, PLAN_STEAM 2-4): 오늘·어제 나온 종류 (순찰·잡무 중·계산대 모두, "flicker" 처럼 종류 이름만). 어제 것은 다른 것이 있으면 안 나온다
    public List<string> scaresToday = new List<string>(), scaresYesterday = new List<string>();
    // 공포 연출 (12-07, PLAN_STEAM 2-2): 이 회차에 보여 준 연출과 단계 ("counter_me:2"). 다시 나오면 한 단계 위 (GameController.SetPiece.cs)
    public List<string> setPiecesShown = new List<string>();

    public bool all_correct { get { return customers_met > 0 && customers_wrong == 0; } }
    public bool regulars_all_correct { get { return regulars_met > 0 && regulars_wrong == 0; } }
    public bool monsters_expelled_all { get { return monsters_met > 0 && monster_served_count == 0; } }

    public DayPlan PlanFor(int d)
    {
        foreach (var p in plan) if (p.day == d) return p;
        return null;
    }

    public NpcMemory MemoryOf(string npc)
    {
        foreach (var m in memories) if (m.npc == npc) return m;
        return null;
    }

    public bool Has(string flag) { return !string.IsNullOrEmpty(flag) && flags.Contains(flag); }
    public void Add(string flag) { if (!string.IsNullOrEmpty(flag) && !flags.Contains(flag)) flags.Add(flag); }
}
