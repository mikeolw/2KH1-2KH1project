using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// =====================================================================================
// 화살표 순서 입력 미니게임 (#04 이불장)
// =====================================================================================
// ===== 어떤 게임인가 =====
// 화면 가운데에 화살표 여러 개가 한 줄로 **한꺼번에** 떠 있다. 플레이어는 왼쪽부터
// 순서대로 그 방향의 방향키를 누른다. 이런 줄을 **세 번** 연달아 통과해야 성공이고,
// 한 줄마다 **제한 시간**이 있다.
//
//      ▬▬▬▬▬▬▬▬▬▬▬▬▬▬         <- 남은 시간 막대 (줄어든다)
//
//      ←  ↑  ↑  →  ↓          <- 이번 줄. 처음부터 다 보인다
//      ^^
//      지금 눌러야 할 것(밝게 + 테두리)
//
//            0 / 5             <- 이번 줄에서 몇 개 맞혔는지
//            ■ □ □             <- 세 줄 중 지금 몇 번째 줄인지
//
//   - 맞는 방향키를 누르면   -> 그 화살표가 꺼지고 다음 화살표로 넘어간다
//   - 한 줄을 다 맞히면      -> 다음 줄이 새 방향으로 다시 뜨고 시간도 다시 찬다
//   - 다른 방향키를 누르면   -> 틀린 것으로 친다
//   - 시간이 다 되면         -> 그 자리에서 실패
// 틀린 횟수가 allowedMisses를 넘으면 실패(onFail)다. 세 줄을 다 통과하면 성공(onSuccess).
//
// ===== 제한 시간은 왜 첫 줄만 더 긴가 =====
// 첫 줄은 화면이 막 떴을 때라 플레이어가 "아, 화살표를 순서대로 누르는 거구나"를 읽는
// 시간이 필요하다. 그래서 첫 줄만 firstRoundSeconds(3.5초)를 주고, 규칙을 이미 아는
// 둘째·셋째 줄은 roundSeconds(2.5초)로 조인다. 줄이 바뀐 직후에는 roundReadySeconds
// 동안 시계가 멈춰 있어서, 새 화살표를 눈으로 훑을 틈이 생긴다(그동안 눌러도 된다 -
// 빨리 누르는 사람이 손해를 보면 안 되니까).
//
// ===== 왜 이렇게 바꿨나 =====
// 예전에는 노드가 하나씩 나타나고 접근원이 줄어드는 것을 기다렸다가 박자에 맞춰 누르는
// 방식이었다. 그 방식은 특정 리듬게임의 생김새를 그대로 떠올리게 해서, 보는 사람이
// "어디서 본 것"으로 읽을 여지가 있었다. 화살표를 한꺼번에 보여주고 순서대로 입력하는
// 방식은 수많은 게임이 쓰는 아주 흔한 형식이라 그런 부담이 없다.
//
// ===== TimingClickMinigameController와 뭐가 다른가 =====
// 그쪽은 트랙 위를 지나가는 커서를 한 번만 맞히는 단발 게임이다(자료실 문). 이쪽은
// 여러 번 연달아 정확히 입력해야 하는 게임이라 성격이 다르다. 쓰는 자리도 다르므로
// 서로 건드리지 않고 따로 둔다.
//
// ===== 왜 그림 파일 없이 코드로 그리나 =====
// 화살표는 서사가 담긴 CG가 아니라 조작을 표시하는 UI 부품이다. 매번 똑같은 모양이면
// 되므로 Resources에 그림을 새로 그려 넣지 않고 코드로 만든다(MinigameTheme.ArrowSprite).
// 팀원이 그림을 준비하지 않아도 바로 돈다. TimingClickMinigameController와 같은 방침이다.
//
// ===== 씬 배치 =====
// 인스펙터에 아무것도 연결하지 않아도 된다. 씬에 없으면 GameBootstrap이 자동으로
// 만들어 주고, 스스로 Canvas를 찾아 UI를 만든다.
//
// ===== 어디서 부르나 =====
// 시나리오 CSV에서 부른다. LineType=Minigame 행에 MinigameNotes(한 줄에 띄울 화살표
// 개수)를 적으면 DialogueSystem이 이 미니게임을 띄운다. 실패하면 그 행의 TargetEnding으로
// 간다.
//   LineType      = Minigame
//   MinigameLabel = (미션 카드 문구는 쓰지 않는다 - 이 게임은 바로 시작한다)
//   MinigameNotes = 5
//   TargetEnding  = Bad_I
// 코드에서 직접 부를 수도 있다: StartGame(한줄당화살표수, onSuccess, onFail).
//
// ===== 난이도를 조절하려면 =====
// 아래 [Header("난이도 조절")] 값을 인스펙터에서 바꾼다(씬에 이 컴포넌트를 직접 하나
// 만들어 두면 그 값이 자동 생성보다 우선한다 - 다른 매니저들과 같은 방식).
//   roundCount         : 몇 줄을 통과해야 하는지. 기본 3줄.
//   firstRoundSeconds  : 첫 줄 제한 시간.
//   roundSeconds       : 둘째 줄부터의 제한 시간.
//   roundReadySeconds  : 줄이 바뀐 뒤 시계가 멈춰 있는 시간.
//   allowedMisses      : 몇 번까지 틀려도 봐줄지(세 줄을 통틀어서). 0이면 한 번도 안 된다.
//   한 줄의 화살표 개수는 CSV의 MinigameNotes 칸으로 조절한다. 많을수록 어렵다.
public class RhythmMinigameController : MonoBehaviour
{
    public static RhythmMinigameController Instance;

