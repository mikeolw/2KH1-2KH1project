using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// =====================================================================================
// 미니게임 화면 공통 모양 (검정 테마)
// =====================================================================================
// 미션 카드(MinigameController), 타임어택 타이머(TimeAttackController), 타이밍 클릭,
// 금고 키패드, 복도 감시가 같은 색/테두리/버튼을 쓰도록 모아 둔다.
// 색은 선택지 화면(ChoicePanelStyle)·자료 뷰어와 같은 값이다.
public static class MinigameTheme
{
    // UITheme과 같은 무채색 단계다 (청회색에서 색기를 뺐고, 밝기는 그대로 둬서 대비가 유지된다).
    public static readonly Color Accent     = Hex(0xA1A1A1);
    public static readonly Color Text       = Hex(0xD9D9D9);
    public static readonly Color TextBright = Hex(0xE9E9E9);
    public static readonly Color TextDim    = Hex(0x989898);
    public static readonly Color Line       = Hex(0x3F3F3F);
    // Linear 색 공간에서는 반투명 알파가 생각보다 훨씬 비쳐 보여서(0.96도 뒤 배경이 번진다) 카드/버튼은 불투명으로 둔다.
    public static readonly Color Fill       = Hex(0x151515);
    public static readonly Color ButtonFill = Hex(0x212121);   // 카드 위 버튼은 카드보다 한 단계 밝게
    public static readonly Color ButtonHover = Hex(0x2E2E2E);
    public static readonly Color Well       = Hex(0x0D0D0D);                              // 입력칸 등 움푹한 곳
    // 성공/실패 신호는 검정 테마와 상관없이 색으로 알려 줘야 하므로 빨강·초록을 그대로 둔다.
    public static readonly Color Danger     = Hex(0xE25A4F);
    public static readonly Color Ok         = Hex(0x6FCF97);

    public static Color Hex(int rgb) =>
        new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

    public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

