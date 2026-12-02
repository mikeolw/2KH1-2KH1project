using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// =====================================================================================
// 타이밍 클릭 미니게임 (자료실 문 잠입에서 사용)
// =====================================================================================
// ===== 어떤 게임인가 =====
// 화면 가운데에 가로로 긴 트랙(가는 선)이 뜨고, 그 위 어딘가에 "성공 구간"인 밝고 굵은
// 토막이 표시된다. 도트로 그린 마우스 커서가 트랙 왼쪽 끝에서 출발해 오른쪽으로 미끄러진다.
// 커서 끝이 성공 구간 위에 있을 때(=구간에 들어와 있을 때) 그 토막이 밝아지고 아래
// 글자가 "지금!"으로 바뀐다.
//
//      ├───────────▓▓▓▓───────────┤
//                ↖              <- 커서가 왼쪽에서 오른쪽으로
//
//   - 커서가 성공 구간 안에 있을 때 클릭 -> 성공 (onSuccess)
//   - 구간에 닿기 전에 미리 클릭        -> 실패 (onFail)
//   - 클릭하지 않고 구간을 지나쳐버림   -> 실패 (onFail)
//
// ===== 왜 원에서 직선으로 바꿨나 =====
// 예전에는 원 위를 도는 바늘이 성공 구간(원호)을 지날 때 누르는 방식이었다. 그 생김새는
// 특정 게임의 기능을 그대로 떠올리게 해서, 보는 사람이 "어디서 본 것"으로 읽을 여지가
// 있었다. 가로 트랙 위를 지나가는 표시를 맞히는 형식은 훨씬 오래되고 흔한 형식이라
// 그런 부담이 없다. 판정 규칙과 난이도는 예전 그대로다(아래 기본값 설명 참고).
//
// ===== 왜 그림 파일 없이 코드로 그리나 =====
// 이 트랙/커서/구간은 서사가 담긴 CG가 아니라 미니게임 조작을 표시하는 UI 부품이다.
// IllustLoader로 불러오는 배경/오브젝트 그림과 달리 매번 똑같은 모양이면 되므로,
// Resources 폴더에 그림 파일을 새로 그려 넣을 필요 없이 코드로 직접 그려서 쓴다
// (MinigameTheme.CursorSprite 참고). 팀원이 그림을 준비하지 않아도 바로 동작한다.
//
// ===== 씬 배치 =====
// TimeAttackController와 같은 방식이다. 인스펙터에서 아무것도 연결하지 않아도 되고,
// GameBootstrap이 씬에 없으면 자동으로 만들어준다. 스스로 Canvas를 찾아 UI를 만든다.
//
// ===== 난이도를 조절하려면 =====
// 아래 [Header("난이도 조절")] 밑의 세 값을 인스펙터에서 바꾸면 된다(씬에 이 컴포넌트를
// 직접 하나 만들어 배치하면 그 값이 자동 생성보다 우선한다 - 다른 매니저들과 같은 방식).
//   travelDurationSeconds : 커서가 트랙을 끝에서 끝까지 지나는 데 걸리는 시간. 짧을수록 어렵다.
//   zoneWidthRatio        : 성공 구간의 폭(트랙 전체를 1로 본 비율). 클수록 쉽다.
//   zoneStartRatio        : 성공 구간이 시작하는 위치(왼쪽 끝 0, 오른쪽 끝 1).
// 기본값은 예전 원형일 때와 같은 난이도다 (한 바퀴 2.2초 / 폭 40도 = 11% / 시작 33% 지점).
//
// ===== 다른 곳에서도 이 미니게임을 쓰려면 =====
// StartGame(onSuccess, onFail)만 호출하면 된다 (MinigameController.StartMinigame과
// 같은 콜백 방식). 지금은 자료실 문(InvestigationController의 자료실 문 처리 부분)
// 한 곳에서만 쓰지만, 똑같은 "타이밍에 맞춰 클릭" 방식이 필요한 곳이 또 생기면
// 그대로 재사용하면 된다.
public class TimingClickMinigameController : MonoBehaviour
{
    public static TimingClickMinigameController Instance;

    [Header("자동 생성 시 사용할 캔버스 (비워두면 씬에서 찾는다)")]
    public Canvas targetCanvas;

    [Header("난이도 조절")]
    [Tooltip("커서가 트랙을 끝에서 끝까지 지나는 데 걸리는 시간(초). 짧을수록 어렵다.")]
    public float travelDurationSeconds = 2.2f;
    [Tooltip("성공 구간의 폭. 트랙 전체를 1로 본 비율이다. 클수록 쉽다.")]
    public float zoneWidthRatio = 0.11f;
    [Tooltip("성공 구간이 시작하는 위치. 트랙 왼쪽 끝이 0, 오른쪽 끝이 1이다.")]
    public float zoneStartRatio = 0.33f;

    [Header("모양")]
    [Tooltip("트랙의 가로 길이(1440x1080 기준 단위).")]
    public float trackWidth = 720f;
    [Tooltip("트랙 선의 두께.")]
    public float trackThickness = 6f;
    [Tooltip("성공 구간 토막의 두께. 트랙보다 굵어야 눈에 띈다.")]
    public float zoneThickness = 22f;
    [Tooltip("도트 마우스 커서의 크기.")]
    public float cursorSize = 56f;

