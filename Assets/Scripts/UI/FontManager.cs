using System.Collections.Generic;
using UnityEngine;
using TMPro;

// =====================================================================================
// 글꼴 바꾸기 - 화면의 모든 텍스트에 한꺼번에 적용한다
// =====================================================================================
// 환경설정에서 글꼴을 바꾸면, 대사창부터 버튼 글씨까지 화면에 있는 모든
// TextMeshPro 텍스트에 즉시 반영된다.
//
// ===== 글꼴 목록 =====
//   0 = 도트 : Neo둥근모. 이 게임의 메인 글꼴이다 (UIFontHelper.DotFont).
//              에셋이 아직 없으면 예전 글꼴로 대신 표시된다.
//   1 = 바탕 : 명조체(세리프). 소설 같은 느낌.
// 1번을 남겨 둔 이유: 도트 글꼴은 작은 글씨에서 읽기 힘들어하는 사람이 있다.
// 메인은 도트지만 읽기 어려운 사람이 바꿀 수 있어야 한다.
//
// ===== (삭제됨) 맑은 고딕 / 굴림 =====
// 예전에는 "맑은 고딕"과 "굴림"도 고를 수 있었다. 두 글꼴을 목록에서 빼고 코드에서도
// 지웠다. 예전 설정에 그 번호가 저장되어 있으면 SettingsManager.Load가 도트로 바꿔 준다.
// 다시 넣고 싶으면 아래 FontOptionNames와 SystemFontCandidates에 같은 번호로 나란히
// 한 칸씩 추가하면 된다(두 배열의 길이와 순서가 반드시 같아야 한다).
//
// ===== 1번은 "플레이어 컴퓨터에 설치된 글꼴"을 빌려 쓴다 (저작권) =====
// 바탕은 프로젝트에 넣지 않고, 게임이 돌아가는 중에 그 컴퓨터에 깔려 있는 글꼴을 읽어서
// 쓴다 (Font.CreateDynamicFontFromOSFont / TMP_FontAsset.CreateFontAsset).
// 그래서 빌드에 글꼴 파일이 들어가지 않는다 - 이게 중요하다:
//   · 바탕은 한양정보통신이 저작권자이고 "윈도우에서 쓰는 것"까지만 허락한다.
//     게임 빌드에 끼워 배포하면 안 된다.
//   · 폰트 파일의 임베딩 비트(fsType)도 0x0008 = "문서에 끼우는 것만" 이다.
// ★ 그러므로 바탕의 TTF를 Assets/ 안에 복사하거나 DotFontAssetBuilder로 구워서
//   에셋으로 만들면 안 된다. 그 순간부터 재배포가 된다.
//   프로젝트에 넣어도 되는 글꼴은 OFL 같은 자유 라이선스인 것뿐이다
//   (지금 들어 있는 Neo둥근모 / 나눔바른고딕 / Liberation Sans).
//
// ===== 글꼴 이름은 OS마다 다르다 =====
// 번호마다 후보를 여러 개 두고 앞에서부터 되는 것을 쓴다(아래 SystemFontCandidates).
// 전부 실패하면 경고를 남기고 기본 글꼴(도트)로 보여준다. 게임이 멈추지는 않는다.
// 어떤 글꼴을 못 찾았는지는 환경설정 화면에도 "(없음)"으로 표시된다(FontOptionLabels).
//
// ===== 도트 글꼴일 때 글씨 크기 (중요) =====
// 도트 글꼴은 고유 크기(16px)의 정수배로만 그려야 선명하다. 28px처럼 어중간한 크기로
// 그리면 16px 도트를 1.75배로 늘리느라 점이 뭉개진다.
// 그래서 도트 글꼴이 켜져 있는 동안에는 모든 글씨 크기를 16의 배수로 맞춘다
// (아래 SnapToPixelGrid). 바탕을 고르면 이 보정은 꺼진다.
//
// ===== (삭제됨) 글씨 크기 조절 =====
// 예전에는 환경설정에 "글씨 크기"(0.7~1.6배) 슬라이더가 있어서, 각 텍스트의 설계 크기에
// 그 배율을 곱했다. 지금은 설계 크기를 그대로 쓴다. 그래도 설계 크기를 기억해 두는
// baselines 는 남겨야 한다 - TextMeshPro의 자동 크기 조절이 fontSize를 덮어쓰기 때문에
// (아래 TextBaseline 주석) "원래 크기"를 따로 들고 있지 않으면 글씨가 점점 작아진다.
//
// ===== 씬 배치 =====
// Title.unity에 빈 GameObject를 만들고 이 스크립트를 붙여두면 된다(DontDestroyOnLoad).
// 씬이 바뀌면 새 씬의 텍스트에도 자동으로 다시 적용된다.
// 게임 도중에 코드로 새로 만드는 창(가방·수첩·선택지 등)은 ApplyTo/ApplyToChildren으로
// 그때그때 입힌다. UIFontHelper.Apply가 이미 그렇게 불러 주므로 보통은 신경 쓸 필요 없다.
public class FontManager : MonoBehaviour
{
    public static FontManager Instance;

