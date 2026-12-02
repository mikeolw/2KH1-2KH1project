using System.Collections.Generic;
using UnityEngine;

// 대사 연출 유형 (일반 대사, 지문/나레이션, 연출 전용 등)
public enum LineType
{
    NormalDialogue,   // 캐릭터 대사
    Narration,        // 주인공 독백/지문 (화자 이름 숨김)
    EventTrigger      // 화면 연출만 발생하고 넘어가기
}

[System.Serializable]
public class DialogueLine
{
    [Header("기본 대사 정보")]
    public LineType lineType = LineType.NormalDialogue;
    public string speaker;             // 화자 이름 (예: "차재훈", "유한성")
    [TextArea(2, 5)]
    public string sentence;            // 대사 내용

    [Header("화면 연출 (선택)")]
    public Sprite backgroundImage;     // (구버전) 인스펙터로 직접 꽂던 배경. 지금은 아래 backgroundName을 쓴다.
    public bool isFadeOut;             // 체크 시 화면 암전(Fade) 연출
    // 시나리오 문서의 {세이브포인트}에 해당하는 줄인지. CSV의 IsSavePoint 칸이 TRUE면 켜진다.
    // 이 줄을 지나가야만 플레이어가 "저장하기"를 쓸 수 있다 (SavePointManager.cs 참고).
    public bool isSavePoint;

    // 세이브포인트를 사람이 알아볼 수 있게 붙이는 이름. CSV의 SavePointId 칸.
    // 세이브 슬롯 목록에 "#01 사무실"처럼 표시된다. 비워두면 CSV 파일 이름이 대신 쓰인다.
    public string savePointId;

    // 긴 독백을 작은 검은 대화창 대신 화면 가득 큰 글자로 보여줄지. CSV의 LongMonologue 칸이 TRUE면 켜진다.
    // (이 줄에서만 적용되며, 다음 줄이 TRUE가 아니면 평소 대화창으로 돌아온다. DialogueSystem.SetLongMonologueLayout 참고)
    public bool isLongMonologue;

    // 긴 독백 중에 "이 줄부터 새 화면"으로 넘길지. CSV의 LongMonologueNewPage 칸이 TRUE면 켜진다.
    // 쌓여 있던 글을 지우고 이 줄을 화면 맨 위에서 시작한다. isLongMonologue가 TRUE인 줄에서만 의미가 있다.
    public bool longMonologueNewPage;

    // (예전에는 수첩 실시간 갱신을 켜고 끄는 noteRealtime 칸이 여기 있었다. 수첩 기능을
    //  없애면서 지웠다. CSV에 NoteRealtime 열이 남아 있어도 이제 아무도 읽지 않는다.)

    [Header("배경 / 캐릭터 스탠딩 (StageController.cs가 처리)")]
    // ===== 왜 Sprite가 아니라 "파일 이름 문자열"인가? =====
    // 그림은 Assets/Resources/Illusts/ 아래에 있는데 이 폴더는 git으로 공유되지 않는다
    // (구글 드라이브로 따로 주고받음). 인스펙터로 Sprite를 꽂아두면 팀원마다 .meta의 GUID가
    // 달라져서 연결이 깨지므로, BGM/SFX와 똑같이 "파일 이름"으로 불러온다.
    // 자세한 이유는 IllustLoader.cs 상단 주석 참고.
    //
    // 배경/소품은 CSV의 Scene 칸(장면 ID)을 SceneStage.csv에서 풀어서 채우고,
    // 스탠딩/화자 자리는 CSV의 Standing / Talker 칸에서 그대로 들어온다 (SceneStage.cs 참고).
    // 값이 비어 있으면 "이전 줄의 상태를 그대로 유지"한다는 뜻이라, 장면이나 표정이 바뀌는
    // 줄에만 적어주면 된다 (매 줄마다 채울 필요 없음).

