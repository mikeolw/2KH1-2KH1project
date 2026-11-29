using System.Collections.Generic;
using UnityEngine;

// =====================================================================================
// 엔딩 분기 담당 - 어떤 엔딩이 발동하면 그에 맞는 엔딩 CSV로 넘어간다
// =====================================================================================
// ===== 예전에는 어땠나 =====
// TriggerEnding()이 Debug.Log로 "엔딩 발생: Bad_A"라고 찍기만 하고 실제로는 아무 일도
// 일어나지 않았다. 즉 선택지에서 엔딩을 골라도 게임이 그대로 멈춰 있었다.
//
// ===== 지금은 =====
// EndingType(엔딩 종류)마다 대응하는 엔딩 CSV 파일 이름을 표로 들고 있다가,
// 엔딩이 발동하면 DialogueSystem에게 그 CSV를 재생하라고 넘긴다.
//
// ===== 엔딩이 발동하는 곳 =====
// 공개 저장소라 선택지 문장과 엔딩 내용은 적지 않는다. 어느 보기가 어느 엔딩인지는
// scenario CSV의 TargetEnding 칸과 시나리오 문서(드라이브)를 본다.
//   #07 마지막 선택지          -> True / Bad_A / Bad_B / Bad_D
//   추리(단서 조합) 실패        -> Bad_D
//   조사 중 들킴(복도 감시)     -> Bad_C
//   분노 루트                   -> Bad_E
//   #04 대사 도중 선택지        -> Bad_F / Bad_G / Bad_H   (DialogueLine.isChoice)
//   #04 이불장 리듬 미니게임 실패 -> Bad_I                   (RhythmMinigameController)
//
// 위 연결은 아래 endingCsvMap 하나만 고치면 바꿀 수 있다. 선택지 CSV에서는
// IsEndingChoice=TRUE, TargetEnding=Bad_A 처럼 "엔딩 종류"만 적으면 되고,
// 어떤 파일이 재생될지는 여기서 정한다.
public class GameFlowManager : MonoBehaviour
{
    public static GameFlowManager Instance;

    [Header("엔딩 진입 시 잠깐 보여줄 암전 시간(초)")]
    [Tooltip("엔딩 CSV로 넘어가기 전에 화면을 어둡게 해서 장면 전환을 부드럽게 만든다.")]
    public float endingFadeDelay = 0.5f;

    // 엔딩 종류 -> 재생할 CSV 파일 이름(확장자 제외).
    // 파일은 Assets/Resources/Dialogues/ 안에 있어야 한다.
    private readonly Dictionary<EndingType, string> endingCsvMap = new Dictionary<EndingType, string>
    {
        { EndingType.True,   "scenario_ending_true" },
        { EndingType.Bad_A,  "scenario_ending_bad_a" },
        { EndingType.Bad_B,  "scenario_ending_bad_b" },
        { EndingType.Bad_C,  "scenario_ending_bad_c" },
        { EndingType.Bad_D,  "scenario_ending_bad_d" },
        { EndingType.Bad_E,  "scenario_ending_bad_e" },
        // #04 아이 분기에서 갈라지는 세 엔딩. 지금은 전부 목업 대본이다.
        { EndingType.Bad_F,  "scenario_ending_bad_f" },
        { EndingType.Bad_G,  "scenario_ending_bad_g" },
        // 아이에게 화를 내는 선택지에서 바로 떨어지는 엔딩.
        { EndingType.Bad_H,  "scenario_ending_bad_h" },
        // #04 이불장 리듬 미니게임에 실패했을 때. 지금은 목업 대본이다.
        { EndingType.Bad_I,  "scenario_ending_bad_i" },
        // #01 사직서를 끝내 내지 못했을 때. 지금은 목업 대본이다.
        { EndingType.Bad_J,  "scenario_ending_bad_j" },
        // Normal 엔딩은 아직 전용 CSV가 없어서 트루엔딩 파일을 임시로 쓴다.
        // 노말엔딩 대본이 나오면 여기 파일 이름만 바꾸면 된다.
        { EndingType.Normal, "scenario_ending_true" },
    };

    // 이미 엔딩에 들어갔는지. 엔딩 도중에 또 엔딩이 발동해서 겹치는 것을 막는다.
    private bool endingStarted;

    // 지금 어떤 엔딩으로 진행 중인지. 엔딩 화면 UI 등에서 참고할 수 있게 열어둔다.
    public EndingType CurrentEnding { get; private set; } = EndingType.None;