    // 설정 화면 드롭다운에 표시할 이름들. GameSettings.fontIndex가 이 배열의 번호다.
    // 아래 SystemFontCandidates와 길이·순서가 같아야 한다.
    public static readonly string[] FontOptionNames = { "도트", "바탕" };

    // ===== 설정 화면에 실제로 보여주는 이름 =====
    // 이 컴퓨터에 없는 글꼴은 뒤에 "(없음)"이 붙는다.
    //
    // 왜 따로 두는가: 예전에는 없는 글꼴을 골라도 화면이 아무 반응이 없어서
    // ("바탕"이 선택된 채로 도트 글꼴이 그대로 보인다) 플레이어는 설정이 고장난 줄 알았다.
    // 경고는 Debug.LogWarning으로만 나가서 플레이어는 볼 수 없다.
    //
    // 배열 객체 자체는 바뀌지 않고 칸의 내용만 바뀐다. 설정 화면이 이 배열을 그대로 들고
    // 번호로 찾아 읽기 때문에, 나중에 조사 결과가 반영되면 다시 그릴 때 자동으로 따라간다.
    public static readonly string[] FontOptionLabels = (string[])FontOptionNames.Clone();

    // 없는 글꼴 뒤에 붙이는 표시. 설정 화면 안내 문구와 글자를 맞춰야 한다.
    public const string MissingMark = " (없음)";

    // ===== 도트 격자 =====
    // 도트 글꼴의 고유 크기. 글씨 크기를 이 값의 배수로 맞추면 점이 뭉개지지 않는다.
    // DotFontAssetBuilder.SamplingPointSize 와 같은 값이어야 한다.
    // (다른 도트 글꼴로 바꾸면 두 곳을 같이 고쳐야 한다)
    public const int PixelGrid = 16;

    // 도트 보정을 끄고 싶을 때 false. 글씨 크기가 원래 값(28, 20, 11...) 그대로 쓰이고
    // 대신 글자가 약간 흐려진다.
    // (const가 아니라 static readonly인 이유: const면 컴파일러가 아래 분기를 지워 버리고
    //  "닿을 수 없는 코드" 경고를 낸다. 값만 바꿔 끌 수 있게 두려면 이쪽이 맞다)
    public static readonly bool SnapSizesForDotFont = true;

    // 한글이 들어있는지 확인할 때 쓰는 표본 글자 (UIFontHelper와 같은 글자).
    private const char KoreanSample = '가';

