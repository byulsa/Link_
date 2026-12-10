using System;
using System.Collections.Generic;
using UnityEngine;

public enum ShopItemType
{
    Block,
    Weapon,
    Passive,
    MemoryExpansion,
    Active,
}

public class ShopManager : MonoBehaviour
{
    [SerializeField] private ShopDropTable dropTable;
    [SerializeField] private CodeGrid grid;
    [SerializeField] private CodeEditor editor;
    [SerializeField] private WeaponManager weaponManager;
    [SerializeField] private ActiveItemInventory activeInventory;
    [SerializeField, Min(1)] private int activeItemPrice = 150;

    [Header("Shop Layout (DATA EXCHANGE)")]
    [SerializeField] private int topSlotCount = 5;     // 상단: 코드 블록 + 패시브
    [SerializeField] private int weaponSlotCount = 2;  // 하단: 무기 고정

    [Header("Chapter 2 Memory Expansion")]
    [SerializeField, Min(1)] private int memoryExpansionPrice = 350;
    [SerializeField, Min(1)] private int memoryExpansionSize = 15;

    [Header("Chapter Inflation")]
    [SerializeField, Min(0f)] private float inflationPerChapter = 0.25f;

    private int ChapterPrice(int basePrice)
    {
        int chaptersPassed = Mathf.Max(0, (WaveManager.Instance?.CurrentChapterNumber ?? 1) - 1);
        double price = Math.Round(basePrice * Math.Pow(1d + inflationPerChapter, chaptersPassed),
            MidpointRounding.AwayFromZero);
        return (int)Math.Min(int.MaxValue, price);
    }

    private bool CanOfferMemoryExpansion =>
        WaveManager.Instance != null && WaveManager.Instance.CurrentChapterNumber >= 2 &&
        grid != null && grid.Width < memoryExpansionSize && grid.Height < memoryExpansionSize;

    private readonly List<ShopSlot> currentSlots = new();
    public IReadOnlyList<ShopSlot> CurrentSlots => currentSlots;

    public event Action OnShopRefreshed;
    public event Action<int> OnPurchaseSucceeded;
    public event Action<int> OnPurchaseFailed;

    public void RefreshShop()
    {
        currentSlots.Clear();

        if (dropTable == null)
        {
            OnShopRefreshed?.Invoke();
            return;
        }

        HashSet<PassiveItemDefinition> excludedPassives = new();
        if (PassiveEffectManager.Instance != null)
        {
            foreach (PassiveItemDefinition passive in PassiveEffectManager.Instance.AcquiredPassives)
                excludedPassives.Add(passive);
        }

        ActiveItemDefinition activeOffer = activeInventory != null ? activeInventory.RollUnownedDrop() : null;
        for (int i = 0; i < topSlotCount; i++)
        {
            if (i == topSlotCount - 1 && CanOfferMemoryExpansion)
            {
                currentSlots.Add(new ShopSlot(ChapterPrice(memoryExpansionPrice), memoryExpansionSize));
                continue;
            }

            if (i == 0 && activeOffer != null)
            {
                currentSlots.Add(new ShopSlot(activeOffer, ChapterPrice(activeItemPrice)));
                continue;
            }

            if (!dropTable.TrySelectTopItem(excludedPassives, out ShopDropTable.ShopDropResult result))
            {
                // Reserve the index so weapon slots never move into the top row.
                currentSlots.Add(null);
                continue;
            }
            if (result.type == ShopItemType.Passive)
            {
                currentSlots.Add(new ShopSlot(result.passive, ChapterPrice(result.price)));
                excludedPassives.Add(result.passive);
            }
            else
                currentSlots.Add(new ShopSlot(result.block, ChapterPrice(result.price), result.value));
        }

        // ── 하단: 무기 고정 ──
        for (int i = 0; i < weaponSlotCount; i++)
        {
            if (dropTable.TrySelectWeaponOnly(out ShopDropTable.ShopDropResult result))
                currentSlots.Add(new ShopSlot(result.block, ChapterPrice(result.price), result.value));
            else
                currentSlots.Add(null);
        }

        OnShopRefreshed?.Invoke();
    }

    public bool TryPurchase(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= currentSlots.Count) return false;

        ShopSlot slot = currentSlots[slotIndex];
        if (slot == null || slot.IsSold) return false;

