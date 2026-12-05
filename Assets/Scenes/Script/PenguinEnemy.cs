using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Penguin monster AI with Walk, Horizontal Slide Attack, and Death states.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Animator), typeof(SpriteRenderer))]
public class PenguinEnemy : MonoBehaviour
{
    [Header("Health & Armor")]
    [SerializeField] private int maxHealth = 30;
    [SerializeField] private float deathDestroyDelay = 1.5f;
    public bool isBroken = false;
    [SerializeField] private float breakDuration = 3f;

    [Header("Knockback & Stun")]
    [SerializeField] private float stunDurationOnBreak = 1.5f;
    [SerializeField] private float knockbackForce = 5f;
    [SerializeField] private float knockbackUpward = 3f;
    [SerializeField] private float knockbackDuration = 0.25f;

    [Header("Puzzle System")]
    public string requiredRecipe;
    public GameObject puzzleCanvas;
    public Image[] puzzleSlots;
    public Sprite fireSprite;
    public Sprite waterSprite;
    public Sprite lightningSprite;

    [Header("Movement (Walk & Patrol)")]
    [SerializeField] private float patrolSpeed = 1.5f;
    [SerializeField] private float walkSpeed = 2.5f;
    [SerializeField] private float detectRange = 8f;
    [SerializeField] private float patrolTurnInterval = 3f;
    [SerializeField] private float allySeparationDistance = 1.8f;
    [SerializeField] private float allySeparationSpeed = 2.0f;
    [SerializeField] private Transform edgeCheck;
    [SerializeField] private float edgeCheckDistance = 0.8f;
    [SerializeField] private LayerMask groundLayer;

    [Header("Horizontal Slide Attack")]
    [SerializeField] private float attackRange = 6.2f;
    [SerializeField] private float verticalAttackTolerance = 1.5f;
    [SerializeField] private float slideWindupTime = 0.25f;
    [SerializeField] private float slideSpeed = 12f;
    [SerializeField] private float slideDuration = 0.65f;
    [SerializeField] private float attackCooldown = 2f;
    [SerializeField] private int attackDamage = 10;

    [Header("Animator Parameter Names")]
    [SerializeField] private string walkBoolParam = "isWalking";
    [SerializeField] private string slideBoolParam = "isSliding";
    [SerializeField] private string dieTriggerParam = "Die";

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip slideSound;
    public AudioClip hurtSound;
    public AudioClip deathSound;

    [Header("Drop System")]
    public GameObject[] dropItems;
    [Range(0, 100)] public int dropChance = 30;
    public GameObject soulPrefab;
    public int soulAmount = 3;

    private int _currentHealth;
    private bool _isDead;
    private bool _isSliding;
    private bool _isOnCooldown;
    private bool _hasDealtSlideDamage;
    private bool _isStunned;
    private bool _isKnockedBack;
    private int _facingDir = 1; // 1 = right, -1 = left
    private float _patrolTimer;
    private int _currentWaveMode = 0;
    private int _mySpawnIndex = 0;

