using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================================
// 코드로 UI를 그릴 때 쓰는 공용 부품
// =====================================================================================
// 화면 UI를 그림 파일 없이 코드로 그리면서(자료 뷰어, 선택지, 세이브 화면, 대사 기록...)
// "글자 만들기", "Figma 좌표로 놓기", "얇은 선 상자", "닫기 X" 같은 같은 코드가 파일마다
// 복사되어 있었다. 여기 한 곳에 모아 두고 다들 이걸 쓴다.
//
// ===== 쓰는 법 =====
// 파일 맨 위에 `using static UIKit;` 를 적으면 UIKit. 없이 바로 부를 수 있다:
//   var t = CreateLabel(box, "Title", "대화 기록", 36, FontStyles.Bold, UITheme.Title);
//   PlaceTopLeft(t.rectTransform, 56f, 58f, 600f, 54f);
//
// ===== 좌표 =====
// PlaceTopLeft / AddRect는 Figma와 같은 좌표계다: 부모의 왼쪽 위가 (0,0), 아래로 갈수록 y가 커진다.
// (유니티는 원래 위로 갈수록 y가 커지므로 여기서 뒤집어 준다.) Figma에서 읽은 x, y, w, h를
// 그대로 넣으면 된다.
public static class UIKit
{
    // ---------------------------------------------------------------------------------
    // 배치
    // ---------------------------------------------------------------------------------

    // 부모를 꽉 채운다. inset만큼 안쪽으로 들인다.
    public static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    // Figma 좌표(부모 왼쪽 위 기준, 아래로 +)로 놓는다.
    public static void PlaceTopLeft(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    // 부모 가운데 기준으로 놓고 돌린다 (X 표시 / 꺾쇠를 짧은 선으로 그릴 때).
    public static void CenterRotated(RectTransform rt, Vector2 offset, float angle)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = offset;
        rt.localEulerAngles = new Vector3(0f, 0f, angle);
    }

    // ---------------------------------------------------------------------------------
    // 도트(픽셀아트) 테두리
    // ---------------------------------------------------------------------------------
    // ===== 왜 도트인가 =====
    // 이 게임의 메인 글꼴은 도트 글꼴(Neo둥근모)이다. 그 옆에 매끈하게 둥근 모서리나
    // 반투명하게 흐려진 선이 있으면 그 부분만 해상도가 다른 것처럼 겉돈다.
    // 그래서 창·버튼의 가장 바깥 테두리를 말풍선과 똑같은 방식으로 그린다.
    //
    //   - 선 굵기는 도트 한 칸(DotUnit)으로 어디서나 똑같다
    //   - 모서리는 "한 칸씩 똑같은 보폭으로" 깎인 계단. 한 칸짜리 계단이 대각선으로 이어진다
    //   - 알파는 0 아니면 1. 안티에일리어싱(반투명 경계)을 넣지 않는다
    //   - FilterMode.Point + 9-slice라서 창이 아무리 커져도 계단이 흐려지지 않는다
    //
    // 모서리 모양 (cut = 2, ■ 한 칸이 DotUnit):
    //
    //     · · ■ ■ ■ ■      <- 위 가로선
    //     · ■ ■ · · ·      <- 계단 한 칸
    //     ■ ■ · · · ·      <- 계단 한 칸
    //     ■ · · · · ·      <- 왼쪽 세로선
    //
    // DotUnit : 화면에 보이는 "도트 한 칸"의 크기 (1440x1080 기준 단위).
    //           선 굵기이자 모서리 계단 한 칸의 크기다.
    //           값을 키우면 선이 굵고 모서리가 많이 깎이고, 줄이면 날카로워진다.
    //           (SpeechBubble.PixelStep이 이 값을 그대로 쓴다 - 말풍선과 같은 눈금)
    public const int DotUnit = 4;

    // 모서리를 몇 칸 깎을지. 2면 두 단 계단이 되어 가장 흔한 도트 UI 모양이 된다.
    public const int DotCut = 2;

