using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================================
// 종이질감 연출 - 단색 종이 + 선화 (+ 흰 종이에만 종이결)
// =====================================================================================
// 프롤로그와 엔딩의 일부 구간에서 쓰는 연출이다. 평소 화면 대신:
//
//   흰 종이 + 검은 선화   (Paper = White)  -> 종이결을 깔고 천천히 바꾼다
//   검은 종이 + 흰 선화   (Paper = Black)  -> 단색 한 장만. 아무것도 움직이지 않는다
//
// ===== 왜 검은 종이에는 종이결이 없나 =====
// 검은 바탕에서 종이결은 '밝은 점'으로 나타난다. 흰 바탕의 '어두운 얼룩'과 달리 밝은
// 점은 눈에 훨씬 크게 띄어서, 세기를 아무리 낮춰도 종이가 아니라 화면 지직거림처럼
// 보였다. 더구나 흰 선화는 그 밝은 점과 색이 같아서 선이 결에 묻힌다.
// 그래서 검은 종이는 투박한 단색 한 장으로 둔다 - 움직이는 것이 아무것도 없다.
//
// 흰 종이에서는 결이 어두운 얼룩으로 깔려서 선화(검정)와 섞이지 않고, 손으로 그린
// 종이를 넘겨 가며 찍은 것처럼 보인다. 그쪽만 남겨 둔다.
//
// ===== 켜고 끄기 =====
// 시나리오 CSV의 Paper 칸으로 줄 단위로 켜고 끈다 (DialogueSystem의 ResolvePaperModes 참고).
//   (빈칸)  앞 줄 그대로
//   White   흰 종이 + 검은 선화
//   Black   검은 종이 + 흰 선화
//   Off     연출 끄기 (평소 화면으로)
// PaperBackground 칸(TRUE/FALSE)은 배경 그림도 선화로 같이 얹을지 정한다.
//
// ===== 그림은 어디서 오나 =====
// 색을 코드로 바꾸지 않는다. 두 분이 변환해 둔 선화 PNG를 그대로 쓴다:
//   Assets/Resources/Illusts/Standings/Ink_Black/  (검은 선화)
//   Assets/Resources/Illusts/Standings/Ink_White/  (흰 선화)
// 파일 이름은 평소 그림과 똑같다. 어느 폴더에서 찾을지는 IllustLoader가 바꾼다.
//
//   (색을 코드로 입히지 않는 이유: 지금 스탠딩은 속이 꽉 찬 흑백 명암 그림이라,
//    검정으로 물들이면 선화가 아니라 실루엣이 된다. 그래서 선화는 그림으로 받는다.)
//
// ===== 화면에 쌓이는 순서 =====
//   [종이] -> 배경(선화) -> 소품 -> 스탠딩(선화) -> [종이결] -> 대화창/UI
//
// "종이"는 화면을 꽉 채우는 불투명한 단색 판이고, 맨 아래에 깔린다. 이 연출을 쓰는
// 장면의 배경 그림은 투명한 선화라서, 종이가 그 뒤에서 받쳐 줘야 선이 보인다.
// (종이를 배경 위에 덮으면 선화까지 가려져 빈 종이만 남는다.)
// 검은 종이에서는 [종이결]이 아예 없으므로, 그 자리가 비고 바로 대화창으로 이어진다.
//
// ===== 왜 Multiply(겹치기)가 아닌가 =====
// 종이결은 보통 겹치기(곱하기)로 깐다. 지금은 흰 종이에만 결을 깔아서 곱하기로도 되지만,
// 평범한 알파 겹침을 쓰고 결 무늬의 "진하기"만 알파에 담아 둔다. 셰이더가 필요 없고,
// Image.color의 알파 하나로 세기를 조절할 수 있어서다(GrainStrength).
public class PaperEffectController : MonoBehaviour
{
    // 종이 색. CSV의 Paper 칸 값과 1:1로 대응된다.
    public enum Mode
    {
        Off,      // 연출 끔 (평소 화면)
        White,    // 흰 종이 + 검은 선화
        Black,    // 검은 종이 + 흰 선화
    }

    // ---------------------------------------------------------------------------------
    // 보기 설정 (여기 숫자만 바꾸면 연출 느낌이 달라진다)
    // ---------------------------------------------------------------------------------

    // 흰 종이 색. 완전한 흰색보다 살짝 죽인 쪽이 종이처럼 보인다(결과 같이 쓰므로).
    private static readonly Color WhitePaper = new Color32(0xF2, 0xEF, 0xE6, 0xFF);

