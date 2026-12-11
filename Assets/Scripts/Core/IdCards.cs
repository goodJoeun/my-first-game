using System.Collections.Generic;

// 손님이 보여 주는 신분증을 정한다.
// 이벤트에 card 가 없으면 손님 외형(나이·성별·점)으로 정상 신분증을 만들고,
// card 가 있으면 비어 있는 칸만 기본값으로 채운다. 단골은 위장한 것도 진짜와 같은 신분증을 낸다.
public static class IdCards
{
    public const int Year = 2026;                 // 게임 속 올해
    public const int AdultBornBy = Year - 19;     // 술·담배: 이 해까지 태어난 사람만 (연 나이 19세)

    static readonly Dictionary<string, string> RegularNames = new Dictionary<string, string>
    {
        { "park", Lang.K("박준호") }, { "yoon", Lang.K("윤서연") }, { "choi", Lang.K("최동석") },
    };
    static readonly string[] Surnames = { Lang.K("김"), Lang.K("이"), Lang.K("박"), Lang.K("정"), Lang.K("강"), Lang.K("조"), Lang.K("윤"), Lang.K("장"), Lang.K("임"), Lang.K("한"), Lang.K("오"), Lang.K("서"), Lang.K("신"), Lang.K("권"), Lang.K("황"), Lang.K("안"), Lang.K("송"), Lang.K("류"), Lang.K("홍") };
    static readonly string[] MaleNames = { Lang.K("민수"), Lang.K("정호"), Lang.K("성민"), Lang.K("지훈"), Lang.K("현우"), Lang.K("동현"), Lang.K("상철"), Lang.K("영수"), Lang.K("재석"), Lang.K("태윤"), Lang.K("준영"), Lang.K("병철"), Lang.K("우진"), Lang.K("승호") };
    static readonly string[] FemaleNames = { Lang.K("지영"), Lang.K("수진"), Lang.K("미경"), Lang.K("은정"), Lang.K("하은"), Lang.K("서영"), Lang.K("혜진"), Lang.K("민지"), Lang.K("윤희"), Lang.K("정숙"), Lang.K("다은"), Lang.K("예린"), Lang.K("순자"), Lang.K("경희") };
    static readonly string[] Addresses =
    {
        Lang.K("서울특별시 중랑구 면목로 312길 7"), Lang.K("서울특별시 노원구 동일로 1421"), Lang.K("서울특별시 성북구 보문로 34가길 15"),
        Lang.K("서울특별시 동대문구 왕산로 28길 9"), Lang.K("서울특별시 강북구 도봉로 87길 22"), Lang.K("경기도 의정부시 평화로 541번길 3"),
        Lang.K("서울특별시 광진구 자양로 13길 41"), Lang.K("서울특별시 중랑구 망우로 46길 18"),
    };

    // 발급처·직인에 쓰는 주소 조각 (Issuer 가 주소에서 잘라 Lang.T 로 옮긴다. 번역 표가 모으도록 여기 적는다: LangCheck)
    static readonly string[] AddressParts =
    {
        Lang.K("서울특별시"), Lang.K("경기도"), Lang.K("중랑구"), Lang.K("노원구"), Lang.K("성북구"), Lang.K("동대문구"), Lang.K("강북구"),
        Lang.K("광진구"), Lang.K("의정부시"), Lang.K("의정부"), Lang.K("시"),
    };

    public static readonly Dictionary<string, string> MarkNames = new Dictionary<string, string>
    {
        { "mole_left_cheek", Lang.K("왼쪽 뺨에 점") }, { "mole_right_cheek", Lang.K("오른쪽 뺨에 점") },
        { "mole_left_brow", Lang.K("왼쪽 눈썹 위에 점") }, { "mole_right_brow", Lang.K("오른쪽 눈썹 위에 점") },
        { "scar_left_brow", Lang.K("왼쪽 눈썹에 흉터") }, { "scar_right_brow", Lang.K("오른쪽 눈썹에 흉터") },
        { "mole_chin", Lang.K("턱에 점") },
    };