    // ---------------------------------------------------------------------------------
    // 캔버스 배율 보정 - 도트 한 칸이 화면 픽셀에 "정수로" 떨어지게 한다
    // ---------------------------------------------------------------------------------
    // ===== 왜 필요한가 =====
    // 위 BuildPixelSprite는 알파가 0 아니면 1인, 반투명 경계가 전혀 없는 그림을 만든다.
    // FilterMode.Point도 켜 둔다. 그런데도 실제 화면에서는 도트 테두리가 희끄무레하게
    // 번져 보였다. 원인은 그림이 아니라 "캔버스 배율"이다.
    //
    //   CanvasScaler = ScaleWithScreenSize, 기준 해상도 1440x1080
    //   게임 화면이 1035px 폭이면  ->  배율 = 1035 / 1440 = 0.72
    //   도트 한 칸 DotUnit(4유닛)  ->  화면에서 4 x 0.72 = 2.88픽셀
    //
    // 2.88픽셀은 정수가 아니다. 그래서 도트 한 칸의 경계가 화면 픽셀의 한가운데를 가로지르고,
    // 그 픽셀은 "칠해진 부분 88%"로 계산되어 회색(#363636 같은)이 된다. 칠하는 그림이
    // 아무리 선명해도, 그 그림을 0.72배로 줄이는 단계에서 회색이 생기는 것이다.
    // (자리는 AspectRatioKeeper가 canvas.pixelPerfect = true로 이미 정수에 맞춰 두었다.
    //  남은 건 크기뿐이다.)
    //
    // ===== 어떻게 고치는가 =====
    // 도트 한 칸을 4유닛에서 살짝 늘려서, 배율을 곱한 결과가 정수가 되게 만든다.
    //
    //   화면 픽셀 = 4 x 0.72 = 2.88  ->  가장 가까운 정수 3픽셀로 맞추고 싶다
    //   그러려면 도트 한 칸이 3 / 0.72 = 4.1667유닛이어야 한다
    //
    // 9-slice의 가장자리 크기는 pixelsPerUnitMultiplier로 조절된다. 이 값이 커지면
    // 텍스처 1픽셀이 차지하는 유닛이 작아지므로(= 테두리가 가늘어지므로), 테두리를
    // 4 -> 4.1667유닛으로 늘리려면 4 / 4.1667 = 0.96을 넣으면 된다. 즉:
    //
    //   multiplier = (도트 한 칸 x 배율) / round(도트 한 칸 x 배율) = 2.88 / 3 = 0.96
    //
    // 유닛 크기가 4%쯤 달라지는 셈이지만 화면에서는 보이지 않는다. 대신 도트 경계가
    // 정확히 픽셀 경계에 떨어지므로 회색이 사라진다.
    //
    // ===== 창 크기가 바뀌면 =====
    // 배율이 바뀌면 보정값도 다시 계산해야 한다. 그래서 이 방식으로 만든 Image를
    // 아래 dotSprites 목록에 적어 두고, AspectRatioKeeper가 해상도 변화를 감지했을 때
    // RefreshDotSprites()를 불러 전부 다시 계산한다.

    // 보정이 필요한 Image 한 장의 기록. step은 그 Image가 쓰는 도트 한 칸의 크기다.
    private struct DotSprite
    {
        public Image img;
        public int step;
    }

    private static readonly List<DotSprite> dotSprites = new List<DotSprite>();

    // 마지막으로 계산에 쓴 캔버스 배율. 0이면 아직 한 번도 못 읽었다는 뜻.
    private static float lastKnownCanvasScale;

    // 이 Image가 올라가 있는 캔버스의 배율. 못 찾으면 마지막으로 알던 값을 쓴다.
    //
    // Graphic.canvas는 이 Image가 실제로 그려지는 뿌리 Canvas를 돌려준다. 다만 아직
    // 캔버스 밑에 붙지 않은 상태(막 new GameObject로 만든 직후)면 null이다. 그럴 때는
    // 다른 Image에서 읽어 둔 값을 쓰고, 창 크기가 바뀔 때 어차피 다시 계산된다.
    private static float CanvasScaleOf(Graphic g)
    {
        if (g != null)
        {
            Canvas c = g.canvas;
            if (c != null && c.scaleFactor > 0.0001f)
            {
                lastKnownCanvasScale = c.scaleFactor;
                return c.scaleFactor;
            }
        }
        return lastKnownCanvasScale > 0.0001f ? lastKnownCanvasScale : 1f;
    }

    // 도트 한 칸(step 유닛)이 화면 정수 픽셀에 떨어지게 하는 pixelsPerUnitMultiplier.
    public static float DotPixelMultiplier(Graphic g, int step)
    {
        if (step < 1) step = 1;

        float onScreen = step * CanvasScaleOf(g);          // 화면에서 차지하는 픽셀 수
        int snapped = Mathf.Max(1, Mathf.RoundToInt(onScreen));
        return onScreen / snapped;
    }

