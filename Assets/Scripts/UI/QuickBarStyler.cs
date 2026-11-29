using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static UIKit;   // CreateText, PlaceTopLeft, AddRect, Stretch ... (UIKit.cs)

// =====================================================================================
// 퀵바(휴대폰/가방/설정) 버튼 모양 - Figma "QuickButton" 디자인을 씬 버튼에 입힌다
// =====================================================================================
// 씬의 QuickBarPanel 버튼들(Btn_Phone 등)은 흰 기본 버튼에 영어 글자만 있는 상태다.
// 씬 파일을 고치면 팀원끼리 충돌이 잦으므로(GameBootstrap 주석 참고) 게임이 시작될 때
// 코드로 모양만 바꾼다. 버튼의 onClick(UIManager.TogglePhone 등)은 그대로 둔다.
//
// ===== 모양 (Figma QuickButton 컴포넌트) =====
//   Default : 84x84 어두운 칸 + 얇은 회색 테두리 + 선 아이콘. 이름은 숨김.
//   Hover   : 테두리/아이콘이 밝아지고 칸 아래에 이름(휴대폰/가방/...)이 나타남.
//   Active  : 그 버튼이 여는 패널이 열려 있는 동안 아이콘 아래에 짧은 밝은 막대.
//   숫자    : 가방 아이콘 오른쪽 위에, 그 창을 마지막으로 연 뒤 새로 생긴 아이템 개수
//             (NewContentTracker). 창을 열면 사라진다.
//
// 그림: Assets/Resources/Illusts/UI/QuickBar/ (QuickButton_Box, Icon_Phone,
// Icon_Inven, Icon_Settings). 전부 흰색 128px이라 Image.color로 색을 입힌다.
// (Icon_Note.png는 수첩 기능을 없애면서 쓰지 않게 됐다 - 그림은 남아 있다)
// 테두리 그림이 없으면 모양을 바꾸지 않고 예전 버튼을 그대로 둔다.
public class QuickBarStyler : MonoBehaviour
{
    private const string SpriteFolder = "Illusts/UI/QuickBar/";
    private const float ButtonSize = 84f;
    private const float IconSize = 40f;
    private const float Spacing = 12f;

    // ----- 색 (Figma 디자인 값) -----
    // 칸 불투명도는 Figma 값(0.78 / 0.92)을 Linear 색 공간에 맞게 보정한 값이다.
    // 이 프로젝트는 Linear라서 반투명이 Figma보다 훨씬 옅게 섞인다(흰 배경 위에서 회색으로 뜸).
    // 보정식: a' = 1 - srgbToLinear(1 - a)
    // 색 값은 Figma 청회색에서 색기를 뺀 무채색이다 (밝기는 그대로라 대비는 같다).
    internal static readonly Color BoxColor = new Color(0x18 / 255f, 0x18 / 255f, 0x18 / 255f, 0.96f);
    internal static readonly Color BoxHoverColor = new Color(0x22 / 255f, 0x22 / 255f, 0x22 / 255f, 0.99f);
    internal static readonly Color StrokeColor = new Color32(0x45, 0x45, 0x45, 0xFF);
    internal static readonly Color StrokeHoverColor = new Color32(0xA1, 0xA1, 0xA1, 0xFF);
    internal static readonly Color IconColor = new Color32(0xB7, 0xB7, 0xB7, 0xFF);
    internal static readonly Color IconHoverColor = new Color32(0xF2, 0xF2, 0xF2, 0xFF);
    internal static readonly Color LabelColor = new Color32(0xE1, 0xE1, 0xE1, 0xFF);
    internal static readonly Color BadgeColor = new Color32(0xE1, 0xE1, 0xE1, 0xFF);       // 밝은 회색 동그라미
    internal static readonly Color BadgeTextColor = new Color32(0x18, 0x18, 0x18, 0xFF);   // 어두운 숫자
    private const float BadgeSize = 30f;

    // 씬 버튼 이름 -> (아이콘 파일, 이름표)
    private static readonly (string button, string icon, string label)[] Buttons =
    {
        ("Btn_Phone", "Icon_Phone", "휴대폰"),
        ("Btn_Inventory", "Icon_Inven", "가방"),
        ("Btn_Settings", "Icon_Settings", "설정"),
    };

