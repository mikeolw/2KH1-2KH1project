using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using static UIKit;   // CreateText, PlaceTopLeft, AddRect, Stretch ... (UIKit.cs)

// =====================================================================================
// 핸드폰 UI - 퀵바의 폰 버튼을 누르면 열리는 화면 (씬에 미리 만들어두지 않고 코드로 그린다)
// =====================================================================================
// ===== 디자인 =====
// 2000년대 고급 폴더폰(검은 몸체 + 금색 테두리/경첩/글씨)을 펼친 모습. 위 덮개는 화면,
// 가운데는 경첩, 아래 몸체는 둥근 방향키 + 소프트키/통화/종료 + 숫자 키. (조사 오브젝트 그림과 맞춤)
//   화면 : 상태 표시줄(안테나/배터리) / 제목줄 / 내용 / 소프트키 줄(왼쪽 "선택", 오른쪽 "닫기"·"뒤로")
//   내용 : 메인 메뉴(앱 아이콘 3열 x 4줄) / 앱 화면(공통 틀) / 전화 걸기(키패드로 누른 번호)
//   키패드: 통화 · 종료 + 숫자 0~9, *, #
//
// ===== 지금 단계 =====
// 앱 아이콘을 누르면 앱 화면으로 넘어가지만, 내용은 아직 없다("기록이 없습니다").
// 문자/통화기록 등의 실제 내용은 나중에 CSV와 함께 ShowApp()의 앱 화면에 붙인다.
// 키패드는 진짜 버튼이라 누르면 번호가 화면에 찍힌다(통화는 아직 아무 일도 안 함).
// 나중에 번호/비밀번호 퍼즐을 붙이려면 OnKeyPressed()와 dialedNumber를 쓰면 된다.
//
// ===== 닫기 / 뒤로 =====
//   앱 화면·전화 걸기 : Esc 또는 소프트키 "뒤로" -> 메인 메뉴 (UIManager가 Esc를 HandleEscape에 먼저 넘긴다)
//   메인 메뉴         : Esc, 소프트키 "닫기", 핸드폰 바깥 클릭 -> 닫힘
//
// ===== 왜 캔버스에 직접 만드나 =====
// 씬의 PhonePanel은 내용 없는 빈 껍데기다. 캔버스 바로 아래에 화면을 직접 만들어 씬이 어떻게
// 짜여 있든 항상 같은 자리/크기로 뜨게 한다. GameBootstrap이 이 컴포넌트를 PhonePanel에 붙여준다.
//
// ===== 그림 =====
// 앱/키 아이콘: Assets/Resources/Illusts/UI/Phone/ (App_*.png, Key_Call/Key_End.png).
// 흰색 128px 선 아이콘이라 Image.color로 금색을 입힌다. 그림이 없으면 아이콘 자리만 비고 글자는 나온다.
// 몸체·키·화면 테두리는 에셋 없이 코드로 그린다. 전부 도트(픽셀아트)다:
// 모서리는 계단으로 깎은 9-slice 상자(UIKit.PixelBoxSprite), 방향키처럼 동그란 것은
// 도트로 찍은 원(UIKit.PixelCircleSprite), 눕힌 아래 몸체는 도트 격자에 맞춘 가로 띠
// (아래 "아래 몸체 눕히기" 단락). 알파가 중간값인 경계를 전혀 쓰지 않으므로 도트 글꼴
// 옆에서 겉돌지 않는다.
public class PhonePanelUI : MonoBehaviour
{
    public static PhonePanelUI Instance { get; private set; }

    private const string OverlayName = "__PhoneOverlay";
    private const string IconFolder = "Illusts/UI/Phone/";

    // ----- 크기 (캔버스 기준 1440x1080) -----
    // 폴더폰을 펼친 모습: 위 덮개(화면) / 경첩 / 아래 몸체(방향키 + 키패드).
    //
    //         ╭────────────╮     ← 덮개 (위 모서리가 크게 둥글다)
    //         │ ┌────────┐ │
    //         │ │  화면   │ │
    //         │ └────────┘ │
    //       ▐█▌════════════▐█▌   ← 경첩 (양 끝 금색)
    //        /[L]  (◎)  [R]\     ← 아래 몸체는 바닥에 눕힌 것처럼 원근으로 그린다:
    //       / [☎]       [⏻] \       경첩 쪽은 좁고 멀리, 아래로 올수록 넓고 가깝게,
    //      /  1    2    3    \      세로는 납작하게 (Tilt 참고)
    //      ╰─────────────────╯
    // 몸체를 눕혀서 생긴 세로 여유만큼 덮개(화면)를 길게 쓴다.
    private const float BodyWidth = 452f;          // 가장 넓은 곳 = 몸체 아래쪽 끝
    private const float Rim = 4f;                  // 금색 테두리 두께 = 도트 한 칸(DotUnit)

    // ===== 눕힌 몸체에서 "도트 한 칸"에 해당하는 평면 두께 =====
    // 아래 몸체는 세로로 BaseTiltSquash(0.6)배 눌리고, 경첩 쪽은 거기서 다시 약 0.94배
    // 더 줄어든다. 그래서 평면에서 4유닛(한 칸)짜리 가로선을 그어도 눕히면 2.3유닛,
    // 경첩 쪽에서는 1.7유닛밖에 안 된다. 도트 격자(4유닛)에 맞추면 반 칸 미만은
    // 0칸으로 뭉개져서 선이 아예 사라진다.
    //
    //   4 / (0.6 x 0.94) = 약 7.1유닛  ->  넉넉하게 8유닛(= 2칸)으로 잡는다
    //
    // 그래서 눕히는 몸체 안에서 "세로로 얇은 것"(테두리 안쪽 선, 옆면 테)은 이 두께를
    // 쓴다. 가로 방향은 눌리지 않으므로 그냥 Rim(4유닛)을 쓴다.
    private const float TiltDotUnit = 8f;
    private const float LidWidth = 384f, LidHeight = 620f;
    // 모서리 반지름(유닛). 도트로 바꾸면서 전보다 작게 잡았다.
    // 예전 값은 덮개 위 92 / 아래 24, 몸체 위 18 / 아래 92였는데, 계단으로 깎으니
    // 둥글다기보다 귀퉁이가 잘려 나간 것처럼 보여서 전체적으로 더 네모나게 줄였다.
    // 덮개 폭이 384유닛이라 반지름 40이면 한쪽 모서리가 폭의 10% 정도다.
    private const int LidTopRadius = 40, LidBottomRadius = 12;
    private const float HingeWidth = 400f, HingeHeight = 40f;
    private const float BaseTop = LidHeight + HingeHeight;          // 660
    private const float BaseFlatHeight = 470f;                      // 눕히기 전(평면) 높이
    private const int BaseTopRadius = 12, BaseBottomRadius = 40;
    private const float BaseTiltSquash = 0.6f;                      // 눕혔을 때 세로로 줄어드는 비율
    private const float BaseThickness = 28f;                        // 눕힌 몸체 아래로 보이는 옆면 두께
    private const float BodyHeight = BaseTop + BaseFlatHeight * BaseTiltSquash + BaseThickness;   // 970
    private const float ScreenX = 18f, ScreenY = 58f, ScreenW = 340f, ScreenH = 532f;  // 덮개 안 좌표 (안쪽 376x612)
    private const float StatusH = 30f, TitleH = 44f, SoftKeyH = 48f;

    // ----- 색 (검정 + 금색) -----
    // ===== 왜 반투명을 안 쓰나 =====
    // 예전에는 희미한 선을 금색에 알파를 섞어서(0.16 / 0.22 / 0.28 / 0.35 / 0.55 / 0.6 / 0.7)
    // 만들었다. 결과 색 자체는 불투명하니 흐려 보이지는 않지만, 금색 톤이 여덟 가지로
    // 늘어나서 도트 그림답지 않았다. 도트 그림은 쓰는 색을 아주 적게 잡는다.
    // 그래서 아래 세 단계로 줄이고, 희미한 선은 모두 GoldMid / GoldFaint로 통일했다.
    // (밑색은 BodyColor 0F0E0C 또는 ScreenColor 070707이고, 그 위에 예전 알파를 섞었을 때
    //  나오던 색을 그대로 적어 둔 것이다 - 눈에 보이는 결과는 거의 같다.)
    private static readonly Color Gold = new Color32(0xC9, 0xA7, 0x5A, 0xFF);       // 테두리·주요 선
    private static readonly Color GoldLight = new Color32(0xE6, 0xCF, 0x95, 0xFF);  // 반짝임·글자
    private static readonly Color GoldMid = new Color32(0x7F, 0x6A, 0x3B, 0xFF);    // 화면 테·제목줄·확인 링
    private static readonly Color GoldFaint = new Color32(0x3F, 0x35, 0x24, 0xFF);  // 구분선·속테두리
    private static readonly Color GoldDim = new Color32(0x8A, 0x74, 0x44, 0xFF);    // 방향 표시 점·종료 아이콘
    private static readonly Color BodyColor = new Color32(0x0F, 0x0E, 0x0C, 0xFF);
    private static readonly Color ScreenColor = new Color32(0x07, 0x07, 0x07, 0xFF);
    private static readonly Color KeyColor = new Color32(0x1B, 0x19, 0x15, 0xFF);
    private static readonly Color KeyHoverColor = new Color32(0x2A, 0x26, 0x1E, 0xFF);
    private static readonly Color KeyPressColor = new Color32(0x3B, 0x34, 0x27, 0xFF);

    // ----- 메인 메뉴의 앱 (3열, 왼쪽 위부터) -----
    // 사진첩·메모·일정·음성메모·시계·설정은 쓰지 않기로 해서 뺐다(아이콘 그림도 함께 정리).
    // 라디오도 뺐다 - PhoneRadio.csv와 함께 기능 자체를 없앴다.
    private static readonly (string id, string label)[] Apps =
    {
        ("CallLog", "통화기록"), ("Message", "문자"), ("Contacts", "연락처"),
        ("Email", "이메일"), ("Internet", "인터넷"),
    };

    // 키패드 숫자 키: (글자, 아래 작은 글자)
    private static readonly (string key, string sub)[] NumberKeys =
    {
        ("1", ""), ("2", "ABC"), ("3", "DEF"),
        ("4", "GHI"), ("5", "JKL"), ("6", "MNO"),
        ("7", "PQRS"), ("8", "TUV"), ("9", "WXYZ"),
        ("*", ""), ("0", "+"), ("#", ""),
    };

    private const int MaxDialDigits = 16;

    // Menu(메인) -> App(목록) -> Detail(한 건 펼쳐 보기). Dial은 키패드로 번호를 누를 때.
    private enum Page { Menu, App, Dial, Detail }

