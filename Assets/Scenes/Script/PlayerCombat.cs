using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PlayerCombat : MonoBehaviour
{
    // 🌟 Singleton Instance สำหรับให้สคริปต์อื่นเรียกใช้
    public static PlayerCombat instance;

    [Header("จุดปล่อยพลัง")]
    public Transform firePoint;
    [Header("✨ ระบบแอนิเมชันตัวละคร")]
    public Animator playerAnimator;

    [Header("กระสุนแยกตามธาตุ")]
    public GameObject fireBulletPrefab;
    public GameObject waterBulletPrefab;
    public GameObject lightningBulletPrefab;

    [Header("ท่าไม้ตาย (สโลว์เวลา)")]
    public GameObject ultimatePrefab;
    public int ultimateManaCost = 2;
    public GameObject bulletTimeVFX;
    public float ultimateDuration = 2.6f;

    // 🌟 ตัวแปรเช็กสถานะการปลดล็อกท่าไม้ตาย (เริ่มต้นเป็น false ห้ามกดใช้)
    [Header("สถานะการปลดล็อกท่าไม้ตาย")]
    public bool isUltimateUnlocked = false;

    [Header("ระบบคูลดาวน์ & ดาเมจ")]
    public float fireCooldown = 0.5f;
    private float nextFireTime = 0f;
    public float bulletSizeMultiplier = 1f;
    public int ultimateManaDiscount = 0;

    public int bonusDamage = 0;

    [Header("🎯 ระบบ Auto-Lock อัจฉริยะ")]
    public float maxTargetRange = 22f;          // ระยะตรวจจับศัตรูสูงสุด
    private Transform currentLockedTarget;      // จำเป้าหมายเดิมไว้ (Sticky Target)

    private PlayerMana playerMana;
    private SpellMixer spellMixer;
    private PlayerController playerController;

    [Header("ระบบล็อกการเคลื่อนไหวตอนยิง (ตามอาจารย์สั่ง)")]
    public float shootLockDuration = 0.35f;

    [Header("ระบบเสียง")]
    public AudioSource audioSource;
    public AudioClip fireSound;
    public AudioClip lightningSound;
    public AudioClip waterSound;
    public AudioClip timeStopSound;

    void Awake()
    {
        instance = this;
        if (playerAnimator == null) playerAnimator = GetComponent<Animator>();
        if (playerController == null) playerController = GetComponent<PlayerController>();
    }

    void Start()
    {
        Time.timeScale = 1f;
        playerMana = GetComponent<PlayerMana>();
        spellMixer = GetComponent<SpellMixer>();
        if (playerController == null) playerController = GetComponent<PlayerController>();
        nextFireTime = Time.time + 0.5f;
        if (spellMixer != null) spellMixer.ClearOrbs();
        if (bulletTimeVFX != null) bulletTimeVFX.SetActive(false);

        if (PlayerPrefs.GetInt("Unlock_Ultimate", 0) == 1)
        {
            isUltimateUnlocked = true;
        }
    }

    void Update()
    {
        // 🌟 ยิงออโต้ทันทีเมื่อผสมครบ 3 ลูก และพ้นช่วงคูลดาวน์ (ไม่ต้องกด spacebar)
        if (spellMixer != null && spellMixer.currentOrbs.Count >= 3 && Time.time >= nextFireTime)
        {
            ExecuteShoot();
        }
    }

    public void OnElement1(InputValue value)
    {
        if (value.isPressed && spellMixer != null)
        {
            spellMixer.AddOrb(SpellMixer.Element.Fire);
            if (spellMixer.currentOrbs.Count < 3 && playerAnimator != null)
            {
                playerAnimator.SetTrigger("CastFire");
            }
            CheckAndAutoShoot();
        }
    }

    public void OnElement2(InputValue value)
    {
        if (value.isPressed && spellMixer != null)
        {
            spellMixer.AddOrb(SpellMixer.Element.Water);
            if (spellMixer.currentOrbs.Count < 3 && playerAnimator != null)
            {
                playerAnimator.SetTrigger("CastWater");
            }
            CheckAndAutoShoot();
        }
    }

    public void OnElement3(InputValue value)
    {
        if (value.isPressed && spellMixer != null)
        {
            spellMixer.AddOrb(SpellMixer.Element.Lightning);
            if (spellMixer.currentOrbs.Count < 3 && playerAnimator != null)
            {
                playerAnimator.SetTrigger("CastLightning");
            }
            CheckAndAutoShoot();
        }
    }

    private void CheckAndAutoShoot()
    {
        if (spellMixer != null && spellMixer.currentOrbs.Count >= 3 && Time.time >= nextFireTime)
        {
            ExecuteShoot();
        }
    }

    /*public void OnFire(InputValue value)
    {
        // 🌟 รองรับกรณีที่ผู้เล่นยังเผลอกด Spacebar (แต่ไม่ต้องกดก็ได้)
        if (value.isPressed)
        {
            if (spellMixer != null && spellMixer.currentOrbs.Count >= 3)
            {
                ExecuteShoot();
            }
        }
    }*/

    public void ExecuteShoot()
    {
        if (spellMixer == null || spellMixer.currentOrbs.Count < 3) return;
        if (Time.time < nextFireTime) return;

        // 🌟 ล็อกการเคลื่อนไหวตามที่อาจารย์กำหนด (หยุดยืนสะบัดไม้กายสิทธิ์)
        if (playerController != null && shootLockDuration > 0f)
        {
            playerController.LockMovement(shootLockDuration);
        }

        if (playerAnimator != null)
        {
            // 🌟 ล้าง Trigger ธาตุที่อาจค้างอยู่ เพื่อไม่ให้เล่นท่าเสกธาตุซ้อนหรือกระตุกหลังยิง
            playerAnimator.ResetTrigger("CastFire");
            playerAnimator.ResetTrigger("CastWater");
            playerAnimator.ResetTrigger("CastLightning");

            playerAnimator.SetBool("CanAttack", true);
            playerAnimator.ResetTrigger("Attack");
            playerAnimator.SetTrigger("Attack");
            playerAnimator.Play("Player_Attack", 0, 0f);
        }

        TryCastPuzzleSpell();
        nextFireTime = Time.time + fireCooldown;
    }

    public void OnSkillAttack(InputValue value)
    {
        if (value.isPressed) CastUltimateSkill();
    }

    void TryCastPuzzleSpell()
    {
        if (spellMixer == null || spellMixer.currentOrbs.Count < 3) return;

        List<string> inputOrbs = new List<string>();
        int fireCount = 0, waterCount = 0, lightningCount = 0;

        foreach (var orb in spellMixer.currentOrbs)
        {
            string element = orb.ToString();
            inputOrbs.Add(element);
            if (element == "Fire") fireCount++;
            else if (element == "Water") waterCount++;
            else if (element == "Lightning") lightningCount++;
        }

        // 🌟 ล็อคลำดับตามที่ผู้เล่นกดเรียง 1st, 2nd, 3rd โดยไม่มีการ sort เพื่อให้ต้องกดตรงตามที่ต้องการ
        string recipe = inputOrbs[0] + inputOrbs[1] + inputOrbs[2];

        GameObject prefabToShoot = fireBulletPrefab;
        int soundToPlay = 0;

        if (waterCount > fireCount && waterCount >= lightningCount) { prefabToShoot = waterBulletPrefab; soundToPlay = 2; }
        else if (lightningCount > fireCount && lightningCount > waterCount) { prefabToShoot = lightningBulletPrefab; soundToPlay = 1; }
        else if (fireCount == 1 && waterCount == 1 && lightningCount == 1) { prefabToShoot = fireBulletPrefab; soundToPlay = 0; }

        if (prefabToShoot != null)
        {
            // 🌟 หันหน้าตัวละครไปหาเป้าหมายก่อนยิง เพื่อให้ท่าสะบัดไม้ยิงตรงทาง
            Transform target = FindBestTarget(recipe);
            if (target != null)
            {
                if (target.position.x > transform.position.x)
                    transform.eulerAngles = new Vector3(0, 0, 0);
                else if (target.position.x < transform.position.x)
                    transform.eulerAngles = new Vector3(0, 180f, 0);
            }

            Quaternion aimRotation = GetAutoAimRotation(recipe);
            Vector3 spawnPos = (firePoint != null) ? firePoint.position : transform.position;
            GameObject puzzleBullet = Instantiate(prefabToShoot, spawnPos, aimRotation);
            PlayElementShootSound(soundToPlay);
            puzzleBullet.transform.localScale *= bulletSizeMultiplier;

            Bullet bulletScript = puzzleBullet.GetComponent<Bullet>();
            if (bulletScript != null)
            {
                bulletScript.isPuzzleBullet = true;
                bulletScript.puzzleRecipe = recipe;
                int damageUpgradeLevel = PlayerPrefs.GetInt("Upgrade_Damage", 0);

                bulletScript.damage = 10f + (damageUpgradeLevel * 2f) + bonusDamage;
            }
        }

        spellMixer.ClearOrbs();
    }

    // 🌟 ระบบค้นหาเป้าหมายอัจฉริยะ (Smart Recipe + Directional + Sticky)
    Transform FindBestTarget(string recipe)
    {
        // 1. ตรวจสอบว่าเป้าหมายเดิมยังใช้ได้อยู่หรือไม่
        if (currentLockedTarget != null)
        {
            if (!IsTargetValid(currentLockedTarget.gameObject))
            {
                currentLockedTarget = null;
            }
        }

        // 2. รวบรวมศัตรูทั้งหมดในฉาก
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        GameObject[] bosses = GameObject.FindGameObjectsWithTag("Boss");
        List<GameObject> allTargets = new List<GameObject>();
        if (enemies != null) allTargets.AddRange(enemies);
        if (bosses != null) allTargets.AddRange(bosses);

        if (allTargets.Count == 0)
        {
            currentLockedTarget = null;
            return null;
        }

        Vector2 facingDir = (transform.eulerAngles.y == 0) ? Vector2.right : Vector2.left;

        Transform bestTarget = null;
        int bestScore = int.MinValue;

        foreach (GameObject candidate in allTargets)
        {
            if (!IsTargetValid(candidate)) continue;

            Vector2 toTarget = candidate.transform.position - transform.position;
            float distSqr = toTarget.sqrMagnitude;
            if (distSqr > maxTargetRange * maxTargetRange) continue;

            float dist = Mathf.Sqrt(distSqr);
            bool isFacing = Vector2.Dot(facingDir, toTarget.normalized) > 0.05f;

            string targetRecipe;
            bool isBroken;
            bool hasInfo = GetEnemyInfo(candidate, out targetRecipe, out isBroken);

            // คำนวณคะแนน Priority Score:
            // - ตรงธาตุ 100% และยังไม่เกราะแตก: +10,000 (สำคัญที่สุด ยิงเข้าแน่นอน ไม่เด้งทิ้ง)
            // - เกราะแตกแล้ว (โจมตีซ้ำได้ด้วยธาตุอะไรก็ได้): +5,000
            // - ศัตรูทั่วไป: +1,000
            int score = 0;

            if (hasInfo)
            {
                if (!string.IsNullOrEmpty(recipe) && targetRecipe == recipe && !isBroken)
                {
                    score += 10000;
                }
                else if (isBroken)
                {
                    score += 5000;
                }
                else
                {
                    score += 1000;
                }
            }
            else
            {
                score += 1000;
            }

            // โบนัสสำหรับศัตรูในทิศทางที่ผู้เล่นหันหน้าไปหา
            if (isFacing)
            {
                score += 2000;
            }

            // Sticky Target: ให้โบนัสเป้าเดิม เพื่อไม่ให้สลับเป้าไปมาเมื่อมอนสเตอร์เดินตัดกัน
            if (currentLockedTarget != null && candidate.transform == currentLockedTarget)
            {
                score += 1500;
            }

            // หักคะแนนตามระยะทาง (ตัวที่ใกล้กว่าจะได้เปรียบในกลุ่มเดียวกัน)
            score -= Mathf.RoundToInt(dist * 50f);

            if (score > bestScore)
            {
                bestScore = score;
                bestTarget = candidate.transform;
            }
        }

        currentLockedTarget = bestTarget;
        return bestTarget;
    }

    bool IsTargetValid(GameObject obj)
    {
        if (obj == null || !obj.activeInHierarchy) return false;

        Collider2D col = obj.GetComponent<Collider2D>();
        if (col == null || !col.enabled) return false;

        return true;
    }

    bool GetEnemyInfo(GameObject target, out string targetRecipe, out bool isBroken)
    {
        targetRecipe = "";
        isBroken = false;

        Enemy enemy = target.GetComponent<Enemy>();
        if (enemy != null)
        {
            targetRecipe = enemy.requiredRecipe;
            isBroken = enemy.isBroken;
            return true;
        }

        FlyingEnemy flyingEnemy = target.GetComponent<FlyingEnemy>();
        if (flyingEnemy != null)
        {
            targetRecipe = flyingEnemy.requiredRecipe;
            isBroken = flyingEnemy.isBroken;
            return true;
        }

        Boss boss = target.GetComponent<Boss>();
        if (boss != null)
        {
            targetRecipe = boss.requiredRecipe;
            isBroken = boss.isBroken;
            return true;
        }

        PenguinEnemy penguin = target.GetComponent<PenguinEnemy>();
        if (penguin != null)
        {
            targetRecipe = penguin.requiredRecipe;
            isBroken = penguin.isBroken;
            return true;
        }

        GoblinEnemy goblin = target.GetComponent<GoblinEnemy>();
        if (goblin != null)
        {
            targetRecipe = goblin.requiredRecipe;
            isBroken = goblin.isBroken;
            return true;
        }

        IceGolemBoss iceGolem = target.GetComponent<IceGolemBoss>();
        if (iceGolem != null)
        {
            targetRecipe = iceGolem.requiredRecipe;
            isBroken = iceGolem.isBroken;
            return true;
        }

        return false;
    }

    public void PlayElementShootSound(int currentElementIndex)
    {
        if (audioSource == null) return;
        switch (currentElementIndex)
        {
            case 0: if (fireSound != null) audioSource.PlayOneShot(fireSound); break;
            case 1: if (lightningSound != null) audioSource.PlayOneShot(lightningSound); break;
            case 2: if (waterSound != null) audioSource.PlayOneShot(waterSound); break;
        }
    }

    public Quaternion GetAutoAimRotation()
    {
        return GetAutoAimRotation("");
    }

    public Quaternion GetAutoAimRotation(string recipe)
    {
        Transform target = FindBestTarget(recipe);
        if (target != null)
        {
            Vector3 origin = (firePoint != null) ? firePoint.position : transform.position;
            Collider2D targetCol = target.GetComponent<Collider2D>();
            Vector3 aimPoint = (targetCol != null) ? targetCol.bounds.center : target.position;
            Vector2 lookDir = aimPoint - origin;

            // กันไม่ให้ยิงกดลงพื้นตอนศัตรูยืนอยู่ใกล้ๆ ในระดับพื้นเดียวกัน
            if (Mathf.Abs(lookDir.x) < 2.5f && lookDir.y < 0f && Mathf.Abs(lookDir.y) < 1.5f)
            {
                lookDir.y = 0f;
            }

            float angle = Mathf.Atan2(lookDir.y, lookDir.x) * Mathf.Rad2Deg;
            return Quaternion.Euler(0, 0, angle);
        }
        float defaultAngle = (transform.eulerAngles.y == 0) ? 0f : 180f;
        return Quaternion.Euler(0, 0, defaultAngle);
    }

    // 🌟 ฟังก์ชันสั่งกดใช้ท่าไม้ตาย (เพิ่มการเช็กสวิตช์ปลดล็อก)
    void CastUltimateSkill()
    {
        // 1. ถ้ายังไม่ได้ซื้อคัมภีร์ ห้ามใช้งาน
        if (!isUltimateUnlocked)
        {
            Debug.Log("ยังไม่ได้ซื้อคัมภีร์หยุดเวลา!");
            return;
        }

        int finalCost = Mathf.Max(0, ultimateManaCost - ultimateManaDiscount);
        if (Time.timeScale < 1f) return;

        if (playerMana != null && playerMana.UseMana(finalCost))
        {
            StartCoroutine(SupportBulletTimeRoutine());
        }
    }

    // 🌟 ฟังก์ชันสำหรับให้พ่อค้าเรียกปลดล็อกท่าไม้ตาย
    public void UnlockUltimate()
    {
        isUltimateUnlocked = true;
        PlayerPrefs.SetInt("Unlock_Ultimate", 1); // 🌟 บันทึกสถานะข้าม Scene
        PlayerPrefs.Save();
        Debug.Log("ปลดล็อกท่าหยุดเวลาสำเร็จ!");
    }

    private IEnumerator SupportBulletTimeRoutine()
    {
        if (audioSource != null && timeStopSound != null) audioSource.PlayOneShot(timeStopSound);

        Time.timeScale = 0.05f;
        Image overlayImage = null;
        float maxAlpha = 0.5f;
        Color grayColor = new Color(0.2f, 0.2f, 0.2f, maxAlpha);

        if (bulletTimeVFX != null)
        {
            bulletTimeVFX.SetActive(true);
            overlayImage = bulletTimeVFX.GetComponent<Image>();
        }
        if (overlayImage != null) overlayImage.color = new Color(1f, 1f, 1f, 0.7f);

        yield return new WaitForSecondsRealtime(0.15f);
        Time.timeScale = 0.4f;

        if (overlayImage != null)
        {
            float fadeTime = 0.2f;
            for (float t = 0; t < fadeTime; t += Time.unscaledDeltaTime)
            {
                overlayImage.color = Color.Lerp(new Color(1f, 1f, 1f, 0.7f), grayColor, t / fadeTime);
                yield return null;
            }
            overlayImage.color = grayColor;
        }

        yield return new WaitForSecondsRealtime(ultimateDuration);

        if (overlayImage != null)
        {
            Color c = overlayImage.color;
            float fadeTime = 0.2f;
            for (float t = 0; t < fadeTime; t += Time.unscaledDeltaTime)
            {
                c.a = Mathf.Lerp(maxAlpha, 0f, t / fadeTime);
                overlayImage.color = c;
                yield return null;
            }
        }
        Time.timeScale = 1f;
        if (bulletTimeVFX != null) bulletTimeVFX.SetActive(false);
    }
}