    // 엔딩 대본을 재생하는 중인지. 대본 마지막 줄을 넘기면 DialogueSystem이 이걸 보고
    // 곧바로 엔딩 마무리로 넘어간다 (FinishEnding - 엔딩 안내를 대화창에 띄운다).
    public bool IsInEnding => endingStarted;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    // 엔딩을 발동시킨다.
    //   - 선택지에서 IsEndingChoice=TRUE인 항목을 골랐을 때 (DialogueSystem.ShowChoices)
    //   - 미니게임/추리에 실패했을 때 (DialogueSystem, DeductionController)
    //   - 조사 중 들켰을 때 (복도 감시 - CorridorWatchController)
    // 어디서 불러도 동작은 같다: 해당 엔딩 CSV를 재생한다.
    public void TriggerEnding(EndingType ending)
    {
        if (ending == EndingType.None)
        {
            Debug.LogWarning("[GameFlowManager] EndingType.None으로 엔딩이 요청되었습니다. " +
                             "CSV의 TargetEnding 칸에 엔딩 이름(True, Bad_A 등)을 제대로 적었는지 확인하세요.");
            return;
        }

        if (endingStarted)
        {
            // ===== 엔딩 CSV 맨 끝의 [END] 버튼 =====
            // 각 엔딩 대본은 마지막에 [END]라는 선택지 하나로 끝난다. 그 선택지에도
            // TargetEnding이 자기 자신으로 적혀 있어서, 누르면 "지금 재생 중인 엔딩을
            // 또 재생해달라"는 요청이 들어온다. 예전에는 이걸 경고만 찍고 무시해서
            // 버튼을 눌러도 아무 일도 일어나지 않았다.
            //
            // 지금 진행 중인 엔딩과 같은 엔딩이 다시 들어왔다면 그건 "엔딩을 다 봤다"는
            // 뜻이므로, 경고 대신 엔딩을 마무리하고 타이틀로 돌아간다.
            if (ending == CurrentEnding)
            {
                FinishEnding();
                return;
            }

            // 다른 엔딩이 끼어든 경우에만 진짜 경고. 대사가 뒤섞이므로 첫 번째만 인정한다.
            Debug.LogWarning($"[GameFlowManager] 이미 '{CurrentEnding}' 엔딩이 진행 중이라 '{ending}' 요청을 무시합니다.");
            return;
        }

        if (!endingCsvMap.TryGetValue(ending, out string csvName))
        {
            Debug.LogError($"[GameFlowManager] '{ending}' 엔딩에 연결된 CSV가 없습니다. endingCsvMap을 확인하세요.");
            return;
        }

        endingStarted = true;
        CurrentEnding = ending;

        Debug.Log($"[GameFlowManager] 엔딩 진입: {ending} -> {csvName}.csv");

        // 엔딩으로 넘어가기 전에 열려 있는 팝업들을 전부 닫는다.
        // (가방이 열린 채로 엔딩이 시작되면 어색하다)
        if (UIManager.Instance != null) UIManager.Instance.CloseAllPanels();

        // ===== 조사 화면 / 미니게임 패널이 열려 있는 채로 엔딩이 끼어드는 경우 =====
        // 원래는 선택지를 골랐을 때만 엔딩이 발동해서 이런 상황이 없었다. 그런데 미니게임 2
        // (TimeAttackController, 진행형 타임어택)가 생기면서, 플레이어가 조사 화면이나 다른
        // 미니게임 한가운데 있을 때 시간이 다 되어 엔딩이 발동할 수 있게 됐다. 그대로 두면
        // 엔딩 대사 위에 조사 화면 오브젝트들이나 미니게임 패널이 그대로 남아있는 채로 겹쳐
        // 보이므로, 다음 CSV를 불러오기 전에 강제로 정리해준다 (Exit()과 달리 ForceExit()은
        // "다음 줄로 이어가라"는 콜백을 부르지 않는다 - InvestigationController.ForceExit()/
        // MinigameController.ForceExit() 주석 참고).
        if (InvestigationController.Instance != null && InvestigationController.Instance.IsActive)
        {
            InvestigationController.Instance.ForceExit();
        }
        if (MinigameController.Instance != null && MinigameController.Instance.IsActive)
        {
            MinigameController.Instance.ForceExit();
        }
        if (TimingClickMinigameController.Instance != null && TimingClickMinigameController.Instance.IsActive)
        {
            TimingClickMinigameController.Instance.ForceExit();
        }
        if (RhythmMinigameController.Instance != null && RhythmMinigameController.Instance.IsActive)
        {
            RhythmMinigameController.Instance.ForceExit();
        }
        if (KeypadMinigameController.Instance != null && KeypadMinigameController.Instance.IsActive)
        {
            KeypadMinigameController.Instance.ForceExit();
        }

        if (DialogueSystem.Instance == null)
        {
            Debug.LogError("[GameFlowManager] DialogueSystem이 없어 엔딩 CSV를 재생할 수 없습니다.");
            return;
        }

        DialogueSystem.Instance.LoadDialogueFromCSV(csvName);
    }

