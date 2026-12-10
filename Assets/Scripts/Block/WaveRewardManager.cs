using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class WaveRewardManager : MonoBehaviour
{
    [SerializeField] private CodeGrid grid;
    [SerializeField] private CodeEditor editor;
    [SerializeField] private ShopDropTable stackRewardTable;
    [SerializeField] private WeaponManager weaponManager;
    [SerializeField] private ActiveItemInventory activeInventory;

    [SerializeField, Min(1)] private int maxRewardsPerWave = 12;
    [SerializeField, Min(0)] private int extraRewardsPerChapter = 4;
    [SerializeField, Min(0)] private int pointPerUnselectedCode = 5;

    public class RewardEntry
    {
        public BlockDefinition Block;
        public PassiveItemDefinition Passive;
        public ActiveItemDefinition Active;
        public int Value;
        public bool IsSelected;
        public bool IsStackReward;
        public string Name => Passive != null ? Passive.itemName : Active != null ? Active.itemName :
            CodeBlock.GetDisplayText(Block, Value);
    }

    private static readonly int[] Thresholds = { 25, 50, 100, 150 };
    private readonly List<RewardEntry> currentRewards = new();
    private bool collectionPrepared;

    public IReadOnlyList<RewardEntry> CurrentRewards => currentRewards;
    internal float CodeCellSize => grid != null ? grid.CellSize : 75f;
    public int DiscardStack { get; private set; }
    public int StackTier
    {
        get
        {
            int tier = 0;
            while (tier < Thresholds.Length && DiscardStack >= Thresholds[tier]) tier++;
            return tier;
        }
    }
    public int NextThreshold => StackTier < Thresholds.Length ? Thresholds[StackTier] : 0;
    public int CollectionCapacity => maxRewardsPerWave +
        Mathf.Max(0, (WaveManager.Instance?.CurrentChapterNumber ?? 1) - 1) * extraRewardsPerChapter;
    public int DiscardableCount => currentRewards.Count(entry => !entry.IsStackReward);
    public int MaxSelectableCount
    {
        get
        {
            int count = DiscardableCount;
            return count == 1 ? 1 : count / 2;
        }
    }
    public int SelectedCount => currentRewards.Count(entry => entry.IsSelected);

    public event Action OnRewardAdded;
    public event Action OnSelectionChanged;
    public event Action OnRewardsConfirmed;

    public void AddReward(BlockDefinition block, int value)
    {
        if (block == null || currentRewards.Count >= CollectionCapacity)
            return;

        currentRewards.Add(new RewardEntry { Block = block, Value = value });
        OnRewardAdded?.Invoke();
    }

    public void PrepareCollection()
    {
        if (collectionPrepared) return;
        collectionPrepared = true;
        int tier = StackTier;
        if (tier >= 2 && weaponManager != null && stackRewardTable != null &&
            stackRewardTable.TrySelectWeaponOnly(out var weapon))
            currentRewards.Add(new RewardEntry { Block = weapon.block, Value = weapon.value, IsStackReward = true });

        if (tier < 3) return;

        PassiveItemDefinition passive = null;
        var passives = PassiveEffectManager.Instance;
        if (passives != null && stackRewardTable != null &&
            stackRewardTable.TrySelectPassiveOnly(new HashSet<PassiveItemDefinition>(passives.AcquiredPassives), out var result))
            passive = result.passive;

        ActiveItemDefinition active = activeInventory != null ? activeInventory.RollUnownedDrop() : null;
        if (passive != null)
            currentRewards.Add(new RewardEntry { Passive = passive, IsStackReward = true });
        if (active != null)
            currentRewards.Add(new RewardEntry { Active = active, IsStackReward = true });
    }

    public bool ToggleSelect(int index)
    {
        if ((uint)index >= currentRewards.Count)
            return false;

        RewardEntry entry = currentRewards[index];
        if (!entry.IsSelected && SelectedCount >= MaxSelectableCount)
            return false;

        entry.IsSelected = !entry.IsSelected;
        OnSelectionChanged?.Invoke();
        return true;
    }

    public bool DiscardRewards()
    {
        int count = DiscardableCount;
        if (currentRewards.Count == 0 || WaveManager.IsBattleActive)
            return false;

        DiscardStack = (int)Math.Min(int.MaxValue, (long)DiscardStack + count);
        ClearRewards();
        return true;
    }

    public void ConfirmSelection() => ConfirmSelection(true);
    public void ConvertPendingRewardsToPoints() => ConfirmSelection(false);

    private void ConfirmSelection(bool collect)
    {
        int unselectedCodes = 0;
        bool acquired = false;
        foreach (RewardEntry entry in currentRewards)
        {
            if (collect && entry.IsSelected && TryAcquire(entry))
                acquired = true;
            else if (!entry.IsStackReward)
                unselectedCodes++;
        }

        if (acquired) DiscardStack = 0;
        if (unselectedCodes > 0)
            PointManager.Instance?.AddPoint(unselectedCodes * pointPerUnselectedCode);
        ClearRewards();
    }

    private void ClearRewards()
    {
        currentRewards.Clear();
        collectionPrepared = false;
        OnRewardsConfirmed?.Invoke();
    }

    private bool TryAcquire(RewardEntry entry)
    {
        if (entry.Active != null)
            return activeInventory != null && activeInventory.TryAcquire(entry.Active);

        if (entry.Passive != null)
        {
            var passives = PassiveEffectManager.Instance;
            if (passives == null || passives.HasAcquired(entry.Passive)) return false;
            passives.Acquire(entry.Passive);
            return true;
        }

        WeaponDefinition weapon = entry.Block.targetWeapon;
        if (weapon != null)
        {
            if (weaponManager == null || weaponManager.AddWeapon(weapon) == null) return false;
            bool hasCode = grid != null && grid.GetBlocks().Any(
                block => block.Definition != null && block.Definition.targetWeapon == weapon);
            if (!hasCode) TryPlaceBlock(entry);
            return true;
        }

        return TryPlaceBlock(entry);
    }

    private bool TryPlaceBlock(RewardEntry entry)
    {
        if (grid == null || editor == null) return false;
        if (!grid.TryFindEmptyPosition(entry.Name.Length, out Vector2Int position)) return false;
        return editor.CreateDropBlock(entry.Block, position, entry.Value) != null;
    }
}
