using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public class DialogueSystem : MonoBehaviour
{
    [Header("UI 연결")]
    public TMP_Text speakerText;
    public TMP_Text sentenceText;
    public GameObject choicePanel;
    public GameObject choiceButtonPrefab;
    public Transform choiceContainer;

    [Header("빠른 진행 버튼 (대화창 옆)")]
    [Tooltip("자동 진행 토글 버튼. SettingsManager.Current.autoAdvance와 그대로 연동된다.")]
    public Button autoButton;
    [Tooltip("스킵(이미 읽은 대사만) 토글 버튼.")]
    public Button skipAlreadyReadButton;
    [Tooltip("스킵(강제, 안 읽은 대사도 전부) 토글 버튼.")]
    public Button skipForceButton;
    [Tooltip("위 세 버튼이 켜짐 상태일 때 입힐 색.")]
    // 예전 기본값은 금색(1, 0.86, 0.45)이었다. 검정 테마에 맞춰 같은 밝기의 회색으로 바꿨다.
    // 씬에 이 값을 따로 저장해 둔 곳은 없어서(확인했다) 이 기본값이 그대로 쓰인다.
    public Color toggleActiveColor = new Color(0.86f, 0.86f, 0.86f);
    [Tooltip("위 세 버튼이 꺼짐 상태일 때 입힐 색.")]
    public Color toggleInactiveColor = Color.white;

    [Header("대화창 꾸미기")]
    [Tooltip("대화창 전체(DialoguePanel). 비워두면 씬에서 이름으로 찾는다.")]
    public GameObject dialoguePanel;
    [Tooltip("화자 이름을 감싸는 상자. 이름이 없는 지문일 때 통째로 숨긴다. 없어도 동작한다.")]
    public GameObject speakerNameBox;
    [Tooltip("게임 시작 시 대화창 모양(색/여백/글자 크기)을 코드에서 다듬을지 여부.")]
    public bool autoStyleDialogueBox = true;

    // 대사가 아직 남아 있음을 알려주는 작은 삼각형(▼). 코드로 만들어 붙인다.
    private TMP_Text continueIndicator;

    [Header("프로토타입 테스트용 대사 데이터")]
    public DialogueData currentDialogue;

    // ===== 특정 챕터만 바로 열어 보고 싶을 때 (에디터 전용) =====
    // 비워 두면 평소대로 scenario_01부터 시작한다. 여기에 CSV 이름을 적으면 "새 게임"이
    // 그 대본부터 시작한다 - 아직 앞 챕터와 이어지지 않은 대본(예: 목업 scenario_04)을
    // 확인할 때 쓴다.
    // 빌드에는 들어가지 않는다(#if UNITY_EDITOR). 실수로 적어 둔 채 빌드해도 안전하다.
    [Header("테스트용: 새 게임을 이 대본부터 시작 (에디터에서만, 비우면 scenario_01)")]
    public string testStartScenarioCsv = "";
    private int lineIndex = 0;

    // 조사 줄의 세이브포인트 창을 이미 보여준(또는 불러오기로 건너뛰어야 하는) 줄 번호. 같은 줄에서 창이 두 번 뜨는 것을 막는다.
    private int suppressSaveIndex = -1;

    // 지금 진행 중인 CSV 파일 이름(확장자 제외). 세이브/로드에서 "어디까지 봤는지"를
    // 기록하고 복원하는 데 쓴다 (SavePointManager.cs 참고).
    private string currentScenarioCsv = "";
    public string CurrentScenarioCsv => currentScenarioCsv;

    // CSV 줄이 아니라 "조사 중 어떤 화면에 도착한 순간"에 세이브포인트를 찍고 싶을 때 쓴다
    // (예: #07 자료실을 마치고 화살표로 사장실 앞에 도착했을 때).
    // lineIndex는 "다음에 보여줄 줄"이라서, 지금 조사 줄 바로 다음의 Investigate 줄(= 그 화면을
    // 여는 줄)이 저장 위치가 된다. 불러오면 그 화면이 바로 열린다.
    //
    // screenId : 지금 도착한 조사 화면 id. 다음 줄이 바로 그 화면을 여는 조사 줄이면 저장한 뒤
    //            그 줄은 건너뛴다. 이미 그 화면에 와 있는데 조사가 끝나고 같은 줄이 또 실행되면
    //            같은 화면이 다시 열려서(문을 눌러도 아무 일도 안 일어나 보임) 다음으로 못 넘어간다.
    public void ReachSavePointAtNextLine(string savePointId, string screenId)
    {
        if (SavePointManager.Instance == null) return;
        SavePointManager.Instance.ReachSavePoint(savePointId, currentScenarioCsv, lineIndex);

        if (currentDialogue != null && currentDialogue.lines != null &&
            lineIndex >= 0 && lineIndex < currentDialogue.lines.Count)
        {
            var next = currentDialogue.lines[lineIndex];
            if (next.isInvestigation && !string.IsNullOrWhiteSpace(next.investigationId) &&
                string.Equals(next.investigationId.Trim(), screenId, System.StringComparison.OrdinalIgnoreCase))
            {
                lineIndex++;
            }
        }
    }

    // 지금 몇 번째 줄까지 진행했는지. lineIndex는 "다음에 보여줄 줄"을 가리키므로,
    // 이어하기를 할 때 이 값을 그대로 lineIndex에 넣으면 저장 시점의 다음 줄부터 이어진다.
    public int CurrentLineIndex => lineIndex;

    // UIManager.cs/MinigameController.cs와 동일한 싱글톤 패턴. InvestigationController가
    // "Talk" 타입 조사 오브젝트를 처리할 때 기존 대사창(speakerText/sentenceText)을
    // 빌려 쓰기 위해 이 Instance를 통해 접근한다 (ShowInvestigationLine() 참고).
    public static DialogueSystem Instance;

    // UIManager.cs와 동일한 방식: 씬에 미리 연결해둘 필요 없이 자기 GameObject에서
    // AudioSource를 직접 확보한다 (없으면 새로 붙인다). SFX/BGM을 동시에 겹쳐 들려줘야 하니
    // (예: 발소리 SFX 위에 빗소리 BGM) 두 개로 분리했다. 같은 종류(SFX끼리, BGM끼리)는
    // 한 번에 하나만 재생된다 - 아래 규칙 참고.
    //
    // ===== CSV의 SFX/BGM 칸 사용법 (ApplyLineAudio 참고) =====
    // 파일 위치: SFX는 Assets/Resources/Sounds/SFX/, BGM은 Assets/Resources/Sounds/ 바로 밑.
    // 둘 다 확장자 없이 파일명만 적는다. 기준은 "다음 문장(대사 한 줄)"으로 넘어갈 때마다
    // 매번 적용된다 (CSV 파일이 바뀌는 것과는 무관함):
    //   1) 칸이 비어있는 줄로 넘어가면 그 시점에 재생 중이던 걸 끊는다(정지).
    //   2) 칸에 적힌 이름이 지금 재생 중인 것과 같으면 그대로 이어간다(재시작 안 함).
    //      -> N번 줄부터 M번 줄까지 계속 이어지게 하려면, N~M 줄 전부에 같은 파일명을
    //         적어두면 된다. M+1번 줄에서 칸을 비우면 그때 끊긴다.
    //   3) 칸에 지금과 다른 이름이 적혀있으면, 이전 것을 멈추고 새 걸로 전환한다.
    // CSV 파일(씬)이 바뀌어도 이 규칙은 그대로 적용된다 - 새 CSV 첫 줄이 비어있으면 끊기고,
    // 같은 이름이 적혀있으면 이어진다.
    // 주의: SFX는 더 이상 PlayOneShot이 아니라서(끊을 수 있어야 하므로) 짧은 효과음 두 개를
    // 동시에 겹쳐 재생할 수는 없다 - 새 SFX가 시작되면 이전 SFX는 그 즉시 끊긴다.
    private AudioSource sfxSource;
    private AudioSource bgmSource;

    [Header("화면 연출")]
    // DialogueLine.isFadeOut 줄을 보여줄 때 쓰는 화면 전체 검은 오버레이.
    // 시간 경과/장소 전환처럼 급격한 배경·대사 전환을 암전으로 부드럽게 가리는 용도.
    public CanvasGroup fadeCanvasGroup;
    public float fadeDuration = 0.5f;   // 암전/복귀 각각에 걸리는 시간(초)
    public float blackHoldDuration = 1f; // 완전히 검게 된 채로 유지되는 시간(초)
    // 조사가 끝난 직후의 암전에 쓰는 검은 화면 유지 시간(초). 모든 조사는 끝나면 (다음 줄의
    // IsFadeOut 칸과 상관없이) 이 시간만큼 어둠을 유지한 뒤 다음 장면으로 넘어간다.
    public float postInvestigationBlackHoldDuration = 1f;

    // ===== 스킵 중에는 암전도 휘리릭 지나간다 =====
    // 예전에는 스킵을 눌러도 암전만은 제 속도(fadeDuration + 유지시간 + fadeDuration,
    // 합쳐서 2초)로 다 재생돼서, 암전이 많은 구간에서 스킵이 멈춘 것처럼 느껴졌다.
    // 스킵 중이면 이 짧은 시간을 대신 쓰고, 검은 화면 유지도 건너뛴다.
    // 암전이 진행되는 도중에 스킵을 눌러도 그 자리에서 바로 빨라진다(Fade 참고).
    [Tooltip("스킵 중일 때 암전/복귀에 걸리는 시간(초). 0이면 즉시.")]
    public float fadeSkipDuration = 0.06f;

    // 지금 스킵 중인가 (암전 속도와 검은 화면 유지 시간을 정할 때 쓴다).
    private bool IsSkipping => skipMode != SkipMode.None;

    // 조사 종료 콜백에서 켜고, 다음 줄을 보여줄 때 한 번 읽고 바로 끈다(ShowNextSentence 참고).
    private bool nextLineFollowsInvestigation;

    // 암전 코루틴이 도는 동안 스페이스/클릭으로 대사를 건너뛰지 못하게 막는 플래그.
    private bool isFading;

    // =================================================================================
    // 텍스트 타이핑 연출 / 자동 진행 (환경설정의 "텍스트 속도", "자동 진행"과 연결)
    // =================================================================================
    // ===== 동작 흐름 =====
    //   1) 대사 한 줄이 표시되면 TypeSentence 코루틴이 글자를 하나씩 늘려가며 찍는다.
    //      찍는 동안 말하는 캐릭터의 스탠딩은 입을 뻐끔거린다(StageController.SetTalking).
    //   2) 타이핑 도중에 플레이어가 클릭/스페이스를 누르면 "다음 줄로 넘어가는" 게 아니라
    //      "지금 줄을 즉시 전부 표시"한다. (미연시의 표준 동작)
    //   3) 다 찍힌 뒤 다시 누르면 그때 다음 줄로 넘어간다.
    //   4) 환경설정에서 자동 진행이 켜져 있으면, 다 찍힌 뒤 잠시 기다렸다가 알아서 넘어간다.
    //
    // 속도와 자동 진행 여부는 SettingsManager.Current에서 매번 읽어오므로, 설정 화면에서
    // 값을 바꾸면 다음 대사부터 바로 반영된다.

    // 지금 글자를 찍고 있는 중인지. Update()가 "즉시 완성"과 "다음 줄" 중 뭘 할지 판단하는 기준.
    private bool isTyping;

    // 돌아가고 있는 타이핑 코루틴. 새 줄을 표시할 때 이전 것을 확실히 멈추기 위해 들고 있는다.
    private Coroutine typingRoutine;

    // 돌아가고 있는 자동 진행 대기 코루틴. 플레이어가 수동으로 넘기면 취소해야 한다.
    private Coroutine autoAdvanceRoutine;

    // 지금 화면에 찍고 있는 대사의 "완성된 전체 문장". 타이핑을 건너뛸 때 이걸 통째로 넣는다.
    private string currentFullSentence = "";

    // 지금 표시 중인 줄. 자동 진행/립싱크 처리에 화자 정보가 필요해서 들고 있는다.
    private DialogueLine currentLine;

    // =================================================================================
    // 스킵 (환경설정과 무관하게 대사창 버튼으로만 켜고 끄는 "빠른 진행" 기능)
    // =================================================================================
    // AlreadyRead : 예전에 본 적 있는 줄만 빠르게 넘기고, 처음 보는 줄에서 자동으로 멈춘다.
    // Force       : 읽었든 안 읽었든 전부 넘기고, 선택지/미니게임/조사/추리 등 다른 UI가
    //               뜨기 직전까지만 진행한다.
    // Auto(자동 진행)와 스킵은 결국 둘 다 ShowNextSentence()/ShowNextPage()를 부르는
    // 같은 진행 로직이라, 동시에 두 개가 돌면 이중 진행이 생긴다. 그래서 서로 배타적으로
    // 동작하도록 만든다 (SetSkipMode/OnPageFullyShown/HandleSettingsChanged 참고).
    public enum SkipMode { None, AlreadyRead, Force }
    private SkipMode skipMode = SkipMode.None;
    private Coroutine skipRoutine;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void OnEnable()
    {
        if (SettingsManager.Instance != null) SettingsManager.Instance.OnSettingsChanged += HandleSettingsChanged;
    }

    private void OnDisable()
    {
        if (SettingsManager.Instance != null) SettingsManager.Instance.OnSettingsChanged -= HandleSettingsChanged;
    }

    // 설정값이 바뀔 때마다 불린다(설정창의 슬라이더/토글을 움직일 때마다). 자동 진행 토글이
    // 설정창 쪽에서 켜졌을 수도 있으므로, 대사창 AUTO 버튼 색을 맞추고, 스킵 중이었다면
    // 자동 진행과 스킵이 동시에 돌지 않도록 스킵을 꺼준다.
    private void HandleSettingsChanged()
    {
        UpdateAutoButtonVisual();

        if (SettingsManager.Instance == null || !SettingsManager.Instance.Current.autoAdvance)
        {
            // 자동 진행을 껐는데 이미 예약돼 있던 대기 코루틴을 그냥 두면, 꺼진 뒤에도
            // 대기 시간이 다 되는 순간 한 줄이 저절로 넘어가버린다 - 그걸 막기 위해
            // 꺼지는 즉시 취소한다.
            StopAutoAdvanceRoutine();
            return;
        }

        if (skipMode != SkipMode.None)
        {
            SetSkipMode(SkipMode.None);
            return;
        }

        // 자동 진행은 원래 "타이핑이 끝나는 순간"(OnPageFullyShown)에만 예약된다. 그런데
        // 이미 다 찍혀 있는 줄을 보고 있는 도중에 AUTO를 켜면 그 타이밍이 지나가버려서,
        // 다음 줄이 나올 때까지 아무 반응이 없는 것처럼 보인다. 그래서 지금 막 켠 순간에도
        // "이미 다 찍혔고 아무것도 안 막혀있는" 상태면 바로 한 번 더 예약해준다.
        //
        // 단, 암전 중이면 예약하지 않는다. 암전 중에는 화면이 검어서 "지금 보고 있는 줄"이
        // 아예 보이지 않는데, 여기서 예약하면 검은 화면 뒤로 대사가 혼자 넘어가버린다
        // (AutoAdvanceAfterLine의 isFading 주석 참고). 암전이 끝나고 다음 줄이 다 찍히는
        // 순간 OnPageFullyShown()이 정상적으로 예약하므로 AUTO가 끊기지는 않는다.
        if (currentLine != null && !isTyping && !isFading &&
            autoAdvanceRoutine == null && !IsBlockedByOtherUI())
        {
            OnPageFullyShown();
        }
    }

    // =================================================================================
    // 대화창 모양 다듬기
    // =================================================================================
    // 씬에 만들어져 있는 대화창은 프로토타입용이라 글자가 창을 넘치고 여백도 없었다.
    // 씬 파일을 직접 고치면 팀원끼리 충돌이 잦으므로, 게임이 시작될 때 코드에서 모양을
    // 잡아준다. 인스펙터에서 autoStyleDialogueBox를 끄면 씬에 만들어둔 모양이 그대로 쓰인다.
    //
    // 여기서 하는 일:
    //   - 대화창 배경을 반투명한 짙은 남색으로 (선화 일러스트 위에서 글자가 잘 읽히게)
    //   - 글자에 안쪽 여백을 줘서 창 테두리에 붙지 않게
    //   - 넘치는 글자는 다음 쪽으로 넘기도록 설정 (StartTyping의 쪽 나누기와 짝을 이룬다)
    //   - 화자 이름을 굵게, 살짝 크게, 강조색으로
    //   - 오른쪽 아래에 "계속" 표시(▼)를 붙인다
    // 대화창 크기 기준값. 캔버스가 1440x1080이라는 전제로 잡은 값이다.
    //
    // 대화창 그림(Assets/Resources/Illusts/UI/DialogueBox.png, 투명 배경)은 화면 전체
    // 크기 한 장(원본 3000x2250, 4:3)이다. 검은 띠는 그림 속 x 0~1440(화면 폭 전체), y 760~1080이고 그 안의 흰 선이 y 825에 있다.
    // 아래 값은 전부 이 그림 속 좌표(왼쪽 위 기준 px)에서 뽑았다. 그림을 바꾸면 여기만 고치면 된다.
    // 그림이 없으면 예전처럼 반투명 검은 판으로 그린다.
    private const string DialogueArtPath = "Illusts/UI/DialogueBox";
    // 그림+대화창 전체를 아래로 내리는 양. 그림의 띠 맨 아래(단색 부분)가 그만큼 화면 밖으로 나간다.
    // 띠 위쪽 페이드 구간이 화면 가운데 그림(흰 선화)과 덜 겹치게 하려고 내렸다.
    private const float DialogueArtShift = 40f;
    private const float DialogueBoxHeight = 320f - DialogueArtShift;   // 대화창 전체 높이 (그림 속 y 760~1080을 40 내려 화면 y 800~1080)
    private const float DialogueSideMargin = 0f;    // 왼쪽 여백 (그림의 검은 띠가 화면 폭 전체)
    private const float DialogueRightMargin = 0f;   // 오른쪽 여백
    private const float DialogueBottomMargin = 0f;  // 아래 여백 (그림의 검은 띠가 화면 맨 아래까지)
    private const float DialogueTopY = 760f;        // 대화창 위쪽 가장자리의 그림 속 y (검은 띠가 시작되는 곳)
    private const float DialogueLineTop = 65f;      // 흰 선의 대화창 위에서부터의 거리 (그림 속 y 825)
    private const float DialogueContentLeft = 174f; // 선 왼쪽 끝(그림 x 162)보다 살짝 안쪽
    private const float DialogueContentRight = 174f; // 선 오른쪽 끝(그림 x 1278)보다 살짝 안쪽 (대화창 오른쪽 끝에서의 거리)
    private const float DialogueTextTopInset = DialogueLineTop + 16f;   // 대사는 선 아래에서 시작
    private const float DialogueTextBottomInset = 30f;
    // 조사 화면의 대사창: AUTO/SKIP 버튼은 항상 숨긴다.
    // 말하는 사람(이름)이 있으면 평소처럼 흰 선 있는 그림을 쓰고, 이름이 없는 조사 설명일 때만
    // 흰 선이 없는 같은 검은 띠 그림(InvestigationTextBox.png)을 쓴다. 이때는 선이 없으므로
    // 대사가 띠 맨 위쪽에서 시작한다.
    private const string InvestigationArtPath = "Illusts/UI/InvestigationTextBox";
    private const float InvestigationTextTopInset = DialogueTextTopInset;   // 선 없는 띠도 화자 있는 대사와 같은 높이에서 대사를 시작한다 (띠 위쪽 페이드 구간은 흰 배경에서 글자가 안 보임)
    private bool investigationBox;                   // 지금 조사 대사인지 (AUTO/SKIP 숨김)
    private bool linelessBox;                        // 지금 흰 선 없는 그림을 쓰는지 (이름 없는 조사 설명)
    private Sprite dialogueArtSprite;                // 평소 대화창 그림
    private Sprite investigationArtSprite;           // 조사 대화창 그림 (없으면 평소 그림을 그대로 쓴다)
    private GameObject dialogueArt;                  // 대화창 그림 (긴 독백 때는 숨긴다)
    private GameObject dialogueTopEdge;              // 그림이 없을 때만 그리는 위쪽 픽셀 테두리
    private Button logButton;                        // LOG(대사 기록) 버튼 - 코드로 만들 때만 생긴다
    private bool quickButtonsMadeByCode;             // AUTO/SKIP을 코드로 만들었는지 (그림이 있으면 글자만 보이게 한다)

    // ===== 씬이 막 시작된 동안에는 퀵버튼(AUTO/SKIP/SKIP ALL/LOG)을 받지 않는다 =====
    // 타이틀의 "시작하기" 버튼은 화면 오른쪽 아래(오른쪽에서 72, 아래에서 72, 가로 280)에 있고,
    // 게임 씬의 퀵버튼은 대화창 오른쪽 위 흰 선 위에 놓인다. 두 캔버스 모두 1440x1080 기준이라
    // 좌표를 그대로 비교할 수 있는데, 실제로 이렇게 겹친다.
    //
    //   시작하기 : x 1088~1368, y 212~270
    //   SKIP ALL : x 1110~1202, y 219~259   <- 시작하기 영역 안에 통째로 들어간다
    //   LOG      : x 1218~1266, y 219~259   <- 역시 통째로 들어간다
    //
    // 그래서 "시작하기"를 누른 자리에서 마우스를 움직이지 않고 첫 대사를 넘기려고 한 번 더
    // 누르면, 그 클릭이 SKIP ALL에 들어가 프롤로그가 혼자 몇 초 동안 쭉 넘어가 버렸다.
    // 게다가 그 클릭은 대사를 넘기지도 않는다(IsPointerOverButton이 삼킨다). 누른 사람에게는
    // "아무 반응이 없더니 갑자기 대사가 휘리릭 지나간다"로 보여서 원인을 찾기가 어려웠다.
    //
    // 근본 해결은 둘 중 하나를 다른 자리로 옮기는 것이지만, 그건 화면 구도를 바꾸는 일이라
    // 여기서는 "씬이 시작되고 잠깐은 퀵버튼을 누른 것으로 치지 않는다"로 막는다.
    // 이 시간 안에 눌러도 아무 일도 일어나지 않을 뿐, 버튼이 회색으로 변하지는 않는다.
    //
    // ===== AUTO는 막지 않는다 =====
    // AUTO는 x 960~1022라서 시작하기(x 1088~)와 애초에 겹치지 않는다. 잘못 눌릴 일이 없으니
    // 막을 이유도 없고, 시작하자마자 자동 진행으로 보고 싶은 사람을 괜히 기다리게 할 뿐이다.
    // 막는 것은 SKIP / SKIP ALL / LOG 셋이다.
    private const float QuickButtonGraceSeconds = 2.5f;

    // 퀵버튼을 다시 받기 시작하는 시각. Start()에서 정한다.
    // Time.timeScale의 영향을 받지 않도록 unscaledTime을 쓴다 (미니게임이 시간 배속을 건드려도
    // 유예 시간이 늘었다 줄었다 하지 않게).
    private float quickButtonsReadyAt;

    private const float SpeakerBoxHeight = 56f;     // 이름 칸 높이
    private const float SentenceFontSize = 28f;     // 대사 글자 크기 (Figma DialogueBox)
    private const float SpeakerFontSize = 26f;      // 이름 글자 크기 (Figma DialogueBox)
    private const float SentenceLineSpacing = 40f;  // 대사 줄 간격 (TMP em/100 단위, Figma의 줄 높이 160%에 맞춤)
    private const float SpeakerAccentGap = 22f;     // 이름 앞 마름모 표시 자리

    // ----- 대화창 색 (Figma DialogueBox 디자인 값에서 색기를 뺀 검정 테마) -----
    // UITheme의 Label / Title / (흐린 글자) / Active / Accent 와 같은 회색 단계다.
    private static readonly Color SpeakerNameColor = new Color32(0xD3, 0xD3, 0xD3, 0xFF);
    private static readonly Color SentenceColor = new Color32(0xE9, 0xE9, 0xE9, 0xFF);
    private static readonly Color ControlIdleColor = new Color32(0x75, 0x75, 0x75, 0xFF);
    private static readonly Color ControlActiveColor = new Color32(0xE1, 0xE1, 0xE1, 0xFF);
    private static readonly Color DialogueAccentColor = new Color32(0xA1, 0xA1, 0xA1, 0xFF);

    private void StyleDialogueBox()
    {
        if (!autoStyleDialogueBox) return;

        // 대화창 찾기
        if (dialoguePanel == null && sentenceText != null)
        {
            var t = sentenceText.transform.parent;
            if (t != null) dialoguePanel = t.gameObject;
        }
        if (dialoguePanel == null) return;

        // ----- 대화창 전체 크기/위치 -----
        // 씬에 만들어져 있던 크기가 제각각이라 글자가 넘치거나 잘렸다. 화면 아래쪽에
        // 일정한 크기로 고정한다.
        var panelRect = dialoguePanel.GetComponent<RectTransform>();
        if (panelRect != null)
        {
            panelRect.anchorMin = new Vector2(0f, 0f);
            panelRect.anchorMax = new Vector2(1f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.offsetMin = new Vector2(DialogueSideMargin, DialogueBottomMargin);
            panelRect.offsetMax = new Vector2(-DialogueRightMargin, DialogueBottomMargin + DialogueBoxHeight);
        }

        // ----- 대화창 배경 -----
        // 그림이 있으면 그림이 배경이고, 없으면 검은 판을 깐다. (선화 위에 흰 글자를 올려야 한다)
        var bg = dialoguePanel.GetComponent<UnityEngine.UI.Image>();
        CreateDialogueArt();
        if (bg != null)
        {
            bg.color = dialogueArt != null ? new Color(0f, 0f, 0f, 0f) : new Color(0f, 0f, 0f, 0.86f);
        }
        CreateDialogueTopEdge();

        // ----- 화자 이름 칸 -----
        // 대화창 왼쪽 위에 얹는다. 이름이 없는 지문일 때는 통째로 숨긴다.
        if (speakerText != null)
        {
            var nameRect = speakerText.GetComponent<RectTransform>();
            if (nameRect != null && speakerText.transform.parent == dialoguePanel.transform)
            {
                nameRect.anchorMin = new Vector2(0f, 1f);
                nameRect.anchorMax = new Vector2(0f, 1f);
                nameRect.pivot = new Vector2(0f, 1f);
                if (dialogueArt != null)
                {
                    // 그림의 흰 선 바로 위, 선 왼쪽 끝에 맞춘다.
                    // 흰 선 바로 위. 앞에 마름모 표시가 붙으므로 그만큼 오른쪽에서 시작한다.
                    nameRect.anchoredPosition = new Vector2(DialogueContentLeft + SpeakerAccentGap, -(DialogueLineTop - SpeakerBoxHeight - 4f));
                }
                else
                {
                    nameRect.anchoredPosition = new Vector2(30f, -14f);
                }
                nameRect.sizeDelta = new Vector2(400f, SpeakerBoxHeight);
            }

            speakerText.fontStyle = TMPro.FontStyles.Bold;
            speakerText.fontSize = SpeakerFontSize;
            // 그림이 있으면 옅은 회색, 없으면 한 단계 어두운 회색 - 대사와 구분되게
            // (예전엔 그림이 없을 때 금색이었다. 검정 테마에 맞춰 같은 밝기의 회색으로 바꿨다)
            speakerText.color = dialogueArt != null ? SpeakerNameColor : new Color(0.86f, 0.86f, 0.86f);
            if (dialogueArt != null)
            {
                speakerText.characterSpacing = 4f;
                CreateSpeakerAccent();
            }
            speakerText.alignment = dialogueArt != null ? TMPro.TextAlignmentOptions.BottomLeft : TMPro.TextAlignmentOptions.Left;
            speakerText.margin = Vector4.zero;
            speakerText.raycastTarget = false;

            // 이름 칸을 감싸는 상자를 못 받았으면 이름 텍스트 자체를 상자로 삼는다.
            if (speakerNameBox == null) speakerNameBox = speakerText.gameObject;
        }

        // ----- 대사 글자 -----
        // 이름 칸 아래부터 대화창 바닥까지를 전부 쓴다.
        if (sentenceText != null)
        {
            var textRect = sentenceText.GetComponent<RectTransform>();
            if (textRect != null && sentenceText.transform.parent == dialoguePanel.transform)
            {
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.pivot = new Vector2(0.5f, 0.5f);
                // 위쪽은 이름 칸만큼 비우고, 오른쪽은 "계속" 표시(▼) 자리를, 왼쪽 아래는
                // AUTO/SKIP 버튼(높이 40 + 여백) 자리를 남긴다.
                if (dialogueArt != null)
                {
                    // 흰 선 아래에서 시작해 띠 바닥 근처까지 쓴다. AUTO/SKIP은 선 위로 올라갔다.
                    textRect.offsetMin = new Vector2(DialogueContentLeft, DialogueTextBottomInset);
                    textRect.offsetMax = new Vector2(-DialogueContentRight, -DialogueTextTopInset);
                }
                else
                {
                    textRect.offsetMin = new Vector2(30f, 60f);
                    textRect.offsetMax = new Vector2(-52f, -(SpeakerBoxHeight + 10f));
                }
            }

            // 넘치면 다음 쪽으로 (창 밖으로 삐져나가지 않게 하는 핵심 설정)
            sentenceText.overflowMode = TMPro.TextOverflowModes.Page;

            sentenceText.fontSize = SentenceFontSize;
            sentenceText.alignment = TMPro.TextAlignmentOptions.TopLeft;
            sentenceText.color = dialogueArt != null ? SentenceColor : new Color(0.959f, 0.959f, 0.959f);
            sentenceText.margin = Vector4.zero;   // 여백은 위 offset으로 이미 줬다
            // 한글은 줄을 조금 띄워야 읽기 편하다. 그림 대화창은 Figma 디자인처럼 더 넉넉하게.
            sentenceText.lineSpacing = dialogueArt != null ? SentenceLineSpacing : 14f;
            sentenceText.raycastTarget = false;

            // 글자 크기를 자동으로 줄이는 기능은 꺼둔다.
            // 켜져 있으면 긴 대사일 때 글씨가 제멋대로 작아져서 줄마다 크기가 달라 보인다.
            // (길이 문제는 쪽 나누기로 해결한다)
            sentenceText.enableAutoSizing = false;
        }

        CreateContinueIndicator();
        CreateSkipButtons();
        FixFadeOverlayOrder();
    }

    // 대화창 그림을 대화창의 첫 번째 자식으로 깐다. 그림은 화면 전체 크기라서, 대화창 모서리를
    // 기준으로 "대화창 바깥으로 넓게" 늘려 화면 전체에 맞춘다 (그림 속 좌표와 대화창 여백이 같은 값).
    // 글자/버튼보다 뒤에 그려지고 클릭을 막지 않는다. 그림 파일이 없으면 아무것도 안 만든다.
    // ===== 대화창 위쪽 테두리 (픽셀 스타일) =====
    // 대화창 배경이 그림(DialogueBox.png)일 때는 흰 선이 그림 안에 그려져 있으므로
    // 아무것도 하지 않는다. 그림을 아직 못 받은 사람에게는 검은 판만 보여서 대화창과
    // 게임 화면의 경계가 없었다. 그때만 도트 한 칸 두께의 선을 깔아 준다.
    //
    // 좌우/아래는 화면 가장자리라 선을 그려도 보이지 않으므로 위쪽 한 줄만 그린다.
    private void CreateDialogueTopEdge()
    {
        if (dialogueArt != null) return;        // 그림에 이미 선이 있다
        if (dialogueTopEdge != null) return;
        if (dialoguePanel == null) return;

        var go = new GameObject("DialogueTopEdge", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(dialoguePanel.transform, false);
        go.transform.SetAsFirstSibling();       // 글자 뒤에

        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(0f, -SpeechBubble.PixelBorder);
        rt.offsetMax = Vector2.zero;

        var img = go.GetComponent<Image>();
        img.color = SpeechBubble.OutlineColor;
        img.raycastTarget = false;

        dialogueTopEdge = go;
    }

    private void CreateDialogueArt()
    {
        if (dialogueArt != null) return;

        var sprite = Resources.Load<Sprite>(DialogueArtPath);
        if (sprite == null)
        {
            Debug.LogWarning("[DialogueSystem] 대화창 그림을 찾을 수 없어 검은 판으로 그립니다: Assets/Resources/" + DialogueArtPath + ".png");
            return;
        }

        dialogueArt = new GameObject("DialogueArt", typeof(RectTransform), typeof(Image));
        dialogueArt.transform.SetParent(dialoguePanel.transform, false);
        dialogueArt.transform.SetAsFirstSibling();

        var rt = (RectTransform)dialogueArt.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(-DialogueSideMargin, -(DialogueBottomMargin + DialogueArtShift));
        rt.offsetMax = new Vector2(DialogueRightMargin, DialogueTopY);

        dialogueArtSprite = sprite;
        investigationArtSprite = Resources.Load<Sprite>(InvestigationArtPath);

        var img = dialogueArt.GetComponent<Image>();
        img.sprite = sprite;
        img.color = Color.white;
        img.raycastTarget = false;
    }

    // 조사 화면에서 대사창을 빌려 쓸 때 on=true (hasSpeaker = 이름이 있는 줄인지). 본편 대사로 돌아오면 false.
    // 조사 중에는 AUTO/SKIP을 숨기고, 이름이 없는 줄만 선 없는 그림으로 바꿔 대사 자리를 위로 올린다.
    private void SetInvestigationTextBoxStyle(bool on, bool hasSpeaker = false)
    {
        if (on != investigationBox)
        {
            investigationBox = on;
            if (autoButton != null) autoButton.gameObject.SetActive(!on);
            if (skipAlreadyReadButton != null) skipAlreadyReadButton.gameObject.SetActive(!on);
            if (skipForceButton != null) skipForceButton.gameObject.SetActive(!on);
            if (logButton != null) logButton.gameObject.SetActive(!on);
        }

        bool lineless = on && !hasSpeaker;
        if (lineless == linelessBox) return;
        linelessBox = lineless;

        if (dialogueArt == null) return;

        var sprite = lineless && investigationArtSprite != null ? investigationArtSprite : dialogueArtSprite;
        dialogueArt.GetComponent<Image>().sprite = sprite;

        // 큰 독백 화면일 때는 SetLongMonologueLayout이 글자 자리를 따로 잡으므로 건드리지 않는다.
        if (!longMonologueLayout && sentenceText != null && sentenceText.transform.parent == dialoguePanel.transform)
        {
            var textRect = sentenceText.GetComponent<RectTransform>();
            textRect.offsetMax = new Vector2(-DialogueContentRight, -(lineless ? InvestigationTextTopInset : DialogueTextTopInset));
        }
    }

    // 이름 앞의 작은 마름모 표시 (Figma DialogueBox). 이름 칸의 자식이라 이름이 숨으면 같이 숨는다.
    private void CreateSpeakerAccent()
    {
        if (speakerText == null || speakerText.transform.Find("SpeakerAccent") != null) return;

        var go = new GameObject("SpeakerAccent", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(speakerText.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(7f, 7f);
        rt.anchoredPosition = new Vector2(-SpeakerAccentGap + 7f, 15f);   // 이름 글자 세로 가운데쯤
        rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
        var img = go.GetComponent<Image>();
        img.color = DialogueAccentColor;
        img.raycastTarget = false;
    }

    // LOG 버튼: 위 화살표 키와 같은 조건(대사 진행 중, 다른 창이 없을 때)에서만 대사 기록을 연다.
    private void OpenDialogueLog()
    {
        if (QuickButtonsLocked) return;
        if (DialogueLogController.Instance == null || !CanOpenOverlay) return;
        DialogueLogController.Instance.Open();
    }

    // AUTO/SKIP 버튼 자리. 평소에는 그림의 흰 선 위 오른쪽에 글자만 놓고(그림 속 모습),
    // 긴 독백 큰 화면에서는 원래대로 왼쪽 아래에 둔다.
    private void LayoutQuickButtons(bool longMonologue)
    {
        if (!quickButtonsMadeByCode) return;

        bool onLine = dialogueArt != null && !longMonologue;
        PlaceQuickButton(autoButton, onLine, 0, 30f, 90f);
        PlaceQuickButton(skipAlreadyReadButton, onLine, 1, 130f, 90f);
        PlaceQuickButton(skipForceButton, onLine, 2, 230f, 120f);
        PlaceQuickButton(logButton, onLine, 3, 360f, 80f);
    }

    private void PlaceQuickButton(Button button, bool onLine, int order, float bottomLeftX, float width)
    {
        if (button == null) return;
        var rt = (RectTransform)button.transform;

        if (onLine)
        {
            // 오른쪽 끝부터 LOG / SKIP ALL / SKIP / AUTO 순으로 늘어놓는다 (왼쪽부터 AUTO, SKIP, SKIP ALL, LOG).
            // 그림 대화창에서는 버튼 배경 없이 작은 글자만 있으므로 폭을 글자에 맞춰 좁게 잡는다.
            float[] widths = { 62f, 56f, 92f, 48f };
            width = widths[order];
            float rightEdge = -DialogueContentRight;
            for (int i = widths.Length - 1; i > order; i--) rightEdge -= widths[i] + 16f;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(rightEdge, -(DialogueLineTop - 44f));
            rt.sizeDelta = new Vector2(width, 40f);
        }
        else
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(bottomLeftX, 12f);
            rt.sizeDelta = new Vector2(width, 40f);
        }
    }

    // ===== 페이드(암전) 연출이 UI까지 가리던 문제 =====
    // 암전용 검은 판(FadeOverlay)이 대화창이나 퀵바보다 앞에 그려져 있으면, 장면이 어두워질 때
    // 대화창과 버튼까지 같이 사라져 버린다. 암전은 "배경과 캐릭터"에만 걸려야 하므로,
    // 검은 판을 대화창 바로 뒤로 옮겨서 배경/스탠딩만 덮게 한다.
    private void FixFadeOverlayOrder()
    {
        if (fadeCanvasGroup == null) return;

        Transform overlay = fadeCanvasGroup.transform;

        // 무대(배경 + 캐릭터 스탠딩)의 맨 마지막 자식 바로 다음 자리에 놓는다.
        // 그러면 배경과 캐릭터는 덮지만, 그 뒤에 있는 대화창·퀵바·팝업은 덮지 않는다.
        var stage = StageController.Instance;
        bool sameParentAsStage = stage != null
                                 && stage.backgroundImage != null
                                 && overlay.parent == stage.backgroundImage.transform.parent;

        if (sameParentAsStage)
        {
            int stageTop = stage.GetTopStageSiblingIndex();
            if (stageTop >= 0)
            {
                overlay.SetSiblingIndex(stageTop + 1);
                return;
            }
        }

        // 무대를 못 찾으면 차선책: 대화창 바로 앞자리(= 대화창보다 뒤)에 둔다.
        if (dialoguePanel != null && overlay.parent == dialoguePanel.transform.parent)
        {
            overlay.SetSiblingIndex(dialoguePanel.transform.GetSiblingIndex());
        }
    }

    private RectTransform indicatorRect;

    // ▼ 표시를 그림 속 띠 안쪽 오른쪽 아래로 (긴 독백 큰 화면에서는 원래 자리).
    private void UpdateContinueIndicatorPosition(bool longMonologue)
    {
        if (indicatorRect == null) return;
        bool inBand = dialogueArt != null && !longMonologue;
        indicatorRect.anchoredPosition = inBand
            ? new Vector2(-(DialogueContentRight + 4f), 44f)
            : new Vector2(-18f, 12f);
    }

    // 대사가 더 남아 있음을 알려주는 ▼ 표시를 대화창 오른쪽 아래에 만든다.
    private void CreateContinueIndicator()
    {
        if (dialoguePanel == null || continueIndicator != null) return;

        var go = new GameObject("ContinueIndicator", typeof(RectTransform));
        go.transform.SetParent(dialoguePanel.transform, false);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-18f, 12f);
        rt.sizeDelta = new Vector2(30f, 30f);
        indicatorRect = rt;
        UpdateContinueIndicatorPosition(false);

        continueIndicator = go.AddComponent<TextMeshProUGUI>();
        continueIndicator.text = "▼";
        continueIndicator.fontSize = 22;
        continueIndicator.alignment = TMPro.TextAlignmentOptions.Center;
        continueIndicator.color = dialogueArt != null ? DialogueAccentColor : new Color(0.86f, 0.86f, 0.86f, 0.9f);
        continueIndicator.raycastTarget = false;
        continueIndicator.gameObject.SetActive(false);

        // ===== ▼만 대화창 투명도에서 빼낸다 =====
        // ▼는 대화창 안에 들어 있어서, 대화창을 투명하게 만들면(RefreshDialogueVisibility)
        // 같이 사라진다. 그런데 화자도 대사도 없는 "그림만 보여주는 줄"에서는 대화창은 감추고
        // ▼만은 남겨야 한다 - 그러지 않으면 화면에 아무 표시가 없어서 플레이어가 "눌러야
        // 넘어간다"는 것을 알 수 없다.
        //
        // CanvasGroup.ignoreParentGroups가 정확히 이 용도다. 켜 두면 부모(대화창)의 투명도를
        // 무시하고 이 아래 글자만 따로 조절된다. 실제 값은 Update_ContinueIndicator가 매 프레임
        // 정한다 (↓키로 숨겼거나 자료 뷰어가 가린 동안에는 ▼도 같이 숨어야 하므로).
        indicatorGroup = go.AddComponent<CanvasGroup>();
        indicatorGroup.ignoreParentGroups = true;
        indicatorGroup.blocksRaycasts = false;
        indicatorGroup.interactable = false;
    }

    // 대화창 왼쪽 아래에 AUTO/SKIP 버튼 3개를 만든다. ContinueIndicator(▼)와 마찬가지로
    // 씬 파일을 직접 건드리지 않고 코드로 만든다 - 팀원끼리 씬 충돌을 피하기 위해서다.
    // 인스펙터에서 이미 autoButton 등을 직접 연결해뒀다면(팀원이 직접 예쁘게 디자인한 버튼을
    // 쓰고 싶을 때) 그 값을 그대로 쓰고 여기서 새로 만들지 않는다.
    private void CreateSkipButtons()
    {
        if (dialoguePanel == null) return;

        // 예전에는 Unity 기본 버튼 배경(UI/Skin/UISprite.psd)을 불러왔지만, Unity 6에서는 그 내장
        // 리소스를 찾지 못해 게임을 시작할 때마다 콘솔에 에러가 찍혔다. 대화창 그림이 있으면 버튼은
        // 배경 없이 글자만 보이므로(SetButtonActiveVisual) 배경 그림 없이 단색 사각형으로 만든다.
        Sprite buttonSprite = null;

        bool created = autoButton == null && skipAlreadyReadButton == null && skipForceButton == null;
        if (autoButton == null) autoButton = CreateQuickActionButton("AutoButton", "AUTO", buttonSprite, 30f, 90f);
        if (skipAlreadyReadButton == null) skipAlreadyReadButton = CreateQuickActionButton("SkipAlreadyReadButton", "SKIP", buttonSprite, 130f, 90f);
        if (skipForceButton == null) skipForceButton = CreateQuickActionButton("SkipForceButton", "SKIP ALL", buttonSprite, 230f, 120f);

        autoButton.onClick.AddListener(ToggleAuto);
        skipAlreadyReadButton.onClick.AddListener(ToggleSkipAlreadyRead);
        skipForceButton.onClick.AddListener(ToggleSkipForce);

        // LOG(대사 기록) 버튼 - 위 화살표 키와 같은 일을 한다 (DialogueLogController 참고).
        // 인스펙터에서 버튼을 직접 연결해 쓰는 경우에는 배치를 모르므로 만들지 않는다.
        if (created && logButton == null)
        {
            logButton = CreateQuickActionButton("LogButton", "LOG", buttonSprite, 360f, 80f);
            logButton.onClick.AddListener(OpenDialogueLog);
        }

        quickButtonsMadeByCode = created;

        // 그림 대화창: 버튼 배경 없이 작고 자간 넓은 영문 글자만 (Figma DialogueBox Controls)
        if (created && dialogueArt != null)
        {
            foreach (var b in new[] { autoButton, skipAlreadyReadButton, skipForceButton, logButton })
            {
                var t = b != null ? b.GetComponentInChildren<TMP_Text>() : null;
                if (t == null) continue;
                t.fontSize = 15;
                t.characterSpacing = 15f;
            }
            SetButtonActiveVisual(logButton, false);
        }

        LayoutQuickButtons(false);
        UpdateAutoButtonVisual();
        UpdateSkipButtonVisuals();
    }

    // 위 CreateSkipButtons()가 쓰는 버튼 하나 생성 도우미. 대화창 왼쪽 아래를 기준으로
    // x만큼 오른쪽에, 밑에서 12px 띄운 자리에 놓는다(ContinueIndicator의 반대편 짝).
    private Button CreateQuickActionButton(string objectName, string label, Sprite background, float x, float width)
    {
        var go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(dialoguePanel.transform, false);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0f, 0f);
        rt.anchoredPosition = new Vector2(x, 12f);
        rt.sizeDelta = new Vector2(width, 40f);

        var image = go.AddComponent<Image>();
        image.sprite = background;
        image.type = background != null ? Image.Type.Sliced : Image.Type.Simple;
        image.color = toggleInactiveColor;

        var button = go.AddComponent<Button>();
        button.targetGraphic = image;

        var labelGo = new GameObject("Label", typeof(RectTransform));
        labelGo.transform.SetParent(go.transform, false);
        var labelRect = labelGo.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        var text = labelGo.AddComponent<TextMeshProUGUI>();
        text.text = label;
        text.fontSize = 20;
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.color = new Color(0.2f, 0.2f, 0.2f);
        text.raycastTarget = false;

        return button;
    }

    // ▼ 표시를 깜빡이게 한다. 대사가 다 찍혔을 때만 보인다.
    // ▼ 표시가 지금 켜져 있는지. 매 프레임 SetActive를 부르지 않기 위해 기억해둔다.
    // (SetActive는 값이 같아도 내부적으로 계층을 훑는 비용이 있어서, 상태가 바뀔 때만 부른다)
    private bool continueIndicatorShown;

    // ▼만의 투명도를 따로 쥐는 CanvasGroup (ignoreParentGroups = true).
    // 대화창을 감춘 줄에서도 ▼만 남기기 위한 것 - CreateContinueIndicator 주석 참고.
    private CanvasGroup indicatorGroup;

    private void Update_ContinueIndicator()
    {
        if (continueIndicator == null) return;

        bool show = !isTyping && !IsBlockedByOtherUI();

        if (show != continueIndicatorShown)
        {
            continueIndicatorShown = show;
            continueIndicator.gameObject.SetActive(show);
        }

        if (!show) return;

        // ===== ▼의 투명도 =====
        // ▼는 부모(대화창)의 투명도를 무시하므로(CreateContinueIndicator의 ignoreParentGroups)
        // 여기서 직접 정해 줘야 한다.
        //   · 그림만 보여주는 줄  -> 대화창은 투명해도 ▼만 남긴다 (눌러야 넘어가는 줄이므로)
        //   · 그 밖의 경우        -> 대화창과 똑같은 투명도를 따라간다.
        //     ↓키로 숨겼거나 자료 뷰어가 가린 동안 ▼만 둥둥 떠 보이지 않고, 조사 직후
        //     대화창이 서서히 나타나는 연출(FadeInAfterInvestigation)에서도 같이 나타난다.
        if (indicatorGroup != null)
        {
            indicatorGroup.alpha =
                dialoguePictureOnly && !dialogueHidden && !dialogueCoveredByViewer
                    ? 1f
                    : (dialogueCanvasGroup != null ? dialogueCanvasGroup.alpha : 1f);
        }

        // 0.6초 주기로 부드럽게 깜빡인다.
        float a = 0.35f + 0.55f * Mathf.Abs(Mathf.Sin(Time.time * Mathf.PI / 0.6f));
        var c = continueIndicator.color;
        continueIndicator.color = new Color(c.r, c.g, c.b, a);
    }

    void Start()
    {
        // 씬이 막 뜬 직후에 들어오는 퀵버튼 클릭은 무시한다 (위 QuickButtonGraceSeconds 주석 참고).
        // StyleDialogueBox()가 버튼을 만들기 전에 먼저 정해둬야, 버튼이 생기자마자 유예가 걸린다.
        quickButtonsReadyAt = Time.unscaledTime + QuickButtonGraceSeconds;

        StyleDialogueBox();
        // 암전 판은 화면을 덮는 검은 막이지만 창이 아니다 (ModalStack 개발 중 경고에서 뺀다).
        if (fadeCanvasGroup != null)
            ModalStack.MarkNotWindow(fadeCanvasGroup.gameObject, "장면 전환 암전 판.");

        // 선택지 버튼 모양 (검정 테마) - 대본/조사/추리 선택지 모두 이 패널을 같이 쓴다 (ChoicePanelStyle.cs 참고)
        ChoicePanelStyle.Attach(choicePanel, choiceContainer, dialoguePanel);

        // 말풍선 대사 (SpeechBubble.cs) - 화면에 서 있는 인물의 대사는 그 인물 옆 말풍선으로 보여준다.
        speechBubble = SpeechBubble.Create(dialoguePanel != null ? dialoguePanel.transform : null, sentenceText, continueIndicator);
#if UNITY_EDITOR
        // 에디터 Play 중 F2: 줄마다 말풍선/대화창과 위치를 고치는 배치 모드 (BubbleLayoutTool.cs)
        if (speechBubble != null) gameObject.AddComponent<BubbleLayoutTool>().Init(this, speechBubble);
#endif

        sfxSource = GetComponent<AudioSource>();
        if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;

        bgmSource = gameObject.AddComponent<AudioSource>();
        bgmSource.playOnAwake = false;
        bgmSource.loop = true;

        // 환경설정의 효과음/배경음악 볼륨 슬라이더가 실제로 이 소리에 반영되도록 등록한다.
        // (예전에는 등록하는 곳이 없어서 슬라이더를 움직여도 아무 변화가 없었다 - AudioManager.cs 참고)
        AudioManager.RegisterSafe(sfxSource, AudioManager.Channel.Sfx);
        AudioManager.RegisterSafe(bgmSource, AudioManager.Channel.Bgm);

        // ===== 이어하기 vs 새 게임 =====
        // 세이브 슬롯을 골라 들어온 경우(SaveManager.ActiveSave가 있는 경우)에는 저장된
        // 지점부터 이어서 재생하고, 그렇지 않으면(타이틀의 "시작하기") 프롤로그부터 시작한다.
        // 예전에는 무조건 scenario_01부터 시작해서 세이브를 불러와도 처음으로 돌아가버렸다.
        var activeSave = SaveManager.Instance != null ? SaveManager.Instance.ActiveSave : null;

        if (activeSave != null && !string.IsNullOrEmpty(activeSave.scenarioCsv))
        {
            // 가방/조사기록/플레이 시간 등도 함께 되돌린다.
            if (SavePointManager.Instance != null) SavePointManager.Instance.RestoreFrom(activeSave);

            LoadDialogueFromCSV(activeSave.scenarioCsv, activeSave.lineIndex, activeSave.lineCheck);
        }
        else
        {
            // 새 게임: 이전 플레이의 흔적(가방, 조사기록, 엔딩 상태)을 깨끗이 비운다.
            if (InventoryManager.Instance != null) InventoryManager.Instance.ClearAll();
            if (SavePointManager.Instance != null) SavePointManager.Instance.ResetForNewGame();
            if (GameFlowManager.Instance != null) GameFlowManager.Instance.ResetForNewGame();

            string startCsv = "scenario_01";
#if UNITY_EDITOR
            if (!string.IsNullOrWhiteSpace(testStartScenarioCsv))
            {
                startCsv = testStartScenarioCsv.Trim();
                Debug.LogWarning($"[DialogueSystem] 테스트용 시작 대본이 '{startCsv}'로 지정되어 있습니다. " +
                                 "평소대로 처음부터 하려면 인스펙터의 testStartScenarioCsv를 비우세요.");
            }
#endif
            LoadDialogueFromCSV(startCsv);
        }

        // ===== 대본을 새로 틀 때는 AUTO를 꺼진 상태로 시작한다 =====
        // autoAdvance는 PlayerPrefs("GameSettings_v2")에 저장되는 값이라, 한 번 켜 두면
        // 게임을 껐다 켜도, 새 게임을 시작해도 계속 켜진 채로 남는다. 그래서 AUTO 버튼을
        // 잘못 누른 줄 모르고 게임을 다시 켜면 "시작하자마자 장면들이 혼자 지나간다".
        // 프롤로그(scenario_01)에는 글자가 없는 줄(그림만 보여주는 줄)이 L7·L8·L9로 연달아
        // 셋이고 각각 장면이 달라서, 그 구간은 읽기 시간(글자수/12)이 0초가 되어 대기시간만으로
        // 넘어간다 - 슬라이더 최소값(0.2초)이면 장면 셋이 0.6초에 지나간다.
        //
        // AUTO는 "지금 이 플레이에서 편하게 보고 싶다"는 뜻의 재생 모드라, 다음 플레이까지
        // 들고 갈 설정은 아니라고 보고 여기서 끈다. 저장까지 해서 설정창 토글과 실제 동작이
        // 어긋나지 않게 한다(끄는 김에 SetAutoAdvance가 버튼 색까지 맞춰 준다).
        if (SettingsManager.Instance != null && SettingsManager.Instance.Current.autoAdvance)
            SettingsManager.Instance.SetAutoAdvance(false);

        // 씬이 새로 시작될 때마다 AUTO 버튼 색을 지금 설정값에 맞춰둔다.
        UpdateAutoButtonVisual();
    }

    //void Start()
    //{
    //    if (currentDialogue != null)
    //    {
    //        StartDialogue(currentDialogue);
    //    }
    //}

    public void StartDialogue(DialogueData data)
    {
        StartDialogue(data, 0);
    }

    // startLineIndex부터 대사를 재생한다. 세이브를 불러올 때 저장된 줄부터 이어가기 위해 쓴다.
    public void StartDialogue(DialogueData data, int startLineIndex)
    {
        // BGM 재생/정지는 줄 단위로 ShowNextSentence()에서 처리한다 (필드 선언부의
        // "CSV의 BGM 칸 사용법" 주석 참고). 여기서 따로 끊지 않아도 새 CSV의 첫 줄이
        // 비어있으면 알아서 끊기고, 같은 곡 이름이면 알아서 이어진다.
        currentDialogue = data;

        // 저장된 줄 번호가 CSV 길이를 넘는 경우(대사를 고쳐서 줄 수가 줄어든 경우 등)에
        // 대비해 범위를 잘라준다. 안 그러면 바로 "대사 세트 종료"로 튕긴다.
        lineIndex = Mathf.Clamp(startLineIndex, 0, data.lines != null ? data.lines.Count : 0);

        // 세이브를 불러와 곧바로 "세이브포인트인 조사 줄"에서 시작하면, 저장 창이 또 뜨지 않게 한다.
        suppressSaveIndex = startLineIndex > 0 ? lineIndex : -1;

        if (choicePanel != null) choicePanel.SetActive(false);

        // ===== 세이브를 불러왔을 때 엉뚱한 대사가 잠깐 보이는 문제 =====
        // 세이브포인트는 대부분 Minigame/Investigate/Deduction 같은 "특수 줄" 바로 앞의
        // 대사 줄에서 걸린다. 그래서 이어하기로 재생을 재개하는 첫 줄이 곧바로 그런 특수
        // 줄인 경우가 흔하다(예: 이번 미니게임 2 세이브포인트도 그렇다). 그런데 특수 줄은
        // ShowNextSentence()가 DisplayLine()을 아예 부르지 않고 곧바로 미니게임/조사/추리
        // 화면으로 넘어가 버린다 - 즉 대사창(speakerText/sentenceText)을 새로 채워줄 기회가
        // 없다는 뜻이다. 그러면 씬이 막 시작된 시점에 대사창에 남아있던 값(에디터에서
        // 미리 넣어둔 안내용 placeholder 문구 등, 예: "안녕하세요!")이 그대로 화면에 남아
        // 특수 화면 뒤에 비쳐 보이는 버그가 생긴다. 그래서 대사 재생을 시작하기 전에
        // 대사창을 항상 먼저 비워둔다 - 어차피 곧바로 특수 줄로 넘어가면 아무것도 안 보일
        // 뿐이고, 일반 대사 줄로 시작하면 어차피 DisplayLine()이 바로 덮어써서 상관없다.
        SetSpeakerName("");
        if (sentenceText != null) sentenceText.text = "";

        // 세이브에서 이어하는 경우, 그 줄까지 쌓였어야 할 화면(배경/소품/인물)을 먼저 되살린다.
        if (lineIndex > 0) RestoreStageUpTo(lineIndex);

        ShowNextSentence();
    }

    // ===== 세이브를 불러왔을 때 화면(배경/소품/인물)을 되살린다 =====
    // CSV의 Background/Standing/Props 칸은 "비어 있으면 이전 줄 그대로 유지"라서, 어느 줄의
    // 화면은 그 앞줄들이 쌓아온 결과다. 그런데 세이브를 불러오면 저장된 줄부터 곧바로 재생을
    // 시작하므로 앞줄들이 한 번도 실행되지 않고, 화면이 비어 있거나 엉뚱한 상태로 시작했다.
    // 특히 세이브포인트 다음 줄은 대부분 조사/미니게임/선택지 줄이라 화면 칸 자체가 없어서,
    // 예를 들어 "#05 공사장"에서 불러오면 공사장이 아니라 빈 화면 위에 선택지가 떴다.
    // 이런 화면은 배치 도구 목록에 없는 장면이 된다.
    //
    // 그래서 처음부터 그 줄 직전까지 화면 칸만 훑어 "최종 상태"를 계산한 뒤 한 번에 적용한다.
    // (한 줄씩 전부 실행하면 지나간 배경 그림을 전부 불러오게 되어 낭비라서 결과만 적용한다)
    // 규칙은 실제 재생과 똑같다:
    //   - 배경이 다른 그림(또는 none)으로 바뀌면 소품은 치워진다 (StageController.ApplyBackground)
    //   - 조사 줄은 배경을 그 조사 화면으로 바꾸고 소품을 치운다 (InvestigationController.Enter)
    //     조사 화면 이름은 배경 파일 이름과 1:1로 같다 (InvestigationData.csv의 규칙)
    //   - 미니게임/추리 줄은 화면을 바꾸지 않는다
    // 시나리오 CSV마다 첫 줄에서 배경을 정해두므로, 그 CSV 안만 훑어도 결과가 정확히 맞는다.
    private void RestoreStageUpTo(int endExclusive)
    {
        if (StageController.Instance == null || currentDialogue == null || currentDialogue.lines == null) return;

        string background = null;   // null = 아직 한 번도 정해지지 않음
        string props = null;
        string standing = null;

        int end = Mathf.Min(endExclusive, currentDialogue.lines.Count);
        for (int i = 0; i < end; i++)
        {
            var line = currentDialogue.lines[i];
            if (line.isMinigame || line.isDeduction) continue;

            if (line.isInvestigation)
            {
                if (!string.IsNullOrWhiteSpace(line.investigationId)) background = line.investigationId.Trim();
                props = "none";
                continue;
            }

            if (!string.IsNullOrWhiteSpace(line.backgroundName))
            {
                string name = line.backgroundName.Trim();
                if (name != background) props = "none";   // 배경이 바뀌면 소품은 치워진다
                background = name;
            }
            if (!string.IsNullOrWhiteSpace(line.propNames)) props = line.propNames;
            if (!string.IsNullOrWhiteSpace(line.standingNames))
            {
                standing = line.standingNames;
            }
        }

        var stage = StageController.Instance;
        if (background != null) stage.ApplyBackground(background);
        if (props != null) stage.ApplyProps(props);
        if (standing != null) stage.ApplyStandings(standing);
    }

    public void ShowNextSentence()
    {
        // ===== 조사가 진행 중이면 본편 대사를 한 줄도 넘기지 않는다 (마지막 방어선) =====
        // 조사 화면이 떠 있는 동안 여기가 불리면, 조사 오브젝트와 "조사 그만하기" 버튼은
        // 그대로 남아 있는데 대화창만 저 혼자 앞으로 나가버린다. 조사가 정상적으로 끝날 때는
        // Exit()이 inSession을 먼저 끄고 콜백을 부르므로 이 검사에 걸리지 않는다.
        // (AUTO 자동 진행이 이 구멍으로 새던 것을 막았지만, 다른 경로가 또 생겨도 여기서 걸린다)
        if (IsInvestigationActive())
        {
            Debug.LogWarning("[DialogueSystem] 조사가 진행 중이라 다음 대사로 넘어가지 않습니다. " +
                             "조사를 끝내는 쪽(InvestigationController.Exit)에서만 대사가 이어져야 합니다.");
            return;
        }

        // 본편 대사로 돌아왔으니 조사용 대사창 모양(선 없는 그림, AUTO/SKIP 숨김)을 풀어준다.
        SetInvestigationTextBoxStyle(false);

        // 대사가 끝났을 때
        if (lineIndex >= currentDialogue.lines.Count)
        {
            // 조사가 막 끝난 직후 이 대본에 남은 줄이 없어 곧장 ShowChoices()로 빠지는
            // 경우에도 플래그를 꺼야 한다. 여기서 안 끄면 켜진 채로 다음 대본까지 남아서,
            // 그 대본 첫 줄이 CSV의 IsFadeOut 설정과 무관하게 조사 직후 암전(4초)으로
            // 잘못 뜬다.
            nextLineFollowsInvestigation = false;
            SetLongMonologueLayout(false);   // 큰 독백 화면이 선택지 뒤에 남지 않게
            ShowDialoguePanel();             // 조사 직후라 꺼져 있을 수 있다 (InvestigationController.Exit 참고)
            InvestigationController.Instance?.ClearLeftoverHotspots();   // 암전 없이 넘어가므로 남은 오브젝트도 바로 치운다
            ShowChoices();
            return;
        }

        bool followsInvestigation = nextLineFollowsInvestigation;
        nextLineFollowsInvestigation = false;

        var line = currentDialogue.lines[lineIndex];
        int shownIndex = lineIndex; // 증가 전 값 = 지금 보여줄 줄의 인덱스 (ReadProgressManager 키로 씀)
        currentShownIndex = shownIndex; // 말풍선 배치표(BubbleLayout)도 같은 번호를 쓴다
        lineIndex++;

        // 미니게임/조사/추리로 빠지는 줄도 "플레이어가 여기까지 도달했다"는 사실은 같으므로,
        // 분기하기 전에 먼저 읽음 처리한다 (스킵(already)이 참고하는 기록).
        ReadProgressManager.Instance?.MarkRead(currentScenarioCsv, LineCheckAt(shownIndex));

        // ===== 세이브 불러오기 시 BGM이 안 나오던 버그 수정 =====
        // 미니게임/조사/추리 줄은 DisplayLine()을 거치지 않고 곧장 다른 화면으로 넘어가버려서,
        // 그 줄에 적힌 SFX/BGM 칸이 원래는 한 번도 적용되지 않았다. 평소 플레이 중에는 문제가
        // 안 보였는데(이미 이전 줄에서 같은 BGM이 재생 중이었으므로), 세이브포인트는 대부분
        // 이런 특수 줄 바로 앞에 찍혀 있어서 "이어하기"로 들어오면 재생 재개 첫 줄이 곧바로
        // 특수 줄인 경우가 흔했다. 그 경우 bgmSource가 씬 시작 직후라 비어있는 채로 아무 소리도
        // 나지 않았다. 그래서 특수 줄로 분기하기 직전에 이 줄의 SFX/BGM을 먼저 적용해준다.
        if (line.isMinigame || line.isInvestigation || line.isDeduction)
        {
            SetLongMonologueLayout(false);   // 큰 독백 화면이 다른 화면 위에 남지 않게
            ShowDialoguePanel();             // 예전처럼 켜 둔다 (조사 줄이면 Enter()가 곧바로 다시 끈다)
            InvestigationController.Instance?.ClearLeftoverHotspots();   // 다른 화면으로 넘어가므로 남은 오브젝트도 치운다
            ApplyLineAudio(sfxSource, line.sfxToPlay);
            ApplyLineAudio(bgmSource, line.bgmToPlay);
        }

        // LineType이 "Minigame"인 줄은 대사 대신 미니게임 패널을 띄운다 (MinigameController.cs
        // 상단 주석 참고). 성공하면 다음 줄로 계속 진행하고, 실패하면 바로 엔딩으로 분기한다.
        // 지금은 MinigameController가 "버튼 하나 누르면 무조건 성공"하는 스텁이라 onFailCallback이
        // 실제로 호출되진 않지만, 나중에 진짜 실패 조건이 생겨도 이 호출부는 그대로 두면 된다.
        if (line.isMinigame)
        {
            // ===== 미니게임 2: 진행형 타임어택 시작 =====
            // 이 행에 MinigameTimeLimit(초)이 적혀 있으면, 실제 미니게임 패널을 띄우기 전에
            // 배경 타이머부터 켠다. 이 타이머는 지금 이 미니게임 하나의 성공/실패와는 무관하게
            // "MinigameTimerStop이 TRUE인 행에 도달할 때까지" 대사/조사/다른 미니게임을
            // 넘나들며 계속 흐른다 (TimeAttackController.cs 참고). 0(또는 빈 칸)이면 그냥
            // 넘어간다 - 아래의 일반 미니게임 스텁 흐름만 그대로 탄다.
            if (line.minigameTimeLimitSeconds > 0f)
            {
                if (TimeAttackController.Instance == null)
                {
                    Debug.LogWarning("[DialogueSystem] TimeAttackController가 없어 타임어택 제한시간을 걸지 못했습니다.");
                }
                else
                {
                    TimeAttackController.Instance.StartTimer(line.minigameTimeLimitSeconds, line.minigameFailEnding);
                }
            }

            // ===== 미니게임 3: 번호 입력(금고 키패드) =====
            // 이 행에 MinigameAnswer가 적혀 있으면 스텁 대신 키패드를 띄운다
            // (KeypadMinigameController.cs 참고). 틀려도 계속 다시 칠 수 있는 구조라
            // 실패 콜백이 없고, 맞히면 다음 줄로 이어진다.
            if (!string.IsNullOrWhiteSpace(line.minigameAnswer))
            {
                if (KeypadMinigameController.Instance == null)
                {
                    Debug.LogWarning("[DialogueSystem] KeypadMinigameController가 없어 번호 입력 미니게임을 건너뜁니다.");
                    ShowNextSentence();
                    return;
                }

                KeypadMinigameController.Instance.StartGame(
                    line.minigameLabel,
                    line.minigameAnswer,
                    line.minigameHint,
                    onSuccessCallback: () => ShowNextSentence()
                );

                // 위에서 대화창을 켜 뒀으므로, 키패드가 실제로 떠 있으면 다시 끈다.
                // (안 끄면 직전 대사가 키패드 뒤에 그대로 남는다. 스킵으로 들어올 때 특히 눈에 띈다.)
                // 다음 일반 대사의 ShowDialoguePanel()이 다시 켜 준다.
                if (KeypadMinigameController.Instance.IsActive && dialoguePanel != null)
                    dialoguePanel.SetActive(false);
                return;
            }

            // ===== 미니게임 4: 화살표 순서 입력 =====
            // 이 행에 MinigameNotes(한 줄에 띄울 화살표 개수)가 적혀 있으면 스텁 대신 이
            // 미니게임을 띄운다 (RhythmMinigameController.cs 참고). #04에서 아이가 숨어
            // 있는 이불장을 여는 장면에서 쓴다. 한 줄씩 세 번을 제한 시간 안에 통과해야
            // 하고, 순서를 틀리거나 시간이 다 되면 이 행의 TargetEnding으로 바로 갈라진다.
            if (line.minigameNoteCount > 0)
            {
                if (RhythmMinigameController.Instance == null)
                {
                    Debug.LogWarning("[DialogueSystem] RhythmMinigameController가 없어 리듬 미니게임을 건너뜁니다.");
                    ShowNextSentence();
                    return;
                }

                RhythmMinigameController.Instance.StartGame(
                    line.minigameNoteCount,
                    onSuccessCallback: () => ShowNextSentence(),
                    onFailCallback: () => GameFlowManager.Instance.TriggerEnding(line.minigameFailEnding)
                );

                // 위에서 대화창을 켜 뒀으므로, 미니게임이 실제로 떠 있으면 다시 끈다
                // (안 끄면 직전 대사가 미니게임 뒤에 그대로 남는다 - 키패드와 같은 이유).
                if (RhythmMinigameController.Instance.IsActive && dialoguePanel != null)
                    dialoguePanel.SetActive(false);
                return;
            }

            // 미니게임 담당이 씬에 없으면(팀원이 아직 만들지 않은 구간 등) 게임이 멈추는
            // 대신 그냥 다음 대사로 넘어간다. 조사/추리 쪽과 같은 방침이다.
            if (MinigameController.Instance == null)
            {
                Debug.LogWarning("[DialogueSystem] MinigameController가 없어 미니게임을 건너뜁니다.");
                ShowNextSentence();
                return;
            }

            MinigameController.Instance.StartMinigame(
                line.minigameLabel,
                onSuccessCallback: () => ShowNextSentence(),
                onFailCallback: () => GameFlowManager.Instance.TriggerEnding(line.minigameFailEnding)
            );

            // 위에서 대화창을 켜 뒀으므로, 미션 카드가 실제로 떠 있으면 다시 끈다 (키패드와 같은 이유).
            // 다음 일반 대사의 ShowDialoguePanel()이 다시 켜 준다.
            if (MinigameController.Instance.IsActive && dialoguePanel != null)
                dialoguePanel.SetActive(false);
            return;
        }

        // LineType이 "Investigate"인 줄은 대사 대신 조사 화면을 띄운다 (InvestigationController.cs
        // 상단 주석 참고). 조사를 마치고 "조사 그만하기"를 누르면 onExit 콜백으로 넘겨준
        // ShowNextSentence()가 다시 호출되어 CSV의 다음 줄부터 이어간다.
        if (line.isInvestigation)
        {
            if (InvestigationController.Instance == null)
            {
                Debug.LogWarning("[DialogueSystem] InvestigationController가 없어 조사를 건너뜁니다.");
                ShowNextSentence();
                return;
            }

            // 조사 줄에 IsSavePoint=TRUE가 적혀 있으면 조사 화면을 열기 전에 저장 창을 띄운다
            // (이 분기는 DisplayLine()을 거치지 않아서 여기서 따로 처리해야 한다. 예: #02 해안도로).
            // lineIndex는 이미 1 늘어난 값이라, 불러왔을 때 이 조사 화면이 다시 열리도록 1을 뺀다.
            // 저장 창이 닫히면 ShowNextSentence()가 불리므로, lineIndex를 이 조사 줄로 되돌려 두면
            // 창을 닫은 뒤 같은 줄이 다시 와서 조사 화면이 열린다 (이번에는 suppressSaveIndex로 저장 창을 건너뜀).
            if (line.isSavePoint && SavePointManager.Instance != null &&
                SaveSlotDialog.Instance != null && suppressSaveIndex != shownIndex)
            {
                suppressSaveIndex = shownIndex;
                lineIndex = shownIndex;
                // 저장 창 뒤로 직전 대사창이 비쳐 보이지 않게 끈다 (조사 화면은 대화창 없이 열린다).
                if (dialoguePanel != null) dialoguePanel.SetActive(false);
                SavePointManager.Instance.ReachSavePoint(line.savePointId, currentScenarioCsv, shownIndex);
                return;
            }

            InvestigationController.Instance.Enter(
                line.investigationId,
                onExit: () =>
                {
                    nextLineFollowsInvestigation = true;
                    ShowNextSentence();
                }
            );
            return;
        }

        // LineType이 "Deduction"인 줄은 대사 대신 추리 문제를 띄운다 (DeductionController.cs
        // 상단 주석 참고). 미니게임/조사와 완전히 같은 콜백 구조이고, 문제를 전부 맞히면
        // ShowNextSentence()로 이어진다. 틀리면 DeductionController가 직접 엔딩으로 넘긴다.
        if (line.isDeduction)
        {
            if (DeductionController.Instance == null)
            {
                Debug.LogWarning("[DialogueSystem] DeductionController가 없어 추리를 건너뜁니다.");
                ShowNextSentence();
                return;
            }

            DeductionController.Instance.Enter(
                line.deductionId,
                onSuccess: () => ShowNextSentence()
            );
            return;
        }

        // 대본 중간에 끼어 있는 Choice 묶음은 대사 대신 선택지 패널을 띄운다
        // (DialogueLine.isChoice 주석 참고). 미니게임/조사/추리와 완전히 같은 배관이고,
        // "진행" 보기를 고르면 ShowNextSentence()로 다음 줄부터 이어간다.
        //
        // 직전 대사는 그대로 둔다 - 선택지 뒤의 어두운 막은 대화창 뒤에 깔리므로(ChoicePanelStyle
        // 참고), 플레이어는 "무엇을 묻고 있는지"를 읽으면서 보기를 고를 수 있다.
        if (line.isChoice)
        {
            SetLongMonologueLayout(false);   // 큰 독백 화면이 선택지 뒤에 남지 않게
            InvestigationController.Instance?.ClearLeftoverHotspots();

            if (line.isFadeOut || followsInvestigation)
            {
                StartCoroutine(ShowInlineChoicesWithFade(line, followsInvestigation));
            }
            else
            {
                ApplyLineStage(line, instant: false);
                ShowInlineChoices(line);
            }
            return;
        }

        // isFadeOut 줄은 화면을 암전시킨 뒤에 대사/사운드를 바꾸고 다시 밝게 복귀한다.
        // 조사가 막 끝난 뒤의 첫 줄은 CSV의 IsFadeOut 칸과 상관없이 항상 암전으로 넘어간다
        // (모든 조사 화면이 같은 방식으로 끝나도록 - 유지 시간은 ShowLineWithFade 참고).
        if (line.isFadeOut || followsInvestigation)
        {
            StartCoroutine(ShowLineWithFade(line, followsInvestigation));
        }
        else
        {
            ShowDialoguePanel();
            DisplayLine(line);
        }
    }

    // 화면을 검게 암전(alpha 0->1) -> 그 상태에서 대사/사운드 교체 -> blackHoldDuration만큼 검은
    // 화면 유지 -> 다시 밝게 복귀(alpha 1->0). 시간 경과/장소 전환처럼 급격한 전환을 부드럽게
    // 가리는 용도 (DialogueLine.isFadeOut 참고).
    private IEnumerator ShowLineWithFade(DialogueLine line, bool followsInvestigation)
    {
        isFading = true;
        if (fadeCanvasGroup != null) fadeCanvasGroup.blocksRaycasts = true;

        // ===== 조사 직후: 대화창 없이 암전 -> 밝아진 다음에 대화창과 대사를 띄운다 =====
        // 조사가 끝날 때 대화창이 나오지 않게 해달라는 요청. InvestigationController.Exit()가
        // 대화창을 꺼둔 채로 넘겨주므로, 어두워졌다 밝아지는 동안은 아무 글자도 보이지 않는다.
        // 퀵바도 암전 동안은 숨긴다 (검은 화면 위에 퀵바만 떠 있으면 어색하다).
        //
        // ===== 다음 장면과 매끄럽게 이어지도록 =====
        // 배경/소품/인물/소리는 화면이 완전히 검은 동안 미리 바꿔 둔다. 그래야 밝아지는 순간
        // 이미 다음 장면이 보인다 (밝아진 뒤에 바꾸면 조사 화면이 잠깐 보였다가 툭 바뀐다).
        // 대화창과 퀵바는 밝아진 뒤에 짧게 서서히 나타나게 해서 갑자기 튀어나오지 않게 한다.
        if (followsInvestigation)
        {
            SetQuickBarHidden(true);
            yield return StartCoroutine(Fade(1f));
            // 조사 오브젝트 그림은 암전이 다 될 때까지 남겨 두었다가 여기서 지운다 (InvestigationController.Exit 참고).
            InvestigationController.Instance?.ClearLeftoverHotspots();
            ApplyLineStage(line, instant: true);
            yield return StartCoroutine(HoldBlack(postInvestigationBlackHoldDuration));
            yield return StartCoroutine(Fade(0f));

            if (fadeCanvasGroup != null) fadeCanvasGroup.blocksRaycasts = false;
            ShowDialoguePanel();
            DisplayLine(line);   // 무대는 이미 바뀌어 있어 다시 손대지 않는다. 세이브포인트 줄이면 여기서 세이브 창이 뜬다.
            isFading = false;
            yield return StartCoroutine(FadeInAfterInvestigation());
            yield break;
        }

        ShowDialoguePanel();
        yield return StartCoroutine(Fade(1f));
        DisplayLine(line);
        yield return StartCoroutine(HoldBlack(blackHoldDuration));

        // ===== 세이브 창이 열려 있으면 닫힐 때까지 암전을 유지한다 =====
        // 이 줄이 세이브포인트(IsSavePoint=TRUE)이기도 하면 DisplayLine() 안에서
        // SaveSlotDialog가 자동으로 뜬다. blackHoldDuration은 세이브 창과 무관하게 자기
        // 타이머대로 끝나버리므로, 플레이어가 세이브 창을 빠르게 닫으면 아직 isFading==true인
        // 순간에 대사를 클릭하게 되어 그 클릭이 씹히고 "화면이 멈춘 것처럼" 보였다
        // (Update()가 isFading일 때 진행 클릭을 무시하기 때문 - 아래 참고).
        // 세이브 창이 실제로 닫힐 때까지 암전 해제를 미루면 이 경합이 사라진다.
        while (SaveSlotDialog.Instance != null && SaveSlotDialog.Instance.IsOpen)
        {
            yield return null;
        }

        yield return StartCoroutine(Fade(0f));

        if (fadeCanvasGroup != null) fadeCanvasGroup.blocksRaycasts = false;
        isFading = false;
    }

    // 대화창이 꺼져 있으면 켠다. 조사가 끝날 때는 InvestigationController가 대화창을 꺼둔 채로
    // 넘겨주므로(Exit 참고), 다음 대사를 실제로 보여주는 순간에 여기서 다시 켠다.
    // 이 줄의 배경/소품/인물/소리를 적용한다.
    // 값이 비어 있는 칸은 StageController가 "이전 상태 유지"로 처리하고, 같은 값이면 다시 손대지
    // 않는다(각 Apply 함수 참고). instant면 배경 전환 효과(fade 등) 없이 바로 바꾼다 -
    // 검은 화면 뒤에서 바꿀 때 쓴다.
    private void ApplyLineStage(DialogueLine line, bool instant)
    {
        if (StageController.Instance != null)
        {
            // Transition/TransitionTime 칸이 비어 있으면 예전처럼 즉시 바뀐다(cut).
            // "fade"라고 적으면 이전 배경이 녹아 사라지며 새 배경이 드러난다.
            if (instant) StageController.Instance.ApplyBackground(line.backgroundName);
            else StageController.Instance.ApplyBackground(line.backgroundName, line.transition, line.transitionTime);

            // ===== 종이질감 연출 =====
            // 여기(배경 적용 뒤, 스탠딩 적용 전)에서 부르는 데에는 이유가 둘 있다:
            //   1) 배경 선화는 "지금 배경 이름"을 보고 고르므로 ApplyBackground 뒤여야 한다.
            //   2) 어느 선화 벌에서 그림을 찾을지를 먼저 정해 놔야, 바로 아래 ApplyStandings가
            //      처음부터 올바른 폴더에서 그림을 불러온다 (안 그러면 평소 그림으로 한 번
            //      떴다가 선화로 바뀌면서 깜빡인다).
            PaperEffectController.Apply(line.paperMode, line.paperBackground);

            // 소품은 스탠딩보다 먼저 올린다(배경 → 소품 → 스탠딩 순서로 겹쳐 보이게).
            StageController.Instance.ApplyProps(line.propNames);
            StageController.Instance.ApplyStandings(line.standingNames);
        }

        ApplyLineAudio(sfxSource, line.sfxToPlay);
        ApplyLineAudio(bgmSource, line.bgmToPlay);
    }

    // 조사 직후 암전이 걷힌 뒤 대화창과 퀵바를 짧게 서서히 나타나게 한다.
    // 대화창은 아래 화살표 숨기기와 같은 CanvasGroup을 쓰므로, 그 사이 플레이어가 숨기면 손대지 않는다.
    private const float UiFadeInDuration = 0.3f;

    private IEnumerator FadeInAfterInvestigation()
    {
        if (dialoguePanel == null) yield break;
        if (dialogueCanvasGroup == null)
        {
            dialogueCanvasGroup = dialoguePanel.GetComponent<CanvasGroup>();
            if (dialogueCanvasGroup == null) dialogueCanvasGroup = dialoguePanel.AddComponent<CanvasGroup>();
        }
        SetQuickBarHidden(false);   // 눌릴 수 있게 먼저 되돌리고, 투명도는 아래에서 0부터 올린다

        float t = 0f;
        while (t < UiFadeInDuration)
        {
            float a = t / UiFadeInDuration;
            // 대화창은 "보여야 하는 상태"일 때만 밝힌다. 그림만 보여주는 줄이거나(화자·대사
            // 없음) 플레이어가 ↓키로 숨겨 둔 상태면 퀵바만 나타나고 대화창은 투명하게 둔다.
            if (DialogueShouldBeVisible) dialogueCanvasGroup.alpha = a;
            if (quickBarCanvasGroup != null) quickBarCanvasGroup.alpha = a;
            t += Time.deltaTime;
            yield return null;
        }
        RefreshDialogueVisibility();
        if (quickBarCanvasGroup != null) quickBarCanvasGroup.alpha = 1f;
    }

    private void ShowDialoguePanel()
    {
        if (dialoguePanel != null && !dialoguePanel.activeSelf) dialoguePanel.SetActive(true);
    }

    // 퀵바(노트/가방/설정 등)를 잠깐 숨긴다. 끄지(SetActive) 않고 CanvasGroup으로 투명하게만
    // 만들어서, 퀵바를 켜고 끄는 다른 스크립트(UIManager/QuickBarStyler)의 상태를 건드리지 않는다.
    // 숨긴 동안은 눌리지도 않는다.
    private CanvasGroup quickBarCanvasGroup;

    private void SetQuickBarHidden(bool hidden)
    {
        if (quickBarCanvasGroup == null)
        {
            var bar = GameObject.Find("QuickBarPanel");
            if (bar == null) return;
            quickBarCanvasGroup = bar.GetComponent<CanvasGroup>();
            if (quickBarCanvasGroup == null) quickBarCanvasGroup = bar.AddComponent<CanvasGroup>();
        }
        quickBarCanvasGroup.alpha = hidden ? 0f : 1f;
        quickBarCanvasGroup.blocksRaycasts = !hidden;
        quickBarCanvasGroup.interactable = !hidden;
    }

    private IEnumerator Fade(float targetAlpha)
    {
        if (fadeCanvasGroup == null) yield break;

        float startAlpha = fadeCanvasGroup.alpha;
        float t = 0f;
        while (true)
        {
            // 걸리는 시간을 매 프레임 다시 본다. 암전 도중에 스킵을 눌러도
            // 그 순간부터 남은 구간이 짧아져서 곧바로 빨라진다.
            float dur = Mathf.Max(0.0001f, IsSkipping ? fadeSkipDuration : fadeDuration);
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / dur);
            fadeCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, p);
            if (p >= 1f) break;
            yield return null;
        }
        fadeCanvasGroup.alpha = targetAlpha;
    }

    // 검은 화면을 유지하는 대기. 스킵 중이면 기다리지 않고, 대기 도중에 스킵을
    // 누르면 그 자리에서 끊는다.
    private IEnumerator HoldBlack(float seconds)
    {
        float t = 0f;
        while (t < seconds)
        {
            if (IsSkipping) yield break;
            t += Time.deltaTime;
            yield return null;
        }
    }

    // 지문/나레이션(LineType.Narration)은 화자 이름을 숨긴다 (DialogueLine.cs의 lineType 주석 참고).
    // 다음 문장으로 넘어갈 때마다 SFX/BGM 칸을 확인한다 (규칙은 필드 선언부 주석 참고):
    // 칸이 비어있으면 끊고, 같은 클립이면 이어가고, 다른 클립이면 전환한다.
    // (SFX도 예전엔 PlayOneShot으로 쏘기만 하고 끊는 방법이 없었다 - PlayOneShot은
    // sfxSource.clip에 기록되지 않아서 Stop()으로만 멈출 수 있다. BGM과 같은 방식으로
    // 통일해서 다음 줄로 넘어가면 SFX도 확실히 끊기도록 고쳤다.)
    private void DisplayLine(DialogueLine line)
    {
        currentLine = line;

        SetSpeakerName(line.lineType == LineType.Narration ? "" : line.speaker);

        // ===== 0) 화자도 대사도 없는 줄이면 대화창을 감춘다 (그림만 보여준다) =====
        // 실제로 투명하게 만드는 것은 이 함수 끝의 RefreshDialogueVisibility다. 여기서
        // 미리 정해 두는 이유: 아래 StartTyping이 긴 독백 화면을 켜고 끄면서 어두운 판을
        // 손대는데, 그때 이미 "이 줄은 감출 줄"이라는 것을 알고 있어야 판이 깜빡이지 않는다.
        dialoguePictureOnly = IsPictureOnlyLine(line);

        // ===== 1) 배경 / 캐릭터 스탠딩 갱신 + 2) 사운드 =====
        // (조사 직후 암전에서는 ShowLineWithFade가 검은 화면 동안 미리 적용해 둔다 - 같은 값이면
        //  다시 손대지 않으므로 여기서 한 번 더 불려도 깜빡이지 않는다)
        ApplyLineStage(line, instant: false);

        // ===== 3) 아이템 획득 =====
        // CSV의 Item 칸에 아이템 id가 적혀 있으면 이 줄이 표시되는 순간 가방에 들어간다.
        // (조사 화면에서 오브젝트를 클릭해 얻는 것과 별개로, 대사 흐름 중에 자동으로
        //  얻어야 하는 아이템을 위한 통로다. 예: 이야기상 그냥 건네받는 물건)
        if (!string.IsNullOrWhiteSpace(line.acquireItemName) && InventoryManager.Instance != null)
        {
            InventoryManager.Instance.AddItem(line.acquireItemName.Trim());
        }

        // ===== 4) 세이브포인트 =====
        // 시나리오 문서의 {세이브포인트}에 해당하는 줄. 여기서만 저장이 허용된다.
        if (line.isSavePoint && SavePointManager.Instance != null)
        {
            SavePointManager.Instance.ReachSavePoint(line.savePointId, currentScenarioCsv, lineIndex);
        }

        // ===== 3-1) 진행형 타임어택 목표 지점 =====
        // 세이브포인트와 달리 "저장할까요?" 창 없이 조용히 타이머만 끈다
        // (TimeAttackController.StopIfRunning() 참고).
        if (line.minigameTimerStop)
        {
            TimeAttackController.Instance?.StopIfRunning();
        }

        // ===== 4-1) 대화 로그(위 화살표) 기록 =====
        // 실제 대사(NormalDialogue/Narration)만 남긴다. EventTrigger는 대사가 없는 연출
        // 전용 줄이라 로그에 빈 줄만 남기 때문에 제외한다 (DialogueLogController.cs 참고).
        if (DialogueLogController.Instance != null &&
            line.lineType != LineType.EventTrigger &&
            !string.IsNullOrWhiteSpace(line.sentence))
        {
            string logSpeaker = line.lineType == LineType.Narration ? "" : line.speaker;
            DialogueLogController.Instance.AddEntry(logSpeaker, line.sentence);
        }

        // ===== 5) 대사 텍스트 타이핑 시작 =====
        // 말풍선으로 보여줄 수 있는 줄이면 표시해 두고, StartTyping이 글자를 넣은 직후에 말풍선을 띄운다.
        // (StartTyping은 조사 대사에서도 불리므로, 여기서 표시하지 않은 줄은 항상 아래 대화창으로 나온다)
        bubbleLineForNextTyping = CanUseSpeechBubble(line) ? line : null;
        StartTyping(line.sentence, line.isLongMonologue, line.longMonologueNewPage);

        // ===== 6) 대화창을 보일지 말지 최종 결정 =====
        // StartTyping이 긴 독백 화면(longMonologueLayout)을 정한 뒤라야 어두운 판까지
        // 한 번에 맞출 수 있어서 맨 끝에서 부른다.
        RefreshDialogueVisibility();
    }

    // ---------------------------------------------------------------------------------
    // 텍스트 타이핑 연출
    // ---------------------------------------------------------------------------------

    // ===== 긴 대사는 여러 쪽으로 나눠 보여준다 =====
    // 대사 한 줄이 대화창보다 길면 글자가 창 밖으로 삐져나가 읽을 수 없게 된다.
    // TextMeshPro의 "Page" 넘침 모드를 쓰면 창에 들어가는 만큼만 보여주고 나머지는
    // 다음 쪽으로 넘겨준다. 플레이어가 클릭하면 다음 쪽으로 넘어가고, 마지막 쪽까지
    // 다 읽으면 그때 다음 대사 줄로 넘어간다. (미연시에서 흔히 쓰는 방식)
    private int currentPage;    // 지금 보여주는 쪽 번호 (TMP는 1부터 센다)
    private int totalPages;     // 이 대사가 총 몇 쪽인지

    // 한 줄을 화면에 찍기 시작한다.
    private void StartTyping(string sentence, bool allowLongLayout = false, bool newLongScreen = false, bool fromInvestigation = false)
    {
        // 이전 줄의 타이핑/자동진행이 남아있으면 확실히 정리한다.
        StopTypingRoutine();
        StopAutoAdvanceRoutine();

        currentFullSentence = sentence ?? "";

        // 글자를 전부 넣어두고, 창에 들어가는 만큼씩 쪽을 나눈다.
        // ===== 긴 독백이면 이전 줄 아래에 이어 붙인다 =====
        // LongMonologue가 TRUE인 줄이 연달아 오면 한 화면에 위에서 아래로 쌓아 보여준다.
        // 이미 읽은 앞줄은 그대로 두고 새 줄만 타이핑한다. 화면이 가득 차면 다음 쪽으로 넘어가
        // 다시 위에서부터 시작한다. (TRUE가 아닌 줄을 만나면 쌓인 글이 비워진다)
        // 조사 대사의 큰 화면 글 위에 본편 줄이 쌓이거나, 그 반대가 되지 않게 출처가 같을 때만 이어 쌓는다.
        bool continuingLong = longMonologueLayout && longBufferFromInvestigation == fromInvestigation;
        bool longLine = allowLongLayout && SetLongMonologueLayout(true);
        if (!longLine) SetLongMonologueLayout(false);

        // 연달아 오는 줄은 큰 화면이 이미 켜져 있어서 위 함수가 이름 칸을 다시 숨기지 않는다.
        // (DisplayLine이 줄마다 SetSpeakerName으로 이름 칸을 켜기 때문) 그래서 여기서 매번 숨긴다.
        if (longLine && speakerNameBox != null) speakerNameBox.SetActive(false);

        // newLongScreen(CSV의 LongMonologueNewPage)이면 앞에 쌓인 글을 버리고 이 줄부터 새 화면으로 시작한다.
        string previousLong = longLine && continuingLong && !newLongScreen ? longMonologueBuffer : "";
        longMonologueBuffer = longLine
            ? (previousLong.Length == 0 ? currentFullSentence : previousLong + LongLineGap + currentFullSentence)
            : "";
        longTypingStartChar = 0;
        longBufferFromInvestigation = longLine && fromInvestigation;

        sentenceText.text = longLine ? longMonologueBuffer : currentFullSentence;
        sentenceText.overflowMode = TMPro.TextOverflowModes.Page;
        sentenceText.maxVisibleCharacters = 0;

        // 쪽 수를 세려면 한 번 갱신해야 한다.
        // 게임 시작 직후 첫 줄은 StyleDialogueBox()가 대화창 크기(anchor/offset)를 바꾼
        // 바로 다음 프레임이라, 캔버스 레이아웃이 아직 반영되기 전에 ForceMeshUpdate가
        // 불려서 페이지 수가 잘못 계산되어(0쪽 등) 첫 대사가 빈칸으로 보일 수 있다.
        // 레이아웃을 먼저 강제로 완료시켜서 이 문제를 막는다.
        // (조사 대사는 조사 화면 위에 뜨므로 긴 독백 화면에서 항상 제외한다 - allowLongLayout이 false)
        Canvas.ForceUpdateCanvases();
        sentenceText.ForceMeshUpdate();
        totalPages = Mathf.Max(1, sentenceText.textInfo.pageCount);

        // 말풍선 / 아래 대화창 전환 (글자가 들어간 뒤라야 말풍선 크기를 잴 수 있다)
        ApplySpeechBubble(bubbleLineForNextTyping);
        bubbleLineForNextTyping = null;

        currentPage = 1;
        if (longLine && previousLong.Length > 0)
        {
            // 새 줄이 시작되는 글자 번호를 구하고, 그 글자가 있는 쪽부터 보여준다.
            // 앞줄(이미 읽은 글)은 처음부터 보이고, 새 줄만 그 뒤에서부터 타이핑된다.
            sentenceText.text = previousLong + LongLineGap;
            sentenceText.ForceMeshUpdate();
            longTypingStartChar = sentenceText.textInfo.characterCount;
            sentenceText.text = longMonologueBuffer;
            sentenceText.ForceMeshUpdate();

            var info = sentenceText.textInfo;
            for (int p = 0; p < info.pageCount && p < info.pageInfo.Length; p++)
            {
                currentPage = p + 1;
                if (info.pageInfo[p].lastCharacterIndex >= longTypingStartChar) break;
            }
        }

        ShowPage(currentPage);
    }

    // ===== 긴 독백: 작은 검은 대화창 대신 화면 가득 글자만 크게 =====
    // CSV의 LongMonologue 칸이 TRUE인 줄은 작은 검은 박스에서 쪽을 넘기는 대신,
    // 박스를 투명하게 하고 글자 영역을 화면 전체로 넓혀 크게 보여준다 (미연시의 긴 독백 연출).
    // 선화(흰 바탕) 위에서도 읽히도록 배경을 어둡게 깐 판(longMonologueDim)을 대화창 뒤에 둔다.
    // 화자 이름은 표시하지 않는다. AUTO/SKIP 버튼과 ▼ 표시는 대화창 안에 있어서 그대로 보인다.
    private const float LongBoxHeight = 880f;         // 큰 화면일 때 글자 영역 높이
    private const float LongSentenceFontSize = SentenceFontSize;   // 큰 화면일 때 글자 크기 (평소 대화창과 같게)
    // 쌓인 줄과 줄 사이 간격: 줄바꿈 뒤에 글자 크기 50%짜리 빈 줄 하나를 끼운다. (간격을 넓히려면 % 값을 키운다)
    private const string LongLineGap = "\n<size=50%>\n</size>";
    private const float LongDimAlpha = 0.9f;         // 배경을 어둡게 까는 정도
    private bool longMonologueLayout;                 // 지금 큰 화면 모양인지
    private GameObject longMonologueDim;              // 배경을 어둡게 하는 판 (처음 필요할 때 만든다)
    private bool longBufferFromInvestigation;         // 지금 큰 화면의 글이 조사 대사의 것인지 (본편 줄이 위에 쌓이지 않게)
    private string longMonologueBuffer = "";          // 큰 화면에 지금까지 쌓인 글 (연달아 TRUE인 줄들)
    private int longTypingStartChar;                  // 새로 타이핑할 줄이 시작되는 글자 번호 (앞줄은 이미 보임)

    // on=true면 큰 화면 모양, false면 평소 모양으로 되돌린다. 바꿀 수 없는 상황이면 false를 돌려준다.
    private bool SetLongMonologueLayout(bool on)
    {
        if (!on) longMonologueBuffer = "";
        if (on == longMonologueLayout) return on;
        if (!autoStyleDialogueBox || dialoguePanel == null || sentenceText == null)
        {
            if (on) Debug.LogWarning("[DialogueSystem] 긴 독백 화면을 쓰려면 autoStyleDialogueBox가 켜져 있고 dialoguePanel/sentenceText가 연결돼 있어야 합니다.");
            return false;
        }

        var panelRect = dialoguePanel.GetComponent<RectTransform>();
        var textRect = sentenceText.GetComponent<RectTransform>();
        var bg = dialoguePanel.GetComponent<UnityEngine.UI.Image>();
        if (panelRect == null || textRect == null || sentenceText.transform.parent != dialoguePanel.transform)
        {
            if (on) Debug.LogWarning("[DialogueSystem] sentenceText가 dialoguePanel의 직접 자식이 아니라 긴 독백 화면으로 바꿀 수 없습니다.");
            return false;
        }

        longMonologueLayout = on;
        float boxHeight = on ? LongBoxHeight : DialogueBoxHeight;
        // 큰 화면은 화면 가득 쓰고, 평소에는 그림 속 띠 자리(좌우 여백이 다르다)로 되돌린다.
        float leftMargin = on ? 60f : DialogueSideMargin;
        float rightMargin = on ? 60f : DialogueRightMargin;
        panelRect.offsetMin = new Vector2(leftMargin, DialogueBottomMargin);
        panelRect.offsetMax = new Vector2(-rightMargin, DialogueBottomMargin + boxHeight);

        // 위쪽은 이름 칸 자리(평소, 그림이 있으면 흰 선 아래) 또는 작은 여백(큰 화면)만 비운다.
        float artTopInset = linelessBox ? InvestigationTextTopInset : DialogueTextTopInset;
        float topInset = on ? 60f : (dialogueArt != null ? artTopInset : SpeakerBoxHeight + 10f);
        float insetLeft = on || dialogueArt == null ? 30f : DialogueContentLeft;
        float insetRight = on || dialogueArt == null ? 52f : DialogueContentRight;
        float insetBottom = on || dialogueArt == null ? 60f : DialogueTextBottomInset;
        textRect.offsetMin = new Vector2(insetLeft, insetBottom);
        textRect.offsetMax = new Vector2(-insetRight, -topInset);
        // 글씨 크기는 반드시 FontManager를 거쳐 바꾼다.
        // 예전에는 여기서 sentenceText.fontSize에 설계값(28)을 직접 써 넣었는데, 그러면
        // FontManager가 맞춰 둔 "도트 글꼴 16배수 맞춤"이 통째로
        // 날아갔다. 이 함수는 큰 화면으로 들어가고 나올 때만 불리기 때문에, 긴 독백이
        // 한 번 나온 뒤로는 대사 글씨 크기가 어긋난 채 계속 남아 있었다.
        FontManager.SetBaselineSize(sentenceText, on ? LongSentenceFontSize : SentenceFontSize);

        if (bg != null)
        {
            bool normalBlack = !on && dialogueArt == null;
            bg.color = normalBlack ? new Color(0f, 0f, 0f, 0.86f) : new Color(0f, 0f, 0f, 0f);
        }
        if (dialogueArt != null) dialogueArt.SetActive(!on);
        LayoutQuickButtons(on);
        UpdateContinueIndicatorPosition(on);

        if (speakerNameBox != null)
        {
            // 큰 화면에서는 이름을 숨기고, 되돌릴 때는 이름이 있는 줄만 다시 보이게 한다.
            speakerNameBox.SetActive(!on && speakerText != null && !string.IsNullOrEmpty(speakerText.text));
        }

        if (on && longMonologueDim == null) CreateLongMonologueDim();
        if (longMonologueDim != null) longMonologueDim.SetActive(on);
        return true;
    }

    private void CreateLongMonologueDim()
    {
        var parent = dialoguePanel.transform.parent;
        if (parent == null) return;

        longMonologueDim = new GameObject("LongMonologueDim", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        longMonologueDim.transform.SetParent(parent, false);

        var rect = (RectTransform)longMonologueDim.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var img = longMonologueDim.GetComponent<UnityEngine.UI.Image>();
        img.color = new Color(0f, 0f, 0f, LongDimAlpha);
        img.raycastTarget = false;

        // 대화창 바로 뒤에 둬서 배경/캐릭터는 덮고 대화창·버튼은 덮지 않게 한다.
        longMonologueDim.transform.SetSiblingIndex(dialoguePanel.transform.GetSiblingIndex());
    }

    // 지정한 쪽을 타이핑해서 보여준다.
    private void ShowPage(int page)
    {
        StopTypingRoutine();

        sentenceText.pageToDisplay = page;

        bool instant = SettingsManager.Instance != null && SettingsManager.Instance.IsInstantText;

        if (instant || string.IsNullOrEmpty(currentFullSentence))
        {
            // 즉시 표시: 이 쪽의 마지막 글자까지 한 번에 보여준다.
            sentenceText.maxVisibleCharacters = GetPageLastCharIndex(page) + 1;
            isTyping = false;
            OnPageFullyShown();
            return;
        }

        typingRoutine = StartCoroutine(TypePage(page));
    }

    // 한 쪽 분량의 글자를 하나씩 찍는 코루틴.
    //
    // ===== maxVisibleCharacters를 쓰는 이유 =====
    // sentenceText.text에 문자열을 조금씩 잘라 넣는 방식(text = s.Substring(0, i))은
    // 글자를 넣을 때마다 TextMeshPro가 줄바꿈을 다시 계산해서, 문장 끝 단어가 다음 줄로
    // 내려가는 순간 이미 찍힌 글자들이 출렁이며 움직인다. 대신 전체 문장을 한 번에 넣어두고
    // "몇 글자까지 보여줄지"(maxVisibleCharacters)만 늘리면 레이아웃이 처음부터 확정되어
    // 글자가 제자리에서 하나씩 나타난다.
    //
    // maxVisibleCharacters는 "글 전체"를 기준으로 세므로, 2쪽을 찍을 때는 1쪽의 글자 수부터
    // 이어서 세어야 한다. 그래서 이 쪽의 첫 글자 번호와 마지막 글자 번호를 구해서 쓴다.
    private IEnumerator TypePage(int page)
    {
        isTyping = true;

        // 긴 독백에서 앞줄이 이미 보이는 쪽이면, 새 줄이 시작되는 글자부터 타이핑한다.
        int firstChar = Mathf.Max(GetPageFirstCharIndex(page), longTypingStartChar);
        int lastChar = GetPageLastCharIndex(page);

        sentenceText.maxVisibleCharacters = firstChar;

        // 말하는 캐릭터의 입을 움직이기 시작한다.
        SetTalkingAnimation(true);

        float charsPerSecond = SettingsManager.Instance != null
            ? SettingsManager.Instance.TextSpeedCharsPerSecond
            : 40f;
        float secondsPerChar = 1f / Mathf.Max(1f, charsPerSecond);

        float timer = 0f;
        int visible = firstChar;

        while (visible <= lastChar)
        {
            timer += Time.deltaTime;

            // 한 프레임에 여러 글자가 찍혀야 할 만큼 빠른 설정일 수도 있으므로 while로 처리한다.
            // (예: 80자/초인데 프레임이 30fps면 한 프레임에 약 2~3글자씩 찍어야 한다.)
            while (timer >= secondsPerChar && visible <= lastChar)
            {
                timer -= secondsPerChar;
                visible++;
            }

            sentenceText.maxVisibleCharacters = visible;
            yield return null;
        }

        isTyping = false;
        typingRoutine = null;
        OnPageFullyShown();
    }

    // 이 쪽의 첫 글자가 글 전체에서 몇 번째인지.
    private int GetPageFirstCharIndex(int page)
    {
        var info = sentenceText.textInfo;
        if (info == null || info.pageInfo == null || page - 1 < 0 || page - 1 >= info.pageInfo.Length) return 0;
        return info.pageInfo[page - 1].firstCharacterIndex;
    }

    // 이 쪽의 마지막 글자가 글 전체에서 몇 번째인지.
    private int GetPageLastCharIndex(int page)
    {
        var info = sentenceText.textInfo;
        if (info == null || info.pageInfo == null || page - 1 < 0 || page - 1 >= info.pageInfo.Length)
        {
            return Mathf.Max(0, (info != null ? info.characterCount : 1) - 1);
        }
        return info.pageInfo[page - 1].lastCharacterIndex;
    }

    // 타이핑 도중 클릭/스페이스를 눌렀을 때: 다음으로 넘어가지 않고 지금 쪽을 즉시 완성한다.
    private void CompleteTypingImmediately()
    {
        StopTypingRoutine();

        sentenceText.maxVisibleCharacters = GetPageLastCharIndex(currentPage) + 1;
        isTyping = false;

        OnPageFullyShown();
    }

    // 아직 보여줄 쪽이 남아 있는지.
    private bool HasMorePages => currentPage < totalPages;

    // 다음 쪽으로 넘긴다.
    private void ShowNextPage()
    {
        currentPage++;
        ShowPage(currentPage);
    }

    // 한 쪽이 화면에 완전히 표시되었을 때 공통으로 할 일.
    private void OnPageFullyShown()
    {
        // 말이 끝났으므로 입을 다문다.
        // (여러 쪽짜리 대사는 쪽이 넘어갈 때마다 잠깐 입을 다물었다가 다시 움직인다)
        SetTalkingAnimation(false);

        // 자동 진행이 켜져 있으면 잠시 뒤 다음 쪽/다음 줄로 넘어가도록 예약한다.
        // 스킵이 도는 중에는 예약하지 않는다 - 스킵 루프도 CompleteTypingImmediately()를 거쳐
        // 이 함수를 부르므로, 여기서 막지 않으면 자동 진행 코루틴과 스킵 루프가 동시에
        // ShowNextSentence()를 부르게 된다.
        //
        // ===== 조사 중에는 예약 자체를 하지 않는다 =====
        // 조사 화면은 IsBlockedByOtherUI()에 들어있지 않다(선언부 주석 참고). 그래서 예전에는
        // AUTO를 켜둔 채 조사에 들어가면, 조사 안내문이 다 찍힐 때마다 여기서 자동 진행이
        // 예약되어 조사 화면이 떠 있는 채로 본편 대사가 혼자 계속 넘어갔다. 화면에는 조사
        // 오브젝트와 "조사 그만하기"가 그대로 남아 있는데 대화창만 저 앞으로 가버리는 상태.
        //
        // 대화창을 숨겨둔 동안(아래 화살표)도 예약하지 않는다 - 다시 보이게 할 때 예약한다.
        // 엔딩 안내 줄에서는 예약하지 않는다 - 자동 진행이 그대로 타이틀로 넘겨 버린다.
        if (skipMode == SkipMode.None && !IsInvestigationActive() && !dialogueHidden && !endingNoticeLine &&
            SettingsManager.Instance != null && SettingsManager.Instance.Current.autoAdvance)
        {
            StopAutoAdvanceRoutine();
            autoAdvanceRoutine = StartCoroutine(AutoAdvanceAfterLine());
        }
    }

    // 자동 진행: 대사를 다 읽을 만한 시간을 기다렸다가 스스로 다음 줄로 넘어간다.
    private IEnumerator AutoAdvanceAfterLine()
    {
        // 기본 대기시간 + 글자 수에 비례한 읽기 시간.
        // 짧은 대사("응!")와 긴 대사가 똑같은 시간만 머무르면 짧은 건 답답하고 긴 건 놓치게 되므로,
        // 글자 수에 비례한 시간을 더해준다. (한글 기준 초당 약 12자를 읽는다고 가정)
        float baseDelay = SettingsManager.Instance != null
            ? SettingsManager.Instance.Current.autoAdvanceDelay
            : 1.2f;
        float readingTime = currentFullSentence.Length / 12f;

        yield return new WaitForSeconds(baseDelay + readingTime);

        // ===== 암전(IsFadeOut) 연출 중에는 절대 넘기지 않는다 =====
        // Update()와 스킵 루프(SkipRoutine)는 isFading일 때 진행을 막는데 자동 진행만 이
        // 검사가 빠져 있었다. 암전은 어두워지기 + 검은 화면 유지 + 밝아지기로 몇 초가 걸리고,
        // 그 사이에 AUTO를 켜면 HandleSettingsChanged()가 그 자리에서 한 번 예약해버린다.
        // 그러면 검은 화면 뒤에서 대사가 혼자 몇 줄씩 넘어가고, 암전이 끝나는 순간
        // ShowLineWithFade/ShowInlineChoicesWithFade가 "자기가 들고 있던 줄"을 그제서야
        // 띄우기 때문에, 한참 앞 줄의 선택지가 지금 말풍선 위에 겹쳐 뜨게 된다.
        //   (실제로 scenario_02의 97~99줄 선택지가 106줄 말풍선 위에 겹쳐 떴다)
        // 여기서 끊지 않고 기다리는 이유: 끊어버리면 암전이 끝난 뒤 AUTO가 멈춘 것처럼 보인다.
        // 기다리는 동안 autoAdvanceRoutine을 비우지 않으므로, 암전 중에 새 줄이 찍히기
        // 시작하면 OnPageFullyShown()의 StopAutoAdvanceRoutine()이 이 코루틴을 대신 취소한다.
        while (isFading) yield return null;

        autoAdvanceRoutine = null;

        // 암전이 걷히면서 새 줄이 찍히기 시작했다면 넘기지 않는다 - 그 줄을 건너뛰게 된다.
        // 다 찍히면 OnPageFullyShown()이 다시 예약하므로 AUTO가 끊기지는 않는다.
        if (isTyping) yield break;

        // 기다리는 사이에 선택지가 뜨거나 팝업이 열렸을 수 있으므로 다시 확인한다.
        // 조사 화면은 IsBlockedByOtherUI()에 없으므로 따로 본다 - 기다리는 동안 조사가
        // 시작됐다면 여기서 멈춰야 한다(조사 중에 본편 대사가 혼자 넘어가는 것을 막는다).
        if (IsBlockedByOtherUI() || IsInvestigationActive()) yield break;

        // 아직 읽을 쪽이 남아 있으면 다음 쪽으로, 다 읽었으면 다음 대사 줄로.
        if (HasMorePages) ShowNextPage();
        else ShowNextSentence();
    }

    // 말하는 캐릭터의 입 뻐끔 연출을 켜고 끈다.
    // 나레이션(화자 없음)일 때는 아무도 입을 움직이지 않는다.
    private void SetTalkingAnimation(bool talking)
    {
        if (StageController.Instance == null || currentLine == null) return;

        bool isNarration = currentLine.lineType == LineType.Narration;
        string speaker = isNarration ? "" : currentLine.speaker;

        StageController.Instance.SetTalking(speaker, currentLine.talkerSlot, talking && !isNarration);
    }

    private void StopTypingRoutine()
    {
        if (typingRoutine != null)
        {
            StopCoroutine(typingRoutine);
            typingRoutine = null;
        }
        isTyping = false;
    }

    private void StopAutoAdvanceRoutine()
    {
        if (autoAdvanceRoutine != null)
        {
            StopCoroutine(autoAdvanceRoutine);
            autoAdvanceRoutine = null;
        }
    }

    // ---------------------------------------------------------------------------------
    // 스킵 (already / force)
    // ---------------------------------------------------------------------------------

    private void StopSkipRoutine()
    {
        if (skipRoutine != null)
        {
            StopCoroutine(skipRoutine);
            skipRoutine = null;
        }
    }

    // 대사창의 스킵 버튼이 부르는 진입점. 이미 켜져 있는 모드를 다시 누르면 꺼진다.
    private void SetSkipMode(SkipMode mode)
    {
        if (skipMode == mode) mode = SkipMode.None;

        StopSkipRoutine();
        skipMode = mode;

        if (skipMode != SkipMode.None)
        {
            // Auto와 스킵은 동시에 돌지 않는다 (OnPageFullyShown 주석 참고).
            StopAutoAdvanceRoutine();
            skipRoutine = StartCoroutine(SkipRoutine());
        }

        UpdateSkipButtonVisuals();
    }

    // 스킵 본체: 프레임마다 한 스텝씩 진행하다가, 막히는 UI를 만나거나(both) 처음 보는
    // 줄을 만나면(already만) 스스로 멈춘다.
    private IEnumerator SkipRoutine()
    {
        while (true)
        {
            yield return null;

            // 암전 연출 중엔 대기만 한다(해제하지 않음) - 연출이 끝나면 이어서 스킵된다.
            if (isFading) continue;

            // 선택지/설정 등 다른 패널이 열려있는지는 IsBlockedByOtherUI()가 다 봐주지만,
            // 조사 화면(InvestigationController)은 포함돼 있지 않다(Update()의 Talk 오버레이
            // 분기가 깨지지 않도록 일부러 그렇게 둔 것 - IsBlockedByOtherUI() 선언부 참고).
            // 그래서 스킵 전용으로 여기서 따로 확인한다.
            if (IsBlockedByOtherUI() || IsInvestigationActive()) break;

            if (isTyping)
            {
                CompleteTypingImmediately();
                continue;
            }

            if (HasMorePages)
            {
                ShowNextPage();
                continue;
            }

            if (skipMode == SkipMode.AlreadyRead)
            {
                int nextIndex = lineIndex; // ShowNextSentence()가 다음에 보여줄 줄의 인덱스
                bool nextExists = currentDialogue != null && nextIndex < currentDialogue.lines.Count;
                bool nextAlreadyRead = nextExists && ReadProgressManager.Instance != null &&
                    ReadProgressManager.Instance.IsRead(currentScenarioCsv, LineCheckAt(nextIndex));

                // 다음 줄이 CSV 끝(선택지로 이어짐)이면 일단 진행시킨다 - 선택지 패널이 뜨는
                // 순간은 다음 반복의 IsBlockedByOtherUI()가 잡아준다.
                if (nextExists && !nextAlreadyRead) break;
            }

            ShowNextSentence();
        }

        skipMode = SkipMode.None;
        skipRoutine = null;
        UpdateSkipButtonVisuals();
    }

    // ---------------------------------------------------------------------------------
    // 빠른 진행 버튼 (AUTO / 스킵) - OnClick()에서 직접 연결하는 진입점
    // ---------------------------------------------------------------------------------

    // 지금 퀵버튼 클릭을 무시해야 하는지. 씬이 시작되고 QuickButtonGraceSeconds가 지나지
    // 않았으면 true다 (위 QuickButtonGraceSeconds 주석 참고).
    private bool QuickButtonsLocked => Time.unscaledTime < quickButtonsReadyAt;

    // AUTO 버튼: 새 상태를 따로 안 만들고 SettingsManager의 자동 진행 값을 그대로 뒤집는다.
    // 설정창 체크박스와 항상 같은 값을 보게 되는 이유가 이것 - 둘 다 결국 이 한 메서드(그리고
    // SetAutoAdvance)를 거친다. 버튼 색 갱신과 스킵 해제는 OnSettingsChanged 이벤트를 통해
    // HandleSettingsChanged()가 알아서 처리한다.
    // AUTO에는 씬 시작 유예(QuickButtonsLocked)를 걸지 않는다 - 타이틀의 시작하기 버튼과
    // 자리가 겹치지 않아서 잘못 눌릴 일이 없다 (위 QuickButtonGraceSeconds 주석 참고).
    public void ToggleAuto()
    {
        if (SettingsManager.Instance == null) return;
        SettingsManager.Instance.SetAutoAdvance(!SettingsManager.Instance.Current.autoAdvance);
    }

    public void ToggleSkipAlreadyRead()
    {
        if (QuickButtonsLocked) return;
        SetSkipMode(skipMode == SkipMode.AlreadyRead ? SkipMode.None : SkipMode.AlreadyRead);
    }

    public void ToggleSkipForce()
    {
        if (QuickButtonsLocked) return;
        SetSkipMode(skipMode == SkipMode.Force ? SkipMode.None : SkipMode.Force);
    }

    private void SetButtonActiveVisual(Button button, bool active)
    {
        if (button == null) return;
        if (button.targetGraphic is Image image)
        {
            if (dialogueArt != null && quickButtonsMadeByCode)
            {
                // 그림 속 AUTO/SKIP은 버튼 배경 없이 글자만 있다 - 켜진 것만 밝고 굵게 표시한다.
                image.color = new Color(1f, 1f, 1f, 0f);
                var label = button.GetComponentInChildren<TMP_Text>();
                if (label != null)
                {
                    label.color = active ? ControlActiveColor : ControlIdleColor;
                    label.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
                }
            }
            else
            {
                image.color = active ? toggleActiveColor : toggleInactiveColor;
            }
        }
    }

    private void UpdateAutoButtonVisual()
    {
        SetButtonActiveVisual(autoButton, SettingsManager.Instance != null && SettingsManager.Instance.Current.autoAdvance);
    }

    private void UpdateSkipButtonVisuals()
    {
        SetButtonActiveVisual(skipAlreadyReadButton, skipMode == SkipMode.AlreadyRead);
        SetButtonActiveVisual(skipForceButton, skipMode == SkipMode.Force);
    }

    // Talk 타입 조사 오브젝트(InvestigatableObject.cs 참고, 예: 회사 동료)가
    // InvestigationController.Inspect()를 거쳐서 호출한다. 일반 ShowNextSentence()와 달리
    // lineIndex/currentDialogue를 전혀 건드리지 않고 speakerText/sentenceText만 그 자리에서
    // 바꿔 보여준다 - 즉 "지금 CSV 대사가 어디까지 진행됐는지"는 그대로 유지한 채, 대사창
    // UI만 잠깐 빌려 쓰는 것이다. 다시 조사 화면으로 돌아가는 처리는
    // InvestigationController.DismissTalkLine()이 담당하고, 그 트리거(스페이스/클릭)는
    // 아래 Update()가 IsShowingTalkLine을 보고 분기한다.
    // longMonologue가 true면 작은 검은 대화창 대신 화면 가득 큰 글자로 보여준다 (InvestigationData.csv의 LongMonologue 칸).
    // newLongScreen이 false이고 앞 줄도 큰 글자 화면이었으면 앞 줄 아래에 이어 쌓는다 (본편과 같은 규칙).
    // 오브젝트를 처음 누르는 첫 줄은 항상 true(새 화면)로 불린다.
    public void ShowInvestigationLine(string speaker, string sentence, bool longMonologue = false, bool newLongScreen = true)
    {
        // 진행 중인 타이핑/자동진행은 확실히 멈춘다. 안 그러면 조사 대사를 보여주는 도중에
        // 원래 대사의 타이핑 코루틴이 글자 수를 계속 덮어써서 글자가 뒤섞인다.
        StopTypingRoutine();
        StopAutoAdvanceRoutine();

        SetInvestigationTextBoxStyle(true, !string.IsNullOrEmpty(speaker));
        SetSpeakerName(speaker);

        // 조사 대사는 DisplayLine을 거치지 않는다. 바로 앞의 본편 줄이 "그림만 보여주는 줄"
        // 이었으면 그 표식이 그대로 남아 있어서, 조사 대사를 띄워도 대화창이 투명한 채로
        // 글자가 안 보인다. 조사 대사는 반드시 보여야 하므로 여기서 표식을 내린다.
        dialoguePictureOnly = false;
        RefreshDialogueVisibility();

        // 조사 대사도 일반 대사와 똑같이 쪽 나누기 + 타이핑을 적용한다.
        // (조사 설명은 긴 문장이 많아서 쪽 나누기가 특히 중요하다)
        StartTyping(sentence, longMonologue, newLongScreen, true);
    }

    // ===== 읽다 만 조사 대사를 버린다 =====
    // 조사 대사를 끝까지 읽지 않은 채 "조사 그만하기"로 조사를 끝냈을 때
    // InvestigationController.Exit()가 부른다. 대화창에는 그 줄이 그대로 남아 있고,
    // 여러 쪽짜리였다면 "아직 읽을 쪽이 남았다"(HasMorePages)는 상태까지 남는다. 그대로
    // 두면 조사가 끝난 뒤의 첫 클릭이 다음 대사가 아니라 그 남은 쪽을 넘기는 데 쓰여서,
    // 지난 조사의 지문이 다음 챕터 화면 위에 다시 나타난다.
    // 대화창을 켜지는 않는다 - 조사 직후에는 암전이 끝나는 순간 다음 대사가 켠다
    // (InvestigationController.Exit 주석 참고).
    public void AbandonInvestigationLine()
    {
        StopTypingRoutine();
        StopAutoAdvanceRoutine();

        currentFullSentence = "";
        currentPage = 1;
        totalPages = 1;

        if (sentenceText != null)
        {
            sentenceText.text = "";
            sentenceText.pageToDisplay = 1;
            sentenceText.maxVisibleCharacters = 0;
        }
        SetSpeakerName("");

        // 큰 글자 화면(LongMonologue)으로 보여주던 조사 대사였다면 쌓인 글도 비운다.
        // (SetLongMonologueLayout(false)가 longMonologueBuffer를 비운다)
        if (longBufferFromInvestigation) SetLongMonologueLayout(false);
    }

    // 화자 이름을 굵게 표시한다.
    // TextMeshPro의 <b> 태그를 쓰지 않고 fontStyle을 쓰는 이유: 태그를 문자열에 섞으면
    // 이름에 '<'가 들어간 경우 등에 깨질 수 있고, 나중에 이름 칸 디자인을 바꿀 때도
    // 컴포넌트 속성으로 다루는 편이 다루기 쉽다.
    private void SetSpeakerName(string speaker)
    {
        if (speakerText == null) return;

        speakerText.text = speaker ?? "";

        // 이름이 없는 지문/조사 설명일 때는 이름 칸 자체를 숨겨서 빈 자리가 남지 않게 한다.
        if (speakerText.transform.parent != null && speakerNameBox != null)
        {
            speakerNameBox.SetActive(!string.IsNullOrEmpty(speaker));
        }
    }

    private void ApplyLineAudio(AudioSource source, AudioClip desiredClip)
    {
        if (desiredClip == null)
        {
            source.Stop();
            source.clip = null;
        }
        else if (source.clip != desiredClip)
        {
            source.Stop();
            source.clip = desiredClip;
            source.Play();
        }
        // else: 같은 클립이 이미 재생 중 -> 그대로 둔다 (재시작하지 않음)
    }

    // ---------------------------------------------------------------------------------
    // 엔딩 안내 (엔딩 대본이 끝났을 때)
    // ---------------------------------------------------------------------------------
    // ===== 예전에는 어땠나 =====
    // 엔딩 대본을 다 보면 EndingCardUI가 화면 전체를 검게 덮는 전용 창을 띄우고, 그 위에
    // 엔딩 이름과 [타이틀로] 버튼을 그렸다.
    //
    // ===== 지금은 =====
    // 전용 창을 만들지 않는다. 엔딩 안내도 평소 지문과 똑같이 아래 대화창에 두 줄로 띄운다.
    //
    //      트루엔딩 : "내가 해야만 하는 일"
    //      [The End]
    //
    // 지문(Narration)으로 넣기 때문에 말풍선 조건(CanUseSpeechBubble)에 걸리지 않고 반드시
    // 대화창에 나온다. 이 줄을 한 번 더 넘기면 줄이 떨어져 ShowChoices()가 다시 불리고,
    // GameFlowManager.FinishEnding()이 그때 타이틀로 돌아간다.
    //
    // ===== 왜 "대본에 한 줄을 덧붙이는" 방식인가 =====
    // 글자를 대화창에 직접 꽂아 넣으면 타이핑·▼ 표시·쪽 넘김·대사 기록을 전부 따로 흉내
    // 내야 한다. 지금 대본(currentDialogue)은 CSV를 읽어 런타임에 만든 사본이라 마음껏
    // 고칠 수 있으므로, 마지막에 지문 한 줄을 덧붙이고 평소 흐름으로 보여준다.
    private bool endingNoticeLine;   // 지금 보이는 줄이 엔딩 안내인가 (자동 진행을 막는다)

    public bool AppendEndingNotice(string text)
    {
        if (currentDialogue == null || currentDialogue.lines == null || string.IsNullOrEmpty(text)) return false;

        // 스킵/자동 진행이 돌고 있으면 안내가 그대로 지나쳐 버린다. 여기서 끊는다.
        SetSkipMode(SkipMode.None);
        StopAutoAdvanceRoutine();

        // 엔딩 대본 끝에 [END] 선택지가 남아 있던 옛 대본이면 그 패널이 떠 있을 수 있다.
        ChoicePanelStyle.FadeOut(choicePanel);

        // 큰 독백 화면이 켜져 있었으면 되돌리고, 플레이어가 ↓로 숨겨 둔 대화창도 다시 띄운다.
        SetLongMonologueLayout(false);
        dialogueHidden = false;
        ShowDialoguePanel();
        RefreshDialogueVisibility();

        // 선택지나 "다음 대본으로"가 남아 있으면 안내 뒤에 엉뚱한 곳으로 이어진다. 비운다.
        currentDialogue.choices = null;
        currentDialogue.autoNextScenarioCsv = "";

        // ===== 화면은 엔딩 마지막 줄 그대로 둔다 =====
        // 새로 만든 줄은 배경·소품·인물·소리 칸이 전부 비어 있다. 배경/소품/인물은 빈 칸이면
        // "이전 상태 유지"라 괜찮지만, 아래 둘은 빈 칸이 "없음"으로 처리되어 화면이 변한다.
        //   - paperMode : 기본값이 Off라 종이질감 연출이 꺼진다. 그 연출을 쓰는 엔딩은
        //                 배경이 투명한 선화여서, 종이가 사라지면 그림이 통째로 안 보인다.
        //   - bgmToPlay : null이면 ApplyLineAudio가 재생 중인 BGM을 멈춘다.
        // 그래서 마지막 줄의 값을 그대로 물려받는다 (같은 값이면 다시 손대지 않는다).
        var last = currentDialogue.lines.Count > 0
            ? currentDialogue.lines[currentDialogue.lines.Count - 1]
            : null;

        var notice = new DialogueLine
        {
            lineType = LineType.Narration,
            speaker = "",
            sentence = text,
        };
        if (last != null)
        {
            notice.sceneId = last.sceneId;
            notice.backgroundName = last.backgroundName;
            notice.propNames = last.propNames;
            notice.standingNames = last.standingNames;
            notice.paperMode = last.paperMode;
            notice.paperBackground = last.paperBackground;
            notice.bgmToPlay = last.bgmToPlay;
            notice.sfxToPlay = last.sfxToPlay;
        }
        currentDialogue.lines.Add(notice);

        endingNoticeLine = true;
        lineIndex = currentDialogue.lines.Count - 1;
        ShowNextSentence();
        return true;
    }

    private void ShowChoices()
    {
        if (currentDialogue.choices == null || currentDialogue.choices.Count == 0)
        {
            // 선택지가 없는 장면: 대사 행에 NextScenario가 적혀있었다면(autoNextScenarioCsv)
            // 선택지 UI 없이 곧바로 다음 CSV로 이어간다.
            if (!string.IsNullOrEmpty(currentDialogue.autoNextScenarioCsv))
            {
                LoadDialogueFromCSV(currentDialogue.autoNextScenarioCsv);
                return;
            }

            // 엔딩 대본의 마지막 줄까지 다 봤다: 따로 [END] 선택지 없이 곧바로 엔딩 마무리로 간다.
            // (엔딩 안내 두 줄을 대화창에 띄우고, 그걸 한 번 더 넘기면 타이틀로 돌아간다)
            if (GameFlowManager.Instance != null && GameFlowManager.Instance.IsInEnding)
            {
                GameFlowManager.Instance.FinishEnding();
                return;
            }

            ApplySpeechBubble(null);
            sentenceText.text = "[대사 세트 종료]";
            return;
        }

        // 대본 끝의 선택지: 아무것도 안 적힌 보기를 고르면(예전부터) 아무 일도 일어나지 않는다.
        // 그래서 "이어서 진행" 콜백은 넘기지 않는다 - 넘기면 대본 끝에서 자기 자신을 다시 불러
        // 선택지가 무한히 다시 뜬다.
        BuildChoicePanel(currentDialogue.choices, onContinue: null);
    }

    // 대사 도중 선택지(DialogueLine.isChoice)를 띄운다. 아무것도 안 적힌 보기를 고르면
    // 다음 줄부터 그대로 이어간다("진행" 보기).
    private void ShowInlineChoices(DialogueLine line)
    {
        if (line.inlineChoices == null || line.inlineChoices.Count == 0)
        {
            Debug.LogWarning("[DialogueSystem] 선택지 줄인데 보기가 하나도 없습니다. 건너뜁니다.");
            ShowNextSentence();
            return;
        }

        ShowDialoguePanel();   // 직전 대사가 선택지 뒤에 그대로 보이도록
        BuildChoicePanel(line.inlineChoices, onContinue: () => ShowNextSentence());
    }

    // IsFadeOut이 TRUE인 선택지 묶음: 화면을 검게 덮고 무대를 바꾼 뒤 다시 밝히고 선택지를 띄운다.
    // 일반 대사 줄의 암전(ShowLineWithFade)과 같은 흐름이며, 선택지 패널은 암전이 완전히
    // 걷힌 뒤에야 켜지므로 검은 막 위에 선택지만 둥둥 떠 있는 모양이 되지 않는다.
    private IEnumerator ShowInlineChoicesWithFade(DialogueLine line, bool followsInvestigation)
    {
        isFading = true;
        if (fadeCanvasGroup != null) fadeCanvasGroup.blocksRaycasts = true;
        // 앞 선택지가 아직 떠 있다면 화면이 어두워지는 것과 같이 흐려지게 한다
        // (ChoicePanelStyle.FadeOut - 툭 꺼지지 않게).
        ChoicePanelStyle.FadeOut(choicePanel);

        yield return StartCoroutine(Fade(1f));

        // 조사 직후라면 남아 있던 조사 오브젝트 그림을 이때 지운다 (ShowLineWithFade와 같은 처리).
        if (followsInvestigation) InvestigationController.Instance?.ClearLeftoverHotspots();
        ApplyLineStage(line, instant: true);

        yield return StartCoroutine(HoldBlack(
            followsInvestigation ? postInvestigationBlackHoldDuration : blackHoldDuration));
        yield return StartCoroutine(Fade(0f));

        if (fadeCanvasGroup != null) fadeCanvasGroup.blocksRaycasts = false;
        isFading = false;

        ShowInlineChoices(line);
    }

    // 선택지 패널을 만든다. 대본 끝 선택지와 대사 도중 선택지가 같이 쓴다.
    //   onContinue : 엔딩도 다음 대본도 적히지 않은 보기("진행")를 골랐을 때 할 일.
    //                null이면 아무 일도 하지 않는다(대본 끝 선택지의 예전 동작).
    private void BuildChoicePanel(List<Choice> list, Action onContinue)
    {
        choicePanel.SetActive(true);

        // 기존 선택지 버튼 제거
        foreach (Transform child in choiceContainer) Destroy(child.gameObject);

        // 선택지 동적 생성
        foreach (var choice in list)
        {
            GameObject btn = Instantiate(choiceButtonPrefab, choiceContainer);
            btn.GetComponentInChildren<TMP_Text>().text = choice.choiceText;

            DialogueData next = choice.nextDialogue;
            string nextCsv = choice.nextScenarioCsv;
            bool isEnding = choice.isEndingChoice;
            EndingType ending = choice.targetEnding;
            string pickedText = choice.choiceText;

            btn.GetComponent<Button>().onClick.AddListener(() => {
                // 고른 순간 툭 꺼지지 않고 어두운 막과 함께 서서히 사라진다. 바로 뒤에 암전
                // (IsFadeOut)이 이어지면 그 암전과 겹쳐 보여 연출이 끊기지 않는다.
                // 흐려지는 동안에는 버튼이 눌리지 않으므로 두 번 고를 걱정은 없다.
                ChoicePanelStyle.FadeOut(choicePanel);

                // 고른 선택지도 대화 로그에 남긴다 - 안 남기면 로그만 봤을 때 대사 흐름이
                // 뚝뚝 끊겨 보인다. 화자는 항상 주인공(차재훈)이다 (선택지는 차재훈의 결정이므로).
                if (DialogueLogController.Instance != null && !string.IsNullOrWhiteSpace(pickedText))
                {
                    DialogueLogController.Instance.AddEntry("차재훈", pickedText);
                }

                if (isEnding)
                {
                    // 엔딩 분기 처리
                    if (GameFlowManager.Instance != null)
                    {
                        GameFlowManager.Instance.TriggerEnding(ending);
                    }
                    else
                    {
                        Debug.LogError("[DialogueSystem] GameFlowManager가 없어 엔딩으로 넘어갈 수 없습니다.");
                    }
                }
                else if (next != null)
                {
                    // 손으로 연결해둔 DialogueData 에셋으로 분기
                    StartDialogue(next);
                }
                else if (!string.IsNullOrEmpty(nextCsv))
                {
                    // CSV로 만든 선택지: 다음 CSV 파일을 이어서 불러온다
                    LoadDialogueFromCSV(nextCsv);
                }
                else
                {
                    // 엔딩도 다음 대본도 안 적힌 보기 = "그냥 진행".
                    // 대사 도중 선택지면 다음 줄로 이어가고, 대본 끝 선택지면(onContinue가 null)
                    // 예전처럼 아무 일도 하지 않는다.
                    onContinue?.Invoke();
                }
            });
        }

        PlaceChoicePanelClearOfBubble(list.Count);
    }

    // ===== 선택지가 말풍선을 가리지 않게 =====
    // 말풍선은 말하는 인물 옆에 뜨므로 화면 한가운데(선택지 기본 자리)와 겹칠 수 있다.
    // 겹치면 두 글자가 포개져서 질문도 보기도 못 읽는다. 말풍선 위/아래로 선택지를 비켜 놓고,
    // 말풍선이 너무 커서 비켜 놓을 자리가 없으면 말풍선을 치우고 아래 대화창으로 되돌린다
    // (대사는 아래 대화창에 그대로 있으므로 읽는 데 지장이 없다).
    private void PlaceChoicePanelClearOfBubble(int rowCount)
    {
        Rect avoid = speechBubble != null && speechBubble.IsShowing ? speechBubble.Bounds : new Rect();
        if (ChoicePanelStyle.PlaceClearOf(choicePanel, rowCount, avoid)) return;

        speechBubble.Hide();
        SetBoxVisualsHidden(false);
        ChoicePanelStyle.PlaceClearOf(choicePanel, rowCount, new Rect());
    }

    // 지금 대사 진행을 막아야 하는 UI(선택지/팝업/미니게임/자료 뷰어)가 떠 있는지 확인한다.
    // Update()와 자동 진행 코루틴이 똑같은 조건을 봐야 해서 함수로 빼두었다.
    // 조사 화면이 떠 있는가. IsBlockedByOtherUI()에 넣지 않고 따로 둔 이유는 Update()의
    // "조사 중 Talk 오버레이" 분기가 그 함수를 기준으로 짜여 있어서다(IsBlockedByOtherUI
    // 선언부와 SkipRoutine 주석 참고). 대신 스스로 대사를 넘기는 쪽(AUTO/스킵)에서는
    // 반드시 이것도 같이 확인해야 한다.
    private bool IsInvestigationActive()
    {
        return InvestigationController.Instance != null && InvestigationController.Instance.IsActive;
    }

    // 창(수첩·핸드폰·가방·환경설정·자료 뷰어·세이브 창·대사 기록·선택지...)은 ModalStack에
    // 등록되어 있어서 하나씩 적지 않는다 - 새 창도 ModalStack.Register만 하면 여기서 같이 막힌다.
    // 창이 아닌 "진행 중인 게임 단계"(미니게임/추리)만 따로 확인한다.
    private bool IsBlockedByOtherUI()
    {
        if (ModalStack.BlocksDialogue) return true;
        if (choicePanel != null && choicePanel.activeSelf) return true;   // 선택지 모양을 못 입혔을 때를 대비
        if (MinigameController.Instance != null && MinigameController.Instance.IsActive) return true;
        if (KeypadMinigameController.Instance != null && KeypadMinigameController.Instance.IsActive) return true;
        if (RhythmMinigameController.Instance != null && RhythmMinigameController.Instance.IsActive) return true;
        if (DeductionController.Instance != null && DeductionController.Instance.IsActive) return true;
        return false;
    }

    // 다른 스크립트(DialogueLogController의 위 화살표 처리 등)가 "지금 새 오버레이를 열어도
    // 안전한 상태인가"를 확인할 때 쓴다 - 암전 중이거나 이미 다른 팝업이 떠 있으면 안전하지 않다.
    public bool CanOpenOverlay => !isFading && !IsBlockedByOtherUI();

    // ===== 대화창 숨기기 (아래 화살표) =====
    // 대화창을 끄지(SetActive) 않고 CanvasGroup으로 투명하게만 만든다. 끄면 대사 진행/타이핑
    // 코루틴과 다른 스크립트(조사 대사 등)가 보는 "대화창이 켜져 있나" 상태가 바뀌어 버린다.
    private bool dialogueHidden;

    // ---------------------------------------------------------------------------------
    // 말풍선 대사 (1차) - SpeechBubble.cs
    // ---------------------------------------------------------------------------------
    // 일반 대사(나레이션 아님)는 아래 대화창 대신 말풍선으로 보여준다 - 화자가 서 있으면 그 옆, 없으면 화면 아래 가운데.
    // 단, 주인공 차재훈의 대사는 원래 대화창 그대로다 (BoxOnlySpeakers).
    // 타이핑/쪽 넘김/자동 진행/스킵/기록은 아래 대화창이 그대로 하고, 말풍선은 그 글자를 따라 그린다.
    // 그동안 아래 대화창의 그림·글자·이름 칸·▼은 투명하게 감추고 AUTO/SKIP 버튼만 남긴다.
    private SpeechBubble speechBubble;
    private DialogueLine bubbleLineForNextTyping;
    private bool boxVisualsHidden;
    private int currentShownIndex = -1;   // 지금 보이는 줄이 시나리오 CSV의 몇 번째 줄인지

    // 말풍선 배치 모드(BubbleLayoutTool)가 "지금 어느 줄인지" 알 때 쓴다.
    public DialogueLine CurrentLineForBubble => currentLine;
    public int ShownLineIndex => currentShownIndex;   // CurrentLineIndex는 "다음에 보여줄 줄" 번호라 다르다

    // 배치표를 고친 뒤 지금 줄을 다시 그린다 (말풍선 ↔ 대화창, 위치).
    public void ReapplySpeechBubble()
    {
        if (currentLine == null || longMonologueLayout) return;
        ApplySpeechBubble(CanUseSpeechBubble(currentLine) ? currentLine : null);
    }

    // 주인공(차재훈)의 대사는 말풍선 없이 원래 대화창으로 보여준다 - 플레이어 자신의 목소리라서.
    //
    // 단, 주인공의 스탠딩이 화면에 서 있는 장면은 예외다(아래 CanUseSpeechBubble).
    // 회상(Past01)처럼 한성과 재훈이 마주 앉아 있는 장면에서는 재훈도 "보이는 등장인물"이라,
    // 한쪽만 말풍선이고 한쪽은 아래 대화창이면 둘이 대화하는 느낌이 끊긴다.
    private static readonly System.Collections.Generic.HashSet<string> BoxOnlySpeakers =
        new System.Collections.Generic.HashSet<string> { "차재훈", "재훈" };

    // 1) 배치표(BubbleLayout.csv)에 이 줄을 직접 정해 둔 게 있으면 그대로 따른다.
    // 2) 없으면 자동 규칙: 화자가 있는 일반 대사이고 주인공이 아니면 말풍선.
    // 긴 독백과 조사 대사는 어느 쪽이든 대화창이다.
    private bool CanUseSpeechBubble(DialogueLine line)
    {
        if (speechBubble == null || line == null || line.isLongMonologue || IsInvestigationActive()) return false;
        if (line.lineType != LineType.NormalDialogue && line.lineType != LineType.Narration) return false;

        // 화자도 대사도 없는 줄은 그림만 보여준다. 아래 BubbleLayout 표에 Bubble로 적혀 있어도
        // 말풍선을 띄우지 않는다 - 글자 없는 빈 말풍선이 그림 위에 떠 버리기 때문이다.
        if (IsPictureOnlyLine(line)) return false;

        switch (BubbleLayout.GetMode(currentScenarioCsv, currentShownIndex, line.sentence))
        {
            case BubbleLayout.Mode.Box: return false;
            case BubbleLayout.Mode.Bubble: return true;
        }

        return line.lineType == LineType.NormalDialogue
            && !string.IsNullOrWhiteSpace(line.speaker)
            && (!BoxOnlySpeakers.Contains(line.speaker.Trim()) || SpeakerIsOnStage(line));
    }

    // 말하는 사람의 스탠딩이 지금 화면에 서 있는가. 주인공도 "보이는" 장면에서는
    // 말풍선으로 말하게 하려고 본다 (BoxOnlySpeakers 설명 참고).
    private bool SpeakerIsOnStage(DialogueLine line)
    {
        var stage = StageController.Instance;
        if (stage == null || line == null) return false;
        return !string.IsNullOrEmpty(stage.SpeakerStandingKey(line.speaker, line.talkerSlot));
    }

    // line이 null이면 아래 대화창으로 되돌린다.
    private void ApplySpeechBubble(DialogueLine line)
    {
        // ===== 말풍선 자리는 "스탠딩 한 종류당 하나" 다 =====
        // 표정·입모양을 뗀 스탠딩 열쇠(StageController.BubbleAnchorKey)로 중심점을 찾는다.
        //   - 말하는 사람이 서 있으면 그 사람의 열쇠 -> 말풍선이 그 사람 쪽에 붙는다
        //   - 서 있지 않으면(내레이션, 화면에 없는 사람) 무대 구성 열쇠
        // 어느 쪽이든 한 열쇠에 중심점은 하나뿐이라, 표정이 바뀌거나 장면이 넘어가도
        // 같은 사람의 말풍선은 늘 같은 점에 온다.
        bool useBubble = false;
        if (line != null && speechBubble != null)
        {
            string name = line.lineType == LineType.Narration ? "" : line.speaker;
            var stage = StageController.Instance;
            string anchorKey = stage != null
                ? stage.BubbleAnchorKey(name, line.talkerSlot)   // 내레이션은 name이 ""라 무대 열쇠가 된다
                : StageController.NoStandingKey;

            if (BubbleLayout.TryGetPosition(anchorKey, out Vector2 fixedPos))
            {
                speechBubble.ShowAt(name, fixedPos);   // 이 스탠딩의 자리를 F2로 직접 정해 뒀다
                useBubble = true;
            }
            else
            {
                useBubble = speechBubble.ShowAnchored(name, anchorKey);
                if (!useBubble) { speechBubble.ShowOffscreen(name); useBubble = true; }
            }
        }
        if (!useBubble && speechBubble != null) speechBubble.Hide();
        SetBoxVisualsHidden(useBubble);
    }

    // 아래 대화창의 그림·글자·이름 칸·▼만 투명하게 한다. 끄지(SetActive) 않는 이유: 이것들은
    // 다른 코드(긴 독백, 조사 대사 모양, ▼ 깜빡임)가 켜고 끄므로, 그 상태를 건드리지 않으려고.
    private void SetBoxVisualsHidden(bool hide)
    {
        if (boxVisualsHidden == hide) return;
        boxVisualsHidden = hide;

        // AUTO/SKIP/SKIP ALL/LOG는 말풍선이 떠 있는 동안 화면 오른쪽 위로 옮긴다 (아래 대화창이 비어 보이므로)
        LayoutQuickButtonsTopRight(hide);

        SetVisualAlpha(dialogueArt, hide);
        SetVisualAlpha(sentenceText != null ? sentenceText.gameObject : null, hide);
        SetVisualAlpha(speakerNameBox, hide);
        SetVisualAlpha(continueIndicator != null ? continueIndicator.gameObject : null, hide);

        // 대화창 그림이 없는 사람(드라이브 파일 없음)은 대화창 자체의 검은 바탕을 감춘다.
        if (dialogueArt == null && dialoguePanel != null)
        {
            var bg = dialoguePanel.GetComponent<UnityEngine.UI.Image>();
            if (bg != null) bg.enabled = !hide;
        }
    }

    // ===== 말풍선이 떠 있는 동안의 AUTO / SKIP / SKIP ALL / LOG =====
    // 아래 대화창 그림이 감춰지면 버튼만 흰 선화 위에 덩그러니 남아 잘 안 보인다. 그래서 화면 오른쪽 위
    // (왼쪽 위 퀵바와 마주 보는 자리)에 말풍선과 같은 반투명 판을 깔고 그 위에 늘어놓는다.
    // 말풍선이 사라지면 원래 자리(대화창 오른쪽 위 선 위)로 돌아간다.
    private RectTransform quickButtonsBack;
    private const float TopRightMargin = 20f;    // 화면 오른쪽 끝에서
    private const float TopRightTop = 26f;       // 화면 위에서 (왼쪽 위 퀵바와 높이를 맞춤)
    private const float TopRightHeight = 52f;

    private void LayoutQuickButtonsTopRight(bool on)
    {
        if (!quickButtonsMadeByCode) return;
        if (!on)
        {
            if (quickButtonsBack != null) quickButtonsBack.gameObject.SetActive(false);
            LayoutQuickButtons(longMonologueLayout);
            return;
        }

        var canvas = UILayers.RootCanvas();
        if (canvas == null) return;
        var cr = (RectTransform)canvas.transform;

        var buttons = new[] { autoButton, skipAlreadyReadButton, skipForceButton, logButton };
        float[] widths = { 62f, 56f, 92f, 48f };
        const float gap = 16f, padX = 22f;
        float total = 0f;
        for (int i = 0; i < buttons.Length; i++) if (buttons[i] != null) total += widths[i] + gap;
        total -= gap;

        float right = cr.rect.xMax - TopRightMargin;
        float top = cr.rect.yMax - TopRightTop;
        float midY = top - TopRightHeight * 0.5f;

        // 뒤에 까는 반투명 판 (말풍선과 같은 바탕 + 픽셀 외곽선)
        if (quickButtonsBack == null)
        {
            var back = new GameObject("QuickButtonsBack", typeof(RectTransform), typeof(Image));
            back.transform.SetParent(dialoguePanel.transform, false);
            if (autoButton != null) back.transform.SetSiblingIndex(autoButton.transform.GetSiblingIndex());
            var img = back.GetComponent<Image>();
            img.sprite = SpeechBubble.PixelBoxSprite(SpeechBubble.PixelCut, SpeechBubble.PixelStep);
            img.type = Image.Type.Sliced;
            img.color = SpeechBubble.OutlineColor;
            img.raycastTarget = false;
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(back.transform, false);
            var fimg = fill.GetComponent<Image>();
            fimg.sprite = SpeechBubble.PixelBoxSprite(SpeechBubble.PixelCut, SpeechBubble.PixelStep);
            fimg.type = Image.Type.Sliced;
            fimg.color = SpeechBubble.FillColor;
            fimg.raycastTarget = false;
            UIKit.Stretch((RectTransform)fill.transform, SpeechBubble.PixelBorder);
            quickButtonsBack = (RectTransform)back.transform;
        }
        quickButtonsBack.gameObject.SetActive(true);
        PlaceAtCanvas(quickButtonsBack, cr, new Vector2(right, top), new Vector2(1f, 1f), new Vector2(total + padX * 2f, TopRightHeight));

        // 오른쪽부터 LOG / SKIP ALL / SKIP / AUTO
        float x = right - padX;
        for (int i = buttons.Length - 1; i >= 0; i--)
        {
            if (buttons[i] == null) continue;
            PlaceAtCanvas((RectTransform)buttons[i].transform, cr, new Vector2(x, midY), new Vector2(1f, 0.5f), new Vector2(widths[i], 40f));
            x -= widths[i] + gap;
        }
    }

    // 대화창 안의 것을 화면(캔버스) 좌표로 놓는다. 부모(대화창)는 화면 아래 띠라서 화면 좌표로 바꿔 넣는다.
    private static void PlaceAtCanvas(RectTransform rt, RectTransform canvasRect, Vector2 canvasPos, Vector2 pivot, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.position = canvasRect.TransformPoint(new Vector3(canvasPos.x, canvasPos.y, 0f));
    }

    private static void SetVisualAlpha(GameObject go, bool hide)
    {
        if (go == null) return;
        var group = go.GetComponent<CanvasGroup>();
        if (group == null) group = go.AddComponent<CanvasGroup>();
        group.alpha = hide ? 0f : 1f;
    }
    private CanvasGroup dialogueCanvasGroup;

    // ===================================================================================
    // 대화창을 보일지 말지 - 이유가 세 가지라 한 곳에서 모아 판단한다
    // ===================================================================================
    // 대화창을 감춰야 하는 이유가 셋이고, 서로 아무 때나 겹친다:
    //   1) dialogueHidden         : 플레이어가 ↓키로 직접 숨겼다 (그림을 보려고)
    //   2) dialogueCoveredByViewer: 자료 뷰어(서류/사진)가 열려 대화창을 가린다
    //   3) dialoguePictureOnly    : 화자도 대사도 없는 줄이라 그림만 보여준다 (아래 IsPictureOnlyLine)
    //
    // 예전에는 1)과 2)가 각자 dialogueCanvasGroup.alpha에 직접 값을 써서, 겹치면 나중에
    // 쓴 쪽이 이겼다. (예: 자료 뷰어를 닫는 순간 ↓키로 숨겨 둔 상태가 풀려 대화창이 튀어나온다)
    // 그래서 상태는 아래 세 bool에만 적고, 실제 alpha는 RefreshDialogueVisibility 한 곳에서만 쓴다.
    // 새로운 "감출 이유"가 생기면 bool을 하나 더 두고 아래 식에 && 로 끼우면 된다.

    // 자료 뷰어가 가리고 있는가 (SetCoveredByViewer).
    private bool dialogueCoveredByViewer;

    // 지금 줄이 "그림만 보여주는 줄"인가 (DisplayLine에서 정한다).
    private bool dialoguePictureOnly;

    // 지금 대화창이 보여야 하는 상태인가. 투명도를 쓰는 쪽(암전 복귀 연출 등)도 이 값을 본다.
    private bool DialogueShouldBeVisible =>
        !dialogueHidden && !dialogueCoveredByViewer && !dialoguePictureOnly;

    private void RefreshDialogueVisibility()
    {
        if (dialoguePanel == null) return;
        if (dialogueCanvasGroup == null)
        {
            dialogueCanvasGroup = dialoguePanel.GetComponent<CanvasGroup>();
            if (dialogueCanvasGroup == null) dialogueCanvasGroup = dialoguePanel.AddComponent<CanvasGroup>();
        }

        bool visible = DialogueShouldBeVisible;
        dialogueCanvasGroup.alpha = visible ? 1f : 0f;
        // 감춘 동안 AUTO/SKIP 버튼이나 ▼ 자리가 눌리지 않게 한다.
        // (대사 넘기기는 Update()가 Input으로 직접 보기 때문에 이것과 무관하게 그대로 된다 -
        //  그림만 보이는 줄에서도 클릭/스페이스로 다음 줄로 넘어간다)
        dialogueCanvasGroup.blocksRaycasts = visible;

        // 긴 독백의 어두운 판도 대화창과 같이 보이고 같이 숨는다.
        if (longMonologueDim != null)
        {
            bool dim = visible && longMonologueLayout && dialoguePanel.activeInHierarchy;
            if (longMonologueDim.activeSelf != dim) longMonologueDim.SetActive(dim);
        }
    }

    // ===== 화자도 대사도 없는 줄인가 =====
    // 장면만 바꾸거나(Scene 칸), 세이브포인트 표식만 적어 둔 줄은 CSV에서 Speaker와
    // Sentence가 둘 다 비어 있다. 예전에는 그런 줄에서도 검은 대화창이 글자 없이 떠서,
    // 모처럼 바뀐 그림을 빈 상자가 가렸다. 그런 줄은 대화창을 감추고 그림만 보여준다.
    //
    // 대사는 없는데 화자만 적혀 있는 줄은 감추지 않는다 - 이름표만 띄우는 연출일 수 있고,
    // 무엇보다 플레이어가 "누가 말하려다 말았다"는 것을 봐야 할 수 있다.
    // (지문/나레이션은 어차피 이름 칸을 숨기므로 Sentence만 보면 된다)
    private static bool IsPictureOnlyLine(DialogueLine line)
    {
        if (line == null) return false;
        if (!string.IsNullOrWhiteSpace(line.sentence)) return false;
        if (line.lineType != LineType.Narration && !string.IsNullOrWhiteSpace(line.speaker)) return false;
        return true;
    }

    // true를 돌려주면 이번 프레임의 입력은 여기서 다 썼다는 뜻 (Update가 바로 끝난다).
    private bool Update_HideDialogue()
    {
        if (dialogueHidden)
        {
            // 대화창이 꺼졌거나(장면 전환/조사 대사 닫힘) 다른 창이 열리면 숨김을 풀어 둔다.
            // 그대로 두면 다음에 대화창이 켜질 때 투명한 채로 나온다.
            bool panelGone = dialoguePanel == null || !dialoguePanel.activeInHierarchy;
            if (panelGone || IsBlockedByOtherUI())
            {
                SetDialogueHidden(false);
                return false;
            }

            bool anyKey = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.Space) ||
                          Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
                          (Input.GetMouseButtonDown(0) && !IsPointerOverButton());
            if (anyKey) SetDialogueHidden(false);
            return true;   // 숨긴 동안은 대사를 넘기지 않는다
        }

        if (Input.GetKeyDown(KeyCode.DownArrow) && dialoguePanel != null &&
            dialoguePanel.activeInHierarchy && !IsBlockedByOtherUI())
        {
            SetDialogueHidden(true);
            return true;
        }
        return false;
    }

    // 자료 뷰어(서류/사진)가 열려 있는 동안 뒤의 대화창을 투명하게 가린다.
    // 뷰어 아래쪽 막이 반투명이라 조사 안내 대사가 자료 위로 비쳐 보이던 문제 때문이다.
    // 대사 진행 상태(dialogueHidden, 자동/스킵 예약)는 건드리지 않고 투명도만 바꾼다.
    // 닫을 때는 사용자가 ↓키로 숨겨 둔 상태(dialogueHidden)를 그대로 되살린다.
    public void SetCoveredByViewer(bool covered)
    {
        dialogueCoveredByViewer = covered;
        RefreshDialogueVisibility();
    }

    private void SetDialogueHidden(bool hidden)
    {
        if (dialoguePanel == null) return;

        dialogueHidden = hidden;
        RefreshDialogueVisibility();

        if (hidden)
        {
            // 숨긴 동안 대사가 넘어가지 않도록 스킵/자동 진행 예약을 멈춘다.
            if (skipMode != SkipMode.None) SetSkipMode(SkipMode.None);
            StopAutoAdvanceRoutine();
        }
        else if (currentLine != null && !isTyping && !isFading &&
                 autoAdvanceRoutine == null && !IsBlockedByOtherUI())
        {
            // 다시 보이게 했을 때 이미 다 찍힌 줄이면 자동 진행을 다시 예약한다 (AUTO가 켜져 있을 때만 실제로 예약됨).
            // 암전 중이면 예약하지 않는다 - 위 HandleSettingsChanged()와 같은 이유다.
            OnPageFullyShown();
        }
    }

    // 조사 대사("다음")를 한 칸 넘긴다. Update()의 조사 모드 처리와 같은 동작이다.
    // 오브젝트 버튼은 위 클릭 감지에서 제외되므로, 막아 둔 문을 눌렀을 때 대사만 넘기고 싶으면
    // InvestigationController가 이 함수를 부른다.
    public void AdvanceInvestigationLine()
    {
        if (InvestigationController.Instance == null || !InvestigationController.Instance.IsShowingTalkLine) return;
        if (isTyping) CompleteTypingImmediately();
        else if (HasMorePages) ShowNextPage();
        else InvestigationController.Instance.DismissTalkLine();
    }

    void Update()
    {
        // 새로 누를 때마다 "이 클릭은 대사 진행에 썼다" 표시를 지운다 (IsPointerOverButton이 다시 켠다).
        if (Input.GetMouseButtonDown(0)) SwallowObjectClick = false;

        // "계속" 표시(▼) 깜빡임은 입력과 무관하게 항상 갱신한다.
        Update_ContinueIndicator();

        // 큰 글자 화면의 어두운 판은 대화창이 숨겨지면(조사 대사를 닫았을 때, ↓키로 숨겼을 때,
        // 화자·대사가 없어 그림만 보여주는 줄일 때) 같이 숨긴다.
        if (longMonologueDim != null && dialoguePanel != null)
        {
            bool dimShouldShow = longMonologueLayout && dialoguePanel.activeInHierarchy && DialogueShouldBeVisible;
            if (longMonologueDim.activeSelf != dimShouldShow) longMonologueDim.SetActive(dimShouldShow);
        }

        // 암전 연출(ShowLineWithFade) 진행 중엔 스페이스/클릭으로 건너뛰지 못하게 막는다.
        if (isFading) return;

        // 아래 화살표: 대화창 숨기기/보이기 (일러스트를 가리지 않고 보고 싶을 때).
        // 숨긴 동안은 대사가 넘어가지 않고, 아래 화살표/스페이스/엔터/클릭 중 아무거나 누르면 다시 보인다.
        if (Update_HideDialogue()) return;

        // 선택지 패널이나 UIManager 팝업(조사기록/인벤토리/사진첩/핸드폰/설정), 자료 뷰어가
        // 열려있을 땐 스페이스바로도 대사가 넘어가면 안 된다.
        if (IsBlockedByOtherUI()) return;

        // 스킵(already/force) 중에 플레이어가 직접 넘기려는 입력을 하면, "더 빠르게"가 아니라
        // "멈추고 싶다"는 뜻으로 보고 스킵을 완전히 해제한다. 이번 입력은 해제 용도로만 쓰고
        // 대사를 진행시키진 않는다 - 한 프레임 안에서 "스킵 해제 + 한 줄 진행"이 같이 일어나면
        // 플레이어가 멈추고 싶었던 줄을 그대로 지나쳐버릴 수 있기 때문이다.
        if (skipMode != SkipMode.None)
        {
            bool manualAdvancePressed = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) ||
                Input.GetKeyDown(KeyCode.KeypadEnter) || (Input.GetMouseButtonDown(0) && !IsPointerOverButton());
            if (manualAdvancePressed)
            {
                SetSkipMode(SkipMode.None);
                return;
            }
        }

        // ===== AUTO 중에 직접 넘기려는 입력이 오면 AUTO도 끈다 =====
        // 위 스킵과 같은 취급이다. 예전에는 이 분기가 스킵에만 있어서, 자동 진행 중에
        // 플레이어가 "멈춰!" 하고 클릭하면 그 입력으로 한 줄이 더 넘어가고 곧바로
        // OnPageFullyShown()이 자동 진행을 다시 예약했다. 즉 멈추려고 누를수록 더 빨리
        // 지나가서, 켜진 줄 모르는 플레이어는 멈출 방법을 찾을 수 없었다.
        //
        // 조사 중에는 건드리지 않는다. 조사 화면에서는 자동 진행을 예약하지 않으므로
        // (OnPageFullyShown 참고) 지금 혼자 넘어가는 중이 아니고, 여기서 꺼 버리면
        // 일부러 AUTO를 켜 둔 플레이어가 조사를 한 번 하고 나면 AUTO가 풀려 있게 된다.
        // 암전 중(isFading)과 다른 UI가 열린 경우(IsBlockedByOtherUI)는 위에서 이미 return 했다.
        if (!IsInvestigationActive() &&
            SettingsManager.Instance != null && SettingsManager.Instance.Current.autoAdvance)
        {
            bool manualAdvancePressed = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) ||
                Input.GetKeyDown(KeyCode.KeypadEnter) || (Input.GetMouseButtonDown(0) && !IsPointerOverButton());
            if (manualAdvancePressed)
            {
                // HandleSettingsChanged()가 예약된 대기 코루틴을 취소하고 버튼 색도 꺼 준다.
                SettingsManager.Instance.SetAutoAdvance(false);

                // 이미 다 찍힌 줄이면 이번 입력은 해제 용도로만 쓴다(스킵과 같은 이유 - 멈추고
                // 싶었던 줄을 그대로 지나쳐 버리지 않도록). 아직 찍히는 중이면 평소처럼
                // "글자 즉시 완성"까지는 해 주는 게 자연스러우므로 막지 않고 흘려보낸다.
                if (!isTyping) return;
            }
        }

        // 조사 모드 처리: 평소엔 조사 화면의 버튼들(InvestigatableObject)이 클릭을 직접
        // 받으므로 여기서 따로 막을 필요가 없다. 다만 "Talk" 타입 오브젝트(예: 회사 동료)를
        // 조사해서 기존 대사창을 임시로 보여주고 있는 동안(IsShowingTalkLine)은, 그 대사창이
        // 실제 CSV lineIndex와 무관한 "오버레이"이므로 스페이스/클릭이 ShowNextSentence()로
        // 새어나가면 안 된다 - 조사 화면이 떠 있는 채로 몰래 CSV가 진행돼버리는 버그가 생긴다.
        // 그래서 이 경우엔 DismissTalkLine()으로 돌려서 "조사 화면으로 복귀"만 시킨다.
        if (InvestigationController.Instance != null && InvestigationController.Instance.IsActive)
        {
            if (InvestigationController.Instance.IsShowingTalkLine &&
                (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
                 (Input.GetMouseButtonDown(0) && !IsPointerOverButton())))
            {
                // 일반 대사와 똑같이: 타이핑 중이면 먼저 그 줄을 즉시 완성만 시키고,
                // 이미 다 찍힌 뒤에 한 번 더 눌러야 대화창을 닫는다. 이 검사가 없으면
                // 조사 설명이 찍히는 도중 첫 클릭에 바로 창이 닫혀버린다.
                if (isTyping)
                {
                    CompleteTypingImmediately();
                }
                else if (HasMorePages)
                {
                    ShowNextPage();
                }
                else
                {
                    InvestigationController.Instance.DismissTalkLine();
                }
            }
            return;
        }

        // ===== 타이핑 중이면 "다음 줄"이 아니라 "지금 줄 즉시 완성" =====
        // 미연시의 표준 동작이다. 글자가 찍히는 도중에 누르면 문장이 통째로 나타나고,
        // 다 나타난 뒤에 한 번 더 눌러야 다음 줄로 넘어간다.
        if (isTyping)
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
                (Input.GetMouseButtonDown(0) && !IsPointerOverButton()))
            {
                CompleteTypingImmediately();
            }
            return;
        }

        // ===== 다 찍힌 뒤 클릭/스페이스 =====
        // 아직 읽을 쪽이 남아 있으면 다음 쪽으로 넘기고, 다 읽었으면 다음 대사 줄로 간다.
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            StopAutoAdvanceRoutine(); // 손으로 넘겼으면 예약된 자동 진행은 취소
            if (HasMorePages) ShowNextPage();
            else ShowNextSentence();
            return;
        }

        // 마우스 클릭은 "지금 클릭한 지점 아래에 실제 버튼(Button)이 있을 때만" 대사 넘기기를
        // 막는다. 대사창 자체(배경/텍스트)도 UI라서 EventSystem.IsPointerOverGameObject()로
        // "UI 위인지"만 검사하면 화면 어디를 눌러도 항상 UI 위로 판정되어 클릭이 아예 안 먹히는
        // 문제가 있었다. QuickBar 버튼(가방 등)을 눌러서 패널을 여는 클릭이 동시에 "대사창
        // 클릭"으로도 처리되는 것만 막으면 되므로, Button 컴포넌트가 있는지로 좁혀서 검사한다.
        if (Input.GetMouseButtonDown(0) && !IsPointerOverButton())
        {
            StopAutoAdvanceRoutine(); // 손으로 넘겼으면 예약된 자동 진행은 취소
            if (HasMorePages) ShowNextPage();
            else ShowNextSentence();
        }
    }

    // 클릭 판정에 쓰는 임시 그릇들. 클릭할 때마다 새로 만들면 쓰레기가 계속 쌓이므로
    // 하나를 만들어두고 재사용한다. (클릭은 자주 일어나므로 티끌이라도 모으지 않는 편이 좋다)
    private readonly List<RaycastResult> raycastResults = new List<RaycastResult>();
    private PointerEventData reusablePointerData;

    // 대사를 넘기려고 오브젝트를 누른 클릭이면 true. 같은 클릭이 버튼을 뗄 때 오브젝트 조사로
    // 이어지지 않도록 InvestigatableObject.OnClickInspect가 확인한다. 다음 마우스 누름에서 풀린다.
    public bool SwallowObjectClick { get; private set; }

    // 지금 오브젝트를 누르면 대사가 진행되는 상태인가.
    // 대사가 아직 찍히는 중이거나, 넘길 쪽/줄/선택지가 남아 있으면 true (오브젝트는 눌리지 않는다).
    // 마지막 줄까지 전부 출력됐으면 false: 이때 다른 오브젝트를 누르면 그 오브젝트를 조사한다.
    public bool ObjectClickAdvancesDialogue
    {
        get
        {
            if (dialoguePanel == null || !dialoguePanel.activeInHierarchy) return false;
            if (isTyping || HasMorePages) return true;
            var inv = InvestigationController.Instance;
            return inv != null && inv.HasPendingTalkFollowUp;
        }
    }

    private bool IsPointerOverButton()
    {
        if (EventSystem.current == null) return false;

        if (reusablePointerData == null)
        {
            reusablePointerData = new PointerEventData(EventSystem.current);
        }
        reusablePointerData.position = Input.mousePosition;

        raycastResults.Clear();
        EventSystem.current.RaycastAll(reusablePointerData, raycastResults);

        // RaycastAll 결과는 화면 앞쪽(위에 보이는 것)부터 순서대로 들어 있다.
        // 위에서부터 보다가 대화창에 먼저 닿으면 "대화창을 클릭한 것"이다. 대화창에 가려진
        // 뒤쪽 오브젝트 버튼은 눌린 것으로 치지 않는다 (대사 진행). 대화창 밖의 오브젝트
        // 버튼이 먼저 닿으면 그 버튼이 눌린 것이므로 대사를 넘기지 않는다.
        //
        // 대사가 떠 있는 동안에는 조사 오브젝트 버튼도 "버튼"으로 치지 않는다. 오브젝트를 눌러도
        // 대사가 진행되고, 그 클릭으로 오브젝트가 조사되지는 않게 SwallowObjectClick을 켠다.
        bool dialogueShowing = ObjectClickAdvancesDialogue;
        Transform panelTf = dialoguePanel != null ? dialoguePanel.transform : null;
        if (Input.GetMouseButtonDown(0)) SwallowObjectClick = false;   // 새로 누를 때마다 처음부터
        foreach (var result in raycastResults)
        {
            var hit = result.gameObject;
            // AUTO/SKIP/SKIP ALL/LOG도 대화창의 자식이지만 "버튼"이다 - 이걸 대화창 클릭으로 치면 버튼을
            // 누르는 순간 대사가 먼저 한 줄 넘어가고(말풍선 ↔ 대화창 전환으로 버튼이 자리를 옮김),
            // 손을 뗄 때는 버튼이 이미 다른 자리라서 onClick이 안 불렸다.
            if (panelTf != null && hit.transform.IsChildOf(panelTf))
            {
                var panelButton = hit.GetComponentInParent<Button>();
                return panelButton != null && panelButton.transform.IsChildOf(panelTf);
            }
            if (hit.GetComponentInParent<Button>() != null)
            {
                if (dialogueShowing && hit.GetComponentInParent<InvestigatableObject>() != null)
                {
                    if (Input.GetMouseButtonDown(0)) SwallowObjectClick = true;
                    return false;
                }
                return true;
            }
        }
        return false;
    }

    //CSV 데이터를 DialogueData로 변환해 불러오기
    //
    // CSV 컬럼: LineType,Speaker,Sentence,BGM,SFX,IsFadeOut,Item,ChoiceText,NextScenario,
    //           IsEndingChoice,TargetEnding,MinigameLabel,InvestigationId
    //           MinigameAnswer,MinigameHint,MinigameTimeLimit,MinigameNotes
    // (MinigameLabel은 LineType이 "Minigame"인 행에서만, InvestigationId는 LineType이
    // "Investigate"인 행에서만 쓰인다. 실제 미니게임 조작 방식이 정해지면 여기에 컬럼이 더
    // 추가될 수 있다 - DialogueLine.cs 상단 주석 참고.)
    //
    // LineType이 "Choice"인 행은 일반 대사(DialogueLine)가 아니라 선택지(Choice)로 취급된다.
    // 그 외("Normal"/"Narration"/"Minigame")는 lines에 순서대로 쌓인다.
    //
    // Choice 행은 적은 "자리"에 따라 둘 중 하나로 동작한다.
    //   - 파일 맨 끝에 몰려 있는 Choice 행 : 대사를 전부 본 뒤에 한 번 뜨는 선택지.
    //     currentDialogue.choices로 들어간다 (ShowChoices() 참고). 예전부터 있던 동작이라
    //     이미 만들어둔 CSV들은 전부 이쪽이다.
    //   - 대사 행 사이에 끼어 있는 Choice 행 : 그 자리에서 뜨는 대사 도중 선택지.
    //     연달아 붙은 Choice 행이 한 묶음이 되어 lines에 끼워진다
    //     (DialogueLine.isChoice / ShowInlineChoices() 참고).
    // 어느 쪽이든 보기 하나에 TargetEnding(엔딩) 또는 NextScenario(다음 대본)를 적으면
    // 그쪽으로 분기하고, 둘 다 비워두면 대사 도중 선택지에서는 "그냥 다음 줄로 진행"이 된다.
    //
    // "Minigame" 행은 MinigameController.cs가 실제로 처리한다. TargetEnding 칸은 Choice
    // 행과 같은 컬럼이지만 여기서는 "실패 시 연결할 엔딩"이라는 뜻으로 재사용된다.
    //
    // 일반 대사 행(Normal/Narration)의 NextScenario 칸은 선택지(Choice)가 하나도 없는 CSV의
    // 맨 마지막 행에만 채우면 된다 - 대사가 다 끝났을 때 선택지 UI 없이 바로 그 CSV로 이어간다
    // (DialogueData.autoNextScenarioCsv, ShowChoices() 참고). Choice 행이 하나라도 있으면
    // 이 칸은 무시되고 선택지 UI가 대신 뜬다.
    public void LoadDialogueFromCSV(string csvFileName)
    {
        LoadDialogueFromCSV(csvFileName, 0);
    }

    // startLineIndex부터 재생을 시작하는 버전. 세이브 불러오기에서 쓴다.
    public void LoadDialogueFromCSV(string csvFileName, int startLineIndex)
    {
        LoadDialogueFromCSV(csvFileName, startLineIndex, null);
    }

    // 세이브 불러오기 전용. expectedCheck는 저장할 때 그 줄의 확인 숫자(LineCheckAt).
    // 시나리오가 고쳐져 줄 번호가 밀렸으면, 같은 줄을 근처에서 다시 찾아 거기서 시작한다
    // (RelocateSavedLine 참고). expectedCheck가 비어 있으면(예전 세이브) 번호 그대로 쓴다.
    public void LoadDialogueFromCSV(string csvFileName, int startLineIndex, string expectedCheck)
    {
        // 지금 어떤 CSV를 진행 중인지 기억해둔다. 세이브할 때 "어느 파일 몇 번째 줄에서
        // 저장했는지"를 남겨야 나중에 정확히 그 지점부터 이어할 수 있기 때문이다
        // (SavePointManager.cs 참고).
        currentScenarioCsv = csvFileName;

        // ===== 대화 로그는 파일(챕터) 단위로 새로 시작한다 =====
        // 세이브 파일 포맷을 안 건드리려고 로그는 세션 한정으로만 쌓는다 - 새 CSV를 불러올
        // 때마다(챕터 전환/세이브 불러오기 모두 포함) 비우고 이 파일 안에서 다시 쌓는다.
        DialogueLogController.Instance?.ClearLog();

        // (예전에는 여기서 "#07부터 수첩 갱신 끄기"를 걸었다. 수첩 기능을 없애면서 함께
        //  빠졌다. CSV의 NoteRealtime 칸도 더 이상 읽지 않는다.)

        // Resources/Dialogues/ 폴더 내의 CSV 파일 읽기
        List<Dictionary<string, object>> data = CSVReader.Read("Dialogues/" + csvFileName);

        currentDialogue = ScriptableObject.CreateInstance<DialogueData>();
        currentDialogue.lines = new List<DialogueLine>();
        currentDialogue.choices = new List<Choice>();
        endingNoticeLine = false;   // 새 대본이므로 엔딩 안내 상태는 아니다

        // ===== Choice 행이 "대본 끝의 선택지"인지 "대사 도중 선택지"인지 가린다 =====
        // 예전에는 Choice 행을 무조건 currentDialogue.choices로 보냈다. 그래서 파일 중간에
        // 적어두면 대사를 다 본 뒤에야 뜨거나(사실상 자리가 틀림) 그냥 무시됐다.
        // 이제는 "마지막 대사 행보다 뒤에 있는 Choice 행"만 예전처럼 대본 끝 선택지로 쓰고,
        // 그보다 앞에 있는 Choice 행은 그 자리에 끼워 넣어 대사 도중에 띄운다
        // (DialogueLine.isChoice / inlineChoices 주석 참고).
        // 이미 만들어둔 CSV들은 Choice 행이 전부 파일 맨 끝에 몰려 있으므로 동작이 그대로다.
        int lastNonChoiceRow = -1;
        for (var k = 0; k < data.Count; k++)
        {
            if (!string.Equals(GetField(data[k], "LineType"), "Choice", StringComparison.OrdinalIgnoreCase))
                lastNonChoiceRow = k;
        }

        for (var i = 0; i < data.Count; i++)
        {
            string lineTypeStr = GetField(data[i], "LineType");

            if (string.Equals(lineTypeStr, "Choice", StringComparison.OrdinalIgnoreCase))
            {
                var choice = new Choice();
                choice.choiceText = GetField(data[i], "ChoiceText");
                choice.isEndingChoice = GetField(data[i], "IsEndingChoice").ToLower() == "true";

                if (choice.isEndingChoice)
                {
                    // TargetEnding 칸에 EndingType 이름(예: Bad_D)을 그대로 적으면 된다.
                    //
                    // ===== 왜 대소문자를 무시하나? (트루엔딩이 안 되던 원인) =====
                    // 트루엔딩의 값은 True인데, 엑셀은 True/False처럼 생긴 칸을 "논리값"으로 보고
                    // 저장할 때 전부 대문자 TRUE로 바꿔버린다. 그런데 Enum.TryParse는 기본이
                    // 대소문자 구분이라 "TRUE"가 EndingType.True와 매칭되지 않아 파싱에 실패했고,
                    // 결과적으로 트루엔딩 선택지를 골라도 아무 일도 일어나지 않았다.
                    // (Bad_A 같은 값들은 엑셀이 안 건드려서 멀쩡히 동작했다.)
                    // 두 번째 인자 true = 대소문자 무시. 이러면 True/TRUE/true 모두 통한다.
                    string endingStr = GetField(data[i], "TargetEnding").Trim();
                    if (Enum.TryParse(endingStr, true, out EndingType parsedEnding))
                    {
                        choice.targetEnding = parsedEnding;
                    }
                    else
                    {
                        Debug.LogWarning($"[DialogueSystem] '{endingStr}'은 EndingType에 없는 값입니다. " +
                                         $"(CSV: {csvFileName}, 행: {i + 2}) " +
                                         "쓸 수 있는 값: True, Normal, Bad_A ~ Bad_H");
                    }
                }
                else
                {
                    choice.nextScenarioCsv = GetField(data[i], "NextScenario");
                }

                if (i > lastNonChoiceRow)
                {
                    // 파일 맨 끝에 몰려 있는 Choice 행 = 예전 그대로 "대본이 끝난 뒤" 뜨는 선택지.
                    currentDialogue.choices.Add(choice);
                    continue;
                }

                // 대사 도중 선택지: 바로 앞 줄도 선택지 묶음이면 거기에 보기 하나를 더 붙이고,
                // 아니면 새 묶음 줄을 만들어 이 자리에 끼워 넣는다.
                DialogueLine choiceHost = currentDialogue.lines.Count > 0
                    ? currentDialogue.lines[currentDialogue.lines.Count - 1]
                    : null;
                if (choiceHost == null || !choiceHost.isChoice)
                {
                    choiceHost = new DialogueLine();
                    choiceHost.isChoice = true;
                    choiceHost.inlineChoices = new List<Choice>();

                    // 묶음의 첫 행에 적힌 연출 칸을 묶음 전체의 연출로 쓴다.
                    // IsFadeOut이 TRUE면 암전했다가 밝힌 뒤에 선택지를 띄우고, Scene/Standing이
                    // 적혀 있으면 그 암전 중에 무대를 바꾼다 (ShowInlineChoicesWithFade 참고).
                    choiceHost.isFadeOut = GetField(data[i], "IsFadeOut").ToLower() == "true";
                    ApplySceneColumn(choiceHost, data, i);
                    choiceHost.standingNames = GetField(data[i], "Standing");
                    ApplySoundColumns(choiceHost, data[i]);
                    // 종이질감 연출도 이 줄들에 먹여야 한다. 안 그러면 연출이 켜진 구간에
                    // 조사/미니게임 줄이 끼어 있을 때 거기서만 연출이 풀린다
                    // (예전에 BGM 칸이 이 줄들에서 빠져 있던 것과 같은 함정이다).
                    ApplyPaperColumns(choiceHost, data, i);

                    currentDialogue.lines.Add(choiceHost);
                }
                choiceHost.inlineChoices.Add(choice);
                continue;
            }

            if (string.Equals(lineTypeStr, "Minigame", StringComparison.OrdinalIgnoreCase))
            {
                // 지금은 실제 미니게임 기획이 없어서 "라벨 문구 + 실패 시 엔딩"만 읽어온다.
                // 나중에 실제 조작 방식이 정해지면 여기서 필요한 CSV 컬럼을 추가로 읽어와서
                // DialogueLine의 새 필드에 채워주면 된다 (DialogueLine.cs 상단의 확장 방법 주석 참고).
                var minigameLine = new DialogueLine();
                minigameLine.isMinigame = true;
                minigameLine.minigameLabel = GetField(data[i], "MinigameLabel");

                // TargetEnding 칸을 실패 엔딩으로 재사용한다 (Choice 행의 TargetEnding과 같은 컬럼).
                // 위 Choice 쪽과 같은 이유로 대소문자를 무시한다(엑셀이 TRUE로 바꿔버리는 문제).
                string failEndingStr = GetField(data[i], "TargetEnding").Trim();
                if (Enum.TryParse(failEndingStr, true, out EndingType parsedFailEnding))
                {
                    minigameLine.minigameFailEnding = parsedFailEnding;
                }
                // 번호 입력(금고 키패드)은 틀려도 다시 치면 되므로 실패 엔딩이 없다. 그래서 칸이 비어 있어도 정상이다.
                // 단, 제한시간이 같이 적혀 있으면 시간 초과 때 갈 엔딩이 필요하므로 그대로 경고한다.
                else if (failEndingStr != ""
                         || string.IsNullOrWhiteSpace(GetField(data[i], "MinigameAnswer"))
                         || !string.IsNullOrWhiteSpace(GetField(data[i], "MinigameTimeLimit")))
                {
                    Debug.LogWarning($"[DialogueSystem] Minigame 행의 TargetEnding '{failEndingStr}'이 EndingType에 없습니다. (CSV: {csvFileName}, 행: {i + 2})");
                }

                // 미니게임 2(진행형 타임어택) 전용 칸. 비어 있으면 0으로 남고, 그러면
                // ShowNextSentence()가 타이머를 켜지 않는다 (DialogueLine.cs 주석 참고).
                string timeLimitStr = GetField(data[i], "MinigameTimeLimit");
                if (!string.IsNullOrWhiteSpace(timeLimitStr))
                {
                    if (float.TryParse(timeLimitStr, out float parsedTimeLimit))
                    {
                        minigameLine.minigameTimeLimitSeconds = parsedTimeLimit;
                    }
                    else
                    {
                        Debug.LogWarning($"[DialogueSystem] Minigame 행의 MinigameTimeLimit '{timeLimitStr}'이 숫자가 아닙니다. (CSV: {csvFileName}, 행: {i + 2})");
                    }
                }
                // 미니게임 3(번호 입력) 전용 칸. 비어 있으면 예전처럼 스텁 미니게임이 뜬다
                // (DialogueLine.cs의 minigameAnswer 주석 참고).
                minigameLine.minigameAnswer = GetField(data[i], "MinigameAnswer").Trim();
                minigameLine.minigameHint = GetField(data[i], "MinigameHint");

                // 미니게임 4(리듬) 전용 칸. 비어 있거나 0이면 이 미니게임을 쓰지 않는다
                // (DialogueLine.cs의 minigameNoteCount 주석 참고). CSV에 이 컬럼 자체가
                // 없는 예전 파일이면 GetField가 ""을 돌려주므로 그냥 0으로 남는다.
                string noteCountStr = GetField(data[i], "MinigameNotes").Trim();
                if (!string.IsNullOrWhiteSpace(noteCountStr))
                {
                    if (int.TryParse(noteCountStr, out int parsedNoteCount))
                    {
                        minigameLine.minigameNoteCount = parsedNoteCount;
                    }
                    else
                    {
                        Debug.LogWarning($"[DialogueSystem] Minigame 행의 MinigameNotes '{noteCountStr}'이 숫자가 아닙니다. (CSV: {csvFileName}, 행: {i + 2})");
                    }
                }

                // 이 줄의 BGM/SFX 칸도 읽어둔다 (ApplySoundColumns() 상단 주석 참고 - 원래
                // 여기가 빠져 있어서 미니게임 줄에서 세이브를 불러오면 BGM이 안 나오는 버그가 있었다).
                ApplySoundColumns(minigameLine, data[i]);
                // 종이질감 연출도 이 줄들에 먹여야 한다. 안 그러면 연출이 켜진 구간에
                // 조사/미니게임 줄이 끼어 있을 때 거기서만 연출이 풀린다
                // (예전에 BGM 칸이 이 줄들에서 빠져 있던 것과 같은 함정이다).
                ApplyPaperColumns(minigameLine, data, i);

                currentDialogue.lines.Add(minigameLine);
                continue;
            }

            if (string.Equals(lineTypeStr, "Deduction", StringComparison.OrdinalIgnoreCase))
            {
                // 추리 문제 자체는 DeductionData.csv에 따로 적혀 있으므로, 여기서는
                // 어떤 추리 묶음을 띄울지 가리키는 식별자만 읽어오면 된다.
                var deductionLine = new DialogueLine();
                deductionLine.isDeduction = true;
                deductionLine.deductionId = GetField(data[i], "DeductionId");

                // 이 줄의 BGM/SFX 칸도 읽어둔다 (ApplySoundColumns() 상단 주석 참고 - 원래
                // 여기가 빠져 있어서 추리 줄에서 세이브를 불러오면 BGM이 안 나오는 버그가 있었다).
                ApplySoundColumns(deductionLine, data[i]);
                // 종이질감 연출도 이 줄들에 먹여야 한다. 안 그러면 연출이 켜진 구간에
                // 조사/미니게임 줄이 끼어 있을 때 거기서만 연출이 풀린다
                // (예전에 BGM 칸이 이 줄들에서 빠져 있던 것과 같은 함정이다).
                ApplyPaperColumns(deductionLine, data, i);

                currentDialogue.lines.Add(deductionLine);
                continue;
            }

            if (string.Equals(lineTypeStr, "Investigate", StringComparison.OrdinalIgnoreCase))
            {
                // 조사 화면은 CSV가 아니라 씬에 직접 배치해두므로, 여기서는 어떤 조사 화면을
                // 띄울지 가리키는 식별자(InvestigationId)만 읽어오면 된다.
                var investigateLine = new DialogueLine();
                investigateLine.isInvestigation = true;
                investigateLine.investigationId = GetField(data[i], "InvestigationId");

                // 조사 줄에도 IsSavePoint를 적을 수 있다 (예: #02 해안도로). 처리는 ShowNextSentence() 참고.
                investigateLine.isSavePoint = GetField(data[i], "IsSavePoint").ToLower() == "true";
                investigateLine.savePointId = GetField(data[i], "SavePointId");

                // 이 줄의 BGM/SFX 칸도 읽어둔다 (ApplySoundColumns() 상단 주석 참고 - 원래
                // 여기가 빠져 있어서 조사 줄에서 세이브를 불러오면 BGM이 안 나오는 버그가 있었다.
                // #07 회사 조사 세이브가 대표적으로 이 버그를 겪던 경우다).
                ApplySoundColumns(investigateLine, data[i]);
                // 종이질감 연출도 이 줄들에 먹여야 한다. 안 그러면 연출이 켜진 구간에
                // 조사/미니게임 줄이 끼어 있을 때 거기서만 연출이 풀린다
                // (예전에 BGM 칸이 이 줄들에서 빠져 있던 것과 같은 함정이다).
                ApplyPaperColumns(investigateLine, data, i);

                currentDialogue.lines.Add(investigateLine);
                continue;
            }

            DialogueLine line = new DialogueLine();

            // 엑셀 칼럼 값 매핑
            line.lineType = string.Equals(lineTypeStr, "Narration", StringComparison.OrdinalIgnoreCase)
                ? LineType.Narration
                : LineType.NormalDialogue;
            line.speaker = GetField(data[i], "Speaker");
            line.sentence = GetField(data[i], "Sentence");
            line.isFadeOut = GetField(data[i], "IsFadeOut").ToLower() == "true";
            line.acquireItemName = GetField(data[i], "Item");

            // ===== 장면(배경 + 소품) / 캐릭터 스탠딩 (StageController.cs가 처리) =====
            // 비워두면 "이전 줄 상태 그대로 유지"라는 뜻이라, 장면이나 표정이 바뀌는 줄에만 적으면 된다.
            //   Scene    : 장면 ID. 배경과 소품은 SceneStage.csv(git)에서 찾는다 (ApplySceneColumn 참고).
            //   Standing : 서 있는 캐릭터와 표정. 장면 도중에 인물이 들어오고 나가는 것도 이 칸으로 한다.
            //   Talker   : 입을 움직일 자리(L/C/R). 비우면 Speaker 이름으로 자동으로 찾는다.
            ApplySceneColumn(line, data, i);
            line.standingNames = GetField(data[i], "Standing");
            line.talkerSlot = GetField(data[i], "Talker");

            // ===== 종이질감 연출 (프롤로그 / 엔딩) =====
            // Paper 칸: (빈칸)=앞 줄 그대로 / White / Black / Off
            // PaperBackground 칸: 배경 그림도 선화로 같이 얹을지 (TRUE/FALSE)
            // 빈칸 이어받기는 ApplyPaperColumns 안에서 CSV 한 장을 미리 훑어 처리한다.
            ApplyPaperColumns(line, data, i);

            // ===== 배경이 바뀔 때의 연출 =====
            // Transition 칸: (빈칸)/cut = 즉시, fade = 서서히 바뀜(크로스페이드).
            // TransitionTime 칸: fade에 걸리는 시간(초). 비우면 0.35초.
            // 두 칸 다 없는 예전 CSV도 그대로 동작한다(GetField가 ""를 돌려주므로 cut이 된다).
            line.transition = GetField(data[i], "Transition");
            float.TryParse(GetField(data[i], "TransitionTime"), out line.transitionTime);

            // ===== 세이브포인트 =====
            // 시나리오 문서의 {세이브포인트}에 해당하는 줄에 IsSavePoint=TRUE를 적어둔다.
            // 플레이어는 이 줄을 지나간 뒤부터 다음 세이브포인트까지 "저장하기"를 쓸 수 있다
            // (SavePointManager.cs 참고).
            line.isSavePoint = GetField(data[i], "IsSavePoint").ToLower() == "true";
            line.savePointId = GetField(data[i], "SavePointId");

            // 긴 독백: 이 칸이 TRUE인 줄은 작은 검은 대화창 대신 화면 가득 큰 글자로 보여준다.
            // 칸이 없는 예전 CSV는 ""가 되어 평소처럼 나온다.
            line.isLongMonologue = GetField(data[i], "LongMonologue").Trim().ToLower() == "true";
            // LongMonologueNewPage가 TRUE인 줄은 쌓인 글을 지우고 새 화면 맨 위에서 시작한다.
            line.longMonologueNewPage = GetField(data[i], "LongMonologueNewPage").Trim().ToLower() == "true";

            // 진행형 타임어택(미니게임 2)의 목표 지점. TRUE면 이 줄에 도달하는 순간
            // TimeAttackController.StopIfRunning()이 타이머를 끈다 (DialogueLine.cs 주석 참고).
            line.minigameTimerStop = GetField(data[i], "MinigameTimerStop").Trim().ToLower() == "true";

            // 선택지 없이 바로 다음 CSV로 넘어가야 하는 장면을 위한 칸 (DialogueData.autoNextScenarioCsv
            // 참고). 보통 CSV 맨 마지막 대사 행에만 채워두면 된다.
            string autoNextScenario = GetField(data[i], "NextScenario");
            if (!string.IsNullOrEmpty(autoNextScenario))
            {
                currentDialogue.autoNextScenarioCsv = autoNextScenario;
            }

            // 사운드 파일명이 적혀있다면 Resources 폴더에서 오디오 불러오기.
            // (Minigame/Investigate/Deduction 행에서도 똑같이 필요해서 아래에 별도 함수로 뺐다 -
            //  ApplySoundColumns() 함수 설명 참고)
            ApplySoundColumns(line, data[i]);

            currentDialogue.lines.Add(line);
        }

        // 시나리오가 고쳐져 저장된 줄 번호가 밀렸으면 같은 줄을 다시 찾는다 (세이브 불러오기만 해당)
        if (!string.IsNullOrEmpty(expectedCheck))
            startLineIndex = RelocateSavedLine(csvFileName, startLineIndex, expectedCheck);

        // 대사 시작 (이어하기면 저장된 줄부터)
        StartDialogue(currentDialogue, startLineIndex);
    }

    // ===== 줄 확인 숫자 =====
    // 세이브와 "읽은 대사" 기록은 원래 "몇 번째 줄"만 저장했다. 그런데 시나리오를 고쳐
    // 줄이 빠지거나 끼면(대본 중간 선택지 포함) 번호가 밀려서, 불러오면 엉뚱한 대사에서
    // 시작하고 스킵도 안 읽은 줄을 건너뛰었다. 그래서 줄 내용으로 만든 확인 숫자를 같이 쓴다.
    // 대사 줄은 말풍선 배치표(BubbleLayout.CheckOf)와 같은 값이고, 대사가 없는 특수 줄은
    // 그 줄을 대표하는 칸(조사 화면 이름 등)으로 만든다. 대사 원문은 저장하지 않는다.
    public static string LineFingerprint(DialogueLine line)
    {
        if (line == null) return "";
        if (line.isChoice)
            return BubbleLayout.CheckOf("CH:" + (line.inlineChoices != null && line.inlineChoices.Count > 0
                                                  ? line.inlineChoices[0].choiceText : ""));
        if (line.isInvestigation) return BubbleLayout.CheckOf("INV:" + line.investigationId);
        if (line.isMinigame) return BubbleLayout.CheckOf("MG:" + line.minigameLabel + "|" + line.minigameAnswer);
        if (line.isDeduction) return BubbleLayout.CheckOf("DED:" + line.deductionId);
        return BubbleLayout.CheckOf(line.sentence);
    }

    // 지금 불러온 대본의 index번째 줄 확인 숫자. 범위 밖이면 "".
    public string LineCheckAt(int index)
    {
        if (currentDialogue == null || currentDialogue.lines == null ||
            index < 0 || index >= currentDialogue.lines.Count) return "";
        return LineFingerprint(currentDialogue.lines[index]);
    }

    // 저장된 번호의 줄이 저장할 때와 다르면, 같은 확인 숫자를 가진 가장 가까운 줄을 찾는다.
    // 못 찾으면(그 대사 자체가 바뀜) 번호 그대로 쓰고 경고만 남긴다.
    private const int RelocateSearchRange = 40;
    private int RelocateSavedLine(string csv, int savedIndex, string expectedCheck)
    {
        if (LineCheckAt(savedIndex) == expectedCheck) return savedIndex;

        int count = currentDialogue != null && currentDialogue.lines != null ? currentDialogue.lines.Count : 0;
        for (int d = 1; d <= RelocateSearchRange; d++)
        {
            foreach (int i in new[] { savedIndex - d, savedIndex + d })
            {
                if (i < 0 || i >= count || LineCheckAt(i) != expectedCheck) continue;
                Debug.Log($"[DialogueSystem] 시나리오가 바뀌어 세이브 위치를 옮깁니다: {csv} {savedIndex} -> {i}번째 줄");
                SavePointManager.Instance?.CorrectLastLine(csv, savedIndex, i);
                return i;
            }
        }
        Debug.LogWarning($"[DialogueSystem] {csv} {savedIndex}번째 줄이 저장할 때와 다르고 근처에서도 찾지 못했습니다. " +
                         "저장된 번호 그대로 이어갑니다 (시나리오가 크게 바뀐 세이브).");
        return savedIndex;
    }

    // CSVReader가 만든 행(Dictionary)에서 값을 안전하게 꺼낸다. 컬럼 자체가 없거나(예전 CSV처럼
    // ChoiceText 칼럼이 없는 파일) 비어있으면 빈 문자열을 반환해서 NullReferenceException을 막는다.
    private string GetField(Dictionary<string, object> row, string column)
    {
        return row.TryGetValue(column, out var value) ? value.ToString() : "";
    }

    // ===================================================================================
    // CSV의 SFX/BGM 칸을 읽어서 DialogueLine에 채워 넣는다.
    // ===================================================================================
    // ===== 왜 이 함수가 따로 빠져있는가 (세이브 불러오기 시 BGM이 안 나오던 버그의 원인) =====
    // LoadDialogueFromCSV()는 CSV의 LineType 칸 값에 따라 서로 다른 코드 블록에서
    // DialogueLine을 새로 만든다:
    //   - "Minigame"  -> 미니게임용 DialogueLine (미니게임 라벨/실패 엔딩 등만 채움)
    //   - "Deduction" -> 추리용 DialogueLine (추리 문제 id만 채움)
    //   - "Investigate" -> 조사용 DialogueLine (조사 화면 id만 채움)
    //   - 그 외(Normal/Narration) -> 일반 대사용 DialogueLine (대사/배경/스탠딩 등 다 채움)
    //
    // 원래는 SFX/BGM 칸을 읽는 코드가 "그 외" 블록 안에만 있었다. 그래서 Minigame/
    // Investigate/Deduction 행은 CSV에 BGM 칸을 채워놔도 그 값이 DialogueLine에 전혀
    // 담기지 않았다 - line.bgmToPlay가 항상 null이었던 것.
    //
    // 평소에는 이 문제가 안 보였다. 미니게임/조사 직전 줄(보통 일반 대사)에서 이미 같은
    // BGM이 재생 중이었고, ShowNextSentence()의 ApplyLineAudio()는 "같은 클립이면 그대로
    // 둔다"는 규칙이라 미니게임/조사 줄의 bgmToPlay가 null이어도 눈치채기 어려웠다.
    // 그런데 세이브를 불러오면 얘기가 다르다: 세이브포인트는 대부분 미니게임/조사 직전
    // 대사 줄에서 걸리는데(SavePointManager.cs 참고), 정작 저장되는 재개 지점은 그
    // "다음 줄"인 미니게임/조사 줄 자신이다. 즉 이어하기의 첫 줄이 곧바로 이 함수가
    // 빠져 있던 그 특수 줄이 되어, 씬을 새로 시작해 텅 빈 bgmSource로는 아무 BGM도
    // 재생되지 않는 문제가 생겼다 (#07 회사 조사 세이브가 대표적인 예).
    //
    // 그래서 SFX/BGM을 읽는 코드를 함수로 뽑아 4곳(Minigame/Deduction/Investigate/일반)
    // 전부에서 호출하도록 고쳤다. 나중에 CSV에 사운드 관련 칸을 또 추가하게 되면
    // (예: 볼륨 개별 조절 칸 등) 이 함수 한 곳만 고치면 모든 LineType에 반영된다.
    //
    // 파일 위치: SFX는 Assets/Resources/Sounds/SFX/, BGM은 Assets/Resources/Sounds/ 바로 밑.
    // 둘 다 확장자 없이 파일명만 CSV 칸에 적는다.
    private void ApplySoundColumns(DialogueLine line, Dictionary<string, object> row)
    {
        string sfxName = GetField(row, "SFX");
        if (!string.IsNullOrEmpty(sfxName))
        {
            line.sfxToPlay = Resources.Load<AudioClip>("Sounds/SFX/" + sfxName);
        }

        string bgmName = GetField(row, "BGM");
        if (!string.IsNullOrEmpty(bgmName))
        {
            line.bgmToPlay = Resources.Load<AudioClip>("Sounds/" + bgmName);
        }
    }

    // ===================================================================================
    // CSV의 Scene 칸(장면 ID)을 배경/소품 이름으로 풀어 DialogueLine에 채운다.
    // ===================================================================================
    // 재생 코드(DisplayLine / RestoreStageUpTo)는 예전처럼 backgroundName / propNames를 그대로 쓰므로,
    // 장면 ID를 파일 이름으로 푸는 일은 CSV를 읽는 이 순간에 한 번만 한다.
    //   Scene=(빈칸) -> 둘 다 비워둔다 = 이전 장면 그대로 유지
    //   Scene=none   -> 배경 none (배경을 지우면 StageController가 소품도 함께 치운다)
    //   Scene=장면ID -> 그 장면의 배경과 소품. 소품이 없는 장면이면 "none"으로 적어 확실히 치운다
    //                   (같은 배경이 이어지는 장면 전환에서는 배경을 다시 깔지 않아 소품이
    //                    남아버리기 때문이다 - StageController.ApplyBackground 참고)
    //
    // ===== 예전 형식 CSV도 읽는다 =====
    // Scene 칸 없이 Background / Props 칸에 파일 이름을 직접 적은 예전 파일이 드라이브에 남아 있을 수
    // 있다. 그런 파일도 게임이 멈추지 않고 예전과 똑같이 보이게, 파일마다 형식을 한 번 확인해서 읽는다.
    private List<Dictionary<string, object>> sceneFormatCheckedData;
    private bool sceneFormatUsesSceneColumn;

    // 행마다 "이 행이 속한 장면 ID"를 미리 풀어 둔 것.
    // Scene 칸이 비면 이전 장면 유지라서 위에서부터 이어 내려야 하는데, 읽는 중에 변수 하나로
    // 이어 가면 행을 건너뛰거나 되돌아가는 경우(선택지 묶음 등)에 어긋난다.
    // 그래서 파일을 처음 볼 때 전체를 한 번에 풀어서 배열로 들고 있는다.
    private string[] resolvedSceneIds;

    private void ApplySceneColumn(DialogueLine line, List<Dictionary<string, object>> data, int rowIndex)
    {
        // 이 CSV가 Scene 칸을 쓰는 새 형식인지 파일마다 한 번만 확인한다.
        // (엑셀이 줄 끝의 빈 칸을 잘라 저장하는 경우가 있어서 첫 줄만 보지 않고 전체에서 찾는다)
        if (!ReferenceEquals(data, sceneFormatCheckedData))
        {
            sceneFormatCheckedData = data;
            sceneFormatUsesSceneColumn = false;
            foreach (var r in data)
            {
                if (r.ContainsKey("Scene")) { sceneFormatUsesSceneColumn = true; break; }
            }
            ResolveSceneIds(data);
        }

        var row = data[rowIndex];

        if (!sceneFormatUsesSceneColumn)
        {
            line.backgroundName = GetField(row, "Background");
            line.propNames = GetField(row, "Props");
            return;
        }

        // 이어 내린 장면 ID는 Scene 칸이 비어 있는 줄에도 넣어 준다 (말풍선 자리의 열쇠).
        if (resolvedSceneIds != null && rowIndex >= 0 && rowIndex < resolvedSceneIds.Length)
            line.sceneId = resolvedSceneIds[rowIndex];

        string sceneId = GetField(row, "Scene").Trim();
        if (string.IsNullOrEmpty(sceneId)) return;

        if (string.Equals(sceneId, "none", StringComparison.OrdinalIgnoreCase))
        {
            line.backgroundName = "none";
            return;
        }

        // 표에 없는 ID면 SceneStage가 경고를 남기고, 이 줄은 이전 장면을 유지한다.
        if (!SceneStage.TryGet(sceneId, out SceneStage.Composition scene)) return;

        line.backgroundName = scene.background;
        line.propNames = string.IsNullOrWhiteSpace(scene.props) ? "none" : scene.props;
    }

    // 행마다 속한 장면 ID를 미리 풀어 둔다. Scene 칸이 빈 줄은 바로 위 줄의 장면을 잇는다.
    private void ResolveSceneIds(List<Dictionary<string, object>> data)
    {
        if (!sceneFormatUsesSceneColumn || data == null) { resolvedSceneIds = null; return; }

        resolvedSceneIds = new string[data.Count];
        string current = "";
        for (int i = 0; i < data.Count; i++)
        {
            string raw = GetField(data[i], "Scene").Trim();
            if (!string.IsNullOrEmpty(raw)) current = raw;
            resolvedSceneIds[i] = current;
        }
    }

    // ===================================================================================
    // 종이질감 연출: Paper / PaperBackground 칸의 빈칸 이어받기
    // ===================================================================================
    // Scene 칸과 똑같이 "빈칸 = 앞 줄 그대로"다. 그래서 위 ResolveSceneIds와 같은 방식으로
    // CSV를 읽을 때 미리 한 번 훑어서, 모든 줄에 "이 줄에서 실제로 적용할 값"을 채워 둔다.
    //
    // ===== 왜 미리 계산해 두나 (중요) =====
    // 그냥 "빈칸이면 건드리지 않는다"로 두면, 연출이 켜진 구간의 한가운데에서 세이브를
    // 불러왔을 때 그 줄의 Paper 칸이 비어 있어서 연출이 꺼진 채로 시작한다. 연출을 켠
    // 줄은 한참 위에 있으니 다시 지나가지 않기 때문이다.
    // 미리 이어 내려 두면 어느 줄부터 시작하든 그 줄의 값만 보면 된다.
    //
    // 두 칸이 아예 없는 예전 CSV도 그대로 돌아간다(GetField가 ""를 돌려주므로 계속 Off).
    private List<Dictionary<string, object>> paperCheckedData;
    private PaperEffectController.Mode[] resolvedPaperModes;
    private bool[] resolvedPaperBackgrounds;

    private void ApplyPaperColumns(DialogueLine line, List<Dictionary<string, object>> data, int rowIndex)
    {
        if (!ReferenceEquals(data, paperCheckedData))
        {
            paperCheckedData = data;
            ResolvePaperModes(data);
        }

        if (resolvedPaperModes == null || rowIndex < 0 || rowIndex >= resolvedPaperModes.Length) return;

        line.paperMode = resolvedPaperModes[rowIndex];
        line.paperBackground = resolvedPaperBackgrounds[rowIndex];
    }

    private void ResolvePaperModes(List<Dictionary<string, object>> data)
    {
        if (data == null) { resolvedPaperModes = null; resolvedPaperBackgrounds = null; return; }

        resolvedPaperModes = new PaperEffectController.Mode[data.Count];
        resolvedPaperBackgrounds = new bool[data.Count];

        var mode = PaperEffectController.Mode.Off;
        bool withBackground = false;

        for (int i = 0; i < data.Count; i++)
        {
            // 알아듣지 못하는 값이면 TryParseMode가 경고를 남기고 false를 돌려준다.
            // 그 줄은 앞 줄 상태를 그대로 쓴다(장면이 통째로 어그러지지 않게).
            if (PaperEffectController.TryParseMode(GetField(data[i], "Paper"), out var parsed))
            {
                mode = parsed;
            }

            // 엑셀이 TRUE/true/True를 제멋대로 쓰므로 소문자로 맞춰 비교한다.
            string bg = GetField(data[i], "PaperBackground").Trim().ToLowerInvariant();
            if (bg == "true") withBackground = true;
            else if (bg == "false") withBackground = false;

            resolvedPaperModes[i] = mode;
            resolvedPaperBackgrounds[i] = withBackground;
        }
    }
}
