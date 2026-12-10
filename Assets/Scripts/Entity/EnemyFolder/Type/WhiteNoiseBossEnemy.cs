using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Pattern-only white boss. Screen-space telegraphs are built from RawImages at runtime.</summary>
public sealed class WhiteNoiseBossEnemy : MeleeEnemy
{
    private sealed class SlashRouteState
    {
        public Vector2 Start;
        public Vector2 End;
        public Vector2 Previous;
        public RawImage Warning;
        public float Duration;
        public float Elapsed;
        public float AfterimageTimer;
        public bool Started;
        public bool Finished;
        public bool Damaged;
    }

    [SerializeField] private SpriteRenderer visual;

    private readonly List<RawImage> effects = new();
    private readonly List<SpriteRenderer> afterimages = new();
    private Light2D[] bossLights;
    private bool[] bossLightDefaults;
    private Rigidbody2D body;
    private Canvas overlay;
    private Coroutine pattern;
    private float attackTimer;
    private bool untargetableDuringPattern;
    private bool invisibleDash;
    private Material whiteMaterial;

    private BossDefinition Settings => Data as BossDefinition;
    private BossPatternDefinition Pattern => Settings != null ? Settings.pattern : null;
    private float PatternInterval => Pattern != null ? Mathf.Max(0.1f, Pattern.timeBetweenPatterns) : 3f;
    private float Damage => Pattern != null ? Pattern.rapidPathDamage : 22f;
    private float RapidSlashSpeed => Pattern != null ? Pattern.rapidPathSpeed : 160f;
    private float AttackWidth => Pattern != null ? Pattern.rapidPathAttackWidth : 0.8f;
    private int RapidPathCount => Pattern != null
        ? Random.Range(Mathf.Max(10, Pattern.rapidPathMinCount), Mathf.Max(Mathf.Max(10, Pattern.rapidPathMinCount), Pattern.rapidPathMaxCount) + 1)
        : Random.Range(10, 16);
    private float PathGenerationInterval => Pattern != null ? Mathf.Max(0f, Pattern.rapidPathGenerationInterval) : 0.05f;
    private float PathAttackInterval => Pattern != null ? Mathf.Max(0f, Pattern.rapidPathAttackInterval) : 0.035f;
    private float AfterimageInterval => Pattern != null ? Mathf.Max(0.01f, Pattern.rapidPathAfterimageInterval) : 0.015f;
    private float CircularSlashRadius => Pattern != null ? Mathf.Max(0.1f, Pattern.circularSlashRadius) : 3f;
    private float CircularSlashDamage => Pattern != null ? Pattern.circularSlashDamage : 30f;
    private float CircularSlashWarningTime => Pattern != null ? Mathf.Max(0f, Pattern.circularSlashWarningTime) : 0.25f;

    protected override bool UsesWaveStatMultiplier => false;
    protected override bool AllowsMeleeKnockback => pattern == null;

    protected override void ApplyIncomingDamage(float damage, Vector2 hitDirection, bool roundDamage)
    {
        if (untargetableDuringPattern || invisibleDash) return;
        base.ApplyIncomingDamage(damage, hitDirection, roundDamage);
    }

    protected override void Awake()
    {
        base.Awake();
        body = GetComponent<Rigidbody2D>();
        bossLights = GetComponentsInChildren<Light2D>(true);
        bossLightDefaults = new bool[bossLights.Length];
        for (int i = 0; i < bossLights.Length; i++)
            bossLightDefaults[i] = bossLights[i] != null && bossLights[i].enabled;
        CreateOverlay();
        Shader whiteShader = Resources.Load<Shader>("WhiteNoiseBossSprite");
        if (whiteShader == null) whiteShader = Shader.Find("Link/White Noise Sprite");
        if (whiteShader != null)
            whiteMaterial = new Material(whiteShader);
        SetWhiteTheme();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        untargetableDuringPattern = false;
        invisibleDash = false;
        SetDashVisibility(true);
        if (overlay == null) CreateOverlay();
        attackTimer = PatternInterval;
        SetWhiteTheme();
    }

    protected override void Update()
    {
        if (IsDead || PlayerTransform == null) return;
        if (pattern != null) return;

        if (IsKnockedBack)
            return;

        attackTimer -= Time.deltaTime;
        if (attackTimer <= 0f)
        {
            StopMovement();
            pattern = StartCoroutine(RunRapidPathSlash());
            return;
        }

        MoveToPlayer();
    }