    // 검은 종이 색. 결도 없고 움직이지도 않는 투박한 한 장이라, 종이 흉내를 내지 않고
    // 그냥 검정으로 둔다. (살짝 띄운 0C0C0E로 두었던 것은 결을 깔던 때의 값이다.)
    private static readonly Color BlackPaper = Color.black;

    // 종이결의 진하기. 0이면 결이 안 보이고, 커질수록 거칠어진다. 흰 종이에서만 쓴다.
    private const float GrainStrength = 0.05f;

    // 종이결을 1초에 몇 번 바꿀지. 두 장을 천천히 번갈아 보여준다.
    // 예전에는 10번이었는데, 그 속도로는 종이가 아니라 화면 지직거림처럼 보였다.
    private const float GrainPerSecond = 2f;

    // 만들어 둘 종이결 장수. 두 장이면 "종이를 한 장 넘겼다"는 느낌이 나고,
    // 많아질수록 가만히 흔들리는 것처럼 보여 오히려 산만해진다.
    private const int GrainFrameCount = 2;

    // 종이결 그림 한 장의 크기. 1440x1080 화면에 펼쳤을 때 결 한 칸이 정확히
    // 4유닛(= UIKit.DotUnit, 도트 한 칸)이 되도록 1/4로 잡았다. 화면의 도트 눈금과
    // 결의 눈금이 맞아떨어져서 결이 어중간하게 뭉개지지 않는다.
    private const int GrainWidth = 360, GrainHeight = 270;

    // ---------------------------------------------------------------------------------
    // 지금 상태
    // ---------------------------------------------------------------------------------

    public static PaperEffectController Instance { get; private set; }

    // 지금 켜져 있는 종이 색. 꺼져 있으면 Off.
    public static Mode Current { get; private set; } = Mode.Off;

    // 배경 그림도 선화로 같이 얹고 있는가.
    public static bool WithBackground { get; private set; }

    private Image paperImage;        // 화면을 꽉 채우는 단색 종이
    private Image backgroundInk;     // 그 위에 얹는 배경 선화 (종이의 자식)
    private Image grainImage;        // 맨 위의 종이결

    private Sprite[] grainFrames;
    private int grainIndex;
    private float grainTimer;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---------------------------------------------------------------------------------
    // CSV 칸 읽기
    // ---------------------------------------------------------------------------------
    // Paper 칸의 글자를 Mode로 바꾼다. 빈칸이면 "앞 줄 그대로"라는 뜻이라 여기서
    // 다루지 않는다 - 빈칸 이어받기는 DialogueSystem이 CSV를 읽을 때 미리 처리한다.
    //
    // 엑셀이 대소문자를 멋대로 바꾸는 일이 잦아서 전부 소문자로 맞춰 비교한다.
    // 알아듣지 못하는 글자가 적혀 있으면 경고를 남기고 연출을 끈다(오타로 장면이
    // 통째로 이상해지는 것보다, 평소 화면으로 나오는 쪽이 눈에 띄고 고치기 쉽다).
    public static bool TryParseMode(string raw, out Mode mode)
    {
        mode = Mode.Off;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        switch (raw.Trim().ToLowerInvariant())
        {
            case "white": mode = Mode.White; return true;
            case "black": mode = Mode.Black; return true;
            case "off":
            case "none":
            case "false": mode = Mode.Off; return true;
            default:
                Debug.LogWarning(
                    $"[PaperEffect] CSV의 Paper 칸에 알 수 없는 값이 적혀 있습니다: \"{raw}\"\n" +
                    "  - 쓸 수 있는 값: White / Black / Off (빈칸이면 앞 줄 그대로)");
                return false;
        }
    }

    // ---------------------------------------------------------------------------------
    // 켜기 / 끄기
    // ---------------------------------------------------------------------------------
    // DialogueSystem이 대사 한 줄을 보여줄 때마다 부른다. 상태가 그대로면 아무것도 하지
    // 않으므로 매 줄 불러도 괜찮다. 배경 선화만은 배경이 바뀌었을 수 있어서 매번 맞춰 준다.
    public static void Apply(Mode mode, bool withBackground)
    {
        var stage = StageController.Instance;
        if (stage == null || stage.targetCanvas == null) return;

        // 끄는 경우: 아직 만들어진 적이 없으면 할 일이 없다.
        if (mode == Mode.Off && Instance == null)
        {
            if (IllustLoader.SetInkSet(IllustLoader.InkSet.Normal)) ReloadStandings();
            Current = Mode.Off;
            WithBackground = false;
            return;
        }

        if (Instance == null)
        {
            var go = new GameObject("PaperEffect");
            go.transform.SetParent(stage.targetCanvas.transform, false);
            Instance = go.AddComponent<PaperEffectController>();
        }

        Instance.ApplyInternal(mode, withBackground);
    }

