using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
[RequireComponent(typeof(Player))]
public sealed class PlayerMeleeAttack : MonoBehaviour
{
    [SerializeField, Min(1f)] private float damage = 10f;
    [SerializeField, Min(0.1f)] private float range = 2.3f;
    [SerializeField, Range(1f, 180f)] private float swingAngle = 100f;
    [SerializeField, Min(0.05f)] private float attackCooldown = 0.35f;
    [SerializeField, Min(0f)] private float knockbackForce = 4f;

    private const float SlashDuration = 0.16f;
    private const int SlashSegments = 12;
    private readonly List<Collider2D> overlaps = new();
    private readonly HashSet<Enemy> hitEnemies = new();
    private Player player;
    private Camera worldCamera;
    private LineRenderer slash;
    private Material slashMaterial;
    private float nextAttackTime;
    private float slashEndTime;

    private void Awake() => player = GetComponent<Player>();

    private void Update()
    {
        if (slash != null && slash.enabled)
        {
            float remaining = Mathf.Clamp01((slashEndTime - Time.time) / SlashDuration);
            slash.widthMultiplier = 0.16f * remaining;
            slash.enabled = remaining > 0f && WaveManager.IsBattleActive;
        }

        if (!Input.GetMouseButtonDown(0) || !WaveManager.IsBattleActive || player.CurrentHealth <= 0f ||
            Time.timeScale == 0f || Time.time < nextAttackTime || ActiveItemInventoryUI.InventoryHasFocus ||
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
            return;

        if (worldCamera == null)
            worldCamera = Camera.main;
        if (worldCamera == null)
            return;

        Vector3 origin = transform.position;
        Ray aimRay = worldCamera.ScreenPointToRay(Input.mousePosition);
        Plane attackPlane = new Plane(Vector3.forward, origin);
        if (!attackPlane.Raycast(aimRay, out float distance))
            return;

        Vector2 aim = aimRay.GetPoint(distance) - origin;
        if (aim.sqrMagnitude < 0.001f)
            return;

        nextAttackTime = Time.time + attackCooldown;
        Swing(origin, aim.normalized);
    }

    private void Swing(Vector3 origin, Vector2 direction)
    {
        ShowSlash(origin, direction);
        hitEnemies.Clear();
        Physics2D.OverlapCircle(origin, range, ContactFilter2D.noFilter, overlaps);
        float minDot = Mathf.Cos(swingAngle * 0.5f * Mathf.Deg2Rad);

        foreach (Collider2D overlap in overlaps)
        {
            Enemy enemy = overlap.GetComponentInParent<Enemy>();
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.CurrentHealth <= 0f)
                continue;

            Vector2 offset = overlap.ClosestPoint(origin) - (Vector2)origin;
            if (offset.sqrMagnitude > 0.001f && Vector2.Dot(direction, offset.normalized) < minDot)
                continue;
            if (hitEnemies.Add(enemy))
            {
                Vector2 push = enemy.transform.position - origin;
                enemy.TakePlayerMeleeHit(damage, push.sqrMagnitude > 0.001f ? push : direction, knockbackForce);
            }
        }
    }

    private void ShowSlash(Vector3 origin, Vector2 direction)
    {
        if (slash == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
                return;

            slashMaterial = new Material(shader);
            GameObject effect = new GameObject("Player Melee Slash");
            effect.transform.SetParent(transform, false);
            slash = effect.AddComponent<LineRenderer>();
            slash.sharedMaterial = slashMaterial;
            slash.useWorldSpace = true;
            slash.positionCount = SlashSegments + 1;
            slash.sortingOrder = 16;
            slash.startColor = slash.endColor = new Color32(185, 233, 255, 230);
        }

        float startAngle = Mathf.Atan2(direction.y, direction.x) - swingAngle * 0.5f * Mathf.Deg2Rad;
        for (int i = 0; i <= SlashSegments; i++)
        {
            float angle = startAngle + swingAngle * Mathf.Deg2Rad * i / SlashSegments;
            slash.SetPosition(i, origin + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * range);
        }

        slash.widthMultiplier = 0.16f;
        slashEndTime = Time.time + SlashDuration;
        slash.enabled = true;
    }

    private void OnDisable()
    {
        if (slash != null)
            slash.enabled = false;
    }

    private void OnDestroy()
    {
        if (slashMaterial != null)
            Destroy(slashMaterial);
    }
}
