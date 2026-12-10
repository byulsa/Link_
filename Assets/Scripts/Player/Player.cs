using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Player : MonoBehaviour, IDamageable
{
    [Header("References")]
    [SerializeField]
    private Entity entity;

    [SerializeField]
    private CodeController codeController;

    [SerializeField]
    private CodeDropManager codeDropManager;

    [Header("Health")]
    [SerializeField]
    private float maxHealth = 100f;

    [SerializeField, Min(0f)] private float armor;

    [Header("Stamina")]
    [SerializeField, Min(1f)] private float maxStamina = 100f;
    [SerializeField, Min(0f)] private float staminaRecoveryPerSecond = 18f;
    [SerializeField, Min(0f)] private float staminaRecoveryDelay = 0.8f;

    private float currentHealth;
    private float currentStamina;
    private float staminaRecoveryAt;
    private int whiteNoiseStacks;
    private float baseMaxHealth;
    private float baseMoveSpeed;
    private PlayerDash dash;
    private PlayerMovement movement;
    private PassiveEffectManager passiveEffects;
    private bool started;
    private Coroutine acidCoroutine;
    private int acidDamageRemaining;
    public event Action<float> OnDamaged;
    public event Action<float, float> OnStaminaChanged;

    public float MaxHealth => maxHealth * (1f - Mathf.Min(50, whiteNoiseStacks) * 0.01f);
    public float BaseMaxHealth => maxHealth;
    public float CurrentHealth => currentHealth;
    public float MaxStamina => maxStamina;
    public float CurrentStamina => currentStamina;
    public int WhiteNoiseStacks => whiteNoiseStacks;
    public int KillCount { get; private set; }
    public bool IsSlowed => currentHealth > 0f && movement != null && movement.IsSlowed;
    public bool IsAcidPoisoned => acidDamageRemaining > 0;
    public Collider2D BodyCollider { get; private set; }

    private void Awake()
    {
        BodyCollider = GetComponent<Collider2D>();
        if (entity == null)
        {
            entity = GetComponent<Entity>();
        }

        if (codeController == null)
        {
            codeController = GetComponent<CodeController>();
        }

        dash = GetComponent<PlayerDash>();
        movement = GetComponent<PlayerMovement>();
        maxHealth = Mathf.Max(1f, CombatStat.Round(maxHealth));
        baseMaxHealth = maxHealth;
        baseMoveSpeed = movement != null ? movement.Speed : 0f;
        currentHealth = maxHealth;
        currentStamina = maxStamina;
        if (!TryGetComponent<PlayerPistol>(out _) && !TryGetComponent<PlayerMeleeAttack>(out _))
            gameObject.AddComponent<PlayerMeleeAttack>();
    }

    private void Start()
    {
        started = true;
        BindPassives();
        RefreshStatsFromCode();
    }

    private void BindPassives()
    {
        if (passiveEffects != null) passiveEffects.OnPassivesChanged -= RefreshStatsFromCode;
        passiveEffects = PassiveEffectManager.Instance;
        if (passiveEffects != null) passiveEffects.OnPassivesChanged += RefreshStatsFromCode;
    }

    public void RefreshStatsFromCode()
    {
        CodeEditor editor = codeController != null ? codeController.Editor : null;
        if (editor != null && editor.IsReady) HandleCodeRefreshed(editor.Chains);
    }

    private void HandleCodeRefreshed(IReadOnlyList<CodeChain> chains)
    {
        CodeEditor editor = codeController != null ? codeController.Editor : null;
        if (editor == null || !ReferenceEquals(chains, editor.Chains)) return;
        float health = baseMaxHealth;
        float speed = baseMoveSpeed;
        foreach (CodeChain chain in chains)
        {
            if (chain == null || !CodeValidator.IsValidPlayerStatChain(chain.nodes)) continue;
            CodeNode actions = chain.nodes[1];
            int count = actions.blockType == BlockType.PARENTHESIS_BUNDLE ? actions.groupTargets.Count : 1;
            for (int i = 0; i < count; i++)
            {
                BlockType action = actions.blockType == BlockType.PARENTHESIS_BUNDLE ? actions.groupTargets[i] : actions.blockType;
                if (action == BlockType.HP) health = CodeChainEvaluator.CalculateValue(health, chain, 2);
                else if (action == BlockType.SPD) speed = CodeChainEvaluator.CalculateValue(speed, chain, 2);
            }
        }
        // Keep the health ratio so repeatedly editing/reapplying code cannot heal or resurrect the player.
        float ratio = maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 1f;
        maxHealth = float.IsNaN(health) || float.IsInfinity(health) ? baseMaxHealth : Mathf.Max(1f, CombatStat.Round(health));
        currentHealth = ratio > 0f ? Mathf.Max(1f, CombatStat.Round(maxHealth * ratio)) : 0f;
        if (movement != null) movement.SetCodeSpeed(float.IsNaN(speed) || float.IsInfinity(speed) ? baseMoveSpeed : speed);
    }

    private void OnEnable()
    {
        currentHealth = maxHealth;
        currentStamina = maxStamina;
        whiteNoiseStacks = 0;

        Debug.Log("[Player] OnEnemyDeath 구독");
        Enemy.OnEnemyDeath += HandleEnemyDeath;
        WaveManager.WaveStarted += HealForWave;
        CodeEditor.OnCodeRefreshed += HandleCodeRefreshed;
        if (started) { BindPassives(); RefreshStatsFromCode(); }
    }

    private void OnDisable()
    {
        ClearAcid();
        Enemy.OnEnemyDeath -= HandleEnemyDeath;
        WaveManager.WaveStarted -= HealForWave;
        CodeEditor.OnCodeRefreshed -= HandleCodeRefreshed;
        if (passiveEffects != null) passiveEffects.OnPassivesChanged -= RefreshStatsFromCode;
    }

    private void HealForWave()
    {
        HealFraction(0.25f);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private bool debugInvulnerable;

    private void Update()
    {
        if (currentHealth <= 0f || Time.timeScale == 0f)
            return;

        if (Input.GetKeyDown(KeyCode.F1))
            HealFraction(1f);
        if (Input.GetKeyDown(KeyCode.F2))
            FindAnyObjectByType<WeaponManager>()?.SummonDebugDrones();
        if (Input.GetKeyDown(KeyCode.F3))
        {
            debugInvulnerable = !debugInvulnerable;
            Debug.Log($"[Debug] Invulnerability: {(debugInvulnerable ? "ON" : "OFF")}", this);
        }
    }

    internal void ResetHealthForBossTest()
    {
        currentHealth = maxHealth;
    }
#endif

    private void LateUpdate() => RecoverStamina();

    public bool TrySpendStamina(float amount)
    {
        amount = Mathf.Max(0f, amount);
        if (currentStamina + 0.001f < amount)
            return false;

        currentStamina = Mathf.Max(0f, currentStamina - amount);
        staminaRecoveryAt = Time.time + staminaRecoveryDelay;
        OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        return true;
    }

    private void RecoverStamina()
    {
        if (currentStamina >= maxStamina || Time.time < staminaRecoveryAt || Time.timeScale <= 0f)
            return;

        currentStamina = Mathf.Min(maxStamina, currentStamina + staminaRecoveryPerSecond * Time.deltaTime);
        OnStaminaChanged?.Invoke(currentStamina, maxStamina);
    }

    public void AddWhiteNoiseStack(int count = 1)
    {
        if (currentHealth <= 0f || count <= 0 || whiteNoiseStacks >= 50)
            return;

        whiteNoiseStacks = Mathf.Min(50, whiteNoiseStacks + count);
        currentHealth = Mathf.Min(currentHealth, MaxHealth);
    }

    public void ClearWhiteNoise()
    {
        // Removing the health cap restores the maximum without free healing.
        whiteNoiseStacks = 0;
    }

    private void HealFraction(float fraction) =>
        HealAmount(CombatStat.Round(MaxHealth * Mathf.Max(0f, fraction)));

    internal void HealAmount(float amount)
    {
        if (currentHealth <= 0f || !(amount > 0f) || float.IsInfinity(amount))
            return;

        float healed = Mathf.Min(MaxHealth - currentHealth, amount);
        if (healed <= 0f)
            return;

        currentHealth += healed;
        ShowHealthChange(healed);
    }

    public void TakeDamage(float damage) => ApplyDamage(damage);

    public void ApplyAcid(int damage)
    {
        if ((dash && dash.Invulnerable) || !isActiveAndEnabled || currentHealth <= 0f || damage <= 0)
            return;

        acidDamageRemaining = Mathf.Max(acidDamageRemaining, damage);
        if (acidCoroutine == null)
            acidCoroutine = StartCoroutine(TickAcid());
    }

    private IEnumerator TickAcid()
    {
        const float tickInterval = 0.2f;
        float elapsed = 0f;
        while (acidDamageRemaining > 0)
        {
            yield return null;
            elapsed += Time.deltaTime;
            while (elapsed >= tickInterval && acidDamageRemaining > 0)
            {
                elapsed -= tickInterval;
                acidDamageRemaining--;
                if (!dash || !dash.Invulnerable) currentHealth -= Mathf.Clamp(currentHealth - 1f, 0f, 1f);
            }
        }

        acidCoroutine = null;
    }

    private void ClearAcid()
    {
        if (acidCoroutine != null)
            StopCoroutine(acidCoroutine);
        acidCoroutine = null;
        acidDamageRemaining = 0;
    }

    internal float ApplyDamage(float damage, float armorPenetration = 0f, float fixedDamage = 0f)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (debugInvulnerable)
            return 0f;
#endif
        if ((dash && dash.Invulnerable) || currentHealth <= 0f || float.IsNaN(damage))
            return 0f;

        float appliedDamage = Mathf.Min(CombatStat.Round(CombatStat.ResolveDamage(damage, armor, armorPenetration, fixedDamage)), currentHealth);
        if (appliedDamage <= 0f)
            return 0f;
        currentHealth -= appliedDamage;
        currentHealth = Mathf.Max(0f, currentHealth);
        ShowHealthChange(-appliedDamage);

        Debug.Log($"[Player] 피해: {damage} / HP: {currentHealth}/{maxHealth}");

        OnDamaged?.Invoke(appliedDamage);

        if (currentHealth <= 0f)
        {
            Die();
        }
        return appliedDamage;
    }

    private void ShowHealthChange(float amount)
    {
        SpriteRenderer visual = GetComponent<SpriteRenderer>();
        Vector3 position = visual != null
            ? new Vector3(visual.bounds.center.x, visual.bounds.max.y, transform.position.z)
            : transform.position;
        DamageNumberPool.ShowPlayerChange(amount, position, visual);
    }

    private void Die()
    {
        ClearAcid();
        GameplaySfx.Play(GameplaySound.PlayerDeath);
        Debug.Log("[Player] 사망");
        if (!TryGetComponent<PlayerDeathTransition>(out var transition))
            transition = gameObject.AddComponent<PlayerDeathTransition>();
        transition.Play();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        Entity target = other.GetComponent<Entity>();

        if (target == null)
            return;

        if (!target.Is(EntityType.Enemy))
            return;

        Debug.Log($"[Player] Enemy 충돌 감지: {target.name}");

        codeController.ExecuteTouch(target);
    }

    private void HandleEnemyDeath(Enemy enemy, DeathType deathType)
    {
        if (enemy == null || deathType == DeathType.BossSlash)
            return;

        Debug.Log($"[Player] Enemy 사망 감지: {enemy.name} / {deathType}");

        if (deathType == DeathType.Normal)
            codeController.ExecuteDeath(enemy.GetComponent<Entity>());

        if (deathType == DeathType.SelfDestruct && enemy.CurrentHealth > 0f)
            return;

        KillCount++;

        if (passiveEffects != null)
            HealFraction(passiveEffects.GetBonus(PassiveEffectType.KillHeal));

        if (codeDropManager == null)
            Debug.LogError("[Player] CodeDropManager가 설정되지 않아 코드 드롭을 처리하지 못했습니다.", this);
        else
            codeDropManager.TryDrop(enemy.CodeDropTable);
    }
}
