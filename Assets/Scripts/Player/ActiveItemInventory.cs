using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Player), typeof(PlayerMovement))]
public sealed class ActiveItemInventory : MonoBehaviour
{
    public const int SlotCount = 3;

    [SerializeField] private ActiveItemDefinition starterItem;
    [SerializeField] private ActiveItemDefinition[] rareDrops;
    [SerializeField, Range(0f, 1f)] private float dropChance = 0.015f;

    private readonly List<ActiveItemDefinition> owned = new();
    private readonly ActiveItemDefinition[] equipped = new ActiveItemDefinition[SlotCount];
    private readonly Dictionary<ActiveItemDefinition, (float End, float Duration)> cooldowns = new();
    private readonly HashSet<Enemy> nearbyEnemies = new();
    private readonly List<Collider2D> hits = new();
    private Player player;
    private PlayerMovement movement;
    private CodeController codeController;
    private AudioSource audioSource;
    private LineRenderer blinkLine;
    private Coroutine blinkLineFade;

    public IReadOnlyList<ActiveItemDefinition> Owned => owned;
    public bool HasAcquired(ActiveItemDefinition item) => owned.Contains(item);
    public event Action Changed;

    private void Awake()
    {
        player = GetComponent<Player>();
        movement = GetComponent<PlayerMovement>();
        codeController = GetComponent<CodeController>();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        if (starterItem != null)
        {
            owned.Add(starterItem);
            equipped[0] = starterItem;
        }
    }

    private void OnEnable() => Enemy.OnEnemyDeath += TryAwardDrop;
    private void OnDisable()
    {
        Enemy.OnEnemyDeath -= TryAwardDrop;
        if (blinkLineFade != null)
        {
            StopCoroutine(blinkLineFade);
            blinkLineFade = null;
        }
        if (blinkLine != null)
            blinkLine.enabled = false;
    }

    public ActiveItemDefinition Equipped(int slot) => equipped[slot];

    public float Remaining(int slot) => Remaining(slot, out _);

    public float Remaining(int slot, out float fraction)
    {
        ActiveItemDefinition item = equipped[slot];
        fraction = 0f;
        if (item == null || !cooldowns.TryGetValue(item, out var cooldown))
            return 0f;

        float remaining = Mathf.Max(0f, cooldown.End - Time.time);
        fraction = Mathf.Clamp01(remaining / cooldown.Duration);
        return remaining;
    }

    public bool TryEquip(int slot, ActiveItemDefinition item)
    {
        if ((uint)slot >= SlotCount || WaveManager.IsBattleActive || player.CurrentHealth <= 0f ||
            (item != null && !owned.Contains(item)))
            return false;

        if (item != null)
        {
            int previous = Array.IndexOf(equipped, item);
            if (previous >= 0)
                equipped[previous] = equipped[slot];
        }

        equipped[slot] = item;
        Changed?.Invoke();
        return true;
    }

    public bool TryUse(int slot, Vector2 aim)
    {
        if ((uint)slot >= SlotCount || !WaveManager.IsBattleActive ||
            Time.timeScale <= 0f || player.CurrentHealth <= 0f || Remaining(slot) > 0f)
            return false;

        ActiveItemDefinition item = equipped[slot];
        if (item == null)
            return false;
        if (player.CurrentStamina < item.staminaCost)
            return false;

        Vector3 origin = transform.position;
        switch (item.effect)
        {
            case ActiveItemEffect.Shockwave:
                PulseEnemies(origin, item);
                break;
            case ActiveItemEffect.Blink:
                if (!movement.TryBlink(aim.normalized * item.range, out Vector2 start, out Vector2 destination))
                    return false;
                origin = new Vector3(start.x, start.y, origin.z);
                Vector3 arrival = new Vector3(destination.x, destination.y, origin.z);
                ShowBlinkLine(item.blinkLineMaterial, origin, arrival);
                SpawnEffect(item.arrivalEffectPrefab, arrival);
                break;
            case ActiveItemEffect.Recovery:
                float amount = GetStat(item, BlockType.HEAL);
                if (amount <= 0f || player.CurrentHealth >= player.MaxHealth)
                    return false;
                StartCoroutine(Recover(amount));
                break;
        }

        if (!player.TrySpendStamina(item.staminaCost))
            return false;
        float duration = GetStat(item, BlockType.CD);
        cooldowns[item] = (Time.time + duration, duration);
        SpawnEffect(item.useEffectPrefab, origin);
        if (item.sound != null)
            audioSource.PlayOneShot(item.sound, 0.55f * GameAudioSettings.Effects);
        return true;
    }

    public static float GetBaseStat(ActiveItemDefinition item, BlockType stat)
    {
        return stat switch
        {
            BlockType.CD => item.cooldown,
            BlockType.IDMG => item.damage,
            BlockType.HEAL => item.healing,
            _ => 0f,
        };
    }