    // 배경 파일 이름 (예: BG_01_Office). 빈 값 = 유지, "none" = 배경 지움.
    // CSV에 직접 적는 칸이 아니라 Scene 칸의 장면 ID로부터 채워진다.
    public string backgroundName;

    // 이 줄이 속한 장면 ID (예: S_01_Office_A).
    // CSV의 Scene 칸이 비어 있으면 "이전 장면 유지"라서, 위에서부터 이어 내린 값이 들어온다.
    // 그래서 장면이 바뀌는 줄뿐 아니라 모든 줄에 값이 차 있다.
    //
    // 지금은 참고용 값이다(읽는 곳이 없다). 한때 말풍선 자리를 장면 단위로 기억하는 열쇠로
    // 썼는데, 같은 인물인데도 장면이 넘어갈 때마다 말풍선이 건너뛰어서 "스탠딩 단위"로
    // 바꿨다 (BubbleLayout.cs 상단 설명). 장면 단위로 무언가를 더 붙일 일이 있을 때 쓰면 된다.
    public string sceneId;

    // ===== 배경이 바뀔 때의 연출. CSV의 Transition / TransitionTime 칸 =====
    //   (빈칸) 또는 cut : 즉시 딱 바뀐다. 예전과 같은 기본 동작이라 안 적어도 된다.
    //   fade            : 이전 배경이 서서히 사라지며 새 배경이 드러난다(크로스페이드).
    //
    // transitionTime은 fade에 걸리는 시간(초). 비우면 0.35초.
    //
    // 화면 전체를 검게 덮었다가 밝히는 "암전"은 이것과 다른 기능이며 IsFadeOut 칸이 담당한다.
    // 둘은 같이 써도 된다 (암전 중에 배경이 바뀌면 자연스럽게 넘어간다).
    public string transition;
    public float transitionTime;

    // 캐릭터 스탠딩 파일 이름. 두 명 이상은 세로줄(|)로 구분한다.
    // 예: STD_Past01_Hansung_Default|STD_Past01_Jaehoon_Default
    // 빈 값 = 유지(표정 안 바뀜), "none" = 전원 퇴장.
    public string standingNames;

    // ===== 소품(Props) =====
    // 배경 위에 얹는 오브젝트 그림. Resources/Illusts/Objects/ 의 파일 이름.
    // 여러 개면 세로줄(|)로 구분한다. 예: OBJ_01_Documents|OBJ_01_Camera
    // CSV에 직접 적는 칸이 아니라 Scene 칸의 장면 ID로부터 채워진다 (SceneStage.csv의 Props 칸).
    //   (빈칸) = 이전 줄 그대로 유지,  none = 소품 전부 치우기
    //
    // 조사 화면의 오브젝트와 달리 **누를 수 없다.** 일반 대화 장면에서는 조사를 하지 않으므로
    // 그냥 그림일 뿐이고, 클릭은 전부 통과해서 대사 진행을 방해하지 않는다.
    // 위치는 조사 오브젝트와 같은 IllustLayout.csv를 쓰므로 배치 도구로 잡으면 된다.
    public string propNames;


    // 지금 말하는 캐릭터의 자리(L/C/R). 대사가 타이핑되는 동안 그 캐릭터만 입을 뻐끔거린다.
    // 빈 값이면 Speaker 이름으로 자동 인식한다 (Dialogues/Characters.csv의 매핑 사용).
    // "none"이면 아무도 입을 움직이지 않는다 (나레이션 등).
    public string talkerSlot;

