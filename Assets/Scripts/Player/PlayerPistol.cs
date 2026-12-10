using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class PlayerPistol : MonoBehaviour
{
    [SerializeField] private Player player;
    [SerializeField] private SpriteRenderer gun;
    [SerializeField] private SpriteRenderer reticle;
    [SerializeField] private TMP_Text readout;
    [SerializeField] private CodePanel panel;
    [SerializeField] private WeaponManager drones;
    [SerializeField, Min(1)] private float damage = 12f;
    [SerializeField, Min(1)] private float range = 32f;
    [SerializeField, Min(0.05f)] private float shotInterval = 0.22f;
    [SerializeField, Min(1)] private int magazine = 8;
    [SerializeField, Min(0.1f)] private float reloadSeconds = 1f;
    [SerializeField, Min(0f)] private float armorPenetration;
    [SerializeField, Min(0f)] private float fixedDamage;
    [SerializeField, Min(0f)] private float penetration = 1f;
    [SerializeField, Range(0f, 45f)] private float recoilDegrees = 1.5f;

    private readonly HashSet<Enemy> struck = new();
    private LineRenderer tracer;
    private float hideTracerAt;
    private readonly List<RaycastHit2D> hits = new();
    private int rounds;
    private float readyAt, reloadAt, shotDamage;
    private Camera worldCamera;
    private bool cursorHidden;
    [SerializeField] private Canvas combatHud;
    private Material tracerMaterial;
    private void Awake()
    {
        rounds = magazine;
        shotDamage = damage;
        worldCamera = Camera.main;
        tracerMaterial = new Material(Shader.Find("Sprites/Default"));
        tracer = gun.gameObject.AddComponent<LineRenderer>();
        tracer.useWorldSpace = true;
        tracer.sharedMaterial = tracerMaterial;
        tracer.positionCount = 2;
        tracer.widthMultiplier = 0.045f;
        tracer.sortingOrder = gun.sortingOrder + 1;
        tracer.startColor = Color.white;
        tracer.endColor = new Color(0.4f, 0.93f, 1f, 0.3f);
        tracer.enabled = false;
    }
    private void Start()
    {
        var controller = player.GetComponent<CodeController>();
        if (controller && controller.Editor && controller.Editor.IsReady)
            ApplyCode(controller.Editor.Chains);
    }

    private void OnEnable() => CodeEditor.OnCodeRefreshed += ApplyCode;
    private void OnDisable()
    {
        CodeEditor.OnCodeRefreshed -= ApplyCode;
        SetAimCursor(false);
        if (reticle) reticle.enabled = false;
        if (tracer) tracer.enabled = false;
    }
    private void OnDestroy() { if (tracerMaterial) Destroy(tracerMaterial); }
    private void ApplyCode(IReadOnlyList<CodeChain> chains)
    {
        shotDamage = damage;
        foreach (CodeChain chain in chains)
        {
            if (!CodeChainEvaluator.TryGetWeaponActions(chain, out CodeNode actions) ||
                chain.FirstBlock?.Definition?.targetWeapon != null) continue;
            for (int i = 0; i < CodeChainEvaluator.GetWeaponActionCount(actions); i++)
                if (CodeChainEvaluator.GetWeaponAction(actions, i) == BlockType.DMG)
                    shotDamage = Mathf.Max(1f, CodeChainEvaluator.CalculateValue(shotDamage, chain, 2, BlockType.DMG));
        }
    }
    private void SetAimCursor(bool aiming)
    {
        if (aiming == cursorHidden) return;
        Cursor.visible = !aiming;
        cursorHidden = aiming;
    }

    private void LateUpdate()
    {
        if (!worldCamera) worldCamera = Camera.main;
        bool combat = worldCamera && WaveManager.IsBattleActive && player.CurrentHealth > 0 &&
            Time.timeScale > 0 && !ActiveItemInventoryUI.InventoryHasFocus && !panel.IsVisible;
        combatHud.enabled = !panel.IsVisible && !ActiveItemInventoryUI.InventoryHasFocus && WaveManager.IsBattleActive;
        SetAimCursor(combat && Application.isFocused);
        reticle.enabled = combat;
        tracer.enabled = combat && Time.time < hideTracerAt;
        if (reloadAt > 0 && Time.time >= reloadAt) { rounds = magazine; reloadAt = 0; }
        readout.SetText(reloadAt > 0 ? "PISTOL   RELOADING" : "PISTOL   {0} / {1}", rounds, magazine);
        if (!combat) return;
        Ray ray = worldCamera.ScreenPointToRay(Input.mousePosition);
        if (!new Plane(Vector3.forward, transform.position).Raycast(ray, out float t)) return;
        Vector3 aim = ray.GetPoint(t);
        reticle.transform.position = aim;
        Vector2 dir = (aim - transform.position).normalized;
        if (dir.sqrMagnitude < 0.5f) return;
        gun.transform.position = transform.position + (Vector3)dir * 0.46f;
        gun.transform.right = dir;
        gun.flipY = dir.x < 0;
        if (reloadAt > 0) return;
        if (Input.GetKeyDown(KeyCode.R) && rounds < magazine) { reloadAt = Time.time + reloadSeconds; return; }
        if (!Input.GetMouseButtonDown(0) || Time.time < readyAt ||
            (EventSystem.current && EventSystem.current.IsPointerOverGameObject())) return;
        Fire(dir);
    }
    private void Fire(Vector2 direction)
    {
        rounds--;
        readyAt = Time.time + shotInterval;
        if (rounds == 0) reloadAt = Time.time + reloadSeconds;
        direction = Quaternion.Euler(0f, 0f, Random.Range(-recoilDegrees, recoilDegrees)) * direction;
        Vector2 origin = transform.position;
        Vector2 end = origin + direction * range;
        float remainingPenetration = penetration;
        struck.Clear();
        Physics2D.Raycast(origin, direction, ContactFilter2D.noFilter, hits, range);
        foreach (RaycastHit2D hit in hits)
        {
            Enemy enemy = hit.collider.GetComponentInParent<Enemy>();
            if (enemy && enemy.CurrentHealth > 0f)
            {
                if (!struck.Add(enemy)) continue;
                float health = enemy.CurrentHealth;
                float hardness = enemy.Hardness;
                enemy.TakeBulletHit(shotDamage, armorPenetration, fixedDamage, direction);
                if (drones && enemy && enemy.isActiveAndEnabled && enemy.CurrentHealth < health)
                    drones.ActivateAssist(enemy);
                if (remainingPenetration >= hardness)
                {
                    remainingPenetration -= hardness;
                    continue;
                }
            }
            else if (!hit.collider.GetComponentInParent<WaveCover>()) continue;
            end = hit.point;
            break;
        }
        tracer.SetPosition(0, gun.transform.position);
        tracer.SetPosition(1, end);
        tracer.enabled = true;
        hideTracerAt = Time.time + 0.055f;
        GameplaySfx.Play(GameplaySound.ProjectileAttack);
    }
}