    private IEnumerator RunRapidPathSlash()
    {
        yield return RapidPathSlash();
        ClearEffects();
        attackTimer = PatternInterval;
        pattern = null;
    }


    private IEnumerator RapidPathSlash()
    {
        if (Camera.main == null) yield break;
        Camera camera = Camera.main;
        Bounds bounds = camera.OrthographicBounds();
        int count = RapidPathCount;
        var routes = new List<SlashRouteState>(count);
        untargetableDuringPattern = true;
        SetDashVisibility(false);

        // Draw each route quickly across the full map, keeping all earlier routes visible.
        for (int i = 0; i < count; i++)
        {
            Vector2 start;
            Vector2 end;
            switch (i)
            {
                case 0:
                {
                    float y = Random.Range(bounds.min.y, bounds.max.y);
                    start = new Vector2(bounds.min.x, y);
                    end = new Vector2(bounds.max.x, y);
                    break;
                }
                case 1:
                {
                    float x = Random.Range(bounds.min.x, bounds.max.x);
                    start = new Vector2(x, bounds.min.y);
                    end = new Vector2(x, bounds.max.y);
                    break;
                }
                case 2:
                {
                    start = bounds.min;
                    end = bounds.max;
                    break;
                }
                case 3:
                {
                    start = new Vector2(bounds.min.x, bounds.max.y);
                    end = new Vector2(bounds.max.x, bounds.min.y);
                    break;
                }
                default:
                {
                    if (Random.value < 0.5f)
                    {
                        float diagonalY = Random.Range(bounds.min.y, bounds.max.y);
                        start = new Vector2(bounds.min.x, diagonalY);
                        end = new Vector2(bounds.max.x, Random.Range(bounds.min.y, bounds.max.y));
                    }
                    else
                    {
                        float diagonalX = Random.Range(bounds.min.x, bounds.max.x);
                        start = new Vector2(diagonalX, bounds.min.y);
                        end = new Vector2(Random.Range(bounds.min.x, bounds.max.x), bounds.max.y);
                    }
                    break;
                }
            }
            RawImage warning = ShowWorldLine(start, end, AttackWidth * 0.65f, new Color(1f, 1f, 1f, 0.7f));
            routes.Add(new SlashRouteState
            {
                Start = start,
                End = end,
                Previous = start,
                Warning = warning,
                Duration = Mathf.Max(0.05f, Vector2.Distance(start, end) / Mathf.Max(0.1f, RapidSlashSpeed))
            });
            if (PathGenerationInterval > 0f)
                yield return new WaitForSeconds(PathGenerationInterval);
        }

        // Only afterimages move along the routes; the boss remains hidden and stationary.
        yield return SlashRoutesConcurrently(routes);

        if (PlayerTarget != null)
        {
            SetPosition(PlayerTarget.transform.position);
            SetDashVisibility(true);
            SetCollidersEnabled(false);
            ShowCircle(transform.position, CircularSlashRadius, AttackWidth * 0.45f, new Color(1f, 1f, 1f, 0.8f));
            yield return new WaitForSeconds(CircularSlashWarningTime);
            if (PlayerTarget != null && Vector2.Distance(transform.position, PlayerTarget.transform.position) <= CircularSlashRadius)
                ApplyHit(PlayerTarget, CircularSlashDamage);
            ClearEffects();
            SetCollidersEnabled(true);
        }

        SetDashVisibility(true);
        untargetableDuringPattern = false;
        yield return new WaitForSeconds(0.25f);
    }