    // ===== 종이질감 연출 (프롤로그 / 엔딩) =====
    // 평소 화면 대신 "단색 종이 + 선화 + 계속 바뀌는 종이결"을 보여주는 연출이다.
    // 자세한 것은 PaperEffectController.cs 맨 위 설명을 보면 된다.
    //
    // CSV의 Paper 칸:
    //   (빈칸)  앞 줄 그대로        <- 대부분의 줄은 비워 둔다
    //   White   흰 종이 + 검은 선화
    //   Black   검은 종이 + 흰 선화
    //   Off     연출 끄기 (평소 화면으로 돌아간다)
    //
    // 빈칸 이어받기는 CSV를 읽을 때 미리 계산해 둔다(DialogueSystem.ResolvePaperModes).
    // 그래서 이 필드에는 "이 줄에서 실제로 적용할 값"이 이미 채워져 있다 - 세이브를 연출
    // 도중에 불러와도 중간부터 바로 올바른 상태가 된다.
    public PaperEffectController.Mode paperMode = PaperEffectController.Mode.Off;

    // CSV의 PaperBackground 칸: 배경 그림도 선화로 같이 얹을지 (TRUE / FALSE).
    // FALSE(기본)면 단색 종이만 깔리고 인물 선화만 보인다.
    // Paper 칸과 마찬가지로 빈칸은 앞 줄 그대로다.
    public bool paperBackground;

    [Header("사운드 연출 (선택)")]
    public AudioClip bgmToPlay;        // 재생할 BGM (예: 빗소리, 천둥소리)[cite: 2]
    public AudioClip sfxToPlay;        // 재생할 효과음 (예: 문 여는 소리, 타격음)[cite: 2]

    [Header("아이템/단서 획득 (선택)")]
    public string acquireItemName;     // 이 대사 출력 시 획득할 아이템 (예: "디지털 카메라 SD카드")[cite: 2]

    [Header("미니게임 (선택)")]
    // CSV의 LineType이 "Minigame"인 행에서만 채워진다. isMinigame이 true면
    // DialogueSystem.ShowNextSentence()가 대사를 표시하는 대신 MinigameController를 띄운다.
    //
    // 지금은 실제 미니게임 기획(조작 방식, 난이도, 아트)이 하나도 정해지지 않은 상태라,
    // "버튼 하나 누르면 무조건 성공"하는 완전한 스텁으로만 구현되어 있다(MinigameController.cs
    // 참고). 그래서 여기 필드도 실제로 게임에 필요한 최소한(라벨 문구 + 실패 시 엔딩)만 남겨뒀다.
    //
    // ===== 나중에 진짜 미니게임을 만들 때 확장하는 방법 =====
    // 예를 들어 "제한시간 안에 정답 상자 클릭" 같은 실제 조작이 정해지면:
    //   1) 여기에 필요한 파라미터 필드를 추가한다 (예: minigameTimeLimit, minigameBoxCount,
    //      minigameCorrectIndex 등 - 조작 방식에 맞는 것으로).
    //   2) DialogueSystem.LoadDialogueFromCSV()의 "Minigame" 파싱 부분에서 CSV 컬럼을
    //      읽어와 그 필드를 채우는 코드를 추가한다 (MinigameLabel/TargetEnding을 읽는
    //      코드가 이미 있으니 그 옆에 나란히 추가하면 된다).
    //   3) MinigameController.StartMinigame()의 시그니처에 필요한 파라미터를 추가하고,
    //      내부 구현(지금의 "버튼 하나" 대신 실제 UI/로직)을 새로 짠다.
    //   4) DialogueSystem.ShowNextSentence()가 StartMinigame()을 호출하는 부분은 인자만
    //      늘어날 뿐 구조는 그대로 - onSuccessCallback/onFailCallback으로 성공/실패를
    //      알려주는 흐름(대사 계속 진행 vs GameFlowManager.TriggerEnding)은 이미 완성되어
    //      있으므로 손댈 필요 없다.
    // 즉, 이 필드들과 성공/실패 콜백 배관은 미니게임의 "겉모습"이 무엇으로 바뀌든 그대로 쓸 수
    // 있게 설계되어 있고, 바뀌는 건 MinigameController.cs의 내부 구현뿐이다.
    public bool isMinigame;
    public string minigameLabel;       // 미니게임 안내 문구 (CSV의 MinigameLabel 컬럼)
    public EndingType minigameFailEnding; // 실패 시 연결할 엔딩 (CSV의 TargetEnding 컬럼 재사용,
                                           // 지금 스텁은 항상 성공하므로 실제로 쓰이진 않지만
                                           // 나중에 진짜 실패 조건이 생기면 바로 쓸 수 있게 남겨둠)

