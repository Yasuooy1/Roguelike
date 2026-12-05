using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ice Golem Boss AI with Idle, Walk, Heavy Melee Attack,
/// Puzzle System, Knockback/Stun on Break, and Death.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Animator), typeof(SpriteRenderer))]
public class IceGolemBoss : MonoBehaviour
{
    [Header("Boss Identity & Health")]
    public string bossName = "Frost Titan Golem";
    [SerializeField] private int maxHealth = 150;
    [SerializeField] private float introFreezeDuration = 2.5f;
    [SerializeField] private float deathDestroyDelay = 1.5f;
    public bool isBroken = false;
    [SerializeField] private float breakDuration = 4f;

    [Header("Audio & Music")]
    public AudioSource bossAudio;
    public AudioClip bossMusic;
    [Range(0f, 1f)] public float bossMusicVolume = 0.45f;
    public AudioClip attackSound;
    public AudioClip slamSound;
    public AudioClip throwSound;
    public AudioClip cloudSound;
    public AudioClip shieldSound;
    public AudioClip hurtSound;
    public AudioClip deathSound;
    public AudioClip victorySound;

    [Header("Knockback & Stun")]
    [SerializeField] private float stunDurationOnBreak = 1.5f;
    [SerializeField] private float knockbackForce = 3f;
    [SerializeField] private float knockbackUpward = 2f;
    [SerializeField] private float knockbackDuration = 0.2f;

    [Header("Movement (Idle & Walk)")]
    [SerializeField] private float walkSpeed = 2.4f;
    [SerializeField] private float detectRange = 12f;
    [SerializeField] private Transform edgeCheck;
    [SerializeField] private float edgeCheckDistance = 1f;
    [SerializeField] private LayerMask groundLayer;

    [Header("Melee Attack")]
    [SerializeField] private float attackRange = 2.8f;
    [SerializeField] private float attackHitDelay = 0.35f;
    [SerializeField] private float attackCooldown = 2f;
    [SerializeField] private int attackDamage = 1;
    [SerializeField] private Transform attackPoint;
    [SerializeField] private float attackHitRadius = 2.4f;

    [Header("Boss Skills (Single-Phase Rotation)")]
    [SerializeField] private float skillRange = 8f;
    [SerializeField] private float skillCooldown = 4.5f;
    [SerializeField] private GameObject iceSpikePrefab;
    [SerializeField] private int spikeCount = 4;
    [SerializeField] private float spikeSpacing = 1.5f;
    [SerializeField] private float spikeSpawnDelay = 0.12f;
    [SerializeField] private float spikeGroundOffsetY = 0.6f;

    [Header("Attack Warning Telegraphs")]
    [SerializeField] private GameObject warningPrefab;
    [SerializeField] private float slamWarningDuration = 0.5f;

    [SerializeField] private GameObject iceProjectilePrefab;
    [SerializeField] private Transform throwPoint;
    [SerializeField] private float iceThrowSpeed = 8f;

    [Header("Ice Cloud Skill")]
    [SerializeField] private GameObject iceCloudPrefab;
    [SerializeField] private GameObject cloudBulletPrefab;
    [SerializeField] private float cloudHeightAbovePlayer = 4.5f;
    [SerializeField] private float cloudStartDelay = 0.6f;
    [SerializeField] private int cloudShotCount = 3;
    [SerializeField] private float cloudShotInterval = 0.65f;
    [SerializeField] private float cloudBulletSpeed = 5.5f;

    [Header("Anti-Kite (Foot Spike Trap & Meltable Ice Wall)")]
    [SerializeField] private GameObject iceWallPrefab;
    [SerializeField] private float kiteTriggerDistance = 4f;
    [SerializeField] private float backstepWarningDuration = 0.65f;
    [SerializeField] private float iceWallBehindDistance = 2.0f;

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
    [SerializeField] private string slamTriggerParam = "Slam";
    [SerializeField] private string castTriggerParam = "Cast";
    [SerializeField] private string shieldBoolParam = "isShielded";
    [SerializeField] private string dieTriggerParam = "Die";

    [Header("Drop System")]
    public GameObject[] dropItems;
    [Range(0, 100)] public int dropChance = 100;
    public GameObject soulPrefab;
    public int soulAmount = 15;

    private int _currentHealth;
    private bool _isDead;
    private bool _isInIntro;
    private bool _isAttacking;
    private bool _isOnCooldown;
    private bool _isStunned;
    private bool _isKnockedBack;
    private float _nextSkillTime;
    private int _lastSkillIndex = -1;
    private int _facingDir = 1; // 1 = right, -1 = left

