using System;
using System.Collections.Generic;
using UnityEngine;

// =====================================================================================
// 조사 모드에서 획득한 아이템을 세션 동안 기억하는 매니저 (InvestigationController.cs,
// InventorySlotUI.cs와 함께 동작)
// =====================================================================================
// 아이템 "정의"(이름/설명/그림)는 여기 없다 - 그건 InvestigatableObject 쪽 Inspector 필드에
// 이미 들어있고, 여기서는 오직 "어떤 itemId를 획득했는가"만 문자열 집합으로 들고 있는다.
// 가방 화면의 각 아이템 슬롯(InventorySlotUI)이 이 매니저를 보고 "내 itemId가
// 집합에 있으면 보이기, 없으면 숨기기"를 스스로 판단한다.
//
// ===== 세이브 연동에 대해 =====
// acquiredItemIds는 SaveData.acquiredItemIds에 저장되고, 세이브 로드 시 RestoreItems()로
// 복원된다 (SavePointManager.SaveToSlot()/RestoreFrom() 참고).
public class InventoryManager : MonoBehaviour
{
    public static InventoryManager Instance;

    private readonly HashSet<string> acquiredItemIds = new HashSet<string>();

    // InventorySlotUI들이 구독해서, 아이템이 새로 추가될 때마다 자기 표시 상태를 갱신한다.
    public event Action OnInventoryChanged;

