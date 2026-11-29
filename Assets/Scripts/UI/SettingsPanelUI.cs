using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static UIKit;   // CreateText, PlaceTopLeft, AddRect, Stretch ... (UIKit.cs)

// =====================================================================================
// 환경설정 화면 - 코드로 직접 만드는 하나짜리 설정 UI
// =====================================================================================
// ===== 왜 코드로 만드나 =====
// 원래는 Settings.unity라는 별도 씬을 인게임 위에 "겹쳐 띄우는(additive)" 방식이었는데,
// 그 방식에서 문제가 계속 나왔다:
//   - 뒤로가기를 눌러도 씬이 내려가기까지 몇 프레임이 걸려, 그 사이 옵션 창이
//     게임 화면 뒤에 깔린 것처럼 보였다.
//   - 두 씬의 캔버스가 서로 다른 기준으로 그려져 앞뒤 순서가 뒤엉켰다.
//   - 씬에 이미 짜여 있던 UI에 새 항목을 끼워 넣으려다 보니 버튼이 잘리거나 겹쳤다.
// 그래서 씬을 오가지 않고, 이 스크립트가 설정 화면 전체를 코드로 만들어 켜고 끈다.
// 배치를 전부 코드가 정하므로 항목을 추가해도 잘리거나 겹치지 않는다.
//
// ===== 화면 구성 (Figma "Screen / Settings" - 검정 테마) =====
//   [화면 전체를 덮는 어두운 막 + 패널 그림(SettingsPanel.png)]
//     [가운데 패널 960x800]
//        ── SETTINGS / 환경설정
//        ── 탭:  사운드   화면   텍스트          (고른 탭은 밝은 굵은 글자 + 밑줄)
//        ── 항목: 왼쪽에 이름, 오른쪽 끝에 조작 칸 (슬라이더 / 꺼짐·켜짐 / ◀ 값 ▶)
//        ── 아래: [메인 화면으로] [종료하기]                  [돌아가기]
//
// 그림은 Assets/Resources/Illusts/UI/Settings/ 에 있다 (git 제외 - 드라이브로 공유).
// 그림이 없으면 같은 자리에 색 도형으로 대신 그린다.
//
// ===== 쓰는 법 =====
// SettingsPanelUI.Instance.Open() / Close() 로 여닫는다.
// 씬에 미리 만들어둘 것은 없다. UIManager나 GameBootstrap이 필요할 때 알아서 만든다.
public class SettingsPanelUI : MonoBehaviour
{
    public static SettingsPanelUI Instance;

    // 설정 분류(위쪽 탭).
    // Info는 조절하는 값이 아니라 "읽는 것"(크레딧 등)을 모아두는 탭이다.
    // 아래쪽 버튼 줄은 이미 [메인 화면으로][종료하기][돌아가기]로 꽉 차서 버튼을 더
    // 넣으면 겹친다. 탭은 글자 폭만큼만 차지하므로 여기에 두는 편이 안전하다.
    private enum Category { Sound, Display, Text, Info }

    // ===== 화면 크기 기준값 =====
    // 캔버스가 1440x1080이라는 전제로 잡은 값이다. 패널 그림(SettingsPanel.png)이
    // 1440x1080 한 장이고, 그 안의 패널이 가운데 960x800 자리에 그려져 있다.
    private const float BoxWidth = 960f;
    private const float BoxHeight = 800f;
    private const float Pad = 64f;              // 패널 좌우 여백
    private const float TabTop = 140f;          // 탭 줄 위쪽 (패널 위에서부터)
    private const float ContentTop = 212f;      // 항목 영역 위쪽 (탭 아래 구분선 + 여백)
    private const float FooterButtonBottom = 48f;
    private const float ContentBottom = 134f;   // 버튼 위 구분선 (패널 아래에서부터)
    private const float RowHeight = 70f;        // 항목 한 줄 높이 (아래 옅은 구분선 포함)
    private const float NoteHeight = 52f;       // 안내 문구 줄 높이

    // 조작 칸 크기 (그림 크기와 같다)
    private const float SliderTrackWidth = 300f;
    private const float SliderValueWidth = 80f;
    private const float ToggleSegWidth = 100f;
    private const float ToggleSegGap = 10f;
    private const float ControlHeight = 44f;
    private const float OptionValueWidth = 212f;
    private const float ButtonWidth = 200f;
    private const float ButtonHeight = 54f;

    // ===== 색 =====
    private static readonly Color Accent = UITheme.Accent;       // A1A1A1 회색 강조
    private static readonly Color TitleColor = UITheme.Title;   // E9E9E9 제목
    private static readonly Color KickerColor = UITheme.Kicker;  // 818181 SETTINGS
    private static readonly Color LabelColor = UITheme.Label;   // D3D3D3 항목 이름/값
    private static readonly Color ActiveColor = UITheme.Active;   // E1E1E1 고른 것
    private static readonly Color DimColor = UITheme.Muted;     // 7A7A7A 안 고른 것
    private static readonly Color HintColor = UITheme.Hint;    // 888888 안내 문구
    private static readonly Color ButtonTextColor = UITheme.ButtonText;   // B7B7B7
    private static readonly Color PrimaryTextColor = UITheme.PrimaryText;  // 141414
    private static readonly Color RowLineColor = UITheme.WithAlpha(UITheme.Divider, 0.6f);  // 333333
    // 그림이 없을 때만 쓰는 색
    private static readonly Color PanelColor = UITheme.Panel;   // 151515
    private static readonly Color TrackColor = UITheme.Line;          // 3F3F3F
    private static readonly Color OnFillColor = UITheme.OnFill;         // 2F2F2F

    // 그림 경로 (Resources 기준)
    private const string ArtFolder = "Illusts/UI/Settings/";

    private GameObject panel;
    private RectTransform contentArea;
    private readonly Dictionary<Category, GameObject> pages = new Dictionary<Category, GameObject>();
    private readonly Dictionary<Category, TMP_Text> tabLabels = new Dictionary<Category, TMP_Text>();
    private readonly Dictionary<Category, Image> tabUnderlines = new Dictionary<Category, Image>();
    private readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();

    private TMP_Text fontPreviewText;
    private Button mainMenuButton;
    private GameObject confirmDialog;   // "정말 나가시겠습니까?" 확인 창 (화면 가운데)

    // 확인 창 안의 부품들. 글자 높이를 재서 다시 쌓으려면(LayoutConfirmDialog) 들고 있어야 한다.
    private RectTransform confirmBox;
    private TMP_Text confirmTitle;
    private TMP_Text confirmBody;
    private RectTransform confirmCancelRt;
    private RectTransform confirmOkRt;

    // 열 때마다 모든 항목을 현재 설정값으로 다시 맞추기 위한 갱신 함수 목록.
    private readonly List<System.Action> refreshActions = new List<System.Action>();