    private Rigidbody2D _rb;
    private Animator _anim;
    private SpriteRenderer _sr;
    private Collider2D _col;
    private Transform _player;
    private PlayerHealth _playerHealth;
    private Coroutine _breakCoroutine;
    private readonly List<AudioSource> _pausedBgmSources = new List<AudioSource>();
    private AudioSource _bossMusicSource;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _anim = GetComponent<Animator>();
        _sr = GetComponent<SpriteRenderer>();
        _col = GetComponent<Collider2D>();
        if (bossAudio == null) bossAudio = GetComponent<AudioSource>();
        if (bossAudio != null) bossAudio.spatialBlend = 0f;

        _currentHealth = maxHealth;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            _player = playerObj.transform;
            IgnorePlayerBodyCollision(playerObj);
        }

        GenerateRandomPuzzle();
    }

    private void Start()
    {
        if (BossHealthUI.instance != null)
        {
            BossHealthUI.instance.ShowBossUI(maxHealth, bossName);
        }

        SwitchToBossMusic();

        if (introFreezeDuration > 0f)
        {
            StartCoroutine(IntroPoseRoutine());
        }
    }

    private IEnumerator IntroPoseRoutine()
    {
        _isInIntro = true;
        StopWalking();
        yield return new WaitForSeconds(introFreezeDuration);
        _isInIntro = false;
    }

    private void SwitchToBossMusic()
    {
        if (bossMusic == null)
        {
            Debug.LogWarning("[IceGolemBoss] Boss Music clip is NOT assigned on the prefab!");
            return;
        }

        // Pause ALL existing playing BGM/looping AudioSources in the scene (no overlap!)
        _pausedBgmSources.Clear();
        AudioSource[] allSources = FindObjectsOfType<AudioSource>(true);
        foreach (AudioSource src in allSources)
        {
            if (src != null && src != bossAudio && src != _bossMusicSource && src.isPlaying && (src.loop || src.CompareTag("BGM")))
            {
                src.Pause();
                _pausedBgmSources.Add(src);
            }
        }

        // Play bossMusic on a clean 2D AudioSource
        _bossMusicSource = gameObject.AddComponent<AudioSource>();
        _bossMusicSource.clip = bossMusic;
        _bossMusicSource.loop = true;
        _bossMusicSource.spatialBlend = 0f;
        _bossMusicSource.volume = bossMusicVolume;
        _bossMusicSource.playOnAwake = false;
        _bossMusicSource.Play();
    }

    private void Update()
    {
        if (_isDead) return;

        // Stop boss music if player is dead / game over
        if (_bossMusicSource != null && _bossMusicSource.isPlaying && _player != null)
        {
            if (_playerHealth == null) _playerHealth = _player.GetComponent<PlayerHealth>();
            if (_playerHealth != null && _playerHealth.currentHealth <= 0)
            {
                StopBossMusicAndRestoreBgm(restoreBgm: false);
            }
        }

        if (_isInIntro || _isAttacking || _isStunned || _isKnockedBack) return;

        if (_player == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                _player = playerObj.transform;
                IgnorePlayerBodyCollision(playerObj);
            }
            else
            {
                StopWalking();
                return;
            }
        }

        float distToPlayer = Vector2.Distance(transform.position, _player.position);
        bool canUseSkill = Time.time >= _nextSkillTime;

        if (distToPlayer <= attackRange)
        {
            FaceTarget(_player.position.x);
            StopWalking();

            if (!_isOnCooldown)
            {
                if (canUseSkill && Random.value < 0.3f)
                {
                    ResetSkillCooldown();
                    StartCoroutine(GroundSlamSpikesRoutine());
                }
                else
                {
                    StartCoroutine(MeleeAttackRoutine());
                }
            }
        }
        else if (distToPlayer <= skillRange && !_isOnCooldown && canUseSkill)
        {
            FaceTarget(_player.position.x);
            StopWalking();
            ResetSkillCooldown();
            StartCoroutine(ChooseAttackRoutine(inMeleeRange: false));
        }
        else if (distToPlayer <= detectRange)
        {
            WalkTowardsPlayer();
        }
        else
        {
            StopWalking();
        }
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

    private IEnumerator ChooseAttackRoutine(bool inMeleeRange)
    {
        if (inMeleeRange)
        {
            yield return StartCoroutine(MeleeAttackRoutine());
            yield break;
        }

        // Pick randomly among skills without repeating the exact same skill back-to-back.
        // When the player is kiting far away, include Anti-Kite Backstep Spikes + Meltable Ice Wall!
        bool playerIsKiting = _player != null && Vector2.Distance(transform.position, _player.position) >= kiteTriggerDistance;
        int skillCount = playerIsKiting ? 4 : 3;

        int skillIndex = Random.Range(0, skillCount);
        if (skillIndex == _lastSkillIndex)
        {
            skillIndex = (skillIndex + Random.Range(1, skillCount)) % skillCount;
        }
        _lastSkillIndex = skillIndex;

        if (skillIndex == 0)
            yield return StartCoroutine(GroundSlamSpikesRoutine());
        else if (skillIndex == 1)
            yield return StartCoroutine(IceThrowRoutine());
        else if (skillIndex == 2)
            yield return StartCoroutine(IceCloudRoutine());
        else
            yield return StartCoroutine(AntiKiteTrapAndWallRoutine());
    }

    private float GetCooldown()
    {
        return attackCooldown;
    }

    private void ResetSkillCooldown()
    {
        _nextSkillTime = Time.time + skillCooldown;
    }

    private IEnumerator MeleeAttackRoutine()
    {
        _isAttacking = true;
        _isOnCooldown = true;

        StopWalking();
        _anim.SetTrigger(attackTriggerParam);

        if (warningPrefab != null)
        {
            Vector2 hitCenter = attackPoint != null
                ? (Vector2)attackPoint.position
                : (Vector2)transform.position + Vector2.right * (_facingDir * 1.4f);
            SpawnWarningPrefab(hitCenter, new Vector2(attackHitRadius * 2f, attackHitRadius * 1.6f), attackHitDelay);
        }

        yield return new WaitForSeconds(attackHitDelay);
        if (_isDead || _isStunned)
        {
            _isAttacking = false;
            _isOnCooldown = false;
            yield break;
        }

        PerformMeleeHit();
        PlaySound(attackSound);
        _isAttacking = false;

        yield return new WaitForSeconds(GetCooldown());
        _isOnCooldown = false;
    }

    private IEnumerator GroundSlamSpikesRoutine()
    {
        _isAttacking = true;
        _isOnCooldown = true;

        StopWalking();
        TriggerAnimOrFallback(slamTriggerParam, attackTriggerParam);

        float groundY = (_col != null ? _col.bounds.min.y : transform.position.y) + spikeGroundOffsetY;
        float totalLength = Mathf.Max(1.5f, spikeCount * spikeSpacing);
        if (warningPrefab != null)
        {
            float startX = transform.position.x + (_facingDir * 1.6f);
            float centerX = startX + (_facingDir * (totalLength * 0.5f - spikeSpacing * 0.5f));
            SpawnWarningPrefab(new Vector2(centerX, groundY), new Vector2(totalLength, 1.4f), slamWarningDuration);
        }

        yield return new WaitForSeconds(Mathf.Max(attackHitDelay, slamWarningDuration));
        if (_isDead || _isStunned)
        {
            _isAttacking = false;
            _isOnCooldown = false;
            yield break;
        }

        if (iceSpikePrefab != null)
        {
            PlaySound(slamSound != null ? slamSound : attackSound);
            Vector3 startPos = new Vector3(transform.position.x + (_facingDir * 1.6f), groundY, 0f);
            for (int i = 0; i < spikeCount; i++)
            {
                if (_isDead) break;
                Vector3 spawnPos = startPos + Vector3.right * (_facingDir * i * spikeSpacing);
                GameObject spike = Instantiate(iceSpikePrefab, spawnPos, Quaternion.identity);
                Destroy(spike, 2f);
                yield return new WaitForSeconds(spikeSpawnDelay);
            }
        }

        _isAttacking = false;
        yield return new WaitForSeconds(GetCooldown());
        _isOnCooldown = false;
    }

    private IEnumerator IceThrowRoutine()
    {
        _isAttacking = true;
        _isOnCooldown = true;

        StopWalking();
        TriggerAnimOrFallback(castTriggerParam, attackTriggerParam);

        Vector3 spawnPos = throwPoint != null
            ? throwPoint.position
            : transform.position + new Vector3(_facingDir * 1.4f, 0.8f, 0f);

        if (warningPrefab != null)
        {
            SpawnWarningPrefab(spawnPos, new Vector2(1.5f, 1.5f), attackHitDelay);
        }

        yield return new WaitForSeconds(attackHitDelay);
        if (_isDead || _isStunned)
        {
            _isAttacking = false;
            _isOnCooldown = false;
            yield break;
        }

        if (iceProjectilePrefab != null && _player != null)
        {
            PlaySound(throwSound != null ? throwSound : attackSound);
            spawnPos = throwPoint != null
                ? throwPoint.position
                : transform.position + new Vector3(_facingDir * 1.4f, 0.8f, 0f);
            GameObject proj = Instantiate(iceProjectilePrefab, spawnPos, Quaternion.identity);
            IgnoreProjectileCollision(proj);

            RollingIceBall rollingBall = proj.GetComponent<RollingIceBall>();
            if (rollingBall != null)
            {
                rollingBall.Launch(_facingDir, iceThrowSpeed);
            }
            else
            {
                Vector2 dir = ((Vector2)_player.position - (Vector2)spawnPos).normalized;
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                proj.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                Rigidbody2D projRb = proj.GetComponent<Rigidbody2D>();
                if (projRb != null)
                {
                    projRb.velocity = dir * iceThrowSpeed;
                }
            }
            Destroy(proj, 4f);
        }

        _isAttacking = false;
        yield return new WaitForSeconds(GetCooldown());
        _isOnCooldown = false;
    }

    private IEnumerator IceCloudRoutine()
    {
        _isAttacking = true;
        _isOnCooldown = true;

        StopWalking();
        TriggerAnimOrFallback(castTriggerParam, attackTriggerParam);

        Vector3 spawnPos = _player != null
            ? _player.position + Vector3.up * cloudHeightAbovePlayer
            : transform.position + Vector3.up * cloudHeightAbovePlayer;

        if (warningPrefab != null)
        {
            SpawnWarningPrefab(spawnPos, new Vector2(2.4f, 1.2f), attackHitDelay);
        }

        yield return new WaitForSeconds(attackHitDelay);
        if (_isDead || _isStunned)
        {
            _isAttacking = false;
            _isOnCooldown = false;
            yield break;
        }

        GameObject cloud = iceCloudPrefab != null
            ? Instantiate(iceCloudPrefab, spawnPos, Quaternion.identity)
            : null;

        PlaySound(cloudSound);
        StartCoroutine(CloudFireRoutine(cloud, spawnPos));

        _isAttacking = false;
        yield return new WaitForSeconds(GetCooldown());
        _isOnCooldown = false;
    }

    private IEnumerator CloudFireRoutine(GameObject cloud, Vector3 fallbackPos)
    {
        yield return new WaitForSeconds(cloudStartDelay);

        GameObject bulletPrefab = cloudBulletPrefab != null ? cloudBulletPrefab : iceProjectilePrefab;

        for (int i = 0; i < cloudShotCount; i++)
        {
            if (_isDead) break;

            Vector3 origin = cloud != null ? cloud.transform.position : fallbackPos;
            if (bulletPrefab != null)
            {
                Vector2 dir = _player != null
                    ? ((Vector2)_player.position - (Vector2)origin).normalized
                    : Vector2.down;

                GameObject bullet = Instantiate(bulletPrefab, origin, Quaternion.identity);
                IgnoreProjectileCollision(bullet);
                RollingIceBall rollingBall = bullet.GetComponent<RollingIceBall>();
                if (rollingBall != null)
                {
                    rollingBall.LaunchAimedThenRoll(dir, cloudBulletSpeed);
                }
                else
                {
                    float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                    bullet.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                    Rigidbody2D bulletRb = bullet.GetComponent<Rigidbody2D>();
                    if (bulletRb != null)
                    {
                        bulletRb.velocity = dir * cloudBulletSpeed;
                    }
                }
                Destroy(bullet, 4.5f);
            }

            if (i < cloudShotCount - 1)
            {
                yield return new WaitForSeconds(cloudShotInterval);
            }
        }

        if (cloud != null)
        {
            Destroy(cloud, 0.4f);
        }
    }

    /// <summary>
    /// Anti-Kite skill: warns and erupts 2 ice spikes at/behind the kiting player,
    /// plus raises a solid Meltable Ice Wall behind them (requires Fire to melt!).
    /// Reuses iceSpikePrefab so zero extra Inspector setup is needed.
    /// </summary>
    private IEnumerator AntiKiteTrapAndWallRoutine()
    {
        _isAttacking = true;
        _isOnCooldown = true;

        StopWalking();
        TriggerAnimOrFallback(slamTriggerParam, attackTriggerParam);

        float groundY = (_col != null ? _col.bounds.min.y : transform.position.y) + spikeGroundOffsetY;
        float playerX = _player != null ? _player.position.x : transform.position.x + _facingDir * 5f;
        float awayFromBossDir = playerX >= transform.position.x ? 1f : -1f;

        // 3 tight spikes centered directly under the player's feet (forces Jump or Dash out!)
        Vector3 spikeLeft = new Vector3(playerX - 1.1f, groundY, 0f);
        Vector3 spikeMid = new Vector3(playerX, groundY, 0f);
        Vector3 spikeRight = new Vector3(playerX + 1.1f, groundY, 0f);
        Vector3 wallPos = new Vector3(playerX + awayFromBossDir * iceWallBehindDistance, groundY + 0.5f, 0f);

        if (warningPrefab != null)
        {
            SpawnWarningPrefab(new Vector2(playerX, groundY), new Vector2(3.6f, 1.5f), backstepWarningDuration);
            SpawnWarningPrefab(wallPos, new Vector2(1.2f, 2.6f), backstepWarningDuration);
        }

        yield return new WaitForSeconds(backstepWarningDuration);
        if (_isDead || _isStunned)
        {
            _isAttacking = false;
            _isOnCooldown = false;
            yield break;
        }

        PlaySound(slamSound != null ? slamSound : attackSound);

        if (iceSpikePrefab != null)
        {
            // 1. Erupt all 3 foot-trap spikes simultaneously at uniform scale & height
            Destroy(Instantiate(iceSpikePrefab, spikeLeft, Quaternion.identity), 2f);
            Destroy(Instantiate(iceSpikePrefab, spikeMid, Quaternion.identity), 2f);
            Destroy(Instantiate(iceSpikePrefab, spikeRight, Quaternion.identity), 2f);
        }

        // 2. Spawn Meltable Ice Wall behind the player (uses Prefab if assigned, otherwise auto-generates)
        GameObject wall;
        if (iceWallPrefab != null)
        {
            wall = Instantiate(iceWallPrefab, wallPos, Quaternion.identity);
            if (wall.GetComponent<MeltableIceWall>() == null)
            {
                wall.AddComponent<MeltableIceWall>();
            }
        }
        else
        {
            wall = MeltableIceWall.CreateWall(wallPos, 1.1f, 3.0f);
        }
        IgnoreProjectileCollision(wall);

        _isAttacking = false;
        yield return new WaitForSeconds(GetCooldown());
        _isOnCooldown = false;
    }

    private void PerformMeleeHit()
    {
        Vector2 hitCenter = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position + Vector2.right * _facingDir;
        Collider2D[] hits = Physics2D.OverlapCircleAll(hitCenter, attackHitRadius);
        foreach (Collider2D hit in hits)
        {
            if (hit.CompareTag("Player"))
            {
                hit.SendMessage("TakeDamage", attackDamage, SendMessageOptions.DontRequireReceiver);
                break;
            }
        }
    }

    /// <summary>
    /// Called by player attacks/bullets to damage the boss.
    /// Only deals damage when armor is broken via the puzzle system.
    /// </summary>
    public void TakeDamage(int damage)
    {
        if (_isDead) return;

        if (isBroken)
        {
            _currentHealth = Mathf.Max(0, _currentHealth - damage);
            PlaySound(hurtSound);

            if (BossHealthUI.instance != null)
            {
                BossHealthUI.instance.UpdateHealth(_currentHealth);
            }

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
    /// Called by elemental bullets to check if the recipe matches the boss's puzzle.
    /// </summary>
    public bool CheckPuzzleBullet(string playerRecipe, int damage)
    {
        if (isBroken || _isDead) return false;

        if (playerRecipe == requiredRecipe)
        {
            if (_breakCoroutine != null) StopCoroutine(_breakCoroutine);
            _breakCoroutine = StartCoroutine(BreakArmorRoutine());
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

    public void SetLoopDifficulty(bool isEndless, int currentLoop)
    {
        if (!isEndless)
        {
            _currentHealth = maxHealth;
            return;
        }

        int bonusHealth = currentLoop * 30;
        maxHealth += bonusHealth;
        _currentHealth = maxHealth;

        if (BossHealthUI.instance != null)
        {
            BossHealthUI.instance.ShowBossUI(maxHealth, bossName);
        }
    }

    private void GenerateRandomPuzzle()
    {
        string[] allElements = { "Fire", "Water", "Lightning" };
        List<string> puzzleList = new List<string>
        {
            allElements[Random.Range(0, 3)],
            allElements[Random.Range(0, 3)],
            allElements[Random.Range(0, 3)]
        };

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
        _breakCoroutine = null;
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

        if (BossHealthUI.instance != null)
        {
            BossHealthUI.instance.HideBossUI();
        }

        StopBossMusicAndRestoreBgm(restoreBgm: true);

        if (deathSound != null) SFX2D.Play(deathSound, 1f);
        if (victorySound != null) SFX2D.Play(victorySound, 1f);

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
                    Vector2 randomDir = new Vector2(Random.Range(-1.2f, 1.2f), Random.Range(0.6f, 1.8f));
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

    private void OnDestroy()
    {
        StopBossMusicAndRestoreBgm(restoreBgm: false);
    }

    private void StopBossMusicAndRestoreBgm(bool restoreBgm)
    {
        if (_bossMusicSource != null)
        {
            _bossMusicSource.Stop();
        }

        if (restoreBgm)
        {
            foreach (AudioSource src in _pausedBgmSources)
            {
                if (src != null) src.UnPause();
            }
        }
        _pausedBgmSources.Clear();
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip == null) return;
        if (bossAudio != null)
        {
            bossAudio.spatialBlend = 0f;
            bossAudio.PlayOneShot(clip);
        }
        else
        {
            SFX2D.Play(clip, 1f);
        }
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

            if (attackPoint != null)
            {
                Vector3 pos = attackPoint.localPosition;
                pos.x = Mathf.Abs(pos.x) * _facingDir;
                attackPoint.localPosition = pos;
            }

            if (throwPoint != null)
            {
                Vector3 pos = throwPoint.localPosition;
                pos.x = Mathf.Abs(pos.x) * _facingDir;
                throwPoint.localPosition = pos;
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

    private void SpawnWarningPrefab(Vector2 center, Vector2 size, float duration)
    {
        if (warningPrefab == null) return;

        GameObject warnObj = Instantiate(warningPrefab, new Vector3(center.x, center.y, 0f), Quaternion.identity);
        warnObj.transform.localScale = new Vector3(size.x, size.y, 1f);
        Destroy(warnObj, duration);
    }

    private void IgnoreProjectileCollision(GameObject proj)
    {
        if (_col == null || proj == null) return;
        Collider2D[] projCols = proj.GetComponentsInChildren<Collider2D>();
        foreach (Collider2D pCol in projCols)
        {
            if (pCol != null)
            {
                Physics2D.IgnoreCollision(_col, pCol, true);
            }
        }
    }

    private void IgnorePlayerBodyCollision(GameObject playerObj)
    {
        if (_col == null || playerObj == null) return;
        Collider2D[] playerCols = playerObj.GetComponentsInChildren<Collider2D>();
        foreach (Collider2D pCol in playerCols)
        {
            if (pCol != null && !pCol.isTrigger)
            {
                Physics2D.IgnoreCollision(_col, pCol, true);
            }
        }
    }

    private void SetWalking(bool walking)
    {
        _anim.SetBool(walkBoolParam, walking);
    }

    private void TriggerAnimOrFallback(string primaryTrigger, string fallbackTrigger)
    {
        if (HasAnimatorParam(primaryTrigger, AnimatorControllerParameterType.Trigger))
        {
            if (HasAnimatorParam(fallbackTrigger, AnimatorControllerParameterType.Trigger))
            {
                _anim.ResetTrigger(fallbackTrigger);
            }
            _anim.SetTrigger(primaryTrigger);
        }
        else if (HasAnimatorParam(fallbackTrigger, AnimatorControllerParameterType.Trigger))
        {
            _anim.SetTrigger(fallbackTrigger);
        }
    }

    private void SetBoolIfExists(string paramName, bool value)
    {
        if (HasAnimatorParam(paramName, AnimatorControllerParameterType.Bool))
        {
            _anim.SetBool(paramName, value);
        }
    }

    private bool HasAnimatorParam(string paramName, AnimatorControllerParameterType type)
    {
        if (_anim == null || string.IsNullOrEmpty(paramName)) return false;
        foreach (AnimatorControllerParameter p in _anim.parameters)
        {
            if (p.name == paramName && p.type == type) return true;
        }
        return false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        Vector2 hitCenter = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position + Vector2.right * _facingDir;
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(hitCenter, attackHitRadius);

        if (edgeCheck != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(edgeCheck.position, edgeCheck.position + Vector3.down * edgeCheckDistance);
        }
    }
}