    private void ApplyInternal(Mode mode, bool withBackground)
    {
        bool modeChanged = Current != mode;
        Current = mode;
        WithBackground = withBackground;

        // ----- 1) 선화 벌을 바꾼다 -----
        // 흰 종이에는 검은 선화를, 검은 종이에는 흰 선화를 얹는다.
        IllustLoader.InkSet want =
            mode == Mode.White ? IllustLoader.InkSet.Black :
            mode == Mode.Black ? IllustLoader.InkSet.White :
                                 IllustLoader.InkSet.Normal;

        bool inkChanged = IllustLoader.SetInkSet(want);

        // ----- 2) 종이와 종이결을 켜거나 끈다 -----
        if (mode == Mode.Off)
        {
            if (paperImage != null) paperImage.gameObject.SetActive(false);
            if (grainImage != null) grainImage.gameObject.SetActive(false);
        }
        else
        {
            // 종이결은 흰 종이(검은 선화)에만 깐다. 검은 종이(흰 선화)는 투박한 단색
            // 한 장으로 끝낸다 - 맨 위 "왜 검은 종이에는 종이결이 없나" 참고.
            bool useGrain = mode == Mode.White;

            EnsureLayers(useGrain);

            paperImage.color = useGrain ? WhitePaper : BlackPaper;
            paperImage.gameObject.SetActive(true);

            // 흰 종이로 들어왔다가 검은 종이로 넘어가는 경우가 있어서, 만들어 둔 결 판이
            // 남아 있으면 꺼 둔다(없으면 만들지 않는다).
            if (grainImage != null)
            {
                if (useGrain)
                {
                    // 결 그림 자체는 흰색이고 알파에만 무늬가 담겨 있다. 여기서 색만 정한다.
                    Color ink = Color.black;
                    ink.a = GrainStrength;
                    grainImage.color = ink;
                }
                grainImage.gameObject.SetActive(useGrain);
            }

            SortLayers();
            RefreshBackgroundInk();
        }

        // ----- 3) 이미 떠 있는 스탠딩을 새 선화 벌로 다시 불러온다 -----
        // 그림 이름은 그대로고 찾는 폴더만 달라지므로, 다시 부르지 않으면 안 바뀐다.
        if (inkChanged || modeChanged) ReloadStandings();
    }

    // 배경 선화를 지금 배경에 맞춰 갈아 끼운다.
    // 배경이 바뀌는 줄마다 불리므로, 같은 그림이면 건드리지 않는다.
    private void RefreshBackgroundInk()
    {
        var stage = StageController.Instance;
        if (stage == null) return;

        if (!WithBackground || Current == Mode.Off)
        {
            if (backgroundInk != null) backgroundInk.gameObject.SetActive(false);
            return;
        }

        string name = stage.CurrentBackgroundName;
        if (string.IsNullOrEmpty(name) || name == "none")
        {
            if (backgroundInk != null) backgroundInk.gameObject.SetActive(false);
            return;
        }

        // 선화 벌의 배경만 쓴다. 평소 배경은 아래 단색 종이에 가려져 있으므로 올리지 않는다.
        // (선화 배경이 아직 없으면 단색 종이만 깔린다 - 그것도 쓸 만한 그림이다.)
        Sprite sprite = IllustLoader.LoadBackgroundInk(name);
        if (sprite == null)
        {
            if (backgroundInk != null) backgroundInk.gameObject.SetActive(false);
            return;
        }

        backgroundInk.sprite = sprite;
        backgroundInk.gameObject.SetActive(true);
    }

    // ---------------------------------------------------------------------------------
    // 화면에 깔 판 만들기
    // ---------------------------------------------------------------------------------
    // withGrain이 false면 종이결 판은 아예 만들지 않는다. 검은 종이만 쓰는 장면에서는
    // 결 그림(360x270 두 장)을 만드는 일 자체가 없어진다.
    private void EnsureLayers(bool withGrain)
    {
        var stage = StageController.Instance;
        if (stage == null || stage.targetCanvas == null) return;

        if (paperImage == null)
        {
            paperImage = NewFullScreen("Paper_Sheet", stage.targetCanvas.transform);

            // 배경 선화는 종이의 자식으로 둔다. 자식은 언제나 부모 위에 그려지므로
            // 순서를 따로 맞출 필요가 없다.
            backgroundInk = NewFullScreen("Paper_BackgroundInk", paperImage.transform);
            backgroundInk.preserveAspect = true;
            backgroundInk.gameObject.SetActive(false);
        }

        if (withGrain && grainImage == null)
        {
            grainImage = NewFullScreen("Paper_Grain", stage.targetCanvas.transform);
            BuildGrainFrames();
            if (grainFrames != null && grainFrames.Length > 0) grainImage.sprite = grainFrames[0];
        }
    }

