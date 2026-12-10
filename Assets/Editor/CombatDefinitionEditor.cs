using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(CombatDefinition), true)]
public sealed class CombatDefinitionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        Draw("enemyName", "enemyPrefab");
        Draw("maxHealth", "armor", "hardness", "baseDamage", "moveSpeed");
        Draw("knockbackForce", "knockbackDuration");

        if (target is BossDefinition)
        {
            Draw("attackRange", "attackCooldown", "pattern");
            if (serializedObject.FindProperty("pattern").objectReferenceValue == null)
                EditorGUILayout.HelpBox("Assign a Boss Pattern asset before using this boss in a wave.", MessageType.Error);
            Draw("deathSlowScale", "deathAnticipation", "deathFlashDuration", "deathExplosionTimeout");
        }
        else
        {
            Draw("kind");
            var kind = (CombatKind)serializedObject.FindProperty("kind").intValue;
            switch (kind)
            {
                case CombatKind.Melee:
                    Draw("attackRange", "attackCooldown");
                    break;
                case CombatKind.Acid:
                    Draw("attackRange", "attackCooldown", "acidDamage");
                    break;
                case CombatKind.Commander:
                    Draw("attackRange", "attackCooldown", "tileAttackFullRow", "tileAttackThickness");
                    if (!serializedObject.FindProperty("tileAttackFullRow").boolValue)
                        Draw("tileAttackLength");
                    Draw("tileWarningTime", "tileImpactTime",
                        "tileAttackColor", "brokenTraceSprite", "traceHoldTime", "traceFadeTime");
                    break;
                case CombatKind.Ranged:
                    DrawRanged();
                    break;
                case CombatKind.Suicide:
                    Draw("condition", "triggerRange", "deathChaseSpeedMultiplier");
                    Draw("explosionRange", "explosionDamage");
                    break;
                case CombatKind.Orbit:
                    Draw("orbitRadius", "orbitDegreesPerSecond", "approachTolerance");
                    Draw("bladeHitRadius", "hitCooldown");
                    break;
            }
        }

        Draw("PointDropNum");
        serializedObject.ApplyModifiedProperties();
    }

    private void DrawRanged()
    {
        Draw("behavior", "retreatRange", "retreatEndRange");
        Draw("attackRange", "attackCooldown", "attackRecoveryTime", "attackType");
        switch ((RangedAttackType)serializedObject.FindProperty("attackType").enumValueIndex)
        {
            case RangedAttackType.Projectile:
                Draw("projectilePrefab", "projectileCount", "projectileAngles");
                break;
            case RangedAttackType.Laser:
                Draw("laserMaxDistance", "laserDamageMultiplier", "laserWidth", "laserDuration", "laserColor");
                break;
        }
    }

    private void Draw(params string[] fields)
    {
        foreach (string field in fields)
            EditorGUILayout.PropertyField(serializedObject.FindProperty(field), true);
    }
}

[CustomEditor(typeof(WeaponDefinition))]
public sealed class WeaponDefinitionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var effect = (WeaponSpecialEffect)serializedObject.FindProperty("specialEffect").enumValueIndex;
        var hidden = new System.Collections.Generic.List<string> { "m_Script" };
        if (effect != WeaponSpecialEffect.Shockwave)
        {
            hidden.Add("shockwaveRadius");
            hidden.Add("shockwaveDamageMultiplier");
        }
        if (effect != WeaponSpecialEffect.ContinuousCut)
            hidden.Add("continuousCutInterval");
        if (effect != WeaponSpecialEffect.Bleed)
        {
            hidden.Add("bleedMaxHealthFraction");
            hidden.Add("bleedDurationSeconds");
        }

        DrawPropertiesExcluding(serializedObject, hidden.ToArray());
        serializedObject.ApplyModifiedProperties();
    }
}
