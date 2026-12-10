using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

[RequireComponent(typeof(ActiveItemInventory))]
public sealed class ActiveItemInventoryUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    public static bool InventoryHasFocus { get; private set; }

    [SerializeField] private KeyCode inventoryKey = KeyCode.I;

    [SerializeField] private KeyCode infoKey = KeyCode.O;
    [SerializeField] private GameObject infoPanel;
    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private ScrollRect ownedScroll;

    [Header("Canvas")]
    [SerializeField] private Canvas itemCanvas;
    [SerializeField] private RectTransform hud;
    [SerializeField] private GameObject overlay;

    [Header("HUD")]
    [SerializeField] private Button[] hudButtons;
    [SerializeField] private Text[] hudLabels;
    [SerializeField] private Image[] hudIcons;
    [SerializeField] private Image[] cooldownPanels;
    [SerializeField] private Image[] slotIcons;
    [SerializeField] private Image[] itemIcons;
    private ActiveItemHover[] hudHover;
    private ActiveItemHover[] slotHover;
    private ActiveItemHover[] itemHover;
    [SerializeField] private Text lootNotice;

    [Header("Inventory")]
    [SerializeField] private Text[] slotLabels;
    [SerializeField] private GameObject[] slotHighlights;
    [SerializeField] private Button[] itemButtons;
    [SerializeField] private Button unequip;
    [SerializeField] private Text stats;
    [SerializeField] private Text extraStats;
    [SerializeField] private Text details;
    [SerializeField] private Text status;

    private static readonly KeyCode[] SlotKeys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3 };
    private readonly StringBuilder statsBuffer = new();

    private ActiveItemInventory inventory;
    private Player player;
    private PlayerMovement movement;
    private WeaponManager weapons;
    private Camera worldCamera;
    private int knownItemCount;
    private float lootNoticeUntil;
    private CodeController codeController;
    private int selectedSlot;
    private Vector2 pointerAim = Vector2.up;
    private bool open;
    private bool infoOpen;
    private bool choosingItem;
    private int selectedItem;
    private Image dragLabel;
    private GameObject previousSelection;
    private Color[] itemColors;
    private const int OwnedColumns = 6;
    private bool ownsPause;
    private float resumeScale;
    private float nextRefresh;

    private void Start()
    {
        inventory = GetComponent<ActiveItemInventory>();
        player = GetComponent<Player>();
        movement = GetComponent<PlayerMovement>();
        codeController = GetComponent<CodeController>();
        weapons = FindAnyObjectByType<WeaponManager>();
        worldCamera = Camera.main;
        overlay.SetActive(false);
        infoPanel.SetActive(false);
        inventoryPanel.SetActive(false);
        hudHover = new ActiveItemHover[hudButtons.Length];
        slotHover = new ActiveItemHover[slotLabels.Length];
        itemHover = new ActiveItemHover[itemButtons.Length];
        for (int i = 0; i < hudButtons.Length; i++)
            hudHover[i] = AddItemHover(hudButtons[i]);
        for (int i = 0; i < slotLabels.Length; i++)
            slotHover[i] = AddItemHover(slotLabels[i].GetComponentInParent<Button>(true));

        itemColors = new Color[itemButtons.Length];
        for (int i = 0; i < itemButtons.Length; i++)
        {
            itemColors[i] = itemButtons[i].image.color;
            itemButtons[i].gameObject.AddComponent<ActiveItemDrag>().Bind(this, i);
            itemHover[i] = AddItemHover(itemButtons[i]);
        }
        lootNotice.gameObject.SetActive(false);
        knownItemCount = inventory.Owned.Count;
        inventory.Changed += OnInventoryChanged;
        Refresh();
    }

    private ActiveItemHover AddItemHover(Button button)
    {
        var hover = button.gameObject.AddComponent<ActiveItemHover>();
        hover.Bind(inventory);
        return hover;
    }

    private void OnDisable()
    {
        SetOpen(false);
        SetInfoOpen(false);
        if (itemCanvas != null) itemCanvas.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        if (itemCanvas != null) itemCanvas.gameObject.SetActive(true);
    }

    private void OnDestroy()
    {
        if (inventory != null) inventory.Changed -= OnInventoryChanged;
    }

    private void Update()
    {
        if (Input.GetKeyDown(inventoryKey))
            SetOpen(!open);

        if (Input.GetKeyDown(infoKey))
            ToggleInfo();

        if (IsOpen)
        {
            if (player.CurrentHealth <= 0f)
            {
                SetOpen(false);
                SetInfoOpen(false);
            }
            else
            {
                UpdatePause();
                if (open) HandleInventoryKeys();
            }
        }
        else
        {
            Vector2 pointer = Input.mousePosition;
            bool overHud = RectTransformUtility.RectangleContainsScreenPoint(hud, pointer,
                itemCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : itemCanvas.worldCamera);
            if (!overHud)
                pointerAim = AimAt(pointer);

            for (int i = 0; i < SlotKeys.Length; i++)
                if (Input.GetKeyDown(SlotKeys[i]))
                    Use(i, overHud ? pointerAim : AimAt(pointer));
        }

        UpdateCooldowns();
        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.1f;
            Refresh();
        }
    }

    private Vector2 AimAt(Vector2 pointer)
    {
        if (worldCamera == null) worldCamera = Camera.main;
        if (worldCamera == null) return pointerAim;

        Ray ray = worldCamera.ScreenPointToRay(pointer);
        var playerPlane = new Plane(Vector3.forward, transform.position);
        if (!playerPlane.Raycast(ray, out float distance)) return pointerAim;
        Vector2 direction = ray.GetPoint(distance) - transform.position;
        return direction.sqrMagnitude > 0.01f ? direction.normalized : pointerAim;
    }

    private void Use(int slot, Vector2 aim)
    {
        if (!IsOpen && inventory.TryUse(slot, aim))
            Refresh();
    }

    private void SetOpen(bool value)
    {
        if (inventoryPanel == null || open == value || (value && player.CurrentHealth <= 0f))
            return;

        open = value;
        InventoryHasFocus = value;
        choosingItem = false;
        if (value && EventSystem.current != null)
        {
            previousSelection = EventSystem.current.currentSelectedGameObject;
            EventSystem.current.SetSelectedGameObject(null);
        }

        inventoryPanel.SetActive(value);
        EndItemDrag();
        UpdateOverlay();
        if (!value && EventSystem.current != null)
        {
            if (previousSelection != null && previousSelection.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(previousSelection);
            previousSelection = null;
        }
    }

    private void SetInfoOpen(bool value)
    {
        if (infoPanel == null || infoOpen == value || (value && player.CurrentHealth <= 0f))
            return;

        infoOpen = value;
        infoPanel.SetActive(value);
        UpdateOverlay();
    }

    private void UpdateOverlay()
    {
        IsOpen = open || infoOpen;
        overlay.SetActive(IsOpen);
        if (IsOpen)
        {
            UpdatePause();
            Refresh();
        }
        else
            ReleasePause();
    }

    private void HandleInventoryKeys()
    {
        int horizontal = Pressed(KeyCode.RightArrow, KeyCode.D) - Pressed(KeyCode.LeftArrow, KeyCode.A);
        int vertical = Pressed(KeyCode.DownArrow, KeyCode.S) - Pressed(KeyCode.UpArrow, KeyCode.W);
        bool submit = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
            || Input.GetKeyDown(KeyCode.Space);

        if (choosingItem)
        {
            if (WaveManager.IsBattleActive || Input.GetKeyDown(KeyCode.Escape) || inventory.Owned.Count == 0)
            {
                choosingItem = false;
                Refresh();
                return;
            }

            if (horizontal != 0 || vertical != 0)
            {
                int row = selectedItem / OwnedColumns;
                int maxRow = (inventory.Owned.Count - 1) / OwnedColumns;
                row = Mathf.Clamp(row + vertical, 0, maxRow);
                int rowStart = row * OwnedColumns;
                int maxColumn = Mathf.Min(OwnedColumns, inventory.Owned.Count - rowStart) - 1;
                int column = Mathf.Clamp(selectedItem % OwnedColumns + horizontal, 0, maxColumn);
                selectedItem = rowStart + column;
                FocusOwnedItem();
            }

            if (submit) EquipOwnedItem(selectedItem);
        }
        else
        {
            if (horizontal != 0)
                selectedSlot = (selectedSlot + horizontal + ActiveItemInventory.SlotCount) % ActiveItemInventory.SlotCount;

            if (submit && !WaveManager.IsBattleActive && inventory.Owned.Count > 0)
            {
                choosingItem = true;
                selectedItem = 0;
                FocusOwnedItem();
            }
        }

        if (horizontal != 0 || vertical != 0 || submit)
            Refresh();
    }

    private static int Pressed(KeyCode primary, KeyCode secondary) =>
        Input.GetKeyDown(primary) || Input.GetKeyDown(secondary) ? 1 : 0;

    private void FocusOwnedItem()
    {
        if (selectedItem >= itemButtons.Length || ownedScroll == null)
            return;

        Canvas.ForceUpdateCanvases();
        RectTransform viewport = ownedScroll.viewport;
        RectTransform content = ownedScroll.content;
        float overflow = content.rect.height - viewport.rect.height;
        if (overflow <= 0f) return;
        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(content, itemButtons[selectedItem].transform);
        float top = content.rect.yMax - bounds.max.y;
        float bottom = content.rect.yMax - bounds.min.y;
        float current = (1f - ownedScroll.verticalNormalizedPosition) * overflow;
        float target = Mathf.Clamp(current, bottom - viewport.rect.height, top);
        ownedScroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(target / overflow);
    }

    public void ScrollOwnedItems(int direction)
    {
        if (!open || ownedScroll == null) return;
        ownedScroll.StopMovement();
        ownedScroll.verticalNormalizedPosition = Mathf.Clamp01(ownedScroll.verticalNormalizedPosition + direction);
    }

    public void ToggleInfo() => SetInfoOpen(!infoOpen);
    public void CloseInfo() => SetInfoOpen(false);

    internal void BeginItemDrag(int index, PointerEventData eventData)
    {
        if (!open || WaveManager.IsBattleActive || (uint)index >= inventory.Owned.Count ||
            eventData.button != PointerEventData.InputButton.Left)
            return;

        EndItemDrag();
        itemHover[index].Hide();
        dragLabel = Instantiate(itemIcons[index], overlay.transform);
        dragLabel.raycastTarget = false;
        dragLabel.rectTransform.anchorMin = dragLabel.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        dragLabel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        dragLabel.rectTransform.sizeDelta = new Vector2(64f, 64f);
        MoveItemDrag(eventData);
    }

    internal void MoveItemDrag(PointerEventData eventData)
    {
        if (dragLabel == null) return;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)overlay.transform,
            eventData.position, eventData.pressEventCamera, out Vector2 position))
            dragLabel.rectTransform.localPosition = position;
    }

    internal void DropItem(int index, PointerEventData eventData)
    {
        if (dragLabel == null) return;
        EndItemDrag();
        if (!open || WaveManager.IsBattleActive || (uint)index >= inventory.Owned.Count) return;

        for (int slot = 0; slot < slotLabels.Length; slot++)
        {
            Button target = slotLabels[slot].GetComponentInParent<Button>();
            if (target == null || !RectTransformUtility.RectangleContainsScreenPoint(
                (RectTransform)target.transform, eventData.position, eventData.pressEventCamera))
                continue;

            selectedSlot = slot;
            choosingItem = false;
            inventory.TryEquip(slot, inventory.Owned[index]);
            return;
        }
    }

    private void EndItemDrag()
    {
        if (dragLabel != null) Destroy(dragLabel.gameObject);
        dragLabel = null;
    }

    private void UpdatePause()
    {
        if (!WaveManager.IsBattleActive)
        {
            ReleasePause();
            return;
        }

        // Let an existing pause or slow-motion finish before taking ownership.
        if (Mathf.Approximately(Time.timeScale, 1f))
        {
            resumeScale = Time.timeScale;
            ownsPause = true;
            Time.timeScale = 0f;
        }
    }

    private void ReleasePause()
    {
        if (!ownsPause) return;
        if (Mathf.Approximately(Time.timeScale, 0f))
            Time.timeScale = resumeScale;
        ownsPause = false;
    }

    public void ToggleInventory() => SetOpen(!open);
    public void CloseInventory() => SetOpen(false);
    public void UseSlot(int slot) => Use(slot, pointerAim);

    public void SelectSlot(int slot)
    {
        if (!open || (uint)slot >= ActiveItemInventory.SlotCount)
            return;

        selectedSlot = slot;
        choosingItem = false;
        Refresh();
    }

    public void EquipOwnedItem(int index)
    {
        if (!open || (uint)index >= inventory.Owned.Count || WaveManager.IsBattleActive)
            return;

        choosingItem = false;
        inventory.TryEquip(selectedSlot, inventory.Owned[index]);
    }

    public void UnequipSelected()
    {
        if (open)
            inventory.TryEquip(selectedSlot, null);
    }

    private void OnInventoryChanged()
    {
        if (inventory.Owned.Count > knownItemCount)
        {
            knownItemCount = inventory.Owned.Count;
            lootNotice.text = $"Acquired {inventory.Owned[knownItemCount - 1].itemName}  [I]";
            lootNoticeUntil = Time.unscaledTime + 4f;
            lootNotice.gameObject.SetActive(true);
        }

        Refresh();
    }

    private void UpdateCooldowns()
    {
        for (int i = 0; i < cooldownPanels.Length; i++)
        {
            float remaining = inventory.Remaining(i, out float fraction);
            cooldownPanels[i].sprite = hudIcons[i].sprite;
            cooldownPanels[i].enabled = remaining > 0f && cooldownPanels[i].sprite != null;
            cooldownPanels[i].fillAmount = fraction;
            string label = remaining > 0f ? Mathf.CeilToInt(remaining).ToString() : string.Empty;
            if (hudLabels[i].text != label)
                hudLabels[i].text = label;
        }
    }

    private static void SetItemIcon(Image image, ActiveItemHover hover, ActiveItemDefinition item)
    {
        if (hover.Item != item) hover.Hide();
        hover.Item = item;
        image.sprite = item != null ? item.icon : null;
        image.enabled = image.sprite != null;
    }

    private void Refresh()
    {
        if (overlay == null) return;
        if (lootNotice.gameObject.activeSelf && Time.unscaledTime >= lootNoticeUntil)
            lootNotice.gameObject.SetActive(false);

        bool battle = WaveManager.IsBattleActive;
        for (int i = 0; i < SlotKeys.Length; i++)
        {
            ActiveItemDefinition item = inventory.Equipped(i);
            SetItemIcon(hudIcons[i], hudHover[i], item);
            hudButtons[i].interactable = battle && item != null && inventory.Remaining(i) <= 0f;
            if (open)
            {
                SetItemIcon(slotIcons[i], slotHover[i], item);
                Text label = slotLabels[i];
                label.text = item != null ? item.itemName : string.Empty;
                label.enabled = item != null;
                slotHighlights[i].SetActive(i == selectedSlot);
            }
        }

        if (open)
        {
            status.text = battle ? "Equipment is locked during combat." : choosingItem ? "Choose an item and confirm" : "Choose an equipment slot and confirm";
            for (int i = 0; i < itemButtons.Length; i++)
            {
                bool owned = i < inventory.Owned.Count;
                itemButtons[i].image.color = owned && choosingItem && i == selectedItem ? new Color(0.20f, 0.55f, 0.52f) : itemColors[i];
                itemButtons[i].interactable = owned && !battle;
                SetItemIcon(itemIcons[i], itemHover[i], owned ? inventory.Owned[i] : null);
            }

            ActiveItemDefinition selected = inventory.Equipped(selectedSlot);
            unequip.interactable = !battle && selected != null;
            details.text = selected == null ? "Empty slot" : Describe(selected).Replace("\n", "    ");
        }

        if (!infoOpen) return;
        statsBuffer.Clear();
        statsBuffer.AppendLine("PLAYER");
        statsBuffer.AppendLine($"HP  {player.CurrentHealth:0.#} / {player.MaxHealth:0.#}");
        statsBuffer.AppendLine($"STAMINA  {player.CurrentStamina:0.#} / {player.MaxStamina:0.#}");
        statsBuffer.AppendLine($"KILL COUNT  {player.KillCount}");
        stats.text = statsBuffer.ToString();
        statsBuffer.Clear();
        statsBuffer.AppendLine($"Move speed  {movement.Speed * (player.IsSlowed ? 0.8f : 1f):0.#}");
        statsBuffer.AppendLine($"P  {PointManager.Instance?.CurrentPoint ?? 0}");
        if (weapons != null)
        {
            foreach (WeaponBase weapon in weapons.ActiveWeapons)
            {
                if (weapon == null || weapon.Definition == null) continue;
                statsBuffer.AppendLine($"{weapon.Definition.weaponName}  DMG {GetWeaponHitDamage(weapon):0.#}  DST {weapon.Distance:0.#}  SPD {weapon.RotationSpeed:0.#}");
            }
        }

        var passives = PassiveEffectManager.Instance;
        if (passives != null)
        {
            statsBuffer.AppendLine("Passives");
            foreach (PassiveItemDefinition passive in passives.AcquiredPassives)
                if (passive != null) statsBuffer.AppendLine(passive.itemName);
        }

        extraStats.text = statsBuffer.ToString();
    }

    private float GetWeaponHitDamage(WeaponBase weapon)
    {
        CodeEditor editor = codeController != null ? codeController.Editor : null;
        if (editor == null || !editor.IsReady) return weapon.Damage;

        float damage = 0f;
        foreach (CodeChain chain in editor.Chains)
        {
            if (!CodeChainEvaluator.TryGetWeaponActions(chain, out CodeNode actions)) continue;
            WeaponDefinition scope = chain.FirstBlock?.Definition?.targetWeapon;
            if (scope != null && scope != weapon.Definition) continue;

            for (int i = 0; i < CodeChainEvaluator.GetWeaponActionCount(actions); i++)
            {
                if (CodeChainEvaluator.GetWeaponAction(actions, i) != BlockType.DMG) continue;
                float baseDamage = CodeChainEvaluator.GetWeaponBaseValue(weapon.Definition, BlockType.DMG);
                damage += weapon.GetCodeHitDamage(CodeChainEvaluator.CalculateValue(baseDamage, chain, 2, BlockType.DMG));
            }
        }

        return damage > 0f ? damage : weapon.Damage;
    }

    private string Describe(ActiveItemDefinition item)
    {
        string text = $"STAMINA  {item.staminaCost:0.#}\nCD  {item.cooldown:0.#} > {inventory.GetStat(item, BlockType.CD):0.#} s";
        if (item.Supports(BlockType.IDMG))
            text += $"\nIDMG  {item.damage:0.#} > {inventory.GetStat(item, BlockType.IDMG):0.#}";
        if (item.Supports(BlockType.HEAL))
            text += $"\nHEAL  {item.healing:0.#} > {inventory.GetStat(item, BlockType.HEAL):0.#} HP / 3 s";
        return text;
    }
}