        return slot.Type switch
        {
            ShopItemType.Block => TryPurchaseBlock(slot, slotIndex),
            ShopItemType.Weapon => TryPurchaseBlock(slot, slotIndex), // 무기도 결국 블록 배치 + 부수 효과
            ShopItemType.Passive => TryPurchasePassive(slot, slotIndex),
            ShopItemType.Active => TryPurchaseActive(slot, slotIndex),
            ShopItemType.MemoryExpansion => TryPurchaseMemoryExpansion(slot, slotIndex),
            _ => false
        };
    }

    private bool TryPurchaseMemoryExpansion(ShopSlot slot, int slotIndex)
    {
        if (WaveManager.IsBattleActive || !CanOfferMemoryExpansion || PointManager.Instance == null ||
            !PointManager.Instance.TrySpendPoint(slot.Price))
        {
            OnPurchaseFailed?.Invoke(slotIndex);
            return false;
        }

        grid.ExpandTo(slot.Value);
        slot.MarkSold();
        OnPurchaseSucceeded?.Invoke(slotIndex);
        return true;
    }

    private bool TryPurchaseBlock(ShopSlot slot, int slotIndex)
    {
        if (slot.Block.targetWeapon != null && weaponManager == null)
        {
            Debug.LogError("[ShopManager] 무기를 추가할 WeaponManager가 설정되지 않았습니다.", this);
            OnPurchaseFailed?.Invoke(slotIndex);
            return false;
        }

        bool shouldPlaceBlock = slot.Type != ShopItemType.Weapon
            || !HasWeaponCode(slot.Block.targetWeapon);
        int blockWidth = shouldPlaceBlock ? GetBlockWidth(slot.Block, slot.Value) : 0;

        Vector2Int position = default;
        if (shouldPlaceBlock &&
            (!grid.TryFindEmptyPosition(blockWidth, out position) ||
             !grid.CanPlace(position, blockWidth, null)))
        {
            OnPurchaseFailed?.Invoke(slotIndex);
            return false;
        }

        if (!PointManager.Instance.TrySpendPoint(slot.Price))
        {
            OnPurchaseFailed?.Invoke(slotIndex);
            return false;
        }

        if (shouldPlaceBlock)
            editor.CreateDropBlock(slot.Block, position, slot.Value);

        // 무기 전용 블록(targetWeapon 지정)이면 실제 무기 오브젝트도 추가 장착
        if (slot.Block.targetWeapon != null)
            weaponManager.AddWeapon(slot.Block.targetWeapon);

        slot.MarkSold();
        OnPurchaseSucceeded?.Invoke(slotIndex);
        return true;
    }

    private bool HasWeaponCode(WeaponDefinition weapon)
    {
        if (weapon == null)
            return false;

        foreach (CodeBlock block in grid.GetBlocks())
        {
            if (block.Definition != null && block.Definition.targetWeapon == weapon)
                return true;
        }

        return false;
    }

    private bool TryPurchasePassive(ShopSlot slot, int slotIndex)
    {
        PassiveEffectManager passiveEffectManager = PassiveEffectManager.Instance;
        if (passiveEffectManager == null)
        {
            Debug.LogError("[ShopManager] 패시브 구매를 처리할 PassiveEffectManager가 없습니다.", this);
            OnPurchaseFailed?.Invoke(slotIndex);
            return false;
        }

        if (passiveEffectManager.HasAcquired(slot.Passive))
        {
            OnPurchaseFailed?.Invoke(slotIndex);
            return false;
        }

        if (!PointManager.Instance.TrySpendPoint(slot.Price))
        {
            OnPurchaseFailed?.Invoke(slotIndex);
            return false;
        }

        passiveEffectManager.Acquire(slot.Passive);

        slot.MarkSold();
        OnPurchaseSucceeded?.Invoke(slotIndex);
        return true;
    }

    private bool TryPurchaseActive(ShopSlot slot, int slotIndex)
    {
        PointManager points = PointManager.Instance;
        if (WaveManager.IsBattleActive || activeInventory == null || slot.Active == null ||
            activeInventory.HasAcquired(slot.Active) || points == null || !points.TrySpendPoint(slot.Price))
        {
            OnPurchaseFailed?.Invoke(slotIndex);
            return false;
        }

        if (!activeInventory.TryAcquire(slot.Active))
        {
            points.AddPoint(slot.Price);
            OnPurchaseFailed?.Invoke(slotIndex);
            return false;
        }

        slot.MarkSold();
        OnPurchaseSucceeded?.Invoke(slotIndex);
        return true;
    }

    private int GetBlockWidth(BlockDefinition definition, int value)
    {
        if (!definition.hasValue)
            return definition.displayText.Length;

        return definition.displayText.Length + value.ToString().Length;
    }
}
