using System.Collections.Generic;
using UnityEngine;

// =====================================================================================
// 핸드폰 속 내용 (통화기록 / 문자 / 연락처 / 이메일 / 인터넷)
// =====================================================================================
// ===== 파일 =====
// 전부 Assets/Resources/Dialogues/ 에 있다. 문자 내용·이메일 본문이 전부
// 스토리라서, 공개 저장소에 올라가면 안 되기 때문이다(CSVReader.cs 윗부분 참고).
// 드라이브로 공유하고 git은 무시한다.
//
//   PhoneCallLog.csv   통화기록
//   PhoneMessages.csv  문자
//   PhoneContacts.csv  연락처
//   PhoneEmail.csv     이메일
//   PhoneInternet.csv  인터넷
//
// ===== Chapter 칸 - 언제부터 보이나 =====
// 모든 표에 Chapter 칸이 있다(연락처만 없다 - 처음부터 끝까지 같다).
//   빈칸   : 처음부터 계속 보인다
//            (Chapter가 CSV의 첫 칸인데, CSVReader는 첫 칸이 빈 줄을 기본적으로 버린다.
//             그래서 아래에서 keepBlankFirstColumn: true로 읽는다 - 이걸 빼면 "처음부터
//             계속 보여야 하는 줄"이 조용히 사라져서 영영 안 나온다)
//   01     : 1장부터
//   02     : 2장부터
//   02b    : 2장b부터
//   03     : 3장부터
// 지금이 몇 장인지는 진행 중인 시나리오 파일 이름으로 안다
// (DialogueSystem.CurrentScenarioCsv - "Dialogues/scenario_02b" -> "02b").
//
// ===== 한 번 보인 것은 끝까지 보인다 (전부 누적) =====
//   쌓인다(누적) : 통화기록 · 문자 · 이메일 · 인터넷
//                  장이 넘어가도 지난 내용이 남는다. 지금 장 이하가 전부 보인다.
//   그대로       : 연락처. Chapter 칸이 없다.
//
// 예전에는 인터넷만 "갈리는 것"이어서 지금 장 것만 보여줬다. 그래서 1장에 적어둔
// 글들이 2장으로 넘어가는 순간 통째로 사라지고, 2장 줄이 하나도 없으면 인터넷 화면이
// 아예 빈 채로 열렸다. 핸드폰에 있는 것은 통화기록이든 인터넷이든 한 번 생긴 뒤에는
// 계속 볼 수 있어야 하므로 네 표 모두 같은 방식(Accumulated)으로 꺼낸다.
//
// ===== RequiredItem 칸 - 장보다 더 잘게 끊고 싶을 때 =====
// Chapter 칸이 있는 표(통화기록·문자·이메일·인터넷) 모두에서 쓸 수 있다. 비워 두면
// 지금까지와 똑같이 Chapter만 보고 판단한다. 적어 두면 "그 아이템을 얻은 뒤에만
// 보인다"가 더해진다.
//
// 왜 필요한가:
// Chapter는 한 장 전체가 단위라서, 장 한가운데에서 일어난 일을 그 장이 시작할 때부터
// 보여줘 버린다. 예를 들어 서길동과의 통화는 2장 중간(옛 형사 집)에서 일어나는데,
// 그 줄에 Chapter=02만 적으면 2장 시작 직후의 조사 화면에서 핸드폰을 열었을 때
// "아직 하지도 않은 통화"가 미래 시각으로 적혀 있는 것이 보인다.
//
// 어떻게 쓰나:
//   1) 시나리오 CSV에서 그 장면의 마지막 줄 Item 칸에 표시용 이름을 적는다
//      (예: call_seogildong_02). ItemData.csv에 등록하지 않은 이름이면 가방 칸도,
//       획득 알림도, NEW 표시도 생기지 않는다 - mg_passed_화면ID와 같은 방식이다
//       (ToastNotificationManager.OnItemAdded 주석 참고).
//   2) 아래 표의 RequiredItem 칸에 같은 이름을 적는다.
// 이 표시는 세이브에 함께 저장되므로(SaveData.acquiredItemIds) 이어하기에서도 그대로다.
public static class PhoneData
{
    // 장의 순서. 앞에 있을수록 먼저다. 빈칸은 "처음부터"라 맨 앞.
    private static readonly string[] ChapterOrder = { "", "01", "02", "02b", "03" };