    // 다른 스크립트가 "지금 설정 창이 열려 있나?"를 확인할 때 쓴다.
    public bool IsOpen => panel != null && panel.activeSelf;

    // 닫기(돌아가기) 버튼을 눌렀을 때 대신 실행할 동작.
    // 타이틀에서 들어온 독립 설정 화면처럼 "닫으면 이전 화면으로 돌아가야" 하는 경우에 쓴다.
    public System.Action onClose;

    [Header("메인 화면 씬 이름")]
    public string titleSceneName = "Title";

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }

        Build();
        if (panel != null) panel.SetActive(false);
    }

    // ---------------------------------------------------------------------------------
    // 여닫기
    // ---------------------------------------------------------------------------------
    public void Open()
    {
        if (panel == null) return;

        RefreshAllControls();

        if (confirmDialog != null) confirmDialog.SetActive(false);

        ShowCategory(Category.Sound);

        panel.SetActive(true);
    }

    public void Close()
    {
        if (onClose != null)
        {
            onClose.Invoke();
            return;
        }
        HidePanel();
    }

    // 콜백을 거치지 않고 무조건 화면에서 감춘다.
    public void HidePanel()
    {
        // 크레딧은 설정 창 위에 겹쳐 뜨는 별도 창이라, 설정만 끄면 크레딧이 혼자 떠 있게 된다.
        // 그래서 함께 내린다.
        if (CreditsPanelUI.Instance != null) CreditsPanelUI.Instance.Close();

        if (panel != null) panel.SetActive(false);
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    // 타이틀에서 들어온 독립 설정 화면에서는 이미 타이틀에 있는 셈이므로
    // "메인 화면으로" 버튼이 필요 없다. 그럴 때 숨긴다.
    public void SetMainMenuButtonVisible(bool visible)
    {
        if (mainMenuButton != null) mainMenuButton.gameObject.SetActive(visible);
    }

    // ---------------------------------------------------------------------------------
    // 화면 만들기
    // ---------------------------------------------------------------------------------
    private void Build()
    {
        Canvas canvas = UILayers.RootCanvas();
        if (canvas == null)
        {
            Debug.LogError("[SettingsPanelUI] 씬에 Canvas가 없어 설정 화면을 만들 수 없습니다.");
            return;
        }

        // ----- 창 (화면 전체를 덮는 검은 막 97% + 퀵바 창 층 + Esc) -----
        // 설정 화면 뒤의 게임 화면(흰 선화)이 비쳐 보이면 글자가 읽기 어려워서 거의 가린다.
        // Esc: 확인 창이 떠 있으면 확인 창만 닫고(BuildConfirmDialog에서 등록), 아니면 설정을 닫는다
        // ([돌아가기]와 같음). 확인 창이 나중에 열리므로 ModalStack이 확인 창부터 닫아 준다.
        panel = CreateWindow(canvas.transform, "SettingsPanel", UILayer.Panel, Close);

        // ----- 패널 바탕 (SettingsPanel.png 을 쓰지 않고 코드로 그린다) -----
        //
        // ===== 왜 그림을 안 쓰나 (모서리가 어긋나던 원인) =====
        // 예전에는 1440x1080 짜리 SettingsPanel.png 를 뒤에 한 장 깔고, 그 위에 도트
        // 테두리만 그렸다. 그런데 그림 속 패널은 모서리가 "직각"인 직사각형인데
        // 도트 테두리는 모서리를 계단으로 "깎는다". 두 모양이 달라서, 깎여 나간
        // 삼각형 자리에 그림의 직각 모서리가 1px씩 삐져나와 지저분하게 보였다.
        //
        // 그림을 조사해 보니 들어 있는 것이 이게 전부였다:
        //   - 단색 #151515 바탕            -> PanelColor (아래 boxImg.color)
        //   - 사방 1px #464646 테두리      -> 도트 테두리가 대신한다 (UIKit.PixelOutline)
        //   - #A1A1A1 강조선 120x3 (위)    -> 아래 TopAccent
        //   - #333333 구분선 2개 (188/666) -> 아래 TabDivider / FooterDivider
        //   - 바깥쪽 흐릿한 그림자          -> 뒤에 검은 막이 97%로 깔려 있어 어차피 안 보인다
        // 전부 코드로 그릴 수 있어서, 바탕과 테두리를 같은 도트 상자 모양으로 맞췄다.
        // 그림 파일 자체는 지우지 않고 그대로 두었다.

        // ----- 가운데 패널 (글자/조작 칸을 얹는 자리) -----
        var box = new GameObject("Box", typeof(RectTransform), typeof(Image));
        box.transform.SetParent(panel.transform, false);
        var boxRt = box.GetComponent<RectTransform>();
        boxRt.anchorMin = boxRt.anchorMax = boxRt.pivot = new Vector2(0.5f, 0.5f);
        boxRt.sizeDelta = new Vector2(BoxWidth, BoxHeight);
        // 그림 속 패널은 화면 가운데보다 20px 아래(y140~940)에 있다.
        boxRt.anchoredPosition = new Vector2(0f, -(140f + BoxHeight / 2f - 540f));
        var boxImg = box.GetComponent<Image>();
        boxImg.color = PanelColor;
        boxImg.raycastTarget = false;

        // 창의 가장 바깥선: 창·버튼 공통 도트(픽셀아트) 테두리.
        // 바탕(MakePixelBox)과 바깥선(PixelOutline)이 "같은" 도트 상자 모양이어야
        // 모서리가 어긋나지 않는다. 둘 중 하나만 깎으면 위 주석의 그 문제가 다시 난다.
        UIKit.MakePixelBox(boxImg);        // 바탕 모서리를 계단으로 깎는다
        UIKit.PixelOutline(boxRt, UITheme.Line);

        // 예전에 그림(SettingsPanel.png)에 그려져 있던 선들.
        AddRect(box.transform, "TopAccent", Pad, 0f, 120f, 3f, Accent);
        AddRect(box.transform, "TabDivider", Pad, 188f, BoxWidth - Pad * 2f, 1f, RowLineColor);
        AddRect(box.transform, "FooterDivider", Pad, BoxHeight - ContentBottom, BoxWidth - Pad * 2f, 1f, RowLineColor);

        // ----- 머리말 -----
        var kicker = CreateLabel(box.transform, "Kicker", "SETTINGS", 14, TextAlignmentOptions.TopLeft);
        PlaceTopLeft(kicker.rectTransform, Pad, 44f, 300f, 20f);
        kicker.fontStyle = FontStyles.Bold;
        kicker.characterSpacing = 36f;
        kicker.color = KickerColor;

        var title = CreateLabel(box.transform, "Title", "환경설정", 36, TextAlignmentOptions.TopLeft);
        PlaceTopLeft(title.rectTransform, Pad, 62f, 500f, 54f);
        title.fontStyle = FontStyles.Bold;
        title.color = TitleColor;

        // ----- 위쪽 탭 -----
        BuildTabBar(box.transform);

        // ----- 가운데: 조절 항목 영역 -----
        var content = new GameObject("Content", typeof(RectTransform));
        content.transform.SetParent(box.transform, false);
        contentArea = content.GetComponent<RectTransform>();
        contentArea.anchorMin = new Vector2(0f, 0f);
        contentArea.anchorMax = new Vector2(1f, 1f);
        contentArea.offsetMin = new Vector2(Pad, ContentBottom + 12f);
        contentArea.offsetMax = new Vector2(-Pad, -ContentTop);

        BuildSoundPage();
        BuildDisplayPage();
        BuildTextPage();
        BuildInfoPage();

        // ----- 아래쪽 버튼 -----
        BuildFooter(box.transform);

        // ----- "메인 화면으로" 확인 창 (맨 위에 겹쳐 뜬다) -----
        BuildConfirmDialog(panel.transform);

        // 코드로 만든 글자는 기본 글꼴에 한글 글자 모양이 없어 깨진다.
        // 화면에서 한글이 잘 나오는 글꼴을 찾아 물려준다 (UIFontHelper.cs 참고).
        UIFontHelper.ApplyToChildren(panel);
    }

    // ===== 위쪽 탭 =====
    // 글자 폭만큼의 탭 세 개를 왼쪽부터 TabGap 간격으로 놓는다.
    // 고른 탭은 밝은 굵은 글자 + 글자 폭만큼의 밑줄.
    //
    // ===== 자리를 build 때 고정하지 않는 이유 =====
    // 예전에는 여기서 글자 폭을 한 번 재서 탭 상자 크기를 박아 두었다. 그런데 글자를
    // 만든 뒤에 FontManager가 설정값(글꼴·글씨 크기)에 맞춰 글자 크기를 다시 바꾼다.
    // 그러면 상자는 옛 크기 그대로인데 글자만 커져서 "텍스트"가 "텍스"+"트"로 접혔다.
    // 그래서 자리 잡기를 LayoutTabs로 빼고, 글자 크기가 바뀌면 다시 부른다.
    private static readonly Category[] TabOrder = { Category.Sound, Category.Display, Category.Text, Category.Info };
    private const float TabGap = 40f;        // 탭 사이 간격
    private const float TabHeight = 48f;     // 탭 높이 (밑줄 포함)
    private const float TabFontSize = 22f;   // 탭 글자 크기 (설정에서 더 키울 수 있다)

    private static string TabName(Category category) => category switch
    {
        Category.Sound => "사운드",
        Category.Display => "화면",
        Category.Text => "텍스트",
        _ => "정보",
    };

    private void BuildTabBar(Transform box)
    {
        foreach (Category category in TabOrder) CreateTabButton(box, category, TabName(category));
        LayoutTabs();
    }

    // 탭 버튼 하나를 만든다. 자리와 크기는 LayoutTabs가 정한다.
    private void CreateTabButton(Transform parent, Category category, string label)
    {
        var go = new GameObject($"Tab_{category}", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        var text = CreateLabel(go.transform, "Text", label, TabFontSize, TextAlignmentOptions.TopLeft);
        text.fontStyle = FontStyles.Bold;   // 폭을 굵은 글자 기준으로 잡아 고를 때 밀리지 않게

        // 반드시 한 줄로. 이게 없으면 상자보다 글자가 커졌을 때 글자가 접힌다.
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;

        UIFontHelper.Apply(text);
        Stretch(text.rectTransform);

        // 임시 크기. 바로 뒤 LayoutTabs가 글자 폭에 맞춰 다시 잡는다.
        PlaceTopLeft(go.GetComponent<RectTransform>(), Pad, TabTop, 10f, TabHeight);

        var bg = go.GetComponent<Image>();
        // 클릭만 받는 완전 투명. (Image는 알파 0이어도 클릭을 받는다)
        // 예전처럼 흰색 1%를 깔면 Linear 색 공간에서는 어두운 배경 위에 회색 네모로 보인다.
        bg.color = new Color(0f, 0f, 0f, 0f);
        bg.raycastTarget = true;

        // 선택 표시용 밑줄 (선택된 탭만 켜진다)
        var underline = new GameObject("Underline", typeof(RectTransform), typeof(Image));
        underline.transform.SetParent(go.transform, false);
        var uRt = underline.GetComponent<RectTransform>();
        uRt.anchorMin = new Vector2(0f, 0f);
        uRt.anchorMax = new Vector2(1f, 0f);
        uRt.pivot = new Vector2(0.5f, 0f);
        uRt.offsetMin = new Vector2(0f, 2f);
        uRt.offsetMax = new Vector2(0f, 4f);
        var uImg = underline.GetComponent<Image>();
        SetImage(uImg, "Tab_Underline", Accent);
        uImg.raycastTarget = false;

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = bg;
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => ShowCategory(category));

        tabLabels[category] = text;
        tabUnderlines[category] = uImg;
    }

    // ===== 탭 자리 잡기 =====
    // 각 탭을 지금 글자 폭에 맞춰 왼쪽부터 차례로 놓는다.
    // 글꼴이나 글씨 크기가 바뀌면 글자 폭이 달라지므로 그때마다 다시 부른다(LateUpdate).
    private float lastTabFontSize = -1f;

    private void LayoutTabs()
    {
        float x = Pad;
        foreach (Category category in TabOrder)
        {
            if (!tabLabels.TryGetValue(category, out var label) || label == null) continue;
            var rt = (RectTransform)label.transform.parent;

            // 폭은 항상 "굵은 글자" 기준으로 잰다.
            // 고른 탭만 굵어지는데 굵은 글자가 더 넓어서, 지금 상태 그대로 재면
            // 탭을 누를 때마다 오른쪽 탭들이 좌우로 밀린다.
            FontStyles style = label.fontStyle;
            label.fontStyle = FontStyles.Bold;
            // 넉넉한 폭을 주어 재는 도중에 줄이 접히지 않게 한다.
            float width = Mathf.Ceil(label.GetPreferredValues(label.text, 10000f, 0f).x) + 2f;
            label.fontStyle = style;

            PlaceTopLeft(rt, x, TabTop, width, TabHeight);
            x += width + TabGap;

            lastTabFontSize = label.fontSize;
        }
    }

    // 글씨 크기가 바뀌었는지 보고, 바뀌었으면 탭을 다시 늘어놓는다.
    //
    // 설정이 바뀔 때 FontManager가 화면의 모든 글자 크기를 바꾸는데, 그 시점이
    // 이 화면이 만들어지는 시점보다 뒤다. 그래서 "만들 때 한 번"으로는 부족하다.
    // 세 탭의 글자 크기는 항상 같으므로 하나만 보면 된다.
    private void LateUpdate()
    {
        if (!tabLabels.TryGetValue(TabOrder[0], out var first) || first == null) return;
        if (Mathf.Approximately(first.fontSize, lastTabFontSize)) return;
        LayoutTabs();
    }

    // 고른 탭의 내용만 보여주고, 탭 모양도 그에 맞게 바꾼다.
    private void ShowCategory(Category category)
    {
        foreach (var pair in pages)
        {
            if (pair.Value != null) pair.Value.SetActive(pair.Key == category);
        }

        foreach (var pair in tabLabels)
        {
            bool selected = pair.Key == category;
            if (pair.Value != null)
            {
                pair.Value.color = selected ? ActiveColor : DimColor;
                pair.Value.fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;
            }
            if (tabUnderlines.TryGetValue(pair.Key, out var underline) && underline != null)
            {
                underline.enabled = selected;
            }
        }
    }

    // ===== 아래쪽 버튼 =====
    //   왼쪽 : 메인 화면으로 (게임 도중에만 의미가 있다) / 종료하기
    //   오른쪽: 돌아가기 (주 버튼)
    private void BuildFooter(Transform box)
    {
        mainMenuButton = CreateFooterButton(box, "Btn_MainMenu", "메인 화면으로", Pad, primary: false, OnClickMainMenu);
        CreateFooterButton(box, "Btn_Quit", "종료하기", Pad + ButtonWidth + 16f, primary: false, OnClickQuit);
        CreateFooterButton(box, "Btn_Back", "돌아가기", BoxWidth - Pad - ButtonWidth, primary: true, Close);
    }

    private Button CreateFooterButton(Transform box, string name, string label, float x, bool primary,
                                      UnityEngine.Events.UnityAction onClick)
    {
        var btn = CreateButton(box, name, label, primary ? "Button_Primary" : "Button_Secondary",
                               primary ? Accent : new Color(0f, 0f, 0f, 0f), onClick);
        PlaceTopLeft(btn.GetComponent<RectTransform>(), x, BoxHeight - FooterButtonBottom - ButtonHeight, ButtonWidth, ButtonHeight);
        var text = btn.GetComponentInChildren<TMP_Text>();
        text.fontSize = 19;
        text.fontStyle = primary ? FontStyles.Bold : FontStyles.Normal;
        text.color = primary ? PrimaryTextColor : ButtonTextColor;
        return btn;
    }

    private void OnClickQuit()
    {
        // 에디터에서는 플레이 모드를 끄고, 실제 빌드에서는 애플리케이션을 종료한다.
        // (Application.Quit()은 에디터 플레이 모드에서 아무 효과가 없어서 분기한다)
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------------------------------------------------------------------------------
    // 탭별 조절 항목
    // ---------------------------------------------------------------------------------
    private void BuildSoundPage()
    {
        var page = CreatePage(Category.Sound);
        float y = 0f;

        y = CreateSliderRow(page, y, "전체 소리", 0f, 1f,
            () => Settings.masterVolume,
            v => SettingsManager.Instance.SetMasterVolume(v), percent: true);

        y = CreateSliderRow(page, y, "배경음악", 0f, 1f,
            () => Settings.bgmVolume,
            v => SettingsManager.Instance.SetBgmVolume(v), percent: true);

        y = CreateSliderRow(page, y, "효과음", 0f, 1f,
            () => Settings.sfxVolume,
            v => SettingsManager.Instance.SetSfxVolume(v), percent: true);

        CreateNoteRow(page, y, "전체 소리는 배경음악과 효과음 모두에 함께 적용됩니다.");
    }

    private void BuildDisplayPage()
    {
        var page = CreatePage(Category.Display);
        float y = 0f;

        y = CreateToggleRow(page, y, "창 모드",
            () => Settings.windowed,
            v => SettingsManager.Instance.SetWindowed(v));

        CreateNoteRow(page, y,
            "전체화면에서는 그림이 찌그러지지 않도록 좌우에 검은 여백이 생깁니다.\n"
            + "창 크기 변화는 빌드한 게임에서만 확인할 수 있습니다.");
    }

    private void BuildTextPage()
    {
        var page = CreatePage(Category.Text);
        float y = 0f;

        // ===== 글꼴 =====
        // 고를 수 있는 것은 도트(Neo둥근모)와 바탕 둘뿐이다. 바탕은 플레이어 컴퓨터에 설치된
        // 글꼴을 빌려 쓴다(FontManager 참고). 없는 컴퓨터도 있으니, 먼저 있는지 알아보고
        // 없으면 이름 뒤에 "(없음)"을 붙인다.
        // 예전에는 없는 글꼴을 골라도 화면이 아무 반응이 없어서(기본 글꼴이 그대로 보인다)
        // 플레이어는 설정이 고장난 줄 알았다. 경고는 콘솔에만 나가서 볼 수도 없었다.
        bool anyFontMissing = false;
        if (FontManager.Instance != null)
        {
            FontManager.Instance.ProbeFontAvailability();
            anyFontMissing = FontManager.Instance.AnyFontMissing();
        }

        y = CreateOptionRow(page, y, "글꼴", FontManager.FontOptionLabels,
            () => Settings.fontIndex,
            v => { SettingsManager.Instance.SetFontIndex(v); UpdateFontPreview(); });

        // 없는 글꼴이 하나라도 있을 때만 왜 그런지 알려 준다.
        if (anyFontMissing)
        {
            CreateNoteRow(page, y,
                $"{FontManager.MissingMark.Trim()} 표시된 글꼴은 이 컴퓨터에 설치되어 있지 않습니다.\n"
                + "고르면 기본 글꼴(도트)로 보입니다.");
            y += NoteHeight;
        }

        // (삭제됨) "글씨 크기" 슬라이더가 여기 있었다. 기능을 없앴다.
        // 미리보기 줄은 남겨 둔다 - 고른 글꼴이 실제로 어떻게 보이는지 알려 주는 역할이다.
        fontPreviewText = CreateNoteRow(page, y, "");
        y += NoteHeight;
        UpdateFontPreview();

        y = CreateOptionRow(page, y, "텍스트 속도", TextSpeedNames,
            () => Settings.textSpeedLevel,
            v => SettingsManager.Instance.SetTextSpeedLevel(v));

        y = CreateToggleRow(page, y, "자동 진행",
            () => Settings.autoAdvance,
            v => SettingsManager.Instance.SetAutoAdvance(v));

        CreateSliderRow(page, y, "자동 진행 대기시간", 0.2f, 5f,
            () => Settings.autoAdvanceDelay,
            v => SettingsManager.Instance.SetAutoAdvanceDelay(v),
            percent: false, suffix: "초");
    }

    // 읽는 것들(크레딧 등). 나중에 "버전", "이용 약관" 같은 줄을 여기에 더 붙이면 된다.
    private void BuildInfoPage()
    {
        var page = CreatePage(Category.Info);
        float y = 0f;

        y = CreateButtonRow(page, y, "크레딧", "보기", () => CreditsPanelUI.Show());

        CreateNoteRow(page, y,
            "크레딧에는 만든 사람들과 쓰인 글꼴의 라이선스가 함께 적혀 있습니다.");
    }

    private static readonly string[] TextSpeedNames = { "느리게", "보통", "빠르게", "즉시" };

    // 현재 설정값 묶음에 짧게 접근하기 위한 도우미.
    private GameSettings Settings =>
        SettingsManager.Instance != null ? SettingsManager.Instance.Current : new GameSettings();

    private GameObject CreatePage(Category category)
    {
        var page = new GameObject($"Page_{category}", typeof(RectTransform));
        page.transform.SetParent(contentArea, false);
        Stretch(page.GetComponent<RectTransform>());
        page.SetActive(false);
        pages[category] = page;
        return page;
    }

    // ---------------------------------------------------------------------------------
    // 항목 한 줄 만들기
    // ---------------------------------------------------------------------------------
    // 모든 항목은 "왼쪽에 이름, 오른쪽 끝에 조작 칸" 형태로 놓이고, 아래에 옅은 선이 그어진다.
    // 줄의 위쪽 y(항목 영역 위에서부터)를 받아서, 다음 줄이 시작할 y를 돌려준다.
    // 그래서 위에서부터 차곡차곡 쌓이고 겹치거나 잘릴 일이 없다.

    // controlWidth: 오른쪽 끝에 붙는 조작 칸의 폭.
    private RectTransform CreateRow(GameObject page, float y, string label, float controlWidth)
    {
        var go = new GameObject($"Row_{label}", typeof(RectTransform));
        go.transform.SetParent(page.transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, RowHeight);
        rt.anchoredPosition = new Vector2(0f, -y);

        var text = CreateLabel(go.transform, "Label", label, 22, TextAlignmentOptions.Left);
        var lRt = text.rectTransform;
        lRt.anchorMin = new Vector2(0f, 0f);
        lRt.anchorMax = new Vector2(1f, 1f);
        lRt.offsetMin = Vector2.zero;
        lRt.offsetMax = new Vector2(-(controlWidth + 20f), 0f);
        text.color = LabelColor;

        // 줄 아래 옅은 구분선
        var line = new GameObject("RowLine", typeof(RectTransform), typeof(Image));
        line.transform.SetParent(go.transform, false);
        var lineRt = line.GetComponent<RectTransform>();
        lineRt.anchorMin = new Vector2(0f, 0f);
        lineRt.anchorMax = new Vector2(1f, 0f);
        lineRt.pivot = new Vector2(0.5f, 0f);
        lineRt.offsetMin = Vector2.zero;
        lineRt.offsetMax = new Vector2(0f, 1f);
        var lineImg = line.GetComponent<Image>();
        lineImg.color = RowLineColor;
        lineImg.raycastTarget = false;

        // 조작 칸 (오른쪽 끝, 세로 가운데)
        var ctrl = new GameObject("Control", typeof(RectTransform));
        ctrl.transform.SetParent(go.transform, false);
        var cRt = ctrl.GetComponent<RectTransform>();
        cRt.anchorMin = cRt.anchorMax = new Vector2(1f, 0.5f);
        cRt.pivot = new Vector2(1f, 0.5f);
        cRt.sizeDelta = new Vector2(controlWidth, ControlHeight);
        cRt.anchoredPosition = Vector2.zero;
        return cRt;
    }

    // 슬라이더 한 줄: [────●─────] 100%
    private float CreateSliderRow(GameObject page, float y, string label, float min, float max,
                                  System.Func<float> getter, System.Action<float> setter,
                                  bool percent, string suffix = "")
    {
        var ctrl = CreateRow(page, y, label, SliderTrackWidth + 20f + SliderValueWidth);

        var valueLabel = CreateLabel(ctrl, "Value", "", 18, TextAlignmentOptions.Right);
        var vRt = valueLabel.rectTransform;
        vRt.anchorMin = new Vector2(1f, 0f);
        vRt.anchorMax = new Vector2(1f, 1f);
        vRt.pivot = new Vector2(1f, 0.5f);
        vRt.sizeDelta = new Vector2(SliderValueWidth, 0f);
        vRt.anchoredPosition = Vector2.zero;
        valueLabel.color = LabelColor;

        var slider = CreateSlider(ctrl, min, max);
        var sRt = slider.GetComponent<RectTransform>();
        sRt.anchorMin = new Vector2(0f, 0f);
        sRt.anchorMax = new Vector2(0f, 1f);
        sRt.pivot = new Vector2(0f, 0.5f);
        sRt.sizeDelta = new Vector2(SliderTrackWidth, 0f);
        sRt.anchoredPosition = Vector2.zero;

        System.Action<float> updateLabel = v =>
            valueLabel.text = percent ? $"{Mathf.RoundToInt(v * 100f)}%" : $"{v:0.0}{suffix}";

        slider.onValueChanged.RemoveAllListeners();
        slider.onValueChanged.AddListener(v =>
        {
            if (SettingsManager.Instance == null) return;
            setter(v);
            updateLabel(v);
        });

        refreshActions.Add(() =>
        {
            float v = getter();
            slider.SetValueWithoutNotify(v);
            updateLabel(v);
        });
        return y + RowHeight;
    }

    // 켜고 끄는 한 줄: [ 꺼짐 ][ 켜짐 ] 두 칸 중 지금 상태 쪽이 강조된다.
    private float CreateToggleRow(GameObject page, float y, string label,
                                  System.Func<bool> getter, System.Action<bool> setter)
    {
        var ctrl = CreateRow(page, y, label, ToggleSegWidth * 2f + ToggleSegGap);

        var off = CreateSegment(ctrl, "Off", "꺼짐", 0f, () => setter(false));
        var on = CreateSegment(ctrl, "On", "켜짐", ToggleSegWidth + ToggleSegGap, () => setter(true));

        System.Action refresh = () =>
        {
            bool value = getter();
            StyleSegment(off, !value);
            StyleSegment(on, value);
        };

        off.onClick.AddListener(() => refresh());
        on.onClick.AddListener(() => refresh());
        refreshActions.Add(refresh);
        return y + RowHeight;
    }

    private Button CreateSegment(RectTransform parent, string name, string label, float x, System.Action apply)
    {
        var btn = CreateButton(parent, name, label, "Toggle_Off", new Color(0f, 0f, 0f, 0f), () =>
        {
            if (SettingsManager.Instance == null) return;
            apply();
        });
        var rt = btn.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.sizeDelta = new Vector2(ToggleSegWidth, 0f);
        rt.anchoredPosition = new Vector2(x, 0f);
        btn.GetComponentInChildren<TMP_Text>().fontSize = 18;
        return btn;
    }

    // 고른 칸: 채워진 칸 + 밝은 굵은 글자 / 안 고른 칸: 테두리만 + 흐린 글자
    private void StyleSegment(Button seg, bool selected)
    {
        var img = seg.GetComponent<Image>();
        SetImage(img, selected ? "Toggle_On" : "Toggle_Off", selected ? OnFillColor : new Color(0f, 0f, 0f, 0f));
        var text = seg.GetComponentInChildren<TMP_Text>();
        text.color = selected ? ActiveColor : DimColor;
        text.fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;
    }

    // 목록에서 고르는 한 줄: [◀]   보통   [▶]
    //
    // 드롭다운(TMP_Dropdown) 대신 화살표 방식을 쓰는 이유: 드롭다운은 펼침 목록을 코드로
    // 일일이 조립해야 하는데, 그 과정에서 목록이 화면 밖으로 삐져나가거나 잘리는 문제가
    // 잦았다. 항목이 서너 개뿐이라 화살표로 넘기는 편이 만들기도 간단하고 잘릴 일도 없다.
    private float CreateOptionRow(GameObject page, float y, string label, string[] options,
                                  System.Func<int> getter, System.Action<int> setter)
    {
        float arrowW = ControlHeight;
        var ctrl = CreateRow(page, y, label, arrowW * 2f + OptionValueWidth);

        var valueLabel = CreateLabel(ctrl, "Value", "", 20, TextAlignmentOptions.Center);
        var vRt = valueLabel.rectTransform;
        vRt.anchorMin = new Vector2(0f, 0f);
        vRt.anchorMax = new Vector2(0f, 1f);
        vRt.pivot = new Vector2(0f, 0.5f);
        vRt.sizeDelta = new Vector2(OptionValueWidth, 0f);
        vRt.anchoredPosition = new Vector2(arrowW, 0f);
        valueLabel.fontStyle = FontStyles.Bold;
        valueLabel.color = ActiveColor;

        System.Action refresh = () =>
        {
            int i = Mathf.Clamp(getter(), 0, options.Length - 1);
            valueLabel.text = options[i];
        };

        CreateArrowButton(ctrl, "Prev", "◀", 0f, () =>
        {
            if (SettingsManager.Instance == null) return;
            setter((getter() - 1 + options.Length) % options.Length);
            refresh();
        });
        CreateArrowButton(ctrl, "Next", "▶", arrowW + OptionValueWidth, () =>
        {
            if (SettingsManager.Instance == null) return;
            setter((getter() + 1) % options.Length);
            refresh();
        });

        refreshActions.Add(refresh);
        return y + RowHeight;
    }

    private void CreateArrowButton(RectTransform parent, string name, string glyph, float x, UnityEngine.Events.UnityAction onClick)
    {
        var btn = CreateButton(parent, name, glyph, "Option_ArrowBox", new Color(0f, 0f, 0f, 0f), onClick);
        var rt = btn.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.sizeDelta = new Vector2(ControlHeight, 0f);
        rt.anchoredPosition = new Vector2(x, 0f);
        var text = btn.GetComponentInChildren<TMP_Text>();
        text.fontSize = 14;
        text.color = ButtonTextColor;
    }

    // 누르면 다른 화면이 열리는 한 줄: 크레딧            [ 보기 ]
    // 값을 고치는 게 아니라 창을 띄우기만 하므로 refreshActions에 넣지 않는다
    // (열 때마다 다시 맞출 값이 없다).
    private float CreateButtonRow(GameObject page, float y, string label, string buttonLabel,
                                  UnityEngine.Events.UnityAction onClick)
    {
        var ctrl = CreateRow(page, y, label, ToggleSegWidth);

        // 꺼짐/켜짐 칸(Toggle_Off)과 같은 그림을 써서 다른 줄의 조작 칸과 톤을 맞춘다.
        var btn = CreateButton(ctrl, "Open", buttonLabel, "Toggle_Off", new Color(0f, 0f, 0f, 0f), onClick);
        var rt = btn.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.sizeDelta = new Vector2(ToggleSegWidth, 0f);
        rt.anchoredPosition = Vector2.zero;

        var text = btn.GetComponentInChildren<TMP_Text>();
        text.fontSize = 18;
        text.color = ActiveColor;

        return y + RowHeight;
    }

    // 안내 문구 (조작 요소 없음). 두 줄까지 들어간다.
    private TMP_Text CreateNoteRow(GameObject page, float y, string text)
    {
        var go = new GameObject("Note", typeof(RectTransform));
        go.transform.SetParent(page.transform, false);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, NoteHeight);
        rt.anchoredPosition = new Vector2(0f, -(y + 12f));

        var note = go.AddComponent<TextMeshProUGUI>();
        note.text = text;
        note.fontSize = 16;
        note.alignment = TextAlignmentOptions.TopLeft;
        note.color = HintColor;
        note.raycastTarget = false;
        return note;
    }

    // 고른 글꼴이 실제로 어떻게 보이는지 보여주는 한 줄.
    // 글꼴 자체는 FontManager가 화면의 모든 글자에 입히므로(이 줄도 포함) 여기서는
    // 문장과 글꼴 이름만 채워 둔다.
    private void UpdateFontPreview()
    {
        if (fontPreviewText == null) return;

        int i = Settings.fontIndex;
        string name = i >= 0 && i < FontManager.FontOptionNames.Length
            ? FontManager.FontOptionNames[i]
            : FontManager.FontOptionNames[0];

        fontPreviewText.text = $"미리보기 ({name}) — 다시 만난 그 애는 여전히 정의의 용사를 말했다.";
    }

    private void RefreshAllControls()
    {
        foreach (var action in refreshActions) action?.Invoke();
        UpdateFontPreview();
    }

    // ---------------------------------------------------------------------------------
    // 메인 화면으로
    // ---------------------------------------------------------------------------------
    // 저장하지 않은 진행 상황이 날아가므로 바로 나가지 않고, 화면 가운데에 확인 창을 띄운다.
    // (예전에는 버튼 글자를 "정말 나가시겠습니까?"로 바꾸는 방식이라 눈에 잘 띄지 않았다)
    private void OnClickMainMenu()
    {
        if (confirmDialog == null)
        {
            GoToMainMenu();
            return;
        }
        confirmDialog.SetActive(true);
        confirmDialog.transform.SetAsLastSibling();

        // 창을 만든 뒤에 글꼴/글씨 크기가 바뀌었을 수 있으므로, 띄울 때마다 다시 쌓는다.
        // (여기서는 FontManager가 이미 글꼴을 입힌 뒤라 실제 크기로 잴 수 있다)
        LayoutConfirmDialog();
    }

    private void GoToMainMenu()
    {
        if (confirmDialog != null) confirmDialog.SetActive(false);

        if (SavePointManager.Instance != null) SavePointManager.Instance.ResetForNewGame();
        if (SaveManager.Instance != null) SaveManager.Instance.SetActiveSave(null);
        if (GameFlowManager.Instance != null) GameFlowManager.Instance.ResetForNewGame();

        HidePanel();
        UnityEngine.SceneManagement.SceneManager.LoadScene(titleSceneName);
    }

    // ===== 확인 창 =====
    //   [설정 화면 위를 덮는 어두운 막]
    //     [가운데 상자 520x260]
    //        메인 화면으로 나가시겠습니까?
    //        저장하지 않은 진행 상황은 사라집니다.
    //                         [취소] [나가기]
    // ===== 왜 가로를 600까지 넓혔나 =====
    // 도트 글꼴을 쓰면 FontManager.SnapToPixelGrid가 글씨 크기를 16의 배수로 맞춘다.
    // 제목에 적어 둔 24는 실제로는 32로 올라간다(round(24/16)=2). 한글은 글자 하나가
    // 글씨 크기만큼 넓어서, "메인 화면으로 나가시겠습니까?"는 32px에서 약 465px를 쓴다.
    // 예전 가로 520(안쪽 440)으로는 모자라 두 줄이 되었고, 그 둘째 줄이 아래 설명 글자와
    // 겹쳤다. 600(안쪽 520)이면 한 줄에 들어간다.
    private const float ConfirmWidth = 600f;

    // 최소 높이. 글자가 길어지면 LayoutConfirmDialog가 이보다 키운다.
    private const float ConfirmMinHeight = 260f;
    private const float ConfirmPad = 40f;
    private const float ConfirmButtonWidth = 180f;

    // 세로로 쌓는 간격 (상자 위 -> 제목 -> 설명 -> 버튼)
    private const float ConfirmTitleTop = 44f;    // 상자 위에서 제목까지
    private const float ConfirmTitleGap = 14f;    // 제목 아래 -> 설명
    private const float ConfirmBodyGap = 26f;     // 설명 아래 -> 버튼

    private void BuildConfirmDialog(Transform parent)
    {
        confirmDialog = new GameObject("ConfirmMainMenu", typeof(RectTransform), typeof(Image));
        confirmDialog.transform.SetParent(parent, false);
        Stretch(confirmDialog.GetComponent<RectTransform>());
        var dim = confirmDialog.GetComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.6f);
        dim.raycastTarget = true;   // 뒤의 설정 화면이 눌리지 않게 막는다

        var box = new GameObject("Box", typeof(RectTransform), typeof(Image), typeof(Outline));
        box.transform.SetParent(confirmDialog.transform, false);
        var boxRt = box.GetComponent<RectTransform>();
        boxRt.anchorMin = boxRt.anchorMax = boxRt.pivot = new Vector2(0.5f, 0.5f);
        boxRt.sizeDelta = new Vector2(ConfirmWidth, ConfirmMinHeight);
        boxRt.anchoredPosition = Vector2.zero;
        confirmBox = boxRt;
        var boxImg = box.GetComponent<Image>();
        boxImg.color = new Color(PanelColor.r, PanelColor.g, PanelColor.b, 1f);
        boxImg.raycastTarget = true;
        // 1px 테두리 (패널 그림의 테두리 색)
        var outline = box.GetComponent<Outline>();
        outline.effectColor = new Color(0.274f, 0.274f, 0.274f);   // 464646 (UITheme.LineStrong)
        outline.effectDistance = new Vector2(1f, -1f);

        AddRect(box.transform, "TopAccent", ConfirmPad, 0f, 120f, 3f, Accent);

        confirmTitle = CreateLabel(box.transform, "Title", "메인 화면으로 나가시겠습니까?", 24, TextAlignmentOptions.TopLeft);
        confirmTitle.fontStyle = FontStyles.Bold;
        confirmTitle.color = TitleColor;

        confirmBody = CreateLabel(box.transform, "Body", "저장하지 않은 진행 상황은 사라집니다.", 17, TextAlignmentOptions.TopLeft);
        confirmBody.color = HintColor;

        var cancel = CreateButton(box.transform, "Btn_Cancel", "취소", "Button_Secondary", new Color(0f, 0f, 0f, 0f),
                                  () => confirmDialog.SetActive(false));
        confirmCancelRt = cancel.GetComponent<RectTransform>();

        var ok = CreateButton(box.transform, "Btn_Confirm", "나가기", "Button_Primary", Accent, GoToMainMenu);
        confirmOkRt = ok.GetComponent<RectTransform>();
        var okText = ok.GetComponentInChildren<TMP_Text>();
        okText.fontStyle = FontStyles.Bold;
        okText.color = PrimaryTextColor;

        // 자리는 고정 좌표가 아니라 실제 글자 높이를 재서 정한다 (아래 LayoutConfirmDialog).
        LayoutConfirmDialog();

        confirmDialog.SetActive(false);
        ModalStack.Register(confirmDialog, () => confirmDialog.SetActive(false));
    }

    // ===== 확인 창 안을 다시 쌓는다 =====
    //
    // 왜 고정 좌표를 쓰지 않는가:
    // 예전에는 제목을 y=44, 설명을 y=92에 숫자로 박아 두었다. 그런데 도트 글꼴일 때는
    // FontManager.SnapToPixelGrid가 글씨 크기를 16의 배수로 바꿔서(24 -> 32) 코드에 적은
    // 값 그대로 나오지 않는다. 그래서 제목이 두 줄이 되는 순간 둘째 줄이 설명 글자를 덮어썼다.
    //
    // 이제는 TMP에게 "이 가로폭에서 이 글자가 몇 픽셀 높이가 되냐"를 직접 물어보고
    // (GetPreferredValues) 그 높이만큼 아래로 내려가며 쌓는다. 글꼴이 바뀌어도 겹치지 않고,
    // 필요하면 상자 자체가 세로로 늘어난다.
    private void LayoutConfirmDialog()
    {
        if (confirmBox == null || confirmTitle == null || confirmBody == null) return;

        float inner = ConfirmWidth - ConfirmPad * 2f;

        // 두 번째 인수가 가로 제한이다. 이 폭에서 줄바꿈이 몇 번 일어나는지까지 계산해 준다.
        float titleH = Mathf.Ceil(confirmTitle.GetPreferredValues(confirmTitle.text, inner, 0f).y);
        float bodyH = Mathf.Ceil(confirmBody.GetPreferredValues(confirmBody.text, inner, 0f).y);

        float y = ConfirmTitleTop;
        PlaceTopLeft(confirmTitle.rectTransform, ConfirmPad, y, inner, titleH);

        y += titleH + ConfirmTitleGap;
        PlaceTopLeft(confirmBody.rectTransform, ConfirmPad, y, inner, bodyH);

        y += bodyH + ConfirmBodyGap;
        if (confirmCancelRt != null)
            PlaceTopLeft(confirmCancelRt, ConfirmWidth - ConfirmPad - ConfirmButtonWidth * 2f - 12f,
                         y, ConfirmButtonWidth, ButtonHeight);
        if (confirmOkRt != null)
            PlaceTopLeft(confirmOkRt, ConfirmWidth - ConfirmPad - ConfirmButtonWidth,
                         y, ConfirmButtonWidth, ButtonHeight);

        // 버튼 아래로 여백(ConfirmPad)까지 넣은 높이. 짧으면 최소 높이를 쓴다.
        float needed = y + ButtonHeight + ConfirmPad;
        confirmBox.sizeDelta = new Vector2(ConfirmWidth, Mathf.Max(ConfirmMinHeight, needed));
    }

    // ---------------------------------------------------------------------------------
    // 기본 부품 만들기
    // ---------------------------------------------------------------------------------
    private Sprite LoadSprite(string name)
    {
        if (spriteCache.TryGetValue(name, out var cached)) return cached;
        var sprite = Resources.Load<Sprite>(ArtFolder + name);
        spriteCache[name] = sprite;
        return sprite;
    }

    // 그림이 있으면 그림을, 없으면 fallbackColor 색 도형을 쓴다.
    // (그림이 없을 때 투명색이면 버튼 테두리가 안 보이므로 옅은 선 색으로 바꿔 준다)
    private void SetImage(Image img, string spriteName, Color fallbackColor)
    {
        // 버튼·토글처럼 모양이 "상자"일 뿐인 부품은 그림 대신 도트 상자로 그린다 (UIKit.TryPixelBoxPart).
        if (UIKit.TryPixelBoxPart(img, spriteName)) return;

        var sprite = LoadSprite(spriteName);
        img.sprite = sprite;
        img.type = Image.Type.Simple;
        if (sprite != null)
        {
            img.color = Color.white;
        }
        else
        {
            img.color = fallbackColor.a > 0f ? fallbackColor : new Color(TrackColor.r, TrackColor.g, TrackColor.b, 0.35f);
        }
    }

    private TMP_Text CreateLabel(Transform parent, string name, string text,
                                 float fontSize, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = align;
        tmp.color = LabelColor;
        tmp.raycastTarget = false;
        return tmp;
    }

    // 그림 한 장짜리 버튼. 마우스를 올리면 살짝 밝아지고 누르면 살짝 어두워진다.
    private Button CreateButton(Transform parent, string name, string label, string spriteName, Color fallbackColor,
                                UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        var bg = go.GetComponent<Image>();
        SetImage(bg, spriteName, fallbackColor);
        bg.raycastTarget = true;   // 이게 꺼져 있으면 버튼이 눌리지 않는다

        var textGo = new GameObject("Text", typeof(RectTransform));
        textGo.transform.SetParent(go.transform, false);
        Stretch(textGo.GetComponent<RectTransform>());
        var tmp = textGo.AddComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = 19;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = ButtonTextColor;
        tmp.raycastTarget = false;

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = bg;
        btn.transition = Selectable.Transition.ColorTint;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        // 마우스 올림·누름 틴트도 무채색으로 (예전엔 푸른빛 흰색이었다).
        colors.highlightedColor = new Color(0.936f, 0.936f, 0.936f);
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color(0.756f, 0.756f, 0.756f);
        colors.colorMultiplier = 1f;
        btn.colors = colors;

        if (onClick != null) btn.onClick.AddListener(onClick);
        return btn;
    }

    // 슬라이더: 가는 막대(Slider_Track) + 채워진 부분(Slider_Fill) + 동그란 손잡이(Slider_Knob).
    private Slider CreateSlider(Transform parent, float min, float max)
    {
        var go = new GameObject("Slider", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var slider = go.AddComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.direction = Slider.Direction.LeftToRight;

        // 막대
        var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(go.transform, false);
        var bgRt = bg.GetComponent<RectTransform>();
        bgRt.anchorMin = new Vector2(0f, 0.5f);
        bgRt.anchorMax = new Vector2(1f, 0.5f);
        bgRt.pivot = new Vector2(0.5f, 0.5f);
        bgRt.sizeDelta = new Vector2(0f, 2f);
        bgRt.anchoredPosition = Vector2.zero;
        var bgImg = bg.GetComponent<Image>();
        SetImage(bgImg, "Slider_Track", TrackColor);

        // 채워지는 부분
        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(go.transform, false);
        var faRt = fillArea.GetComponent<RectTransform>();
        faRt.anchorMin = new Vector2(0f, 0.5f);
        faRt.anchorMax = new Vector2(1f, 0.5f);
        faRt.pivot = new Vector2(0.5f, 0.5f);
        faRt.sizeDelta = new Vector2(0f, 2f);
        faRt.anchoredPosition = Vector2.zero;

        var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(fillArea.transform, false);
        var fRt = fill.GetComponent<RectTransform>();
        fRt.anchorMin = Vector2.zero;
        fRt.anchorMax = Vector2.one;
        fRt.offsetMin = Vector2.zero;
        fRt.offsetMax = Vector2.zero;
        var fillImg = fill.GetComponent<Image>();
        SetImage(fillImg, "Slider_Fill", Accent);

        // 손잡이 (막대 양 끝에서 손잡이 반지름만큼 안쪽까지 움직인다)
        var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(go.transform, false);
        var haRt = handleArea.GetComponent<RectTransform>();
        // 높이 0인 가로 띠로 둔다. Slider가 손잡이를 이 영역의 위아래 끝까지 세로로 늘리기 때문에,
        // 영역 높이를 0으로 해야 손잡이가 sizeDelta(20x20) 그대로 동그랗게 나온다.
        haRt.anchorMin = new Vector2(0f, 0.5f);
        haRt.anchorMax = new Vector2(1f, 0.5f);
        haRt.pivot = new Vector2(0.5f, 0.5f);
        haRt.sizeDelta = Vector2.zero;
        haRt.anchoredPosition = Vector2.zero;

        var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handle.transform.SetParent(handleArea.transform, false);
        var hRt = handle.GetComponent<RectTransform>();
        hRt.anchorMin = new Vector2(0f, 0.5f);
        hRt.anchorMax = new Vector2(0f, 0.5f);
        hRt.sizeDelta = new Vector2(20f, 20f);
        var hImg = handle.GetComponent<Image>();
        SetImage(hImg, "Slider_Knob", TitleColor);
        hImg.preserveAspect = true;

        slider.fillRect = fRt;
        slider.handleRect = hRt;
        slider.targetGraphic = hImg;

        return slider;
    }

    private void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
