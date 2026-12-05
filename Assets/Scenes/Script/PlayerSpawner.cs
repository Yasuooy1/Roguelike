using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using Cinemachine;
using TMPro;

public class PlayerSpawner : MonoBehaviour
{
    [Header("ใส่ Prefab ตัวละครผู้เล่นที่นี่")]
    public GameObject playerPrefab;

    [Header("ฉากเปิดตัวสไตล์ Hollow Knight")]
    public bool enableIntroCutscene = true;
    public bool playOnlyInSafeRoom = true;
    public bool playOncePerSession = true;

    [Header("ตั้งค่าการร่วง & กล้อง")]
    public float dropHeight = 10.5f;
    public float dropDuration = 0.38f;
    public float impactPauseDuration = 0.45f;
    public float zoomInOrthoSize = 3.1f;
    public float zoomTransitionDuration = 0.55f;
    public float shakeIntensity = 0.28f;
    public float shakeDuration = 0.28f;

    [Header("ตั้งค่าท่าทาง & เสียงเปิดตัว")]
    public string poseAnimationTrigger = "CastFire";
    public Color introLightColor = new Color(0.65f, 0.88f, 1f, 1f);
    public AudioClip impactSound;
    public AudioClip poseSound;

    [Header("🔊 เสียงเพิ่มเติมฉากเปิดตัว")]
    public AudioClip summonSound;         // เสียงวงเวทมนตร์/ลำแสง ตอนเริ่มฉาก
    public AudioClip dropSound;           // เสียงวูบตอนร่วงลงมา
    public AudioClip dialogueTypingSound; // เสียงพิมพ์ตัวอักษร (เล่นทีละตัว)
    [Range(0f, 1f)]
    public float dialogueTypingVolume = 0.3f;
    public AudioClip orbSound;            // เสียงลูกแก้วธาตุโคจร

    [Header("ไดอะล็อกเปิดตัว")]
    public Sprite dialogueFrameSprite;
    public TMP_FontAsset dialoguePixelFont;
    public Vector2 dialogueBoxSize = new Vector2(960f, 145f);
    [TextArea(2, 3)]
    public string[] introDialogueLines = new string[]
    {
        "แสงแห่งเวทมนตร์... ยังคงริบหรี่อยู่ในความมืดมิด",
        "จงตื่นขึ้น ผู้ถือครองพลังธาตุ...",
        "ได้เวลาออกผจญภัยกันแล้ว!"
    };
    public float typeSpeed = 0.03f;
    public float autoAdvanceDelay = 2.2f;

    private static bool hasPlayedIntroInSession = false;
    private static Sprite cachedSoftGlowSprite;
    private static Sprite cachedRingSprite;
    private static Material cachedLineMaterial;
    private bool _skipButtonClicked = false;

    void Start()
    {
        if (playerPrefab == null) return;

        bool isSafeRoom = SceneManager.GetActiveScene().name.Equals("SafeRoom", System.StringComparison.OrdinalIgnoreCase);
        bool shouldPlayCutscene = enableIntroCutscene
            && (!playOnlyInSafeRoom || isSafeRoom)
            && (!playOncePerSession || !hasPlayedIntroInSession);

        if (shouldPlayCutscene)
        {
            hasPlayedIntroInSession = true;
            StartCoroutine(SpawnWithHollowKnightIntro());
        }
        else
        {
            SpawnImmediately();
        }
    }

    private void SpawnImmediately()
    {
        GameObject spawnedPlayer = Instantiate(playerPrefab, transform.position, Quaternion.identity);
        spawnedPlayer.name = "Player";

        CinemachineVirtualCamera vcam = FindObjectOfType<CinemachineVirtualCamera>();
        if (vcam != null)
        {
            vcam.Follow = spawnedPlayer.transform;
        }
        else
        {
            Debug.LogWarning("หากล้อง CM vcam1 ไม่เจอครับ");
        }
    }

