using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Tilemaps;

public sealed class CommanderEnemy : Enemy
{
    private readonly List<Vector3Int> attackCells = new List<Vector3Int>();
    private static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");
    private static readonly int MoveState = Animator.StringToHash("Base Layer.Move");
    private static readonly int ChargeState = Animator.StringToHash("Base Layer.Charge");
    private static readonly int ImpactState = Animator.StringToHash("Base Layer.Impact");

    private Animator animator;
    private int animationState;
    private Tilemap floor;
    private TilemapRenderer floorRenderer;
    private MeshRenderer attackRenderer;
    private Mesh attackMesh;
    private Material attackMaterial;
    private Coroutine attack;
    private float readyAt;

    protected override void OnEnable()
    {
        base.OnEnable();
        animator = GetComponent<Animator>();
        animationState = 0;
        PlayAnimation(IdleState);
        readyAt = Time.time + (Data != null ? Data.attackCooldown : 0f);
        if (floor == null)
        {
            var patterns = FindAnyObjectByType<TilemapWavePatterns>();
            floor = patterns != null ? patterns.Floor : null;
            if (floor != null)
                floor.TryGetComponent(out floorRenderer);
        }
    }

    protected override void Update()
    {
        if (IsDead || IsKnockedBack || attack != null || Data == null || PlayerTarget == null)
            return;

        Vector2 toPlayer = PlayerTransform.position - transform.position;
        if (floor == null || toPlayer.sqrMagnitude > Data.attackRange * Data.attackRange || !FindAttackCells())
        {
            PlayAnimation(MoveState);
            MoveToPlayer();
            return;
        }

        StopMovement();
        PlayAnimation(IdleState);
        if (Time.time >= readyAt)
        {
            FacePlayer();
            attack = StartCoroutine(AttackRow());
        }
    }

    private bool FindAttackCells()
    {
        attackCells.Clear();
        Vector3Int origin = floor.WorldToCell(transform.position);
        Vector3Int target = floor.WorldToCell(PlayerTransform.position);
        int thickness = Mathf.Max(1, Data.tileAttackThickness);
        int rowsBelow = target.y < origin.y ? thickness / 2 : (thickness - 1) / 2;
        int firstRow = origin.y - rowsBelow;
        int endRow = firstRow + thickness;
        if (target.y < firstRow || target.y >= endRow)
            return false;

        BoundsInt bounds = floor.cellBounds;
        int firstColumn = bounds.xMin;
        int endColumn = bounds.xMax;
        if (!Data.tileAttackFullRow)
        {
            bool right = target.x >= origin.x;
            firstColumn = right ? origin.x + 1 : origin.x - Data.tileAttackLength;
            endColumn = right ? origin.x + 1 + Data.tileAttackLength : origin.x;
            firstColumn = Mathf.Max(firstColumn, bounds.xMin);
            endColumn = Mathf.Min(endColumn, bounds.xMax);
        }

        for (int column = firstColumn; column < endColumn; column++)
        {
            for (int row = firstRow; row < endRow; row++)
            {
                var cell = new Vector3Int(column, row, origin.z);
                if (floor.HasTile(cell))
                    attackCells.Add(cell);
            }
        }

        return attackCells.Contains(target);
    }

    private IEnumerator AttackRow()
    {
        Color warningColor = Data.tileAttackColor;
        warningColor.a *= 0.4f;
        ShowAttack(attackCells, warningColor);
        PlayAnimation(ChargeState, 1f / Mathf.Max(0.01f, Data.tileWarningTime));
        yield return new WaitForSeconds(Data.tileWarningTime);

        if (!IsDead && floor != null)
        {
            attackCells.RemoveAll(cell => !floor.HasTile(cell));
            if (attackCells.Count > 0)
                yield return StrikeRow();
        }

        HideAttack();
        readyAt = Time.time + Data.attackCooldown;
        attack = null;
        if (!IsDead)
            PlayAnimation(IdleState);
    }

    private IEnumerator StrikeRow()
    {
        GameplaySfx.Play(GameplaySound.CommanderAttack);
        PlayAnimation(ImpactState, 1f / Mathf.Max(0.01f, Data.tileImpactTime));
        ShowAttack(attackCells, Data.tileAttackColor);
        if (PlayerTarget != null && attackCells.Contains(floor.WorldToCell(PlayerTransform.position)) &&
            PlayerTarget.ApplyDamage(BaseDamage) > 0f && PlayerTarget.CurrentHealth > 0f &&
            PlayerTarget.TryGetComponent(out PlayerMovement movement))
            movement.ApplyCommanderSlow();

        LeaveTrace();
        float elapsed = 0f;
        while (elapsed < Data.tileImpactTime && !IsDead && floor != null)
        {
            float progress = elapsed / Data.tileImpactTime;
            if (attackMaterial != null)
                attackMaterial.SetFloat("_Progress", progress);

            yield return null;
            elapsed += Time.deltaTime;
        }
    }

