using UnityEngine;

public enum CombatKind
{
    Melee,
    Ranged,
    Suicide,
    Orbit,
    Acid = 6,
    Commander = 7
}

public enum RangedBehavior
{
    ApproachAndShoot,
    MaintainDistance,
}

public enum RangedAttackType
{
    Projectile,
    Laser,
    Flame,
}

public enum SelfDestructCondition { OnDeath, PlayerNearby, OnDeathOrPlayerNearby }

[CreateAssetMenu(menuName = "LINK/Enemy Definition", fileName = "Enemy Definition")]
public class CombatDefinition : ScriptableObject
{
    [Header("Definition")]
    public CombatKind kind;

    [Header("Enemy Base Info")]
    public string enemyName = "Dummy";
    public GameObject enemyPrefab;

    [Header("Enemy Stats")]
    public float maxHealth = 20f;
    [Min(0f)] public float armor;
    [Min(0f)] public float hardness = 1f;
    public float baseDamage = 5f;
    public float moveSpeed = 3f;

    [Header("Knockback")]
    public float knockbackForce = 5f;
    public float knockbackDuration = 0.2f;

    [Header("Attack")]
    public float attackRange = 1.5f;
    public float attackCooldown = 1f;
    public float attackRecoveryTime = 0.5f;
    public RangedAttackType attackType;

    [Header("Movement Behavior")]
    public RangedBehavior behavior;
    public float retreatRange = 3f;
    public float retreatEndRange = 5f;

    [Header("Projectile")]
    public GameObject projectilePrefab;
    public int projectileCount = 1;
    public float[] projectileAngles;

    [Header("Ranged Laser")]
    [Min(0.01f)] public float laserMaxDistance = 10f;
    [Min(0f)] public float laserDamageMultiplier = 1f;
    [Min(0.01f)] public float laserWidth = 0.12f;
    [Min(0.01f)] public float laserDuration = 0.15f;
    public Color laserColor = Color.red;

    [Header("Self Destruct")]
    public SelfDestructCondition condition = SelfDestructCondition.OnDeathOrPlayerNearby;
    [Min(0f)] public float triggerRange = 1.5f;
    [Min(1f)] public float deathChaseSpeedMultiplier = 1.75f;

    [Header("Explosion")]
    public float explosionRange = 2.5f;
    public float explosionDamage = 30f;

    [Header("Orbit Movement")]
    [Min(0.1f)] public float orbitRadius = 2.3f;
    [Min(1f)] public float orbitDegreesPerSecond = 130f;
    [Min(0f)] public float approachTolerance = 0.25f;

    [Header("Blade Attack")]
    [Min(0.1f)] public float bladeHitRadius = 0.42f;
    [Min(0.1f)] public float hitCooldown = 0.65f;

    [Header("Acid Debuff")]
    [Min(1)] public int acidDamage = 15;

    [Header("Commander Tile Attack")]
    public bool tileAttackFullRow = true;
    [Tooltip("Number of columns from the robot toward the player when Full Row is disabled.")]
    [Min(1)] public int tileAttackLength = 18;
    [Tooltip("Number of rows hit together in each column.")]
    [Min(1)] public int tileAttackThickness = 2;
    [Min(0.1f)] public float tileWarningTime = 0.7f;
    [UnityEngine.Serialization.FormerlySerializedAs("tileStepTime")]
    [Min(0.05f)] public float tileImpactTime = 0.25f;
    public Color tileAttackColor = new Color(0.08f, 0.24f, 0.68f, 0.95f);
    public Sprite brokenTraceSprite;
    [Min(0f)] public float traceHoldTime = 2f;
    [Min(0.05f)] public float traceFadeTime = 0.8f;

    [Header("Rewards")]
    public int PointDropNum;

}
