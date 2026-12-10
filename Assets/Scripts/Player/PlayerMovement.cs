using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [SerializeField]
    private float speed = 25f;

    [SerializeField]
    private float acceleration = 50f;

    [SerializeField]
    private float deceleration = 75f;

    [Header("Camera Bounds")]
    [SerializeField]
    private CameraController cameraController;

    public float Speed => speed;
    public void SetCodeSpeed(float value) => speed = Mathf.Max(0f, CombatStat.Round(value));

    public Rigidbody2D rb;

    private PlayerDash dash;
    private bool wasDashing;
    private Vector2 moveInput;
    private float slowUntil;
    public bool IsSlowed => Time.time < slowUntil;

    internal void ApplyCommanderSlow()
    {
        slowUntil = Time.time + 2f;
    }

    private void Start()
    {
        dash = GetComponent<PlayerDash>();
        if (!rb)
            rb = GetComponent<Rigidbody2D>();

        if (!cameraController)
            cameraController = FindFirstObjectByType<CameraController>();
    }

    private void Update()
    {
        float x = Input.GetAxisRaw("Horizontal");
        float y = Input.GetAxisRaw("Vertical");

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            bool left = keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed;
            bool right = keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed;
            bool down = keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed;
            bool up = keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed;
            if (left || right) x = (right ? 1f : 0f) - (left ? 1f : 0f);
            if (up || down) y = (up ? 1f : 0f) - (down ? 1f : 0f);
        }

        bool windowOpen = ActiveItemInventoryUI.IsOpen || WaveManager.Instance?.HasIntermissionWindow == true;
        moveInput = windowOpen ? Vector2.zero : new Vector2(x, y).normalized;
        if (!windowOpen && dash) dash.ReadInput(moveInput);
    }

    private void FixedUpdate()
    {
        if (dash && dash.Step(rb, cameraController)) { wasDashing = true; return; }
        if (wasDashing) { rb.linearVelocity = Vector2.zero; wasDashing = false; }
        float speedMultiplier = IsSlowed ? 0.8f : 1f;
        Vector2 targetVelocity = moveInput * (Speed * speedMultiplier);

        float rate = moveInput.sqrMagnitude > 0f ? acceleration : deceleration;

        rb.linearVelocity = Vector2.MoveTowards(
            rb.linearVelocity,
            targetVelocity,
            rate * Time.fixedDeltaTime
        );

        ClampToCamera();
    }

    internal bool TryBlink(Vector2 offset, out Vector2 start, out Vector2 destination)
    {
        start = destination = rb ? rb.position : (Vector2)transform.position;
        if (!rb || offset.sqrMagnitude <= 0.001f)
            return false;

        destination = start + offset;
        if (cameraController)
            destination = cameraController.ClampPlayerPosition(destination);
        if ((destination - start).sqrMagnitude <= 0.001f)
            return false;

        Collider2D body = GetComponent<Collider2D>();
        if (body && Physics2D.OverlapBox(destination + (Vector2)body.bounds.center - rb.position,
            body.bounds.size, 0f, LayerMask.GetMask("ArenaCover")))
            return false;

        rb.position = destination;
        rb.linearVelocity = Vector2.zero;
        return true;
    }

    private void ClampToCamera()
    {
        if (!cameraController)
            return;

        Vector2 clampedPosition = cameraController.ClampPlayerPosition(rb.position);

        if (clampedPosition != rb.position)
        {
            Vector2 velocity = rb.linearVelocity;

            if (!Mathf.Approximately(clampedPosition.x, rb.position.x))
                velocity.x = 0f;

            if (!Mathf.Approximately(clampedPosition.y, rb.position.y))
                velocity.y = 0f;

            rb.linearVelocity = velocity;
            rb.position = clampedPosition;
        }
    }
}
