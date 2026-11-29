using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// =====================================================================================
// 리듬 미니게임 (OSU 방식 - 줄어드는 원이 딱 맞을 때 누르기)
// =====================================================================================
// ===== 어떤 게임인가 =====
// 화면에 노드(작은 원)가 하나씩 켜진다. 노드마다 그 둘레에 큰 원("접근원")이 같이 뜨고,
// 접근원이 점점 줄어들어 노드와 정확히 겹치는 순간이 그 노드의 "제 때"다.
//
//      ◎  ← 접근원이 아직 큼 (너무 이르다)        ◉  ← 딱 겹침 (지금!)
//
//   - 겹치는 순간 근처(hitWindowSeconds)에 누르면  -> 성공한 노드
//   - 그보다 일찍 누르면                          -> 놓친 노드
//   - 누르지 않고 그냥 지나가면                   -> 놓친 노드
// 놓친 횟수가 allowedMisses를 넘으면 그 자리에서 실패(onFail)다. 노드를 전부 제대로
// 누르면 성공(onSuccess).
//
// ===== TimingClickMinigameController와 뭐가 다른가 =====
// 그쪽은 "원 위를 도는 바늘"을 한 번만 맞히는 단발 게임이다(자료실 문). 이쪽은 노드가
// 여러 개 연달아 나오는 리듬 게임이라 박자를 계속 따라가야 한다. 둘은 쓰는 자리가
// 다르므로 서로 건드리지 않고 따로 둔다.
//
// ===== 왜 그림 파일 없이 코드로 원을 그리나 =====
// 노드와 접근원은 서사가 담긴 CG가 아니라 조작을 표시하는 UI 부품이다. 매번 똑같은
// 모양이면 되므로 Resources에 그림을 새로 그려 넣지 않고 코드로 만든다
// (MinigameTheme.RingSprite / DiscSprite). 팀원이 그림을 준비하지 않아도 바로 돈다.
// TimingClickMinigameController와 같은 방침이다.
//
// ===== 씬 배치 =====
// 인스펙터에 아무것도 연결하지 않아도 된다. 씬에 없으면 GameBootstrap이 자동으로
// 만들어 주고, 스스로 Canvas를 찾아 UI를 만든다.
//
// ===== 어디서 부르나 =====
// 시나리오 CSV에서 부른다. LineType=Minigame 행에 MinigameNotes(노드 개수)를 적으면
// DialogueSystem이 이 미니게임을 띄운다. 실패하면 그 행의 TargetEnding으로 간다.
//   LineType  = Minigame
//   MinigameLabel = (미션 카드 문구는 쓰지 않는다 - 이 게임은 바로 시작한다)
//   MinigameNotes = 5
//   TargetEnding  = Bad_I
// 코드에서 직접 부를 수도 있다: StartGame(노드수, onSuccess, onFail).
//
// ===== 난이도를 조절하려면 =====
// 아래 [Header("난이도 조절")] 값을 인스펙터에서 바꾼다(씬에 이 컴포넌트를 직접 하나
// 만들어 두면 그 값이 자동 생성보다 우선한다 - 다른 매니저들과 같은 방식).
//   noteIntervalSeconds : 노드 사이 간격. 짧을수록 빠르고 어렵다.
//   approachSeconds     : 접근원이 줄어드는 데 걸리는 시간. 짧을수록 보고 반응할 틈이 적다.
//   hitWindowSeconds    : 성공으로 쳐주는 오차(앞뒤 합쳐 이 값의 두 배). 클수록 쉽다.
//   allowedMisses       : 몇 번까지 놓쳐도 봐줄지. 0이면 한 번만 틀려도 실패다.
public class RhythmMinigameController : MonoBehaviour
{
    public static RhythmMinigameController Instance;

    [Header("자동 생성 시 사용할 캔버스 (비워두면 씬에서 찾는다)")]
    public Canvas targetCanvas;