    // 신분증이 없으면 null.
    public static IdCard For(EventData e)
    {
        if (e == null || e.no_id || !RunRules.IsCustomer(e)) return null;
        var ap = e.appearance ?? new Appearance();
        // 단골은 NPC 로 만든다 → 위장한 것도 진짜와 똑같은 신분증
        string key = RunRules.IsRegular(e.npc) ? e.npc : e.type == "finale" ? "finale" : e.id;   // 마지막 손님(점장)은 변형이 달라도 같은 신분증
        var rng = new System.Random(StableHash(key));
        bool female = ap.sex == "f";
        int age = ap.age > 0 ? ap.age : 35;

        var src = e.card;
        bool hasCard = src != null && (!string.IsNullOrEmpty(src.birth) || !string.IsNullOrEmpty(src.type));
        var c = new IdCard();
        c.type = hasCard && !string.IsNullOrEmpty(src.type) ? src.type : Lang.T("주민등록증");

        int month = rng.Next(1, 13);
        int day = rng.Next(1, DaysIn(month) + 1);
        c.birth = hasCard && !string.IsNullOrEmpty(src.birth) ? src.birth : (Year - age) + "." + month.ToString("00") + "." + day.ToString("00");

        string name;
        if (RegularNames.TryGetValue(e.npc ?? "", out name)) name = Lang.T(name);
        else
            name = Lang.F("name|{0}{1}", Lang.T(Surnames[rng.Next(Surnames.Length)]), Lang.T(female ? FemaleNames[rng.Next(FemaleNames.Length)] : MaleNames[rng.Next(MaleNames.Length)]));   // 영어는 "{0} {1}"
        c.name = hasCard && !string.IsNullOrEmpty(src.name) ? src.name : name;
        c.address = hasCard && !string.IsNullOrEmpty(src.address) ? src.address : Lang.T(Addresses[rng.Next(Addresses.Length)]);

        int born = BirthYear(c.birth);
        int issuedYear = System.Math.Min(Year - 1, System.Math.Max(born + 17, 2004) + rng.Next(0, 12));
        c.issued = hasCard && !string.IsNullOrEmpty(src.issued) ? src.issued
            : issuedYear + "." + rng.Next(1, 13).ToString("00") + "." + rng.Next(1, 29).ToString("00");
        c.school = hasCard ? src.school : null;
        c.marks = hasCard && src.marks != null && src.marks.Length > 0 ? src.marks : (ap.marks ?? new string[0]);
        c.hair = hasCard && !string.IsNullOrEmpty(src.hair) ? src.hair : (female ? "long" : "short");
        c.old_photo = hasCard && src.old_photo;
        return c;
    }

    // 안경을 썼나: 사건 자료(glasses·prop 안경), 또는 얼굴 사진이 안경을 쓴 사람. 사진에서 만든 모델은 텍스처에 테가 그려져
    // 늘 안경을 썼으므로, 테를 지운 얼굴(CharacterModels.GlassesErased)도 사건 자료와 상관없이 3D 테를 쓴다 (점장: 사건 자료엔 안경이 없다)
    public static bool Glasses(EventData e)
    {
        return e != null && e.appearance != null && (e.appearance.glasses || e.appearance.prop == "glasses" || IdPhoto.PaintedGlasses(e.appearance.face));
    }

    // 주민번호 앞자리와 성별 자리: 850230-1******
    public static string Number(IdCard c, string sex)
    {
        var p = c.birth.Split('.');
        string yymmdd = p.Length == 3 && p[0].Length == 4 ? p[0].Substring(2) + p[1] + p[2] : "000000";
        int born = BirthYear(c.birth);
        int g = (born >= 2000 ? 3 : 1) + (sex == "f" ? 1 : 0);
        return yymmdd + "-" + g + "******";
    }

    public static int BirthYear(string birth)
    {
        int y;
        if (!string.IsNullOrEmpty(birth) && birth.Length >= 4 && int.TryParse(birth.Substring(0, 4), out y)) return y;
        return 0;
    }