    [Header("자동 생성 시 사용할 캔버스 (비워두면 씬에서 찾는다)")]
    public Canvas targetCanvas;

    [Header("난이도 조절")]
    [Tooltip("몇 줄을 연달아 통과해야 하는지.")]
    public int roundCount = 3;
    [Tooltip("첫 줄의 제한 시간(초). 규칙을 읽을 시간이 필요해서 뒤 줄보다 길게 준다.")]
    public float firstRoundSeconds = 3.5f;
    [Tooltip("둘째 줄부터의 제한 시간(초).")]
    public float roundSeconds = 2.5f;
    [Tooltip("줄이 바뀐 직후 시계가 멈춰 있는 시간(초). 새 화살표를 훑을 틈이다. 이때도 입력은 받는다.")]
    public float roundReadySeconds = 0.35f;
    [Tooltip("몇 번까지 틀려도 봐줄지(세 줄을 통틀어서). 0이면 한 번만 틀려도 실패한다.")]
    public int allowedMisses = 0;

    [Header("모양")]
    [Tooltip("화살표 한 개의 크기(1440x1080 기준 단위).")]
    public float arrowSize = 96f;
    [Tooltip("화살표 사이의 간격.")]
    public float arrowGap = 36f;
    [Tooltip("남은 시간 막대의 가로 길이.")]
    public float timerWidth = 720f;
    [Tooltip("남은 시간 막대의 두께.")]
    public float timerThickness = 10f;

    [Header("색상")]
    // 검정 테마 (MinigameTheme).
    public Color waitingColor = MinigameTheme.TextDim;    // 아직 차례가 안 온 화살표
    public Color currentColor = MinigameTheme.TextBright; // 지금 눌러야 하는 화살표
    public Color hitColor = MinigameTheme.Ok;
    public Color missColor = MinigameTheme.Danger;

    // 화살표를 한 줄에 몇 개까지 놓을 수 있는지. 이보다 많이 요청하면 잘라 쓴다
    // (더 많으면 1440 폭을 넘어 화면 밖으로 나간다).
    private const int MaxArrows = 8;

    // 줄 표시 점을 몇 개까지 만들어 둘지. roundCount를 인스펙터에서 늘려도 이 수까지만
    // 점으로 보여준다(점이 너무 많으면 오히려 안 읽힌다).
    private const int MaxRounds = 6;

    // 남은 시간이 이 비율 아래로 내려가면 막대가 빨개진다.
    private const float TimerDangerRatio = 0.3f;

    // 네 방향. 화살표 그림은 "위"로 그려져 있으므로 각도만 다르게 돌려 쓴다
    // (MinigameTheme.ArrowSprite 참고). z 회전은 반시계가 양수다.
    private enum Dir { Up, Right, Down, Left }

    private static float AngleOf(Dir d)
    {
        switch (d)
        {
            case Dir.Right: return -90f;
            case Dir.Down: return 180f;
            case Dir.Left: return 90f;
            default: return 0f;
        }
    }