    [Header("난이도 조절")]
    [Tooltip("노드와 노드 사이의 간격(초). 짧을수록 빠르다.")]
    public float noteIntervalSeconds = 1.0f;
    [Tooltip("접근원이 노드 크기까지 줄어드는 데 걸리는 시간(초).")]
    public float approachSeconds = 1.15f;
    [Tooltip("시작하고 첫 노드까지의 여유 시간(초). 화면을 읽을 틈을 준다.")]
    public float leadInSeconds = 1.2f;
    [Tooltip("제 때로 쳐주는 오차(초). 앞뒤로 이만큼씩 봐준다.")]
    public float hitWindowSeconds = 0.18f;
    [Tooltip("몇 번까지 놓쳐도 봐줄지. 0이면 한 번만 틀려도 실패한다.")]
    public int allowedMisses = 0;

    [Header("모양")]
    [Tooltip("노드 지름(1440x1080 기준 단위).")]
    public float noteSize = 120f;
    [Tooltip("접근원이 처음 뜰 때 노드의 몇 배 크기인지.")]
    public float approachStartScale = 2.8f;

    [Header("색상")]
    // 검정 테마 (MinigameTheme).
    public Color noteFillColor = MinigameTheme.Well;
    public Color noteRingColor = MinigameTheme.Accent;
    public Color approachColor = MinigameTheme.Text;
    public Color hitColor = MinigameTheme.Ok;
    public Color missColor = MinigameTheme.Danger;

    // 노드 자리. 가운데를 중심으로 지그재그로 흩어 놓아 눈이 따라가게 한다.
    // noteCount가 이 개수보다 많으면 처음부터 다시 돌아 쓴다(StartGame 참고).
    private static readonly Vector2[] NoteSlots =
    {
        new Vector2(-260f,   60f),
        new Vector2(  40f,  150f),
        new Vector2( 300f,  -10f),
        new Vector2(  10f, -140f),
        new Vector2(-280f, -110f),
    };

    // 노드 하나가 쓰는 부품 묶음. 미리 만들어 두고 켜고 끄며 다시 쓴다.
    private class Note
    {
        public GameObject root;
        public Image fill;        // 노드 안쪽 (어두운 원판)
        public Image ring;        // 노드 테두리 - 접근원이 여기에 맞춰 들어온다
        public Image approach;    // 줄어드는 접근원
        public TMP_Text number;   // 몇 번째 노드인지 (1, 2, 3...)
        public RectTransform rect;

        public float hitTime;     // 이 노드의 "제 때" (미니게임 시작 후 몇 초)
        public bool resolved;     // 성공/실패가 정해졌는지
        public float hideAt;      // 결과를 보여준 뒤 사라질 시각. 0이면 아직 안 정해짐
    }

    private GameObject root;
    private Note[] notes;
    private TMP_Text progressText;
    private TMP_Text hintText;

    private int activeCount;      // 이번 판에 쓰는 노드 개수
    private int hitCount;
    private int missCount;
    private bool running;
    private bool resolved;
    private float elapsed;

    // 같은 입력이 두 번 들어와 노드 두 개가 한꺼번에 날아가는 것을 막는다
    // (마우스 더블클릭, 클릭과 스페이스가 같은 프레임에 들어오는 경우 등).
    private const float PressLockoutSeconds = 0.12f;
    private float lastPressTime = -999f;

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
    //   noteCount : 노드 개수. 0 이하면 5개로 둔다.
    public void StartGame(int noteCount, Action onSuccessCallback, Action onFailCallback)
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

        activeCount = Mathf.Clamp(noteCount <= 0 ? 5 : noteCount, 1, notes.Length);
        hitCount = 0;
        missCount = 0;
        elapsed = 0f;
        lastPressTime = -999f;
        resolved = false;
        running = true;

        float interval = Mathf.Max(0.2f, noteIntervalSeconds);
        for (int i = 0; i < notes.Length; i++)
        {
            var note = notes[i];
            bool used = i < activeCount;
            note.root.SetActive(false);       // 접근이 시작되기 전까지는 숨겨 둔다
            note.resolved = !used;            // 안 쓰는 노드는 처음부터 끝난 것으로 둔다
            note.hideAt = 0f;
            if (!used) continue;

            note.hitTime = leadInSeconds + interval * i;
            note.rect.anchoredPosition = NoteSlots[i % NoteSlots.Length];
            note.number.text = (i + 1).ToString();
            note.fill.color = noteFillColor;
            note.ring.color = noteRingColor;
            note.number.color = MinigameTheme.Text;

            // 접근원은 지난 판에서 꺼 두었을 수 있으니(Hit/Miss) 다시 켜고 크기도 되돌린다.
            note.approach.gameObject.SetActive(true);
            note.approach.color = approachColor;
            note.approach.rectTransform.localScale = new Vector3(approachStartScale, approachStartScale, 1f);
        }