    // 위 이름에 대응하는 실제 시스템 글꼴 이름 후보들. 0번(도트)은 시스템 글꼴이 아니라 비워둔다.
    //
    // ===== 왜 후보를 여러 개 두는가 =====
    // 예전에는 윈도우 글꼴 이름 하나만 적어 두었다("Batang"). 이 이름은 윈도우에만 있어서,
    // macOS와 리눅스에서는 글꼴을 바꿔도 아무 반응 없이 기본 글꼴로만 보였다
    // (게임이 멈추지는 않지만 설정 기능이 죽은 것과 같다).
    // OS마다 한글 글꼴 이름이 전부 다르기 때문에, 앞에서부터 하나씩 시도해서 먼저 되는 것을 쓴다.
    // 윈도우 이름을 맨 앞에 두었으니 윈도우에서는 예전과 똑같이 동작한다.
    //
    // 리눅스는 한글 글꼴이 아예 안 깔려 있는 경우도 흔하다. 그때는 후보를 전부 실패하고
    // 프로젝트에 들어 있는 기본 글꼴을 그대로 쓴다(한글이 깨지지는 않는다).
    private static readonly string[][] SystemFontCandidates =
    {
        // 0 = 도트 (시스템 글꼴을 쓰지 않는다)
        new string[0],

        // 1 = 바탕 (명조/세리프)
        new[] { "Batang",                 // 윈도우
                "AppleMyungjo",           // macOS
                "Noto Serif CJK KR",      // 리눅스
                "Noto Serif KR",
                "NanumMyeongjo",
                "UnBatang" },
    };

    // 게임 시작 시점의 원래 글꼴. 0번(기본)을 고르면 이걸로 되돌린다.
    private TMP_FontAsset defaultFont;

    // 한 번 만든 TMP 폰트를 기억해둔다. 설정을 바꿀 때마다 새로 만들면 메모리가 낭비된다.
    private readonly Dictionary<int, TMP_FontAsset> fontCache = new Dictionary<int, TMP_FontAsset>();

    // ---------------------------------------------------------------------------------
    // 글자 하나의 "설계값"
    // ---------------------------------------------------------------------------------
    // ===== 왜 fontSize 하나만으로는 안 되는가 (글씨가 조금씩 작아지던 원인) =====
    // TextMeshPro에서 자동 크기 조절(enableAutoSizing)이 켜져 있으면, TMP가 글자를 칸에
    // 맞춰 줄이면서 그 결과를 fontSize에 **덮어쓴다**. (TMP_Text.cs의 자동 크기 반복문이
    // fontSize 프로퍼티에 직접 대입한다.)
    // 그래서 text.fontSize를 읽어 "원래 크기"로 기억하면, 이미 줄어든 값을 원래 크기로
    // 알게 된다. 거기에 배율을 곱하니 글씨가 점점 작아지고, 16의 배수도 아닌 값이 나와
    // 도트 글꼴이 뭉개졌다.
    //
    // 그래서 자동 크기 조절을 쓰는 글자는 설계 크기를 fontSizeMax에서 읽는다. 이 값은
    // TMP가 건드리지 않는 "작가가 정한 최대 크기"다.
    private struct TextBaseline
    {
        public float size;        // 코드가 정해 둔 원래 크기
        public bool autoSizing;   // 원래 자동 크기 조절을 쓰는 글자였나
        public float min, max;    // 자동 크기 조절 범위 (설계값)
    }