    public float GetStat(ActiveItemDefinition item, BlockType stat)
    {
        if (!item.Supports(stat))
            return 0f;

        float baseValue = GetBaseStat(item, stat);
        float value = baseValue;
        CodeEditor editor = codeController != null ? codeController.Editor : null;
        if (editor != null && editor.IsReady)
        {
            foreach (CodeChain chain in editor.Chains)
            {
                if (!CodeValidator.IsValidItemChain(chain.nodes) || chain.nodes[1].blockType != stat)
                    continue;
                float result = CodeChainEvaluator.CalculateValue(value, chain, 2, stat);
                if (!float.IsNaN(result) && !float.IsInfinity(result))
                    value = result;
            }
        }

        float minimum = stat == BlockType.CD ? Mathf.Max(0.1f, item.minimumCooldown) : 0f;
        return Mathf.Max(minimum, value);
    }

    private void TryAwardDrop(Enemy enemy, DeathType deathType)
    {
        if (deathType == DeathType.SelfDestruct || player.CurrentHealth <= 0f ||
            !WaveManager.IsBattleActive || rareDrops == null || UnityEngine.Random.value >= dropChance)
            return;

        ActiveItemDefinition reward = RollUnownedDrop();
        if (TryAcquire(reward))
            SpawnEffect(reward.acquisitionEffectPrefab, enemy.transform.position);
    }

    public ActiveItemDefinition RollUnownedDrop()
    {
        int candidates = 0;
        ActiveItemDefinition reward = null;
        if (rareDrops == null) return null;
        foreach (ActiveItemDefinition item in rareDrops)
            if (item != null && !owned.Contains(item) && UnityEngine.Random.Range(0, ++candidates) == 0)
                reward = item;

        return reward;
    }

    public bool TryAcquire(ActiveItemDefinition item)
    {
        if (item == null || owned.Contains(item)) return false;
        owned.Add(item);
        Changed?.Invoke();
        return true;
    }

    private void PulseEnemies(Vector2 origin, ActiveItemDefinition item)
    {
        var filter = new ContactFilter2D { useTriggers = true };
        Physics2D.OverlapCircle(origin, item.range, filter, hits);
        nearbyEnemies.Clear();
        float damage = GetStat(item, BlockType.IDMG);
        foreach (Collider2D hit in hits)
        {
            Enemy enemy = hit.GetComponentInParent<Enemy>();
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.CurrentHealth <= 0f ||
                !nearbyEnemies.Add(enemy))
                continue;

            Vector2 direction = (Vector2)enemy.transform.position - origin;
            if (direction.sqrMagnitude < 0.001f)
                direction = Vector2.up;
            if (damage > 0f)
                enemy.TakeDamage(damage, Vector2.zero);
            enemy.ApplyItemKnockback(direction, item.knockback);
        }
    }

    private IEnumerator Recover(float amount)
    {
        var interval = new WaitForSeconds(0.5f);
        for (int tick = 0; tick < 6; tick++)
        {
            yield return interval;
            if (player.CurrentHealth <= 0f)
                yield break;
            player.HealAmount(amount / 6f);
        }
    }

    private void ShowBlinkLine(Material material, Vector3 start, Vector3 destination)
    {
        if (material == null) return;

        if (blinkLine == null)
        {
            var lineObject = new GameObject("Blink Line");
            lineObject.transform.SetParent(transform, false);
            blinkLine = lineObject.AddComponent<LineRenderer>();
            blinkLine.useWorldSpace = true;
            blinkLine.positionCount = 2;
            blinkLine.sortingOrder = 9;
            blinkLine.numCapVertices = 4;
        }

        if (blinkLineFade != null) StopCoroutine(blinkLineFade);
        blinkLine.sharedMaterial = material;
        blinkLine.SetPosition(0, start);
        blinkLine.SetPosition(1, destination);
        blinkLine.enabled = true;
        blinkLineFade = StartCoroutine(FadeBlinkLine());
    }

    private IEnumerator FadeBlinkLine()
    {
        const float duration = 0.18f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float opacity = 1f - elapsed / duration;
            blinkLine.startColor = new Color(0.35f, 0.8f, 1f, 0.65f * opacity);
            blinkLine.endColor = new Color(0.75f, 0.95f, 1f, opacity);
            blinkLine.startWidth = 0.08f * opacity;
            blinkLine.endWidth = 0.15f * opacity;
            yield return null;
        }

        blinkLine.enabled = false;
        blinkLineFade = null;
    }

    private static void SpawnEffect(GameObject prefab, Vector3 position)
    {
        if (prefab != null)
            Instantiate(prefab, position, prefab.transform.rotation);
    }
}