    private static Image NewFullScreen(string objectName, Transform parent)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var img = go.GetComponent<Image>();
        img.raycastTarget = false;   // 대사창 클릭을 가로채지 않게
        return img;
    }

    // ===== 쌓는 순서 맞추기 =====
    // StageController가 만드는 순서(배경 -> 소품 -> 스탠딩)는 정해져 있지만, 번호 자체는
    // 씬에 따라 달라질 수 있어서 그때그때 읽어서 맞춘다.
    //   종이   : 맨 아래 (= 배경보다 **뒤**)
    //   종이결 : 가장 뒤쪽 스탠딩 바로 위 (= 스탠딩까지 덮고, 대화창보다는 아래)
    //
    // ===== 왜 종이가 배경보다 뒤인가 =====
    // 이 연출을 쓰는 장면의 배경 그림은 '투명한 선화'다(배경 칸이 비어 있고 선만 그려져
    // 있다). 그래서 종이를 배경 위에 덮으면 선화까지 통째로 가려져 빈 종이만 남는다.
    // 맨 아래에 깔아야 그 위로 선화가 비친다.
    private void SortLayers()
    {
        var stage = StageController.Instance;
        if (stage == null || stage.standingSlots == null) return;

        // ===== 이미 제자리면 건드리지 않는다 (중요) =====
        // 이 함수는 대사 한 줄마다 불린다. 그런데 SetSiblingIndex는 "빼서 그 자리에 다시
        // 끼우는" 동작이라, 이미 제자리에 있는 것을 또 옮기면 번호가 한 칸씩 밀린다.
        //
        // 그래서 "이미 맨 아래인가"만 보고, 아니면 그때만 옮긴다.
        if (paperImage != null && paperImage.transform.GetSiblingIndex() != 0)
        {
            paperImage.transform.SetAsFirstSibling();
        }

        // 종이를 끼워 넣으면 그 위 번호가 밀리므로 다시 읽는다.
        if (grainImage != null)
        {
            int highest = -1;
            foreach (var slot in stage.standingSlots)
            {
                if (slot == null) continue;
                highest = Mathf.Max(highest, slot.transform.GetSiblingIndex());
            }
            if (highest < 0) return;

            if (grainImage.transform.GetSiblingIndex() <= highest)
            {
                grainImage.transform.SetSiblingIndex(highest + 1);
            }
        }
    }

    private static void ReloadStandings()
    {
        var stage = StageController.Instance;
        if (stage == null || stage.standingSlots == null) return;

        foreach (var slot in stage.standingSlots)
        {
            if (slot != null) slot.Reload();
        }
    }

    // ---------------------------------------------------------------------------------
    // 종이결 바꾸기
    // ---------------------------------------------------------------------------------
    private void Update()
    {
        // 흰 종이에서만 결이 넘어간다. 검은 종이(흰 선화)는 멈춘 한 장이므로 여기서 걸러낸다.
        if (Current != Mode.White || grainImage == null || grainFrames == null || grainFrames.Length == 0)
        {
            return;
        }

        // Time.unscaledDeltaTime을 쓰는 이유: 연출 도중에 시간이 멈추는 곳(일시정지, 창)이
        // 있어도 종이는 계속 넘어가야 멈춘 그림처럼 보이지 않는다.
        grainTimer += Time.unscaledDeltaTime;

        float step = 1f / Mathf.Max(0.001f, GrainPerSecond);
        if (grainTimer < step) return;

        // 한 프레임에 여러 장이 밀렸어도 한 장만 넘긴다(창을 오래 가렸다가 돌아왔을 때
        // 그림이 우르르 지나가지 않게).
        grainTimer = 0f;
        grainIndex = (grainIndex + 1) % grainFrames.Length;
        grainImage.sprite = grainFrames[grainIndex];
    }

    // ===== 종이결 그림 만들기 =====
    // 그림 파일 없이 코드로 만든다. 색은 전부 흰색이고 "진하기"만 알파에 담는다.
    // 그래야 Image.color 하나로 흰 종이(어두운 결)와 검은 종이(밝은 결)를 모두 낼 수 있다.
    //
    // ===== 왜 화소마다 무작위로 찍지 않는가 =====
    // 예전에는 화소 하나하나에 아무 숫자나 넣었다. 그러면 '종이'가 아니라 '모래알'이
    // 되고, 더구나 그게 1초에 열 번 바뀌니 옛날 TV 지직거림처럼 보였다. 검은 종이에서는
    // 밝은 점이 더 튀어서 특히 심했다.
    //
    // 그래서 큰 얼룩부터 잔 결까지 세 켜를 겹친다. 켜마다 성긴 격자에 아무 숫자나 넣고
    // 그 사이를 부드럽게 이어 붙이면(value noise), 덩어리진 무늬가 나온다. 이게 종이를
    // 빛에 비췄을 때 보이는 섬유 뭉침과 비슷하다.
    //   큰 얼룩  : 손바닥만 한 농담 차이
    //   중간 결  : 종이 짜임
    //   잔 결    : 표면의 꺼끌함
    private void BuildGrainFrames()
    {
        grainFrames = new Sprite[GrainFrameCount];

        for (int f = 0; f < GrainFrameCount; f++)
        {
            var tex = new Texture2D(GrainWidth, GrainHeight, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                // 화면에 펼쳤을 때 결 한 칸이 도트 한 칸과 맞아떨어지므로, 흐리지 않게 둔다.
                filterMode = FilterMode.Point,
            };

            // 장마다 다른 무늬가 나오도록 씨앗을 바꾼다. 같은 씨앗이면 언제 실행해도
            // 같은 무늬가 나와서, 팀원끼리 화면이 달라지는 일이 없다.
            int seed = 20260101 + f * 7919;

            // 세 켜의 세기를 다 더하면 1이 되도록 맞춰 둔다 (결과가 0~1 안에 들어온다).
            var field = new float[GrainWidth * GrainHeight];
            AddNoiseLayer(field, 12, 0.50f, seed);        // 큰 얼룩
            AddNoiseLayer(field, 40, 0.32f, seed + 1);    // 중간 결
            AddNoiseLayer(field, 110, 0.18f, seed + 2);   // 잔 결

            var px = new Color32[field.Length];
            for (int i = 0; i < px.Length; i++)
            {
                // 제곱해서 어두운 쪽으로 눌러 준다. 그래야 대부분은 거의 안 보이고
                // 군데군데만 결이 드러나서, 종이를 고르게 칠한 것처럼 보이지 않는다.
                float n = Mathf.Clamp01(field[i]);
                px[i] = new Color32(255, 255, 255, (byte)(n * n * 255f));
            }

            tex.SetPixels32(px);
            tex.Apply();

            grainFrames[f] = Sprite.Create(
                tex, new Rect(0, 0, GrainWidth, GrainHeight), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect);
        }
    }

    // 성긴 격자에 아무 숫자나 채운 뒤, 그 사이를 부드럽게 이어서 무늬 한 켜를 만든다.
    // cells가 작을수록 덩어리가 크다. amp는 이 켜가 전체에서 차지하는 몫이다.
    private static void AddNoiseLayer(float[] field, int cells, float amp, int seed)
    {
        var rng = new System.Random(seed);

        // 가로세로 칸 수를 화면 비율에 맞춰 잡는다 (안 그러면 얼룩이 한쪽으로 늘어난다).
        int gw = cells + 1;
        int gh = Mathf.Max(1, Mathf.RoundToInt(cells * (float)GrainHeight / GrainWidth)) + 1;

        var grid = new float[gw * gh];
        for (int i = 0; i < grid.Length; i++) grid[i] = (float)rng.NextDouble();

        float sx = (gw - 1) / (float)GrainWidth;
        float sy = (gh - 1) / (float)GrainHeight;

        for (int y = 0; y < GrainHeight; y++)
        {
            float fy = y * sy;
            int y0 = (int)fy;
            int y1 = Mathf.Min(y0 + 1, gh - 1);
            // 곧은 비례로 이으면 격자 자국이 줄무늬로 남는다. 양 끝을 완만하게 눕힌다.
            float ty = fy - y0;
            ty = ty * ty * (3f - 2f * ty);

            for (int x = 0; x < GrainWidth; x++)
            {
                float fx = x * sx;
                int x0 = (int)fx;
                int x1 = Mathf.Min(x0 + 1, gw - 1);
                float tx = fx - x0;
                tx = tx * tx * (3f - 2f * tx);

                float top = Mathf.Lerp(grid[y0 * gw + x0], grid[y0 * gw + x1], tx);
                float bottom = Mathf.Lerp(grid[y1 * gw + x0], grid[y1 * gw + x1], tx);
                field[y * GrainWidth + x] += Mathf.Lerp(top, bottom, ty) * amp;
            }
        }
    }
}
