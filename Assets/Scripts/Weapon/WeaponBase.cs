using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

public class WeaponBase : MonoBehaviour
{
    [Header("Weapon")]
    [SerializeField]
    private WeaponDefinition definition;

    [Header("Owner")]
    [SerializeField]
    private Transform ownerTransform;

    private float currentRotationSpeed;
    private Tween rotationTween;
    private float rotatedAngleSinceResonance;
    private bool isDecelerating;
    private bool isAccelerating;
    private float rotationAccelerationDuration;
    private Ease rotationAccelerationEase;
    private float rotationDecelerationDuration;
    private Ease rotationDecelerationEase;
    private float decelerationDistanceMultiplier;

    private float damage;
    private int upgradeDamageBonus;
    private float distance;
    private float rotationSpeed;
    private float size;

    private float currentAngle;
    private WeaponBase orbitLeader;
    private float orbitAngleOffset;
    private BlockType? orbitModifier;

    public WeaponDefinition Definition => definition;
    public float Damage => ClampDamage(
        damage + upgradeDamageBonus
        + (PassiveEffectManager.Instance != null
            ? PassiveEffectManager.Instance.GetWeaponDamageBonus(definition)
            : 0f));

    public static float ClampDamage(float value) => value >= 1f ? CombatStat.Round(value) : 1f;
    internal void UpgradeDamage() => upgradeDamageBonus++;
    internal float GetCodeHitDamage(float codeDamage) => ClampDamage(codeDamage + upgradeDamageBonus);
    public float Distance => distance;
    public float RotationSpeed => rotationSpeed;
    public float Size => size;
    public bool IsContinuousCut =>
        definition != null && definition.specialEffect == WeaponSpecialEffect.ContinuousCut;
    public float ContinuousCutInterval =>
        definition != null ? Mathf.Max(0.01f, definition.continuousCutInterval) : 0.25f;

    private Collider2D assistCollider;
    private float assistEnds;
    internal bool IsFollowUp => definition && definition.specialEffect == WeaponSpecialEffect.FollowUpShot;
    private int escortIndex;
    private LineRenderer shotLine;
    private float hideShotAt;
    internal void SetEscortIndex(int index) => escortIndex = index;

    internal void PulseAssist(Enemy target)
    {
        if (IsFollowUp)
        {
            if (!target.isActiveAndEnabled || target.CurrentHealth <= 0f) return;
            shotLine.SetPosition(0, transform.position);
            shotLine.SetPosition(1, target.transform.position);
            shotLine.enabled = true;
            hideShotAt = Time.time + 0.09f;
            var controller = GetComponent<CodeController>();
            var entity = target.GetComponent<Entity>();
            if (!controller || !entity || !controller.ExecuteWeapon(entity))
                target.TakeDamage(Damage);
            return;
        }
        if (!assistCollider) return;
        assistEnds = Time.time + 0.45f;
        assistCollider.enabled = true;
    }

    private void Awake()
    {
        ResetStats();
    }

    private void OnEnable()
    {
        CodeEditor.OnCodeRefreshed += HandleCodeRefreshed;
    }

    private void OnDisable()
    {
        CodeEditor.OnCodeRefreshed -= HandleCodeRefreshed;
    }

    internal void HandleCodeRefreshed(IReadOnlyList<CodeChain> chains)
    {
        ResetStats();
        if (chains == null)
            return;

        foreach (CodeChain chain in chains)
        {
            if (!CodeChainEvaluator.TryGetWeaponActions(chain, out CodeNode actions))
                continue;

            WeaponDefinition scope = chain.FirstBlock?.Definition?.targetWeapon;
            if (scope != null && scope != definition)
                continue;

            orbitModifier = CodeChainEvaluator.GetOrbitModifier(chain) ?? orbitModifier;
            int actionCount = CodeChainEvaluator.GetWeaponActionCount(actions);
            for (int i = 0; i < actionCount; i++)
            {
                BlockType action = CodeChainEvaluator.GetWeaponAction(actions, i);
                if (action == BlockType.DMG)
                    continue;

                float baseValue = CodeChainEvaluator.GetWeaponBaseValue(definition, action);
                float finalValue = CodeChainEvaluator.CalculateValue(baseValue, chain, 2, action);
                SetStat(action, Mathf.Max(0f, finalValue));
            }
        }
    }

