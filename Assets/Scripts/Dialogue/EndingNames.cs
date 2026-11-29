using System.Collections.Generic;

// =====================================================================================
// 엔딩 이름표 - 엔딩 대본이 끝났을 때 대화창에 띄울 안내 글
// =====================================================================================
// ===== 예전에는 어땠나 =====
// 엔딩 대본을 다 보면 EndingCardUI가 화면을 통째로 검게 덮고, 그 위에 엔딩 이름과
// [타이틀로] 버튼을 띄우는 전용 창을 만들었다. 게임의 다른 화면과 모양이 아예 달라서
// 연출이 끊기는 느낌이었다.
//
// ===== 지금은 =====
// 전용 창을 띄우지 않는다. 엔딩 안내도 평소 대사와 똑같이 아래 대화창에 나온다.
// (말풍선이 아니라 대화창이다 - 지문(Narration)으로 띄우므로 말풍선 조건에 걸리지 않는다.
//  DialogueSystem.AppendEndingNotice 참고)
//
//      트루엔딩 : "정"
//      [The End]
//
// 배드엔딩과 노말엔딩은 [The End] 없이 제목 한 줄만 나온다.
//
//      배드엔딩A : "해방"
//
// 이 줄을 한 번 더 넘기면 타이틀로 돌아간다 (GameFlowManager.FinishEnding).
//
// ===== 엔딩 이름 바꾸는 법 =====
// 아래 Names 표의 이름만 고치면 된다. 배드엔딩 A~J 열 개는 작가가 정한 제목이 들어가 있다.
// 표에 이름이 없는 엔딩은 종류만 나온다.
//      배드엔딩I
public static class EndingNames
{
    // 안내 둘째 줄. 트루엔딩에서만 붙인다 (NoticeText 참고).
    public const string EndMark = "[The End]";

    // 엔딩 종류 이름. 시나리오 CSV 첫 줄의 표기("#2. 배드엔딩A")와 같은 말을 쓴다.
    private static string Kind(EndingType ending)
    {
        switch (ending)
        {
            case EndingType.True: return "트루엔딩";
            case EndingType.Normal: return "노말엔딩";
            case EndingType.Bad_A: return "배드엔딩A";
            case EndingType.Bad_B: return "배드엔딩B";
            case EndingType.Bad_C: return "배드엔딩C";
            case EndingType.Bad_D: return "배드엔딩D";
            case EndingType.Bad_E: return "배드엔딩E";
            case EndingType.Bad_F: return "배드엔딩F";
            case EndingType.Bad_G: return "배드엔딩G";
            case EndingType.Bad_H: return "배드엔딩H";
            case EndingType.Bad_I: return "배드엔딩I";
            case EndingType.Bad_J: return "배드엔딩J";
            default: return "엔딩";
        }
    }

    // ===== 엔딩 이름 =====
    // 배드엔딩 열 개는 작가가 정한 제목이다. 표에 없는 엔딩은 종류만 보여준다
    // - 없는 이름을 임의로 지어 붙이지 않는다.
    private static readonly Dictionary<EndingType, string> Names = new Dictionary<EndingType, string>
    {
        { EndingType.True,   "정" },
        { EndingType.Normal, "늦은 신고" },
        { EndingType.Bad_A,  "해방" },
        { EndingType.Bad_B,  "복수" },
        { EndingType.Bad_C,  "동행" },
        { EndingType.Bad_D,  "인과" },
        { EndingType.Bad_E,  "화" },
        { EndingType.Bad_F,  "자격" },
        { EndingType.Bad_G,  "게으름" },
        { EndingType.Bad_H,  "같은 어른" },
        { EndingType.Bad_I,  "미제" },
        { EndingType.Bad_J,  "유지" },
    };

    // 대화창에 넣을 안내 글.
    //
    // [The End]는 트루엔딩에서만 붙는다. 배드엔딩은 이야기가 끝난 게 아니라 길을
    // 잘못 든 것이라, 끝맺음 표시를 붙이면 "여기서 끝났다"는 인상을 준다.
    // 그래서 배드엔딩은 제목 한 줄만 보여주고 바로 타이틀로 넘어간다.
    //
    //      트루엔딩 : “정”          배드엔딩A : “해방”
    //      [The End]
    public static string NoticeText(EndingType ending)
    {
        string kind = Kind(ending);
        string head = Names.TryGetValue(ending, out string name) && !string.IsNullOrEmpty(name)
            ? $"{kind} : “{name}”"   // 큰따옴표는 도트 글꼴에 있는 모양새 좋은 쪽(“ ”)을 쓴다
            : kind;

        return ending == EndingType.True ? head + "\n" + EndMark : head;
    }
}
