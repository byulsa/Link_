using System;

public static class CombatStat
{
    public static float ResolveDamage(float damage, float armor, float penetration = 0f, float fixedDamage = 0f)
    {
        float effectiveArmor = Math.Max(0f, armor - Math.Max(0f, penetration));
        float reduction = Math.Min(0.8f, effectiveArmor * 0.0035f);
        return Math.Max(0f, damage) * (1f - reduction) + Math.Max(0f, fixedDamage);
    }

    public static float Round(float value) => (float)Math.Round(value, MidpointRounding.AwayFromZero);
}