    public void Initialize(WeaponDefinition newDefinition, Transform owner, float startAngle = 0f)
    {
        definition = newDefinition;
        ownerTransform = owner;
        if (IsFollowUp || (owner && owner.TryGetComponent<PlayerPistol>(out _)))
        {
            assistCollider = GetComponent<Collider2D>();
            if (assistCollider) assistCollider.enabled = false;
        }
        if (IsFollowUp)
        {
            shotLine = gameObject.AddComponent<LineRenderer>();
            var sprite = GetComponent<SpriteRenderer>();
            shotLine.sharedMaterial = GetComponent<TrailRenderer>().sharedMaterial;
            shotLine.positionCount = 2;
            shotLine.widthMultiplier = 0.075f;
            shotLine.sortingOrder = sprite.sortingOrder + 1;
            shotLine.startColor = Color.cyan;
            shotLine.endColor = Color.white;
            shotLine.enabled = false;
        }
        currentAngle = startAngle;
        ResetStats();
        if (ownerTransform != null)
            UpdateOrbitPosition();
    }

    public void ResetStats()
    {
        if (definition == null)
            return;

        damage = definition.damage;
        distance = definition.distance;
        size = definition.size;
        orbitModifier = null;

        UpdateRotationSpeed(definition.rotationSpeed);

        transform.localScale = Vector3.one * (1f + (size * 0.1f));
    }

    public void SetDefinition(WeaponDefinition newDefinition)
    {
        definition = newDefinition;
        ResetStats();
    }

    public void SetStat(BlockType action, float value)
    {
        switch (action)
        {
            case BlockType.DMG:
                damage = CombatStat.Round(value);
                break;

            case BlockType.SPD:
                UpdateRotationSpeed(value);
                break;

            case BlockType.DST:
                distance = CombatStat.Round(value * 10f) / 10f;
                break;

            case BlockType.SZ:
                size = CombatStat.Round(value * 10f) / 10f;
                transform.localScale = Vector3.one * (1f + (size * 0.1f));
                break;
        }
    }

    internal void FollowOrbit(WeaponBase leader, float angleOffset)
    {
        orbitLeader = leader;
        orbitAngleOffset = angleOffset;
        currentAngle = Mathf.Repeat(leader.currentAngle + angleOffset, 360f);
        if (ownerTransform != null)
            UpdateOrbitPosition();
    }

    private void Update()
    {
        if (IsFollowUp)
        {
            if (shotLine && Time.time >= hideShotAt) shotLine.enabled = false;
            return;
        }
        if (assistCollider && assistCollider.enabled && (Time.time >= assistEnds || !WaveManager.IsBattleActive))
            assistCollider.enabled = false;
        if (ownerTransform == null || orbitLeader != null)
            return;

        float deltaAngle = currentRotationSpeed * Time.deltaTime;
        currentAngle = Mathf.Repeat(currentAngle + deltaAngle, 360f);
        rotatedAngleSinceResonance += Mathf.Abs(deltaAngle);

        float cycleMultiplier = definition != null ? Mathf.Max(0.1f, definition.rotationCycleMultiplier) : 1f;
        float remainingAngle = Mathf.Abs(rotationSpeed) * cycleMultiplier - rotatedAngleSinceResonance;
        if (!isAccelerating
            && !isDecelerating
            && !Mathf.Approximately(rotationSpeed, 0f)
            && remainingAngle <= GetDecelerationAngle())
        {
            DecelerateForResonance();
        }
    }

    private void LateUpdate()
    {
        if (ownerTransform == null)
            return;

        if (orbitLeader != null)
            currentAngle = Mathf.Repeat(orbitLeader.currentAngle + orbitAngleOffset, 360f);

        UpdateOrbitPosition();
    }

    private void UpdateOrbitPosition()
    {
        if (IsFollowUp)
        {
            float side = escortIndex % 2 == 0 ? 1f : -1f;
            transform.position = ownerTransform.position + new Vector3(side * Mathf.Max(0.5f, distance), 0.5f + escortIndex / 2 * 0.6f);
            return;
        }
        float radian = currentAngle * Mathf.Deg2Rad;
        Vector2 orbit = orbitModifier switch
        {
            BlockType.SIN => new Vector2(Mathf.Sin(radian), 0.55f * Mathf.Sin(2f * radian)),
            BlockType.COS => new Vector2(Mathf.Cos(radian), 0.55f * Mathf.Sin(radian)),
            _ => new Vector2(Mathf.Cos(radian), Mathf.Sin(radian))
        };
        Vector3 offset = (Vector3)(orbit * distance);

        transform.position = ownerTransform.position + offset;
    }
    private void UpdateRotationSpeed(float targetSpeed)
    {
        rotationTween?.Kill();

        targetSpeed = CombatStat.Round(targetSpeed);
        rotationSpeed = targetSpeed;
        rotatedAngleSinceResonance = 0f;
        isDecelerating = false;
        isAccelerating = false;
        rotationAccelerationDuration = definition != null
            ? definition.rotationAccelerationDuration
            : 0.4f;
        rotationAccelerationEase = definition != null
            ? definition.rotationAccelerationEase
            : Ease.OutCubic;
        rotationDecelerationDuration = definition != null
            ? definition.rotationDecelerationDuration
            : 0.4f;
        rotationDecelerationEase = definition != null
            ? definition.rotationDecelerationEase
            : Ease.OutCubic;
        decelerationDistanceMultiplier = CalculateDecelerationDistanceMultiplier(rotationDecelerationEase);

        if (rotationAccelerationDuration <= 0f || Mathf.Approximately(targetSpeed, 0f))
        {
            currentRotationSpeed = targetSpeed;
            return;
        }

        isAccelerating = true;
        StartRotationTween(
            targetSpeed,
            rotationAccelerationDuration,
            rotationAccelerationEase,
            () => isAccelerating = false
        );
    }

