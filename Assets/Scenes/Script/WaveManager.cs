using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class WaveManager : MonoBehaviour
{
    public static WaveManager instance;

    [Header("UI แสดงผลบนหน้าจอ")]
    public TextMeshProUGUI waveCountText;
    public TextMeshProUGUI warningDirectionText;

    [Header("ตั้งค่าเวฟ (Wave Settings)")]
    public int totalWaves = 1; // ตั้งไว้ 1 สำหรับเทสต์
    private int currentWave = 0;
    private int currentWaveInRoom = 0;

    [Header("ศัตรูแยกตามเวฟ (ห้อง 1 / Tutorial)")]
    public GameObject[] wave1Enemies;
    public GameObject[] wave2Enemies;
    public GameObject[] wave3Enemies;
    public GameObject[] normalEnemies;

    [Header("บอส (ห้อง 1)")]
    public GameObject bossPrefab;

    [Header("ศัตรูแยกตามเวฟ (ห้อง 2 - น้ำแข็ง)")]
    public bool isRoom2Scene = false; // ติ๊กถูกถ้า WaveManager นี้อยู่ใน Scene map2
    public GameObject[] room2Wave1Enemies; // เช่น เพนกวิน
    public GameObject[] room2Wave2Enemies; // เช่น กอบลิน
    public GameObject[] room2Wave3Enemies; // เช่น เพนกวิน + กอบลิน
    public GameObject room2BossPrefab;     // บอสโกเลมน้ำแข็ง

    [Header("จุดเกิดศัตรู (Spawn Points)")]
    public Transform[] spawnPoints;

    [Header("สถานะปัจจุบัน (ห้ามแก้)")]
    public List<GameObject> aliveEnemies = new List<GameObject>();
    private bool isBossSpawned = false;
    private bool isRoomCleared = false;
    private bool isSpawning = false;
    private bool isWaitingForReward = false;
    private bool hasClearedFirstBoss = false; // 🌟 เช็กว่าผ่านบอสตัวแรกไปหรือยัง

    [Header("ระบบแท่นอัปเกรด & แจ้งเตือน")]
    public GameObject upgradeShrinePrefab;
    public Transform spawnPoint;
    public GameObject warningPrefab;

    [Header("🌟 ระบบร้านค้าหลังตีบอส")]
    public GameObject npcShopPrefab;
    public Transform shopSpawnPoint;
    private GameObject currentShopInstance;

    [Header("🌟 ประตูมิติไปเวฟต่อไป")]
    public GameObject portalPrefab;
    public Transform portalSpawnPoint;
    private GameObject currentPortalInstance;

    [Header("🌟 อินโทรเปลี่ยนห้อง (Room Transition)")]
    public bool loadNextSceneOnWarp = true;
    public string nextRoomSceneName = ""; // ถ้าปล่อยว่างไว้: จาก map1 จะไป map2 อัตโนมัติ
    public string winSceneName = "Win";   // ชื่อ Scene หน้าชนะเมื่อจบห้อง 2
    public string room1Title = "STAGE 1";
    public string room1Subtitle = "ANCIENT DUNGEON";
    public string room2Title = "STAGE 2";
    public string room2Subtitle = "FROZEN CAVERN";
    public GameObject room2SnowfallObject; // ลาก Snowfall มาใส่เพื่อให้เปิดอัตโนมัติเมื่อเข้าห้อง 2

    public bool gameStarted = false;
    public GameObject startTrigger;

    [Header("สถานะปัจจุบัน (ห้ามแก้)")]
    public int loopCount = 0; // 🌟 เพิ่มตัวแปรนับรอบ Loop

    void Awake()
    {
        instance = this;
    }

    void Start()
    {
        if (ArrowIndicator.instance != null && startTrigger != null)
        {
            ArrowIndicator.instance.SetTarget(startTrigger.transform);
        }
    }

    public void BeginGame()
    {
        if (!gameStarted)
        {
            if (ArrowIndicator.instance != null) ArrowIndicator.instance.ClearTarget();
            gameStarted = true;
            isWaitingForReward = false;
            isSpawning = false;
            currentWave = 0;
            currentWaveInRoom = 0;
            hasClearedFirstBoss = false; // เริ่มเกมใหม่ รีเซ็ตสถานะบอส
            loopCount = 0; //
            aliveEnemies.Clear();

            StopAllCoroutines();
            StartCoroutine(StartNextWave());
        }
    }

    void Update()
    {
        if (isRoomCleared || isSpawning) return;

        aliveEnemies.RemoveAll(item => item == null);

        if (aliveEnemies.Count == 0 && currentWave > 0 && !isWaitingForReward)
        {
            isWaitingForReward = true;

            if (currentWave < totalWaves)
                OnWaveClear();
            else if (!isBossSpawned)
                OnWaveClear();
            else
            {
                if (BuffManager.instance != null) BuffManager.instance.OnWaveEnded();

                // 🌟 ถ้าชนะบอสห้อง 2 แล้ว ให้ขึ้นหน้า VICTORY แทนการย้อนกลับไปห้อง 1
                if (UseRoom2Pools())
                {
                    isRoomCleared = true;
                    TriggerVictory();
                    return;
                }

                GameObject shrine = Instantiate(upgradeShrinePrefab, spawnPoint.position, Quaternion.identity);
                UpgradeShrine shrineScript = shrine.GetComponent<UpgradeShrine>();
                if (shrineScript != null) shrineScript.isBossShrine = true;

                if (npcShopPrefab != null && shopSpawnPoint != null)
                {
                    currentShopInstance = Instantiate(npcShopPrefab, shopSpawnPoint.position, Quaternion.identity);
                }
                if (portalPrefab != null && portalSpawnPoint != null)
                {
                    currentPortalInstance = Instantiate(portalPrefab, portalSpawnPoint.position, Quaternion.identity);
                }

                if (ArrowIndicator.instance != null) ArrowIndicator.instance.SetTarget(shrine.transform);
            }
        }
    }

    void UpdateWaveUI()
    {
        if (waveCountText != null)
        {
            if (hasClearedFirstBoss)
            {
                // ถ้าเข้า Endless โหมดแล้ว โชว์แค่นี้พอ เช่น "Wave: 4", "Wave: 5"
                waveCountText.text = "Wave: " + currentWave;
            }
            else
            {
                // ช่วงแรกยังโชว์ปกติ เช่น "Wave: 1 / 3"
                waveCountText.text = "Wave: " + currentWave + " / " + totalWaves;
            }
        }
    }

    private bool UseRoom2Pools()
    {
        return isRoom2Scene || (loopCount % 2 == 1);
    }

    IEnumerator StartNextWave()
    {
        isSpawning = true;
        currentWave++;
        currentWaveInRoom++;
        UpdateWaveUI();

        yield return new WaitForSeconds(2f);

        int enemiesToSpawn = currentWave + 2;
        int waveInRoom = currentWaveInRoom;
        GameObject[] currentEnemyPool;

        if (UseRoom2Pools())
        {
            if (waveInRoom == 1) currentEnemyPool = room2Wave1Enemies;
            else if (waveInRoom == 2) currentEnemyPool = room2Wave2Enemies;
            else currentEnemyPool = room2Wave3Enemies;

            if (currentEnemyPool == null || currentEnemyPool.Length == 0)
                currentEnemyPool = (room2Wave3Enemies != null && room2Wave3Enemies.Length > 0) ? room2Wave3Enemies : normalEnemies;
        }
        else
        {
            if (waveInRoom == 1) currentEnemyPool = wave1Enemies;
            else if (waveInRoom == 2) currentEnemyPool = wave2Enemies;
            else if (waveInRoom == 3) currentEnemyPool = wave3Enemies;
            else currentEnemyPool = normalEnemies;
        }

        if (currentEnemyPool == null || currentEnemyPool.Length == 0) currentEnemyPool = normalEnemies;

        Transform playerPos = GameObject.FindGameObjectWithTag("Player").transform;
        float centerX = (playerPos != null) ? playerPos.position.x : 0f;

        for (int i = 0; i < enemiesToSpawn; i++)
        {
            GameObject randomEnemy = currentEnemyPool[Random.Range(0, currentEnemyPool.Length)];
            Transform chosenPoint = spawnPoints[Random.Range(0, spawnPoints.Length)];

            if (currentWave == 1)
            {
                foreach (Transform pt in spawnPoints) { if (pt.position.x > centerX) { chosenPoint = pt; break; } }
            }
            else if (currentWave == 2)
            {
                foreach (Transform pt in spawnPoints) { if (pt.position.x < centerX) { chosenPoint = pt; break; } }
            }

            if (ArrowIndicator.instance != null) ArrowIndicator.instance.SetTarget(chosenPoint);

            if (warningDirectionText != null)
            {
                string direction = (chosenPoint.position.x < centerX) ? "LEFT" : "RIGHT";
                warningDirectionText.text = "WARNING: ENEMIES FROM THE " + direction;
                warningDirectionText.gameObject.SetActive(true);
            }

            GameObject warning = null;
            if (warningPrefab != null) warning = Instantiate(warningPrefab, chosenPoint.position, Quaternion.identity);

            yield return new WaitForSeconds(1.5f);

            if (warningDirectionText != null) warningDirectionText.gameObject.SetActive(false);
            if (warning != null) Destroy(warning);

            GameObject spawnedEnemy = Instantiate(randomEnemy, chosenPoint.position, Quaternion.identity);
            if (ArrowIndicator.instance != null) ArrowIndicator.instance.ClearTarget();

            // 🌟 เช็กมอนสเตอร์เดินพื้น (โครงกระดูก)
            Enemy enemyScript = spawnedEnemy.GetComponent<Enemy>();
            if (enemyScript != null)
            {
                enemyScript.SetTutorialWave(currentWave, i);
                enemyScript.SetLoopDifficulty(hasClearedFirstBoss, loopCount, currentWave);
            }
            FlyingEnemy flyingEnemyScript = spawnedEnemy.GetComponent<FlyingEnemy>();
            if (flyingEnemyScript != null)
            {
                flyingEnemyScript.SetLoopDifficulty(hasClearedFirstBoss, loopCount, currentWave);
            }
            // 🌟 เช็กมอนสเตอร์เพนกวิน
            PenguinEnemy penguinScript = spawnedEnemy.GetComponent<PenguinEnemy>();
            if (penguinScript != null)
            {
                penguinScript.SetTutorialWave(currentWave, i);
                penguinScript.SetLoopDifficulty(hasClearedFirstBoss, loopCount, currentWave);
            }
            // 🌟 เช็กมอนสเตอร์กอบลิน (ธนู)
            GoblinEnemy goblinScript = spawnedEnemy.GetComponent<GoblinEnemy>();
            if (goblinScript != null)
            {
                goblinScript.SetTutorialWave(currentWave, i);
                goblinScript.SetLoopDifficulty(hasClearedFirstBoss, loopCount, currentWave);
            }

            aliveEnemies.Add(spawnedEnemy);
            yield return new WaitForSeconds(0.5f);
        }

        isSpawning = false;
    }

    IEnumerator SpawnBoss()
    {
        isSpawning = true;
        isBossSpawned = true;

        if (warningDirectionText != null)
        {
            warningDirectionText.text = "WARNING: BOSS APPROACHING!";
            warningDirectionText.color = Color.red;
            warningDirectionText.gameObject.SetActive(true);
        }

        yield return new WaitForSeconds(3f);
        if (warningDirectionText != null) warningDirectionText.gameObject.SetActive(false);

        Transform bossPoint = spawnPoints[0];
        GameObject warning = null;
        if (warningPrefab != null)
        {
            warning = Instantiate(warningPrefab, bossPoint.position, Quaternion.identity);
            warning.transform.localScale = new Vector3(3f, 3f, 1f);
        }

        yield return new WaitForSeconds(1.5f);
        if (warning != null) Destroy(warning);

        GameObject chosenBossPrefab = (UseRoom2Pools() && room2BossPrefab != null) ? room2BossPrefab : bossPrefab;
        GameObject spawnedBoss = Instantiate(chosenBossPrefab, bossPoint.position, Quaternion.identity);
        aliveEnemies.Add(spawnedBoss);
        Boss bossScript = spawnedBoss.GetComponent<Boss>();
        if (bossScript != null)
        {
            bossScript.SetLoopDifficulty(hasClearedFirstBoss, loopCount);
        }
        IceGolemBoss iceGolemScript = spawnedBoss.GetComponent<IceGolemBoss>();
        if (iceGolemScript != null)
        {
            iceGolemScript.SetLoopDifficulty(hasClearedFirstBoss, loopCount);
        }

        BossCutscene cutsceneManager = FindObjectOfType<BossCutscene>();
        if (cutsceneManager != null) cutsceneManager.PlayCutscene(spawnedBoss.transform);

        isSpawning = false;
    }

    private void TriggerVictory()
    {
        BuffManager.ClearSavedBuffs();

        RoomTransitionIntro intro = RoomTransitionIntro.instance;
        if (intro == null)
        {
            GameObject introObj = new GameObject("RoomTransitionIntro");
            intro = introObj.AddComponent<RoomTransitionIntro>();
        }

        string targetScene = (!string.IsNullOrEmpty(winSceneName) && Application.CanStreamedLevelBeLoaded(winSceneName))
            ? winSceneName
            : "Menu";

        intro.PlaySceneTransition(targetScene, "VICTORY!", "YOU CONQUERED THE DUNGEON");
    }

    // ฟังก์ชันเมื่อจบเวฟ
    void OnWaveClear()
    {
        if (BuffManager.instance != null) BuffManager.instance.OnWaveEnded();
        GameObject shrine = Instantiate(upgradeShrinePrefab, spawnPoint.position, Quaternion.identity);
        if (ArrowIndicator.instance != null) ArrowIndicator.instance.SetTarget(shrine.transform);
    }

    public void ResumeWave()
    {
        if (isRoomCleared || !isWaitingForReward || isSpawning) return;
        if (ArrowIndicator.instance != null) ArrowIndicator.instance.ClearTarget();

        isWaitingForReward = false;

        if (currentWave < totalWaves)
            StartCoroutine(StartNextWave());
        else if (!isBossSpawned)
            StartCoroutine(SpawnBoss());
    }

    // 🌟 พอผ่านบอสตัวแรกแล้วเข้าประตู จะเริ่มลูป Endless โดยบังคับใช้ Normal Enemies คละกันยาวๆ
    // 🌟 พอผ่านบอสตัวแรกแล้วเข้าประตู จะเริ่มลูป Endless
    public void StartEndlessLoop()
    {
        if (currentShopInstance != null) Destroy(currentShopInstance);
        if (currentPortalInstance != null) Destroy(currentPortalInstance);

        // ✅ ให้เป้าหมายเวฟของบอสตัวถัดไป ขยับออกไปอีก 3 เวฟ
        totalWaves = currentWave + 3;
        currentWaveInRoom = 0;

        isBossSpawned = false;
        isWaitingForReward = false;
        isSpawning = true; // ล็อกไม่ให้ Update() นับว่าจบเวฟระหว่างเล่นอินโทร
        hasClearedFirstBoss = true;
        loopCount++;

        RoomTransitionIntro intro = RoomTransitionIntro.instance;
        if (intro == null)
        {
            GameObject introObj = new GameObject("RoomTransitionIntro");
            intro = introObj.AddComponent<RoomTransitionIntro>();
        }

        if (loadNextSceneOnWarp)
        {
            string targetScene = nextRoomSceneName;
            if (string.IsNullOrEmpty(targetScene))
            {
                string currentScene = SceneManager.GetActiveScene().name;
                targetScene = currentScene.Equals("map1", System.StringComparison.OrdinalIgnoreCase) ? "map2" : "map1";
            }

            bool goingToMap2 = targetScene.Equals("map2", System.StringComparison.OrdinalIgnoreCase);
            string title = goingToMap2 ? room2Title : room1Title;
            string subtitle = goingToMap2 ? room2Subtitle : room1Subtitle;

            intro.PlaySceneTransition(targetScene, title, subtitle);
            return;
        }

        bool enteringRoom2 = UseRoom2Pools();
        string loopTitle = enteringRoom2 ? room2Title : room1Title;
        string loopSubtitle = enteringRoom2 ? room2Subtitle : room1Subtitle;

        intro.PlayIntro(
            loopTitle,
            loopSubtitle,
            onMidpoint: () =>
            {
                if (room2SnowfallObject != null)
                {
                    room2SnowfallObject.SetActive(enteringRoom2);
                }
            },
            onComplete: () =>
            {
                StartCoroutine(StartNextWave());
            }
        );
    }
}
