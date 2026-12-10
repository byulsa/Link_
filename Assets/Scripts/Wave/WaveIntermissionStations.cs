using System.Collections.Generic;
using UnityEngine;

public sealed class WaveIntermissionStations : MonoBehaviour
{
    internal enum Station { Upgrade, Collection, Shop, NextWave }

    [SerializeField] private GameObject upgradePrefab;
    [SerializeField] private GameObject collectionPrefab;
    [SerializeField] private GameObject shopPrefab;
    [SerializeField] private GameObject nextWavePrefab;
    [SerializeField, Min(0.1f)] private float interactionRange = 2f;

    private readonly Dictionary<Station, GameObject> markers = new();
    private WaveManager waveManager;
    private Player player;
    private WeaponManager weapons;
    private Camera worldCamera;
    private Sprite markerSprite;
    private int shownFrame;
    private bool upgradeOpen;
    private Vector2 upgradeScroll;
    private WeaponBase selectedWeapon;
    private readonly List<WeaponBase> upgradeChoices = new();
    private static readonly Color InventoryBackground = new Color32(23, 30, 39, 255);
    private static readonly Color InventorySlot = new Color32(42, 54, 68, 255);
    private static readonly Color InventorySelected = new Color(0.20f, 0.55f, 0.52f);

    internal bool Show(WaveManager manager, bool upgrade, bool collection, bool shop)
    {
        Hide();
        waveManager = manager;
        player = FindAnyObjectByType<Player>();
        worldCamera = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        if (player == null || worldCamera == null)
            return false;

        weapons = FindAnyObjectByType<WeaponManager>();
        if (upgrade && weapons != null && HasUpgradeableWeapon())
            Spawn(Station.Upgrade, upgradePrefab, 0.27f, new Color32(244, 173, 83, 255));
        if (collection)
            Spawn(Station.Collection, collectionPrefab, 0.50f, new Color32(98, 218, 234, 255));
        if (shop)
            Spawn(Station.Shop, shopPrefab, 0.73f, new Color32(146, 224, 136, 255));

        bool hasRewardStations = markers.Count > 0;
        if (hasRewardStations || manager.IsNextWaveReady)
            Spawn(Station.NextWave, nextWavePrefab, 0.50f, new Color32(174, 147, 255, 255), 0.75f);

        shownFrame = Time.frameCount;
        return hasRewardStations;
    }

    private bool HasUpgradeableWeapon()
    {
        foreach (WeaponBase weapon in weapons.ActiveWeapons)
        {
            if (weapon != null && weapon.Definition != null)
                return true;
        }
        return false;
    }

    private void Spawn(Station station, GameObject prefab, float viewportX, Color color, float viewportY = 0.5f)
    {
        Vector3 position = worldCamera.ViewportToWorldPoint(new Vector3(viewportX, viewportY,
            Vector3.Dot(player.transform.position - worldCamera.transform.position, worldCamera.transform.forward)));
        GameObject marker = prefab != null ? Instantiate(prefab, position, Quaternion.identity, transform)
            : new GameObject(StationName(station));
        if (prefab == null)
        {
            marker.transform.SetParent(transform, false);
            marker.transform.position = position;
            AddMarkerPart(marker.transform, "Base", new Vector2(0f, -0.4f), new Vector2(1.25f, 0.3f),
                new Color32(34, 43, 55, 255), 0);
            AddMarkerPart(marker.transform, "Column", Vector2.zero, new Vector2(0.65f, 0.9f),
                new Color32(54, 67, 81, 255), 1);
            AddMarkerPart(marker.transform, "Core", new Vector2(0f, 0.45f), new Vector2(0.42f, 0.42f), color, 2);
        }
        markers.Add(station, marker);
    }