    private IEnumerator SlashRoutesConcurrently(List<SlashRouteState> routes)
    {
        if (routes.Count == 0)
            yield break;

        bool[] readyToLaunch = new bool[routes.Count];
        StartRoute(routes[0]);
        int nextRouteToLaunch = 1;
        int completedRouteCount = 0;
        float elapsed = 0f;
        int[] justCompleted = new int[routes.Count];
        float secondRouteStartTime = routes.Count > 1
            ? Mathf.Min(PathAttackInterval, routes[0].Duration * 0.5f)
            : float.PositiveInfinity;

        while (completedRouteCount < routes.Count && !IsDead)
        {
            float deltaTime = Time.deltaTime;
            elapsed += deltaTime;
            if (routes.Count > 1 && !routes[1].Started && elapsed >= secondRouteStartTime)
                readyToLaunch[1] = true;

            int completedThisFrame = 0;
            for (int i = 0; i < routes.Count; i++)
            {
                SlashRouteState route = routes[i];
                if (!route.Started || route.Finished) continue;

                route.Elapsed += deltaTime;
                Vector2 current = Vector2.Lerp(route.Start, route.End, Mathf.Clamp01(route.Elapsed / route.Duration));
                route.AfterimageTimer += deltaTime;
                while (route.AfterimageTimer >= AfterimageInterval)
                {
                    route.AfterimageTimer -= AfterimageInterval;
                    SpawnAfterimage(current);
                }

                if (!route.Damaged && PlayerTarget != null &&
                    DistanceToSegment(PlayerTarget.transform.position, route.Previous, current) <= AttackWidth * 0.5f + 0.35f)
                {
                    route.Damaged = true;
                    ApplyHit(PlayerTarget);
                }

                route.Previous = current;
                if (route.Elapsed >= route.Duration)
                {
                    route.Finished = true;
                    justCompleted[completedThisFrame++] = i;
                }
            }

            for (int i = 0; i < completedThisFrame; i++)
            {
                int completedIndex = justCompleted[i];
                completedRouteCount++;
                SlashRouteState completedRoute = routes[completedIndex];
                if (completedRoute.Warning != null)
                    completedRoute.Warning.enabled = false;

                // Route 1 completion releases route 3, route 2 releases route 4, and so on.
                int nextRouteIndex = completedIndex + 2;
                if (nextRouteIndex < routes.Count)
                    readyToLaunch[nextRouteIndex] = true;
            }

            while (nextRouteToLaunch < routes.Count && readyToLaunch[nextRouteToLaunch])
                StartRoute(routes[nextRouteToLaunch++]);

            yield return null;
        }
    }

    private static void StartRoute(SlashRouteState route)
    {
        route.Started = true;
        route.Elapsed = 0f;
        route.AfterimageTimer = 0f;
        route.Previous = route.Start;
    }

    private void SetDashVisibility(bool visible)
    {
        invisibleDash = !visible;
        if (visual != null)
        {
            visual.enabled = true;
            visual.color = new Color(1f, 1f, 1f, visible ? 1f : 0.025f);
        }
        SetCollidersEnabled(visible);
        for (int i = 0; i < bossLights.Length; i++)
            if (bossLights[i] != null)
                bossLights[i].enabled = visible && bossLightDefaults[i];
    }

    private void SpawnAfterimage(Vector2 position)
    {
        if (visual == null || visual.sprite == null) return;

        GameObject ghostObject = new("White Slash Afterimage");
        ghostObject.transform.SetPositionAndRotation(new Vector3(position.x, position.y, visual.transform.position.z), visual.transform.rotation);
        ghostObject.transform.localScale = visual.transform.lossyScale;
        SpriteRenderer ghost = ghostObject.AddComponent<SpriteRenderer>();
        ghost.sprite = visual.sprite;
        ghost.flipX = visual.flipX;
        ghost.flipY = visual.flipY;
        ghost.sortingLayerID = visual.sortingLayerID;
        ghost.sortingOrder = visual.sortingOrder - 1;
        if (whiteMaterial != null) ghost.sharedMaterial = whiteMaterial;
        ghost.color = new Color(1f, 1f, 1f, 0.38f);
        afterimages.Add(ghost);
        StartCoroutine(FadeAfterimage(ghost));
    }