    private GameObject overlay;
    private RectTransform phoneRoot;
    private RectTransform lidRoot;      // 덮개 (열 때 경첩을 축으로 펼쳐진다)
    private CanvasGroup phoneGroup;
    private TMP_Text titleText;
    private TMP_Text leftSoftKeyText;
    private TMP_Text rightSoftKeyText;
    private GameObject menuPage, appPage, dialPage, detailPage;
    private RectTransform listContent;     // 목록이 쌓이는 곳 (세로로 길어지고 스크롤된다)
    private TMP_Text listEmptyText;        // 보여줄 게 없을 때
    private TMP_Text detailHeadText, detailBodyText;
    private ScrollRect listScroll, detailScroll;
    private string currentAppId = "";      // 지금 보고 있는 앱 (CallLog / Message / ...)
    private TMP_Text dialText;
    private Page page = Page.Menu;
    private string dialedNumber = "";

    private Coroutine openRoutine;

    // (삭제됨) roundedCache - 부드러운 둥근 모서리 그림을 반지름별로 기억해 두던 곳.
    // 지금은 UIKit의 도트 상자/도트 원을 쓰고, 캐시도 UIKit이 들고 있다 (SetRounded 참고).

    private void Awake()
    {
        Instance = this;
        HideOriginalPanelVisuals();

        BuildOverlay();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnEnable()
    {
        if (overlay == null) BuildOverlay();
        if (overlay == null) return;

        overlay.SetActive(true);
        UILayers.Place(overlay, UILayer.Panel);   // 퀵바 창 층 (UILayers.cs 참고)

        dialedNumber = "";
        ShowMenu();

        if (openRoutine != null) StopCoroutine(openRoutine);
        openRoutine = StartCoroutine(PlayOpenAnimation());
    }

    private void OnDisable()
    {
        if (openRoutine != null) { StopCoroutine(openRoutine); openRoutine = null; }
        if (overlay != null) overlay.SetActive(false);
    }

    // UIManager가 Esc를 받았을 때 먼저 묻는다. 앱 화면/전화 걸기면 메인 메뉴로 돌아가고 true.
    // 메인 메뉴면 false -> UIManager가 핸드폰을 닫는다.
    public bool HandleEscape()
    {
        if (!isActiveAndEnabled || page == Page.Menu) return false;
        if (page == Page.Detail) ReopenList();   // 펼쳐 보기 -> 목록 -> 메인 메뉴 순으로 한 단계씩
        else ShowMenu();
        return true;
    }

    // ---------------------------------------------------------------------------------
    // 화면 전환
    // ---------------------------------------------------------------------------------
    private void ShowMenu()
    {
        page = Page.Menu;
        SetPage("메인 메뉴", "선택", "닫기");
    }

    // 앱 화면. 앱마다 목록을 새로 채운다 (내용은 PhoneData.cs가 CSV에서 읽어온다).
    private void ShowApp(string id, string label)
    {
        page = Page.App;
        currentAppId = id;
        ClearList();

        switch (id)
        {
            case "CallLog":  FillCallLog();  break;
            case "Message":  FillMessages(); break;
            case "Contacts": FillContacts(); break;
            case "Email":    FillEmail();    break;
            case "Internet": FillInternet(); break;
        }

        bool empty = listContent.childCount == 0;
        listEmptyText.gameObject.SetActive(empty);
        listScroll.gameObject.SetActive(!empty);
        if (!empty) ScrollToTop(listScroll);

        // 고를 것은 전부 목록 안에 있으므로 왼쪽 소프트키는 "선택"으로 고정이다.
        SetPage(label, "선택", "뒤로");
    }

    // 문자/메일/인터넷에서 한 건을 펼쳐 본다.
    private void ShowDetail(string title, string head, string body)
    {
        page = Page.Detail;
        detailHeadText.text = head;
        detailBodyText.text = body;
        // 화면을 먼저 켜고 나서 높이를 잰다. 꺼져 있는 글자는 TMP가 모양을 만들어 두지
        // 않아서, 끈 채로 재면 글 높이가 0으로 나오거나 직전 글의 높이가 그대로 나온다.
        SetPage(title, "", "뒤로");
        LayoutDetail();
        ScrollToTop(detailScroll);
    }

    private void ShowDial()
    {
        page = Page.Dial;
        dialText.text = dialedNumber;
        SetPage("전화 걸기", "지우기", "뒤로");
    }

    private void SetPage(string title, string leftKey, string rightKey)
    {
        if (menuPage == null) return;
        menuPage.SetActive(page == Page.Menu);
        appPage.SetActive(page == Page.App);
        dialPage.SetActive(page == Page.Dial);
        detailPage.SetActive(page == Page.Detail);
        titleText.text = title;
        leftSoftKeyText.text = leftKey;
        rightSoftKeyText.text = rightKey;
        // 실제로 동작하는 소프트키만 밝게 (지금은 전화 걸기의 "지우기"뿐이다).
        leftSoftKeyText.color = page == Page.Dial ? GoldLight : GoldDim;
    }

    private void OnLeftSoftKey()
    {
        if (page != Page.Dial) return;
        PlayClick();
        if (dialedNumber.Length > 0) dialedNumber = dialedNumber.Substring(0, dialedNumber.Length - 1);
        dialText.text = dialedNumber;
    }

    private void OnRightSoftKey()
    {
        PlayClick();
        if (page == Page.Menu) gameObject.SetActive(false);   // 닫기 (UIManager는 이 패널이 켜져 있는지로 판단)
        else if (page == Page.Detail) ReopenList();           // 펼쳐 보기 -> 목록으로
        else ShowMenu();
    }

    // 펼쳐 보던 것을 닫고 보던 목록으로 되돌아간다.
    private void ReopenList()
    {
        string label = currentAppId;
        for (int i = 0; i < Apps.Length; i++)
            if (Apps[i].id == currentAppId) { label = Apps[i].label; break; }
        ShowApp(currentAppId, label);
    }

    private void OnAppPressed(string id, string label)
    {
        PlayClick();
        ShowApp(id, label);
    }

    // 숫자/*/# 키: 누른 번호를 화면에 찍는다.
    private void OnKeyPressed(string key)
    {
        PlayClick();
        if (dialedNumber.Length < MaxDialDigits) dialedNumber += key;
        ShowDial();
    }

    // 통화: 아직 연결할 상대가 없다. 나중에 번호 퍼즐을 붙일 자리.
    private void OnCallPressed()
    {
        PlayClick();
    }

    // 종료: 실제 폰처럼 누른 번호를 지우고 메인 메뉴로.
    private void OnEndPressed()
    {
        PlayClick();
        dialedNumber = "";
        ShowMenu();
    }

    private void PlayClick() => AudioManager.PlaySfx(AudioManager.Sfx.Click);

    // 주머니에서 꺼내듯 아래에서 짧게 올라오면서, 덮개가 경첩을 축으로 탁 펼쳐진다.
    // 일시정지 중에도 돌도록 unscaled 시간을 쓴다.
    private IEnumerator PlayOpenAnimation()
    {
        const float duration = 0.22f;
        const float startOffset = -140f;
        const float lidStartScale = 0.12f;   // 덮개가 거의 접힌 상태에서 시작
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            float ease = 1f - (1f - k) * (1f - k) * (1f - k);   // 끝으로 갈수록 부드럽게 멈춤
            phoneRoot.anchoredPosition = new Vector2(0f, Mathf.Lerp(startOffset, 0f, ease));
            phoneGroup.alpha = ease;
            if (lidRoot != null) lidRoot.localScale = new Vector3(1f, Mathf.Lerp(lidStartScale, 1f, ease), 1f);
            yield return null;
        }
        phoneRoot.anchoredPosition = Vector2.zero;
        phoneGroup.alpha = 1f;
        if (lidRoot != null) lidRoot.localScale = Vector3.one;
        openRoutine = null;
    }