    private void AddMarkerPart(Transform parent, string partName, Vector2 offset, Vector2 size, Color color, int order)
    {
        if (markerSprite == null)
        {
            Texture2D texture = Texture2D.whiteTexture;
            markerSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), texture.width);
        }

        GameObject part = new GameObject(partName);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = offset;
        part.transform.localScale = new Vector3(size.x, size.y, 1f);
        SpriteRenderer renderer = part.AddComponent<SpriteRenderer>();
        renderer.sprite = markerSprite;
        renderer.color = color;
        renderer.sortingOrder = 20 + order;
    }

    internal void Hide()
    {
        foreach (GameObject marker in markers.Values)
        {
            if (marker == null)
                continue;
            marker.SetActive(false);
            Destroy(marker);
        }
        markers.Clear();
        upgradeOpen = false;
        upgradeChoices.Clear();
        selectedWeapon = null;
    }

    internal void OpenUpgrade()
    {
        upgradeOpen = true;
        upgradeScroll = Vector2.zero;
        foreach (WeaponBase weapon in weapons.ActiveWeapons)
            if (weapon != null && weapon.Definition != null)
                upgradeChoices.Add(weapon);
        if (upgradeChoices.Count > 0)
            selectedWeapon = upgradeChoices[0];
    }

    private void OnDestroy()
    {
        if (markerSprite != null)
            Destroy(markerSprite);
    }

    private void Update()
    {
        if (markers.Count == 0 || player == null || player.CurrentHealth <= 0f ||
            Time.frameCount == shownFrame || Time.timeScale == 0f ||
            ActiveItemInventoryUI.InventoryHasFocus)
            return;

        if (upgradeOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
                waveManager.CloseUpgrade(false);
            return;
        }

        if (!waveManager.CanUseIntermissionStations || Input.GetKeyDown(KeyCode.Tab))
            return;

        if (Input.GetKeyDown(KeyCode.F) && NearbyStation() is Station station)
            waveManager.OpenStation(station);
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            waveManager.FinishStations();
    }

    private Station? NearbyStation()
    {
        if (player == null)
            return null;

        float closestDistance = interactionRange * interactionRange;
        Station? nearby = null;
        foreach (var marker in markers)
        {
            float distance = ((Vector2)(marker.Value.transform.position - player.transform.position)).sqrMagnitude;
            if (distance > closestDistance)
                continue;
            closestDistance = distance;
            nearby = marker.Key;
        }
        return nearby;
    }

    private void OnGUI()
    {
        if (player == null || player.CurrentHealth <= 0f || Time.timeScale == 0f ||
            ActiveItemInventoryUI.InventoryHasFocus)
            return;

        if (upgradeOpen)
        {
            DrawUpgradeWindow();
            return;
        }

        if (markers.Count == 0 || worldCamera == null || !waveManager.CanUseIntermissionStations)
            return;

        GUI.Box(new Rect((Screen.width - 280f) / 2f, 20f, 280f, 26f), "Tab  |  Edit code");
        Station? nearby = NearbyStation();
        foreach (var marker in markers)
        {
            Vector3 point = worldCamera.WorldToScreenPoint(marker.Value.transform.position + Vector3.up);
            if (point.z <= 0f)
                continue;
            string label = StationName(marker.Key);
            if (nearby == marker.Key)
                label = $"[F]  {label}";
            GUI.Box(new Rect(point.x - 75f, Screen.height - point.y - 24f, 150f, 24f), label);
        }
    }

    private void DrawUpgradeWindow()
    {
        float width = Mathf.Min(560f, Screen.width - 24f);
        float height = Mathf.Min(310f, Screen.height - 24f);
        Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        DrawSolidRect(panel, InventoryBackground);
        DrawSolidRect(new Rect(panel.x, panel.y, width, 3f), InventorySelected);
        GUI.Label(new Rect(panel.x + 16f, panel.y + 12f, width - 32f, 24f), "WEAPON UPGRADE");

        const float cell = 62f;
        const float gap = 8f;
        Rect grid = new Rect(panel.x + 16f, panel.y + 46f, width - 32f, height - 160f);
        int columns = Mathf.Max(1, Mathf.FloorToInt((grid.width - 18f + gap) / (cell + gap)));
        int rows = Mathf.CeilToInt((float)upgradeChoices.Count / columns);
        upgradeScroll = GUI.BeginScrollView(grid, upgradeScroll,
            new Rect(0f, 0f, grid.width - 18f, Mathf.Max(grid.height, rows * (cell + gap))));
        for (int i = 0; i < upgradeChoices.Count; i++)
        {
            WeaponBase weapon = upgradeChoices[i];
            if (weapon == null)
                continue;

            Rect slot = new Rect(i % columns * (cell + gap), i / columns * (cell + gap), cell, cell);
            DrawSolidRect(slot, weapon == selectedWeapon ? InventorySelected : InventorySlot);
            if (GUI.Button(slot, GUIContent.none, GUIStyle.none))
                selectedWeapon = weapon;

            Sprite icon = weapon.Definition.icon;
            if (icon == null)
                icon = weapon.GetComponentInChildren<SpriteRenderer>()?.sprite;
            if (icon != null && !icon.packed)
            {
                Rect uv = icon.rect;
                uv.x /= icon.texture.width;
                uv.y /= icon.texture.height;
                uv.width /= icon.texture.width;
                uv.height /= icon.texture.height;
                float scale = 42f / Mathf.Max(icon.rect.width, icon.rect.height);
                Vector2 size = icon.rect.size * scale;
                GUI.DrawTextureWithTexCoords(new Rect(slot.center - size * 0.5f, size), icon.texture, uv);
            }
            else
                GUI.Label(new Rect(slot.x + 4f, slot.y + 20f, slot.width - 8f, 24f), weapon.Definition.weaponName);
        }
        GUI.EndScrollView();

        if (selectedWeapon != null)
        {
            GUI.Label(new Rect(panel.x + 16f, panel.yMax - 105f, width - 32f, 24f),
                selectedWeapon.Definition.weaponName);
            GUI.Label(new Rect(panel.x + 16f, panel.yMax - 79f, width - 32f, 24f),
                $"DMG  {selectedWeapon.Damage:0.#}  →  {selectedWeapon.Damage + 1f:0.#}");
            if (GUI.Button(new Rect(panel.xMax - 124f, panel.yMax - 42f, 108f, 28f), "Upgrade"))
            {
                selectedWeapon.UpgradeDamage();
                waveManager.CloseUpgrade(true);
                return;
            }
        }

        if (GUI.Button(new Rect(panel.x + 16f, panel.yMax - 42f, 82f, 28f), "Cancel"))
            waveManager.CloseUpgrade(false);
    }

    private static void DrawSolidRect(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private string StationName(Station station) => station switch
    {
        Station.Upgrade => "Weapon Upgrade",
        Station.Collection => "Code Collection",
        Station.NextWave => !waveManager.IsNextWaveReady ? "Finish Preparation" :
            waveManager.IsFinalWave ? "Complete Chapter" : "Next Wave",
        _ => "Shop"
    };
}