    private Rigidbody2D _rb;
    private Animator _anim;
    private SpriteRenderer _sr;
    private Collider2D _col;
    private Transform _player;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _anim = GetComponent<Animator>();
        _sr = GetComponent<SpriteRenderer>();
        _col = GetComponent<Collider2D>();
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource != null) audioSource.spatialBlend = 0f;

        _currentHealth = maxHealth;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            _player = playerObj.transform;
        }

        GenerateRandomPuzzle();
    }

    private void Update()
    {
        if (_isDead || _isSliding || _isStunned || _isKnockedBack) return;

        if (_player == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                _player = playerObj.transform;
            }
            else
            {
                Patrol();
                return;
            }
        }

        float distToPlayer = Vector2.Distance(transform.position, _player.position);
        float yDiff = Mathf.Abs(_player.position.y - transform.position.y);

        float separationX = GetAllySeparationX();
        if (Mathf.Abs(separationX) > 0.01f)
        {
            _rb.velocity = new Vector2(separationX, _rb.velocity.y);
            SetWalking(true);
            return;
        }

        if (distToPlayer <= attackRange && yDiff <= verticalAttackTolerance && !_isOnCooldown)
        {
            FaceTarget(_player.position.x);
            StartCoroutine(SlideAttackRoutine());
        }
        else if (distToPlayer <= detectRange)
        {
            WalkTowardsPlayer();
        }
        else
        {
            Patrol();
        }
    }

    private void Patrol()
    {
        _patrolTimer += Time.deltaTime;
        if (_patrolTimer >= patrolTurnInterval || !IsGroundAhead())
        {
            _patrolTimer = 0f;
            SetFacing(-_facingDir);
        }

        _rb.velocity = new Vector2(_facingDir * patrolSpeed, _rb.velocity.y);
        SetWalking(true);
    }

    private void WalkTowardsPlayer()
    {
        FaceTarget(_player.position.x);

        if (!IsGroundAhead())
        {
            StopWalking();
            return;
        }

        _rb.velocity = new Vector2(_facingDir * walkSpeed, _rb.velocity.y);
        SetWalking(true);
    }

    private void StopWalking()
    {
        _rb.velocity = new Vector2(0f, _rb.velocity.y);
        SetWalking(false);
    }

    private float GetAllySeparationX()
    {
        Collider2D[] nearby = Physics2D.OverlapCircleAll(transform.position, allySeparationDistance);
        float pushX = 0f;
        foreach (Collider2D col in nearby)
        {
            if (col == _col || col.gameObject == gameObject) continue;
            if (col.GetComponent<PenguinEnemy>() != null || col.GetComponent<GoblinEnemy>() != null)
            {
                float diffX = transform.position.x - col.transform.position.x;
                if (Mathf.Abs(diffX) < 0.05f) diffX = (GetInstanceID() % 2 == 0) ? 0.5f : -0.5f;
                pushX += Mathf.Sign(diffX) * allySeparationSpeed;
            }
        }
        return Mathf.Clamp(pushX, -allySeparationSpeed, allySeparationSpeed);
    }

    private IEnumerator SlideAttackRoutine()
    {
        _isSliding = true;
        _isOnCooldown = true;
        _hasDealtSlideDamage = false;

        StopWalking();

        // Brief windup before sliding
        yield return new WaitForSeconds(slideWindupTime);
        if (_isDead) yield break;

        _anim.SetBool(slideBoolParam, true);
        PlaySound(slideSound);

        float elapsed = 0f;
        while (elapsed < slideDuration && !_isDead)
        {
            // Stop at ledge so penguin doesn't slide off into a pit
            if (!IsGroundAhead())
            {
                break;
            }

            _rb.velocity = new Vector2(_facingDir * slideSpeed, _rb.velocity.y);
            elapsed += Time.deltaTime;
            yield return null;
        }

        _rb.velocity = new Vector2(0f, _rb.velocity.y);
        _anim.SetBool(slideBoolParam, false);
        _isSliding = false;

        yield return new WaitForSeconds(attackCooldown);
        _isOnCooldown = false;
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        TryDealSlideDamage(collision.gameObject);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryDealSlideDamage(other.gameObject);
    }

    private void TryDealSlideDamage(GameObject target)
    {
        if (_isDead || !_isSliding || _hasDealtSlideDamage) return;
        if (!target.CompareTag("Player")) return;

        _hasDealtSlideDamage = true;
        target.SendMessage("TakeDamage", attackDamage, SendMessageOptions.DontRequireReceiver);
    }

    /// <summary>
    /// Called by player attacks/bullets to damage the penguin.
    /// Only deals damage when armor is broken via the puzzle system.
    /// </summary>
    public void TakeDamage(int damage)
    {
        if (_isDead) return;

        if (isBroken)
        {
            _currentHealth -= damage;
            PlaySound(hurtSound);

            if (_currentHealth <= 0)
            {
                Die();
            }
            else
            {
                StartCoroutine(HitFlashRoutine());
                StartCoroutine(KnockbackRoutine());
            }
        }
    }

    /// <summary>
    /// Called by elemental bullets to check if the recipe matches the penguin's puzzle.
    /// </summary>
    public bool CheckPuzzleBullet(string playerRecipe, int damage)
    {
        if (isBroken || _isDead) return false;

        if (playerRecipe == requiredRecipe)
        {
            StartCoroutine(BreakArmorRoutine());
            TakeDamage(damage);

            if (BuffManager.instance != null && BuffManager.instance.HasBuff("Bloodthirst"))
            {
                PlayerHealth playerHealth = FindObjectOfType<PlayerHealth>();
                if (playerHealth != null)
                {
                    playerHealth.Heal(1);
                }
            }

            return true;
        }

        return false;
    }

    public void SetTutorialWave(int waveNumber, int spawnIndex)
    {
        _currentWaveMode = waveNumber;
        _mySpawnIndex = spawnIndex;
        GenerateRandomPuzzle();
    }

    public void SetLoopDifficulty(bool isEndless, int currentLoop, int waveNumber)
    {
        if (!isEndless)
        {
            _currentHealth = maxHealth;
            return;
        }

        int endlessWaveCount = Mathf.Max(1, waveNumber - 3);
        int bonusHealth = (currentLoop * 5) + (endlessWaveCount * 3);
        maxHealth += bonusHealth;
        _currentHealth = maxHealth;
    }

    private void GenerateRandomPuzzle()
    {
        string[] elements = { "Fire", "Lightning", "Water" };
        List<string> puzzleList = new List<string>();

        if (_currentWaveMode == 1)
        {
            string singleElement = elements[_mySpawnIndex % 3];
            puzzleList.Add(singleElement);
            puzzleList.Add(singleElement);
            puzzleList.Add(singleElement);
        }
        else if (_currentWaveMode == 2)
        {
            string elementA = elements[Random.Range(0, 3)];
            string elementB;
            do { elementB = elements[Random.Range(0, 3)]; } while (elementB == elementA);

            puzzleList.Add(elementA);
            puzzleList.Add(elementA);
            puzzleList.Add(elementB);
        }
        else
        {
            string[] allElements = { "Fire", "Water", "Lightning" };
            puzzleList.Add(allElements[Random.Range(0, 3)]);
            puzzleList.Add(allElements[Random.Range(0, 3)]);
            puzzleList.Add(allElements[Random.Range(0, 3)]);
        }

        puzzleList.Sort();
        requiredRecipe = puzzleList[0] + puzzleList[1] + puzzleList[2];

        if (puzzleSlots != null && puzzleSlots.Length == 3)
        {
            for (int i = 0; i < puzzleSlots.Length; i++)
            {
                if (puzzleList[i] == "Fire") puzzleSlots[i].sprite = fireSprite;
                else if (puzzleList[i] == "Water") puzzleSlots[i].sprite = waterSprite;
                else if (puzzleList[i] == "Lightning") puzzleSlots[i].sprite = lightningSprite;
            }
        }

        if (puzzleCanvas != null) puzzleCanvas.SetActive(true);
    }

    private IEnumerator BreakArmorRoutine()
    {
        isBroken = true;
        if (puzzleCanvas != null) puzzleCanvas.SetActive(false);

        StartCoroutine(StunRoutine(stunDurationOnBreak));
        StartCoroutine(KnockbackRoutine());

        yield return new WaitForSeconds(breakDuration);

        if (!_isDead)
        {
            isBroken = false;
            GenerateRandomPuzzle();
        }
    }

    private IEnumerator StunRoutine(float duration)
    {
        _isStunned = true;
        _isSliding = false;
        SetWalking(false);
        _anim.SetBool(slideBoolParam, false);

        if (!_isKnockedBack)
        {
            _rb.velocity = new Vector2(0f, _rb.velocity.y);
        }

        yield return new WaitForSeconds(duration);
        _isStunned = false;
    }

    private IEnumerator KnockbackRoutine()
    {
        _isKnockedBack = true;
        float dir = _player != null ? Mathf.Sign(transform.position.x - _player.position.x) : -_facingDir;
        if (dir == 0f) dir = -_facingDir;

        _rb.velocity = new Vector2(dir * knockbackForce, knockbackUpward);
        yield return new WaitForSeconds(knockbackDuration);

        if (!_isDead)
        {
            _rb.velocity = new Vector2(0f, _rb.velocity.y);
        }
        _isKnockedBack = false;
    }

    private void Die()
    {
        _isDead = true;
        StopAllCoroutines();
        _sr.color = Color.white;
        if (puzzleCanvas != null) puzzleCanvas.SetActive(false);

        if (deathSound != null) SFX2D.Play(deathSound, 1f);

        SpawnDrops();

        _rb.velocity = Vector2.zero;
        _rb.simulated = false;
        if (_col != null) _col.enabled = false;

        SetWalking(false);
        _anim.SetBool(slideBoolParam, false);
        _anim.SetTrigger(dieTriggerParam);

        Destroy(gameObject, deathDestroyDelay);
    }

    private void SpawnDrops()
    {
        if (soulPrefab != null)
        {
            for (int i = 0; i < soulAmount; i++)
            {
                GameObject soul = Instantiate(soulPrefab, transform.position, Quaternion.identity);
                Rigidbody2D soulRb = soul.GetComponent<Rigidbody2D>();
                if (soulRb != null)
                {
                    Vector2 randomDir = new Vector2(Random.Range(-1f, 1f), Random.Range(0.5f, 1.5f));
                    soulRb.AddForce(randomDir * 5f, ForceMode2D.Impulse);
                }
            }
        }

        if (dropItems != null && dropItems.Length > 0 && Random.Range(0, 100) <= dropChance)
        {
            int randomItem = Random.Range(0, dropItems.Length);
            if (dropItems[randomItem] != null)
            {
                Instantiate(dropItems[randomItem], transform.position, Quaternion.identity);
            }
        }
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip == null) return;
        if (audioSource != null)
        {
            audioSource.spatialBlend = 0f;
            audioSource.PlayOneShot(clip);
        }
        else SFX2D.Play(clip, 1f);
    }

    private IEnumerator HitFlashRoutine()
    {
        _sr.color = Color.red;
        yield return new WaitForSeconds(0.1f);
        if (!_isDead)
        {
            _sr.color = Color.white;
        }
    }

    private void FaceTarget(float targetX)
    {
        SetFacing(targetX >= transform.position.x ? 1 : -1);
    }

    private void SetFacing(int newDir)
    {
        if (newDir != _facingDir)
        {
            _facingDir = newDir;
            _sr.flipX = _facingDir < 0;

            if (edgeCheck != null)
            {
                Vector3 pos = edgeCheck.localPosition;
                pos.x = Mathf.Abs(pos.x) * _facingDir;
                edgeCheck.localPosition = pos;
            }
        }
    }

    private bool IsGroundAhead()
    {
        if (edgeCheck == null) return true;
        Vector2 origin = new Vector2(edgeCheck.position.x, edgeCheck.position.y);
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, edgeCheckDistance, groundLayer);
        return hit.collider != null;
    }

    private void SetWalking(bool walking)
    {
        _anim.SetBool(walkBoolParam, walking);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        if (edgeCheck != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(edgeCheck.position, edgeCheck.position + Vector3.down * edgeCheckDistance);
        }
    }
}
