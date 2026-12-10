using DG.Tweening;
using UnityEngine;

public enum WeaponSpecialEffect
{
    None,
    Shockwave,
    ContinuousCut,
    Bleed,
    ProjectileDefense,
    FollowUpShot
}

[CreateAssetMenu(menuName = "LINK/Weapon Definition", fileName = "Weapon Definition")]
public sealed class WeaponDefinition : ScriptableObject
{
    [Header("Weapon Base Info")]
    public string weaponName;
    public string displayText;
    [TextArea(2, 5)]
    public string description;
    public Sprite icon;
    public GameObject prefab;

    [Header("Weapon Stats")]
    public float damage = 10f;
    public float distance = 100f;
    public float rotationSpeed = 180f;
    public float size = 1f;

    [Header("Orbit Motion")]
    [Min(0.1f)] public float rotationCycleMultiplier = 1f;
    public float rotationAccelerationDuration = 0.4f;
    public Ease rotationAccelerationEase = Ease.OutCubic;
    public float rotationDecelerationDuration = 0.4f;
    public Ease rotationDecelerationEase = Ease.OutCubic;

    [Header("Special Effect")]
    public WeaponSpecialEffect specialEffect;
    [Min(0f)] public float shockwaveRadius = 2f;
    [Min(0f)] public float shockwaveDamageMultiplier = 0.5f;
    [Min(0.01f)] public float continuousCutInterval = 0.25f;
    [Range(0f, 1f)] public float bleedMaxHealthFraction = 0.01f;
    [Min(1)] public int bleedDurationSeconds = 3;
}
