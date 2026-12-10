using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class RewardSlotUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private TMP_Text blockText;
    [SerializeField] private Button button;
    [SerializeField] private Outline selectedOutline;

    private int slotIndex;
    private DataCollectionUI dataCollectionUI;
    private WaveRewardManager.RewardEntry reward;
    private bool showingTooltip;

    private void Awake()
    {
        if (selectedOutline == null)
            selectedOutline = GetComponent<Outline>();

        SetSelected(false);
    }

    public void Setup(int index, WaveRewardManager.RewardEntry entry, DataCollectionUI ui)
    {
        slotIndex = index;
        dataCollectionUI = ui;
        reward = entry;

        if (blockText != null)
        {
            blockText.text = entry.Name;
            blockText.color = entry.IsStackReward || entry.Block == null
                ? new Color32(255, 201, 89, 255)
                : BlockCategoryColor.GetColor(entry.Block.category);
            blockText.enableAutoSizing = true;
            blockText.fontSizeMin = 16;
            blockText.fontSizeMax = 30;
        }

        SetSelected(entry.IsSelected);

        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(OnClick);
        }
    }

    private void OnClick() => dataCollectionUI.OnSlotClicked(slotIndex);

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (reward == null) return;

        showingTooltip = true;
        Rect bounds = CodeBlockTooltip.GetHoverBounds(transform, eventData);
        if (reward.Passive != null)
            CodeBlockTooltip.Show(reward.Passive, bounds);
        else if (reward.Active != null)
            CodeBlockTooltip.Show(reward.Active, bounds, reward.Active.cooldown);
        else if (reward.Block != null && reward.Block.targetWeapon != null)
            CodeBlockTooltip.Show(reward.Block.targetWeapon, bounds);
        else if (reward.Block != null)
            CodeBlockTooltip.Show(reward.Block, bounds);
        else
            showingTooltip = false;
    }


    public void OnPointerExit(PointerEventData eventData) => HideTooltip();
    private void OnDisable() => HideTooltip();

    private void HideTooltip()
    {
        if (!showingTooltip) return;
        showingTooltip = false;
        CodeBlockTooltip.Hide();
    }

    public void SetSelected(bool selected)
    {
        if (selectedOutline != null)
            selectedOutline.enabled = selected;

        if (button != null && button.image != null)
            button.image.color = selected ? new Color32(36, 69, 63, 255) :
                reward?.IsStackReward == true ? new Color32(49, 42, 30, 255) : new Color32(24, 32, 41, 255);
    }
}