    // ---------------------------------------------------------------------------------
    // 부품
    // ---------------------------------------------------------------------------------
    public static Image AddImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // 가운데 기준으로 크기/위치 잡기.
    public static RectTransform Center(RectTransform rt, Vector2 size, Vector2 pos)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        return rt;
    }

    public static TMP_Text AddText(Transform parent, string name, float size, Color color,
                                   TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        UIFontHelper.Apply(text);
        return text;
    }

    // 테두리. 미니게임도 창·버튼과 같은 도트(픽셀아트) 테두리를 쓴다 - UIKit.PixelOutline 참고.
    // 마우스 올림 때 색을 바꾸려고 배열로 돌려준다 (길이 1).
    public static Image[] AddBorder(RectTransform rt, Color color, float width = UIKit.DotUnit)
    {
        return UIKit.AddBorder(rt, color, width);
    }

    // 카드 바탕: 어두운 면 + 테두리 + 위쪽 강조선.
    public static void StyleCard(RectTransform card)
    {
        var bg = card.GetComponent<Image>();
        if (bg == null) bg = card.gameObject.AddComponent<Image>();
        bg.color = Fill;
        // 바탕 모서리도 테두리와 똑같이 계단으로 깎는다 (UIKit.MakePixelBox)
        UIKit.MakePixelBox(bg);
        AddBorder(card, Line);
        var top = AddImage(card, "TopAccent", Accent);
        var trt = top.rectTransform;
        trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(0.5f, 1);
        trt.sizeDelta = new Vector2(0, 3); trt.anchoredPosition = Vector2.zero;
    }

    // 선택지와 같은 모양의 버튼 (어두운 면 + 테두리, 마우스 올림 때 밝아지고 왼쪽 막대).
    public static Button MakeButton(Transform parent, string name, string label, Vector2 size, Vector2 pos,
                                    Action onClick, float fontSize = 22f)
    {
        var img = AddImage(parent, name, ButtonFill);
        img.raycastTarget = true;
        // 바탕 모서리도 테두리와 똑같이 계단으로 깎는다 (UIKit.MakePixelBox)
        UIKit.MakePixelBox(img);
        var rt = Center(img.rectTransform, size, pos);

        var button = img.gameObject.AddComponent<Button>();
        button.targetGraphic = img;
        button.transition = Selectable.Transition.None;
        var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
        if (onClick != null) button.onClick.AddListener(() => onClick());

        var text = AddText(rt, "Label", fontSize, Text);
        Stretch(text.rectTransform);
        text.text = label;

        var hover = img.gameObject.AddComponent<ThemedButtonHover>();
        hover.Init(img, AddBorder(rt, Line), text, null);
        return button;
    }

    // 씬에 이미 있는 버튼(Image + Button + 글자 자식)에 같은 모양을 입힌다. 타이틀 메뉴에서 쓴다.
    // 마우스 올림 때는 왼쪽 강조 막대도 켜진다 (선택지와 같은 방식).
    public static void StyleButton(Button button, TMP_Text label, float fontSize)
    {
        if (button == null) return;
        var img = button.GetComponent<Image>();
        if (img == null) img = button.gameObject.AddComponent<Image>();
        img.color = ButtonFill;
        // 바탕 모서리도 테두리와 똑같이 계단으로 깎는다 (UIKit.MakePixelBox)
        UIKit.MakePixelBox(img);
        button.targetGraphic = img;
        button.transition = Selectable.Transition.None;
        var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;

        var rt = (RectTransform)button.transform;
        var border = AddBorder(rt, Line);
        var bar = AddImage(rt, "AccentBar", Accent);
        var brt = bar.rectTransform;
        brt.anchorMin = new Vector2(0, 0); brt.anchorMax = new Vector2(0, 1); brt.pivot = new Vector2(0, 0.5f);
        brt.sizeDelta = new Vector2(3f, 0f); brt.anchoredPosition = Vector2.zero;

        if (label != null)
        {
            label.fontSize = fontSize;
            label.fontStyle = FontStyles.Normal;
            label.alignment = TextAlignmentOptions.Center;
            label.characterSpacing = 4f;
            label.raycastTarget = false;
        }

        var hover = button.gameObject.GetComponent<ThemedButtonHover>();
        if (hover == null) hover = button.gameObject.AddComponent<ThemedButtonHover>();
        hover.Init(img, border, label, bar);
    }

    // ---------------------------------------------------------------------------------
    // 코드로 그리는 원형 그림 (링/원판/가장자리 붉은 테두리)
    // ---------------------------------------------------------------------------------
    private static readonly Dictionary<int, Sprite> ringCache = new Dictionary<int, Sprite>();

    // 256x256 안에 바깥 반지름이 꽉 찬 링. 가장자리는 1픽셀 부드럽게.
    public static Sprite RingSprite(float thickness)
    {
        int key = Mathf.RoundToInt(thickness * 10f);
        if (ringCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int size = 256;
        float outer = size / 2f - 2f;
        float inner = outer - thickness;
        var sprite = BuildRadial(size, d => Mathf.Clamp01(outer - d + 0.5f) * Mathf.Clamp01(d - inner + 0.5f));
        ringCache[key] = sprite;
        return sprite;
    }

    private static Sprite discCache;
    public static Sprite DiscSprite()
    {
        if (discCache != null) return discCache;
        const int size = 64;
        float r = size / 2f - 1f;
        discCache = BuildRadial(size, d => Mathf.Clamp01(r - d + 0.5f));
        return discCache;
    }

    // 가운데는 투명, 가장자리로 갈수록 진해지는 테두리 (피격 연출용).
    private static Sprite vignetteCache;
    public static Sprite VignetteSprite()
    {
        if (vignetteCache != null) return vignetteCache;
        const int size = 256;
        float half = size / 2f;
        vignetteCache = BuildRadial(size, d =>
        {
            float t = Mathf.Clamp01((d / half - 0.55f) / 0.6f);
            return t * t * (3f - 2f * t);
        });
        return vignetteCache;
    }

    private static Sprite BuildRadial(int size, Func<float, float> alphaAtDistance)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var center = new Vector2(size / 2f, size / 2f);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alphaAtDistance(d)) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    // ---------------------------------------------------------------------------------
    // 코드로 그리는 도트 그림 (화살표 / 마우스 커서)
    // ---------------------------------------------------------------------------------
    // 위의 원 그림(BuildRadial)은 가장자리를 부드럽게 깎지만, 이쪽은 점을 하나씩 찍어
    // 만드는 진짜 도트 그림이다. 그래서 filterMode를 Point로 둔다 - Bilinear로 두면
    // 키울 때 유니티가 점 사이를 섞어버려서 도트가 뭉개진다.
    //
    // 모양은 아래처럼 글자 그림으로 적어 둔다. '#'이 찍는 점, 그 외는 빈 칸이다.
    // 위에서 아래로 읽는 순서로 적고(사람이 보기 편하게), 텍스처는 아래에서 위로
    // 쌓이므로 만들 때 뒤집는다.

    // 위를 가리키는 화살표. 나머지 세 방향은 이 그림을 90도씩 돌려 쓴다.
    private static readonly string[] ArrowUpRows =
    {
        "................",
        ".......##.......",
        "......####......",
        ".....######.....",
        "....########....",
        "...##########...",
        "..############..",
        ".##############.",
        ".....######.....",
        ".....######.....",
        ".....######.....",
        ".....######.....",
        ".....######.....",
        ".....######.....",
        "................",
        "................",
    };

    // 마우스 커서(화살표 포인터). 왼쪽 위 끝이 "가리키는 점"이다.
    private static readonly string[] CursorRows =
    {
        "#...............",
        "##..............",
        "###.............",
        "####............",
        "#####...........",
        "######..........",
        "#######.........",
        "########........",
        "#########.......",
        "##########......",
        "######..........",
        "##.###..........",
        "#...###.........",
        "....###.........",
        ".....###........",
        "......##........",
    };

    private static Sprite arrowCache;
    private static Sprite cursorCache;

    public static Sprite ArrowSprite()
    {
        if (arrowCache == null) arrowCache = BuildDotSprite(ArrowUpRows, new Vector2(0.5f, 0.5f));
        return arrowCache;
    }

    // 커서는 "가리키는 점"이 왼쪽 위 끝이므로 피벗을 거기에 둔다. 그래야 이 그림을
    // 트랙 위 어느 지점에 놓았을 때, 그 지점을 가리키는 것으로 보인다.
    public static Sprite CursorSprite()
    {
        if (cursorCache == null)
        {
            int h = CursorRows.Length;
            int w = CursorRows[0].Length;
            cursorCache = BuildDotSprite(CursorRows, new Vector2(0.5f / w, 1f - 0.5f / h));
        }
        return cursorCache;
    }

    private static Sprite BuildDotSprite(string[] rows, Vector2 pivot)
    {
        int h = rows.Length;
        int w = rows[0].Length;

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Point;      // 도트가 네모로 남게 (위 설명 참고)

        var pixels = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            // rows[0]이 맨 윗줄이고 텍스처의 y=0은 맨 아랫줄이라 뒤집어 읽는다.
            string row = rows[h - 1 - y];
            for (int x = 0; x < w; x++)
            {
                bool on = x < row.Length && row[x] == '#';
                pixels[y * w + x] = new Color32(255, 255, 255, on ? (byte)255 : (byte)0);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), pivot);
    }

    // ---------------------------------------------------------------------------------
    // 피격 연출: 화면 흔들기 + 가장자리 붉은 번쩍임
    // ---------------------------------------------------------------------------------
    // 캔버스 바로 밑의 모든 화면(배경, 대화창, 조사 화면 …)을 같이 흔든다.
    // 흔드는 동안 다른 코드가 위치를 바꿔도 그 변화는 살리도록, 매 프레임 "지난번에 더한 만큼 빼고
    // 이번 만큼 더한다". 끝나면 더한 만큼만 빼서 원래 자리로 돌려놓는다.
    public static void PlayHit(Canvas canvas, float duration = 0.35f, float strength = 18f)
    {
        if (canvas == null) return;
        var runner = canvas.GetComponent<HitEffectRunner>();
        if (runner == null) runner = canvas.gameObject.AddComponent<HitEffectRunner>();
        runner.Play(duration, strength);
    }

    // =================================================================================
    private class ThemedButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Image bg;
        private Image[] border;
        private TMP_Text label;
        private Image accentBar;

        public void Init(Image background, Image[] borderLines, TMP_Text text, Image bar)
        {
            bg = background; border = borderLines; label = text; accentBar = bar;
            Set(false);
        }

        public void OnPointerEnter(PointerEventData e) => Set(true);
        public void OnPointerExit(PointerEventData e) => Set(false);
        private void OnDisable() => Set(false);

        private void Set(bool on)
        {
            if (bg != null) bg.color = on ? ButtonHover : ButtonFill;
            if (border != null) foreach (var b in border) if (b != null) b.color = on ? Accent : Line;
            if (label != null) label.color = on ? TextBright : Text;
            if (accentBar != null) accentBar.enabled = on;
        }
    }

    private class HitEffectRunner : MonoBehaviour
    {
        private Coroutine routine;
        private Image vignette;
        private readonly List<RectTransform> targets = new List<RectTransform>();
        private readonly List<Vector2> applied = new List<Vector2>();

        public void Play(float duration, float strength)
        {
            if (routine != null) { StopCoroutine(routine); Restore(); }
            routine = StartCoroutine(Run(duration, strength));
        }

        private IEnumerator Run(float duration, float strength)
        {
            EnsureVignette();
            targets.Clear();
            applied.Clear();
            foreach (Transform child in transform)
            {
                if (child == vignette.transform) continue;
                if (child is RectTransform rt) { targets.Add(rt); applied.Add(Vector2.zero); }
            }

            vignette.transform.SetAsLastSibling();
            vignette.gameObject.SetActive(true);

            const float flashDuration = 0.55f;
            float total = Mathf.Max(duration, flashDuration);
            for (float t = 0f; t < total; t += Time.unscaledDeltaTime)
            {
                float shake = t < duration ? 1f - t / duration : 0f;
                Vector2 offset = shake > 0f ? UnityEngine.Random.insideUnitCircle * strength * shake * shake : Vector2.zero;
                for (int i = 0; i < targets.Count; i++)
                {
                    if (targets[i] == null) continue;
                    targets[i].anchoredPosition += offset - applied[i];
                    applied[i] = offset;
                }

                float flash = 1f - Mathf.Clamp01(t / flashDuration);
                vignette.color = WithAlpha(Danger, 0.6f * flash * flash);
                yield return null;
            }

            Restore();
            vignette.gameObject.SetActive(false);
            routine = null;
        }

        private void Restore()
        {
            for (int i = 0; i < targets.Count; i++)
            {
                if (targets[i] != null) targets[i].anchoredPosition -= applied[i];
            }
            targets.Clear();
            applied.Clear();
        }

        private void EnsureVignette()
        {
            if (vignette != null) return;
            vignette = AddImage(transform, "HitVignette", WithAlpha(Danger, 0f));
            vignette.sprite = VignetteSprite();
            Stretch(vignette.rectTransform);
            vignette.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (routine != null) { StopCoroutine(routine); routine = null; }
            Restore();
            if (vignette != null) vignette.gameObject.SetActive(false);
        }
    }
}