    private void DecelerateForResonance()
    {
        isDecelerating = true;
        rotationTween?.Kill();

        if (rotationDecelerationDuration <= 0f)
        {
            CompleteResonanceDeceleration();
            return;
        }

        StartRotationTween(
            0f,
            rotationDecelerationDuration,
            rotationDecelerationEase,
            CompleteResonanceDeceleration
        );
    }

    private void CompleteResonanceDeceleration()
    {
        currentRotationSpeed = 0f;
        rotatedAngleSinceResonance = 0f;
        isDecelerating = false;

        if (rotationAccelerationDuration <= 0f)
        {
            currentRotationSpeed = rotationSpeed;
            return;
        }

        isAccelerating = true;
        StartRotationTween(
            rotationSpeed,
            rotationAccelerationDuration,
            rotationAccelerationEase,
            () => isAccelerating = false
        );
    }

    private float GetDecelerationAngle()
    {
        return Mathf.Abs(currentRotationSpeed)
            * rotationDecelerationDuration
            * decelerationDistanceMultiplier;
    }

    private static float CalculateDecelerationDistanceMultiplier(Ease ease)
    {
        const int steps = 32;
        float remainingSpeedFractionSum = 0f;
        for (int i = 0; i <= steps; i++)
        {
            float t = (float)i / steps;
            float eased = DOVirtual.EasedValue(0f, 1f, t, ease);
            float weight = i == 0 || i == steps ? 0.5f : 1f;
            remainingSpeedFractionSum += (1f - eased) * weight;
        }

        return remainingSpeedFractionSum / steps;
    }

    private void StartRotationTween(float targetSpeed, float duration, Ease ease, TweenCallback onComplete = null)
    {
        rotationTween?.Kill();
        rotationTween = DOTween.To(
            () => currentRotationSpeed,
            value => currentRotationSpeed = value,
            targetSpeed,
            duration
        ).SetEase(ease)
         .SetLink(gameObject, LinkBehaviour.KillOnDestroy);

        if (onComplete != null)
            rotationTween.OnComplete(onComplete);
    }

    public void Hit(Entity target, bool applyBaseDamage = true)
    {
        if (target == null || !target.Is(EntityType.Enemy))
            return;

        Enemy enemy = target.GetComponent<Enemy>();
        if (enemy == null)
            enemy = target.GetComponentInParent<Enemy>();

        if (enemy == null)
            return;

        if (applyBaseDamage)
            enemy.TakeDamage(Damage);

        if (definition == null)
            return;

        switch (definition.specialEffect)
        {
            case WeaponSpecialEffect.Shockwave:
                ApplyShockwave(enemy);
                break;
            case WeaponSpecialEffect.Bleed:
                enemy.ApplyBleed(definition.bleedMaxHealthFraction, definition.bleedDurationSeconds);
                break;
        }
    }

    public bool TryBlockProjectile(Projectile projectile)
    {
        if (projectile == null
            || definition == null
            || definition.specialEffect != WeaponSpecialEffect.ProjectileDefense)
        {
            return false;
        }

        projectile.Block();
        return true;
    }

    private void ApplyShockwave(Enemy primaryTarget)
    {
        float radius = Mathf.Max(0f, definition.shockwaveRadius);
        if (radius <= 0f)
            return;

        HashSet<Enemy> damagedEnemies = new() { primaryTarget };
        Collider2D[] hits = Physics2D.OverlapCircleAll(primaryTarget.transform.position, radius);
        float splashDamage = Damage * Mathf.Max(0f, definition.shockwaveDamageMultiplier);

        foreach (Collider2D hit in hits)
        {
            Enemy enemy = hit.GetComponentInParent<Enemy>();
            if (enemy == null || !damagedEnemies.Add(enemy) || enemy.CurrentHealth <= 0f)
                continue;

            enemy.TakeDamage(ClampDamage(splashDamage));
        }
    }
}