    // ===== 도트 그림을 Image에 입히는 공통 통로 =====
    // 도트 테두리를 쓰는 곳은 모두 이걸 거친다 (UIKit, SpeechBubble, QuickBarStyler).
    // 여기 한 곳만 고치면 게임 전체의 도트 선명도가 같이 바뀐다.
    public static void ApplyDotSprite(Image img, Sprite sprite, int step)
    {
        if (img == null) return;

        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = DotPixelMultiplier(img, step);

        // 창 크기가 바뀔 때 다시 계산할 수 있게 적어 둔다.
        //
        // 중복은 걸러내지 않는다. 같은 Image에 두 번 입히는 경우(모양만 바꿀 때)가 있지만,
        // 같은 값을 두 번 계산하는 것뿐이라 결과가 달라지지 않는다. 반대로 매번 목록을
        // 훑어서 중복을 찾으면 창을 여닫을 때마다 O(목록 길이)만큼 느려져서 더 나쁘다.
        //
        // 대신 목록이 너무 길어지면 그때 한 번 청소한다. 씬을 옮기거나 창을 여닫으면
        // 예전 Image는 사라지는데(= null), 창 크기를 한 번도 안 바꾸면 청소할 기회가
        // 없어서 빈칸만 쌓이기 때문이다.
        dotSprites.Add(new DotSprite { img = img, step = step });
        if (dotSprites.Count > DotSpriteSweepAt) SweepDeadDotSprites();
    }

    // 목록이 이만큼 길어지면 사라진 Image를 치운다. 한 화면에 도트 테두리가 수백 개까지는
    // 나오니 그보다 넉넉하게 잡는다.
    private const int DotSpriteSweepAt = 2048;

    private static void SweepDeadDotSprites()
    {
        for (int i = dotSprites.Count - 1; i >= 0; i--)
        {
            if (dotSprites[i].img == null) dotSprites.RemoveAt(i);
        }
    }

    // ===== 해상도가 바뀐 뒤 전부 다시 계산 =====
    // AspectRatioKeeper가 부른다. 이미 사라진 Image는 목록에서 치운다.
    public static void RefreshDotSprites()
    {
        // 배율을 먼저 새로 읽어 둔다. 살아 있는 Image 아무거나 하나면 된다.
        lastKnownCanvasScale = 0f;

        for (int i = dotSprites.Count - 1; i >= 0; i--)
        {
            Image img = dotSprites[i].img;
            if (img == null)
            {
                dotSprites.RemoveAt(i);                      // 씬이 바뀌어 사라진 것
                continue;
            }
            img.pixelsPerUnitMultiplier = DotPixelMultiplier(img, dotSprites[i].step);
        }
    }

    // 만들어 둔 그림을 기억해 둔다 (cut/step 조합마다 한 장).
    private static readonly Dictionary<int, Sprite> pixelBoxCache = new Dictionary<int, Sprite>();
    private static readonly Dictionary<int, Sprite> pixelFrameCache = new Dictionary<int, Sprite>();

    // ===== 속이 찬 상자 =====
    // 모서리만 계단으로 깎인 흰 사각형. 창·버튼의 "바탕"에 쓴다.
    // 바탕까지 이걸로 깔아야 모서리가 테두리와 똑같이 깎인다.
    // (바탕을 그냥 네모로 두면 테두리 밖으로 네모 귀퉁이가 삐져나온다)
    public static Sprite PixelBoxSprite(int cut, int step)
    {
        if (cut < 1) cut = 1;
        if (step < 1) step = 1;

        int key = cut * 1000 + step;
        if (pixelBoxCache.TryGetValue(key, out var cached) && cached != null) return cached;

        var sprite = BuildPixelSprite(cut, step, false);
        pixelBoxCache[key] = sprite;
        return sprite;
    }

    // ===== 속이 빈 테두리 =====
    // 위 상자에서 속을 파낸 것. 어디서나 정확히 한 칸(step) 두께다.
    // 안쪽이 비어 있으므로 바탕 위에 그냥 덮으면 된다.
    public static Sprite PixelFrameSprite(int cut, int step)
    {
        if (cut < 1) cut = 1;
        if (step < 1) step = 1;

        int key = cut * 1000 + step;
        if (pixelFrameCache.TryGetValue(key, out var cached) && cached != null) return cached;

        var sprite = BuildPixelSprite(cut, step, true);
        pixelFrameCache[key] = sprite;
        return sprite;
    }