    // ---------------------------------------------------------------------------------
    // 한 줄씩
    // ---------------------------------------------------------------------------------
    // requiredItem: 이 표시를 얻은 뒤에만 보인다. 빈칸이면 Chapter만 본다 (위 설명 참고).
    public class Call
    {
        public string chapter, type, name, number, time;   // type: 수신 / 발신 / 부재중
        public string requiredItem;
    }

    public class Message
    {
        public string chapter, direction, name, number, time, text;   // direction: 받음 / 보냄
        public string requiredItem;
    }

    public class Contact
    {
        public string name, number, memo;
    }

    public class Mail
    {
        public string chapter, from, subject, time, body;
        public string requiredItem;
    }

    public class Site
    {
        public string chapter, title, headline, body;
        public string requiredItem;
    }

    private static List<Call> calls;
    private static List<Message> messages;
    private static List<Contact> contacts;
    private static List<Mail> mails;
    private static List<Site> sites;

    // ---------------------------------------------------------------------------------
    // 지금 몇 장인가
    // ---------------------------------------------------------------------------------
    public static string CurrentChapter()
    {
        var ds = DialogueSystem.Instance;
        string csv = ds != null ? ds.CurrentScenarioCsv : null;
        if (string.IsNullOrEmpty(csv)) return "";

        // "Dialogues/scenario_02b" -> "02b"
        int slash = csv.LastIndexOf('/');
        if (slash >= 0) csv = csv.Substring(slash + 1);
        const string prefix = "scenario_";
        if (!csv.StartsWith(prefix)) return "";
        string tail = csv.Substring(prefix.Length);

        // 엔딩 대본은 맨 마지막 장으로 친다(그때까지의 기록이 전부 쌓여 있어야 한다)
        if (tail.StartsWith("ending")) return ChapterOrder[ChapterOrder.Length - 1];
        return tail;
    }

    private static int OrderOf(string chapter)
    {
        chapter = (chapter ?? "").Trim();
        for (int i = 0; i < ChapterOrder.Length; i++)
            if (ChapterOrder[i] == chapter) return i;
        // 표에 적힌 장 이름이 위 목록에 없다. 맨 뒤로 보내고 한 번 알려준다.
        WarnOnce("chapter:" + chapter,
                 $"[PhoneData] Chapter '{chapter}'를 모릅니다. " +
                 "PhoneData.ChapterOrder에 추가하거나 표의 오타를 고쳐 주세요.");
        return ChapterOrder.Length;
    }

    private static readonly HashSet<string> warned = new HashSet<string>();
    private static void WarnOnce(string key, string message)
    {
        if (warned.Add(key)) Debug.LogWarning(message);
    }

    // ---------------------------------------------------------------------------------
    // 읽기
    // ---------------------------------------------------------------------------------
    private static string Get(Dictionary<string, object> row, string col) =>
        row.TryGetValue(col, out object v) && v != null ? v.ToString().Trim() : "";

