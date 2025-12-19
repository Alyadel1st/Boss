using UnityEngine;

/// <summary>
/// Boss character controller with walking, jumping, ranged fireball attacks, and melee fist attacks.
/// AI-controlled boss that chases and attacks the player with different attack types based on distance.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Animator))]
public class BossController : MonoBehaviour
{
    [Header("Player Reference")]
    [Tooltip("The player GameObject to chase. If not assigned, will search for PlayerController2D.")]
    [SerializeField] private Transform player;

    [Header("Movement Settings")]
    [Tooltip("Speed at which the boss walks")]
    [SerializeField] private float walkSpeed = 2f;

    [Tooltip("Force applied when jumping")]
    [SerializeField] private float jumpForce = 8f;

    [Tooltip("Distance threshold: closer than this = melee attack, farther = ranged attack")]
    [SerializeField] private float meleeRange = 2.5f;

    [Tooltip("Maximum range for ranged attacks")]
    [SerializeField] private float rangedAttackRange = 8f;

    [Tooltip("Distance at which boss detects player")]
    [SerializeField] private float detectionRange = 15f;

    [Tooltip("How close boss needs to be to player before stopping movement")]
    [SerializeField] private float stopDistance = 1.5f;

    [Header("Ground Detection")]
    [Tooltip("Transform marking the ground check position (usually at feet)")]
    [SerializeField] private Transform groundCheck;

    [Tooltip("Radius of the ground check circle")]
    [SerializeField] private float groundCheckRadius = 0.2f;

    [Tooltip("Layers considered as ground")]
    [SerializeField] private LayerMask groundLayerMask;

    [Header("Jump AI Settings")]
    [Tooltip("Minimum time between jumps (in seconds)")]
    [SerializeField] private float jumpCooldown = 2f;

    [Tooltip("Chance to jump when obstacle detected (0-1)")]
    [Range(0f, 1f)]
    [SerializeField] private float jumpChance = 0.7f;

    [Tooltip("Distance to check ahead for obstacles")]
    [SerializeField] private float obstacleCheckDistance = 1f;

    [Tooltip("Minimum distance from player before boss can jump")]
    [SerializeField] private float minJumpDistanceFromPlayer = 2f;

    [Tooltip("Layers considered obstacles")]
    [SerializeField] private LayerMask obstacleLayerMask;

    [Header("Melee Attack Settings")]
    [Tooltip("Damage dealt to player on melee hit")]
    [SerializeField] private int meleeDamage = 2;

    [Tooltip("Cooldown between melee attacks (in seconds)")]
    [SerializeField] private float meleeAttackCooldown = 1.5f;

    [Tooltip("Size of the hitbox in front of the boss (width = X, height = Y)")]
    [SerializeField] private Vector2 hitBoxSize = new Vector2(1.5f, 1.0f);

    [Tooltip("Forward offset of the hitbox from the boss center")]
    [SerializeField] private float hitBoxDistance = 0.75f;

    [Header("Ranged Attack Settings")]
    [Tooltip("Prefab for the fireball projectile")]
    [SerializeField] private GameObject fireballPrefab;

    [Tooltip("Point from which fireballs are fired")]
    [SerializeField] private Transform firePoint;

    [Tooltip("Damage dealt by fireball")]
    [SerializeField] private int fireballDamage = 1;

    [Tooltip("Speed of fireball projectile")]
    [SerializeField] private float fireballSpeed = 7f;

    [Tooltip("Cooldown between ranged attacks (in seconds)")]
    [SerializeField] private float rangedAttackCooldown = 2.5f;

    [Tooltip("Lifetime of fireball before it despawns")]
    [SerializeField] private float fireballLifetime = 5f;

    [Header("Combat Detection")]
    [Tooltip("Layers considered as player")]
    [SerializeField] private LayerMask playerLayerMask;

    [Header("Animation")]
    [Tooltip("Animator component. Auto-found if not assigned.")]
    [SerializeField] private Animator animator;

