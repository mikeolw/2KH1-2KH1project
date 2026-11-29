using UnityEngine;

// =====================================================================================
// 화면 색 (검정 테마) - 모든 UI가 같이 쓰는 색은 여기 한 곳에만 적는다
// =====================================================================================
// 예전에는 같은 색 값(예: 강조색 8FA4B7)이 화면 스크립트마다 따로 적혀 있어서, 색을 바꾸려면
// 파일 8~9개를 다 찾아 고쳐야 했다. 이제 여기 값을 바꾸면 전부 같이 바뀐다.
//
// 이름은 "어디에 쓰는 색인가"로 붙였다. 새 화면을 만들 때 아래에서 골라 쓰면 된다.
//
//   글자    Title(제목) > Active(고른 것·강조 글자) > Body(본문) > Label(항목 이름) >
//           ButtonText(버튼 글자·아이콘) > Narration(지문) > Hint(안내) > Muted(흐린 글자) > Kicker(머리말)
//   강조    Accent(포인트 선·막대·마우스 올림 테두리)
//   선      Divider(구분선) < Line(테두리) < LineStrong(진한 테두리) < LineHover(마우스 올림 테두리)
//   바탕    Panel(창 바탕) / Surface(칸·슬롯 바탕) / SurfaceHover(마우스 올림·선택된 칸) / OnFill(켜진 토글)
//   막      ScreenDim(퀵바 창·설정 등 뒤 화면을 가리는 검은 막 97%)
//
// ----- 왜 전부 무채색(회색 단계)인가 -----
// 예전에는 청회색(파란빛 도는 회색) 테마였다. 지금은 색기를 완전히 빼고 검정~흰색 사이의
// 회색 단계만 쓴다. 바꿀 때 밝기(Rec.709 luma)를 그대로 보존했기 때문에, 글자와 바탕의
// 명암 대비는 예전과 같다 - 색만 빠지고 읽기 쉬운 정도는 그대로다.
// 색을 다시 넣고 싶으면 아래 값만 고치면 전부 따라 바뀐다.
public static class UITheme
{
    // ----- 글자 -----
    public static readonly Color Title      = Hex(0xE9E9E9);
    public static readonly Color Active     = Hex(0xE1E1E1);
    public static readonly Color Body       = Hex(0xD9D9D9);
    public static readonly Color Label      = Hex(0xD3D3D3);
    public static readonly Color ButtonText = Hex(0xB7B7B7);
    public static readonly Color Narration  = Hex(0x9F9F9F);
    public static readonly Color Hint       = Hex(0x888888);
    public static readonly Color Muted      = Hex(0x7A7A7A);
    public static readonly Color Kicker     = Hex(0x818181);
    public static readonly Color PrimaryText = Hex(0x141414);   // 밝은 주 버튼 위의 어두운 글자

    // ----- 강조 -----
    // 색으로 눈에 띄게 하는 게 아니라, 어두운 바탕 위에서 "한 단계 밝은 회색"으로 눈에 띈다.
    public static readonly Color Accent = Hex(0xA1A1A1);

    // ----- 선 -----
    public static readonly Color Divider    = Hex(0x333333);
    public static readonly Color Line       = Hex(0x3F3F3F);
    public static readonly Color LineStrong = Hex(0x464646);
    public static readonly Color LineHover  = Hex(0x696969);

    // ----- 바탕 -----
    public static readonly Color Panel        = Hex(0x151515, 0.95f);
    public static readonly Color Surface      = Hex(0x0F0F0F);
    public static readonly Color SurfaceHover = Hex(0x212121);
    public static readonly Color OnFill       = Hex(0x2F2F2F);

    // ----- 막 -----
    public static readonly Color ScreenDim = new Color(0f, 0f, 0f, 0.97f);

    // ----- 서류 형광펜 (DocumentHighlightPlayer) -----
    // 검정 테마와 상관없이 종이 위에 긋는 노란 형광펜이다.
    // HighlightPen은 겹치기(multiply) 셰이더용이라 알파가 "진하기"다.
    // HighlightPenFallback은 셰이더를 못 찾았을 때 위에 덮어 그리는 예비 색.
    public static readonly Color HighlightPen         = new Color(0.98f, 0.89f, 0.30f, 0.80f);
    public static readonly Color HighlightPenFallback = new Color(0.949f, 0.871f, 0.369f, 0.38f);

    // 0xRRGGBB → Color. Figma 색 값을 그대로 옮겨 적을 수 있게.
    public static Color Hex(int rgb, float alpha = 1f) =>
        new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);

    // 같은 색에 투명도만 바꾼 것
    public static Color WithAlpha(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);
}
