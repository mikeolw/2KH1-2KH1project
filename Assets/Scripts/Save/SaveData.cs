using System;
using System.Collections.Generic;

// 세이브 슬롯 1개에 저장되는 데이터.
// SaveManager가 이 객체를 JsonUtility로 직렬화해서 슬롯별 파일(save_0.json 등)로 저장한다.
//
// ===== 필드를 고칠 때 주의 =====
// JsonUtility는 저장된 JSON에 없는 필드는 "선언부의 기본값"으로 채운다. 그래서 필드를
// 새로 추가하는 건 안전하다(예전 세이브도 그대로 열린다). 반대로 필드 "이름"을 바꾸거나
// 지우면 그 값은 사라지므로, 이미 배포된 뒤에는 되도록 이름을 바꾸지 말 것.
[Serializable]
public class SaveData
{
    // 이 데이터가 저장된 슬롯 번호(0~2). SaveManager.Save()가 저장 시점에 자동으로 채운다.
    public int slotIndex;

    // 사람이 읽을 수 있는 진행 지점 이름. 시나리오 문서의 {세이브포인트}에 붙인 이름이
    // 그대로 들어간다 (예: "#01 사무실"). 세이브 슬롯 목록에 표시된다.
    // CSV의 SavePointId 칸 -> SavePointManager -> 여기로 전달된다.
    public string chapterId = "#01";

    // 이 세이브를 로드했을 때 이동할 씬 이름.
    public string sceneId = "SampleScene";

    // ===== 실제로 "어디까지 봤는지"를 가리키는 두 값 =====
    // 이 두 개가 있어야 정확히 그 지점부터 이어서 재생할 수 있다.
    // scenarioCsv : 저장 당시 진행 중이던 CSV 파일 이름 (확장자 제외, 예: scenario_02)
    // lineIndex   : 그 CSV의 몇 번째 줄까지 봤는지. 불러오면 이 줄부터 다시 재생한다.
    public string scenarioCsv = "";
    public int lineIndex = 0;

    // lineIndex 줄의 확인 숫자 (DialogueSystem.LineFingerprint). 시나리오가 고쳐져 줄 번호가
    // 밀려도, 불러올 때 같은 줄을 근처에서 다시 찾아 거기서 이어간다. 대사 원문은 저장하지 않는다.
    // 예전 세이브 파일에는 없어서 빈 값으로 읽히고, 그때는 번호 그대로 쓴다.
    public string lineCheck = "";

    // 마지막으로 저장된 시각 (SaveManager.Save()가 자동으로 "yyyy/MM/dd HH:mm" 형식으로 채움).
    public string timestamp;

    // 누적 플레이 시간(초). SavePointManager가 매 프레임 누적한 값을 저장 시점에 넣어준다.
    public float playTimeSeconds;

    // ===== 진행 상태 =====
    // 지금까지 획득한 아이템의 ItemId 목록. 불러올 때 InventoryManager에 그대로 되돌린다.
    // (List<string>은 JsonUtility가 직렬화할 수 있는 타입이다. Dictionary나 HashSet은 안 되므로
    //  InventoryManager 내부의 HashSet을 List로 바꿔서 여기 담는다.)
    public List<string> acquiredItemIds = new List<string>();

    // (예전에는 수첩(메모장)에 적힌 항목 목록 noteEntryIds와 자동 메모 정의
    //  noteAutoEntries도 함께 저장했다. 수첩 기능을 없애면서 두 칸을 지웠다.
    //  JsonUtility는 모르는 칸을 그냥 무시하므로, 그 칸이 들어있는 예전 세이브 파일도
    //  그대로 불러진다 - 수첩 내용만 읽히지 않을 뿐이다.)

    // ===== 자료 뷰어에서 이미 그어진 형광펜 =====
    // "그림이름#순서" 목록 (DocumentHighlights.Spot.Key). 이게 없으면 불러온 뒤 같은 서류를
    // 펼쳤을 때 이미 본 독백이 처음부터 다시 나온다. 예전 세이브 파일에는 이 칸이 없어서
    // 빈 목록으로 읽힌다 (그때는 형광펜이 처음부터 다시 재생될 뿐 문제는 없다).
    public List<string> revealedHighlights = new List<string>();

    // ===== 조사 화면에서 한 번이라도 누른 오브젝트 =====
    // "화면ID|오브젝트키" 목록. 체크 표시와 "조사 그만하기" 경고가 이걸 본다.
    // 예전 세이브 파일에는 없어서 빈 목록으로 읽힌다.
    public List<string> inspectedHotspots = new List<string>();

    // ===== 미니게임 2(진행형 타임어택) 상태 =====
    // 타이머는 CSV의 특정 줄(제한시간이 적힌 Minigame 행)을 실제로 지나갈 때만 켜진다.
    // 그런데 저장은 그보다 뒤에 있는 세이브포인트에서도 가능해서, 그 지점에서 저장한 걸
    // 불러오면 CSV 재생이 그 줄부터 곧바로 이어지고 타이머를 켜는 줄 자체는 다시 지나가지
    // 않는다. 그래서 "저장 시점에 타이머가 돌고 있었는지, 얼마나 남았는지"를 따로 저장해뒀다가
    // 불러올 때 TimeAttackController.RestoreTimer()로 그대로 이어서 재생한다
    // (SavePointManager.SaveToSlot()/RestoreFrom() 참고).
    public bool timeAttackRunning;
    public float timeAttackRemainingSeconds;
    public string timeAttackStopSavePointId;
    public EndingType timeAttackFailEnding;
}
