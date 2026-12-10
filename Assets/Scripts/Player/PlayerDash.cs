using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerDash : MonoBehaviour
{
    [SerializeField] private KeyCode key = KeyCode.Space;
    [SerializeField, Min(0.1f)] private float distance = 3.2f;
    [SerializeField, Min(0.02f)] private float duration = 0.14f;
    [SerializeField, Min(0f)] private float cooldown = 0.75f;
    [SerializeField, Min(0f)] private float invulnerability = 0.2f;
    [SerializeField, Range(0, 12)] private int afterimages = 4;
    [SerializeField, Min(0.01f)] private float fadeTime = 0.18f;
    [SerializeField] private Color tint = new Color(0.4f, 0.95f, 1f, 0.5f);
    [SerializeField] private SpriteRenderer source;
    [SerializeField] private CodePanel panel;
    private SpriteRenderer[] ghosts;
    private float[] createdAt;
    private Player player;
    private Vector2 heading = Vector2.right;
    private float remaining, readyAt, immuneUntil, nextGhost;
    private int slot;
    public bool Invulnerable => isActiveAndEnabled && Time.time < immuneUntil;

    private void Awake()
    {
        player = GetComponent<Player>();
        if (!source) source = GetComponent<SpriteRenderer>();
        ghosts = new SpriteRenderer[afterimages];
        createdAt = new float[afterimages];
        for (int i = 0; i < ghosts.Length; i++)
        {
            var ghost = new GameObject("Dash Afterimage").AddComponent<SpriteRenderer>();
            ghost.transform.SetParent(transform, false);
            ghost.enabled = false;
            ghosts[i] = ghost;
        }
    }

    internal void ReadInput(Vector2 movement)
    {
        if (!isActiveAndEnabled || !WaveManager.IsBattleActive || Time.timeScale == 0 ||
            !player || player.CurrentHealth <= 0 || ActiveItemInventoryUI.InventoryHasFocus ||
            (panel && panel.IsVisible)) return;
        if (remaining <= 0 && movement.sqrMagnitude > 0.1f) heading = movement.normalized;
        if (!Input.GetKeyDown(key) || Time.time < readyAt || remaining > 0) return;
        remaining = duration;
        readyAt = Time.time + cooldown;
        immuneUntil = Time.time + invulnerability;
        nextGhost = Time.time;
    }

    internal bool Step(Rigidbody2D body, CameraController cameraBounds)
    {
        if (remaining <= 0 || !isActiveAndEnabled) return false;
        if (!WaveManager.IsBattleActive || player.CurrentHealth <= 0)
        {
            remaining = 0;
            return false;
        }
        float step = Mathf.Min(remaining, Time.fixedDeltaTime);
        Vector2 destination = body.position + heading * (step * distance / duration);
        if (cameraBounds) destination = cameraBounds.ClampPlayerPosition(destination);
        body.linearVelocity = (destination - body.position) / Time.fixedDeltaTime;
        remaining -= step;
        if (source && ghosts.Length > 0 && Time.time >= nextGhost)
        {
            var ghost = ghosts[slot];
            ghost.transform.SetParent(null, true);
            ghost.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            ghost.transform.localScale = source.transform.lossyScale;
            ghost.sprite = source.sprite;
            ghost.flipX = source.flipX;
            ghost.flipY = source.flipY;
            ghost.sortingLayerID = source.sortingLayerID;
            ghost.sortingOrder = source.sortingOrder - 1;
            ghost.color = tint;
            ghost.enabled = true;
            createdAt[slot] = Time.time;
            slot = (slot + 1) % ghosts.Length;
            nextGhost += duration / ghosts.Length;
        }
        return true;
    }

    private void LateUpdate()
    {
        for (int i = 0; i < ghosts.Length; i++)
        {
            var ghost = ghosts[i];
            if (!ghost || !ghost.enabled) continue;
            float opacity = 1f - (Time.time - createdAt[i]) / fadeTime;
            Color color = tint;
            color.a *= Mathf.Clamp01(opacity);
            ghost.color = color;
            ghost.enabled = opacity > 0;
        }
    }

    private void OnDisable()
    {
        remaining = immuneUntil = 0;
        if (ghosts != null)
            foreach (var ghost in ghosts) if (ghost) ghost.enabled = false;
    }
    private void OnDestroy()
    {
        if (ghosts != null)
            foreach (var ghost in ghosts) if (ghost) Destroy(ghost.gameObject);
    }
}