    [Header("색상")]
    // 검정 테마 (MinigameTheme). 성공 구간은 커서가 들어오면 밝게 켜지고, 아래 글자가 "지금!"으로 바뀐다.
    public Color trackColor = MinigameTheme.Line;
    public Color zoneColor = MinigameTheme.Accent;
    public Color zoneHitColor = MinigameTheme.TextBright;
    public Color cursorColor = MinigameTheme.TextBright;
    public Color clickTextNormalColor = MinigameTheme.TextDim;
    public Color clickTextHitColor = MinigameTheme.TextBright;

    private const string IdleText = "클릭";
    private const string HitText = "지금!";

    // 지금 미니게임 패널이 떠 있는지. GameFlowManager.TriggerEnding()이 엔딩 도중 갑자기
    // 끼어들 때(ForceExit) 이 값을 보고 정리할 게 있는지 판단한다.
    public bool IsActive => root != null && root.activeSelf;

    private GameObject root;
    private RectTransform cursor;
    private Image cursorImage;
    private RectTransform zoneRect;
    private Image zoneImage;
    private TMP_Text clickText;

    private bool running;
    private bool resolved;
    private float elapsed;

    // 성공 구간의 양 끝을 "진행 비율"(0~1)로 들고 있는다. 커서의 진행 비율이 이 사이에
    // 있으면 구간 안이다. 화면 좌표가 아니라 비율로 비교하므로 트랙 길이를 바꿔도
    // 판정이 그대로 유지된다.
    private float zoneStart;
    private float zoneEnd;

