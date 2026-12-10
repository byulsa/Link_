using UnityEngine;

public class CodeDropManager : MonoBehaviour
{
    [SerializeField]
    private CodeGrid grid;

    [SerializeField]
    private CodeEditor editor;

    [SerializeField]
    private WaveRewardManager rewardManager;

    [SerializeField, Range(0f, 1f)] private float dropChanceMultiplier = 0.7f;

    public void TryDrop(CodeDropTable table)
    {
        if (table == null)
            return;

        // 전체 드랍 확률
        if (Random.Range(0f, 100f) >= table.dropChance * dropChanceMultiplier)
            return;

        // 어떤 블록인지 선택
        CodeDropTable.DropEntry entry = SelectDrop(table);

        if (entry == null || entry.block == null)
            return;

        BlockDefinition definition = entry.block;

        // 실제 값 결정
        int value = 0;

        if (definition.hasValue)
        {
            int max = Mathf.Min(30, definition.maxValue);
            int min = Mathf.Min(definition.minValue, max);
            int tier = rewardManager != null ? rewardManager.StackTier : 0;
            value = Random.Range(min, max + 1);
            if (tier == 0)
                value = Mathf.Min(value, Random.Range(min, max + 1));
            else
                for (int roll = 1; roll < tier; roll++)
                    value = Mathf.Max(value, Random.Range(min, max + 1));
        }

        // WaveRewardManager가 연결되어 있으면 즉시 CodeGrid에 넣지 않고
        // 현재 Wave의 임시 보상 목록에만 저장한다. (DATA COLLECTION에서 이후 처리)
        if (rewardManager != null)
        {
            rewardManager.AddReward(definition, value);
            return;
        }

        // WaveRewardManager가 연결되지 않은 씬에서는 즉시 그리드에 배치한다.
        // Grid에 들어갈 공간 확인
        int blockWidth = GetBlockWidth(definition, value);

        if (!grid.TryFindEmptyPosition(blockWidth, out Vector2Int position))
        {
            Debug.Log($"[CodeDrop] 공간 부족: {definition.displayText}");

            return;
        }

        // 실제 블록 생성
        editor.CreateDropBlock(definition, position, value);
    }

    private CodeDropTable.DropEntry SelectDrop(CodeDropTable table)
    {
        float totalWeight = 0f;

        foreach (var entry in table.drops)
        {
            if (entry == null || entry.block == null || entry.weight <= 0f)
            {
                continue;
            }

            totalWeight += entry.weight;
        }

        if (totalWeight <= 0f)
            return null;

        float random = Random.Range(0f, totalWeight);

        foreach (var entry in table.drops)
        {
            if (entry == null || entry.block == null || entry.weight <= 0f)
            {
                continue;
            }

            random -= entry.weight;

            if (random <= 0f)
                return entry;
        }

        return null;
    }

    private int GetBlockWidth(BlockDefinition definition, int value)
    {
        if (!definition.hasValue)
            return definition.displayText.Length;

        return definition.displayText.Length + value.ToString().Length;
    }
}