    [Tooltip("Name of the Speed animator parameter (Float)")]
    [SerializeField] private string speedParameterName = "Speed";

    [Tooltip("Name of the IsGrounded animator parameter (Bool)")]
    [SerializeField] private string isGroundedParameterName = "IsGrounded";

    [Tooltip("Name of the Jump animator trigger")]
    [SerializeField] private string jumpTriggerName = "Jump";

    [Tooltip("Name of the Melee Attack animator trigger")]
    [SerializeField] private string meleeAttackTriggerName = "MeleeAttack";

    [Tooltip("Name of the Ranged Attack animator trigger")]
    [SerializeField] private string rangedAttackTriggerName = "RangedAttack";

    [Header("Sprite Flipping")]
    [Tooltip("Flip sprite based on movement direction")]
    [SerializeField] private bool flipSprite = true;

    [Tooltip("Sprite renderer (auto-found if not assigned)")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Debug")]
    [Tooltip("Show debug gizmos in scene view")]
    [SerializeField] private bool showDebugGizmos = true;

    // Components
    private Rigidbody2D rb;
    private EnemyHealth enemyHealth;

    // State
    private bool isGrounded;
    private bool isAttacking = false;
    private bool isMeleeAttacking = false;
    private bool isRangedAttacking = false;
    private bool canJump = true;
    private bool canMeleeAttack = true;
    private bool canRangedAttack = true;
    private float lastJumpTime = 0f;
    private float lastMeleeAttackTime = 0f;
    private float lastRangedAttackTime = 0f;
    private bool isPlayerDetected = false;
    private float horizontalMovement = 0f;

    // Animation parameter hashes (for performance)
    private int speedParameterHash;
    private int isGroundedParameterHash;
    private int jumpTriggerHash;
    private int meleeAttackTriggerHash;
    private int rangedAttackTriggerHash;

    void Awake()
    {
        // Get components
        rb = GetComponent<Rigidbody2D>();
        enemyHealth = GetComponent<EnemyHealth>();

        if (animator == null)
            animator = GetComponent<Animator>();

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        // Cache animator parameter hashes
        speedParameterHash = Animator.StringToHash(speedParameterName);
        isGroundedParameterHash = Animator.StringToHash(isGroundedParameterName);
        jumpTriggerHash = Animator.StringToHash(jumpTriggerName);
        meleeAttackTriggerHash = Animator.StringToHash(meleeAttackTriggerName);
        rangedAttackTriggerHash = Animator.StringToHash(rangedAttackTriggerName);

        // Create ground check if not assigned
        if (groundCheck == null)
        {
            GameObject groundCheckObj = new GameObject("GroundCheck");
            groundCheckObj.transform.SetParent(transform);
            groundCheckObj.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            groundCheck = groundCheckObj.transform;
        }

        // Create fire point if not assigned
        if (firePoint == null)
        {
            GameObject firePointObj = new GameObject("FirePoint");
            firePointObj.transform.SetParent(transform);
            firePointObj.transform.localPosition = new Vector3(0.5f, 0.2f, 0f); // Offset to the right and slightly up
            firePoint = firePointObj.transform;
        }

        // Setup Rigidbody2D - CRITICAL for preventing falling through floor
        if (rb != null)
        {
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.bodyType = RigidbodyType2D.Dynamic; // Must be Dynamic, not Kinematic
            rb.gravityScale = 1f; // Must have gravity
        }

        // Check for collider - warn if missing (CRITICAL for preventing falling through floor)
        Collider2D collider = GetComponent<Collider2D>();
        if (collider == null)
        {
            collider = GetComponentInChildren<Collider2D>();
        }

        if (collider == null)
        {
            Debug.LogError($"BossController on {gameObject.name}: No Collider2D found! The boss will fall through the floor. Please add a BoxCollider2D, CircleCollider2D, or CapsuleCollider2D component.", this);
        }
        else if (collider.isTrigger)
        {
            Debug.LogError($"BossController on {gameObject.name}: Collider2D is set as Trigger! The boss will fall through the floor. Please disable 'Is Trigger' on the collider.", this);
        }
        else
        {
            Debug.Log($"BossController on {gameObject.name}: Collider2D found and configured correctly. Type: {collider.GetType().Name}, Is Trigger: {collider.isTrigger}");
        }
    }

    void Start()
    {
        // Find player if not assigned
        if (player == null)
        {
            PlayerController2D playerController = FindFirstObjectByType<PlayerController2D>();
            if (playerController != null)
            {
                player = playerController.transform;
            }
            else
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null)
                {
                    player = playerObj.transform;
                }
            }
        }

