using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// DATA COLLECTION 화면의 표시/입력만 담당한다.
// 실제 선택 규칙, Point 환산 등의 로직은 WaveRewardManager가 담당한다.
public class DataCollectionUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField]
    private WaveRewardManager rewardManager;

    [SerializeField]
    private RewardSlotUI slotPrefab;

    [SerializeField]
    private Transform slotContainer;

    [Header("UI")]
    [SerializeField]
    private GameObject panelRoot;

    [SerializeField]
    private TMP_Text selectionCountText;

    [SerializeField] private Image stackGaugeFill;
    [SerializeField] private TMP_Text stackGaugeText;

    [SerializeField]
    private Button confirmButton;
    [SerializeField] private Button discardButton;
    [SerializeField] private ScrollRect rewardScroll;
    [SerializeField] private WindowTutorial collectionTutorial;

    [Header("Shop 연결 (선택)")]
    [SerializeField]
    private GameObject shopPanel;

    [SerializeField]
    private ShopManager shopManager;
    [SerializeField] private WindowTutorial shopTutorial;

    private readonly List<RewardSlotUI> spawnedSlots = new();
    internal bool CanOpenCollection => rewardManager != null && panelRoot != null &&
        slotPrefab != null && slotContainer != null;
    internal bool CanOpenShop => shopPanel != null && shopManager != null;

    private void Awake()
    {
        if (panelRoot != null)
            panelRoot.SetActive(false);

        if (confirmButton != null)
            confirmButton.onClick.AddListener(OnClickConfirm);
        if (discardButton != null)
            discardButton.onClick.AddListener(OnClickDiscard);
    }

    // WaveManager가 아직 완성되지 않은 프로토타입 단계에서
    // 전투 시스템과 별개로 DATA COLLECTION 화면을 테스트하기 위한 메서드.
    public void TestOpenDataCollection()
    {
        Open();
    }

    public void Open()
    {
        if (rewardManager == null)
            return;

        if (panelRoot != null)
            panelRoot.SetActive(true);

        rewardManager.PrepareCollection();
        RenderSlots();
        UpdateSelectionText();
        collectionTutorial?.ShowOnce();
    }

    public void Close()
    {
        ClearSlots();

        if (panelRoot != null)
            panelRoot.SetActive(false);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal void CloseForBossTest()
    {
        Close();
        if (shopPanel != null)
            shopPanel.SetActive(false);
    }
#endif

    private void RenderSlots()
    {
        ClearSlots();

        IReadOnlyList<WaveRewardManager.RewardEntry> rewards = rewardManager.CurrentRewards;

        for (int i = 0; i < rewards.Count; i++)
        {
            RewardSlotUI slotUI = Instantiate(slotPrefab, slotContainer);
            slotUI.Setup(i, rewards[i], this);
            spawnedSlots.Add(slotUI);
        }

        if (rewardScroll != null && slotContainer is RectTransform content &&
            content.TryGetComponent(out GridLayoutGroup layout))
        {
            LayoutSlots(content, layout, rewards);
        }
    }

    private void LayoutSlots(RectTransform content, GridLayoutGroup layout,
        IReadOnlyList<WaveRewardManager.RewardEntry> rewards)
    {
        layout.enabled = false;
        Canvas.ForceUpdateCanvases();
        float cellSize = rewardManager.CodeCellSize;
        float viewportWidth = rewardScroll.viewport.rect.width;
        float contentWidth = viewportWidth;
        for (int i = 0; i < rewards.Count; i++)
        {
            int cells = rewards[i].Block != null ? Mathf.Max(1, rewards[i].Name.Length) : 3;
            var slot = (RectTransform)spawnedSlots[i].transform;
            slot.sizeDelta = new Vector2(cells * cellSize, cellSize);
            contentWidth = Mathf.Max(contentWidth, slot.sizeDelta.x + layout.padding.horizontal);
        }

        content.pivot = new Vector2(0f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, contentWidth);
        float x = layout.padding.left;
        float y = layout.padding.top;
        for (int i = 0; i < spawnedSlots.Count; i++)
        {
            var slot = (RectTransform)spawnedSlots[i].transform;
            float width = slot.sizeDelta.x;
            if (i > 0 && x > layout.padding.left && x + width > contentWidth - layout.padding.right)
            {
                x = layout.padding.left;
                y += cellSize + layout.spacing.y;
            }

            slot.anchorMin = slot.anchorMax = slot.pivot = new Vector2(0f, 1f);
            slot.anchoredPosition = new Vector2(x, -y);
            x += width + layout.spacing.x;
        }

        float height = y + layout.padding.bottom + (rewards.Count > 0 ? cellSize : 0f);
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        rewardScroll.StopMovement();
        rewardScroll.horizontal = contentWidth > viewportWidth;
        rewardScroll.horizontalNormalizedPosition = 0f;
        rewardScroll.verticalNormalizedPosition = 1f;
    }

    private void ClearSlots()
    {
        foreach (RewardSlotUI slot in spawnedSlots)
        {
            if (slot != null)
            {
                slot.gameObject.SetActive(false);
                Destroy(slot.gameObject);
            }
        }

        spawnedSlots.Clear();
    }

    // RewardSlotUI에서 클릭 시 호출된다.
    public void OnSlotClicked(int index)
    {
        if (!rewardManager.ToggleSelect(index))
            return;

        if (index >= 0 && index < spawnedSlots.Count)
        {
            bool isSelected = rewardManager.CurrentRewards[index].IsSelected;
            spawnedSlots[index].SetSelected(isSelected);
        }

        UpdateSelectionText();
    }

    private void UpdateSelectionText()
    {
        int discardable = rewardManager.DiscardableCount;
        bool hasRewards = rewardManager.CurrentRewards.Count > 0;
        if (discardButton != null)
            discardButton.interactable = hasRewards;

        int next = rewardManager.NextThreshold;
        int stack = rewardManager.DiscardStack;
        if (stackGaugeFill != null)
            stackGaugeFill.fillAmount = next > 0 ? Mathf.Clamp01((float)stack / next) : 1f;
        if (stackGaugeText != null)
            stackGaugeText.text = next > 0 ? $"STACK\n{stack} / {next}" : $"STACK\n{stack} (MAX)";

        if (selectionCountText == null) return;
        string selection = hasRewards
            ? $"SELECTED  {rewardManager.SelectedCount} / {rewardManager.MaxSelectableCount}"
            : "NO REWARDS";
        selectionCountText.text = selection;
        if (hasRewards)
            selectionCountText.text += $"\n<size=75%><color=#C0CCD6>Discard all   +{discardable} stack</color></size>";
    }

    private bool CanFinish => rewardManager != null && !WaveManager.IsBattleActive &&
        (panelRoot == null || panelRoot.activeInHierarchy) &&
        (collectionTutorial == null || !collectionTutorial.IsShowing);

    private void OnClickConfirm()
    {
        if (!CanFinish) return;
        rewardManager.ConfirmSelection();
        FinishCollection();
    }

    private void OnClickDiscard()
    {
        if (CanFinish && rewardManager.DiscardRewards())
            FinishCollection();
    }

    private void FinishCollection()
    {
        Close();

        WaveManager waveManager = WaveManager.Instance;
        if (waveManager == null || (!waveManager.TryFinishCodeCollection() && waveManager.IsShopUnlocked))
            TryOpenShop();
    }

    public void ConvertPendingRewardsToPoints()
    {
        if (rewardManager != null)
            rewardManager.ConvertPendingRewardsToPoints();
    }

    public bool TryOpenShop()
    {
        if (shopPanel == null)
            return false;

        shopPanel.SetActive(true);

        if (shopManager != null)
            shopManager.RefreshShop();
        else
            Debug.LogError("[DataCollectionUI] ShopManager가 설정되지 않아 상점을 갱신하지 못했습니다.", this);

        shopTutorial?.ShowOnce();
        return true;
    }
}