    // ToastNotificationManager가 구독해서 "OOO 획득" 알림을 띄우는 데 쓴다. RestoreItems/ClearAll
    // (세이브 불러오기, 새 게임)에서는 발생시키지 않는다 - 그때 한꺼번에 알림이 쏟아지면 안 되기 때문이다.
    public event Action<string> OnItemAdded;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        // 새 씬(새 게임/이어하기)에서는 "새 아이템" 표시를 비우고 시작한다 (NewContentTracker 참고).
        if (Instance == this) NewContentTracker.Reset(NewContentTracker.Kind.Item);
    }

    // InvestigationController.Inspect()가 Item 타입 오브젝트를 클릭했을 때 호출한다.
    // 이미 획득한 아이템을 다시 조사해도 안전하다 - HashSet.Add()는 이미 있으면 false만
    // 반환할 뿐 예외를 던지지 않으므로, 중복 추가 방지를 위한 별도 분기가 필요 없다.
    public void AddItem(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return;

        itemId = itemId.Trim();

        // ===== 가방에 안 넣는 자료는 여기서 막는다 (ItemData.csv의 NotInBag 칸) =====
        // 그 자리에서 펼쳐 보기만 하고 들고 오지는 않는 서류다(예: 경찰서의 유류품 목록).
        // 예전에는 조사 오브젝트를 누르는 길목(InvestigationController.Inspect)에서만
        // 걸러냈다. 그러다 보니 다른 길로 들어오면 그대로 가방에 들어갔다:
        //   - 대사 CSV의 Item 칸 (DialogueSystem)
        //   - 조사 중 선택지의 ItemId (InvestigationTalkChoices.csv)
        // 들어오는 문이 여러 개이니 문마다 막지 않고, 가방 입구인 여기 한 곳에서 막는다.
        if (IsNotInBag(itemId)) return;

        if (acquiredItemIds.Add(itemId))
        {
            // mg_passed_화면ID, af_used_화면ID 같은 "내부 기록용 가짜 아이템"은 ItemData.csv에
            // 없고 가방에 슬롯도 생기지 않는다(ToastNotificationManager.OnItemAdded 주석 참고).
            // 그런데도 NEW 숫자를 올리면, 퀵바 가방에 1이 뜨는데 열어보면 새 게 없는
            // 상태가 된다. 등록된 아이템일 때만 센다.
            //
            // ItemData.csv에서 HideInBag=TRUE로 적어둔 자료도 마찬가지다. 얻은 것으로는
            // 치지만 가방에 칸이 안 생기므로, 알림과 NEW 표시를 띄우면 "뭔가 얻었다는데
            // 가방에 없다"가 된다. 그래서 조용히 기록만 한다.
            // (지금 그 칸을 쓰는 줄은 없다 - ItemDatabase.cs 윗부분의 HideInBag 설명 참고)
            var known = ItemDatabase.Get(itemId);
            bool hidden = known != null && known.hideInBag;

            if (known != null && !hidden)
            {
                NewContentTracker.Add(NewContentTracker.Kind.Item, itemId);   // 가방 NEW 표시 / 퀵바 숫자
            }

            // 아이템 획득 알림(토스트).
            if (!hidden) OnItemAdded?.Invoke(itemId);

            OnInventoryChanged?.Invoke();
        }
    }

    // InventorySlotUI가 자기 슬롯을 보여줄지 말지 판단할 때 쓴다.
    public bool HasItem(string itemId) => acquiredItemIds.Contains(itemId);

    // ItemData.csv에서 NotInBag=TRUE로 적어둔 자료인가.
    // 표에 없는 이름(mg_passed_화면ID 같은 내부 기록용 가짜 아이템)은 false - 지금까지와 같다.
    private static bool IsNotInBag(string itemId)
    {
        var info = ItemDatabase.Get(itemId);
        return info != null && info.notInBag;
    }

    // =================================================================================
    // 아이템 조합 (예: SD카드 + 카메라 -> 사진이 들어있는 카메라)
    // =================================================================================
    // ===== 어떻게 동작하나 =====
    // 가방 화면에서 아이템 하나를 고른 뒤 다른 아이템을 고르면, 그 두 개의 조합 규칙이
    // ItemCombinations.csv에 있는지 찾아본다. 있으면 결과 아이템을 새로 얻고, 규칙에 따라
    // 재료를 없앤다. 없으면 "조합할 수 없다"는 뜻으로 false를 돌려준다.
    //
    // 조합 규칙 자체는 코드가 아니라 CSV에 있으므로, 새로운 조합을 추가할 때 스크립트를
    // 고칠 필요가 없다 (ItemDatabase.cs 상단 주석의 ItemCombinations.csv 설명 참고).

    // 조합에 성공하면 화면에 띄울 안내 문구가 여기에 담긴다(실패하면 빈 문자열).
    public string LastCombinationMessage { get; private set; } = "";

    // 조합이 성공했을 때 발생. 가방 UI가 구독해서 안내 문구를 띄우는 데 쓴다.
    public event Action<string> OnCombinationSucceeded;

    // 두 아이템을 조합해본다.
    // 반환값: 조합에 성공하면 true, 규칙이 없거나 재료가 없으면 false.
    public bool TryCombine(string itemA, string itemB)
    {
        LastCombinationMessage = "";

        if (string.IsNullOrWhiteSpace(itemA) || string.IsNullOrWhiteSpace(itemB)) return false;

        // 같은 아이템끼리는 조합할 수 없다(실수로 두 번 클릭한 경우).
        if (itemA.Trim() == itemB.Trim()) return false;

        // 두 아이템을 실제로 가지고 있어야 한다.
        if (!HasItem(itemA.Trim()) || !HasItem(itemB.Trim())) return false;

        var rule = ItemDatabase.FindCombination(itemA, itemB);
        if (rule == null) return false;

        // 재료 소모. 규칙에서 ConsumeA/ConsumeB가 TRUE인 것만 없앤다.
        // (예: SD카드는 카메라에 꽂으면 사라지지만, 카메라 자체는 남는 식)
        //
        // rule.itemA / rule.itemB는 CSV에 적힌 순서이고, 호출자가 넘긴 순서와 다를 수 있다.
        // ItemDatabase.FindCombination이 순서를 바꿔서도 찾아주기 때문이다.
        // 그래서 "누가 A였는지"는 rule 쪽 이름을 기준으로 판단해야 한다.
        if (rule.consumeA) { acquiredItemIds.Remove(rule.itemA); NewContentTracker.Forget(NewContentTracker.Kind.Item, rule.itemA); }
        if (rule.consumeB) { acquiredItemIds.Remove(rule.itemB); NewContentTracker.Forget(NewContentTracker.Kind.Item, rule.itemB); }

        // 결과 아이템 획득.
        acquiredItemIds.Add(rule.resultItem);
        NewContentTracker.Add(NewContentTracker.Kind.Item, rule.resultItem);

        LastCombinationMessage = string.IsNullOrEmpty(rule.resultMessage)
            ? $"{ItemDatabase.GetDisplayName(rule.itemA)}와(과) {ItemDatabase.GetDisplayName(rule.itemB)}를 합쳤다."
            : rule.resultMessage;

        OnInventoryChanged?.Invoke();
        OnCombinationSucceeded?.Invoke(LastCombinationMessage);

        Debug.Log($"[InventoryManager] 조합 성공: {rule.itemA} + {rule.itemB} -> {rule.resultItem}");
        return true;
    }

    // =================================================================================
    // 세이브 / 로드 연동
    // =================================================================================
    // SaveData.acquiredItemIds에 담아 저장하고, 불러올 때 되돌린다.
    // (HashSet은 JsonUtility가 직렬화하지 못하므로 List로 바꿔서 주고받는다.)

    // 세이브용: 지금까지 얻은 아이템 목록.
    public List<string> GetAcquiredItemList() => new List<string>(acquiredItemIds);

    // 로드용: 세이브에서 읽어온 목록으로 통째로 되돌린다.
    public void RestoreItems(List<string> itemIds)
    {
        NewContentTracker.Reset(NewContentTracker.Kind.Item);   // 불러온 직후에는 새 아이템 없음
        acquiredItemIds.Clear();
        if (itemIds != null)
        {
            foreach (string id in itemIds)
            {
                if (string.IsNullOrWhiteSpace(id)) continue;
                // 예전 세이브에는 지금 NotInBag으로 바뀐 자료가 이미 담겨 있을 수 있다.
                // 불러올 때 걸러내야 옛 세이브로 이어 해도 가방에서 사라진다.
                if (IsNotInBag(id.Trim())) continue;
                acquiredItemIds.Add(id.Trim());
            }
        }
        OnInventoryChanged?.Invoke();
    }

    // 새 게임을 시작할 때 가방을 비운다.
    public void ClearAll()
    {
        NewContentTracker.Reset(NewContentTracker.Kind.Item);
        acquiredItemIds.Clear();
        OnInventoryChanged?.Invoke();
    }
}
