using UnityEngine;

/// <summary>
/// Unified ice projectile script combining RollingIceBall and GoblinArrow behavior.
/// - Enable 'rollAlongGround' for the boss's rolling ice boulder.
/// - Disable 'rollAlongGround' (and enable 'destroyOnGroundHit') for Ice Cloud / hail shots.
/// Uses collision, trigger, and overlap checks so it reliably deals damage to the Player.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class RollingIceBall : MonoBehaviour
{
    [Header("Mode")]
    [Tooltip("True = rolls along the ground (Ice Throw). False = flies straight like an arrow (Ice Cloud / Hail).")]
    [SerializeField] private bool rollAlongGround = true;
    [SerializeField] private bool destroyOnGroundHit = false;
    [SerializeField] private LayerMask groundLayer;

    [Header("Damage & Hitbox")]
    [SerializeField] private int damage = 1;
    [SerializeField] private float hitRadius = 0.55f;
    [SerializeField] private float lifetime = 4f;

    [Header("Motion")]
    [SerializeField] private float rollSpeed = 7f;
    [SerializeField] private float tossUpwardForce = 3.5f;
    [SerializeField] private float spinSpeed = 360f;

    private Rigidbody2D _rb;
    private int _direction = 1;
    private bool _hasHitPlayer;
    private bool _isAimedDive;
    private bool _hasLanded;
    private Vector2 _diveVelocity;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();

        // Never collide with or push the IceGolemBoss
        Collider2D myCol = GetComponent<Collider2D>();
        if (myCol != null)
        {
            IceGolemBoss[] bosses = FindObjectsOfType<IceGolemBoss>();
            foreach (IceGolemBoss boss in bosses)
            {
                Collider2D bossCol = boss.GetComponent<Collider2D>();
                if (bossCol != null) Physics2D.IgnoreCollision(myCol, bossCol, true);
            }
        }
    }

    private void Start()
    {
        if (!rollAlongGround && !_isAimedDive && _rb != null)
        {
            _rb.gravityScale = 0f;
        }
        Destroy(gameObject, lifetime);
    }

    public void Launch(int direction, float speedOverride = -1f)
    {
        _isAimedDive = false;
        _hasLanded = true;
        _direction = direction >= 0 ? 1 : -1;
        if (speedOverride > 0f) rollSpeed = speedOverride;

        if (_rb != null)
        {
            _rb.velocity = new Vector2(_direction * rollSpeed, rollAlongGround ? tossUpwardForce : 0f);
        }
    }

    /// <summary>
    /// Dives straight toward the aimed target, then upon touching the ground,
    /// keeps rolling horizontally along the ground and still deals damage on contact.
    /// </summary>
    public void LaunchAimedThenRoll(Vector2 dir, float speed)
    {
        _isAimedDive = true;
        _hasLanded = false;
        rollAlongGround = true;
        destroyOnGroundHit = false;

        Vector2 normDir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector2.down;
        _direction = normDir.x >= 0f ? 1 : -1;
        rollSpeed = Mathf.Max(3.5f, speed * 0.85f);
        _diveVelocity = normDir * speed;

        if (_rb != null)
        {
            _rb.gravityScale = 0f;
            _rb.velocity = _diveVelocity;
        }
    }

    private void FixedUpdate()
    {
        if (_hasHitPlayer) return;

        if (_isAimedDive && !_hasLanded)
        {
            if (_rb != null) _rb.velocity = _diveVelocity;
        }
        else if (rollAlongGround && _rb != null)
        {
            _rb.velocity = new Vector2(_direction * rollSpeed, _rb.velocity.y);
        }

        if (spinSpeed != 0f)
        {
            transform.Rotate(0f, 0f, -_direction * spinSpeed * Time.fixedDeltaTime);
        }

        // Reliable proximity hit check so fast diving/rolling projectiles never miss the Player
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, hitRadius);
        foreach (Collider2D hit in hits)
        {
            if (hit.CompareTag("Player"))
            {
                TryDamagePlayer(hit.gameObject);
                return;
            }
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        HandleHit(collision.gameObject);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        HandleHit(collision.gameObject);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        HandleHit(other.gameObject);
    }

    private void HandleHit(GameObject target)
    {
        if (target.CompareTag("Player"))
        {
            TryDamagePlayer(target);
            return;
        }

        bool isGround = (groundLayer.value != 0)
            ? (((1 << target.layer) & groundLayer) != 0)
            : (target.layer == LayerMask.NameToLayer("Ground"));

        if (isGround)
        {
            if (_isAimedDive && !_hasLanded)
            {
                _hasLanded = true;
                if (_rb != null)
                {
                    _rb.gravityScale = 2f;
                    _rb.velocity = new Vector2(_direction * rollSpeed, 0f);
                }
            }
            else if (destroyOnGroundHit)
            {
                Destroy(gameObject);
            }
        }
    }

    private void TryDamagePlayer(GameObject target)
    {
        if (_hasHitPlayer) return;

        _hasHitPlayer = true;
        target.SendMessage("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, hitRadius);
    }
}