    // ===== 모서리가 "둥글게" 깎인 상자 =====
    // 위 PixelBoxSprite는 모서리를 45도 대각선으로 깎는다. 몇 칸까지는 그게 가장 흔한
    // 도트 UI 모양이지만, 많이 깎으면(반지름 92유닛 = 23칸) 둥글어지는 게 아니라
    // 귀퉁이가 통째로 잘려 나가서 팔각형이 된다. 대각선은 모서리 넓이의 54%를 먹는다.
    //
    // 이건 칸 가운데가 사분원 안에 들어오는지로 판정해서, 계단이지만 둥근 모양을 만든다.
    // 같은 반지름에서 깎이는 넓이가 21%뿐이라 원래 둥근 모서리와 거의 같아 보인다.
    //
    //   cut = 12 일 때 (왼쪽 위 귀퉁이만, ■ = 칠한 칸)
    //     대각선                  둥근
    //     ············■          ·········■■■■
    //     ·······■■■■■■          ····■■■■■■■■■
    //     ···■■■■■■■■■■          ··■■■■■■■■■■■
    //     ■■■■■■■■■■■■■          ■■■■■■■■■■■■■
    //
    // 속을 비운(테두리만) 것은 만들지 않는다. 지금은 필요한 곳이 없고, 사분원을 한 칸
    // 두께로 파내면 45도 부근에서 선이 끊어지기 쉬워 따로 손봐야 하기 때문이다.
    private static readonly Dictionary<int, Sprite> pixelRoundCache = new Dictionary<int, Sprite>();

    public static Sprite PixelRoundBoxSprite(int cut, int step)
    {
        if (cut < 1) cut = 1;
        if (step < 1) step = 1;

        int key = cut * 1000 + step;
        if (pixelRoundCache.TryGetValue(key, out var cached) && cached != null) return cached;

        int c = cut * step;        // 모서리에서 깎여 나가는 길이
        int S = c * 2 + 2;         // 가운데 2칸은 9-slice로 늘어나는 부분

        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Point,
        };

        var px = new Color[S * S];
        float r2 = (float)cut * cut;
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                // 가장 가까운 가장자리에서 몇 칸(b) 떨어져 있나
                int bx = Mathf.Min(x, S - 1 - x) / step;
                int by = Mathf.Min(y, S - 1 - y) / step;

                bool inside;
                if (bx >= cut || by >= cut)
                {
                    // 모서리에서 벗어난 자리(가장자리를 따라가는 부분)는 그냥 상자 안이다.
                    inside = true;
                }
                else
                {
                    // 사분원의 중심은 안쪽으로 cut칸 들어간 자리다.
                    // 칸의 "가운데"(+0.5)까지의 거리를 재는 게 도트 원의 흔한 방식이다.
                    float ax = cut - bx - 0.5f;
                    float ay = cut - by - 0.5f;
                    inside = ax * ax + ay * ay <= r2;
                }