    private void PlayAnimation(int state, float speed = 1f)
    {
        if (animationState == state)
            return;

        animationState = state;
        if (animator == null || animator.runtimeAnimatorController == null)
            return;
        animator.speed = speed;
        animator.Play(state, 0, 0f);
    }

    private void ShowAttack(ICollection<Vector3Int> cells, Color color)
    {
        if (attackRenderer == null)
        {
            Shader shader = Resources.Load<Shader>("ExpandingHole");
            if (shader == null)
                return;

            var visual = new GameObject("Commander Tile Attack", typeof(MeshFilter), typeof(MeshRenderer));
            visual.transform.SetParent(floor.transform, false);
            attackRenderer = visual.GetComponent<MeshRenderer>();
            if (floorRenderer != null)
            {
                attackRenderer.sortingLayerID = floorRenderer.sortingLayerID;
                attackRenderer.sortingOrder = floorRenderer.sortingOrder + 3;
            }
            attackMesh = new Mesh { name = "Commander Attack Cells" };
            visual.GetComponent<MeshFilter>().sharedMesh = attackMesh;
            attackMaterial = new Material(shader);
            attackRenderer.sharedMaterial = attackMaterial;
        }

        TilemapWavePatterns.BuildImpactMesh(floor, cells, attackMesh);
        attackMaterial.SetColor("_Color", color);
        attackMaterial.SetFloat("_Progress", 0f);
        attackRenderer.enabled = true;
    }

    private void LeaveTrace()
    {
        Sprite sprite = Data.brokenTraceSprite;
        if (sprite == null)
            return;

        Vector3Int min = attackCells[0];
        Vector3Int max = min;
        foreach (Vector3Int cell in attackCells)
        {
            min = Vector3Int.Min(min, cell);
            max = Vector3Int.Max(max, cell);
        }

        Vector3 start = floor.CellToLocal(min);
        Vector3 end = floor.CellToLocal(max + Vector3Int.right + Vector3Int.up);
        Vector3 size = end - start;
        var trace = new GameObject("Broken Trace Tile", typeof(SpriteRenderer));
        trace.transform.SetParent(floor.transform, false);
        trace.transform.localScale = new Vector3(
            Mathf.Abs(size.x) / sprite.bounds.size.x, Mathf.Abs(size.y) / sprite.bounds.size.y, 1f);
        trace.transform.localPosition = (start + end) * 0.5f -
            Vector3.Scale(sprite.bounds.center, trace.transform.localScale);

        SpriteRenderer renderer = trace.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        if (floorRenderer != null)
        {
            renderer.sharedMaterial = floorRenderer.sharedMaterial;
            renderer.sortingLayerID = floorRenderer.sortingLayerID;
            renderer.sortingOrder = floorRenderer.sortingOrder + 1;
        }

        renderer.DOFade(0f, Data.traceFadeTime)
            .SetDelay(Data.traceHoldTime)
            .SetLink(trace)
            .OnComplete(() => Destroy(trace));
    }

    private void HideAttack()
    {
        if (attackRenderer != null)
            attackRenderer.enabled = false;
    }

    protected override void OnDisable()
    {
        CancelAttack();
        base.OnDisable();
    }

    protected override void Die(DeathType deathType = DeathType.Normal)
    {
        CancelAttack();
        base.Die(deathType);
    }

    private void CancelAttack()
    {
        if (attack != null)
            StopCoroutine(attack);
        attack = null;
        HideAttack();
    }

    protected override void InterruptAttackWindup()
    {
        if (attack == null || animationState != ChargeState)
            return;

        CancelAttack();
        readyAt = Time.time + Data.attackCooldown;
        PlayAnimation(IdleState);
    }

    private void OnDestroy()
    {
        if (attackRenderer != null)
            Destroy(attackRenderer.gameObject);
        if (attackMesh != null)
            Destroy(attackMesh);
        if (attackMaterial != null)
            Destroy(attackMaterial);
    }
}