    // 그 방향키가 이번 프레임에 눌렸는가. 방향키와 WASD를 모두 받는다
    // (키보드 오른쪽 방향키에 손이 안 가는 사람도 있다).
    private static bool PressedThisFrame(Dir d)
    {
        switch (d)
        {
            case Dir.Up: return Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W);
            case Dir.Right: return Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
            case Dir.Down: return Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);
            default: return Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
        }
    }

    // 화살표 한 개가 쓰는 부품 묶음. 미리 만들어 두고 켜고 끄며 다시 쓴다.
    private class Arrow
    {
        public GameObject root;
        public RectTransform rect;
        public Image image;
        public Image[] border;    // 지금 차례인 것만 테두리를 보여준다
        public Dir dir;
    }

    private GameObject root;
    private Arrow[] arrows;
    private TMP_Text progressText;

    // 남은 시간 막대. fillRect의 가로 길이를 줄여서 표현한다(피벗이 왼쪽이라 왼쪽 끝에
    // 붙은 채로 줄어든다).
    private Image timerFill;
    private RectTransform timerFillRect;

    // 몇 번째 줄인지 알려 주는 점들.
    private Image[] roundPips;

    private int arrowsPerRound;   // 한 줄에 띄울 화살표 개수(CSV의 MinigameNotes)
    private int activeCount;      // 이번 줄에 실제로 쓰는 화살표 개수
    private int roundIndex;       // 지금 몇 번째 줄인지 (0부터)
    private int cursor;           // 이번 줄에서 지금 눌러야 하는 화살표 번호 (0부터)
    private int missCount;
    private bool running;
    private bool resolved;

    // 이번 줄의 제한 시간과, 시계가 다 되는 시각(둘 다 unscaled).
    private float roundDuration;
    private float roundEndTime;
    // 이 시각까지는 시계가 멈춰 있다(줄이 막 바뀐 직후). 입력은 그동안에도 받는다.
    private float readyUntil;

    // 틀렸을 때 빨갛게 번쩍이는 연출이 끝나는 시각. 0이면 번쩍이는 중이 아니다.
    private float missFlashUntil;

    private Action onSuccess;
    private Action onFail;

    // 지금 미니게임이 떠 있는지. 엔딩이 갑자기 끼어들 때(ForceExit) 참고한다.
    public bool IsActive => root != null && root.activeSelf;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }
    }

    // ===== 미니게임 시작 =====
    //   arrowCount : 한 줄에 띄울 화살표 개수. 0 이하면 5개로 둔다.
    public void StartGame(int arrowCount, Action onSuccessCallback, Action onFailCallback)
    {
        if (!EnsureUI())
        {
            // UI를 못 만들면(씬에 Canvas가 없는 등) 미니게임으로 진행을 막는 것보다
            // 그냥 통과시키는 쪽이 안전하다 - TimingClickMinigameController와 같은 방침.
            Debug.LogError("[RhythmMinigameController] UI를 만들지 못해 미니게임을 시작할 수 없습니다. 곧바로 성공 처리합니다.");
            onSuccessCallback?.Invoke();
            return;
        }

        onSuccess = onSuccessCallback;
        onFail = onFailCallback;

        arrowsPerRound = Mathf.Clamp(arrowCount <= 0 ? 5 : arrowCount, 1, MaxArrows);
        roundIndex = 0;
        missCount = 0;
        missFlashUntil = 0f;
        resolved = false;
        running = true;

        BeginRound();
        root.SetActive(true);
    }

    // ===== 한 줄 시작 =====
    // 방향을 새로 뽑고, 자리를 다시 잡고, 시계를 다시 채운다. 첫 줄과 그 뒤 줄의
    // 제한 시간이 다르다는 점만 빼면 매 줄 하는 일이 같다.
    private void BeginRound()
    {
        activeCount = arrowsPerRound;
        cursor = 0;
        missFlashUntil = 0f;

        // 이번 줄의 방향을 새로 뽑는다. 같은 방향이 세 번 연달아 나오면 외우기만 하는
        // 문제가 되므로 두 번까지만 허용한다.
        for (int i = 0; i < activeCount; i++)
        {
            Dir d;
            int guard = 0;
            do
            {
                d = (Dir)UnityEngine.Random.Range(0, 4);
                guard++;
            }
            while (guard < 20 && i >= 2 && arrows[i - 1].dir == d && arrows[i - 2].dir == d);
            arrows[i].dir = d;
        }

        LayoutArrows();

        for (int i = 0; i < arrows.Length; i++)
        {
            var a = arrows[i];
            bool used = i < activeCount;
            a.root.SetActive(used);
            if (!used) continue;

            a.image.rectTransform.localEulerAngles = new Vector3(0f, 0f, AngleOf(a.dir));
        }

        // 시계. readyUntil까지는 멈춰 있고, 그 뒤부터 roundDuration 동안 줄어든다.
        roundDuration = Mathf.Max(0.2f, roundIndex == 0 ? firstRoundSeconds : roundSeconds);
        readyUntil = Time.unscaledTime + Mathf.Max(0f, roundReadySeconds);
        roundEndTime = readyUntil + roundDuration;

        RefreshArrowVisuals();
        RefreshRoundPips();
        UpdateTimerBar(1f);
        UpdateProgress();
    }

    // 화살표를 가운데 기준으로 한 줄에 고르게 늘어놓는다. 개수가 판마다 다르므로
    // 줄을 시작할 때 매번 다시 계산한다.
    private void LayoutArrows()
    {
        float step = arrowSize + arrowGap;
        float totalWidth = step * activeCount - arrowGap;
        float left = -totalWidth * 0.5f + arrowSize * 0.5f;

        for (int i = 0; i < activeCount; i++)
        {
            arrows[i].rect.anchoredPosition = new Vector2(left + step * i, 0f);
        }
    }

    private void Update()
    {
        if (!running || resolved) return;

        float now = Time.unscaledTime;

        // ----- 시계 -----
        // readyUntil 전에는 막대를 가득 채운 채로 둔다(아직 안 샌다).
        if (now < readyUntil)
        {
            UpdateTimerBar(1f);
        }
        else
        {
            float remain = roundEndTime - now;
            if (remain <= 0f)
            {
                UpdateTimerBar(0f);
                Fail();
                return;
            }
            UpdateTimerBar(remain / roundDuration);
        }

        // 틀린 직후의 번쩍임이 끝나면 색을 되돌린다.
        if (missFlashUntil > 0f && now >= missFlashUntil)
        {
            missFlashUntil = 0f;
            RefreshArrowVisuals();
        }

        if (cursor >= activeCount) return;

        // 눌린 방향을 찾는다. 지금 차례의 방향과 같으면 맞힌 것, 다르면 틀린 것이다.
        // (아무 방향키도 안 눌렸으면 아무 일도 없다 - 기다리는 것 자체는 벌점이 아니다)
        for (int k = 0; k < 4; k++)
        {
            Dir pressed = (Dir)k;
            if (!PressedThisFrame(pressed)) continue;

            if (pressed == arrows[cursor].dir) Hit();
            else Miss();
            return;   // 한 프레임에 한 번만 판정한다
        }
    }

    private void Hit()
    {
        arrows[cursor].image.color = hitColor;
        SetBorderVisible(arrows[cursor], false);
        cursor++;
        UpdateProgress();

        // 이번 줄을 다 맞혔다. 다음 줄로 넘어가거나, 마지막 줄이었으면 성공이다.
        if (cursor >= activeCount)
        {
            roundIndex++;
            if (roundIndex >= Mathf.Max(1, roundCount))
            {
                Success();
                return;
            }
            BeginRound();
            return;
        }
        RefreshArrowVisuals();
    }

    private void Miss()
    {
        missCount++;
        UpdateProgress();

        // 봐주기로 한 횟수를 넘겼으면 그 자리에서 끝낸다.
        if (missCount > Mathf.Max(0, allowedMisses))
        {
            arrows[cursor].image.color = missColor;
            Fail();
            return;
        }

        // 아직 기회가 남았으면 잠깐 빨갛게 번쩍이고 같은 자리에서 다시 받는다.
        // (시계는 멈추지 않는다 - 틀리면 그만큼 시간을 잃는 것이 벌이다)
        arrows[cursor].image.color = missColor;
        missFlashUntil = Time.unscaledTime + 0.18f;
    }

    // 지금 차례인 것만 밝게 + 테두리, 아직 안 온 것은 흐리게, 이미 맞힌 것은 그대로 둔다.
    private void RefreshArrowVisuals()
    {
        for (int i = 0; i < activeCount; i++)
        {
            var a = arrows[i];
            if (i < cursor)
            {
                a.image.color = hitColor;
                SetBorderVisible(a, false);
            }
            else if (i == cursor)
            {
                a.image.color = currentColor;
                SetBorderVisible(a, true);
            }
            else
            {
                a.image.color = waitingColor;
                SetBorderVisible(a, false);
            }
        }
    }

    private static void SetBorderVisible(Arrow a, bool on)
    {
        if (a.border == null) return;
        foreach (var edge in a.border)
        {
            if (edge != null) edge.enabled = on;
        }
    }

    // 지나온 줄은 꽉 찬 점, 지금 줄은 밝은 점, 남은 줄은 흐린 점.
    // roundCount보다 많이 만들어 둔 점은 꺼 둔다.
    private void RefreshRoundPips()
    {
        if (roundPips == null) return;
        int total = Mathf.Clamp(roundCount, 1, MaxRounds);

        for (int i = 0; i < roundPips.Length; i++)
        {
            var pip = roundPips[i];
            if (pip == null) continue;

            bool used = i < total;
            pip.gameObject.SetActive(used);
            if (!used) continue;

            if (i < roundIndex) pip.color = hitColor;
            else if (i == roundIndex) pip.color = MinigameTheme.TextBright;
            else pip.color = MinigameTheme.TextDim;
        }
    }

    // ratio: 1이면 가득, 0이면 비어 있음.
    private void UpdateTimerBar(float ratio)
    {
        if (timerFillRect == null) return;
        ratio = Mathf.Clamp01(ratio);
        timerFillRect.sizeDelta = new Vector2(timerWidth * ratio, timerThickness);
        if (timerFill != null)
        {
            timerFill.color = ratio <= TimerDangerRatio ? missColor : MinigameTheme.Accent;
        }
    }

    private void UpdateProgress()
    {
        if (progressText == null) return;
        progressText.text = cursor + " / " + activeCount;
        progressText.color = missCount > 0 ? missColor : MinigameTheme.Text;
    }

    private void Success()
    {
        if (resolved) return;
        resolved = true;
        running = false;
        if (root != null) root.SetActive(false);
        onSuccess?.Invoke();
    }

    private void Fail()
    {
        if (resolved) return;
        resolved = true;
        running = false;
        if (root != null) root.SetActive(false);
        onFail?.Invoke();
    }

    // ===== 엔딩이 미니게임 도중에 갑자기 끼어들 때 =====
    // TimingClickMinigameController.ForceExit()과 같은 이유/방식. onSuccess/onFail을
    // 부르지 않고 화면만 치운다 - 이미 다른 경로로 엔딩이 확정된 상황이기 때문이다.
    public void ForceExit()
    {
        if (resolved) return;
        resolved = true;
        running = false;
        if (root != null) root.SetActive(false);
        onSuccess = null;
        onFail = null;
    }

    // ---------------------------------------------------------------------------------
    // UI 생성 (코드로 직접 - TimingClickMinigameController.EnsureUI()와 같은 방식)
    // ---------------------------------------------------------------------------------
    private bool EnsureUI()
    {
        if (root != null) return true;

        if (targetCanvas == null) targetCanvas = UILayers.RootCanvas();
        if (targetCanvas == null)
        {
            Debug.LogError("[RhythmMinigameController] 씬에 Canvas가 없어 UI를 만들 수 없습니다.");
            return false;
        }

        // 화면 전체를 덮는 반투명 배경. 이 게임은 방향키로만 조작하므로 클릭은 받지 않는다
        // (잘못 눌러 대사가 넘어가는 것은 DialogueSystem.IsBlockedByOtherUI가 막아 준다).
        root = new GameObject("ArrowSequenceMinigame", typeof(RectTransform), typeof(Image));
        root.transform.SetParent(targetCanvas.transform, false);
        MinigameTheme.Stretch(root.GetComponent<RectTransform>());
        root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.8f);
        ModalStack.MarkNotWindow(root, "화살표 순서 미니게임. 게임 단계라 창이 아니다.");

        // ----- 남은 시간 막대 (화살표 위) -----
        // 글자로 "2.5초 남음"이라고 쓰지 않고 막대로만 보여준다. 눈이 화살표에 붙어
        // 있어야 하는 게임이라, 읽어야 하는 것이 늘면 그만큼 손해이기 때문이다.
        var timerBack = MinigameTheme.AddImage(root.transform, "TimerBack", MinigameTheme.Well);
        MinigameTheme.Center(timerBack.rectTransform, new Vector2(timerWidth, timerThickness),
                             new Vector2(0f, 140f));

        timerFill = MinigameTheme.AddImage(root.transform, "TimerFill", MinigameTheme.Accent);
        timerFillRect = timerFill.rectTransform;
        // 피벗을 왼쪽 가운데에 두면 길이를 줄여도 왼쪽 끝에 붙은 채로 줄어든다.
        timerFillRect.anchorMin = timerFillRect.anchorMax = new Vector2(0.5f, 0.5f);
        timerFillRect.pivot = new Vector2(0f, 0.5f);
        timerFillRect.sizeDelta = new Vector2(timerWidth, timerThickness);
        timerFillRect.anchoredPosition = new Vector2(-timerWidth * 0.5f, 140f);

        // ----- 진행 상황 (화살표 아래) -----
        // 이번 줄에서 몇 개 맞혔는지만 적는다. 머리글과 조작 안내는 두지 않는다 -
        // 화면에 글자가 적을수록 화살표에 집중하기 쉽다.
        progressText = MinigameTheme.AddText(root.transform, "Progress", 28, MinigameTheme.Text);
        MinigameTheme.Center(progressText.rectTransform, new Vector2(300f, 36f), new Vector2(0f, -200f));
        progressText.fontStyle = FontStyles.Bold;

        // ----- 줄 표시 점 (진행 상황 아래) -----
        // 세 줄 중 지금 몇 번째인지. 네모 점 세 개면 숫자를 읽지 않아도 알 수 있다.
        const float PipSize = 16f;
        const float PipGap = 14f;
        roundPips = new Image[MaxRounds];
        for (int i = 0; i < roundPips.Length; i++)
        {
            var pip = MinigameTheme.AddImage(root.transform, "RoundPip" + (i + 1), MinigameTheme.TextDim);
            roundPips[i] = pip;
        }
        LayoutRoundPips(PipSize, PipGap);

        // ----- 화살표 -----
        // 최대 개수만큼 미리 만들어 두고 켜고 끄며 다시 쓴다
        // (누를 때마다 GameObject를 새로 만들면 입력 도중에 끊길 수 있다).
        arrows = new Arrow[MaxArrows];
        for (int i = 0; i < arrows.Length; i++) arrows[i] = CreateArrow(i);

        root.SetActive(false);
        return true;
    }

    // 줄 표시 점을 가운데 기준으로 늘어놓는다. roundCount가 바뀌어도 가운데에 오도록
    // 실제로 쓰는 개수(total)만 가지고 폭을 잰다.
    private void LayoutRoundPips(float pipSize, float pipGap)
    {
        int total = Mathf.Clamp(roundCount, 1, MaxRounds);
        float step = pipSize + pipGap;
        float totalWidth = step * total - pipGap;
        float left = -totalWidth * 0.5f + pipSize * 0.5f;

        for (int i = 0; i < roundPips.Length; i++)
        {
            bool used = i < total;
            roundPips[i].gameObject.SetActive(used);
            if (!used) continue;
            MinigameTheme.Center(roundPips[i].rectTransform, new Vector2(pipSize, pipSize),
                                 new Vector2(left + step * i, -248f));
        }
    }

    private Arrow CreateArrow(int index)
    {
        var a = new Arrow();

        a.root = new GameObject("Arrow" + (index + 1), typeof(RectTransform));
        a.root.transform.SetParent(root.transform, false);
        a.rect = MinigameTheme.Center((RectTransform)a.root.transform,
                                      new Vector2(arrowSize, arrowSize), Vector2.zero);

        // 지금 차례임을 알리는 네모 테두리. 평소에는 꺼 두었다가 차례가 오면 켠다.
        a.border = MinigameTheme.AddBorder(a.rect, MinigameTheme.Accent);
        SetBorderVisible(a, false);

        // 화살표 그림. 돌려서 네 방향을 만들므로 테두리와 따로 둔다
        // (테두리까지 같이 돌아가면 네모가 마름모가 된다).
        a.image = MinigameTheme.AddImage(a.root.transform, "Glyph", waitingColor);
        a.image.sprite = MinigameTheme.ArrowSprite();
        MinigameTheme.Center(a.image.rectTransform,
                             new Vector2(arrowSize * 0.62f, arrowSize * 0.62f), Vector2.zero);

        a.root.SetActive(false);
        return a;
    }
}
