using UnityEngine;

public enum ActiveItemEffect { Shockwave, Blink, Recovery }

[CreateAssetMenu(menuName = "Link/Active Item")]
public sealed class ActiveItemDefinition : ScriptableObject
{
    public string itemName;
    public ActiveItemEffect effect;
    [Min(0f)] public float cooldown = 30f;
    [Min(0.1f)] public float minimumCooldown = 5f;
    [Min(0f)] public float damage;
    [Min(0f)] public float healing;
    [Header("Stamina")]
    [Min(0f)] public float staminaCost = 20f;
    [Min(0.1f)] public float range = 5f;
    [Min(0f)] public float knockback = 22f;
    [Header("Presentation")]
    public Sprite icon;
    [TextArea] public string description;
    [Tooltip("One-shot effect spawned at the player when this item is used.")]
    public GameObject useEffectPrefab;
    [Tooltip("Optional effect spawned at the Blink destination.")]
    public GameObject arrivalEffectPrefab;
    [Tooltip("Optional material for the line between Blink's start and destination.")]
    public Material blinkLineMaterial;
    [Tooltip("Optional effect spawned where the item was acquired.")]
    public GameObject acquisitionEffectPrefab;
    public AudioClip sound;

    public bool Supports(BlockType stat)
    {
        return stat == BlockType.CD
            || (stat == BlockType.IDMG && effect == ActiveItemEffect.Shockwave)
            || (stat == BlockType.HEAL && effect == ActiveItemEffect.Recovery);
    }
}
