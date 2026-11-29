using System.Collections.Generic;
using UnityEngine;

// =====================================================================================
// 일러스트(PNG) 로더 - Resources/Illusts/ 아래의 그림을 "파일 이름"으로 불러온다
// =====================================================================================
// ===== 왜 이런 방식인가? (중요) =====
// 이 프로젝트의 그림/사운드/CSV는 전부 Assets/Resources/ 폴더 아래에 들어가는데, 이 폴더는
// .gitignore에 등록되어 있어서 git으로 공유되지 않는다 (구글 드라이브로 따로 주고받는다).
// 그래서 "인스펙터에서 Sprite를 드래그해서 꽂아두는" 일반적인 유니티 방식을 쓸 수 없다.
//
//   왜 못 쓰냐면: 유니티는 인스펙터로 연결한 그림을 "파일 경로"가 아니라 .meta 파일 안의
//   GUID(고유 번호)로 기억한다. 그런데 Resources 폴더가 git에 안 올라가니 .meta도 공유가
//   안 되고, 팀원이 드라이브에서 같은 PNG를 새로 받아 넣으면 유니티가 그 사람 PC에서
//   "새로운 GUID"를 만들어버린다. 결과적으로 A가 씬에 연결해둔 그림이 B의 PC에서는
//   Missing(빠짐)으로 깨진다.
//
// 그래서 그림도 BGM/효과음(DialogueSystem이 Resources.Load<AudioClip>로 부르는 방식)과
// 똑같이 "파일 이름 문자열"로 불러온다. 문자열은 CSV에 적혀 있고, CSV는 텍스트라
// GUID 문제가 아예 없다.
//
// ===== 폴더 규칙 =====
//   Assets/Resources/Illusts/Backgrounds/BG_01_Office.png      -> "BG_01_Office"
//   Assets/Resources/Illusts/Objects/OBJ_01_Notepad.png        -> "OBJ_01_Notepad"
//   Assets/Resources/Illusts/Standings/STD_Past01_Hansung_Default.png -> "STD_Past01_Hansung_Default"
// CSV에는 확장자(.png)와 폴더 경로를 빼고 파일 이름만 적으면 된다.
// (BGM/SFX를 CSV에 적을 때와 똑같은 규칙이라 헷갈릴 일이 없다.)
//
// ===== 캐시(cache)를 두는 이유 =====
// Resources.Load()는 호출할 때마다 파일을 찾아보기 때문에, 대사 한 줄 넘길 때마다 매번
// 부르면 조금씩 느려진다. 한 번 불러온 그림은 아래 Dictionary에 기억해두고 두 번째부터는
// 즉시 꺼내 쓴다. (게임 하나 도는 동안 그림 개수가 140장 정도라 메모리 부담은 없다.)
public static class IllustLoader
{
    // Resources 폴더 안에서의 경로 접두사. 폴더 이름을 바꾸게 되면 여기만 고치면 된다.
    public const string BackgroundFolder = "Illusts/Backgrounds/";
    public const string ObjectFolder = "Illusts/Objects/";
    public const string StandingFolder = "Illusts/Standings/";

    // =================================================================================
    // 선화 벌 (종이질감 연출)
    // =================================================================================
    // 프롤로그·엔딩의 "흰 종이에 검은 선화 / 검은 종이에 흰 선화" 연출에 쓰는 그림이다.
    // 평소 그림과 같은 이름으로, 아래 폴더에 넣어 두면 된다.
    //
    //   Assets/Resources/Illusts/Standings/STD_Past01_Hansung_Default.png           <- 평소
    //   Assets/Resources/Illusts/Standings/Ink_Black/STD_Past01_Hansung_Default.png <- 검은 선화
    //   Assets/Resources/Illusts/Standings/Ink_White/STD_Past01_Hansung_Default.png <- 흰 선화
    //
    // ===== 왜 접미사(_Black)가 아니라 폴더인가 =====
    // 파일 이름이 평소 그림과 똑같아야 다른 것들이 손대지 않고 그대로 돌아가기 때문이다:
    //   - 립싱크: LoadOpenMouthVariant가 이름 뒤에 "_OpenMouse"를 붙여서 찾는다.
    //             접미사를 쓰면 "..._Black_OpenMouse"인지 "..._OpenMouse_Black"인지
    //             순서를 정해야 하고, 어느 쪽이든 파일 이름이 길고 헷갈린다.
    //   - 배치표: IllustLayout.csv가 "STD_장면_캐릭터" 줄 하나를 표정끼리 물려받는다.
    //             이름이 달라지면 선화 벌만 배치가 따로 놀게 된다.
    //   - CSV   : 시나리오의 Standing 칸을 하나도 고치지 않아도 된다. 연출을 켜고 끄는 건
    //             Paper 칸 하나이고, 어느 벌을 쓸지는 이 로더가 알아서 바꿔 준다.
    //
    // 선화 벌에 그림이 아직 없으면 평소 그림으로 대신 보여준다(경고는 폴더마다 한 번만).
    // 아트가 다 나오기 전에도 장면이 끊기지 않고 돌아가게 하기 위한 것이다.
    public enum InkSet
    {
        Normal,   // 평소 그림
        Black,    // 검은 선화 (흰 종이에 얹는다)
        White,    // 흰 선화   (검은 종이에 얹는다)
    }