    // 각 텍스트의 설계값. 배율을 곱할 기준이다.
    // 키를 TMP_Text로 두면 파괴된 오브젝트가 남을 수 있으므로, 적용할 때마다 정리한다.
    private readonly Dictionary<TMP_Text, TextBaseline> baselines = new Dictionary<TMP_Text, TextBaseline>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        // ===== 0번("도트")에 쓸 글꼴 =====
        // TMP_Settings.defaultFontAsset을 그대로 쓰면 안 된다. 이 프로젝트의 TextMeshPro
        // 기본 글꼴에는 한글 글자 모양이 다 들어있지 않아서, 그걸 화면 전체에 적용하면
        // 멀쩡하던 한글 대사까지 시커먼 네모로 깨져버린다.
        //
        // UIFontHelper.GameFont는 도트 글꼴(Neo둥근모)을 1순위로 돌려준다.
        // 도트 에셋이 아직 없으면 "지금 화면에서 한글이 잘 나오고 있는 글꼴"로 넘어간다.
        // (UIFontHelper.cs 참고)
        defaultFont = UIFontHelper.GameFont;
        if (defaultFont == null) defaultFont = TMP_Settings.defaultFontAsset;
    }

    private void Start()
    {
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.OnSettingsChanged -= ApplyToAllTexts;
            SettingsManager.Instance.OnSettingsChanged += ApplyToAllTexts;
        }

        ApplyToAllTexts();
    }

    private void OnDisable()
    {
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.OnSettingsChanged -= ApplyToAllTexts;
        }
    }

    private void OnEnable()
    {
        // 씬이 바뀔 때마다 새 씬의 텍스트에도 적용해야 한다.
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        // 새 씬의 UI가 다 만들어진 뒤에 적용해야 하므로 한 프레임 뒤에 실행한다.
        StartCoroutine(ApplyNextFrame());
    }

    private System.Collections.IEnumerator ApplyNextFrame()
    {
        yield return null;

        // 새 씬에는 아직 글꼴이 안 맞춰진 글자들이 있으므로, 설정값이 그대로여도
        // 반드시 한 번 훑어야 한다. (ApplyToAllTexts의 "값이 같으면 건너뛰기"를 무시)
        ForceApplyToAllTexts();
    }

    // 설정값이 바뀌지 않았어도 무조건 다시 적용한다.
    // 씬이 바뀌어 새 글자가 생겼을 때 쓴다.
    public void ForceApplyToAllTexts()
    {
        lastAppliedFontIndex = -1;

        // 씬이 바뀌면 이전 씬 글자들의 설계값 기록은 의미가 없다.
        // 그대로 두면 파괴된 오브젝트가 계속 쌓인다.
        CleanupDestroyedTexts();

        ApplyToAllTexts();
    }

    // ---------------------------------------------------------------------------------
    // 적용
    // ---------------------------------------------------------------------------------

    // 마지막으로 적용한 글꼴 번호. 그대로면 다시 훑을 필요가 없다.
    //
    // ===== 왜 이 검사가 필요한가 =====
    // 설정은 슬라이더를 드래그하는 동안 값이 바뀔 때마다 저장되고, 그때마다 이 함수가
    // 불린다. 그런데 이 함수는 씬의 모든 글자를 찾아 훑기 때문에 꽤 무겁다.
    // 볼륨 슬라이더처럼 글꼴과 무관한 설정을 움직일 때도 매번 전체를 훑고 있었으므로,
    // 글꼴이 실제로 바뀐 경우에만 일하도록 걸러낸다.
    //
    // ===== 그래서 생겼던 문제 =====
    // 이 검사 때문에, 게임 도중에 코드로 새로 만드는 창(가방·수첩·선택지)의 글자는
    // 아무도 손봐주지 않아서 글꼴이 안 바뀐 채로 떠 있었다.
    // 지금은 그런 창이 만들어질 때 ApplyTo/ApplyToChildren으로 하나씩 입히므로 해결됐다.
    private int lastAppliedFontIndex = -1;

    // 화면에 있는 모든 TMP 텍스트에 현재 글꼴 설정을 적용한다.
    public void ApplyToAllTexts()
    {
        if (SettingsManager.Instance == null) return;

        var settings = SettingsManager.Instance.Current;
        TMP_FontAsset font = GetFont(settings.fontIndex);

        // 글꼴이 그대로면 아무것도 하지 않는다.
        if (settings.fontIndex == lastAppliedFontIndex)
        {
            return;
        }
        lastAppliedFontIndex = settings.fontIndex;

        // 지금 글꼴이 도트 글꼴인지. 도트일 때만 크기를 격자에 맞춘다.
        bool dot = IsDotFont(font);

        // 꺼져 있는(비활성) 오브젝트의 텍스트까지 포함해서 찾는다.
        // FindObjectsInactive.Include를 빼면 지금 닫혀 있는 팝업 안의 글씨는 안 바뀐다.
        TMP_Text[] texts = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include);

        foreach (var text in texts)
        {
            ApplyOne(text, font, dot);
        }

        CleanupDestroyedTexts();
    }

    // ===== 코드로 새로 만든 글자에 지금 설정을 입힌다 =====
    // 창을 만드는 쪽에서 글자를 다 만든 뒤에 부르면 된다. 보통은 UIFontHelper.Apply /
    // ApplyToChildren이 이걸 대신 불러 주므로 직접 부를 일은 거의 없다.
    // FontManager가 아직 없거나 설정이 준비되지 않았으면 조용히 아무것도 하지 않는다
    // (타이틀 씬이 뜨기 전이나 에디터 도구에서 불릴 수 있다).
    public static void ApplyTo(TMP_Text text)
    {
        if (text == null || Instance == null || SettingsManager.Instance == null) return;
        Instance.ApplyOneNow(text);
    }

    // ===== 글자 하나의 "설계 크기"를 바꾸고 바로 다시 입힌다 =====
    //
    // 왜 필요한가:
    // 화면 모양이 바뀌면서 글씨 크기를 바꿔야 하는 곳이 있다(예: 긴 독백 화면).
    // 그런 곳에서 text.fontSize에 설계값을 "직접" 써 넣으면, 이 매니저가 맞춰 둔
    // 도트 글꼴의 16배수 맞춤(SnapToPixelGrid)이 통째로 날아가고, 다음에 설정을 바꾸거나
    // 씬이 넘어갈 때까지 그 상태로 남는다.
    // (실제로 긴 독백 화면을 한 번 지나면 그 뒤로 대사 글씨 크기가 어긋나 있었다.)
    //
    // 그래서 설계값은 이 함수로 바꾼다. 기준값만 갈아끼우고 적용은 매니저가 한다.
    public static void SetBaselineSize(TMP_Text text, float size)
    {
        if (text == null || size <= 0f) return;

        if (Instance == null || SettingsManager.Instance == null)
        {
            // 매니저가 아직 없으면(타이틀 전, 에디터 도구 등) 평소대로 직접 넣어 둔다.
            // 나중에 매니저가 처음 훑을 때 이 값이 설계값으로 기억된다.
            text.fontSize = size;
            return;
        }

        var baseline = Instance.baselines.TryGetValue(text, out var found) ? found : Capture(text);
        baseline.size = size;
        if (baseline.autoSizing)
        {
            // 자동 크기 조절을 쓰던 글자면 범위도 같이 옮긴다(위아래 폭은 그대로 유지).
            float span = Mathf.Max(0f, baseline.max - baseline.min);
            baseline.max = size;
            baseline.min = Mathf.Max(1f, size - span);
        }
        Instance.baselines[text] = baseline;

        Instance.ApplyOneNow(text);
    }

    // 어떤 오브젝트 아래의 모든 글자에 지금 설정을 입힌다.
    public static void ApplyToChildren(GameObject root)
    {
        if (root == null || Instance == null || SettingsManager.Instance == null) return;

        foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
        {
            Instance.ApplyOneNow(text);
        }
    }

    // 지금 설정값을 읽어서 글자 하나에 적용한다.
    private void ApplyOneNow(TMP_Text text)
    {
        var settings = SettingsManager.Instance.Current;
        TMP_FontAsset font = GetFont(settings.fontIndex);
        ApplyOne(text, font, IsDotFont(font));
    }

    // 글자 하나에 글꼴과 크기를 입힌다.
    private void ApplyOne(TMP_Text text, TMP_FontAsset font, bool dot)
    {
        if (text == null) return;

        // 설계값을 아직 모르는 글자면 지금 상태를 설계값으로 기억해둔다.
        // (자동 크기 조절이 켜져 있으면 fontSize가 아니라 fontSizeMax를 읽는다 -
        //  위 TextBaseline 주석 참고)
        if (!baselines.TryGetValue(text, out var baseline))
        {
            baseline = Capture(text);
            baselines[text] = baseline;
        }

        if (font != null) text.font = font;

        if (dot)
        {
            // ----- 도트 글꼴 -----
            // 자동 크기 조절은 16의 배수가 아닌 크기를 만들어내므로 끈다.
            // 글자 사이를 소수점 단위로 벌리면 점이 어긋나는 것과 같은 이유다.
            text.enableAutoSizing = false;
            text.fontSize = SnapToPixelGrid(baseline.size);
        }
        else if (baseline.autoSizing)
        {
            // ----- 원래 자동 크기 조절을 쓰던 글자 -----
            // 성질을 되살린다. 예전에는 도트 글꼴에서 한 번 끄고 나면 다시 켜주지 않아서,
            // 도트 -> 바탕으로 바꾼 뒤에는 긴 선택지나 긴 미션 문장이 칸을 넘쳤다.
            text.fontSizeMin = baseline.min;
            text.fontSizeMax = baseline.max;
            text.enableAutoSizing = true;
            text.fontSize = baseline.max;   // 여기서 시작해 칸에 맞게 줄어든다
        }
        else
        {
            // ----- 보통 글자 -----
            text.enableAutoSizing = false;
            text.fontSize = baseline.size;
        }
    }

    // 글자의 설계값을 읽어 둔다. 한 글자당 딱 한 번만 불린다.
    private static TextBaseline Capture(TMP_Text text)
    {
        bool auto = text.enableAutoSizing;

        // 자동 크기 조절이 켜져 있으면 text.fontSize는 "칸에 맞춰 줄인 결과"다.
        // TMP가 레이아웃마다 이 값을 덮어쓰므로 설계 크기로 쓸 수 없다. fontSizeMax를 쓴다.
        float design = auto ? text.fontSizeMax : text.fontSize;

        // 설계 크기가 말이 안 되는 값이면(0 이하) 쓸 수 없다. TMP 기본값으로 둔다.
        if (design <= 0f) design = 36f;

        return new TextBaseline
        {
            size = design,
            autoSizing = auto,
            min = auto ? text.fontSizeMin : design,
            max = auto ? text.fontSizeMax : design,
        };
    }

    // ---------------------------------------------------------------------------------
    // 도트 글꼴 보정
    // ---------------------------------------------------------------------------------

    // 글씨 크기를 도트 격자(16의 배수)에 맞춘다. 최소 한 칸(16)은 보장한다.
    //
    // ===== 왜 내림이 아니라 "가장 가까운 배수"인가 =====
    // 내림으로 하면 20 -> 16, 28 -> 16 이 되어 대사 글자가 갑자기 작아진다.
    // 가장 가까운 배수로 하면 20 -> 16, 28 -> 32 가 되어 원래 크기 차이가 유지된다.
    // (대사 28 -> 32, 이름 26 -> 32, 버튼 20 -> 16, 작은 안내 11~15 -> 16)
    public static float SnapToPixelGrid(float size)
    {
        if (!SnapSizesForDotFont) return size;

        int steps = Mathf.RoundToInt(size / PixelGrid);
        if (steps < 1) steps = 1;          // 16px보다 작으면 한글이 뭉개져서 못 읽는다
        return steps * PixelGrid;
    }

    // 이 글꼴이 도트 글꼴인지. 참조로 비교하므로 글꼴 이름에 의존하지 않는다.
    public static bool IsDotFont(TMP_FontAsset font)
    {
        return font != null && font == UIFontHelper.DotFont;
    }

    // 지금 도트 글꼴이 켜져 있는지 (다른 UI가 픽셀 스타일로 그릴지 판단할 때 쓴다).
    public static bool DotFontActive
    {
        get
        {
            if (Instance == null || SettingsManager.Instance == null)
                return UIFontHelper.DotFont != null;
            return IsDotFont(Instance.GetFont(SettingsManager.Instance.Current.fontIndex));
        }
    }

    // ---------------------------------------------------------------------------------
    // 글꼴 만들기 / 이 컴퓨터에 있는지 알아보기
    // ---------------------------------------------------------------------------------

    // 만들기에 실패한 글꼴 번호. 실패도 기억해둬야 매번 다시 시도하지 않는다.
    //
    // ===== 왜 이게 중요한가 =====
    // 예전에는 실패했을 때 아무것도 기억하지 않아서, 설정을 건드리거나 씬이 바뀔 때마다
    // 매번 글꼴 만들기를 다시 시도하고 그때마다 경고를 찍었다. 그 결과 콘솔에 똑같은 경고가
    // 400개 넘게 쌓였다. 한 번 실패한 글꼴은 다시 시도하지 않고 조용히 기본 글꼴을 쓴다.
    private readonly HashSet<int> failedFonts = new HashSet<int>();

    // ===== 설정 화면을 열 때 한 번, 1~3번이 이 컴퓨터에 있는지 미리 알아본다 =====
    // 결과를 FontOptionLabels에 반영해서 "(없음)"을 붙인다.
    // 만든 글꼴은 fontCache에 남으므로, 실제로 고를 때 다시 만들지 않아 오히려 빨라진다.
    public void ProbeFontAvailability()
    {
        for (int i = 1; i < FontOptionNames.Length; i++)
        {
            // GetFont가 성공하면 fontCache에, 실패하면 failedFonts에 들어간다.
            GetFont(i);
            FontOptionLabels[i] = IsFontAvailable(i) ? FontOptionNames[i]
                                                     : FontOptionNames[i] + MissingMark;
        }
    }

    // 이 글꼴 번호를 실제로 쓸 수 있는가. 아직 조사하지 않았으면 일단 있다고 본다.
    public bool IsFontAvailable(int fontIndex)
    {
        if (fontIndex <= 0) return true;                 // 0번(도트)은 프로젝트에 들어 있다
        if (failedFonts.Contains(fontIndex)) return false;
        return true;
    }

    // 이 컴퓨터에 없는 글꼴이 하나라도 있는가 (설정 화면 안내 문구를 띄울지 판단).
    public bool AnyFontMissing()
    {
        for (int i = 1; i < FontOptionNames.Length; i++)
        {
            if (!IsFontAvailable(i)) return true;
        }
        return false;
    }

    // fontIndex에 해당하는 TMP 폰트를 얻는다. 실패하면 기본 글꼴(null 가능)을 돌려준다.
    private TMP_FontAsset GetFont(int fontIndex)
    {
        // 0번 = 기본 글꼴
        if (fontIndex <= 0) return defaultFont;

        // 이미 만들어둔 게 있으면 재사용
        if (fontCache.TryGetValue(fontIndex, out var cached) && cached != null) return cached;

        // 이미 실패한 적 있는 글꼴이면 조용히 기본 글꼴을 쓴다.
        if (failedFonts.Contains(fontIndex)) return defaultFont;

        if (fontIndex >= SystemFontCandidates.Length)
        {
            Debug.LogWarning($"[FontManager] 글꼴 번호 {fontIndex}는 목록에 없습니다. 기본 글꼴을 씁니다.");
            failedFonts.Add(fontIndex);
            return defaultFont;
        }

        // OS별 후보를 앞에서부터 시도해서 먼저 되는 글꼴을 쓴다.
        string[] candidates = SystemFontCandidates[fontIndex];
        TMP_FontAsset tmpFont = null;
        foreach (string name in candidates)
        {
            tmpFont = TryCreateSystemFont(name);
            if (tmpFont != null) break;
        }

        if (tmpFont == null)
        {
            // 경고는 글꼴 하나당 딱 한 번만 남긴다.
            Debug.LogWarning($"[FontManager] '{FontOptionNames[fontIndex]}'에 쓸 시스템 글꼴을 이 컴퓨터에서 " +
                             "찾지 못했거나 한글이 들어있지 않아 기본 글꼴로 표시합니다. " +
                             $"(찾아본 이름: {string.Join(", ", candidates)})");
            failedFonts.Add(fontIndex);
            if (fontIndex < FontOptionLabels.Length)
            {
                FontOptionLabels[fontIndex] = FontOptionNames[fontIndex] + MissingMark;
            }
            return defaultFont;
        }

        // 게임이 도는 동안 계속 쓸 글꼴이므로 씬이 바뀌어도 지워지지 않게 한다.
        tmpFont.hideFlags = HideFlags.DontUnloadUnusedAsset;

        fontCache[fontIndex] = tmpFont;
        return tmpFont;
    }

    // 컴퓨터에 설치된 글꼴을 TextMeshPro가 쓸 수 있는 형식으로 바꾼다.
    // 쓸 수 없는 글꼴이면 null을 돌려주고, 부르는 쪽이 다음 후보로 넘어간다.
    //
    // 만드는 방법이 유니티 버전에 따라 두 가지라서 순서대로 시도한다:
    //   1) 글꼴 이름으로 바로 만들기 - 유니티 6 계열에서 권장하는 방법
    //   2) 시스템 글꼴 객체를 거쳐 만들기 - 예전 방법
    private TMP_FontAsset TryCreateSystemFont(string osFontName)
    {
        TMP_FontAsset created = CreateRawSystemFont(osFontName);
        if (created == null) return null;

        // ===== 만들어졌다고 끝이 아니다 - 한글이 들어있는지 반드시 확인한다 =====
        // 예전에는 이 검사가 없어서 두 가지 문제가 있었다:
        //   1) 예전 방식(Font.CreateDynamicFontFromOSFont)은 없는 글꼴 이름을 줘도
        //      null이 아닌 것을 돌려주는 경우가 있다. 그러면 "실패"로 안 떨어지고
        //      다음 후보로 넘어가지도 못해서, 글자가 전부 ▯(두부)로 깨져 보인다.
        //   2) 이름은 맞는데 한글이 빠진 글꼴(예: 한글 없는 Noto Sans)도 그냥 통과했다.
        if (!HasKorean(created))
        {
            // 쓰지 않을 글꼴은 바로 내린다. 글립을 담을 아틀라스 텍스처를 들고 있어서
            // 그냥 두면 메모리에 남는다.
            Destroy(created);
            return null;
        }

        return created;
    }

    // 두 가지 방법으로 시스템 글꼴 에셋을 만들어 본다.
    private TMP_FontAsset CreateRawSystemFont(string osFontName)
    {
        // 방법 1
        try
        {
            var direct = TMP_FontAsset.CreateFontAsset(osFontName, "Regular", 90);
            if (direct != null) return direct;
        }
        catch (System.Exception)
        {
            // 이 유니티 버전에 이 방식이 없거나 실패한 경우 - 다음 방법으로 넘어간다.
        }

        // 방법 2
        try
        {
            Font osFont = Font.CreateDynamicFontFromOSFont(osFontName, 90);
            if (osFont == null) return null;

            return TMP_FontAsset.CreateFontAsset(osFont);
        }
        catch (System.Exception)
        {
            return null;
        }
    }

    // 이 글꼴로 한글을 그릴 수 있는가.
    //
    // 세 번째 인수 tryAddCharacter: true 가 핵심이다.
    // 시스템 글꼴로 갓 만든 에셋은 글자 표가 텅 비어 있다(필요한 글자를 그때그때 채우는
    // 방식이라서). 그래서 이 값을 주지 않으면 멀쩡한 글꼴도 "한글 없음"으로 나온다.
    // true를 주면 TMP가 원본 글꼴 파일에서 그 글자를 실제로 꺼내 본다.
    private static bool HasKorean(TMP_FontAsset font)
    {
        if (font == null) return false;

        try
        {
            return font.HasCharacter(KoreanSample, false, true);
        }
        catch (System.Exception)
        {
            // 어떤 이유로든 확인에 실패하면 "안 된다"로 본다(다음 후보를 찾도록).
            return false;
        }
    }

    // 파괴된 텍스트를 기록에서 지운다(메모리 누수 방지).
    private void CleanupDestroyedTexts()
    {
        var toRemove = new List<TMP_Text>();
        foreach (var pair in baselines)
        {
            if (pair.Key == null) toRemove.Add(pair.Key);
        }
        foreach (var key in toRemove) baselines.Remove(key);
    }
}
