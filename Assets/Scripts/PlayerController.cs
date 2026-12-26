using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Horizontal movement and grounded AddForce jumping for the player.</summary>
[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
public sealed class PlayerController : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 6f;
    [SerializeField] private float jumpImpulse = 11f;
    [SerializeField] private LayerMask groundLayers = ~0;
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.13f;
    private Rigidbody2D body;
    private CircleCollider2D playerCollider;
    private Animator animator;
    private float horizontal;
    private bool grounded;

    public float MoveSpeed => moveSpeed;
    public float JumpImpulse => jumpImpulse;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        playerCollider = GetComponent<CircleCollider2D>();
        animator = GetComponentInChildren<Animator>();
        body.gravityScale = 3f;
        body.freezeRotation = true;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        horizontal = 0f;
        if (keyboard != null)
        {
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) horizontal -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) horizontal += 1f;
        }
        if (horizontal > 0.01f || horizontal < -0.01f)
        {
            Vector3 scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x) * (horizontal > 0f ? 1f : -1f);
            transform.localScale = scale;
        }

        Vector2 checkPosition = groundCheck != null
            ? (Vector2)groundCheck.position
            : new Vector2(transform.position.x, playerCollider.bounds.min.y + 0.03f);
        grounded = IsGrounded(checkPosition);
        if (grounded && keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
        {
            body.AddForce(Vector2.up * jumpImpulse, ForceMode2D.Impulse);
            grounded = false;
        }

        if (animator != null)
            animator.SetBool("isWalking", grounded && Mathf.Abs(horizontal) > 0.01f);
    }

    private bool IsGrounded(Vector2 position)
    {
        Collider2D[] overlaps = Physics2D.OverlapCircleAll(position, groundCheckRadius, groundLayers);
        foreach (Collider2D overlap in overlaps)
        {
            if (overlap != null && overlap != playerCollider && !overlap.isTrigger)
                return true;
        }
        return false;
    }

    private void FixedUpdate()
    {
        Vector2 velocity = body.linearVelocity;
        velocity.x = horizontal * moveSpeed;
        body.linearVelocity = velocity;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Vector3 checkPosition = groundCheck != null ? groundCheck.position : transform.position + Vector3.down * 0.48f;
        Gizmos.DrawWireSphere(checkPosition, groundCheckRadius);
    }
}