    // ===== 미니게임 2: 시나리오 진행형 타임어택 (TimeAttackController.cs 참고) =====
    // 위의 미니게임 스텁들("버튼 하나 누르면 성공")과는 종류가 다르다. 이건 그 자리에서
    // 성공/실패를 즉시 가리는 게 아니라, "지금부터 제한시간 안에 특정 세이브포인트까지
    // 도달해야 한다"는 배경 타이머를 하나 켜두는 용도다. CSV의 MinigameTimeLimit 칸에
    // 초 단위 숫자가 적혀 있는 Minigame 행에서만 채워진다(0이면 "이 행은 타이머를 켜지
    // 않는다"는 뜻 - 나머지 미니게임 행들처럼 그냥 스텁으로만 동작한다).
    //   MinigameTimeLimit : 제한시간(초). 예) 300 = 5분.
    // 시간이 다 되기 전에, 아무 대사/조사/미니게임 행이든 MinigameTimerStop 칸이 TRUE인
    // 행에 도달하면(=플레이어가 목표 지점까지 왔다는 뜻) 타이머가 조용히 꺼진다(성공,
    // TimeAttackController.StopIfRunning() 참고 - 세이브 창은 뜨지 않는다).
    // 시간이 다 되면(도달 전) TimeAttackController가 곧바로 minigameFailEnding(=이 행의
    // TargetEnding 칸, 보통 Bad_D)으로 엔딩을 발동시킨다 - 지금 대사가 어디까지 진행됐든,
    // 조사 화면이나 다른 미니게임 패널이 열려 있든 상관없이 즉시 끼어든다.
    public float minigameTimeLimitSeconds;

    // 이 행에 도달하면 진행 중인 타임어택 타이머를 조용히 끈다(위 minigameTimeLimitSeconds
    // 주석 참고). Minigame 행이 아니라 아무 LineType에나 적을 수 있다 - 목표 지점이 보통
    // 평범한 대사/나레이션 한 줄이기 때문이다.
    public bool minigameTimerStop;

    // ===== 미니게임 3: 번호 입력(금고 키패드) - KeypadMinigameController.cs 참고 =====
    // Minigame 행에 MinigameAnswer 칸이 채워져 있으면, "버튼 하나 누르면 성공"하는 스텁
    // 대신 숫자 키패드가 뜬다. 비어 있으면 예전처럼 스텁으로 동작하므로, 이미 적어둔
    // 다른 미니게임 행들은 아무 영향도 받지 않는다.
    //   MinigameAnswer : 정답. 숫자를 그대로 적거나(예: 145678), "원본+이동값"으로 적는다(예: 812345+3).
    //                    뒤쪽 형식은 각 자리를 그 수만큼 민 값(시저 암호)이 정답이 된다.
    //   MinigameHint   : 키패드 아래에 작게 뜨는 힌트 한 줄. 비우면 힌트 줄이 안 나온다.
    public string minigameAnswer;
    public string minigameHint;

    // ===== 미니게임 4: 화살표 순서 입력 전용 칸 - CSV의 MinigameNotes =====
    // **한 줄에** 화살표를 몇 개 띄울지. 0(또는 빈 칸)이면 이 미니게임을 쓰지 않는다는
    // 뜻이고, 1 이상이면 DialogueSystem이 RhythmMinigameController를 띄운다.
    // 이 미니게임은 이런 줄을 세 번 통과해야 하고 줄마다 제한 시간이 있는데, 줄 수와
    // 제한 시간은 CSV가 아니라 RhythmMinigameController의 인스펙터 값으로 조절한다
    // (새 CSV 컬럼을 추가하지 않기 위해 - 팀 규칙, CSV_가이드.md 참고).
    // 실패하면 이 행의 TargetEnding(minigameFailEnding)으로 간다.
    public int minigameNoteCount;