    // ===== 엔딩을 다 본 뒤 =====
    // 엔딩 대본의 마지막 줄을 넘기면 여기로 온다 (DialogueSystem.ShowChoices - 예전 대본처럼
    // 끝에 [END] 선택지가 남아 있으면 그 버튼을 눌렀을 때도 온다).
    //
    // 여기는 두 번 불린다.
    //   1) 대본이 끝났을 때      -> 엔딩 안내 두 줄을 아래 대화창에 띄운다 (전용 창 없음)
    //        트루엔딩 : "내가 해야만 하는 일"
    //        [The End]
    //   2) 그 줄을 한 번 더 넘겼을 때 -> 진행 상태를 정리하고 타이틀로 돌아간다
    //
    // (예전에는 1)에서 화면을 통째로 덮는 엔딩 카드 창을 띄웠다. 지금은 안내도 평소 대사와
    //  같은 대화창에 나온다 - EndingNames.cs / DialogueSystem.AppendEndingNotice 참고)
    private bool finishing;
    private bool noticeShown;

    public void FinishEnding()
    {
        if (finishing) return;   // 타이틀로 돌아가는 중에 또 불려도 한 번만

        // ----- 1) 엔딩 안내를 대화창에 띄운다 -----
        if (!noticeShown)
        {
            noticeShown = true;
            if (DialogueSystem.Instance != null &&
                DialogueSystem.Instance.AppendEndingNotice(EndingNames.NoticeText(CurrentEnding)))
            {
                return;   // 플레이어가 이 줄을 넘기면 다시 여기로 온다
            }
            // 대화창에 띄우지 못했으면(대본이 없는 상태 등) 그냥 타이틀로 넘어간다.
            Debug.LogWarning("[GameFlowManager] 엔딩 안내를 대화창에 띄우지 못해 곧바로 타이틀로 돌아갑니다.");
        }

        // ----- 2) 타이틀로 -----
        finishing = true;
        if (UIManager.Instance != null) UIManager.Instance.CloseAllPanels();
        ReturnToTitle();
    }

    private void ReturnToTitle()
    {
        Debug.Log($"[GameFlowManager] '{CurrentEnding}' 엔딩을 마쳤습니다. 타이틀로 돌아갑니다.");
        finishing = false;
        noticeShown = false;

        // 다음 플레이를 위해 진행 상태를 전부 비운다.
        // 이걸 안 하면 타이틀에서 새 게임을 눌러도 방금 엔딩을 본 지점부터 시작해 버린다.
        ResetForNewGame();

        if (SavePointManager.Instance != null) SavePointManager.Instance.ResetForNewGame();
        if (InventoryManager.Instance != null) InventoryManager.Instance.ClearAll();
        if (SaveManager.Instance != null) SaveManager.Instance.SetActiveSave(null);
        if (UIManager.Instance != null) UIManager.Instance.CloseAllPanels();

        UnityEngine.SceneManagement.SceneManager.LoadScene(titleSceneName);
    }

    [Header("엔딩을 다 본 뒤 돌아갈 씬")]
    public string titleSceneName = "Title";

    // 새 게임을 시작할 때 엔딩 상태를 초기화한다.
    public void ResetForNewGame()
    {
        endingStarted = false;
        noticeShown = false;
        CurrentEnding = EndingType.None;

        // "자료를 다 본 뒤의 한 줄"(ItemData.csv의 AfterViewLine)은 아이템당 한 번만 뜨는데,
        // 그 기록은 게임을 끄지 않으면 남아 있다. 새로 시작하면 다시 뜨도록 여기서 잊는다.
        if (DocumentViewerController.Instance != null)
        {
            DocumentViewerController.Instance.ForgetAfterViewLines();
        }
    }
}
