using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PlayerHealthBar : MonoBehaviour
{
    [SerializeField] private Player player;
    [SerializeField] private Image healthFill;
    [SerializeField] private Image damageTrail;
    [SerializeField] private TMP_Text healthLabel;
    [SerializeField] private RectTransform debuffList;
    [SerializeField] private Color acidColor = new Color(0.4f, 0.9f, 0.25f);
    [SerializeField, Min(0.01f)] private float healthDuration = 0.16f;
    [SerializeField, Min(0f)] private float trailDelay = 0.22f;
    [SerializeField, Min(0.01f)] private float trailDuration = 0.36f;

    private float target;
    private float healthStart;
    private float trailStart;
    private float elapsed;
    private bool initialized;
    private bool animating;
    private int displayedHealth = -1;
    private int displayedMaxHealth = -1;
    private Color normalFillColor;
    private GameObject acidTile;
    private GameObject slowTile;
    [SerializeField] private Image staminaFill;
    private Image whiteNoiseSegment;
    private GameObject whiteNoiseTile;
    private TMP_Text whiteNoiseLabel;

    private void Awake()
    {
        if (healthFill != null)
            normalFillColor = healthFill.color;

        if (debuffList != null)
            BuildDebuffList();

        BuildWhiteNoiseMarker();

        if (healthLabel != null)
            return;

        GameObject label = new GameObject("HP Value", typeof(RectTransform));
        label.layer = gameObject.layer;
        var rect = (RectTransform)label.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        healthLabel = label.AddComponent<TextMeshProUGUI>();
        healthLabel.alignment = TextAlignmentOptions.Center;
        healthLabel.fontSize = 15f;
        healthLabel.fontStyle = FontStyles.Bold;
        healthLabel.raycastTarget = false;
    }

    private void OnEnable()
    {
        initialized = false;
        animating = false;
    }

    private void BuildDebuffList()
    {
        if (!debuffList.TryGetComponent(out HorizontalLayoutGroup layout))
            layout = debuffList.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.spacing = 6f;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        acidTile = BuildDebuffTile("Acid");
        slowTile = BuildDebuffTile("Slowdown");
        BuildWhiteNoiseTile();
    }

    private void BuildWhiteNoiseTile()
    {
        GameObject borderObject = new("White Noise", typeof(RectTransform), typeof(Image));
        borderObject.layer = debuffList.gameObject.layer;
        RectTransform borderRect = (RectTransform)borderObject.transform;
        borderRect.SetParent(debuffList, false);
        borderRect.anchorMin = borderRect.anchorMax = Vector2.up;
        borderRect.sizeDelta = new Vector2(48f, 36f);
        Image borderImage = borderObject.GetComponent<Image>();
        borderImage.color = Color.white;
        borderImage.raycastTarget = true;

        GameObject background = new("Background", typeof(RectTransform), typeof(Image));
        background.layer = borderObject.layer;
        RectTransform backgroundRect = (RectTransform)background.transform;
        backgroundRect.SetParent(borderRect, false);
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.offsetMin = new Vector2(1f, 1f);
        backgroundRect.offsetMax = new Vector2(-1f, -1f);
        background.GetComponent<Image>().color = new Color32(32, 32, 32, 255);

        GameObject textObject = new("Stacks", typeof(RectTransform));
        textObject.layer = borderObject.layer;
        RectTransform textRect = (RectTransform)textObject.transform;
        textRect.SetParent(backgroundRect, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;
        whiteNoiseLabel = textObject.AddComponent<TextMeshProUGUI>();
        whiteNoiseLabel.text = "WN 0";
        whiteNoiseLabel.fontSize = 12f;
        whiteNoiseLabel.alignment = TextAlignmentOptions.Center;
        whiteNoiseLabel.color = Color.white;
        whiteNoiseLabel.raycastTarget = false;
        borderObject.AddComponent<DebuffIconHover>().Initialize(
            "백색소음",
            "보스가 사망할 때까지 유지됩니다. 중첩 1개마다 최대 체력이 1% 감소하며, 최대 50중첩까지 쌓입니다.");
        whiteNoiseTile = borderObject;
        whiteNoiseTile.SetActive(false);
    }

    private GameObject BuildDebuffTile(string name)
    {
        TooltipKeyword debuff = Resources.Load<TooltipKeyword>("TooltipKeywords/" + name);
        if (debuff == null || debuff.icon == null)
            return null;

        Image border = CreateDebuffImage(name, debuffList, Color.white);
        border.rectTransform.anchorMin = border.rectTransform.anchorMax = Vector2.up;
        border.rectTransform.sizeDelta = new Vector2(36f, 36f);
        border.raycastTarget = true;
        GameObject tile = border.gameObject;

        Image background = CreateDebuffImage("Background", border.rectTransform, new Color32(32, 32, 32, 255), 1f);
        Image icon = CreateDebuffImage("Icon", background.rectTransform, Color.white, 3f);
        icon.sprite = debuff.icon;
        icon.preserveAspect = true;

        tile.AddComponent<DebuffIconHover>().Initialize(debuff.keyword, debuff.description);
        tile.SetActive(false);
        return tile;
    }

    private static Image CreateDebuffImage(string name, RectTransform parent, Color color, float inset = 0f)
    {
        var element = new GameObject(name, typeof(RectTransform), typeof(Image));
        element.layer = parent.gameObject.layer;
        var rect = (RectTransform)element.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.one * inset;
        rect.offsetMax = -Vector2.one * inset;

        Image image = element.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private void LateUpdate()
    {
        if (player == null || healthFill == null || damageTrail == null)
            return;

        bool poisoned = player.IsAcidPoisoned;
        healthFill.color = poisoned ? acidColor : normalFillColor;
        if (acidTile != null && acidTile.activeSelf != poisoned)
            acidTile.SetActive(poisoned);
        bool slowed = player.IsSlowed;
        if (slowTile != null && slowTile.activeSelf != slowed)
            slowTile.SetActive(slowed);
        if (whiteNoiseTile != null)
        {
            bool active = player.WhiteNoiseStacks > 0;
            if (whiteNoiseTile.activeSelf != active) whiteNoiseTile.SetActive(active);
            if (active) whiteNoiseLabel.SetText("WN {0}", player.WhiteNoiseStacks);
        }

        int health = Mathf.CeilToInt(player.CurrentHealth);
        int maxHealth = Mathf.CeilToInt(player.MaxHealth);
        if (health != displayedHealth || maxHealth != displayedMaxHealth)
        {
            healthLabel.SetText("HP {0} / {1}", health, maxHealth);
            displayedHealth = health;
            displayedMaxHealth = maxHealth;
        }

        float ratio = player.MaxHealth > 0f
            ? Mathf.Clamp01(player.CurrentHealth / player.MaxHealth)
            : 0f;
        if (staminaFill != null)
            staminaFill.fillAmount = player.MaxStamina > 0f ? player.CurrentStamina / player.MaxStamina : 0f;
        if (whiteNoiseSegment != null)
        {
            float reduction = player.BaseMaxHealth > 0f ? 1f - player.MaxHealth / player.BaseMaxHealth : 0f;
            whiteNoiseSegment.rectTransform.anchorMin = new Vector2(1f - reduction, 0f);
            whiteNoiseSegment.rectTransform.anchorMax = Vector2.one;
            whiteNoiseSegment.gameObject.SetActive(reduction > 0f);
        }
        if (!initialized || ratio > target)
        {
            initialized = true;
            animating = false;
            target = ratio;
            healthFill.fillAmount = ratio;
            damageTrail.fillAmount = ratio;
            return;
        }

        if (ratio < target)
        {
            target = ratio;
            healthStart = healthFill.fillAmount;
            trailStart = damageTrail.fillAmount;
            elapsed = 0f;
            animating = true;
        }

        if (!animating)
            return;

        elapsed += Time.unscaledDeltaTime;
        float healthProgress = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, healthDuration));
        float trailProgress = Mathf.Clamp01((elapsed - trailDelay) / Mathf.Max(0.01f, trailDuration));
        healthFill.fillAmount = Mathf.SmoothStep(healthStart, target, healthProgress);
        damageTrail.fillAmount = Mathf.Max(
            healthFill.fillAmount,
            Mathf.SmoothStep(trailStart, target, trailProgress));
        animating = healthProgress < 1f || trailProgress < 1f;
    }

    private void BuildWhiteNoiseMarker()
    {
        if (healthFill == null) return;
        RectTransform parent = healthFill.rectTransform;
        GameObject marker = new GameObject("White Noise Health Cap", typeof(RectTransform), typeof(Image));
        marker.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)marker.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        whiteNoiseSegment = marker.GetComponent<Image>();
        whiteNoiseSegment.color = new Color(1f, 1f, 1f, 0.65f);
        whiteNoiseSegment.raycastTarget = false;
        marker.SetActive(false);
    }
}