    [Header("조사 모드 (선택)")]
    // CSV의 LineType이 "Investigate"인 행에서만 채워진다. isInvestigation이 true면
    // DialogueSystem.ShowNextSentence()가 대사를 표시하는 대신 InvestigationController를
    // 띄운다 - 위의 미니게임(isMinigame)과 완전히 동일한 배관 구조이고, 자리만
    // InvestigationController로 바뀐 것뿐이다.
    //
    // investigationId는 InvestigationData.csv의 InvestigationId 칸과 매칭된다.
    // 이 id는 배경 그림 파일 이름과 똑같이 쓴다 (예: BG_01_MyDesk). 배경 하나가 곧 조사
    // 화면 하나이므로, 새 조사 화면을 만들고 싶으면 CSV에 그 배경 이름으로 줄을 추가하면 된다.
    // 씬에 미리 만들어둘 것은 전혀 없다 - 조사 화면은 CSV를 보고 그때그때 만들어진다
    // (InvestigationController.cs 상단 주석 참고).
    public bool isInvestigation;
    public string investigationId;

    [Header("추리 파트 (선택)")]
    // CSV의 LineType이 "Deduction"인 행에서만 채워진다. 미니게임/조사와 완전히 같은
    // 배관 구조이고, 자리만 DeductionController로 바뀐 것뿐이다.
    //
    // deductionId는 Resources/Dialogues/DeductionData.csv의 DeductionId 칸과 매칭된다.
    // 문제를 전부 맞히면 다음 대사로 이어지고, 하나라도 틀리면 그 보기에 지정된 엔딩
    // (기본값 Bad_D)으로 바로 넘어간다. 자세한 내용은 DeductionController.cs 참고.
    public bool isDeduction;
    public string deductionId;

    [Header("대사 도중 선택지 (선택)")]
    // ===== 대본 중간에서 갈라지는 선택지 =====
    // 원래 선택지(DialogueData.choices)는 "대본의 모든 줄을 다 보여준 뒤"에 한 번 뜨는 구조라,
    // CSV의 Choice 행을 파일 중간에 적어두면 조용히 무시됐다. 그래서 한 장면 안에서
    // 갈라지는 선택지를 만들 수 없었다(예: #04 장면 도중의 분기).
    //
    // 이 필드가 채워진 줄은 미니게임/조사/추리 줄과 완전히 같은 배관을 탄다.
    //   - CSV에서 Choice 행이 "맨 끝이 아닌 자리"에 있으면 LoadDialogueFromCSV()가
    //     그 자리에 이 줄을 하나 만들어 끼워 넣는다 (연달아 붙은 Choice 행은 한 묶음).
    //   - ShowNextSentence()가 이 줄을 만나면 대사를 띄우는 대신 선택지 패널을 띄운다.
    //   - 고른 선택지에 TargetEnding이 적혀 있으면 엔딩으로, NextScenario가 적혀 있으면
    //     그 대본으로 간다. 둘 다 비어 있으면 "그냥 진행"이라 다음 줄로 이어진다.
    //
    // 이 줄에도 IsFadeOut을 적을 수 있다. TRUE면 화면을 암전시켰다가 밝힌 뒤에 선택지를
    // 띄운다 (일반 대사 줄의 IsFadeOut과 같은 연출. DialogueSystem.ShowInlineChoicesWithFade 참고).
    // 암전 중에 Scene/Standing 칸으로 무대를 바꿔둘 수도 있다.
    //
    // 대본 맨 끝에 몰려 있는 Choice 행은 지금까지와 똑같이 DialogueData.choices로 들어가므로,
    // 이미 만들어둔 CSV들은 아무 영향도 받지 않는다.
    public bool isChoice;
    public List<Choice> inlineChoices;
}