    // ---------------------------------------------------------------------------------
    // 씬에 있던 원래 패널은 안 보이게 한다 (코드로 그린 화면이 그 자리를 대신하므로)
    // ---------------------------------------------------------------------------------
    private void HideOriginalPanelVisuals()
    {
        var img = GetComponent<Image>();
        if (img != null)
        {
            img.color = new Color(0f, 0f, 0f, 0f);
            img.raycastTarget = false;
        }

        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            transform.GetChild(i).gameObject.SetActive(false);
        }
    }

    // ---------------------------------------------------------------------------------
    // 화면 만들기 (캔버스 바로 아래)
    // ---------------------------------------------------------------------------------
    private void BuildOverlay()
    {
        Canvas canvas = UILayers.RootCanvas();
        if (canvas == null)
        {
            Debug.LogError("[PhonePanelUI] 씬에 Canvas가 없어 핸드폰 화면을 만들 수 없습니다.");
            return;
        }

        // 예전 모양이 남아 있으면 지우고 새로 만든다 (이 컴포넌트가 들고 있는 참조를 다시 잡아야 하므로).
        var existing = canvas.transform.Find(OverlayName);
        if (existing != null) DestroyImmediate(existing.gameObject);

        overlay = new GameObject(OverlayName, typeof(RectTransform));
        overlay.transform.SetParent(canvas.transform, false);
        Stretch(overlay.GetComponent<RectTransform>());
        // 창 등록(Esc/대사 막기)은 UIManager가 phonePanel로 하고, 여기는 그 창의 실제 화면이다 (ModalStack.cs 참고).
        ModalStack.MarkNotWindow(overlay, "핸드폰 창의 화면. 창 등록은 UIManager가 phonePanel로 한다.");

        // ----- 화면 전체를 덮는 막 (바깥을 누르면 닫힘) -----
        // 핸드폰의 "부모"가 아니라 "형제"로 둔다. 부모에 닫기 버튼을 달면, 핸드폰 안에서 버튼이
        // 아닌 곳(키 사이 틈, 화면 테두리 등)을 누른 클릭이 부모로 올라가 닫기 버튼까지 눌러서,
        // 번호를 누르다 키를 살짝 벗어나면 핸드폰이 꺼지는 문제가 있었다.
        var dim = NewImage("Backdrop", overlay.transform, new Color(0f, 0f, 0f, 0.97f));   // 환경설정/가방/수첩과 같은 검은 막
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        var dimButton = dim.gameObject.AddComponent<Button>();
        dimButton.transition = Selectable.Transition.None;
        dimButton.onClick.AddListener(() => gameObject.SetActive(false));

        // ----- 핸드폰 전체 묶음. 이 묶음이 열릴 때 올라오는 애니메이션 대상 -----
        var root = new GameObject("Phone", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        root.transform.SetParent(overlay.transform, false);
        phoneRoot = (RectTransform)root.transform;
        phoneRoot.anchorMin = phoneRoot.anchorMax = phoneRoot.pivot = new Vector2(0.5f, 0.5f);
        phoneRoot.sizeDelta = new Vector2(BodyWidth, BodyHeight);
        phoneGroup = root.GetComponent<CanvasGroup>();
        var hitArea = root.GetComponent<Image>();
        hitArea.color = new Color(0f, 0f, 0f, 0f);
        hitArea.raycastTarget = true;   // 핸드폰 위를 눌러도 뒤의 막(바깥 클릭 = 닫기)까지 새지 않게

        // 몸체 옆면(두께) -> 아래 몸체 -> 덮개 -> 경첩 순으로 그린다 (경첩이 둘 사이를 덮는다).
        // 몸체는 평면으로 짠 뒤 통째로 원근 변형한다 (ApplyTilt).
        BuildBaseEdge(root.transform);
        var baseBody = BuildShell("Base", root.transform, 0f, BaseTop, BodyWidth, BaseFlatHeight,
                                  BaseTopRadius, BaseBottomRadius, tilted: true);
        BuildKeypad(baseBody);
        ApplyTilt((RectTransform)baseBody.parent);

        // 덮개: 경첩(아래쪽 가운데)을 축으로 펼쳐지는 애니메이션을 위해 피벗을 아래로 둔다.
        var lid = BuildShell("Lid", root.transform, (BodyWidth - LidWidth) / 2f, 0f, LidWidth, LidHeight, LidTopRadius, LidBottomRadius);
        lidRoot = (RectTransform)lid.parent;
        lidRoot.pivot = new Vector2(0.5f, 0f);
        lidRoot.anchoredPosition = new Vector2(lidRoot.anchoredPosition.x + LidWidth / 2f, -LidHeight);

        var slit = NewImage("Speaker", lid, GoldDim);
        PlaceTL(slit.rectTransform, LidWidth / 2f - 30f, 16f, 60f, 6f);
        SetRounded(slit, 3, GoldDim);
        BuildScreen(lid);

        BuildHinge(root.transform);

        UIFontHelper.ApplyToChildren(overlay);
        overlay.SetActive(false);
    }

    private void BuildScreen(Transform body)
    {
        var frame = NewImage("ScreenFrame", body, Gold);
        PlaceTL(frame.rectTransform, ScreenX, ScreenY, ScreenW, ScreenH);
        SetRounded(frame, 12, GoldMid);

        // 화면 테의 두께는 도트 한 칸(4유닛)으로 잡는다. 예전에는 2유닛이었는데,
        // 캔버스 배율 0.72를 곱하면 1.4픽셀이라 한 칸으로 떨어지지 않았다.
        // 테 모서리 12유닛(3칸) = 들임 4유닛 + 안쪽 모서리 8유닛(2칸)이라 딱 맞물린다.
        var screen = NewImage("Screen", frame.transform, ScreenColor);
        Stretch(screen.rectTransform, Rim);
        SetRounded(screen, 8, ScreenColor);
        var s = screen.transform;
        float innerW = ScreenW - Rim * 2f;
        float innerH = ScreenH - Rim * 2f;

        // ----- 상태 표시줄: 안테나(왼쪽) / 배터리(오른쪽). 시간은 표시하지 않는다 -----
        for (int i = 0; i < 4; i++)
        {
            float h = 6f + i * 3f;
            var bar = NewImage("Signal" + i, s, GoldLight);
            PlaceTL(bar.rectTransform, 14f + i * 7f, 24f - h, 4f, h);
        }
        var battery = NewImage("Battery", s, GoldLight);
        PlaceTL(battery.rectTransform, innerW - 14f - 30f, 10f, 28f, 14f);
        var batteryInner = NewImage("Inner", battery.transform, ScreenColor);
        Stretch(batteryInner.rectTransform, 2f);
        var batteryFill = NewImage("Fill", batteryInner.transform, GoldLight);
        var bfr = batteryFill.rectTransform;
        bfr.anchorMin = new Vector2(0f, 0f);
        bfr.anchorMax = new Vector2(0.7f, 1f);
        bfr.offsetMin = new Vector2(2f, 2f);
        bfr.offsetMax = new Vector2(0f, -2f);
        var batteryNub = NewImage("Nub", s, GoldLight);
        PlaceTL(batteryNub.rectTransform, innerW - 14f - 2f, 14f, 3f, 6f);

        // ----- 제목줄 -----
        titleText = NewText("Title", s, "메인 메뉴", 22, FontStyles.Bold, GoldLight, TextAlignmentOptions.MidlineLeft);
        PlaceTL(titleText.rectTransform, 16f, StatusH, innerW - 32f, TitleH);
        var titleLine = NewImage("TitleLine", s, GoldMid);
        PlaceTL(titleLine.rectTransform, 12f, StatusH + TitleH, innerW - 24f, 1f);

        // ----- 내용 영역 (제목줄 아래 ~ 소프트키 줄 위) -----
        float contentTop = StatusH + TitleH + 4f;
        float contentH = innerH - contentTop - SoftKeyH;

        menuPage = NewContainer("MenuPage", s, contentTop, contentH, innerW);
        BuildAppGrid(menuPage.transform, innerW, contentH);

        // ----- 앱 목록 (통화기록/문자/연락처/이메일/인터넷) -----
        appPage = NewContainer("AppPage", s, contentTop, contentH, innerW);
        listScroll = BuildScroll("List", appPage.transform, innerW, contentH, out listContent);
        listEmptyText = NewText("Empty", appPage.transform, "기록이 없습니다", 18, FontStyles.Normal, GoldDim, TextAlignmentOptions.Center);
        Stretch(listEmptyText.rectTransform);

        // ----- 한 건 펼쳐 보기 (문자 본문 / 메일 본문 / 인터넷 쪽) -----
        detailPage = NewContainer("DetailPage", s, contentTop, contentH, innerW);
        detailScroll = BuildScroll("Detail", detailPage.transform, innerW, contentH, out RectTransform detailContent);
        detailHeadText = NewText("Head", detailContent, "", 16, FontStyles.Bold, GoldLight, TextAlignmentOptions.TopLeft);
        detailHeadText.textWrappingMode = TextWrappingModes.Normal;
        detailHeadText.overflowMode = TextOverflowModes.Overflow;
        detailBodyText = NewText("Body", detailContent, "", 16, FontStyles.Normal, Gold, TextAlignmentOptions.TopLeft);
        detailBodyText.textWrappingMode = TextWrappingModes.Normal;
        detailBodyText.overflowMode = TextOverflowModes.Overflow;
        detailBodyText.lineSpacing = 8f;

        dialPage = NewContainer("DialPage", s, contentTop, contentH, innerW);
        dialText = NewText("Number", dialPage.transform, "", 40, FontStyles.Bold, GoldLight, TextAlignmentOptions.Center);
        Stretch(dialText.rectTransform, 16f);
        dialText.textWrappingMode = TextWrappingModes.Normal;
        dialText.overflowMode = TextOverflowModes.Overflow;

        // ----- 소프트키 줄 -----
        var softLine = NewImage("SoftKeyLine", s, GoldFaint);
        PlaceTL(softLine.rectTransform, 12f, innerH - SoftKeyH, innerW - 24f, 1f);
        leftSoftKeyText = NewSoftKey("LeftSoftKey", s, 6f, innerH - SoftKeyH, TextAlignmentOptions.MidlineLeft, OnLeftSoftKey);
        rightSoftKeyText = NewSoftKey("RightSoftKey", s, innerW - 6f - 120f, innerH - SoftKeyH, TextAlignmentOptions.MidlineRight, OnRightSoftKey);
    }

    private void BuildAppGrid(Transform parent, float width, float height)
    {
        const int columns = 3;
        int rows = Mathf.CeilToInt(Apps.Length / (float)columns);
        float cellW = (width - 24f) / columns;
        // 칸 수가 줄어든 뒤로 height/rows를 쓰면 칸이 너무 길쭉해진다.
        // 칸 높이는 아이콘+글자에 맞춰 고정하고, 남는 자리는 위아래로 나눠 가운데에 놓는다.
        float cellH = Mathf.Min(height / rows, 104f);
        float top = (height - cellH * rows) * 0.5f;

        for (int i = 0; i < Apps.Length; i++)
        {
            var (id, label) = Apps[i];
            float x = 12f + (i % columns) * cellW;
            float y = top + (i / columns) * cellH;

            var cell = NewImage("App_" + id, parent, Color.white);
            PlaceTL(cell.rectTransform, x + 3f, y + 2f, cellW - 6f, cellH - 4f);
            SetRounded(cell, 8, Color.white);
            cell.raycastTarget = true;
            var button = cell.gameObject.AddComponent<Button>();
            button.targetGraphic = cell;
            button.colors = Tint(ScreenColor,
                                 KeyHoverColor,
                                 KeyPressColor);
            string appId = id, appLabel = label;
            button.onClick.AddListener(() => OnAppPressed(appId, appLabel));

            var icon = NewImage("Icon", cell.transform, Gold);
            icon.sprite = Resources.Load<Sprite>(IconFolder + "App_" + id);
            icon.preserveAspect = true;
            icon.enabled = icon.sprite != null;
            var irt = icon.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 1f);
            irt.pivot = new Vector2(0.5f, 1f);
            irt.sizeDelta = new Vector2(42f, 42f);
            irt.anchoredPosition = new Vector2(0f, -14f);

            // 칸 높이 약 100px: 아이콘(위 14~56) 아래로 글자(아래 10~32)가 겹치지 않게 놓는다.
            var text = NewText("Label", cell.transform, label, 16, FontStyles.Normal, GoldLight, TextAlignmentOptions.Bottom);
            var trt = text.rectTransform;
            trt.anchorMin = new Vector2(0f, 0f);
            trt.anchorMax = new Vector2(1f, 0f);
            trt.pivot = new Vector2(0.5f, 0f);
            trt.sizeDelta = new Vector2(0f, 22f);
            trt.anchoredPosition = new Vector2(0f, 10f);
        }
    }

    // ---------------------------------------------------------------------------------
    // 껍데기 (덮개 / 아래 몸체)
    // ---------------------------------------------------------------------------------
    // 금색 테두리 + 검은 면. 위/아래 모서리 둥글기가 달라서(덮개는 위가 둥글고, 몸체는 아래가 둥글다)
    // 둥근 사각형 두 장을 겹쳐 그린다: 큰 반지름 한 장(전체) + 작은 반지름 한 장(작은 쪽 절반).
    // 내용물을 놓을 안쪽(테두리 안) Transform을 돌려준다. 그 부모가 껍데기 전체 묶음이다.
    // tilted : 이 껍데기를 나중에 눕힐 것인지(아래 몸체). 눕히면 세로가 눌려서 얇은 선이
    //          도트 격자에서 사라지므로, 세로로 얇은 것들을 TiltDotUnit만큼 두껍게 잡는다.
    private Transform BuildShell(string name, Transform parent, float x, float y, float w, float h,
                                 int topRadius, int bottomRadius, bool tilted = false)
    {
        var group = new GameObject(name, typeof(RectTransform));
        group.transform.SetParent(parent, false);
        var grt = (RectTransform)group.transform;
        PlaceTL(grt, x, y, w, h);

        // 금색 테두리의 세로 두께. 눕히는 몸체는 두껍게 잡아야 한 칸으로 보인다.
        float rimY = tilted ? TiltDotUnit : Rim;

        AddMixedRounded(grt, "Rim", Gold, 0f, 0f, topRadius, bottomRadius);
        AddMixedRounded(grt, "Face", BodyColor, Rim, rimY,
                        Mathf.Max(2, topRadius - (int)Rim), Mathf.Max(2, bottomRadius - (int)Rim));

        // 테두리 안쪽에 한 줄 더 들어간 가는 금색 선 (그림의 몸체 가장자리 장식)
        // 선 자체의 두께 = Line과 Fill의 들임 차이다. 눕히는 몸체에서는 그 차이도
        // TiltDotUnit이어야 한 칸으로 보인다.
        float lineGap = tilted ? TiltDotUnit : Rim;
        var innerLine = new GameObject("InnerLine", typeof(RectTransform));
        innerLine.transform.SetParent(grt, false);
        var lrt = (RectTransform)innerLine.transform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(Rim + 8f, rimY + 8f);
        lrt.offsetMax = new Vector2(-(Rim + 8f), -(rimY + 8f));
        AddMixedRounded(lrt, "Line", GoldFaint, 0f, 0f,
                        Mathf.Max(2, topRadius - 12), Mathf.Max(2, bottomRadius - 12));
        AddMixedRounded(lrt, "Fill", BodyColor, Rim, lineGap,
                        Mathf.Max(2, topRadius - 16), Mathf.Max(2, bottomRadius - 16));

        var inner = new GameObject("Inner", typeof(RectTransform));
        inner.transform.SetParent(grt, false);
        Stretch((RectTransform)inner.transform, Rim);
        return inner.transform;
    }

    // insetX / insetY : 좌우로 들이는 양 / 위아래로 들이는 양. 눕히는 몸체에서는 세로만
    //                   두껍게 잡아야 하므로 축을 나눠 받는다 (TiltDotUnit 주석 참고).
    private static void AddMixedRounded(RectTransform parent, string name, Color color,
                                        float insetX, float insetY, int topRadius, int bottomRadius)
    {
        int big = Mathf.Max(topRadius, bottomRadius);
        int small = Mathf.Min(topRadius, bottomRadius);
        bool smallAtTop = topRadius < bottomRadius;

        var full = NewImage(name + "_A", parent, color);
        var frt = full.rectTransform;
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = Vector2.one;
        frt.offsetMin = new Vector2(insetX, insetY);
        frt.offsetMax = new Vector2(-insetX, -insetY);
        SetRounded(full, big, color);

        if (small == big) return;
        var half = NewImage(name + "_B", parent, color);
        var hrt = half.rectTransform;
        hrt.anchorMin = new Vector2(0f, smallAtTop ? 0.5f : 0f);
        hrt.anchorMax = new Vector2(1f, smallAtTop ? 1f : 0.5f);
        hrt.offsetMin = new Vector2(insetX, smallAtTop ? 0f : insetY);
        hrt.offsetMax = new Vector2(-insetX, smallAtTop ? -insetY : 0f);
        SetRounded(half, small, color);
    }

    // 몸체 옆면: 몸체와 같은 모양(눕힌 사다리꼴)을 BaseThickness만큼 아래로 내려 뒤에 깐다.
    // 몸체에 가려지고 남은 아래쪽 띠(와 아래로 넓어지는 양옆 가장자리)가 두께처럼 보인다.
    //   위에서 아래로: 흐린 금색 테 -> 어두운 옆면 -> 아래 끝에 한 번 더 흐린 금색 선(바닥에 닿는 모서리)
    private static void BuildBaseEdge(Transform root)
    {
        var group = new GameObject("BaseEdge", typeof(RectTransform));
        group.transform.SetParent(root, false);
        var grt = (RectTransform)group.transform;
        PlaceTL(grt, 0f, BaseTop + BaseThickness, BodyWidth, BaseFlatHeight);

        Color side = new Color32(0x06, 0x06, 0x05, 0xFF);
        // 이 옆면도 눕히므로 세로 테두리는 TiltDotUnit만큼 잡는다 (안 그러면 테가 사라진다).
        AddMixedRounded(grt, "EdgeRim", GoldDim, 0f, 0f, BaseTopRadius, BaseBottomRadius);
        AddMixedRounded(grt, "EdgeFace", side, Rim, TiltDotUnit,
                        BaseTopRadius - (int)Rim, BaseBottomRadius - (int)Rim);

        foreach (var image in grt.GetComponentsInChildren<Image>(true))
        {
            image.gameObject.AddComponent<TiltMesh>().plane = grt;
            image.raycastTarget = false;
        }
    }

    // 경첩: 덮개와 몸체 사이를 가로지르는 원통 + 양 끝 금색 마개.
    private void BuildHinge(Transform root)
    {
        float top = LidHeight - 8f;
        float height = HingeHeight + 16f;
        float hx = (BodyWidth - HingeWidth) / 2f;

        var barrel = NewImage("Hinge", root, new Color32(0x1A, 0x18, 0x14, 0xFF));
        PlaceTL(barrel.rectTransform, hx + 30f, top, HingeWidth - 60f, height);
        SetRounded(barrel, 14, new Color32(0x1A, 0x18, 0x14, 0xFF));
        // 원통처럼 보이게 가운데 밝은 줄 + 위아래 금색 가는 선
        var shine = NewImage("Shine", barrel.transform, new Color32(0x2E, 0x2A, 0x23, 0xFF));
        var srt = shine.rectTransform;
        srt.anchorMin = new Vector2(0f, 0.42f); srt.anchorMax = new Vector2(1f, 0.62f);
        srt.offsetMin = new Vector2(10f, 0f); srt.offsetMax = new Vector2(-10f, 0f);
        foreach (float yLine in new[] { 2f, height - 3f })
        {
            var line = NewImage("Edge", barrel.transform, GoldFaint);
            PlaceTL(line.rectTransform, 12f, yLine, HingeWidth - 84f, 1f);
        }

        // 양 끝 금색 마개
        foreach (float x in new[] { hx, hx + HingeWidth - 62f })
        {
            var cap = NewImage("HingeCap", root, Gold);
            PlaceTL(cap.rectTransform, x, top, 62f, height);
            SetRounded(cap, 16, Gold);
            var capShine = NewImage("Shine", cap.transform, GoldLight);
            var crt = capShine.rectTransform;
            crt.anchorMin = new Vector2(0f, 0.55f); crt.anchorMax = new Vector2(1f, 0.75f);
            crt.offsetMin = new Vector2(8f, 0f); crt.offsetMax = new Vector2(-8f, 0f);
            SetRounded(capShine, 4, GoldLight);
            var capShade = NewImage("Shade", cap.transform, GoldDim);
            var cdt = capShade.rectTransform;
            cdt.anchorMin = new Vector2(0f, 0f); cdt.anchorMax = new Vector2(1f, 0.22f);
            cdt.offsetMin = new Vector2(6f, 4f); cdt.offsetMax = new Vector2(-6f, 0f);
            SetRounded(capShade, 4, GoldDim);
        }
    }

    // ---------------------------------------------------------------------------------
    // 아래 몸체: 방향키 + 소프트키/통화/종료 + 숫자 키
    // ---------------------------------------------------------------------------------
    private void BuildKeypad(Transform body)
    {
        float innerW = BodyWidth - Rim * 2f;
        const float side = 34f;
        float usable = innerW - side * 2f;

        // ----- 가운데 둥근 방향키 (금색 테 + 검은 원 + 가운데 확인 버튼) -----
        // ===== 크기를 도트 칸에 맞춘다 =====
        // 도트 원은 "칸 하나 = 텍스처 1픽셀"로 찍은 그림을 통째로 늘려 쓴다. 그래서 지름이
        // 도트 칸(DotUnit = 4)의 정수배가 아니면 칸 크기가 들쭉날쭉해진다. 아래 숫자는
        // 전부 4의 배수다 (예전 값 130 -> 128, 52 -> 48).
        const float navTop = 28f, navSize = 128f;   // 32칸
        const float navFaceSize = 120f;             // 30칸 (금색 테가 사방 4유닛 = 1칸 보인다)
        const float okSize = 48f;                   // 12칸
        const float okFaceSize = 40f;               // 10칸
        float navX = innerW / 2f - navSize / 2f;

        var navRim = NewImage("NavRing", body, Gold);
        PlaceTL(navRim.rectTransform, navX, navTop, navSize, navSize);
        SetDotCircle(navRim, navSize, Gold);

        // 테와 면 모두 가운데 정렬이다. Stretch로 안쪽으로 들이면 크기가 도트 칸에서
        // 어긋나기 때문에, 크기를 직접 지정하고 가운데에 놓는다.
        var navFace = NewImage("NavFace", navRim.transform, KeyColor);
        CenterSized(navFace.rectTransform, navFaceSize);
        SetDotCircle(navFace, navFaceSize, KeyColor);

        // 위/아래/왼/오른쪽 작은 점 (방향 표시). 2칸짜리 도트 원.
        foreach (var (dx, dy) in new[] { (0f, 1f), (0f, -1f), (-1f, 0f), (1f, 0f) })
        {
            var dot = NewImage("Dir", navFace.transform, GoldDim);
            var drt0 = dot.rectTransform;
            drt0.anchorMin = drt0.anchorMax = drt0.pivot = new Vector2(0.5f, 0.5f);
            drt0.anchoredPosition = new Vector2(dx * 44f, dy * 44f);   // 11칸
            SetDotCircle(dot, 8f, GoldDim);
        }

        // 가운데 확인 버튼: 메뉴에서는 하는 일이 없고, 전화 걸기에서는 통화와 같다.
        var ok = NewKey("Key_OK", navFace.transform, 0f, 0f, okSize, okSize, OnCallPressed);
        CenterSized(ok.rectTransform, okSize);
        var okRing = NewImage("Ring", ok.transform, GoldMid);
        CenterSized(okRing.rectTransform, okSize);
        SetDotCircle(okRing, okSize, GoldMid);
        var okFace = NewImage("Face", okRing.transform, Color.white);
        CenterSized(okFace.rectTransform, okFaceSize);
        SetDotCircle(okFace, okFaceSize, Color.white);   // 흰색에 버튼 상태 색(KeyColor 등)이 곱해진다
        okFace.raycastTarget = false;
        ok.GetComponent<Button>().targetGraphic = okFace;
        ok.color = new Color(1f, 1f, 1f, 0f);  // 클릭만 받고 모양은 링/면이 그린다

        // ----- 방향키 양옆: 소프트키(위) / 통화·종료(아래) -----
        float sideKeyW = navX - side - 12f;
        const float sideKeyH = 50f;
        var leftSoft = NewKey("Key_SoftLeft", body, side, navTop + 4f, sideKeyW, sideKeyH, OnLeftSoftKey);
        AddSoftKeyMark(leftSoft);
        var rightSoft = NewKey("Key_SoftRight", body, innerW - side - sideKeyW, navTop + 4f, sideKeyW, sideKeyH, OnRightSoftKey);
        AddSoftKeyMark(rightSoft);
        var call = NewKey("Key_Call", body, side, navTop + navSize - sideKeyH - 4f, sideKeyW, sideKeyH, OnCallPressed);
        AddKeyIcon(call, "Key_Call", GoldLight);
        var end = NewKey("Key_End", body, innerW - side - sideKeyW, navTop + navSize - sideKeyH - 4f, sideKeyW, sideKeyH, OnEndPressed);
        AddKeyIcon(end, "Key_End", GoldDim);

        // ----- 숫자 키 4줄 -----
        // 눕혀서 세로로 납작해지므로 평면에서는 키를 넉넉히 높게 잡는다.
        const float gapX = 12f, gapY = 10f, keyH = 52f;
        float keyW = (usable - gapX * 2f) / 3f;
        float top = navTop + navSize + 18f;
        for (int i = 0; i < NumberKeys.Length; i++)
        {
            var (key, sub) = NumberKeys[i];
            float x = side + (i % 3) * (keyW + gapX);
            float y = top + (i / 3) * (keyH + gapY);
            string k = key;
            var btn = NewKey("Key_" + key, body, x, y, keyW, keyH, () => OnKeyPressed(k));

            // 폴더폰 키처럼 숫자와 글자를 한 줄에 나란히: "2 ABC" (키가 낮고 넓어서 위아래로 쌓으면 잘린다)
            string label = string.IsNullOrEmpty(sub)
                ? key
                : key + "<space=8><size=12><color=#" + ColorUtility.ToHtmlStringRGB(GoldDim) + "><b>" + sub + "</b></color></size>";
            var digit = NewText("Digit", btn.transform, label, 28, FontStyles.Bold, GoldLight, TextAlignmentOptions.Center);
            digit.richText = true;
            digit.overflowMode = TextOverflowModes.Overflow;
            Stretch(digit.rectTransform);
        }
    }

    private Image NewKey(string name, Transform parent, float x, float y, float w, float h, UnityEngine.Events.UnityAction onClick)
    {
        var img = NewImage(name, parent, Color.white);
        PlaceTL(img.rectTransform, x, y, w, h);
        SetRounded(img, 12, Color.white);
        img.raycastTarget = true;
        var button = img.gameObject.AddComponent<Button>();
        button.targetGraphic = img;
        button.colors = Tint(KeyColor, KeyHoverColor, KeyPressColor);
        button.onClick.AddListener(onClick);
        return img;
    }

    // 소프트키 위의 짧은 금색 가로줄 (화면 아래 "선택"/"닫기" 글자와 짝이 되는 실제 버튼 표시)
    private static void AddSoftKeyMark(Image key)
    {
        var mark = NewImage("Mark", key.transform, GoldLight);
        var rt = mark.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(26f, 4f);
        rt.anchoredPosition = Vector2.zero;
        SetRounded(mark, 2, GoldLight);
    }

    private void AddKeyIcon(Image key, string spriteName, Color color)
    {
        var icon = NewImage("Icon", key.transform, color);
        icon.sprite = Resources.Load<Sprite>(IconFolder + spriteName);
        icon.preserveAspect = true;
        icon.enabled = icon.sprite != null;
        var rt = icon.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(32f, 32f);
        rt.anchoredPosition = Vector2.zero;
    }

    private TMP_Text NewSoftKey(string name, Transform parent, float x, float y, TextAlignmentOptions align, UnityEngine.Events.UnityAction onClick)
    {
        var hit = NewImage(name, parent, new Color(1f, 1f, 1f, 0f));
        PlaceTL(hit.rectTransform, x, y, 120f, SoftKeyH);
        hit.raycastTarget = true;
        var button = hit.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(onClick);

        var text = NewText("Label", hit.transform, "", 18, FontStyles.Normal, GoldLight, align);
        Stretch(text.rectTransform, 10f);
        return text;
    }

    // ---------------------------------------------------------------------------------
    // 아래 몸체 눕히기 (원근)
    // ---------------------------------------------------------------------------------
    // uGUI(오버레이 캔버스)는 3D로 기울여도 원근이 생기지 않는다. 그래서 몸체를 평면으로 다 짠 뒤,
    // 그 안의 모든 그림(Image)과 글자(TMP)를 같은 공식(Tilt)으로 옮겨 그린다.
    //   - 경첩 쪽(위)은 좁고(HingeWidth), 아래로 올수록 넓어진다(BodyWidth).
    //   - 세로는 BaseTiltSquash만큼 줄고, 먼 쪽(위)일수록 더 많이 줄어든다.
    // 키의 클릭 영역(RectTransform)은 평면 자리에 그대로 있으므로, 몸체 위에 투명한 판(TiltRouter)을
    // 하나 깔아서 눌린 점을 거꾸로 펴서(Tilt.Unwarp) 그 자리의 키에 클릭/마우스 올림을 넘겨준다.
    //
    // ===== 왜 "도트 띠"인가 =====
    // 처음에는 꼭짓점을 비스듬히 옮기기만 했다. 그러면 몸체의 세로선이 사선이 되고,
    // 그 사선을 화면에 그릴 때 알파가 중간값인 픽셀(반투명 경계)이 줄줄이 생긴다.
    // 도트 글꼴 옆에서 그 부분만 흐려 보이는 원인이었다.
    //
    // 그래서 도트 게임이 원근을 그리는 방식을 그대로 쓴다. 비스듬한 면을 통째로 늘리지 않고,
    // 가로 띠를 도트 격자에 맞춰 계단처럼 쌓는다. 띠 하나는 가로·세로 모두 격자에 딱 맞는
    // 네모라서 사선이 전혀 생기지 않는다.
    //
    //        ┌──────────────┐   ← 경첩 쪽: 좁다 (가로 400유닛 = 100칸)
    //        └┐            ┌┘
    //       ┌─┘            └─┐  ← 한 칸(4유닛)씩 넓어지는 자리에서만 계단이 생긴다
    //       │                │
    //      ┌┘                └┐
    //      └──────────────────┘  ← 아래 끝: 넓다 (가로 452유닛 = 113칸)
    //
    // 폭이 400 -> 452로 52유닛(13칸)만 늘어나므로, 계단은 전부 13단 정도다. 띠를 4유닛마다
    // 끊되 폭이 같은 띠는 하나로 합치기 때문(TiltMesh.EmitBands), 실제로 그려지는 네모는
    // 띠 70개가 아니라 10여 개다.
    //
    // ===== 글자는 눕히지 않는다 =====
    // 글자는 꼭짓점을 옮기지 않고 "자리만" 옮긴다(TiltText). 도트 글꼴을 세로로 0.6배
    // 눌러 버리면 글자의 도트가 그대로 뭉개지기 때문이다. 가로 배율도 최대 11% 차이라
    // 안 쓰는 쪽이 훨씬 또렷하다. 대신 글자의 가운데 자리는 격자에 맞춰 옮긴다.
    private static void ApplyTilt(RectTransform plane)
    {
        foreach (var image in plane.GetComponentsInChildren<Image>(true))
        {
            image.gameObject.AddComponent<TiltMesh>().plane = plane;
            image.raycastTarget = false;
        }
        foreach (var text in plane.GetComponentsInChildren<TMP_Text>(true))
        {
            text.gameObject.AddComponent<TiltText>().plane = plane;
        }

        var router = NewImage("TiltRouter", plane, new Color(0f, 0f, 0f, 0f));
        Stretch(router.rectTransform);
        router.raycastTarget = true;
        router.gameObject.AddComponent<TiltRouter>().Init(plane);
    }

    private static class Tilt
    {
        private const float TopScale = HingeWidth / BodyWidth;          // 경첩 쪽 폭 비율
        private const float Norm = TopScale + (1f - TopScale) / 2f;

        // ----- 평면의 한 줄(y)이 가지는 가로 배율 -----
        // 경첩 쪽(위)은 TopScale, 아래 끝은 1.0.
        public static float ScaleAtFlat(Rect r, float flatY)
        {
            float t = Mathf.Clamp01((r.yMax - flatY) / r.height);       // 0 = 경첩, 1 = 아래 끝
            return TopScale + (1f - TopScale) * t;
        }

        // ----- 평면의 y -> 눕힌 y (격자에 맞추기 전) -----
        // 먼 쪽(위)일수록 세로가 더 많이 줄어든다. 그래서 t의 2차식이다.
        public static float WarpY(Rect r, float flatY)
        {
            float t = (r.yMax - flatY) / r.height;
            float g = (TopScale * t + (1f - TopScale) * t * t / 2f) / Norm;
            return r.yMax - r.height * BaseTiltSquash * g;
        }

        // ----- 눕힌 y -> 평면의 y (WarpY의 역) -----
        public static float UnwarpY(Rect r, float warpedY)
        {
            float g = (r.yMax - warpedY) / (r.height * BaseTiltSquash);
            float a = 1f - TopScale;
            float t = a < 1e-4f
                ? g
                : (-TopScale + Mathf.Sqrt(Mathf.Max(0f, TopScale * TopScale + 2f * a * g * Norm))) / a;
            return r.yMax - t * r.height;
        }

        // ----- 도트 격자 -----
        // 세로는 몸체 위쪽 가장자리(r.yMax)를 0번 줄로 보고 DotUnit마다 한 줄씩 센다.
        // 가로는 몸체 가운데(r.center.x)를 0번 칸으로 보고 좌우로 센다.
        // 이 격자에 꼭짓점을 맞추면 띠의 네 변이 모두 도트 경계에 떨어진다.
        public static int RowOf(Rect r, float warpedY) => Mathf.RoundToInt((r.yMax - warpedY) / DotUnit);
        public static float RowY(Rect r, int row) => r.yMax - row * DotUnit;
        public static int ColOf(Rect r, float x) => Mathf.RoundToInt((x - r.center.x) / DotUnit);
        public static float ColX(Rect r, int col) => r.center.x + col * DotUnit;

        // ----- 평면 좌표 -> 눕힌 좌표 (격자에 맞춘다) -----
        // 글자 자리를 옮길 때 쓴다 (TiltText). 그림은 TiltMesh가 띠로 쌓으므로 이걸 쓰지 않는다.
        public static Vector3 Warp(Rect r, Vector3 p)
        {
            float s = ScaleAtFlat(r, p.y);
            float wy = RowY(r, RowOf(r, WarpY(r, p.y)));
            float wx = ColX(r, ColOf(r, r.center.x + (p.x - r.center.x) * s));
            return new Vector3(wx, wy, p.z);
        }

        // ----- 눕힌 좌표 -> 평면 좌표 (클릭 자리를 되돌릴 때) -----
        // 격자 맞춤은 빼고 매끄러운 역함수를 쓴다. 차이가 최대 한 칸(4유닛)인데 키 하나가
        // 50유닛이 넘으므로 눌리는 키가 달라질 일은 없다. 격자까지 되돌리려 하면
        // 한 칸 안의 여러 평면 좌표가 같은 칸으로 뭉쳐서 역함수가 성립하지 않는다.
        public static Vector2 Unwarp(Rect r, Vector2 q)
        {
            float flatY = UnwarpY(r, q.y);
            float s = ScaleAtFlat(r, flatY);
            float cx = r.center.x;
            return new Vector2(cx + (q.x - cx) / s, flatY);
        }
    }

    // ===== 그림을 도트 띠로 다시 쌓기 =====
    // uGUI가 내놓은 네모(9-slice면 최대 9개)를 하나씩 받아, 가로 띠로 잘라서 다시 그린다.
    // 띠 하나는 격자에 맞은 네모이므로 사선이 생기지 않는다.
    private class TiltMesh : BaseMeshEffect
    {
        public RectTransform plane;

        // 띠가 끝없이 늘어나는 일을 막는 안전장치. 몸체 높이(눕힌 뒤 약 282유닛)를
        // 4유닛씩 자르면 71개면 충분하다.
        private const int MaxRows = 400;

        // 매 프레임 새로 만들지 않도록 돌려 쓴다 (메시를 다시 만들 때마다 불린다).
        private static readonly List<UIVertex> stream = new List<UIVertex>();
        private static readonly UIVertex[] quad = new UIVertex[4];

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || plane == null) return;

            // 이 그림의 로컬 좌표 <-> 몸체 평면 좌표
            Matrix4x4 toPlane = plane.worldToLocalMatrix * transform.localToWorldMatrix;
            Matrix4x4 fromPlane = toPlane.inverse;
            Rect r = plane.rect;

            stream.Clear();
            vh.GetUIVertexStream(stream);
            vh.Clear();

            // uGUI는 네모 하나를 꼭짓점 6개(0,1,2, 2,3,0 순서)로 내놓는다.
            // 그래서 네 꼭짓점은 0, 1, 2, 4번이다.
            for (int q = 0; q + 5 < stream.Count; q += 6)
            {
                EmitBands(vh, toPlane, fromPlane, r,
                          stream[q], stream[q + 1], stream[q + 2], stream[q + 4]);
            }
        }

        // 네모 하나를 도트 띠로 잘라 vh에 다시 넣는다.
        private static void EmitBands(VertexHelper vh, Matrix4x4 toPlane, Matrix4x4 fromPlane,
                                      Rect r, UIVertex a, UIVertex b, UIVertex c, UIVertex d)
        {
            // ----- 1) 네 꼭짓점을 평면 좌표로 옮기고, 어느 귀퉁이인지 가린다 -----
            // 돌아가 있거나 뒤집혀 있어도 되도록 위치로 판정한다.
            Vector3 pa = toPlane.MultiplyPoint3x4(a.position);
            Vector3 pb = toPlane.MultiplyPoint3x4(b.position);
            Vector3 pc = toPlane.MultiplyPoint3x4(c.position);
            Vector3 pd = toPlane.MultiplyPoint3x4(d.position);

            float xMin = Mathf.Min(Mathf.Min(pa.x, pb.x), Mathf.Min(pc.x, pd.x));
            float xMax = Mathf.Max(Mathf.Max(pa.x, pb.x), Mathf.Max(pc.x, pd.x));
            float yMin = Mathf.Min(Mathf.Min(pa.y, pb.y), Mathf.Min(pc.y, pd.y));
            float yMax = Mathf.Max(Mathf.Max(pa.y, pb.y), Mathf.Max(pc.y, pd.y));

            // 넓이가 없는 네모는 그냥 버린다 (9-slice에서 두께 0인 부분이 나올 수 있다).
            if (xMax - xMin < 0.01f || yMax - yMin < 0.01f) return;

            float midX = (xMin + xMax) * 0.5f, midY = (yMin + yMax) * 0.5f;
            UIVertex lb = a, lt = a, rt = a, rb = a;    // 왼아래 / 왼위 / 오른위 / 오른아래
            Assign(a, pa, midX, midY, ref lb, ref lt, ref rt, ref rb);
            Assign(b, pb, midX, midY, ref lb, ref lt, ref rt, ref rb);
            Assign(c, pc, midX, midY, ref lb, ref lt, ref rt, ref rb);
            Assign(d, pd, midX, midY, ref lb, ref lt, ref rt, ref rb);

            float z = pa.z;

            // ----- 2) 이 네모가 걸치는 격자 줄 범위 -----
            // 평면의 위쪽(yMax)이 눕힌 뒤에도 위쪽이므로 줄 번호가 작다.
            int rowTop = Tilt.RowOf(r, Tilt.WarpY(r, yMax));
            int rowBottom = Tilt.RowOf(r, Tilt.WarpY(r, yMin));

            // 눕히면 세로가 0.6배로 줄어서, 두께 3유닛짜리 금색 선이 1.8유닛(반 칸)이 된다.
            // 그대로 격자에 맞추면 위아래가 같은 줄로 뭉쳐서 선이 사라져 버린다.
            // 그래서 최소 한 칸은 남긴다 (반 칸짜리 선은 한 칸으로 굵어진다 - 도트답게).
            if (rowBottom <= rowTop) rowBottom = rowTop + 1;
            if (rowBottom - rowTop > MaxRows) rowBottom = rowTop + MaxRows;

            // ----- 3) 띠를 위에서 아래로 훑으면서, 폭이 같은 띠는 하나로 합쳐 그린다 -----
            int runColA = 0, runColB = 0;       // 지금 모으고 있는 띠의 좌우 칸 번호
            int runStart = rowTop;              // 지금 모으고 있는 띠가 시작한 줄
            bool have = false;

            for (int row = rowTop; row < rowBottom; row++)
            {
                // 이 띠가 차지하는 평면의 y 범위 -> 가운데 줄의 가로 배율
                float fy0 = Mathf.Clamp(Tilt.UnwarpY(r, Tilt.RowY(r, row)), yMin, yMax);
                float fy1 = Mathf.Clamp(Tilt.UnwarpY(r, Tilt.RowY(r, row + 1)), yMin, yMax);
                float s = Tilt.ScaleAtFlat(r, (fy0 + fy1) * 0.5f);

                int colA = Tilt.ColOf(r, r.center.x + (xMin - r.center.x) * s);
                int colB = Tilt.ColOf(r, r.center.x + (xMax - r.center.x) * s);
                if (colB <= colA) colB = colA + 1;      // 폭 0이 되지 않게 (세로선 보호)

                if (have && colA == runColA && colB == runColB) continue;   // 폭이 같으면 이어 붙인다

                if (have) Emit(vh, fromPlane, r, runColA, runColB, runStart, row, yMin, yMax, z, lb, lt, rt, rb);
                runColA = colA; runColB = colB; runStart = row; have = true;
            }
            if (have) Emit(vh, fromPlane, r, runColA, runColB, runStart, rowBottom, yMin, yMax, z, lb, lt, rt, rb);
        }

        // 꼭짓점이 네모의 어느 귀퉁이인지 가려서 담아 둔다 (uv와 색을 섞을 때 쓴다).
        private static void Assign(UIVertex v, Vector3 p, float midX, float midY,
                                   ref UIVertex lb, ref UIVertex lt, ref UIVertex rt, ref UIVertex rb)
        {
            if (p.x <= midX) { if (p.y <= midY) lb = v; else lt = v; }
            else { if (p.y <= midY) rb = v; else rt = v; }
        }

        // 띠 하나(줄 row0 ~ row1, 칸 colA ~ colB)를 네모로 그린다.
        private static void Emit(VertexHelper vh, Matrix4x4 fromPlane, Rect r,
                                 int colA, int colB, int row0, int row1,
                                 float yMin, float yMax, float z,
                                 UIVertex lb, UIVertex lt, UIVertex rt, UIVertex rb)
        {
            float wyTop = Tilt.RowY(r, row0);
            float wyBot = Tilt.RowY(r, row1);
            float xa = Tilt.ColX(r, colA);
            float xb = Tilt.ColX(r, colB);

            // 이 띠가 원래 네모의 세로 어디쯤이었는지 (0 = 아래, 1 = 위).
            // 그 비율로 uv와 색을 섞어야 9-slice 그림이 늘어나지 않고 제 모양으로 나온다.
            float h = Mathf.Max(0.01f, yMax - yMin);
            float vTop = Mathf.Clamp01((Mathf.Clamp(Tilt.UnwarpY(r, wyTop), yMin, yMax) - yMin) / h);
            float vBot = Mathf.Clamp01((Mathf.Clamp(Tilt.UnwarpY(r, wyBot), yMin, yMax) - yMin) / h);

            quad[0] = Mix(lb, lt, vBot, fromPlane, xa, wyBot, z);
            quad[1] = Mix(lb, lt, vTop, fromPlane, xa, wyTop, z);
            quad[2] = Mix(rb, rt, vTop, fromPlane, xb, wyTop, z);
            quad[3] = Mix(rb, rt, vBot, fromPlane, xb, wyBot, z);
            vh.AddUIVertexQuad(quad);
        }

        // 아래 꼭짓점과 위 꼭짓점의 uv·색을 t로 섞고, 자리는 평면 좌표로 받아 되돌린다.
        private static UIVertex Mix(UIVertex bottom, UIVertex top, float t,
                                    Matrix4x4 fromPlane, float planeX, float planeY, float planeZ)
        {
            UIVertex v = bottom;
            v.position = fromPlane.MultiplyPoint3x4(new Vector3(planeX, planeY, planeZ));
            v.uv0 = Vector4.Lerp(bottom.uv0, top.uv0, t);
            v.uv1 = Vector4.Lerp(bottom.uv1, top.uv1, t);
            v.color = Color32.Lerp(bottom.color, top.color, t);
            v.normal = bottom.normal;
            v.tangent = bottom.tangent;
            return v;
        }
    }

    // 글자 꼭짓점 옮기기 (TMP는 BaseMeshEffect를 안 거치므로 그려지기 직전에 직접 옮긴다)
    private class TiltText : MonoBehaviour
    {
        public RectTransform plane;
        private TMP_Text text;

        private void OnEnable()
        {
            text = GetComponent<TMP_Text>();
            if (text == null) return;
            text.OnPreRenderText += Warp;
            text.SetVerticesDirty();
        }

        private void OnDisable()
        {
            if (text != null) text.OnPreRenderText -= Warp;
        }

        // 글자를 "자리만" 옮긴다. 꼭짓점을 따로따로 비틀지 않는다.
        //
        // 예전에는 그림과 똑같이 꼭짓점마다 Warp를 걸었다. 그러면 글자가 세로로 0.6배
        // 눌리고 네모가 사다리꼴이 되는데, 도트 글꼴은 글자 하나가 몇 픽셀짜리 그림이라
        // 그렇게 누르면 획이 그대로 뭉개진다.
        //
        // 그래서 글자 한 자의 네 꼭짓점을 그대로 두고, 그 가운데가 가야 할 자리
        // (Tilt.Warp로 구한, 격자에 맞춘 자리)만큼 넷을 똑같이 옮긴다. 글자는 원래
        // 크기·모양을 지키면서 눕힌 몸체의 제 위치에 놓인다.
        private void Warp(TMP_TextInfo info)
        {
            if (plane == null) return;
            Matrix4x4 toPlane = plane.worldToLocalMatrix * transform.localToWorldMatrix;
            Matrix4x4 fromPlane = toPlane.inverse;
            Rect r = plane.rect;

            for (int m = 0; m < info.meshInfo.Length; m++)
            {
                var verts = info.meshInfo[m].vertices;
                if (verts == null) continue;
                int count = Mathf.Min(info.meshInfo[m].vertexCount, verts.Length);

                // TMP는 글자 한 자를 꼭짓점 4개로 만든다.
                for (int i = 0; i + 3 < count; i += 4)
                {
                    Vector3 center = (verts[i] + verts[i + 1] + verts[i + 2] + verts[i + 3]) * 0.25f;
                    Vector3 moved = fromPlane.MultiplyPoint3x4(
                        Tilt.Warp(r, toPlane.MultiplyPoint3x4(center)));
                    Vector3 delta = moved - center;

                    verts[i] += delta;
                    verts[i + 1] += delta;
                    verts[i + 2] += delta;
                    verts[i + 3] += delta;
                }
            }
        }
    }

    // 눌린 점을 평면으로 펴서 그 자리의 키에 마우스 이벤트를 넘긴다.
    private class TiltRouter : MonoBehaviour, ICanvasRaycastFilter,
        IPointerClickHandler, IPointerDownHandler, IPointerUpHandler, IPointerMoveHandler, IPointerExitHandler
    {
        private RectTransform plane;
        private Button[] buttons;
        private Button hovered, pressed;

        public void Init(RectTransform target)
        {
            plane = target;
            buttons = plane.GetComponentsInChildren<Button>(true);
        }

        // 눕힌 몸체 바깥(평면 사각형 중 화면에 안 그려지는 아랫부분)은 클릭을 통과시킨다.
        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            if (!ToFlat(screenPoint, eventCamera, out Vector2 flat)) return false;
            Rect r = plane.rect;
            return flat.y >= r.yMin && flat.y <= r.yMax && flat.x >= r.xMin && flat.x <= r.xMax;
        }

        private bool ToFlat(Vector2 screenPoint, Camera cam, out Vector2 flat)
        {
            flat = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(plane, screenPoint, cam, out Vector2 local)) return false;
            flat = Tilt.Unwarp(plane.rect, local);
            return true;
        }

        private Button Find(PointerEventData e)
        {
            if (!ToFlat(e.position, e.enterEventCamera != null ? e.enterEventCamera : e.pressEventCamera, out Vector2 flat)) return null;
            Button best = null;
            foreach (var b in buttons)
            {
                if (b == null || !b.isActiveAndEnabled || !b.interactable) continue;
                var rt = (RectTransform)b.transform;
                Matrix4x4 toPlane = plane.worldToLocalMatrix * rt.localToWorldMatrix;
                Rect br = rt.rect;
                Vector2 min = toPlane.MultiplyPoint3x4(br.min);
                Vector2 max = toPlane.MultiplyPoint3x4(br.max);
                if (flat.x >= Mathf.Min(min.x, max.x) && flat.x <= Mathf.Max(min.x, max.x) &&
                    flat.y >= Mathf.Min(min.y, max.y) && flat.y <= Mathf.Max(min.y, max.y))
                {
                    best = b;   // 겹치면 나중(안쪽, 예: 방향키 가운데 확인 버튼)이 이긴다
                }
            }
            return best;
        }

        private void SetHovered(Button b, PointerEventData e)
        {
            if (b == hovered) return;
            if (hovered != null) ExecuteEvents.Execute(hovered.gameObject, e, ExecuteEvents.pointerExitHandler);
            hovered = b;
            if (hovered != null) ExecuteEvents.Execute(hovered.gameObject, e, ExecuteEvents.pointerEnterHandler);
        }

        public void OnPointerMove(PointerEventData e) => SetHovered(Find(e), e);
        public void OnPointerExit(PointerEventData e) => SetHovered(null, e);

        public void OnPointerDown(PointerEventData e)
        {
            pressed = Find(e);
            if (pressed != null) ExecuteEvents.Execute(pressed.gameObject, e, ExecuteEvents.pointerDownHandler);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (pressed != null) ExecuteEvents.Execute(pressed.gameObject, e, ExecuteEvents.pointerUpHandler);
        }

        public void OnPointerClick(PointerEventData e)
        {
            var b = Find(e);
            if (b != null && b == pressed) b.onClick.Invoke();
            pressed = null;
        }

        private void OnDisable()
        {
            hovered = null;
            pressed = null;
        }
    }

    // ---------------------------------------------------------------------------------
    // 앱 내용 (PhoneData.cs가 CSV에서 읽어온 것을 화면에 붙인다)
    // ---------------------------------------------------------------------------------
    private const float RowH = 46f;          // 두 줄짜리 목록 한 칸
    private const float RowPadX = 10f;

    // 세로로만 움직이는 스크롤 틀을 만든다. 내용은 out으로 돌려주는 곳에 쌓으면 된다.
    private static ScrollRect BuildScroll(string name, Transform parent, float w, float h, out RectTransform content)
    {
        var viewGo = new GameObject(name, typeof(RectTransform), typeof(RectMask2D), typeof(ScrollRect));
        viewGo.transform.SetParent(parent, false);
        var view = (RectTransform)viewGo.transform;
        PlaceTL(view, 0f, 0f, w, h);

        // 빈 곳을 끌어도 스크롤되도록 투명 판을 깐다 (Image가 없으면 끌기가 안 먹는다)
        var catcher = NewImage("Catcher", view, new Color(0f, 0f, 0f, 0f));
        catcher.raycastTarget = true;
        Stretch(catcher.rectTransform);

        var contentGo = new GameObject("Content", typeof(RectTransform));
        contentGo.transform.SetParent(view, false);
        content = (RectTransform)contentGo.transform;
        PlaceTL(content, 0f, 0f, w, h);

        var scroll = viewGo.GetComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = view;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRectMovementType();
        scroll.scrollSensitivity = 24f;
        return scroll;
    }

    private static ScrollRect.MovementType ScrollRectMovementType() => ScrollRect.MovementType.Clamped;

    // ===== 목록을 맨 위로 =====
    // ScrollRect.verticalNormalizedPosition에 값을 넣으면 Unity가 그 자리에서
    // Canvas.ForceUpdateCanvases()를 불러 화면 전체를 즉시 다시 그린다. 그런데 이걸
    // 부르는 때가 '버튼을 누른 순간'(= UI 이벤트를 처리하는 도중)이라, 바로 앞줄에서
    // 새로 만든 칸·글자가 "다시 그리는 중에 또 다시 그려 달라"고 끼어들어 로그에 오류가
    // 찍힌다.
    //   Trying to add ... for graphic rebuild while we are already inside a graphic rebuild loop.
    // 목록이 길거나 글꼴을 그 순간에 새로 구워야 할 때만 걸려서 '가끔' 뜬다.
    //
    // 내용 칸은 전부 왼쪽 위 기준(PlaceTL)이라, 맨 위로 보낸다는 것은 결국 y를 0으로
    // 되돌린다는 뜻이다. 그래서 다시 그리라고 시키지 않고 자리만 직접 되돌린다.
    private static void ScrollToTop(ScrollRect scroll)
    {
        if (scroll == null || scroll.content == null) return;
        scroll.StopMovement();   // 끌던 관성이 남아 있으면 지운다
        var p = scroll.content.anchoredPosition;
        scroll.content.anchoredPosition = new Vector2(p.x, 0f);
    }

    private void ClearList()
    {
        if (listContent == null) return;
        for (int i = listContent.childCount - 1; i >= 0; i--)
        {
            // Destroy는 이번 프레임이 끝나야 실제로 지워진다. 그래서 지우라고만 해 두면
            // 바로 뒤에서 세는 listContent.childCount에 '지워질 예정인' 칸이 그대로 잡혀서,
            // 내용이 하나도 없는 앱에서도 '기록이 없습니다'가 안 뜨고 빈 목록만 나온다.
            // 부모에서 먼저 떼어내면 그 자리에서 수가 줄어든다.
            var child = listContent.GetChild(i);
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }
        listContent.sizeDelta = new Vector2(listContent.sizeDelta.x, 0f);
    }

    // 목록 한 칸. onClick이 있으면 눌러서 펼쳐 볼 수 있다.
    private void AddRow(string line1, string line2, string right, System.Action onClick, float height = RowH)
    {
        float y = listContent.sizeDelta.y;
        float w = listContent.sizeDelta.x;

        var cell = NewImage("Row", listContent, Color.white);
        PlaceTL(cell.rectTransform, 0f, y, w, height);
        SetRounded(cell, 6, Color.white);

        if (onClick != null)
        {
            cell.raycastTarget = true;
            var btn = cell.gameObject.AddComponent<Button>();
            btn.targetGraphic = cell;
            btn.colors = Tint(ScreenColor,
                              KeyHoverColor,
                              KeyPressColor);
            btn.onClick.AddListener(() => { PlayClick(); onClick(); });
        }
        else
        {
            cell.color = ScreenColor;
        }

        // ===== 글자 크기와 칸 높이 (도트 글꼴) =====
        // 아랫줄 13, 오른쪽 시각 12로 적어 두었던 것을 16으로 올렸다. 도트 글꼴은 16의
        // 배수에서만 또렷하게 나와서 어차피 16으로 올라붙는데(NewText 주석 참고), 칸 높이는
        // 18로 남아 있어서 글자가 잘렸다. 세 줄 다 16으로 두고 칸도 20씩 잡는다.
        //   RowH(46) = 3 + 20(윗줄) + 20(아랫줄) + 구분선 자리
        // 오른쪽 시각 칸도 넓혔다. "09-02 21:12"는 16 크기에서 약 88유닛이라 86으로는
        // 끝이 "…"로 잘렸다.
        // 아랫줄이 없는 칸(연락처, 번호를 지운 통화기록)은 윗줄을 칸 가운데에 둔다.
        // 두 줄짜리와 같은 자리에 두면 글자가 칸 위쪽에 붙어 아래가 텅 비어 보인다.
        bool twoLines = !string.IsNullOrEmpty(line2);
        float topY = twoLines ? 3f : (height - 20f) * 0.5f;

        float rightW = string.IsNullOrEmpty(right) ? 0f : 104f;
        var t1 = NewText("L1", cell.transform, line1, 16, FontStyles.Normal, GoldLight, TextAlignmentOptions.MidlineLeft);
        PlaceTL(t1.rectTransform, RowPadX, topY, w - RowPadX * 2f - rightW, 20f);

        if (twoLines)
        {
            var t2 = NewText("L2", cell.transform, line2, 16, FontStyles.Normal, GoldDim, TextAlignmentOptions.MidlineLeft);
            PlaceTL(t2.rectTransform, RowPadX, 23f, w - RowPadX * 2f, 20f);
        }
        if (!string.IsNullOrEmpty(right))
        {
            var tr = NewText("R", cell.transform, right, 16, FontStyles.Normal, GoldDim, TextAlignmentOptions.MidlineRight);
            PlaceTL(tr.rectTransform, w - RowPadX - rightW, topY, rightW, 20f);
        }

        var sep = NewImage("Sep", listContent, GoldFaint);
        PlaceTL(sep.rectTransform, RowPadX, y + height - 1f, w - RowPadX * 2f, 1f);

        listContent.sizeDelta = new Vector2(w, y + height);
    }

    // 펼쳐 본 내용의 높이를 글 길이에 맞춰 늘린다 (길면 스크롤된다).
    private void LayoutDetail()
    {
        var content = (RectTransform)detailHeadText.transform.parent;
        float w = content.sizeDelta.x;
        float inner = w - RowPadX * 2f;

        detailHeadText.ForceMeshUpdate();
        float headH = string.IsNullOrEmpty(detailHeadText.text) ? 0f
            : detailHeadText.GetPreferredValues(detailHeadText.text, inner, 0f).y + 10f;
        PlaceTL(detailHeadText.rectTransform, RowPadX, 8f, inner, headH);

        detailBodyText.ForceMeshUpdate();
        float bodyH = detailBodyText.GetPreferredValues(detailBodyText.text, inner, 0f).y + 8f;
        PlaceTL(detailBodyText.rectTransform, RowPadX, 8f + headH, inner, bodyH);

        content.sizeDelta = new Vector2(w, 8f + headH + bodyH + 12f);
    }

    // ----- 통화기록 : 장이 넘어가도 쌓인다 -----
    private void FillCallLog()
    {
        foreach (var c in PhoneData.Calls())
        {
            string who = string.IsNullOrEmpty(c.name) ? c.number : c.name;
            AddRow($"[{c.type}] {who}", c.number, c.time, null);
        }
    }

    // ----- 문자 : 쌓인다. 누르면 본문 -----
    private void FillMessages()
    {
        foreach (var m in PhoneData.Messages())
        {
            string who = string.IsNullOrEmpty(m.name) ? m.number : m.name;
            string head = m.direction == "보냄" ? $"{who}에게" : $"{who}";
            var copy = m;
            AddRow(head, OneLine(m.text), m.time,
                   () => ShowDetail("문자", $"{head}\n{copy.time}", copy.text));
        }
    }

    // ----- 연락처 : 장과 상관없이 늘 같다 -----
    private void FillContacts()
    {
        foreach (var c in PhoneData.Contacts())
        {
            // 번호와 메모 중 적힌 것만 이어 붙인다. 번호 칸을 비워 두면 예전 식으로는
            // "   ·   고등학교 동창"처럼 가운뎃점이 덩그러니 앞에 남았다.
            string sub = c.number;
            if (!string.IsNullOrEmpty(c.memo))
            {
                sub = string.IsNullOrEmpty(sub) ? c.memo : $"{sub}   ·   {c.memo}";
            }
            AddRow(c.name, sub, "", null);
        }
    }

    // ----- 이메일 : 쌓인다. 누르면 본문 -----
    private void FillEmail()
    {
        foreach (var m in PhoneData.Mails())
        {
            var copy = m;
            AddRow(m.subject, m.from, m.time,
                   () => ShowDetail("이메일", $"{copy.subject}\n보낸사람 {copy.from}   {copy.time}", copy.body));
        }
    }

    // ----- 인터넷 : 다른 앱처럼 쌓인다 (새 글이 위) -----
    // 예전에는 지금 장의 글만 보여줘서 장이 넘어가면 글이 전부 사라졌다
    // (PhoneData.cs 윗부분 "한 번 보인 것은 끝까지 보인다" 주석 참고).
    private void FillInternet()
    {
        foreach (var s in PhoneData.Sites())
        {
            var copy = s;
            AddRow($"[{s.title}] {s.headline}", "", "",
                   () => ShowDetail(copy.title, copy.headline, copy.body), 34f);
        }
    }

    // 목록 한 줄에 미리보기로 넣을 때 줄바꿈을 지운다.
    private static string OneLine(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Replace("\r", " ").Replace("\n", " ");
    }

    // ---------------------------------------------------------------------------------
    // 작은 도우미들
    // ---------------------------------------------------------------------------------
    private static GameObject NewContainer(string name, Transform parent, float top, float height, float width)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        PlaceTL((RectTransform)go.transform, 0f, top, width, height);
        return go;
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // ===== 글꼴을 여기서 입히는 이유 (도트 글꼴) =====
    // 예전에는 Build() 맨 끝에서 UIFontHelper.ApplyToChildren(overlay)를 한 번만 불렀다.
    // 그래서 그때 이미 만들어져 있던 것(제목줄·소프트키·앱 이름·키패드 숫자)만 도트 글꼴이
    // 되고, 나중에 만들어지는 것 - 목록 한 칸(AddRow) - 은 TMP 기본
    // 글꼴(LiberationSans)로 남았다. 거기엔 한글이 없어서 TMP가 대체 글꼴(나눔바른고딕)로
    // 그려 주었고, 결과적으로 핸드폰 "안쪽 내용"만 도트가 아닌 글꼴로 보였다.
    //
    // 글자를 만드는 이 한 곳에서 입히면, 언제 만들어지든 전부 같은 글꼴이 된다.
    // UIFontHelper.Apply는 환경설정의 글꼴(도트/바탕)을 따라가고, 도트 글꼴일 때는
    // 글자 크기를 16의 배수로 맞춘다(FontManager.SnapToPixelGrid).
    //
    // ===== 그래서 크기는 16의 배수로 적는다 =====
    // 16 눈금에 맞지 않는 크기(12, 13, 15 …)를 적으면 전부 16으로 올라붙는다. 몰라서 적으면
    // 글자가 칸을 넘치므로, 핸드폰 글자는 16(본문)과 32(큰 숫자)만 쓰고 칸 높이도 그에 맞춘다.
    private static TMP_Text NewText(string name, Transform parent, string text, float size, FontStyles style, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.raycastTarget = false;
        UIFontHelper.Apply(t);
        return t;
    }

    // 버튼 색: 바탕 Image를 흰색으로 두고 상태별 색을 곱해서 칠한다.
    private static ColorBlock Tint(Color normal, Color hover, Color pressed)
    {
        var c = ColorBlock.defaultColorBlock;
        c.normalColor = normal;
        c.highlightedColor = hover;
        c.selectedColor = normal;    // 누른 뒤에도 강조가 남지 않게
        c.pressedColor = pressed;
        c.disabledColor = normal;
        c.colorMultiplier = 1f;
        c.fadeDuration = 0.06f;
        return c;
    }

    // 부모의 왼쪽 위를 (0,0)으로 보고 x, y(아래 방향), 폭, 높이로 자리를 잡는다.
    private static void PlaceTL(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    // 부모 가운데에 정사각형으로 놓는다 (도트 원처럼 크기가 도트 칸에 딱 맞아야 하는 것들).
    // Stretch로 "안쪽으로 몇 유닛" 들이는 방식은 부모 크기에 따라 결과가 달라져서
    // 도트 칸에서 어긋나기 쉽다. 그래서 크기를 숫자로 못 박는다.
    private static void CenterSized(RectTransform rt, float size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(size, size);
    }

    // ===== 모서리 깎인 상자 (도트) =====
    // 예전에는 여기서 "가장자리를 부드럽게 칠한" 둥근 사각형(RoundedSprite)을 만들었다.
    // 알파가 중간값으로 깔린 그림이라 도트 글꼴·도트 테두리 옆에서 그 부분만 해상도가
    // 다른 것처럼 겉돌았다. 지금은 말풍선·창·버튼과 똑같은 계단 모서리를 쓴다.
    //
    // radius(유닛)를 도트 칸 수로 바꿔서 넘긴다. 부르는 쪽 코드는 그대로 두었다:
    //   radius 40 -> 10칸 계단,  radius 12 -> 3칸,  radius 8 -> 2칸
    //
    // ===== 왜 "둥근" 계단인가 =====
    // 처음에는 창·버튼과 같은 45도 대각선 계단(UIKit.PixelBoxSprite)을 썼다. 그런데
    // 핸드폰은 모서리 반지름이 큰 편(덮개 위 92유닛)이라, 대각선으로 깎으니 모서리가
    // 둥글어지는 게 아니라 귀퉁이가 통째로 잘려서 육각형처럼 보였다.
    // (대각선은 모서리 넓이의 54%를 먹고, 사분원은 21%만 먹는다.)
    //
    // 그래서 핸드폰만 사분원 계단(UIKit.PixelRoundBoxSprite)을 쓴다. 다른 창·버튼은
    // 반지름이 작아서 대각선 쪽이 더 도트 UI다워 보이므로 그대로 둔다.
    private static void SetRounded(Image img, int radius, Color color)
    {
        if (img == null) return;

        int cut = Mathf.Max(1, Mathf.RoundToInt(radius / (float)DotUnit));
        ApplyDotSprite(img, PixelRoundBoxSprite(cut, DotUnit), DotUnit);
        img.color = color;
    }

    // ===== 동그란 키 (방향키 / 확인 버튼) =====
    // 위 SetRounded로 많이 깎으면 원이 아니라 팔각형이 되므로, 진짜 원은 도트로 찍는다.
    // diameter는 지름(유닛). Image 크기도 도트 칸에 딱 맞게 다시 잡아 준다.
    private static void SetDotCircle(Image img, float diameter, Color color)
    {
        if (img == null) return;

        ApplyDotCircle(img, diameter);
        img.color = color;
    }
}
