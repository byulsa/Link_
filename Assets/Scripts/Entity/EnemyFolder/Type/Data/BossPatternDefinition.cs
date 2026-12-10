using UnityEngine;

[CreateAssetMenu(menuName = "LINK/Boss Pattern", fileName = "Boss Pattern")]
public sealed class BossPatternDefinition : ScriptableObject
{
    [Header("Boss Patterns")]
    [Min(0f)] public float timeBetweenPatterns = 5f;
    [Range(0.5f, 0.75f)] public float patternDamageReduction = 0.65f;
    [Range(0f, 1f)] public float lifeSteal = 0.1f;
    [Range(2f, 5f)] public float meleeHealthDamagePercent = 2f;

    [Header("Boss Laser")]
    [Min(0f)] public float laserDamage = 24f;
    [Range(2f, 5f)] public float laserHealthDamagePercent = 3f;
    [Range(1, 16)] public int phaseLaserCount = 6;

    [Header("Boss Slash")]
    [Min(0f)] public float slashDamage = 38f;
    [Range(2f, 5f)] public float slashHealthDamagePercent = 5f;

    [Header("Rapid Path Slash")]
    [Min(10)] public int rapidPathMinCount = 10;
    [Min(10)] public int rapidPathMaxCount = 15;
    [Min(0f)] public float rapidPathDamage = 22f;
    [Min(0.1f)] public float rapidPathSpeed = 160f;
    [Min(0.1f)] public float rapidPathAttackWidth = 0.8f;
    [Min(0f)] public float rapidPathGenerationInterval = 0.05f;
    [Min(0f)] public float rapidPathAttackInterval = 0.035f;
    [Min(0.01f)] public float rapidPathAfterimageInterval = 0.015f;

    [Header("Circular Slash")]
    [Min(0.1f)] public float circularSlashRadius = 3f;
    [Min(0f)] public float circularSlashDamage = 30f;
    [Min(0f)] public float circularSlashWarningTime = 0.25f;
}