    // ----- 잠겨 있는 버튼 -----
    // 휴대폰은 #01 사무실 조사에서 그 물건을 줍기 전까지 아예 숨긴다
    // (잠금 조건은 UIManager.IsPhoneUnlocked 참고).
    // 수첩 버튼(Btn_Note)은 기능 자체가 없어져서 GameBootstrap이 통째로 꺼둔다.
    // 버튼을 끄면 HorizontalLayoutGroup이 남은 버튼을 자동으로 당겨 빈자리를 메우므로,
    // 잠긴 칸이 구멍으로 보이지 않는다(퀵바의 카메라 버튼을 숨긴 것과 같은 방식).
    //
    // 모양 입히기(Apply)가 그림이 없어 중간에 멈추더라도 잠금은 걸려야 하므로,
    // 버튼을 찾아두는 일은 Apply와 따로 한다.
    private GameObject phoneButton;

    private void Start()
    {
        var phoneT = transform.Find("Btn_Phone");
        phoneButton = phoneT != null ? phoneT.gameObject : null;

        Apply();
        ApplyLocks();
    }

    // 물건을 줍는 순간(조사 중)에도 바로 반영되어야 해서 매 프레임 확인한다.
    // SetActive는 상태가 실제로 바뀔 때만 부르므로 레이아웃이 매 프레임 다시 계산되지는 않는다.
    private void Update()
    {
        ApplyLocks();
    }

    private void ApplyLocks()
    {
        SetButtonVisible(phoneButton, UIManager.IsPhoneUnlocked);
    }

    private static void SetButtonVisible(GameObject button, bool visible)
    {
        if (button == null || button.activeSelf == visible) return;
        button.SetActive(visible);
    }

    private void Apply()
    {
        // 테두리는 이제 코드로 그리지만(StyleButton 참고), 아이콘 그림들이 같은 폴더에
        // 있으므로 이 한 장으로 "퀵바 그림 폴더가 있는지"를 확인한다.
        var box = Resources.Load<Sprite>(SpriteFolder + "QuickButton_Box");
        if (box == null)
        {
            Debug.LogWarning("[QuickBarStyler] 퀵바 그림을 찾을 수 없어 예전 버튼 모양을 그대로 씁니다: Assets/Resources/" + SpriteFolder);
            return;
        }

        var layout = GetComponent<HorizontalLayoutGroup>();
        if (layout != null)
        {
            layout.spacing = Spacing;
            layout.padding = new RectOffset(0, 0, 0, 0);
            layout.childAlignment = TextAnchor.UpperLeft;
        }

        // 패널 배경이 있으면 지운다 (버튼만 떠 있게).
        var panelImage = GetComponent<Image>();
        if (panelImage != null) panelImage.color = new Color(0f, 0f, 0f, 0f);

        foreach (var (buttonName, iconName, label) in Buttons)
        {
            var t = transform.Find(buttonName);
            if (t == null) continue;
            var icon = Resources.Load<Sprite>(SpriteFolder + iconName);
            if (icon == null)
            {
                Debug.LogWarning("[QuickBarStyler] 아이콘 그림이 없어 이 버튼은 예전 모양 그대로 둡니다: " + iconName);
                continue;
            }
            StyleButton(t.gameObject, icon, label, PanelFor(buttonName), BadgeKindFor(buttonName));
        }
    }

    // 버튼이 여는 패널. 열려 있는 동안 Active 막대를 보여준다. 설정은 씬을 바꿔서 열리므로 없음.
    private static GameObject PanelFor(string buttonName)
    {
        var ui = UIManager.Instance;
        if (ui == null) return null;
        switch (buttonName)
        {
            case "Btn_Phone": return ui.phonePanel;
            case "Btn_Inventory": return ui.inventoryPanel;
            default: return null;
        }
    }

    // 새 항목 숫자를 띄울 버튼. 휴대폰은 아직 내용이 없어서 뺀다.
    private static NewContentTracker.Kind? BadgeKindFor(string buttonName)
    {
        switch (buttonName)
        {
            case "Btn_Inventory": return NewContentTracker.Kind.Item;
            default: return null;
        }
    }