    private IEnumerator FadeAfterimage(SpriteRenderer ghost)
    {
        const float duration = 0.16f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            if (ghost == null) yield break;
            Color color = ghost.color;
            color.a = 0.38f * (1f - Mathf.Clamp01(elapsed / duration));
            ghost.color = color;
            yield return null;
        }
        if (ghost != null)
        {
            afterimages.Remove(ghost);
            Destroy(ghost.gameObject);
        }
    }

    private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
    {
        Vector2 delta = end - start;
        float t = delta.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(point - start, delta) / delta.sqrMagnitude) : 0f;
        return Vector2.Distance(point, start + t * delta);
    }

    private bool ApplyHit(Player player, float damage = -1f)
    {
        if (player == null) return false;
        float applied = player.ApplyDamage(damage >= 0f ? damage : Damage);
        if (applied > 0f)
        {
            player.AddWhiteNoiseStack();
            return true;
        }
        return false;
    }

    private RawImage ShowWorldLine(Vector2 start, Vector2 end, float width, Color color)
    {
        if (Camera.main == null) return null;
        Vector3 a = Camera.main.WorldToViewportPoint(start);
        Vector3 b = Camera.main.WorldToViewportPoint(end);
        return ShowLine(new Vector2(a.x, a.y), new Vector2(b.x, b.y), width * Screen.height / Mathf.Max(1f, Camera.main.orthographicSize * 2f), color);
    }

    private void ShowCircle(Vector2 center, float radius, float lineWidth, Color color)
    {
        const int segments = 32;
        float step = Mathf.PI * 2f / segments;
        Vector2 previous = center + new Vector2(Mathf.Cos(0f), Mathf.Sin(0f)) * radius;
        for (int i = 1; i <= segments; i++)
        {
            float angle = step * i;
            Vector2 current = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            ShowWorldLine(previous, current, lineWidth, color);
            previous = current;
        }
    }

    private RawImage ShowLine(Vector2 from, Vector2 to, float widthPixels, Color color)
    {
        RawImage image = GetEffect();
        RectTransform rect = image.rectTransform;
        Vector2 a = Vector2.Scale(from, new Vector2(Screen.width, Screen.height));
        Vector2 b = Vector2.Scale(to, new Vector2(Screen.width, Screen.height));
        Vector2 delta = b - a;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = (a + b) * 0.5f - new Vector2(Screen.width, Screen.height) * 0.5f;
        rect.sizeDelta = new Vector2(delta.magnitude, Mathf.Max(2f, widthPixels));
        rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        image.color = color;
        image.enabled = true;
        return image;
    }


    private RawImage GetEffect()
    {
        foreach (RawImage image in effects)
            if (!image.enabled) return image;

        GameObject element = new("White Boss Telegraph", typeof(RectTransform), typeof(RawImage));
        element.transform.SetParent(overlay.transform, false);
        RawImage raw = element.GetComponent<RawImage>();
        raw.texture = Texture2D.whiteTexture;
        raw.raycastTarget = false;
        raw.enabled = false;
        effects.Add(raw);
        return raw;
    }


    private void CreateOverlay()
    {
        GameObject canvasObject = new("White Boss RawImage Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        SceneManager.MoveGameObjectToScene(canvasObject, gameObject.scene);
        overlay = canvasObject.GetComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = short.MaxValue - 2;
        canvasObject.GetComponent<GraphicRaycaster>().enabled = false;
    }

    private void SetPosition(Vector2 position)
    {
        if (body != null)
        {
            body.linearVelocity = Vector2.zero;
            body.position = position;
        }
        transform.position = new Vector3(position.x, position.y, transform.position.z);
    }

    private void SetWhiteTheme()
    {
        if (visual != null)
        {
            visual.color = Color.white;
            if (whiteMaterial != null) visual.sharedMaterial = whiteMaterial;
        }
    }

    private void ClearEffects()
    {
        foreach (RawImage image in effects)
            if (image != null) image.enabled = false;
    }


    private void ClearAfterimages()
    {
        foreach (SpriteRenderer ghost in afterimages)
            if (ghost != null) Destroy(ghost.gameObject);
        afterimages.Clear();
    }

    protected override void Die(DeathType deathType = DeathType.Normal)
    {
        PlayerTarget?.ClearWhiteNoise();
        untargetableDuringPattern = false;
        SetDashVisibility(true);
        ClearEffects();
        ClearAfterimages();
        if (pattern != null)
        {
            StopCoroutine(pattern);
            pattern = null;
        }
        base.Die(deathType);
    }

    protected override void OnDisable()
    {
        PlayerTarget?.ClearWhiteNoise();
        untargetableDuringPattern = false;
        if (overlay != null) Destroy(overlay.gameObject);
        overlay = null;
        effects.Clear();
        pattern = null;
        ClearAfterimages();
        base.OnDisable();
    }

    private void OnDestroy()
    {
        if (whiteMaterial != null) Destroy(whiteMaterial);
    }
}

internal static class WhiteBossCameraExtensions
{
    public static Bounds OrthographicBounds(this Camera camera)
    {
        float height = camera.orthographicSize * 2f;
        Vector3 center = camera.transform.position;
        Vector2 size = new(height * camera.aspect, height);
        return new Bounds(new Vector3(center.x, center.y, 0f), size);
    }
}