    private static void EnsureLoaded()
    {
        if (calls != null) return;

        calls = new List<Call>();
        foreach (var r in CSVReader.Read("Dialogues/PhoneCallLog", keepBlankFirstColumn: true))
            calls.Add(new Call
            {
                chapter = Get(r, "Chapter"), type = Get(r, "Type"), name = Get(r, "Name"),
                number = Get(r, "Number"), time = Get(r, "Time"),
                requiredItem = Get(r, "RequiredItem"),
            });

        messages = new List<Message>();
        foreach (var r in CSVReader.Read("Dialogues/PhoneMessages", keepBlankFirstColumn: true))
            messages.Add(new Message
            {
                chapter = Get(r, "Chapter"), direction = Get(r, "Direction"), name = Get(r, "Name"),
                number = Get(r, "Number"), time = Get(r, "Time"), text = Get(r, "Text"),
                requiredItem = Get(r, "RequiredItem"),
            });

        contacts = new List<Contact>();
        foreach (var r in CSVReader.Read("Dialogues/PhoneContacts"))
            contacts.Add(new Contact
            {
                name = Get(r, "Name"), number = Get(r, "Number"), memo = Get(r, "Memo"),
            });

        mails = new List<Mail>();
        foreach (var r in CSVReader.Read("Dialogues/PhoneEmail", keepBlankFirstColumn: true))
            mails.Add(new Mail
            {
                chapter = Get(r, "Chapter"), from = Get(r, "From"), subject = Get(r, "Subject"),
                time = Get(r, "Time"), body = Get(r, "Body"),
                requiredItem = Get(r, "RequiredItem"),
            });

        sites = new List<Site>();
        foreach (var r in CSVReader.Read("Dialogues/PhoneInternet", keepBlankFirstColumn: true))
            sites.Add(new Site
            {
                chapter = Get(r, "Chapter"), title = Get(r, "Title"),
                headline = Get(r, "Headline"), body = Get(r, "Body"),
                requiredItem = Get(r, "RequiredItem"),
            });
    }

    // 표를 고치고 바로 확인하고 싶을 때 (에디터에서 Play를 다시 눌러도 된다)
    public static void Reload() { calls = null; EnsureLoaded(); }

    // ---------------------------------------------------------------------------------
    // 꺼내기
    // ---------------------------------------------------------------------------------
    // RequiredItem 칸이 적힌 줄은 그 표시를 얻은 뒤에만 보인다 (위 설명 참고).
    // 빈칸이면 항상 통과. 가방 매니저가 아직 없는 화면(타이틀 등)에서는 "아직 못 얻었다"로
    // 보고 감춘다 - 없는 것을 미리 보여주는 쪽이 더 나쁘기 때문이다.
    private static bool Unlocked(string requiredItem)
    {
        if (string.IsNullOrWhiteSpace(requiredItem)) return true;
        var inv = InventoryManager.Instance;
        return inv != null && inv.HasItem(requiredItem.Trim());
    }

    // 쌓이는 것: 지금 장 이하가 전부. 새 것이 위로 오게 뒤집는다.
    private static List<T> Accumulated<T>(List<T> all, System.Func<T, string> chapterOf,
                                          System.Func<T, string> requiredOf)
    {
        EnsureLoaded();
        int now = OrderOf(CurrentChapter());
        var result = new List<T>();
        for (int i = 0; i < all.Count; i++)
        {
            if (OrderOf(chapterOf(all[i])) > now) continue;
            if (requiredOf != null && !Unlocked(requiredOf(all[i]))) continue;
            result.Add(all[i]);
        }
        result.Reverse();
        return result;
    }

    public static List<Call> Calls() => Accumulated(calls, c => c.chapter, c => c.requiredItem);
    public static List<Message> Messages() => Accumulated(messages, m => m.chapter, m => m.requiredItem);
    public static List<Mail> Mails() => Accumulated(mails, m => m.chapter, m => m.requiredItem);

    public static List<Contact> Contacts() { EnsureLoaded(); return contacts; }

    // 인터넷도 다른 표와 똑같이 쌓는다 (예전에는 지금 장 것만 보여주는 OfThisChapter를
    // 썼다 - 윗부분 "한 번 보인 것은 끝까지 보인다" 주석 참고).
    public static List<Site> Sites() => Accumulated(sites, s => s.chapter, s => s.requiredItem);
}