    private IEnumerator SpawnWithHollowKnightIntro()
    {
        Vector3 landingPos = new Vector3(transform.position.x, transform.position.y, 0f);
        Vector3 startDropPos = landingPos + Vector3.up * dropHeight;

        // 1. เสกตัวละครไว้ด้านบนก่อน และล็อกการควบคุม + ซ่อนตัวไว้จนกว่าจะถึงจังหวะร่วงลงมา
        GameObject player = Instantiate(playerPrefab, startDropPos, Quaternion.identity);
        player.name = "Player";

        PlayerController pc = player.GetComponent<PlayerController>();
        PlayerCombat combat = player.GetComponent<PlayerCombat>();
        Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
        Animator anim = player.GetComponent<Animator>();
        SpriteRenderer sr = player.GetComponent<SpriteRenderer>();
        SpriteRenderer[] allRenderers = player.GetComponentsInChildren<SpriteRenderer>(true);
        SetRenderersEnabled(allRenderers, false);

        float originalGravity = rb != null ? rb.gravityScale : 3f;
        if (rb != null)
        {
            rb.gravityScale = 0f;
            rb.velocity = Vector2.zero;
        }
        if (pc != null)
        {
            pc.isActionLocked = true;
            pc.enabled = false;
        }
        if (combat != null)
        {
            combat.enabled = false;
        }

        // 2. เตรียมกล้องให้อยู่ที่จุดลงพื้นก่อน (กล้องจะได้ไม่เหวี่ยงขึ้นฟ้าตามตัวละคร)
        CinemachineVirtualCamera vcam = FindObjectOfType<CinemachineVirtualCamera>();
        float originalOrthoSize = vcam != null ? vcam.m_Lens.OrthographicSize : 4.5f;
        GameObject camAnchor = new GameObject("IntroCameraAnchor");
        camAnchor.transform.position = landingPos;

        CinemachineFramingTransposer transposer = null;
        float savedXDamp = 0f, savedYDamp = 0f, savedDeadW = 0f, savedDeadH = 0f;
        if (vcam != null)
        {
            vcam.Follow = camAnchor.transform;
            transposer = vcam.GetCinemachineComponent<CinemachineFramingTransposer>();
            if (transposer != null)
            {
                savedXDamp = transposer.m_XDamping;
                savedYDamp = transposer.m_YDamping;
                savedDeadW = transposer.m_DeadZoneWidth;
                savedDeadH = transposer.m_DeadZoneHeight;

                transposer.m_DeadZoneWidth = 0f;
                transposer.m_DeadZoneHeight = 0f;
                transposer.m_XDamping = 0.25f;
                transposer.m_YDamping = 0.25f;
            }
        }

        // 3. สร้าง UI Overlay (จอดำ + แถบไดอะล็อกสไตล์ Hollow Knight) ลำแสง และวงเวทมนตร์ที่พื้น
        IntroOverlayUI ui = CreateIntroOverlayUI();
        GameObject lightShaft = CreateLightShaft(landingPos, sr);
        GameObject magicCircle = CreateMagicCircle(landingPos, sr);
        Coroutine manaMotesCoroutine = StartCoroutine(SpawnFloatingManaMotesRoutine(landingPos, sr));

        // 🔊 เสียงวงเวทมนตร์/ลำแสง
        if (summonSound != null)
        {
            AudioSource.PlayClipAtPoint(summonSound, landingPos, 0.75f);
        }

        // เฟดจอดำเปิดฉาก
        yield return StartCoroutine(FadeCanvasGroup(ui.blackFadeGroup, 1f, 0f, 0.65f));
        yield return new WaitForSeconds(0.25f);

        // 4. เปิดตัวละครและให้ร่วงลงมาจากด้านบนพร้อมละอองแสงเวทมนตร์
        SetRenderersEnabled(allRenderers, true);

        // 🔊 เสียงวูบตอนร่วงลงมา
        if (dropSound != null)
        {
            AudioSource.PlayClipAtPoint(dropSound, startDropPos, 0.7f);
        }
        Vector3 originalScale = player.transform.localScale;
        float elapsed = 0f;
        float nextSparkTime = 0f;
        while (elapsed < dropDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dropDuration);
            float eased = t * t * t; // พุ่งเร่งความเร็วลงมาจากขอบบน (EaseInCubic)
            player.transform.position = Vector3.Lerp(startDropPos, landingPos, eased);

            if (Time.time >= nextSparkTime)
            {
                nextSparkTime = Time.time + 0.035f;
                SpawnMagicSpark(player.transform.position + new Vector3(Random.Range(-0.25f, 0.25f), 0f, 0f), introLightColor, sr);
            }

            // ยืดตัวเล็กน้อยตอนพุ่งลงมา
            player.transform.localScale = new Vector3(originalScale.x * 0.88f, originalScale.y * 1.15f, originalScale.z);
            yield return null;
        }
        player.transform.position = landingPos;

        // 5. จังหวะกระแทกพื้น (Impact!) -> กล้องสั่น + ฝุ่น/ประกายเวทย์กระจาย + ซูมเข้าหาตัวเอก
        SpawnImpactVFX(landingPos, sr);
        if (magicCircle != null)
        {
            StartCoroutine(BurstAndDestroyMagicCircle(magicCircle, 0.45f));
        }
        if (impactSound != null)
        {
            AudioSource.PlayClipAtPoint(impactSound, landingPos, 0.85f);
        }