    private static void StyleButton(GameObject go, Sprite icon, string label, GameObject panel, NewContentTracker.Kind? badgeKind)
    {
        var le = go.GetComponent<LayoutElement>();
        if (le == null) le = go.AddComponent<LayoutElement>();
        le.minWidth = le.preferredWidth = ButtonSize;
        le.minHeight = le.preferredHeight = ButtonSize;
        le.flexibleWidth = le.flexibleHeight = 0f;

        // 버튼 자체 Image = 어두운 칸 (클릭 영역도 이것)
        var bg = go.GetComponent<Image>();
        if (bg != null)
        {
            bg.sprite = null;
            bg.type = Image.Type.Simple;
            bg.color = BoxColor;
            bg.raycastTarget = true;
        }
        var button = go.GetComponent<Button>();
        if (button != null) button.transition = Selectable.Transition.None;   // 색은 아래 QuickButtonView가 직접 바꾼다

        // 바탕 모서리도 테두리와 똑같이 계단으로 깎는다.
        // (바탕을 네모로 두면 깎인 테두리 밖으로 네모 귀퉁이가 삐져나온다)
        if (bg != null) UIKit.MakePixelBox(bg);

        // 테두리: 창·버튼과 같은 도트(픽셀아트) 선.
        // 예전에는 QuickButton_Box 그림을 썼는데 모서리가 매끈하게 둥글고 경계가
        // 반투명이라 도트 글꼴 옆에서 그 부분만 겉돌았다. 코드로 만든 계단 테두리로 바꾼다.
        var frame = NewImage("Frame", go.transform,
                             UIKit.PixelFrameSprite(UIKit.DotCut, UIKit.DotUnit), StrokeColor);
        // 캔버스 배율까지 감안해 입힌다 (UIKit.DotPixelMultiplier 설명 참고).
        UIKit.ApplyDotSprite(frame, frame.sprite, UIKit.DotUnit);
        frame.preserveAspect = false;
        Stretch(frame.rectTransform);

        // 아이콘
        var ico = NewImage("Icon", go.transform, icon, IconColor);
        var irt = ico.rectTransform;
        irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.5f);
        irt.pivot = new Vector2(0.5f, 0.5f);
        irt.sizeDelta = new Vector2(IconSize, IconSize);
        irt.anchoredPosition = Vector2.zero;

        // 열려 있음 표시 막대
        var bar = NewImage("ActiveBar", go.transform, null, LabelColor);
        var brt = bar.rectTransform;
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0f);
        brt.pivot = new Vector2(0.5f, 0f);
        brt.sizeDelta = new Vector2(34f, 3f);
        brt.anchoredPosition = new Vector2(0f, 8f);
        bar.gameObject.SetActive(false);

        // 이름표: 원래 있던 영어 글자(Text (TMP))를 재사용해 칸 아래로 옮긴다.
        var text = go.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            text.text = label;
            text.fontSize = 18;
            text.fontStyle = FontStyles.Bold;
            text.color = LabelColor;
            text.alignment = TextAlignmentOptions.Top;
            text.enableAutoSizing = false;
            text.raycastTarget = false;
            var trt = text.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.sizeDelta = new Vector2(120f, 28f);
            trt.anchoredPosition = new Vector2(0f, -8f);
            UIFontHelper.Apply(text);
            text.gameObject.SetActive(false);
        }

        // 새 항목 숫자 (칸 안쪽 오른쪽 위 모서리의 동그라미)
        TMP_Text badgeText = null;
        GameObject badge = null;
        if (badgeKind.HasValue)
        {
            var badgeImg = NewImage("NewBadge", go.transform, CircleSprite(), BadgeColor);
            var bdr = badgeImg.rectTransform;
            bdr.anchorMin = bdr.anchorMax = new Vector2(1f, 1f);
            bdr.pivot = new Vector2(0.5f, 0.5f);
            bdr.sizeDelta = new Vector2(BadgeSize, BadgeSize);
            bdr.anchoredPosition = new Vector2(-(BadgeSize / 2f + 3f), -(BadgeSize / 2f + 3f));   // 칸 안쪽 오른쪽 위 모서리 (칸 밖으로 넘치지 않게)
            badge = badgeImg.gameObject;

            var countGo = new GameObject("Count", typeof(RectTransform));
            countGo.transform.SetParent(badge.transform, false);
            Stretch((RectTransform)countGo.transform);
            badgeText = countGo.AddComponent<TextMeshProUGUI>();
            badgeText.fontSize = 16;
            badgeText.fontStyle = FontStyles.Bold;
            badgeText.alignment = TextAlignmentOptions.Center;
            badgeText.color = BadgeTextColor;
            badgeText.raycastTarget = false;
            UIFontHelper.Apply(badgeText);
            badge.SetActive(false);
        }

        var view = go.GetComponent<QuickButtonView>();
        if (view == null) view = go.AddComponent<QuickButtonView>();
        view.Init(bg, frame, ico, bar.gameObject, text != null ? text.gameObject : null, panel);
        if (badgeKind.HasValue) view.InitBadge(badgeKind.Value, badge, badgeText);
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        img.preserveAspect = sprite != null;
        return img;
    }

    // 숫자 동그라미용 원 그림 (에셋 없이 코드로, 가장자리를 부드럽게).
    private static Sprite circleSprite;
    private static Sprite CircleSprite()
    {
        if (circleSprite != null) return circleSprite;
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[size * size];
        float r = size / 2f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = Mathf.Clamp01(r - d + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return circleSprite;
    }

}