    // 지금 쓰는 선화 벌. PaperEffectController가 바꾼다.
    // 바꾼 뒤에는 이미 떠 있는 그림을 다시 불러와야 한다(StandingSlot.Reload 참고).
    public static InkSet CurrentInkSet { get; private set; } = InkSet.Normal;

    // 돌려주는 값: 실제로 바뀌었는가. 바뀌었을 때만 화면을 새로 그리면 된다.
    public static bool SetInkSet(InkSet set)
    {
        if (CurrentInkSet == set) return false;
        CurrentInkSet = set;
        return true;
    }

    // 선화 벌에 해당하는 하위 폴더. Normal이면 null (= 평소 폴더를 그대로 쓴다).
    private static string InkSubFolder(string baseFolder)
    {
        switch (CurrentInkSet)
        {
            case InkSet.Black: return baseFolder + "Ink_Black/";
            case InkSet.White: return baseFolder + "Ink_White/";
            default: return null;
        }
    }

    // 이미 불러온 그림을 기억해두는 캐시. key는 "폴더+파일이름"(= Resources 기준 전체 경로).
    // 값이 null인 것도 그대로 기억한다 - "찾아봤지만 없더라"는 사실도 캐시해야 없는 파일을
    // 매 줄마다 반복해서 찾는 낭비를 막을 수 있기 때문이다.
    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    // 이미 "없다"고 경고를 띄운 경로. 같은 오타 때문에 콘솔이 수백 줄 도배되는 걸 막는다.
    private static readonly HashSet<string> warnedPaths = new HashSet<string>();

    // 스탠딩만 선화 벌이 켜져 있으면 그쪽을 먼저 찾는다.
    public static Sprite LoadStanding(string fileName) => LoadInkAware(StandingFolder, fileName, true);

    // 소품(Object)은 자료 뷰어·조사 화면에서도 쓰이는 그림이라 연출과 무관하게 평소 것만 쓴다.
    public static Sprite LoadObject(string fileName) => Load(ObjectFolder, fileName);

    // ===== 배경은 일부러 선화 벌을 따라가지 않는다 =====
    // StageController.ApplyBackground는 "같은 배경 이름이면 다시 읽지 않는다"로 일찍 빠져나간다.
    // 그래서 배경까지 선화 벌을 따라가게 만들면, 연출을 끌 때 배경 이름이 그대로라 다시 읽히지
    // 않아서 선화 배경이 화면에 남아 버린다.
    //
    // 대신 종이질감 연출은 배경 선화를 따로 한 장 얹는다(PaperEffectController의
    // Paper_BackgroundInk). 평소 배경과 선화 배경이 서로를 건드리지 않으므로, 연출을 켜고
    // 끄는 것만으로 깔끔하게 오간다.
    public static Sprite LoadBackground(string fileName) => Load(BackgroundFolder, fileName);

    // 종이질감 연출이 얹을 배경 선화. 선화 벌이 꺼져 있거나 그림이 없으면 null이다
    // (그 경우 단색 종이만 깔린다 - 그것도 쓸 만한 그림이라 경고하지 않는다).
    public static Sprite LoadBackgroundInk(string fileName)
    {
        string inkFolder = InkSubFolder(BackgroundFolder);
        if (inkFolder == null) return null;
        return Load(inkFolder, fileName, warnIfMissing: false);
    }

    // 선화 벌이 켜져 있으면 그 폴더에서 먼저 찾고, 없으면 평소 폴더로 돌아간다.
    private static Sprite LoadInkAware(string baseFolder, string fileName, bool warnIfMissing)
    {
        string inkFolder = InkSubFolder(baseFolder);
        if (inkFolder != null)
        {
            // 선화 벌에 없는 건 "아직 안 그린 것"일 수 있으므로 여기서는 경고하지 않는다.
            Sprite ink = Load(inkFolder, fileName, warnIfMissing: false);
            if (ink != null) return ink;

            // 대신 폴더마다 한 번만 "선화 벌이 비어 있다"고 알려 준다.
            if (inkFallbackWarned.Add(inkFolder))
            {
                Debug.LogWarning(
                    $"[IllustLoader] 선화 벌에 그림이 없어 평소 그림으로 대신합니다: " +
                    $"Assets/Resources/{inkFolder}{fileName}.png\n" +
                    "  - 변환한 투명 PNG를 평소 그림과 '같은 이름'으로 이 폴더에 넣으면 됩니다.\n" +
                    "  - 이 경고는 폴더마다 한 번만 나옵니다.");
            }
        }
        return Load(baseFolder, fileName, warnIfMissing);
    }