    // 이름의 한자 (실제 신분증처럼 "박준호(朴俊浩)"). 표에 없는 글자가 있으면 null — 한글 이름만 적는다.
    static readonly Dictionary<char, char> HanjaOf = new Dictionary<char, char>
    {
        { '김', '金' }, { '이', '李' }, { '박', '朴' }, { '정', '鄭' }, { '강', '姜' }, { '조', '趙' }, { '윤', '尹' }, { '장', '張' }, { '임', '林' }, { '한', '韓' },
        { '오', '吳' }, { '서', '徐' }, { '신', '申' }, { '권', '權' }, { '황', '黃' }, { '안', '安' }, { '송', '宋' }, { '류', '柳' }, { '홍', '洪' }, { '최', '崔' },
    };
    static readonly Dictionary<char, char> HanjaGiven = new Dictionary<char, char>
    {
        { '민', '敏' }, { '수', '秀' }, { '정', '正' }, { '호', '浩' }, { '성', '成' }, { '지', '智' }, { '훈', '勳' }, { '현', '賢' }, { '우', '宇' }, { '동', '東' },
        { '상', '相' }, { '철', '哲' }, { '영', '英' }, { '재', '在' }, { '석', '錫' }, { '태', '泰' }, { '윤', '允' }, { '준', '俊' }, { '병', '炳' }, { '진', '振' },
        { '승', '承' }, { '경', '京' }, { '미', '美' }, { '은', '恩' }, { '하', '夏' }, { '서', '瑞' }, { '혜', '惠' }, { '희', '姬' }, { '숙', '淑' }, { '다', '多' },
        { '예', '藝' }, { '린', '麟' }, { '순', '順' }, { '자', '子' }, { '연', '姸' }, { '아', '雅' }, { '주', '周' }, { '원', '元' }, { '혁', '赫' }, { '규', '圭' },
    };

    public static string Hanja(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length < 2 || name.Length > 4) return null;
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            char h;
            if (!(i == 0 ? HanjaOf : HanjaGiven).TryGetValue(name[i], out h)) return null;
            sb.Append(h);
        }
        return sb.ToString();
    }

    // 발급한 곳: 주소의 시·군·구 ("서울특별시 광진구청장", "경기도 의정부시장"). seal 은 직인 두 줄.
    public static string Issuer(IdCard c, out string seal1, out string seal2)
    {
        var p = Lang.Ko(c.address ?? "").Split(' ');   // 주소는 한국어 원문으로 가린다
        seal1 = Lang.T("중랑구"); seal2 = Lang.T("청장인");
        if (p.Length < 2) return Lang.T("서울특별시 중랑구청장");
        string area = p[1];
        if (area.EndsWith("구")) { seal1 = Lang.T(area); seal2 = Lang.T("청장인"); return Lang.F("{0} {1}청장", Lang.T(p[0]), Lang.T(area)); }   // lang:ko
        string town = area.Length > 1 ? area.Substring(0, area.Length - 1) : area;
        seal1 = Lang.T(town); seal2 = Lang.F("{0}장인", Lang.T(area.Substring(area.Length - 1)));
        return Lang.F("{0} {1}장", Lang.T(p[0]), Lang.T(area));
    }

    // 발급일: "2014. 2. 14." (앞자리 0 없이)
    public static string IssuedText(string issued)
    {
        var p = (issued ?? "").Split('.');
        int y, m, d;
        if (p.Length == 3 && int.TryParse(p[0], out y) && int.TryParse(p[1], out m) && int.TryParse(p[2], out d)) return y + ". " + m + ". " + d + ".";
        return issued;
    }

    // 실제로 있는 날짜인지 (2월 30일, 4월 31일 같은 날짜를 걸러낸다)
    public static bool ValidDate(string birth)
    {
        var p = (birth ?? "").Split('.');
        int y, m, d;
        if (p.Length != 3 || !int.TryParse(p[0], out y) || !int.TryParse(p[1], out m) || !int.TryParse(p[2], out d)) return false;
        if (m < 1 || m > 12 || d < 1) return false;
        int max = DaysIn(m);
        if (m == 2 && (y % 4 == 0 && (y % 100 != 0 || y % 400 == 0))) max = 29;
        return d <= max;
    }

    public static string MarksText(string[] marks)
    {
        if (marks == null || marks.Length == 0) return null;
        var parts = new List<string>();
        foreach (var m in marks)
        {
            string t;
            if (MarkNames.TryGetValue(m, out t)) parts.Add(Lang.T(t));
        }
        return parts.Count == 0 ? null : string.Join(", ", parts.ToArray());
    }

    static int DaysIn(int month)
    {
        switch (month) { case 2: return 28; case 4: case 6: case 9: case 11: return 30; default: return 31; }
    }

    // 실행마다 같은 값을 주는 해시 (string.GetHashCode 는 실행마다 달라질 수 있다)
    static int StableHash(string s)
    {
        unchecked
        {
            uint h = 2166136261;
            foreach (var ch in s ?? "") { h ^= ch; h *= 16777619; }
            return (int)(h & 0x7fffffff);
        }
    }
}
