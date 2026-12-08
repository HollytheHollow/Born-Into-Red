using UnityEngine;
using UnityEngine.InputSystem; // Added Input System namespace

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float speed;
    [SerializeField] private float jumpSpeed = 10f;
    [SerializeField] private LayerMask groundLayer;
    [SerializeField, Min(0.001f)] private float groundProbeDistance = 0.1f;
    [SerializeField, Min(0.001f)] private float groundProbeInset = 0.05f;

    [Header("Input Actions")]
    [SerializeField] private InputAction moveAction;
    [SerializeField] private InputAction jumpAction;

    private Rigidbody2D body;
    private Animator anim;
    private BoxCollider2D boxCollider2D;
    private DamageKnockback2D knockback;
    private PlayerCombat combat;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        boxCollider2D = GetComponent<BoxCollider2D>();
        knockback = GetComponent<DamageKnockback2D>();
        combat = GetComponent<PlayerCombat>();
    }

    // Input System actions must be enabled and disabled manually when embedded in a script
    private void OnEnable()
    {
        moveAction.Enable();
        jumpAction.Enable();
    }

    private void OnDisable()
    {
        moveAction.Disable();
        jumpAction.Disable();
    }

    private void Update()
    {
        if ((knockback != null && knockback.IsRecoiling) || (combat != null && combat.IsBiteMovementLocked))
        {
            anim.SetBool("Running", false);
            anim.SetBool("Grounded", isGrounded());
            return;
        }
        // Read the horizontal value (returns a float between -1 and 1)
        float horizontalInput = moveAction.ReadValue<float>();
        body.linearVelocity = new Vector2(horizontalInput * speed, body.linearVelocity.y);

        anim.SetBool("Running", Mathf.Abs(horizontalInput) > 0.01f);
        anim.SetBool("Grounded", isGrounded());

        if (horizontalInput > 0.01f)
        {
            transform.localScale = Vector3.one * 6;
        }
        else if (horizontalInput < -0.01f)
        {
            transform.localScale = new Vector3(-1, 1, 1) * 6;
        }

        // WasPressedThisFrame() is the Input System equivalent of GetKeyDown()
        if (jumpAction.WasPressedThisFrame() && isGrounded())
        {
            Jump();
        }
    }

    private void Jump()
    {
        body.linearVelocity = new Vector2(body.linearVelocity.x, jumpSpeed);
        anim.SetTrigger("Jump");
        if (GameSfxController.Active != null) GameSfxController.Active.Play(GameSfxCue.Jump, transform.position, false, gameObject.scene.handle);
    }

    private bool isGrounded()
    {
        Bounds bounds = boxCollider2D.bounds;
        float inset = Mathf.Min(groundProbeInset, bounds.extents.x * 0.25f);
        Vector2 origin = new Vector2(bounds.center.x, bounds.min.y + inset);
        Vector2 size = new Vector2(bounds.size.x - inset * 2f, inset);
        RaycastHit2D hit = Physics2D.BoxCast(origin, size, 0f, Vector2.down,
            groundProbeDistance + inset * 0.5f, groundLayer);
        return hit.collider != null && hit.normal.y > 0.5f;
    }
}