        // Subscribe to death event
        if (enemyHealth != null)
        {
            enemyHealth.OnDeath += OnBossDeath;
        }

        // Warn about ground layer mask if not set
        if (groundLayerMask.value == 0)
        {
            Debug.LogWarning($"BossController on {gameObject.name}: Ground Layer Mask is not set! The boss may not detect the ground properly. Please set the Ground Layer Mask in the Inspector to include your ground layer.", this);
        }
    }

    void Update()
    {
        // Don't do anything if dead or disabled
        if (!enabled) return;

        if (player == null) return;

        // Check if player is detected
        float distanceToPlayer = Vector2.Distance(transform.position, player.position);
        isPlayerDetected = distanceToPlayer <= detectionRange;

        // Check if grounded
        CheckGrounded();

        // Update animations
        UpdateAnimations();

        // Handle AI behavior
        if (isPlayerDetected && !isAttacking)
        {
            HandleAI();
        }
        else
        {
            // Idle behavior when player not detected
            horizontalMovement = 0f;
        }
    }

    void FixedUpdate()
    {
        // Apply movement
        if (!isAttacking && isPlayerDetected)
        {
            Move();
        }
        else
        {
            // Stop horizontal movement when attacking
            rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
        }
    }

    void HandleAI()
    {
        if (player == null) return;

        float distanceToPlayer = Vector2.Distance(transform.position, player.position);
        Vector2 directionToPlayer = (player.position - transform.position).normalized;

        // Determine movement direction
        horizontalMovement = directionToPlayer.x;

        // Attack logic: melee if close, ranged if far
        if (distanceToPlayer <= meleeRange && canMeleeAttack && isGrounded)
        {
            // Close range - use melee attack
            MeleeAttack();
            return;
        }
        else if (distanceToPlayer > meleeRange && distanceToPlayer <= rangedAttackRange && canRangedAttack && isGrounded)
        {
            // Medium range - use ranged attack
            RangedAttack();
            return;
        }

        // Only check for jumping if we're not attacking and not too close to player
        if (canJump && isGrounded && distanceToPlayer > meleeRange && ShouldJump(directionToPlayer))
        {
            Jump();
        }

        // Flip sprite based on movement direction (using localScale like player)
        if (flipSprite)
        {
            if (horizontalMovement > 0.1f)
            {
                transform.localScale = new Vector3(1f, 1f, 1f);
            }
            else if (horizontalMovement < -0.1f)
            {
                transform.localScale = new Vector3(-1f, 1f, 1f);
            }
        }
    }

    bool ShouldJump(Vector2 directionToPlayer)
    {
        // Check cooldown
        if (Time.time - lastJumpTime < jumpCooldown)
            return false;

        // Don't jump if we're close to the player (should attack instead)
        float distanceToPlayer = Vector2.Distance(transform.position, player.position);
        if (distanceToPlayer <= minJumpDistanceFromPlayer)
        {
            return false;
        }

        // Check if player is significantly above us
        float verticalDistance = player.position.y - transform.position.y;
        float horizontalDistance = Mathf.Abs(player.position.x - transform.position.x);

        if (verticalDistance > 1.5f && horizontalDistance < 2f)
        {
            return Random.value < jumpChance * 0.5f;
        }

        // Check for obstacles ahead
        if (Mathf.Abs(horizontalMovement) < 0.1f)
            return false;

        Vector2 checkDirection = new Vector2(Mathf.Sign(horizontalMovement), 0f);

        RaycastHit2D hit = Physics2D.Raycast(
            transform.position,
            checkDirection,
            obstacleCheckDistance,
            obstacleLayerMask | groundLayerMask
        );

        if (hit.collider != null)
        {
            if (hit.collider.transform == player)
            {
                return false;
            }

            float obstacleTop = hit.collider.bounds.max.y;
            float bossFeet = transform.position.y - 0.5f;

            if (obstacleTop >= bossFeet)
            {
                return Random.value < jumpChance;
            }
        }

        return false;
    }

    void Move()
    {
        if (isAttacking) return;

        float distanceToPlayer = Vector2.Distance(transform.position, player.position);

        // Stop moving if too close to player (unless attacking)
        if (distanceToPlayer <= stopDistance)
        {
            horizontalMovement = 0f;
        }

        // Apply horizontal movement
        rb.linearVelocity = new Vector2(horizontalMovement * walkSpeed, rb.linearVelocity.y);
    }

    void Jump()
    {
        if (!canJump || !isGrounded) return;

        canJump = false;
        lastJumpTime = Time.time;

        // Apply jump force
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);

        // Trigger jump animation
        if (animator != null)
        {
            animator.SetTrigger(jumpTriggerHash);
        }
    }

    void MeleeAttack()
    {
        if (!canMeleeAttack || isAttacking) return;

        isAttacking = true;
        isMeleeAttacking = true;
        canMeleeAttack = false;
        lastMeleeAttackTime = Time.time;

        // Trigger melee attack animation
        if (animator != null)
        {
            animator.SetTrigger(meleeAttackTriggerHash);
        }

        // Deal damage after a short delay (to sync with animation)
        Invoke(nameof(DealMeleeDamage), 0.2f);

        // Reset attack state after animation
        Invoke(nameof(ResetMeleeAttackState), 0.6f);
    }

    void RangedAttack()
    {
        if (!canRangedAttack || isAttacking) return;

        isAttacking = true;
        isRangedAttacking = true;
        canRangedAttack = false;
        lastRangedAttackTime = Time.time;

        // Trigger ranged attack animation
        if (animator != null)
        {
            animator.SetTrigger(rangedAttackTriggerHash);
        }

        // Fire projectile after a short delay (to sync with animation)
        Invoke(nameof(FireFireball), 0.3f);

        // Reset attack state after animation
        Invoke(nameof(ResetRangedAttackState), 0.5f);
    }

    void DealMeleeDamage()
    {
        // Use the same hitbox method as the player
        if (hitBoxSize.x <= 0.01f || hitBoxSize.y <= 0.01f) return;

        // Determine facing direction from localScale.x (1 = right, -1 = left) - same as player
        float facing = transform.localScale.x >= 0 ? 1f : -1f;

        // Center of hitbox in front of the boss - same calculation as player
        Vector2 boxCenter = (Vector2)transform.position + new Vector2(facing * hitBoxDistance, 0f);

        // Check for player in attack range - same method as player uses for enemies
        Collider2D[] hits = Physics2D.OverlapBoxAll(boxCenter, hitBoxSize, 0f, playerLayerMask);

        foreach (var col in hits)
        {
            // Try PlayerController2D first (same pattern as player uses GetComponentInParent/GetComponent)
            PlayerController2D playerController = col.GetComponentInParent<PlayerController2D>();
            if (playerController == null)
            {
                playerController = col.GetComponent<PlayerController2D>();
            }

            if (playerController != null)
            {
                playerController.TakeDamage(meleeDamage);
                break; // Only damage once per attack
            }

            // Try HealthSystem as fallback
            HealthSystem healthSystem = col.GetComponentInParent<HealthSystem>();
            if (healthSystem == null)
            {
                healthSystem = col.GetComponent<HealthSystem>();
            }

            if (healthSystem != null)
            {
                healthSystem.TakeDamage(meleeDamage);
                break; // Only damage once per attack
            }
        }
    }

    void FireFireball()
    {
        if (player == null || fireballPrefab == null) return;

        // Calculate direction to player
        Vector2 directionToPlayer = ((Vector2)player.position - (Vector2)firePoint.position).normalized;

        // Instantiate fireball
        GameObject fireball = Instantiate(fireballPrefab, firePoint.position, Quaternion.identity);

        // Set up the fireball
        EnemyProjectile projectile = fireball.GetComponent<EnemyProjectile>();
        if (projectile != null)
        {
            projectile.SetDirection(directionToPlayer);
            projectile.SetSpeed(fireballSpeed);
            projectile.SetDamage(fireballDamage);
        }
        else
        {
            // Fallback: if EnemyProjectile component doesn't exist, add Rigidbody2D and set velocity
            Rigidbody2D fireballRb = fireball.GetComponent<Rigidbody2D>();
            if (fireballRb == null)
            {
                fireballRb = fireball.AddComponent<Rigidbody2D>();
            }
            fireballRb.gravityScale = 0f;
            fireballRb.linearVelocity = directionToPlayer * fireballSpeed;

            // Add simple lifetime destroy
            Destroy(fireball, fireballLifetime);
        }

        // Rotate fireball sprite to face direction
        float angle = Mathf.Atan2(directionToPlayer.y, directionToPlayer.x) * Mathf.Rad2Deg;
        fireball.transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);
    }

    void ResetMeleeAttackState()
    {
        isAttacking = false;
        isMeleeAttacking = false;
    }

    void ResetRangedAttackState()
    {
        isAttacking = false;
        isRangedAttacking = false;
    }

    void CheckGrounded()
    {
        if (groundCheck == null) return;

        // Check if grounded using circle cast
        isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayerMask);

        // Reset jump ability when grounded
        if (isGrounded)
        {
            canJump = true;
        }

        // Reset attack cooldowns
        if (Time.time - lastMeleeAttackTime >= meleeAttackCooldown)
        {
            canMeleeAttack = true;
        }

        if (Time.time - lastRangedAttackTime >= rangedAttackCooldown)
        {
            canRangedAttack = true;
        }
    }

    void UpdateAnimations()
    {
        if (animator == null) return;

        // Set speed parameter (absolute value of horizontal movement)
        float speed = Mathf.Abs(horizontalMovement);
        animator.SetFloat(speedParameterHash, speed);

        // Set grounded parameter
        animator.SetBool(isGroundedParameterHash, isGrounded);
    }

    void OnBossDeath()
    {
        // Stop all movement and disable script
        rb.linearVelocity = Vector2.zero;
        enabled = false;
    }

    void OnDrawGizmosSelected()
    {
        if (!showDebugGizmos) return;

        // Draw detection range
        Gizmos.color = isPlayerDetected ? Color.red : Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        // Draw melee range
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, meleeRange);

        // Draw ranged attack range
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, rangedAttackRange);

        // Draw ground check
        if (groundCheck != null)
        {
            Gizmos.color = isGrounded ? Color.green : Color.red;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }

        // Draw melee attack hitbox - same visualization as player
        if (hitBoxSize.x > 0.01f && hitBoxSize.y > 0.01f)
        {
            float facing = transform.localScale.x >= 0 ? 1f : -1f;
            Vector3 boxCenter = transform.position + new Vector3(facing * hitBoxDistance, 0f, 0f);
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(boxCenter, new Vector3(hitBoxSize.x, hitBoxSize.y, 0f));
        }

        // Draw fire point
        if (firePoint != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(firePoint.position, 0.1f);
        }

        // Draw obstacle check
        if (horizontalMovement != 0f)
        {
            Vector2 checkDirection = new Vector2(Mathf.Sign(horizontalMovement), 0f);
            Vector2 checkEnd = (Vector2)transform.position + checkDirection * obstacleCheckDistance;
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(transform.position, checkEnd);
        }

        // Draw line to player
        if (player != null)
        {
            Gizmos.color = isPlayerDetected ? Color.red : Color.gray;
            Gizmos.DrawLine(transform.position, player.position);
        }
    }
}