                px[y * S + x] = new Color(1f, 1f, 1f, inside ? 1f : 0f);
            }
        }
        tex.SetPixels(px);
        tex.Apply();

        var sprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0,
                                   SpriteMeshType.FullRect, new Vector4(c, c, c, c));
        pixelRoundCache[key] = sprite;
        return sprite;
    }

    // ===== 도트로 찍은 원 =====
    // 위의 PixelBoxSprite는 모서리를 대각선 계단으로 깎기 때문에, 많이 깎으면 원이 아니라
    // 팔각형이 된다. 방향키처럼 진짜 동그래야 하는 것은 이걸 쓴다.
    //
    // 칸 하나에 텍스처 1픽셀을 쓰고(지름 dots*2 픽셀) FilterMode.Point로 늘린다.
    // 9-slice가 아니라 Image.Type.Simple로 통째로 늘리는 그림이므로 쓰는 쪽에서
    // Image 크기를 지름의 정수배로 잡아 주는 게 좋다 (ApplyDotCircle 참고).
    //
    //   dots = 4 일 때 (■ = 칠한 칸)
    //     · ■ ■ ■ ■ ■ ■ ·
    //     ■ ■ ■ ■ ■ ■ ■ ■
    //     ■ ■ ■ ■ ■ ■ ■ ■
    //     · ■ ■ ■ ■ ■ ■ ·
    private static readonly Dictionary<int, Sprite> pixelCircleCache = new Dictionary<int, Sprite>();

    public static Sprite PixelCircleSprite(int dots)
    {
        if (dots < 1) dots = 1;
        if (pixelCircleCache.TryGetValue(dots, out var cached) && cached != null) return cached;

        int n = dots * 2;                       // 한 변에 들어가는 칸 수 = 지름
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Point,
        };

        var px = new Color[n * n];
        float r2 = (float)dots * dots;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                // 칸의 가운데가 원 안에 들어오면 칠한다. 이게 도트 원의 가장 흔한 방식이다.
                float ox = x + 0.5f - dots;
                float oy = y + 0.5f - dots;
                bool on = ox * ox + oy * oy <= r2;
                px[y * n + x] = new Color(1f, 1f, 1f, on ? 1f : 0f);
            }
        }
        tex.SetPixels(px);
        tex.Apply();

        var sprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0,
                                   SpriteMeshType.FullRect);
        pixelCircleCache[dots] = sprite;
        return sprite;
    }

    // ===== 도트 원을 Image에 입힌다 =====
    // diameter는 화면에 띄우고 싶은 지름(유닛)이다. 그 안에 도트 몇 칸이 들어갈지를
    // DotUnit으로 나눠서 정하고, Image 크기도 딱 그만큼으로 맞춘다.
    // 9-slice가 아니라 통째로 늘리는 그림이라 pixelsPerUnitMultiplier는 듣지 않는다.
    // 캔버스 배율이 정수가 아니면 칸 크기가 한 픽셀씩 들쭉날쭉해지지만, Point 필터라
    // 흐려지지는 않는다 (도트 그림을 정수배가 아닌 배율로 띄울 때의 흔한 모습이다).
    public static void ApplyDotCircle(Image img, float diameter)
    {
        if (img == null) return;

        int dots = Mathf.Max(1, Mathf.RoundToInt(diameter / (DotUnit * 2f)));
        img.sprite = PixelCircleSprite(dots);
        img.type = Image.Type.Simple;

        // 부모를 꽉 채우도록(Stretch) 잡힌 것은 크기를 건드리지 않는다. 그런 RectTransform의
        // sizeDelta는 "크기"가 아니라 "부모보다 얼마나 더/덜"이라는 뜻이어서, 여기서 덮어쓰면
        // 자리가 엉뚱하게 틀어진다.
        var rt = img.rectTransform;
        if (rt.anchorMin == rt.anchorMax)
        {
            rt.sizeDelta = new Vector2(dots * 2 * DotUnit, dots * 2 * DotUnit);
        }
    }

    // 실제로 텍스처를 칠하는 부분. hollow면 바깥 한 칸만 남기고 속을 비운다.
    private static Sprite BuildPixelSprite(int cut, int step, bool hollow)
    {
        int c = cut * step;        // 모서리에서 깎여 나가는 길이
        int S = c * 2 + 2;         // 가운데 2칸은 9-slice로 늘어나는 부분

        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            // 이게 빠지면 늘릴 때 계단이 흐려진다 (도트 스타일의 핵심)
            filterMode = FilterMode.Point,
        };

        var px = new Color[S * S];
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                // 가장 가까운 가장자리에서 몇 픽셀(d) / 몇 칸(b) 떨어져 있나
                int dx = Mathf.Min(x, S - 1 - x);
                int dy = Mathf.Min(y, S - 1 - y);
                int bx = dx / step;
                int by = dy / step;

                // 칸 번호의 합이 cut 이상이면 깎인 모서리 안쪽, 즉 상자 안이다.
                bool inside = bx + by >= cut;

                // 속을 비울 때: 가장자리에서 한 칸을 들어간 상자 안쪽을 지운다.
                // 합을 cut+1로 한 칸만 올리기 때문에 테두리가 어디서나 정확히 한 칸
                // 두께가 되고, 모서리도 한 칸짜리 계단이 대각선으로 이어진다.
                // (cut+2로 하면 모서리에서만 선이 두꺼워 보인다)
                bool hole = hollow && dx >= step && dy >= step && bx + by >= cut + 1;

                px[y * S + x] = new Color(1f, 1f, 1f, inside && !hole ? 1f : 0f);
            }
        }
        tex.SetPixels(px);
        tex.Apply();

        // 9-slice 가장자리는 깎인 부분(c)까지. 가운데 2칸만 늘어난다.
        //
        // pixelsPerUnit을 100으로 주는 이유: 캔버스의 Reference Pixels Per Unit이 100이라
        // 이렇게 두면 텍스처 1픽셀이 화면 1단위가 된다. 즉 선 굵기가 정확히 step 단위다.
        return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0,
                             SpriteMeshType.FullRect, new Vector4(c, c, c, c));
    }

    // ===== 이미 있는 바탕 Image를 도트 상자로 바꾼다 =====
    // 색은 건드리지 않고 모양만 바꾼다. 테두리까지 두르려면 PixelBox를 쓰면 된다.
    public static void MakePixelBox(Image img, float thickness = DotUnit, int cut = DotCut)
    {
        if (img == null) return;
        int step = Step(thickness);
        // 9-slice 가장자리를 캔버스 배율까지 감안해 입힌다 (DotPixelMultiplier 설명 참고).
        ApplyDotSprite(img, PixelBoxSprite(cut, step), step);
    }

    // ===== 창·버튼의 가장 바깥 테두리 =====
    // 대상 위에 속이 빈 도트 테두리 한 장을 덮는다. 안쪽은 비어 있어 바탕이 그대로 보인다.
    // 마우스 올림 때 색을 바꿀 수 있게 만든 Image를 돌려준다.
    public static Image PixelOutline(RectTransform target, Color color,
                                     float thickness = DotUnit, int cut = DotCut)
    {
        var go = new GameObject("PixelOutline", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(target, false);
        Stretch((RectTransform)go.transform);

        var img = go.GetComponent<Image>();
        int step = Step(thickness);
        ApplyDotSprite(img, PixelFrameSprite(cut, step), step);
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // 바탕 모양 + 테두리를 한 번에. 창이나 버튼의 가장 바깥 선은 보통 이것 하나면 된다.
    //   var box = ...;                       // 바탕 Image
    //   UIKit.PixelBox(box, UITheme.Line);   // 모서리 깎고 테두리까지
    public static Image PixelBox(Image background, Color lineColor,
                                 float thickness = DotUnit, int cut = DotCut)
    {
        if (background == null) return null;
        MakePixelBox(background, thickness, cut);
        return PixelOutline(background.rectTransform, lineColor, thickness, cut);
    }

    // 버튼 바탕을 도트 상자로 만든다. filled면 속이 찬 상자, 아니면 테두리만 남긴다.
    // Image 한 장으로 끝나므로 Button의 색 틴트(마우스 올림/누름)가 그대로 먹는다.
    public static void MakePixelButton(Image img, bool filled, float thickness = DotUnit, int cut = DotCut)
    {
        if (img == null) return;
        int step = Step(thickness);
        ApplyDotSprite(img, filled ? PixelBoxSprite(cut, step) : PixelFrameSprite(cut, step), step);
    }

    // ===== 그림 대신 코드로 그리는 "상자" 부품들 =====
    // Figma에서 뽑은 버튼·토글 그림은 모서리가 매끈하게 둥글고 경계가 반투명이라,
    // 도트 글꼴·도트 테두리 옆에 놓으면 그 부분만 해상도가 다른 것처럼 겉돈다.
    // 다행히 모양이 "테두리 상자" 아니면 "속이 찬 상자" 둘 중 하나뿐이라 코드로 똑같이 그릴 수 있다.
    // (글자나 그림이 같이 들어 있는 CloseBox·ItemImageFrame 같은 건 여기 넣지 않는다)
    //
    // 색은 원래 그림이 쓰던 색 그대로다:
    //   Button_Primary   속이 찬 상자  A1A1A1 = UITheme.Accent    - [돌아가기] 같은 주 버튼
    //   Button_Secondary 테두리 상자   3F3F3F = UITheme.Line      - [종료하기] 같은 보조 버튼
    //   Toggle_Off       테두리 상자   3F3F3F = UITheme.Line
    //   Toggle_On        속이 찬 상자  2F2F2F = UITheme.OnFill + A1A1A1 테두리
    //   Option_ArrowBox  테두리 상자   3F3F3F = UITheme.Line
    //
    // 아는 이름이면 그 Image를 도트 상자로 만들고 true를 돌려준다.
    // 모르는 이름이면 아무것도 하지 않고 false를 돌려주므로, 부르는 쪽은 평소대로 그림을 불러오면 된다.
    public static bool TryPixelBoxPart(Image img, string spriteName)
    {
        if (img == null || string.IsNullOrEmpty(spriteName)) return false;

        // "Illusts/UI/Settings/Button_Primary" 처럼 폴더가 붙어 올 수 있어 마지막 토막만 본다.
        int slash = spriteName.LastIndexOf('/');
        string key = slash >= 0 ? spriteName.Substring(slash + 1) : spriteName;

        bool filled;
        Color color;
        Color rim = new Color(0f, 0f, 0f, 0f);   // 상자 위에 따로 두르는 테두리 (투명이면 안 두른다)
        switch (key)
        {
            case "Button_Primary":
                filled = true; color = UITheme.Accent; break;
            case "Toggle_On":
                filled = true; color = UITheme.OnFill; rim = UITheme.Accent; break;
            case "Button_Secondary":
            case "Toggle_Off":
            case "Option_ArrowBox":
                filled = false; color = UITheme.Line; break;
            default:
                return false;
        }

        MakePixelButton(img, filled);
        img.color = color;
        SetPixelRim(img.rectTransform, rim);
        return true;
    }

    // 상자 위에 두르는 테두리 한 장. 토글처럼 켜짐/꺼짐이 오가도 Image를 새로 만들지 않고
    // 이름으로 찾아 다시 쓴다 (안 그러면 누를 때마다 테두리가 한 장씩 쌓인다).
    private static void SetPixelRim(RectTransform target, Color color)
    {
        var existing = target.Find("PixelOutline");
        if (color.a <= 0f)
        {
            if (existing != null) existing.gameObject.SetActive(false);
            return;
        }
        if (existing != null)
        {
            existing.gameObject.SetActive(true);
            var img = existing.GetComponent<Image>();
            if (img != null) img.color = color;
            return;
        }
        PixelOutline(target, color);
    }

    // 두께를 "도트 몇 칸"으로 바꾼다. 0 이하가 들어와도 최소 한 칸은 되게 한다.
    private static int Step(float thickness)
    {
        return Mathf.Max(1, Mathf.RoundToInt(thickness));
    }

    // ---------------------------------------------------------------------------------
    // 도형
    // ---------------------------------------------------------------------------------

    // 색 사각형 (선, 막대, 구분선). 클릭은 받지 않는다.
    public static Image AddRect(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        PlaceTopLeft((RectTransform)go.transform, x, y, w, h);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // 상자 테두리. 창·버튼과 같은 도트(픽셀아트) 테두리 한 장을 덮는다 (PixelOutline).
    //
    // 예전에는 얇은 선 4개를 따로 그렸고, 부르는 쪽은 마우스 올림 때 색을 바꾸려고
    // 4개를 받아 돌면서 칠했다. 지금은 한 장이면 되지만 그쪽 코드를 그대로 두려고
    // 길이 1짜리 배열로 돌려준다 (foreach로 도는 쪽은 고칠 필요가 없다).
    //
    // 바탕 모서리까지 같이 깎으려면 AddBorder 대신 PixelBox(바탕Image, 색)를 쓰면 된다.
    public static Image[] AddBorder(RectTransform target, Color color,
                                    float thickness = DotUnit, int cut = DotCut)
    {
        return new[] { PixelOutline(target, color, thickness, cut) };
    }

    // ===== 새 창 만들기 =====
    // 화면을 덮는 창(검은 막 97%)을 만들고, 층(UILayers)과 창 목록(ModalStack) 등록까지 한 번에 한다.
    // 이걸로 만들면 Esc로 닫기 / 떠 있는 동안 대사 멈춤 / 다른 UI와의 앞뒤 순서가 자동으로 맞는다.
    //   parent         : 보통 UILayers.RootCanvas().transform
    //   layer          : Panel(수첩·설정 같은 일반 창) / Detail(조사 상세) / Dialog(반드시 골라야 하는 창) ...
    //   onEscape       : Esc를 눌렀을 때 할 일 (보통 닫기). null이면 Esc로 닫히지 않는다.
    //   blocksDialogue : 떠 있는 동안 대사 넘기기/자동 진행을 멈출지
    // 돌려받은 오브젝트 아래에 창 내용을 만들고, 켜고 끄는 것으로 창을 여닫는다.
    public static GameObject CreateWindow(Transform parent, string name, UILayer layer,
                                          System.Action onEscape, bool blocksDialogue = true)
    {
        var root = CreateScreenDim(parent, name);
        UILayers.Place(root, layer);
        ModalStack.Register(root, onEscape, blocksDialogue);
        return root;
    }

    // 화면 전체를 덮는 검은 막(97%)만 만든다. 창이면 위 CreateWindow를 쓴다.
    // 클릭을 받아서 뒤의 게임 화면이 눌리지 않게 막는다.
    public static GameObject CreateScreenDim(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Stretch((RectTransform)go.transform);
        var img = go.GetComponent<Image>();
        img.color = UITheme.ScreenDim;
        img.raycastTarget = true;
        return go;
    }

    // ---------------------------------------------------------------------------------
    // 글자
    // ---------------------------------------------------------------------------------

    // 여러 줄 글자 (본문, 대사). 줄바꿈은 TextMeshPro 기본값(자동 줄바꿈)을 그대로 둔다.
    public static TMP_Text CreateText(Transform parent, string name, string text, float size, FontStyles style, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.TopLeft;
        tmp.raycastTarget = false;   // 글자가 클릭을 가로채지 않게
        return tmp;
    }

    // 한 줄 글자 (제목, 머리말, 버튼 글자). 칸보다 길면 줄을 바꾸지 않고 "…"로 자른다.
    public static TMP_Text CreateLabel(Transform parent, string name, string text, float size, FontStyles style, Color color)
    {
        var tmp = CreateText(parent, name, text, size, style, color);
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        return tmp;
    }

    // ---------------------------------------------------------------------------------
    // 버튼
    // ---------------------------------------------------------------------------------

    // 테두리만 있는 버튼. 클릭은 투명한 바탕이 받는다.
    // 마우스 올림 표시는 AddHoverLine으로 따로 붙인다.
    public static Button CreateOutlinedButton(Transform parent, string name, float x, float y, float w, float h,
                                              UnityEngine.Events.UnityAction onClick, out Image[] border)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        PlaceTopLeft(rt, x, y, w, h);
        // 클릭만 받는 투명 바탕. Linear 색 공간이라 알파 0.01만 줘도 회색 상자로 보이므로 0.
        go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
        border = AddBorder(rt, UITheme.Line);
        var btn = go.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        if (onClick != null) btn.onClick.AddListener(onClick);
        return btn;
    }

    // 마우스를 올리면 테두리를 밝게, marks(글자·아이콘)를 markHover 색으로.
    public static UIHoverLine AddHoverLine(GameObject target, Image[] border, Graphic[] marks, Color markNormal, Color markHover)
    {
        var hover = target.AddComponent<UIHoverLine>();
        hover.Init(border, marks, markNormal, markHover);
        return hover;
    }

    // 닫기 X (48x48) + 아래 "ESC" 표기. x, y는 X 상자의 왼쪽 위.
    public static Button CreateCloseButton(Transform parent, float x, float y, UnityEngine.Events.UnityAction onClick)
    {
        var close = CreateOutlinedButton(parent, "CloseButton", x, y, 48f, 48f, onClick, out var border);
        var a = AddRect(close.transform, "CrossA", 0f, 0f, 16f, 1.6f, UITheme.ButtonText);
        var b = AddRect(close.transform, "CrossB", 0f, 0f, 16f, 1.6f, UITheme.ButtonText);
        CenterRotated(a.rectTransform, Vector2.zero, 45f);
        CenterRotated(b.rectTransform, Vector2.zero, -45f);
        AddHoverLine(close.gameObject, border, new Graphic[] { a, b }, UITheme.ButtonText, UITheme.Title);

        var esc = CreateLabel(parent, "EscHint", "ESC", 11, FontStyles.Bold, UITheme.Muted);
        esc.alignment = TextAlignmentOptions.Top;
        esc.characterSpacing = 10f;
        PlaceTopLeft(esc.rectTransform, x, y + 54f, 48f, 16f);
        return close;
    }

    // ---------------------------------------------------------------------------------
    // 화면 머리말 / 꼬리말
    // ---------------------------------------------------------------------------------

    // ▬ (강조 막대)
    // KICKER  (머리말, 작은 영문)
    // 제목    (큰 글자)
    // x, y는 강조 막대의 왼쪽 위. 머리말은 y+16, 제목은 y+32에 놓인다.
    public static void CreateHeader(Transform parent, float x, float y, string kicker, string title,
                                    out TMP_Text kickerText, out TMP_Text titleText, float width = 900f)
    {
        AddRect(parent, "TopAccent", x, y, 120f, 3f, UITheme.Accent);
        kickerText = CreateLabel(parent, "Kicker", kicker, 14, FontStyles.Bold, UITheme.Kicker);
        kickerText.characterSpacing = 20f;
        PlaceTopLeft(kickerText.rectTransform, x, y + 16f, width, 20f);
        titleText = CreateLabel(parent, "Title", title, 36, FontStyles.Bold, UITheme.Title);
        PlaceTopLeft(titleText.rectTransform, x, y + 32f, width, 54f);
    }

    // 맨 아래 조작 안내 한 줄 ("← → 넘기기 · Esc 닫기")
    public static TMP_Text CreateFootHint(Transform parent, float x, float y, float width, string text)
    {
        var hint = CreateLabel(parent, "FootHint", text, 15, FontStyles.Normal, UITheme.Hint);
        PlaceTopLeft(hint.rectTransform, x, y, width, 22f);
        return hint;
    }
}