    private Action onSuccess;
    private Action onFail;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }
    }

    // InvestigationController 등에서 미니게임을 시작할 때 부른다.
    public void StartGame(Action onSuccessCallback, Action onFailCallback)
    {
        if (!EnsureUI())
        {
            // UI를 못 만들면(씬에 Canvas가 없는 등) 미니게임으로 막아버리는 것보다,
            // 그냥 통과시키는 쪽이 안전하다 - TimeAttackController.EnsureTimerUI()와 같은 방침.
            Debug.LogError("[TimingClickMinigameController] UI를 만들지 못해 미니게임을 시작할 수 없습니다. 곧바로 성공 처리합니다.");
            onSuccessCallback?.Invoke();
            return;
        }

        onSuccess = onSuccessCallback;
        onFail = onFailCallback;
        resolved = false;
        running = true;
        elapsed = 0f;

        // 성공 구간의 위치와 폭을 정한다. 트랙 밖으로 나가지 않게 가둔다.
        float width = Mathf.Clamp(zoneWidthRatio, 0.02f, 1f);
        zoneStart = Mathf.Clamp(zoneStartRatio, 0f, 1f - width);
        zoneEnd = zoneStart + width;

        // 구간 토막을 트랙 위의 그 자리에 놓는다. 트랙 왼쪽 끝이 -trackWidth/2 이다.
        float left = -trackWidth * 0.5f;
        zoneRect.sizeDelta = new Vector2(trackWidth * width, zoneThickness);
        zoneRect.anchoredPosition = new Vector2(left + trackWidth * (zoneStart + width * 0.5f), 0f);
        zoneImage.color = zoneColor;

        clickText.text = IdleText;
        clickText.color = clickTextNormalColor;

        // 커서를 트랙 왼쪽 끝에 놓고 시작한다.
        cursor.anchoredPosition = new Vector2(left, 0f);
        cursorImage.color = cursorColor;

        root.SetActive(true);
    }

    private void Update()
    {
        if (!running || resolved) return;

        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, travelDurationSeconds));

        // 커서를 트랙 위 t 지점으로 옮긴다 (왼쪽 끝 0, 오른쪽 끝 1).
        float left = -trackWidth * 0.5f;
        cursor.anchoredPosition = new Vector2(left + trackWidth * t, 0f);

        bool inZone = t >= zoneStart && t <= zoneEnd;
        clickText.color = inZone ? clickTextHitColor : clickTextNormalColor;
        clickText.text = inZone ? HitText : IdleText;
        clickText.fontSize = inZone ? 44f : 30f;
        zoneImage.color = inZone ? zoneHitColor : zoneColor;

        // 클릭 없이 구간을 완전히 지나쳐버리거나(가장 흔한 실패), 트랙 끝까지 갔는데도
        // 정리가 안 됐으면(구간이 아주 끝부분에 있는 경우의 안전장치) 실패 처리한다.
        if (t > zoneEnd || t >= 1f)
        {
            Fail();
        }
    }

    // 화면 아무 곳이나 누르면 호출된다 (root 전체를 덮는 버튼의 OnClick).
    private void OnScreenClicked()
    {
        if (!running || resolved) return;

        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, travelDurationSeconds));
        if (t >= zoneStart && t <= zoneEnd) Success();
        else Fail();
    }

    private void Success()
    {
        if (resolved) return;
        resolved = true;
        running = false;
        root.SetActive(false);
        onSuccess?.Invoke();
    }

    private void Fail()
    {
        if (resolved) return;
        resolved = true;
        running = false;
        root.SetActive(false);
        onFail?.Invoke();
    }

    // ===== 엔딩이 미니게임 도중에 갑자기 끼어들 때 =====
    // MinigameController.ForceExit()과 같은 이유/방식. onSuccess/onFail을 부르지 않고
    // 패널만 치운다 - 이미 다른 경로로 엔딩이 확정된 상황이라 콜백을 또 부르면 안 된다.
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
    // UI 생성 (코드로 직접 - TimeAttackController.EnsureTimerUI()와 같은 방식)
    // ---------------------------------------------------------------------------------
    private bool EnsureUI()
    {
        if (root != null) return true;

        if (targetCanvas == null) targetCanvas = UILayers.RootCanvas();
        if (targetCanvas == null)
        {
            Debug.LogError("[TimingClickMinigameController] 씬에 Canvas가 없어 UI를 만들 수 없습니다.");
            return false;
        }

        // 화면 전체를 덮는 반투명 배경이자, 클릭을 감지하는 버튼.
        root = new GameObject("TimingClickMinigame", typeof(RectTransform), typeof(Image), typeof(Button));
        root.transform.SetParent(targetCanvas.transform, false);
        MinigameTheme.Stretch(root.GetComponent<RectTransform>());
        root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.8f);
        ModalStack.MarkNotWindow(root, "타이밍 클릭 미니게임. 게임 단계라 창이 아니다.");
        root.GetComponent<Button>().onClick.AddListener(OnScreenClicked);

        // 트랙 (가로로 긴 가는 선). 그림 없이 색만 채운 네모다.
        var track = MinigameTheme.AddImage(root.transform, "Track", trackColor);
        MinigameTheme.Center(track.rectTransform, new Vector2(trackWidth, trackThickness), Vector2.zero);

        // 트랙 양 끝의 짧은 세로 막대. 어디서 시작해 어디서 끝나는지 눈에 보이게 한다.
        float half = trackWidth * 0.5f;
        var capL = MinigameTheme.AddImage(root.transform, "CapLeft", trackColor);
        MinigameTheme.Center(capL.rectTransform, new Vector2(trackThickness, zoneThickness + 10f),
                             new Vector2(-half, 0f));
        var capR = MinigameTheme.AddImage(root.transform, "CapRight", trackColor);
        MinigameTheme.Center(capR.rectTransform, new Vector2(trackThickness, zoneThickness + 10f),
                             new Vector2(half, 0f));

        // 성공 구간 토막. 실제 위치와 폭은 StartGame()에서 매번 설정값대로 다시 넣는다.
        zoneImage = MinigameTheme.AddImage(root.transform, "Zone", zoneColor);
        zoneRect = MinigameTheme.Center(zoneImage.rectTransform,
                                        new Vector2(trackWidth * zoneWidthRatio, zoneThickness), Vector2.zero);

        // 도트 마우스 커서.
        // ===== 왜 피벗을 왼쪽 위에 두나 =====
        // 커서 그림은 왼쪽 위 끝이 "가리키는 점"이다(MinigameTheme.CursorSprite). 피벗을
        // 거기에 맞춰 두면, 이 그림의 anchoredPosition이 곧 "가리키고 있는 트랙 위의 점"이
        // 된다. 그래야 화면에서 보는 위치와 판정이 어긋나지 않는다. 몸통은 오른쪽 아래로
        // 늘어지므로 트랙 선을 가리지도 않는다.
        cursorImage = MinigameTheme.AddImage(root.transform, "Cursor", cursorColor);
        cursorImage.sprite = MinigameTheme.CursorSprite();
        cursor = cursorImage.rectTransform;
        cursor.anchorMin = cursor.anchorMax = new Vector2(0.5f, 0.5f);
        cursor.pivot = new Vector2(0.5f / 16f, 1f - 0.5f / 16f);   // 그림의 "가리키는 점"과 같은 자리
        cursor.sizeDelta = new Vector2(cursorSize, cursorSize);
        cursor.anchoredPosition = new Vector2(-half, 0f);

        // 트랙 아래 글자. 평소엔 흐린 "클릭", 커서가 성공 구간에 들어오면 크고 밝은 "지금!".
        clickText = MinigameTheme.AddText(root.transform, "ClickText", 30, clickTextNormalColor);
        MinigameTheme.Center(clickText.rectTransform, new Vector2(300f, 80f), new Vector2(0f, -120f));
        clickText.fontStyle = FontStyles.Bold;
        clickText.text = IdleText;

        // 조작 안내 한 줄. (예전에 트랙 위에 있던 "TIMING" 머리글은 다른 창들의 영문
        //  머리말을 정리하면서 같이 없앴다)
        var hint = MinigameTheme.AddText(root.transform, "Hint", 24, MinigameTheme.Text);
        MinigameTheme.Center(hint.rectTransform, new Vector2(700f, 30f), new Vector2(0f, -200f));
        hint.text = "커서가 밝은 구간에 올 때 클릭";

        root.SetActive(false);
        return true;
    }
}