    // 선화 벌이 비어 있다고 이미 알려 준 폴더.
    private static readonly HashSet<string> inkFallbackWarned = new HashSet<string>();

    // 실제 로딩 담당. folder는 위 상수 중 하나, fileName은 확장자 없는 파일 이름.
    // 파일이 없으면 null을 반환하고 경고만 남긴다 - 그림 하나 없다고 게임이 멈추면
    // 곤란하므로(특히 아직 아트가 안 나온 부분), 예외를 던지지 않는다.
    public static Sprite Load(string folder, string fileName)
    {
        return Load(folder, fileName, warnIfMissing: true);
    }

    // warnIfMissing를 false로 주면 파일이 없어도 조용히 null만 돌려준다.
    // "있으면 좋고 없어도 그만"인 그림(예: 입 벌린 표정)을 찾을 때 쓴다.
    // 이걸 구분하지 않았더니 입 벌린 그림이 없는 캐릭터마다 경고가 쌓여서
    // 콘솔이 의미 없는 경고로 가득 찼다.
    public static Sprite Load(string folder, string fileName, bool warnIfMissing)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return null;

        // CSV에서 복사/붙여넣기 하다 보면 앞뒤에 공백이 섞이는 일이 잦아서 미리 잘라낸다.
        fileName = fileName.Trim();

        // 실수로 확장자까지 적은 경우(예: "BG_01_Office.png")도 알아서 받아준다.
        // Resources.Load는 확장자를 붙이면 못 찾기 때문에 여기서 떼어낸다.
        if (fileName.EndsWith(".png") || fileName.EndsWith(".jpg"))
        {
            fileName = fileName.Substring(0, fileName.LastIndexOf('.'));
        }

        string path = folder + fileName;

        if (cache.TryGetValue(path, out Sprite cached)) return cached;

        Sprite sprite = Resources.Load<Sprite>(path);
        cache[path] = sprite;

        if (sprite == null && warnIfMissing && warnedPaths.Add(path))
        {
            Debug.LogWarning(
                $"[IllustLoader] 그림을 찾을 수 없습니다: Assets/Resources/{path}.png\n" +
                "  - CSV에 적은 파일 이름의 철자/대소문자가 실제 파일과 같은지 확인하세요.\n" +
                "  - 구글 드라이브에서 받은 그림을 Assets/Resources/Illusts/ 아래 알맞은 폴더에 " +
                "넣었는지 확인하세요.");
        }

        return sprite;
    }

    // 같은 이름 뒤에 "_OpenMouse"가 붙은 "입 벌린" 그림이 있는지 찾아본다.
    // 캐릭터 스탠딩의 입 뻐끔(립싱크) 연출에 쓴다 - StandingSlot.cs 참고.
    // 없으면 null을 반환하며, 이 경우 그냥 입을 안 움직이는 캐릭터가 된다(에러 아님).
    public static Sprite LoadOpenMouthVariant(string standingFileName)
    {
        if (string.IsNullOrWhiteSpace(standingFileName)) return null;

        // 입 벌린 그림은 있는 캐릭터도 있고 없는 캐릭터도 있다. 없는 게 정상적인 경우이므로
        // 경고를 남기지 않는다 (warnIfMissing: false).
        //
        // 선화 벌이 켜져 있으면 선화 벌의 "_OpenMouse"를 먼저 찾는다. 선화 벌에 입 벌린
        // 그림이 없으면 평소 벌의 것으로 돌아가는데, 그러면 말할 때만 평소 그림이 끼어들어
        // 깜빡이게 된다. 그래서 선화 벌일 때는 평소 벌로 돌아가지 않고 립싱크를 건너뛴다.
        string name = standingFileName.Trim() + "_OpenMouse";
        string inkFolder = InkSubFolder(StandingFolder);
        if (inkFolder != null) return Load(inkFolder, name, warnIfMissing: false);

        return Load(StandingFolder, name, warnIfMissing: false);
    }

    // 씬을 완전히 새로 시작할 때처럼 메모리를 정리하고 싶을 때 호출한다.
    // (지금은 부르는 곳이 없지만, 나중에 챕터별로 씬을 나누게 되면 쓸 수 있다.)
    public static void ClearCache()
    {
        cache.Clear();
        warnedPaths.Clear();
    }
}