        // ย่อตัวรับแรงกระแทกแล้วเด้งกลับ
        player.transform.localScale = new Vector3(originalScale.x * 1.22f, originalScale.y * 0.78f, originalScale.z);

        StartCoroutine(ShakeAnchorRoutine(camAnchor.transform, landingPos, shakeIntensity, shakeDuration));
        if (vcam != null)
        {
            StartCoroutine(ZoomCameraRoutine(vcam, originalOrthoSize, zoomInOrthoSize, zoomTransitionDuration));
        }

        float recoverTime = 0.16f;
        float rElapsed = 0f;
        Vector3 squashedScale = player.transform.localScale;
        while (rElapsed < recoverTime)
        {
            rElapsed += Time.deltaTime;
            float rt = Mathf.Clamp01(rElapsed / recoverTime);
            player.transform.localScale = Vector3.Lerp(squashedScale, originalScale, rt);
            yield return null;
        }
        player.transform.localScale = originalScale;

        yield return new WaitForSeconds(impactPauseDuration);

        // 6. เล่นท่าทางเปิดตัวเท่ๆ (Hero Pose) พร้อมลูกแก้ว 3 ธาตุโคจรรอบตัว
        if (anim != null && !string.IsNullOrEmpty(poseAnimationTrigger))
        {
            anim.SetTrigger(poseAnimationTrigger);
        }
        if (poseSound != null)
        {
            AudioSource.PlayClipAtPoint(poseSound, landingPos, 0.85f);
        }
        SpawnPoseAura(landingPos, sr);

        // 🔊 เสียงลูกแก้วธาตุโคจร
        if (orbSound != null)
        {
            AudioSource.PlayClipAtPoint(orbSound, landingPos, 0.65f);
        }

        yield return StartCoroutine(SpawnTriElementalOrbsRoutine(landingPos, sr, 0.95f));

        // 7. แสดงไดอะล็อกเปิดตัว
        if (introDialogueLines != null && introDialogueLines.Length > 0)
        {
            yield return StartCoroutine(FadeCanvasGroup(ui.dialogueGroup, 0f, 1f, 0.25f));

            foreach (string line in introDialogueLines)
            {
                yield return StartCoroutine(ShowDialogueLineRoutine(ui.dialogueText, line));
            }

            yield return StartCoroutine(FadeCanvasGroup(ui.dialogueGroup, 1f, 0f, 0.25f));
        }

        // 8. ซูมกล้องกลับระยะปกติ & คืนการควบคุมให้ผู้เล่น
        if (manaMotesCoroutine != null)
        {
            StopCoroutine(manaMotesCoroutine);
        }
        if (lightShaft != null)
        {
            StartCoroutine(FadeAndDestroySprite(lightShaft, 0.45f));
        }

        if (vcam != null)
        {
            yield return StartCoroutine(ZoomCameraRoutine(vcam, vcam.m_Lens.OrthographicSize, originalOrthoSize, 0.45f));
            vcam.Follow = player.transform;

            if (transposer != null)
            {
                transposer.m_XDamping = savedXDamp;
                transposer.m_YDamping = savedYDamp;
                transposer.m_DeadZoneWidth = savedDeadW;
                transposer.m_DeadZoneHeight = savedDeadH;
            }
        }

        if (camAnchor != null) Destroy(camAnchor);
        if (ui.rootCanvasObj != null) Destroy(ui.rootCanvasObj);

