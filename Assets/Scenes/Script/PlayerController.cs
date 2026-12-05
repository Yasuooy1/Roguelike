using System.Collections;
using Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 8f;
    public float jumpForce = 17.3f;

    [Header("Jump UX (ความสมูทระดับโปร)")]
    public float fallMultiplier = 3.5f;
    public float lowJumpMultiplier = 4f;
    public float coyoteTime = 0.15f;
    private float coyoteTimeCounter;
    public float jumpBufferTime = 0.15f;
    private float jumpBufferCounter;

    [Header("Ground Detection")]
    public Transform groundCheck;
    public float groundCheckRadius = 0.2f;
    public LayerMask groundLayer;

    [Header("Knockback System")]
    public float knockbackForceX = 10f;
    public float knockbackForceY = 5f;
    public float knockbackDuration = 0.2f;
    private bool isKnockedBack = false;

    [Header("Magic Teleport (Blink)")]
    public float teleportDistance = 4f;
    public float teleportCooldown = 1f;
    public float blinkVanishDuration = 0.08f;
    public float blinkCameraLeadDuration = 0.16f;
    public float blinkPostArrivalLock = 0.10f;
    public float blinkWallOffset = 0.6f;
    public Color blinkEffectColor = new Color(0.55f, 0.9f, 1f, 1f);
    public GameObject blinkDepartureVfxPrefab;
    public GameObject blinkArrivalVfxPrefab;
    private float nextTeleportTime = 0f;
    private bool isBlinking = false;

    [Header("I-Frames Status")]
    public bool isInvincible = false;
    public bool isActionLocked = false;

    private Rigidbody2D rb;
    private SpriteRenderer playerSprite;
    private float horizontalInput;
    private bool isGrounded;
    public Animator anim;

    private GameObject blinkCameraAnchor;
    private CinemachineVirtualCamera activePlayerVcam;
    private CinemachineFramingTransposer activeTransposer;
    private Transform savedCamFollow;
    private float savedXDamping;
    private float savedYDamping;
    private float savedDeadZoneW;
    private float savedDeadZoneH;
    private float savedLookaheadTime;
    private bool hasSavedCamState = false;
    private float savedGravityScale = 3f;
    private bool hasSavedGravity = false;

    private static Sprite cachedSoftGlowSprite;
    private static Sprite cachedRingSprite;
    private static Material cachedLineMaterial;

    [Header("ระบบเสียงเคลื่อนไหว")]
    public AudioSource audioSource;
    public AudioSource walkAudioSource;
    public AudioClip walkSound;
    public AudioClip jumpSound;
    public AudioClip highJumpSound;
    public AudioClip blinkSound;
    public float walkSoundRate = 0.3f;
    private float nextWalkSoundTime = 0f;
    public AudioClip landingSound;
    private bool wasGrounded;
    private Vector2 moveInput;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        playerSprite = GetComponent<SpriteRenderer>();
        savedGravityScale = rb.gravityScale;
    }

    void OnDisable()
    {
        CleanupBlinkState();
    }

    void OnDestroy()
    {
        CleanupBlinkState();
        if (blinkCameraAnchor != null)
        {
            Destroy(blinkCameraAnchor);
        }
    }

    public void OnMove(InputValue value)
    {
        if (Time.timeScale == 0f)
        {
            moveInput = Vector2.zero;
            return;
        }
        moveInput = value.Get<Vector2>();
    }

    public void OnJump(InputValue value)
    {
        if (isActionLocked || isBlinking || Time.timeScale == 0f) return;
        if (value.isPressed)
        {
            jumpBufferCounter = jumpBufferTime;
        }
        else if (rb.velocity.y > 0f)
        {
            rb.velocity = new Vector2(rb.velocity.x, rb.velocity.y * 0.5f);
            coyoteTimeCounter = 0f;
        }
    }

    public void OnDash(InputValue value)
    {
        if (isActionLocked || isBlinking || Time.timeScale == 0f) return;

        if (value.isPressed && Time.time >= nextTeleportTime)
        {
            StartCoroutine(TeleportSequence());
        }
    }

    /*public void OnFire(InputValue value)
    {
        if (isActionLocked || isBlinking || Time.timeScale == 0f) return;
        if (value.isPressed && !isKnockedBack)
        {
            // สั่งเล่นท่าสะบัดไม้กายสิทธิ์เท่านั้น (ยังไม่เสกกระสุน)
            if (anim != null) anim.SetTrigger("Attack");
        }
    }*/

    // ==========================================
    //  ฟังก์ชันเสกกระสุน (เรียกโดย Animation Event)
    // ==========================================
    public void TriggerMagicShoot()
    {
        // โค้ดสำหรับเสกกระสุนของคุณอาร์มจะมาใส่ที่นี่ครับ
        // เช่น Instantiate(bulletPrefab, firePoint.position, firePoint.rotation);

        Debug.Log("เสกกระสุนออกไปในเฟรมที่กำหนด!");
    }

    void Update()
    {
        if (isKnockedBack || isBlinking) return;

        horizontalInput = moveInput.x;
        if (isActionLocked)
        {
            horizontalInput = 0;
        }

        if (anim != null) anim.SetFloat("Speed", Mathf.Abs(horizontalInput));

        if (horizontalInput > 0) transform.eulerAngles = new Vector3(0, 0, 0);
        else if (horizontalInput < 0) transform.eulerAngles = new Vector3(0, 180f, 0);

        bool currentGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);

        if (!wasGrounded && currentGrounded)
        {
            if (audioSource != null && landingSound != null)
            {
                audioSource.PlayOneShot(landingSound, 0.5f);
            }
        }

        isGrounded = currentGrounded;
        wasGrounded = isGrounded;

        if (Mathf.Abs(horizontalInput) > 0.1f && isGrounded)
        {
            if (walkAudioSource != null)
            {
                if (walkAudioSource.clip != walkSound)
                {
                    walkAudioSource.clip = walkSound;
                    walkAudioSource.loop = true;
                }

                if (!walkAudioSource.isPlaying)
                {
                    walkAudioSource.Play();
                }
            }
        }
        else
        {
            if (walkAudioSource != null && walkAudioSource.isPlaying)
            {
                walkAudioSource.Pause();
            }
        }

        if (isGrounded)
        {
            coyoteTimeCounter = coyoteTime;
        }
        else
        {
            coyoteTimeCounter -= Time.deltaTime;
        }

        jumpBufferCounter -= Time.deltaTime;

        if (jumpBufferCounter > 0f && coyoteTimeCounter > 0f)
        {
            rb.velocity = new Vector2(rb.velocity.x, jumpForce);
            jumpBufferCounter = 0f;

            if (audioSource != null && jumpSound != null)
            {
                audioSource.PlayOneShot(jumpSound, 0.6f);
            }
        }

        if (rb.velocity.y < 0)
        {
            rb.velocity += Vector2.up * Physics2D.gravity.y * (fallMultiplier - 1) * Time.deltaTime;
        }
    }

    void FixedUpdate()
    {
        if (isKnockedBack || isBlinking) return;
        if (isActionLocked)
        {
            rb.velocity = new Vector2(0, rb.velocity.y);
            return;
        }
        rb.velocity = new Vector2(horizontalInput * moveSpeed, rb.velocity.y);
    }

    IEnumerator TeleportSequence()
    {
        nextTeleportTime = Time.time + teleportCooldown;
        isBlinking = true;
        isInvincible = true;

        if (walkAudioSource != null && walkAudioSource.isPlaying)
        {
            walkAudioSource.Pause();
        }

        // ใช้ทิศทางการกดเดิน ณ ตอนกดบลิ๊ง (ถ้าไม่ได้กดค้าง ใช้ทิศที่หันอยู่)
        if (Mathf.Abs(moveInput.x) > 0.05f)
        {
            transform.eulerAngles = moveInput.x > 0f ? Vector3.zero : new Vector3(0f, 180f, 0f);
        }

        Vector2 facingDirection = (transform.eulerAngles.y < 90f || transform.eulerAngles.y > 270f)
            ? Vector2.right
            : Vector2.left;

        Vector2 startPosition = transform.position;
        RaycastHit2D hit = Physics2D.Raycast(startPosition, facingDirection, teleportDistance, groundLayer);
        float actualDistance = hit.collider != null
            ? Mathf.Max(0f, hit.distance - blinkWallOffset)
            : teleportDistance;
        Vector2 targetPosition = startPosition + (facingDirection * actualDistance);

        bool hasVoidBlink = BuffManager.instance != null && BuffManager.instance.HasBuff("Void Blink");
        Color fxColor = hasVoidBlink ? new Color(0.75f, 0.45f, 1f, 1f) : blinkEffectColor;

        // เก็บสไปรต์ปัจจุบันก่อนทริกเกอร์ Dash เพื่อทำเงาจุดเริ่มต้นและเงาจุดปลายทาง
        Sprite ghostSprite = playerSprite != null ? playerSprite.sprite : null;
        bool ghostFlipX = playerSprite != null && playerSprite.flipX;
        Quaternion ghostRotation = transform.rotation;

        savedGravityScale = rb.gravityScale;
        hasSavedGravity = true;
        rb.gravityScale = 0f;
        rb.velocity = Vector2.zero;

        if (anim != null) anim.SetTrigger("Dash");
        if (audioSource != null && blinkSound != null)
        {
            audioSource.PlayOneShot(blinkSound);
        }

        // 1. เอฟเฟกต์ตอนหายตัวที่จุดเริ่มต้น + เปิดจุดหมายปลายทาง (จุดที่จะออกมา) รอไว้เลย
        SpawnDepartureEffect(startPosition, facingDirection, ghostSprite, ghostFlipX, ghostRotation, fxColor);
        StartCoroutine(RunArrivalBeaconRoutine(targetPosition, blinkVanishDuration + blinkCameraLeadDuration, ghostSprite, ghostFlipX, ghostRotation, fxColor));

        if (actualDistance > 0.35f)
        {
            StartCoroutine(SpawnWarpStreakRoutine(startPosition, targetPosition, blinkVanishDuration + blinkCameraLeadDuration, fxColor));
        }

        // รอช่วงหายตัวสั้นๆ ให้เห็นจังหวะวาร์ปออก
        yield return new WaitForSeconds(blinkVanishDuration);

        if (playerSprite != null)
        {
            playerSprite.enabled = false;
        }

        // 2. ขยับกล้องไปที่จุดหมายปลายทางก่อน เพื่อให้ผู้เล่นเห็นพื้นที่และจุดที่จะโผล่ออกมาก่อนตัวละครย้ายไป
        yield return StartCoroutine(LeadCameraToDestinationRoutine(startPosition, targetPosition, blinkCameraLeadDuration));

        // 3. ทำดาเมจ Void Blink ระหว่างทาง และย้ายตัวละครมาโผล่ที่จุดหมาย
        if (hasVoidBlink && actualDistance > 0.05f)
        {
            RaycastHit2D[] hits = Physics2D.RaycastAll(startPosition, facingDirection, actualDistance);
            foreach (RaycastHit2D hitObj in hits)
            {
                if (hitObj.collider != null && hitObj.collider.CompareTag("Enemy"))
                {
                    Enemy enemyHit = hitObj.collider.GetComponent<Enemy>();
                    if (enemyHit != null) enemyHit.TakeDamage(50);
                }
            }
        }

        transform.position = targetPosition;
        rb.velocity = Vector2.zero;
        if (hasSavedGravity)
        {
            rb.gravityScale = savedGravityScale;
            hasSavedGravity = false;
        }

        if (playerSprite != null)
        {
            playerSprite.enabled = true;
        }

        SpawnArrivalBurstEffect(targetPosition, fxColor);

        // คืน Follow กลับมาที่ตัวละครก่อน แล้วรอให้กล้องนิ่งอีกนิดค่อยคืนค่า Damping/DeadZone เดิม
        if (hasSavedCamState && activePlayerVcam != null)
        {
            activePlayerVcam.Follow = savedCamFollow;
        }

        yield return new WaitForSeconds(blinkPostArrivalLock);

        RestoreBlinkCamera();
        isBlinking = false;

        yield return new WaitForSeconds(0.12f);
        isInvincible = false;
    }

    private IEnumerator LeadCameraToDestinationRoutine(Vector2 startPos, Vector2 targetPos, float duration)
    {
        CinemachineVirtualCamera vcam = FindActivePlayerCamera();
        if (vcam == null || duration <= 0f)
        {
            yield return new WaitForSeconds(Mathf.Max(0f, duration));
            yield break;
        }

        if (blinkCameraAnchor == null)
        {
            blinkCameraAnchor = new GameObject("BlinkCameraAnchor");
        }

        blinkCameraAnchor.transform.position = new Vector3(startPos.x, startPos.y, transform.position.z);

        activePlayerVcam = vcam;
        savedCamFollow = vcam.Follow;
        activeTransposer = vcam.GetCinemachineComponent<CinemachineFramingTransposer>();
        if (activeTransposer != null)
        {
            savedXDamping = activeTransposer.m_XDamping;
            savedYDamping = activeTransposer.m_YDamping;
            savedDeadZoneW = activeTransposer.m_DeadZoneWidth;
            savedDeadZoneH = activeTransposer.m_DeadZoneHeight;
            savedLookaheadTime = activeTransposer.m_LookaheadTime;

            activeTransposer.m_DeadZoneWidth = 0f;
            activeTransposer.m_DeadZoneHeight = 0f;
            activeTransposer.m_LookaheadTime = 0f;
            activeTransposer.m_XDamping = 0.16f;
            activeTransposer.m_YDamping = 0.16f;
        }

        hasSavedCamState = true;
        vcam.Follow = blinkCameraAnchor.transform;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            // EaseOutCubic ให้กล้องพุ่งนำหน้าไปจุดออกอย่างนุ่มนวลและชัดเจน
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            Vector2 pos = Vector2.Lerp(startPos, targetPos, eased);
            blinkCameraAnchor.transform.position = new Vector3(pos.x, pos.y, transform.position.z);
            yield return null;
        }

        blinkCameraAnchor.transform.position = new Vector3(targetPos.x, targetPos.y, transform.position.z);
    }

    private CinemachineVirtualCamera FindActivePlayerCamera()
    {
        if (activePlayerVcam != null && activePlayerVcam.gameObject.activeInHierarchy && activePlayerVcam.Follow == transform)
        {
            return activePlayerVcam;
        }

        CinemachineVirtualCamera[] vcams = FindObjectsOfType<CinemachineVirtualCamera>();
        CinemachineVirtualCamera fallback = null;
        foreach (CinemachineVirtualCamera cam in vcams)
        {
            if (!cam.gameObject.activeInHierarchy) continue;
            if (cam.Follow == transform) return cam;
            if (fallback == null || cam.Priority > fallback.Priority)
            {
                fallback = cam;
            }
        }
        return fallback;
    }

    private void RestoreBlinkCamera()
    {
        if (!hasSavedCamState) return;

        if (activePlayerVcam != null)
        {
            activePlayerVcam.Follow = savedCamFollow != null ? savedCamFollow : transform;
        }
        if (activeTransposer != null)
        {
            activeTransposer.m_XDamping = savedXDamping;
            activeTransposer.m_YDamping = savedYDamping;
            activeTransposer.m_DeadZoneWidth = savedDeadZoneW;
            activeTransposer.m_DeadZoneHeight = savedDeadZoneH;
            activeTransposer.m_LookaheadTime = savedLookaheadTime;
        }

        hasSavedCamState = false;
    }

    private void CleanupBlinkState()
    {
        RestoreBlinkCamera();

        if (hasSavedGravity && rb != null)
        {
            rb.gravityScale = savedGravityScale;
            hasSavedGravity = false;
        }

        if (playerSprite != null)
        {
            playerSprite.enabled = true;
        }

        isBlinking = false;
        isInvincible = false;
    }

    private void SpawnDepartureEffect(Vector2 pos, Vector2 dir, Sprite sprite, bool flipX, Quaternion rot, Color fxColor)
    {
        if (blinkDepartureVfxPrefab != null)
        {
            Destroy(Instantiate(blinkDepartureVfxPrefab, pos, Quaternion.identity), 1.5f);
        }

        if (sprite != null)
        {
            GameObject ghost = CreateSpriteEffectObject("BlinkDepartureGhost", pos, rot, sprite, flipX, fxColor, 0);
            StartCoroutine(AnimateGhostDepartureRoutine(ghost, dir, fxColor, 0.18f));
        }

        GameObject ring = CreateSpriteEffectObject("BlinkDepartureRing", pos, Quaternion.identity, GetRingSprite(), false, fxColor, 1);
        StartCoroutine(AnimateRingRoutine(ring, 0.5f, 1.5f, fxColor, 0.2f));
    }

    private IEnumerator RunArrivalBeaconRoutine(Vector2 targetPos, float leadDuration, Sprite ghostSprite, bool flipX, Quaternion rot, Color fxColor)
    {
        GameObject beaconRoot = new GameObject("BlinkArrivalBeacon");
        beaconRoot.transform.position = targetPos;
        Destroy(beaconRoot, leadDuration + 0.15f);

        GameObject ring = CreateSpriteEffectObject("ArrivalConvergeRing", targetPos, Quaternion.identity, GetRingSprite(), false, fxColor, 1);
        ring.transform.SetParent(beaconRoot.transform, true);

        GameObject coreGlow = CreateSpriteEffectObject("ArrivalCoreGlow", targetPos, Quaternion.identity, GetSoftGlowSprite(), false, Color.white, 0);
        coreGlow.transform.SetParent(beaconRoot.transform, true);

        SpriteRenderer previewSr = null;
        GameObject previewGhost = null;
        if (ghostSprite != null)
        {
            previewGhost = CreateSpriteEffectObject("ArrivalPreviewGhost", targetPos, rot, ghostSprite, flipX, fxColor, 0);
            previewGhost.transform.SetParent(beaconRoot.transform, true);
            previewSr = previewGhost.GetComponent<SpriteRenderer>();
        }

        SpriteRenderer ringSr = ring.GetComponent<SpriteRenderer>();
        SpriteRenderer glowSr = coreGlow.GetComponent<SpriteRenderer>();

        float elapsed = 0f;
        float safeDuration = Mathf.Max(0.05f, leadDuration);
        while (elapsed < safeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);

            // วงเวทย์หดรวมเข้าสู่จุดที่จะโผล่ออกมา
            float ringScale = Mathf.Lerp(1.9f, 0.45f, t * t);
            ring.transform.localScale = Vector3.one * ringScale;
            ring.transform.Rotate(0f, 0f, 360f * Time.deltaTime);
            ringSr.color = new Color(fxColor.r, fxColor.g, fxColor.b, Mathf.Lerp(0.35f, 0.95f, t));

            // แสงแกนกลางสว่างวาบขึ้นเรื่อยๆ ก่อนตัวโผล่
            float glowScale = Mathf.Lerp(0.35f, 1.15f, t);
            coreGlow.transform.localScale = Vector3.one * glowScale;
            glowSr.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.25f, 0.85f, t));

            // เงาร่างจำลองที่จุดปลายทางค่อยๆ ชัดขึ้นและหุบเข้าทรง
            if (previewGhost != null && previewSr != null)
            {
                float stretchX = Mathf.Lerp(0.65f, 1f, t);
                float stretchY = Mathf.Lerp(1.2f, 1f, t);
                previewGhost.transform.localScale = new Vector3(stretchX, stretchY, 1f);
                previewSr.color = new Color(fxColor.r, fxColor.g, fxColor.b, Mathf.Lerp(0.12f, 0.65f, t));
            }

            yield return null;
        }

        if (beaconRoot != null)
        {
            Destroy(beaconRoot);
        }
    }

    private IEnumerator SpawnWarpStreakRoutine(Vector2 startPos, Vector2 targetPos, float duration, Color fxColor)
    {
        GameObject streakObj = new GameObject("BlinkWarpStreak");
        Destroy(streakObj, duration + 0.25f);

        LineRenderer lr = streakObj.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.useWorldSpace = true;
        lr.material = GetLineMaterial();
        lr.sortingLayerID = playerSprite != null ? playerSprite.sortingLayerID : 0;
        lr.sortingOrder = (playerSprite != null ? playerSprite.sortingOrder : 5) - 1;
        lr.numCapVertices = 4;
        lr.startWidth = 0.06f;
        lr.endWidth = 0.32f;

        float travelTime = Mathf.Max(0.05f, duration * 0.75f);
        float elapsed = 0f;
        while (elapsed < travelTime && streakObj != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / travelTime);
            float headT = 1f - Mathf.Pow(1f - t, 2f);
            float tailT = Mathf.Clamp01((t - 0.25f) / 0.75f);

            Vector2 tailPos = Vector2.Lerp(startPos, targetPos, tailT * tailT);
            Vector2 headPos = Vector2.Lerp(startPos, targetPos, headT);
            lr.SetPosition(0, new Vector3(tailPos.x, tailPos.y, 0f));
            lr.SetPosition(1, new Vector3(headPos.x, headPos.y, 0f));

            float alpha = Mathf.Lerp(0.85f, 0f, tailT);
            lr.startColor = new Color(fxColor.r, fxColor.g, fxColor.b, alpha * 0.4f);
            lr.endColor = new Color(1f, 1f, 1f, alpha);
            yield return null;
        }

        if (streakObj != null)
        {
            Destroy(streakObj);
        }
    }

    private void SpawnArrivalBurstEffect(Vector2 targetPos, Color fxColor)
    {
        if (blinkArrivalVfxPrefab != null)
        {
            Destroy(Instantiate(blinkArrivalVfxPrefab, targetPos, Quaternion.identity), 1.5f);
        }

        GameObject shockwave = CreateSpriteEffectObject("BlinkArrivalShockwave", targetPos, Quaternion.identity, GetRingSprite(), false, fxColor, 2);
        StartCoroutine(AnimateRingRoutine(shockwave, 0.35f, 2.3f, fxColor, 0.22f));

        GameObject flash = CreateSpriteEffectObject("BlinkArrivalFlash", targetPos, Quaternion.identity, GetSoftGlowSprite(), false, Color.white, 3);
        StartCoroutine(AnimateRingRoutine(flash, 1.5f, 0.25f, Color.white, 0.14f));
    }

    private GameObject CreateSpriteEffectObject(string objName, Vector2 pos, Quaternion rot, Sprite sprite, bool flipX, Color color, int sortingOffset)
    {
        GameObject obj = new GameObject(objName);
        obj.transform.position = pos;
        obj.transform.rotation = rot;

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.flipX = flipX;
        sr.color = color;
        sr.sortingLayerID = playerSprite != null ? playerSprite.sortingLayerID : 0;
        sr.sortingOrder = (playerSprite != null ? playerSprite.sortingOrder : 5) + sortingOffset;
        Destroy(obj, 1f);
        return obj;
    }

    private IEnumerator AnimateGhostDepartureRoutine(GameObject ghost, Vector2 dir, Color fxColor, float duration)
    {
        if (ghost == null) yield break;
        SpriteRenderer sr = ghost.GetComponent<SpriteRenderer>();
        Vector3 startPos = ghost.transform.position;
        float elapsed = 0f;

        while (elapsed < duration && ghost != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            ghost.transform.position = startPos + (Vector3)(dir * (0.35f * t));
            ghost.transform.localScale = new Vector3(Mathf.Lerp(1f, 1.35f, t), Mathf.Lerp(1f, 0.8f, t), 1f);
            sr.color = new Color(fxColor.r, fxColor.g, fxColor.b, Mathf.Lerp(0.8f, 0f, t));
            yield return null;
        }

        if (ghost != null) Destroy(ghost);
    }

    private IEnumerator AnimateRingRoutine(GameObject obj, float startScale, float endScale, Color baseColor, float duration)
    {
        if (obj == null) yield break;
        SpriteRenderer sr = obj.GetComponent<SpriteRenderer>();
        float elapsed = 0f;

        while (elapsed < duration && obj != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 2f);
            obj.transform.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, eased);
            sr.color = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Lerp(0.9f, 0f, t));
            yield return null;
        }

        if (obj != null) Destroy(obj);
    }

    private static Sprite GetSoftGlowSprite()
    {
        if (cachedSoftGlowSprite != null) return cachedSoftGlowSprite;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float center = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) / center;
                float dy = (y - center) / center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(1f - dist);
                alpha = Mathf.Pow(alpha, 2.2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        cachedSoftGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        return cachedSoftGlowSprite;
    }

    private static Sprite GetRingSprite()
    {
        if (cachedRingSprite != null) return cachedRingSprite;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float center = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) / center;
                float dy = (y - center) / center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float ringAlpha = Mathf.Clamp01(1f - Mathf.Abs(dist - 0.78f) / 0.14f);
                float outerSoft = Mathf.Clamp01(1f - Mathf.Abs(dist - 0.78f) / 0.24f) * 0.35f;
                float alpha = Mathf.Clamp01(Mathf.Max(ringAlpha, outerSoft));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        cachedRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        return cachedRingSprite;
    }

    private static Material GetLineMaterial()
    {
        if (cachedLineMaterial != null) return cachedLineMaterial;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        }
        cachedLineMaterial = new Material(shader);
        return cachedLineMaterial;
    }

    public void Knockback(Transform enemyTransform)
    {
        isKnockedBack = true;
        float pushDirection = (transform.position.x < enemyTransform.position.x) ? -1f : 1f;
        rb.velocity = new Vector2(pushDirection * knockbackForceX, knockbackForceY);
        Invoke("ResetKnockback", knockbackDuration);
    }

    void ResetKnockback()
    {
        isKnockedBack = false;
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }
    }
    private Coroutine lockMovementCoroutine;

    public void LockMovement(float duration)
    {
        if (lockMovementCoroutine != null)
        {
            StopCoroutine(lockMovementCoroutine);
        }
        lockMovementCoroutine = StartCoroutine(LockMovementRoutine(duration));
    }

    private System.Collections.IEnumerator LockMovementRoutine(float duration)
    {
        isActionLocked = true;
        yield return new WaitForSeconds(duration);
        isActionLocked = false;
        lockMovementCoroutine = null;
    }
}