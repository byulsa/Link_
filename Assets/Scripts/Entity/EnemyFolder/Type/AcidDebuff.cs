public sealed class AcidDebuff : MeleeEnemy
{
    protected override bool UsesWaveDamageMultiplier => false;

    protected override void HitPlayer(Player player, float damage)
    {
        if (player.ApplyDamage(damage) > 0f)
            player.ApplyAcid(Data.acidDamage);
    }
}
