using UnityEngine;

[CreateAssetMenu(menuName = "LINK/Boss Definition", fileName = "Boss Definition")]
public sealed class BossDefinition : CombatDefinition
{
    [Header("Pattern")]
    public BossPatternDefinition pattern;

    [Header("Boss Death")]
    [Range(0.05f, 1f)] public float deathSlowScale = 0.25f;
    [Min(0.05f)] public float deathAnticipation = 0.4f;
    [Min(0.05f)] public float deathFlashDuration = 0.2f;
    [Min(0.1f)] public float deathExplosionTimeout = 3f;
}