        UpdateProgress();
        root.SetActive(true);
    }

    private void Update()
    {
        if (!running || resolved) return;

        elapsed += Time.deltaTime;

        // 키보드로도 칠 수 있게 한다 (마우스 클릭은 root 버튼이 받는다).
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            Press();
        }

        float window = Mathf.Max(0.02f, hitWindowSeconds);
        float approach = Mathf.Max(0.1f, approachSeconds);

        for (int i = 0; i < activeCount; i++)
        {
            var note = notes[i];

            // 결과가 나온 노드는 잠깐 보여 주다가 치운다.
            if (note.resolved)
            {
                if (note.hideAt > 0f && elapsed >= note.hideAt)
                {
                    note.hideAt = 0f;
                    note.root.SetActive(false);
                }
                continue;
            }

            float appearAt = note.hitTime - approach;
            if (elapsed < appearAt)
            {
                continue;   // 아직 등장 전
            }

            if (!note.root.activeSelf) note.root.SetActive(true);

            // 접근원 크기: 등장 순간 approachStartScale배 -> 제 때에 정확히 1배(노드와 겹침).
            float t = Mathf.Clamp01((elapsed - appearAt) / approach);
            float scale = Mathf.Lerp(approachStartScale, 1f, t);
            note.approach.rectTransform.localScale = new Vector3(scale, scale, 1f);

            // 겹치기 직전부터 테두리를 밝혀 "지금"을 알려 준다.
            bool inWindow = Mathf.Abs(elapsed - note.hitTime) <= window;
            note.ring.color = inWindow ? MinigameTheme.TextBright : noteRingColor;

            // 누르지 않고 제 때를 지나쳐 버렸다.
            if (elapsed > note.hitTime + window)
            {
                Miss(note);
            }
        }

        // 노드를 전부 처리했으면 끝낸다. 마지막 결과 표시가 보이도록 조금 기다렸다 넘어간다.
        if (!resolved && hitCount + missCount >= activeCount)
        {
            float lastHide = 0f;
            for (int i = 0; i < activeCount; i++) lastHide = Mathf.Max(lastHide, notes[i].hideAt);
            if (elapsed >= lastHide) Success();
        }
    }

    // 화면 아무 곳이나 누르면 호출된다 (root 전체를 덮는 버튼의 OnClick).
    private void OnScreenClicked()
    {
        Press();
    }

    // ===== 한 번 눌렀을 때의 판정 =====
    // 아직 결과가 안 난 노드 중 가장 앞선 것 하나를 상대로 본다.
    //   오차가 hitWindowSeconds 안이면 성공, 아니면(=너무 이르면) 놓친 것으로 친다.
    // "아직 보이지도 않는 노드"를 상대로 누른 경우도 같은 규칙으로 놓친 것이 된다.
    // 이불장을 더듬다 괜히 건드린 셈이라 의도한 동작이다.
    private void Press()
    {
        if (!running || resolved) return;
        if (elapsed - lastPressTime < PressLockoutSeconds) return;
        lastPressTime = elapsed;

        Note target = null;
        for (int i = 0; i < activeCount; i++)
        {
            if (!notes[i].resolved) { target = notes[i]; break; }
        }
        if (target == null) return;

        if (Mathf.Abs(elapsed - target.hitTime) <= Mathf.Max(0.02f, hitWindowSeconds)) Hit(target);
        else Miss(target);
    }

    private void Hit(Note note)
    {
        note.resolved = true;
        note.hideAt = elapsed + 0.18f;
        note.ring.color = hitColor;
        note.number.color = hitColor;
        note.approach.gameObject.SetActive(false);
        hitCount++;
        UpdateProgress();
    }

    private void Miss(Note note)
    {
        note.resolved = true;
        note.hideAt = elapsed + 0.18f;
        note.ring.color = missColor;
        note.number.color = missColor;
        note.approach.gameObject.SetActive(false);
        missCount++;
        UpdateProgress();

        // 봐주기로 한 횟수를 넘겼으면 그 자리에서 끝낸다.
        if (missCount > Mathf.Max(0, allowedMisses)) Fail();
    }

    private void UpdateProgress()
    {
        if (progressText == null) return;
        progressText.text = hitCount + " / " + activeCount;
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

        // 화면 전체를 덮는 반투명 배경이자, 클릭을 받는 버튼.
        root = new GameObject("RhythmMinigame", typeof(RectTransform), typeof(Image), typeof(Button));
        root.transform.SetParent(targetCanvas.transform, false);
        MinigameTheme.Stretch(root.GetComponent<RectTransform>());
        root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.8f);
        ModalStack.MarkNotWindow(root, "리듬 미니게임. 게임 단계라 창이 아니다.");
        root.GetComponent<Button>().onClick.AddListener(OnScreenClicked);

        // 머리글 / 조작 안내 / 진행 상황
        var header = MinigameTheme.AddText(root.transform, "Header", 18, MinigameTheme.Accent);
        MinigameTheme.Center(header.rectTransform, new Vector2(400f, 24f), new Vector2(0f, 300f));
        header.fontStyle = FontStyles.Bold;
        header.characterSpacing = 24f;
        header.text = "RHYTHM";

        hintText = MinigameTheme.AddText(root.transform, "Hint", 24, MinigameTheme.Text);
        MinigameTheme.Center(hintText.rectTransform, new Vector2(900f, 30f), new Vector2(0f, -280f));
        hintText.text = "줄어드는 원이 노드와 딱 겹칠 때 누르세요";

        progressText = MinigameTheme.AddText(root.transform, "Progress", 28, MinigameTheme.Text);
        MinigameTheme.Center(progressText.rectTransform, new Vector2(300f, 36f), new Vector2(0f, -330f));
        progressText.fontStyle = FontStyles.Bold;

        // 노드는 자리 개수만큼 미리 만들어 두고 켜고 끄며 다시 쓴다
        // (칠 때마다 GameObject를 새로 만들면 박자 중에 끊길 수 있다).
        notes = new Note[NoteSlots.Length];
        for (int i = 0; i < notes.Length; i++) notes[i] = CreateNote(i);

        root.SetActive(false);
        return true;
    }

    private Note CreateNote(int index)
    {
        var note = new Note();

        note.root = new GameObject("Note" + (index + 1), typeof(RectTransform));
        note.root.transform.SetParent(root.transform, false);
        note.rect = MinigameTheme.Center((RectTransform)note.root.transform,
                                         new Vector2(noteSize, noteSize), NoteSlots[index]);

        // 안쪽 원판(어두운 면) -> 테두리 -> 번호 순으로 쌓는다.
        note.fill = MinigameTheme.AddImage(note.root.transform, "Fill", noteFillColor);
        note.fill.sprite = MinigameTheme.DiscSprite();
        MinigameTheme.Center(note.fill.rectTransform, new Vector2(noteSize, noteSize), Vector2.zero);

        note.ring = MinigameTheme.AddImage(note.root.transform, "Ring", noteRingColor);
        note.ring.sprite = MinigameTheme.RingSprite(10f);
        MinigameTheme.Center(note.ring.rectTransform, new Vector2(noteSize, noteSize), Vector2.zero);

        // 접근원. 노드와 같은 크기로 만들어 두고 localScale로만 줄인다
        // (크기를 직접 바꾸면 매 프레임 레이아웃이 다시 계산된다).
        note.approach = MinigameTheme.AddImage(note.root.transform, "Approach", approachColor);
        note.approach.sprite = MinigameTheme.RingSprite(6f);
        MinigameTheme.Center(note.approach.rectTransform, new Vector2(noteSize, noteSize), Vector2.zero);

        note.number = MinigameTheme.AddText(note.root.transform, "Number", 34, MinigameTheme.Text);
        MinigameTheme.Center(note.number.rectTransform, new Vector2(noteSize, noteSize), Vector2.zero);
        note.number.fontStyle = FontStyles.Bold;
        note.number.text = (index + 1).ToString();

        note.root.SetActive(false);
        return note;
    }
}
