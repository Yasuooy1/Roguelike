using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ranged Goblin Archer enemy AI with Patrol, Ranged Arrow Attack,
/// Puzzle System, Knockback/Stun on Break, and Death.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Animator), typeof(SpriteRenderer))]
public class GoblinEnemy : MonoBehaviour
{
    [Header("Health & Armor")]
    [SerializeField] private int maxHealth = 25;
    [SerializeField] private float deathDestroyDelay = 1.5f;
    public bool isBroken = false;
    [SerializeField] private float breakDuration = 3f;

    [Header("Knockback & Stun")]
    [SerializeField] private float stunDurationOnBreak = 1.5f;
    [SerializeField] private float knockbackForce = 5f;
    [SerializeField] private float knockbackUpward = 3f;
    [SerializeField] private float knockbackDuration = 0.25f;

    [Header("Movement (Walk & Patrol)")]
    [SerializeField] private float patrolSpeed = 1.5f;
    [SerializeField] private float walkSpeed = 2.5f;
    [SerializeField] private float detectRange = 10f;
    [SerializeField] private float patrolTurnInterval = 3f;
    [SerializeField] private float allySeparationDistance = 2.0f;
    [SerializeField] private float allySeparationSpeed = 2.2f;
    [SerializeField] private Transform edgeCheck;
    [SerializeField] private float edgeCheckDistance = 0.8f;
    [SerializeField] private LayerMask groundLayer;

    [Header("Ranged Arrow Attack")]
    [SerializeField] private float attackRange = 7f;
    [SerializeField] private float retreatDistance = 2.5f;
    [SerializeField] private GameObject arrowPrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private float arrowSpeed = 7f;
    [SerializeField] private float attackWindupTime = 0.5f;
    [SerializeField] private float attackCooldown = 2.5f;

    [Header("Puzzle System")]
    public string requiredRecipe;
    public GameObject puzzleCanvas;
    public Image[] puzzleSlots;
    public Sprite fireSprite;
    public Sprite waterSprite;
    public Sprite lightningSprite;

    [Header("Animator Parameter Names")]
    [SerializeField] private string walkBoolParam = "isWalking";
    [SerializeField] private string attackTriggerParam = "Attack";
    [SerializeField] private string dieTriggerParam = "Die";

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip bowDrawSound;
    public AudioClip bowShootSound;
    public AudioClip hurtSound;
    public AudioClip deathSound;

    [Header("Drop System")]
    public GameObject[] dropItems;
    [Range(0, 100)] public int dropChance = 30;
    public GameObject soulPrefab;
    public int soulAmount = 3;

    private int _currentHealth;
    private bool _isDead;
    private bool _isAttacking;
    private bool _isOnCooldown;
    private bool _isStunned;
    private bool _isKnockedBack;
    private int _facingDir = 1; // 1 = right, -1 = left
    private float _patrolTimer;
    private Vector2 _lockedTargetPos;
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
        if (_isDead || _isAttacking || _isStunned || _isKnockedBack) return;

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

        // ดันตัวห่างจากกอบลินตัวอื่นเพื่อไม่ให้ยืนซ้อนกัน (กัน UI พัซเซิลทับกันและยิงซ้อนกัน)
        float separationX = GetAllySeparationX();
        if (Mathf.Abs(separationX) > 0.01f)
        {
            _rb.velocity = new Vector2(separationX, _rb.velocity.y);
            SetWalking(true);
            return;
        }

        if (distToPlayer <= retreatDistance)
        {
            RetreatFromPlayer();
        }
        else if (distToPlayer <= attackRange)
        {
            FaceTarget(_player.position.x);
            StopWalking();

            if (!_isOnCooldown)
            {
                StartCoroutine(ShootArrowRoutine());
            }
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

    private void RetreatFromPlayer()
    {
        int awayDir = _player.position.x >= transform.position.x ? -1 : 1;
        SetFacing(awayDir);

        if (!IsGroundAhead())
        {
            FaceTarget(_player.position.x);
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

    private IEnumerator ShootArrowRoutine()
    {
        _isAttacking = true;
        _isOnCooldown = true;

        StopWalking();
        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        _lockedTargetPos = _player != null ? (Vector2)_player.position : (Vector2)spawnPos + Vector2.right * _facingDir;
        _anim.SetTrigger(attackTriggerParam);
        PlaySound(bowDrawSound);

        yield return new WaitForSeconds(attackWindupTime);
        if (_isDead || _isStunned)
        {
            _isAttacking = false;
            _isOnCooldown = false;
            yield break;
        }

        SpawnArrow();
        _isAttacking = false;

        yield return new WaitForSeconds(Mathf.Max(0.8f, attackCooldown + Random.Range(-0.35f, 0.35f)));
        _isOnCooldown = false;
    }

    private float GetAllySeparationX()
    {
        Collider2D[] nearby = Physics2D.OverlapCircleAll(transform.position, allySeparationDistance);
        float pushX = 0f;
        foreach (Collider2D col in nearby)
        {
            if (col == _col || col.gameObject == gameObject) continue;
            if (col.GetComponent<GoblinEnemy>() != null || col.GetComponent<PenguinEnemy>() != null)
            {
                float diffX = transform.position.x - col.transform.position.x;
                if (Mathf.Abs(diffX) < 0.05f) diffX = (GetInstanceID() % 2 == 0) ? 0.5f : -0.5f;
                pushX += Mathf.Sign(diffX) * allySeparationSpeed;
            }
        }
        return Mathf.Clamp(pushX, -allySeparationSpeed, allySeparationSpeed);
    }

    private void SpawnArrow()
    {
        if (arrowPrefab == null) return;

        PlaySound(bowShootSound);
        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        Vector2 dir = (_lockedTargetPos - (Vector2)spawnPos).normalized;

        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        GameObject arrow = Instantiate(arrowPrefab, spawnPos, Quaternion.Euler(0f, 0f, angle));

        Rigidbody2D arrowRb = arrow.GetComponent<Rigidbody2D>();
        if (arrowRb != null)
        {
            arrowRb.velocity = dir * arrowSpeed;
        }
    }

    /// <summary>
    /// Called by player attacks/bullets to damage the goblin.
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
    /// Called by elemental bullets to check if the recipe matches the goblin's puzzle.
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
        _isAttacking = false;
        SetWalking(false);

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

            if (firePoint != null)
            {
                Vector3 pos = firePoint.localPosition;
                pos.x = Mathf.Abs(pos.x) * _facingDir;
                firePoint.localPosition = pos;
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

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, retreatDistance);

        if (edgeCheck != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(edgeCheck.position, edgeCheck.position + Vector3.down * edgeCheckDistance);
        }
    }
}