        if (rb != null)
        {
            rb.gravityScale = originalGravity;
            rb.velocity = Vector2.zero;
        }
        if (pc != null)
        {
            pc.enabled = true;
            pc.isActionLocked = false;
        }
        if (combat != null)
        {
            combat.enabled = true;
        }
    }

    private void SetRenderersEnabled(SpriteRenderer[] renderers, bool isEnabled)
    {
        if (renderers == null) return;
        foreach (SpriteRenderer r in renderers)
        {
            if (r != null) r.enabled = isEnabled;
        }
    }

    private IEnumerator ShowDialogueLineRoutine(TMP_Text textUI, string line)
    {
        if (textUI == null) yield break;

        textUI.text = "";
        _skipButtonClicked = false;
        bool skipTyping = false;

        for (int i = 0; i < line.Length; i++)
        {
            if (WasAdvancePressed())
            {
                skipTyping = true;
                break;
            }
            textUI.text += line[i];

            // 🔊 เสียงพิมพ์ตัวอักษร (เล่นทุก ๆ 2 ตัวอักษรเพื่อไม่ให้ถี่เกินไป)
            if (dialogueTypingSound != null && i % 2 == 0)
            {
                AudioSource.PlayClipAtPoint(dialogueTypingSound, Camera.main.transform.position, dialogueTypingVolume);
            }

            float charTimer = 0f;
            while (charTimer < typeSpeed)
            {
                if (WasAdvancePressed())
                {
                    skipTyping = true;
                    break;
                }
                charTimer += Time.deltaTime;
                yield return null;
            }
            if (skipTyping) break;
        }

        if (skipTyping)
        {
            textUI.text = line;
            _skipButtonClicked = false;
            yield return null;
        }

        float timer = 0f;
        while (timer < autoAdvanceDelay)
        {
            if (WasAdvancePressed()) break;
            timer += Time.deltaTime;
            yield return null;
        }
        _skipButtonClicked = false;
        yield return null;
    }

    private bool WasAdvancePressed()
    {
        if (_skipButtonClicked)
        {
            _skipButtonClicked = false;
            return true;
        }
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0))
            return true;
        if (Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame))
            return true;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            return true;
        if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame)
            return true;
        return false;
    }

    private IEnumerator ZoomCameraRoutine(CinemachineVirtualCamera vcam, float fromSize, float toSize, float duration)
    {
        if (vcam == null || duration <= 0f) yield break;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            vcam.m_Lens.OrthographicSize = Mathf.Lerp(fromSize, toSize, eased);
            yield return null;
        }
        vcam.m_Lens.OrthographicSize = toSize;
    }

    private IEnumerator ShakeAnchorRoutine(Transform anchor, Vector3 basePos, float magnitude, float duration)
    {
        if (anchor == null || duration <= 0f) yield break;
        float elapsed = 0f;
        while (elapsed < duration && anchor != null)
        {
            elapsed += Time.deltaTime;
            float damper = 1f - Mathf.Clamp01(elapsed / duration);
            Vector2 offset = Random.insideUnitCircle * (magnitude * damper);
            anchor.position = basePos + new Vector3(offset.x, offset.y, 0f);
            yield return null;
        }
        if (anchor != null) anchor.position = basePos;
    }

    private GameObject CreateLightShaft(Vector3 landingPos, SpriteRenderer playerSr)
    {
        GameObject shaft = new GameObject("IntroLightShaft");
        shaft.transform.position = landingPos + new Vector3(0f, 3.2f, 0f);
        shaft.transform.localScale = new Vector3(2.2f, 8.5f, 1f);

        SpriteRenderer sr = shaft.AddComponent<SpriteRenderer>();
        sr.sprite = GetSoftGlowSprite();
        sr.color = new Color(introLightColor.r, introLightColor.g, introLightColor.b, 0.28f);
        sr.sortingLayerID = playerSr != null ? playerSr.sortingLayerID : 0;
        sr.sortingOrder = (playerSr != null ? playerSr.sortingOrder : 5) - 1;
        return shaft;
    }

    private GameObject CreateMagicCircle(Vector3 landingPos, SpriteRenderer playerSr)
    {
        int layerId = playerSr != null ? playerSr.sortingLayerID : 0;
        int order = (playerSr != null ? playerSr.sortingOrder : 5) - 1;

        GameObject root = new GameObject("IntroMagicCircle");
        root.transform.position = landingPos + new Vector3(0f, -0.35f, 0f);

        // วงแหวนแสงนอก
        GameObject outerRing = new GameObject("OuterMagicRing");
        outerRing.transform.SetParent(root.transform, false);
        outerRing.transform.localScale = new Vector3(2.4f, 0.8f, 1f);
        SpriteRenderer outerSr = outerRing.AddComponent<SpriteRenderer>();
        outerSr.sprite = GetRingSprite();
        outerSr.color = new Color(introLightColor.r, introLightColor.g, introLightColor.b, 0.75f);
        outerSr.sortingLayerID = layerId;
        outerSr.sortingOrder = order;

        // แสงนุ่มตรงกลางวงเวทย์
        GameObject centerGlow = new GameObject("InnerMagicGlow");
        centerGlow.transform.SetParent(root.transform, false);
        centerGlow.transform.localScale = new Vector3(1.9f, 0.65f, 1f);
        SpriteRenderer glowSr = centerGlow.AddComponent<SpriteRenderer>();
        glowSr.sprite = GetSoftGlowSprite();
        glowSr.color = new Color(introLightColor.r, introLightColor.g, introLightColor.b, 0.35f);
        glowSr.sortingLayerID = layerId;
        glowSr.sortingOrder = order - 1;

        // รูปดาว 6 แฉก (2 สามเหลี่ยม) หมุนบนพื้นแบบมีมิติ Perspective 2D
        CreateStarTriangle(root.transform, 0f, 1.05f, 0.34f, layerId, order + 1, 55f);
        CreateStarTriangle(root.transform, 180f, 1.05f, 0.34f, layerId, order + 1, -55f);

        return root;
    }

    private void CreateStarTriangle(Transform parent, float startAngle, float radiusX, float radiusY, int layerId, int order, float spinSpeed)
    {
        GameObject triObj = new GameObject("MagicRunes");
        triObj.transform.SetParent(parent, false);
        LineRenderer lr = triObj.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = 3;
        lr.material = GetLineMaterial();
        lr.sortingLayerID = layerId;
        lr.sortingOrder = order;
        lr.startWidth = 0.035f;
        lr.endWidth = 0.035f;
        lr.startColor = new Color(0.85f, 0.95f, 1f, 0.85f);
        lr.endColor = new Color(0.55f, 0.85f, 1f, 0.85f);

        for (int i = 0; i < 3; i++)
        {
            float rad = (startAngle + i * 120f) * Mathf.Deg2Rad;
            lr.SetPosition(i, new Vector3(Mathf.Cos(rad) * radiusX, Mathf.Sin(rad) * radiusY, 0f));
        }

        StartCoroutine(SpinMagicRuneRoutine(triObj.transform, spinSpeed));
    }

    private IEnumerator SpinMagicRuneRoutine(Transform target, float speed)
    {
        while (target != null)
        {
            target.Rotate(0f, 0f, speed * Time.deltaTime);
            yield return null;
        }
    }

    private IEnumerator BurstAndDestroyMagicCircle(GameObject circle, float duration)
    {
        if (circle == null) yield break;
        Vector3 startScale = circle.transform.localScale;
        SpriteRenderer[] srs = circle.GetComponentsInChildren<SpriteRenderer>();
        LineRenderer[] lrs = circle.GetComponentsInChildren<LineRenderer>();

        float elapsed = 0f;
        while (elapsed < duration && circle != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 2f);
            circle.transform.localScale = startScale * Mathf.Lerp(1f, 1.85f, eased);
            float alpha = 1f - t;

            foreach (SpriteRenderer sr in srs)
            {
                if (sr != null) sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, alpha * 0.7f);
            }
            foreach (LineRenderer lr in lrs)
            {
                if (lr != null)
                {
                    lr.startColor = new Color(lr.startColor.r, lr.startColor.g, lr.startColor.b, alpha);
                    lr.endColor = new Color(lr.endColor.r, lr.endColor.g, lr.endColor.b, alpha);
                }
            }
            yield return null;
        }

        if (circle != null) Destroy(circle);
    }

    private IEnumerator SpawnFloatingManaMotesRoutine(Vector3 centerPos, SpriteRenderer playerSr)
    {
        int layerId = playerSr != null ? playerSr.sortingLayerID : 0;
        int order = (playerSr != null ? playerSr.sortingOrder : 5) + 2;
        Color[] colors = new Color[]
        {
            new Color(0.55f, 0.9f, 1f, 0.9f),
            new Color(1f, 0.7f, 0.45f, 0.85f),
            new Color(0.85f, 0.65f, 1f, 0.9f)
        };

        while (true)
        {
            GameObject mote = new GameObject("IntroManaMote");
            mote.transform.position = centerPos + new Vector3(Random.Range(-1.8f, 1.8f), Random.Range(-0.4f, 1.2f), 0f);
            SpriteRenderer sr = mote.AddComponent<SpriteRenderer>();
            sr.sprite = GetSoftGlowSprite();
            sr.color = colors[Random.Range(0, colors.Length)];
            sr.sortingLayerID = layerId;
            sr.sortingOrder = order;

            StartCoroutine(AnimateDustParticleRoutine(mote, sr, new Vector2(Random.Range(-0.35f, 0.35f), Random.Range(0.7f, 1.7f)), Random.Range(0.14f, 0.28f), Random.Range(0.8f, 1.4f)));
            yield return new WaitForSeconds(0.08f);
        }
    }

    private void SpawnMagicSpark(Vector3 pos, Color col, SpriteRenderer playerSr)
    {
        GameObject spark = new GameObject("IntroDropSpark");
        spark.transform.position = pos;
        SpriteRenderer sr = spark.AddComponent<SpriteRenderer>();
        sr.sprite = GetSoftGlowSprite();
        sr.color = col;
        sr.sortingLayerID = playerSr != null ? playerSr.sortingLayerID : 0;
        sr.sortingOrder = (playerSr != null ? playerSr.sortingOrder : 5) + 1;
        StartCoroutine(AnimateDustParticleRoutine(spark, sr, new Vector2(Random.Range(-0.6f, 0.6f), Random.Range(0.2f, 1.0f)), 0.24f, 0.3f));
    }

    private IEnumerator SpawnTriElementalOrbsRoutine(Vector3 centerPos, SpriteRenderer playerSr, float duration)
    {
        int layerId = playerSr != null ? playerSr.sortingLayerID : 0;
        int order = (playerSr != null ? playerSr.sortingOrder : 5) + 3;

        Color[] orbColors = new Color[]
        {
            new Color(1f, 0.42f, 0.2f, 1f),   // ไฟ
            new Color(0.25f, 0.85f, 1f, 1f),  // น้ำ
            new Color(0.95f, 0.85f, 0.25f, 1f) // สายฟ้า
        };

        GameObject[] orbs = new GameObject[3];
        for (int i = 0; i < 3; i++)
        {
            GameObject orb = new GameObject("IntroElementOrb_" + i);
            SpriteRenderer oSr = orb.AddComponent<SpriteRenderer>();
            oSr.sprite = GetSoftGlowSprite();
            oSr.color = orbColors[i];
            oSr.sortingLayerID = layerId;
            oSr.sortingOrder = order;
            orb.transform.localScale = Vector3.one * 0.48f;
            orbs[i] = orb;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            // ช่วงแรกกางออกโคจร แล้วค่อยๆ หุบพุ่งเข้าตัวละคร
            float radius = t < 0.6f
                ? Mathf.Lerp(0.4f, 1.25f, t / 0.6f)
                : Mathf.Lerp(1.25f, 0.05f, Mathf.Pow((t - 0.6f) / 0.4f, 2f));

            float baseAngle = elapsed * 420f;
            for (int i = 0; i < 3; i++)
            {
                if (orbs[i] == null) continue;
                float angle = (baseAngle + i * 120f) * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * 0.45f + 0.15f, 0f);
                orbs[i].transform.position = centerPos + offset;
                orbs[i].transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 0.22f, t);
            }
            yield return null;
        }

        for (int i = 0; i < 3; i++)
        {
            if (orbs[i] != null) Destroy(orbs[i]);
        }

        // แสงวาบรวมพลังตอนลูกแก้ว 3 ธาตุเข้าตัว
        SpawnPoseAura(centerPos, playerSr);
    }

    private void SpawnImpactVFX(Vector3 pos, SpriteRenderer playerSr)
    {
        int layerId = playerSr != null ? playerSr.sortingLayerID : 0;
        int order = (playerSr != null ? playerSr.sortingOrder : 5) + 2;

        // คลื่นกระแทกแนวนอนที่พื้น
        GameObject ring = new GameObject("IntroImpactRing");
        ring.transform.position = pos + new Vector3(0f, -0.35f, 0f);
        SpriteRenderer ringSr = ring.AddComponent<SpriteRenderer>();
        ringSr.sprite = GetRingSprite();
        ringSr.color = introLightColor;
        ringSr.sortingLayerID = layerId;
        ringSr.sortingOrder = order;
        StartCoroutine(AnimateImpactRingRoutine(ring, ringSr, 0.35f));

        // ฝุ่นฟุ้งออกซ้าย-ขวา
        for (int i = 0; i < 10; i++)
        {
            GameObject dust = new GameObject("IntroDust");
            dust.transform.position = pos + new Vector3(Random.Range(-0.25f, 0.25f), -0.35f, 0f);
            SpriteRenderer dSr = dust.AddComponent<SpriteRenderer>();
            dSr.sprite = GetSoftGlowSprite();
            dSr.color = new Color(0.85f, 0.92f, 1f, 0.8f);
            dSr.sortingLayerID = layerId;
            dSr.sortingOrder = order;

            float dirX = (i % 2 == 0 ? 1f : -1f) * Random.Range(1.2f, 3.8f);
            float velY = Random.Range(0.4f, 1.8f);
            StartCoroutine(AnimateDustParticleRoutine(dust, dSr, new Vector2(dirX, velY), Random.Range(0.25f, 0.5f), 0.48f));
        }
    }

    private void SpawnPoseAura(Vector3 pos, SpriteRenderer playerSr)
    {
        int layerId = playerSr != null ? playerSr.sortingLayerID : 0;
        int order = (playerSr != null ? playerSr.sortingOrder : 5) + 1;

        GameObject aura = new GameObject("IntroPoseAura");
        aura.transform.position = pos;
        SpriteRenderer sr = aura.AddComponent<SpriteRenderer>();
        sr.sprite = GetRingSprite();
        sr.color = introLightColor;
        sr.sortingLayerID = layerId;
        sr.sortingOrder = order;
        StartCoroutine(AnimateAuraExpandRoutine(aura, sr, 0.55f));
    }

    private IEnumerator AnimateImpactRingRoutine(GameObject obj, SpriteRenderer sr, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration && obj != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 2f);
            obj.transform.localScale = new Vector3(Mathf.Lerp(0.4f, 3.2f, eased), Mathf.Lerp(0.25f, 0.7f, eased), 1f);
            sr.color = new Color(introLightColor.r, introLightColor.g, introLightColor.b, Mathf.Lerp(0.95f, 0f, t));
            yield return null;
        }
        if (obj != null) Destroy(obj);
    }

    private IEnumerator AnimateAuraExpandRoutine(GameObject obj, SpriteRenderer sr, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration && obj != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float s = Mathf.Lerp(0.5f, 2.6f, eased);
            obj.transform.localScale = new Vector3(s, s, 1f);
            sr.color = new Color(introLightColor.r, introLightColor.g, introLightColor.b, Mathf.Lerp(0.9f, 0f, t));
            yield return null;
        }
        if (obj != null) Destroy(obj);
    }

    private IEnumerator AnimateDustParticleRoutine(GameObject obj, SpriteRenderer sr, Vector2 velocity, float startSize, float duration)
    {
        float elapsed = 0f;
        Color baseColor = sr.color;
        while (elapsed < duration && obj != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            obj.transform.position += (Vector3)(velocity * (Time.deltaTime * (1f - t)));
            float s = Mathf.Lerp(startSize, startSize * 0.2f, t);
            obj.transform.localScale = Vector3.one * s;
            sr.color = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Lerp(baseColor.a, 0f, t));
            yield return null;
        }
        if (obj != null) Destroy(obj);
    }

    private IEnumerator FadeAndDestroySprite(GameObject obj, float duration)
    {
        if (obj == null) yield break;
        SpriteRenderer sr = obj.GetComponent<SpriteRenderer>();
        if (sr == null)
        {
            Destroy(obj);
            yield break;
        }
        Color startCol = sr.color;
        float elapsed = 0f;
        while (elapsed < duration && obj != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            sr.color = new Color(startCol.r, startCol.g, startCol.b, Mathf.Lerp(startCol.a, 0f, t));
            yield return null;
        }
        if (obj != null) Destroy(obj);
    }

    private class IntroOverlayUI
    {
        public GameObject rootCanvasObj;
        public CanvasGroup blackFadeGroup;
        public CanvasGroup dialogueGroup;
        public TMP_Text dialogueText;
    }

    private IntroOverlayUI CreateIntroOverlayUI()
    {
        IntroOverlayUI result = new IntroOverlayUI();

        GameObject canvasObj = new GameObject("IntroCutsceneCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        canvasObj.AddComponent<GraphicRaycaster>();
        result.rootCanvasObj = canvasObj;

        // 1. จอดำสำหรับ Fade-in
        GameObject fadeObj = new GameObject("BlackFade");
        fadeObj.transform.SetParent(canvasObj.transform, false);
        Image fadeImg = fadeObj.AddComponent<Image>();
        fadeImg.color = Color.black;
        fadeImg.raycastTarget = false;
        RectTransform fadeRt = fadeObj.GetComponent<RectTransform>();
        fadeRt.anchorMin = Vector2.zero;
        fadeRt.anchorMax = Vector2.one;
        fadeRt.offsetMin = Vector2.zero;
        fadeRt.offsetMax = Vector2.zero;
        result.blackFadeGroup = fadeObj.AddComponent<CanvasGroup>();
        result.blackFadeGroup.alpha = 1f;

        // 2. แถบไดอะล็อกด้านล่าง (ใช้ Sprite กรอบพิกเซลถ้าใส่ไว้)
        GameObject dlgBox = new GameObject("DialogueBox");
        dlgBox.transform.SetParent(canvasObj.transform, false);
        Image dlgBg = dlgBox.AddComponent<Image>();
        dlgBg.raycastTarget = false;
        if (dialogueFrameSprite != null)
        {
            dlgBg.sprite = dialogueFrameSprite;
            dlgBg.type = dialogueFrameSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            dlgBg.color = Color.white;
        }
        else
        {
            dlgBg.color = new Color(0.03f, 0.04f, 0.08f, 0.82f);
        }
        RectTransform dlgRt = dlgBox.GetComponent<RectTransform>();
        dlgRt.anchorMin = new Vector2(0.5f, 0f);
        dlgRt.anchorMax = new Vector2(0.5f, 0f);
        dlgRt.pivot = new Vector2(0.5f, 0f);
        dlgRt.anchoredPosition = new Vector2(0f, 36f);
        dlgRt.sizeDelta = dialogueBoxSize;

        result.dialogueGroup = dlgBox.AddComponent<CanvasGroup>();
        result.dialogueGroup.alpha = 0f;

        // ใส่เส้นขอบเฉพาะตอนที่ไม่ได้ใช้ Sprite กรอบที่วาดเอง
        if (dialogueFrameSprite == null)
        {
            CreateThinBorder(dlgBox.transform, true);
            CreateThinBorder(dlgBox.transform, false);
        }

        // ข้อความไดอะล็อก (ใช้ dialoguePixelFont ก่อน ถ้าไม่ใส่ค่อยยืมจากซีน)
        TMP_FontAsset sceneFont = dialoguePixelFont != null ? dialoguePixelFont : FindSceneTMPFont();

        GameObject textObj = new GameObject("DialogueText");
        textObj.transform.SetParent(dlgBox.transform, false);
        TextMeshProUGUI txt = textObj.AddComponent<TextMeshProUGUI>();
        if (sceneFont != null) txt.font = sceneFont;
        txt.fontSize = 36;
        txt.alignment = TextAlignmentOptions.Center;
        txt.color = new Color(0.95f, 0.97f, 1f, 1f);
        txt.richText = true;
        txt.raycastTarget = false;
        RectTransform txtRt = textObj.GetComponent<RectTransform>();
        txtRt.anchorMin = new Vector2(0.05f, 0.1f);
        txtRt.anchorMax = new Vector2(0.95f, 0.9f);
        txtRt.offsetMin = Vector2.zero;
        txtRt.offsetMax = Vector2.zero;
        result.dialogueText = txt;

        // ปุ่มกดข้ามให้อยู่ด้านในมุมขวาล่างของกรอบ และคลิกได้จริง
        GameObject hintObj = new GameObject("SkipHint");
        hintObj.transform.SetParent(dlgBox.transform, false);
        TextMeshProUGUI hintTxt = hintObj.AddComponent<TextMeshProUGUI>();
        if (sceneFont != null) hintTxt.font = sceneFont;
        hintTxt.fontSize = 15;
        hintTxt.alignment = TextAlignmentOptions.BottomRight;
        hintTxt.color = new Color(0.85f, 0.9f, 1f, 0.85f);
        hintTxt.text = "[Space / Click]";
        hintTxt.raycastTarget = true;

        Button skipBtn = hintObj.AddComponent<Button>();
        skipBtn.transition = Selectable.Transition.None;
        skipBtn.onClick.AddListener(() => { _skipButtonClicked = true; });

        RectTransform hintRt = hintObj.GetComponent<RectTransform>();
        hintRt.anchorMin = new Vector2(0.55f, 0.25f);
        hintRt.anchorMax = new Vector2(0.89f, 0.45f);
        hintRt.offsetMin = Vector2.zero;
        hintRt.offsetMax = Vector2.zero;

        return result;
    }

    private void CreateThinBorder(Transform parent, bool top)
    {
        GameObject line = new GameObject(top ? "TopBorder" : "BottomBorder");
        line.transform.SetParent(parent, false);
        Image img = line.AddComponent<Image>();
        img.color = new Color(0.75f, 0.88f, 1f, 0.55f);
        img.raycastTarget = false;
        RectTransform rt = line.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.02f, top ? 1f : 0f);
        rt.anchorMax = new Vector2(0.98f, top ? 1f : 0f);
        rt.sizeDelta = new Vector2(0f, 2f);
        rt.anchoredPosition = Vector2.zero;
    }

    private TMP_FontAsset FindSceneTMPFont()
    {
        TMP_Text[] allTexts = FindObjectsOfType<TMP_Text>(true);
        foreach (TMP_Text t in allTexts)
        {
            if (t.font != null && !t.font.name.Contains("LiberationSans"))
            {
                return t.font;
            }
        }
        return allTexts.Length > 0 ? allTexts[0].font : null;
    }

    private IEnumerator FadeCanvasGroup(CanvasGroup cg, float from, float to, float duration)
    {
        if (cg == null) yield break;
        float elapsed = 0f;
        cg.alpha = from;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            cg.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        cg.alpha = to;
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
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - dist), 2.2f);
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
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(ringAlpha, outerSoft))));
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
}
