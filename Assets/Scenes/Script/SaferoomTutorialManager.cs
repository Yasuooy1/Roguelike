using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Interactive step-by-step guided tutorial for the Saferoom.
/// Uses the game's real keybindings (Arrows, Shift, Z/X/C auto-shoot),
/// disables legacy TutorialPopup/TutorialTrigger to avoid conflicts,
/// and awards Souls + optional free Starter Buff upon completion.
/// </summary>
public class SaferoomTutorialManager : MonoBehaviour
{
    private const string TutorialDoneKey = "Tutorial_Completed";
    private const string TutorialRewardKey = "Tutorial_RewardClaimed";
    private const string PlayerSoulsKey = "Player_Souls";

    [Header("Tutorial Target (Optional)")]
    [Tooltip("Existing dummy in Saferoom (or assign Dummy Prefab to spawn near the player).")]
    [SerializeField] private GameObject tutorialDummy;
    [SerializeField] private GameObject dummyPrefab;
    [SerializeField] private Transform dummySpawnPoint;
    [SerializeField] private float dummySpawnDistanceFromPlayer = 3.5f;

    [Header("Reward Settings")]
    [SerializeField] private int rewardSouls = 20;
    [SerializeField] private bool grantFreeStarterBuff = true;
    [SerializeField] private GameObject soulVisualPrefab;
    [SerializeField] private Transform rewardSpawnPoint;
    [SerializeField] private GameObject exitPortalToUnlock;

    [Header("Tutorial UI (ใส่ Sprite กรอบ + ฟอนต์พิกเซล หรือลาก UI ใน Canvas มาใส่เอง)")]
    [SerializeField] private Sprite bannerFrameSprite;
    [SerializeField] private TMP_FontAsset pixelFont;
    [SerializeField] private Vector2 bannerSize = new Vector2(900f, 130f);
    [SerializeField] private bool autoResizeBannerWidth = true;
    [SerializeField] private float bannerHorizontalPadding = 110f;
    [SerializeField] private float minBannerWidth = 420f;
    [SerializeField] private float maxBannerWidth = 1400f;
    [SerializeField] private GameObject tutorialBannerRoot;
    [SerializeField] private TextMeshProUGUI stepTitleText;
    [SerializeField] private TextMeshProUGUI stepInstructionText;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioClip stepCompleteSfx;
    [SerializeField] private AudioClip rewardSfx;

    [Header("Testing")]
    [Tooltip("If true, tutorial runs even if already completed before (reward is still granted once).")]
    [SerializeField] private bool replayTutorialInEditor = false;

    private GameObject _activeDummy;

    private void Start()
    {
        DisableLegacyTutorials();

        bool alreadyDone = PlayerPrefs.GetInt(TutorialDoneKey, 0) == 1;
        if (alreadyDone && !replayTutorialInEditor)
        {
            if (tutorialBannerRoot != null) tutorialBannerRoot.SetActive(false);
            if (exitPortalToUnlock != null) exitPortalToUnlock.SetActive(true);
            return;
        }

        SetupBannerUIIfNeeded();
        StartCoroutine(TutorialSequence());
    }

    private void DisableLegacyTutorials()
    {
        TutorialPopup[] oldPopups = FindObjectsOfType<TutorialPopup>(true);
        foreach (TutorialPopup popup in oldPopups)
        {
            popup.gameObject.SetActive(false);
        }

        TutorialTrigger[] oldTriggers = FindObjectsOfType<TutorialTrigger>(true);
        foreach (TutorialTrigger trigger in oldTriggers)
        {
            trigger.gameObject.SetActive(false);
        }
    }

    private IEnumerator TutorialSequence()
    {
        // รอให้อินโทรเปลี่ยนฉาก (SAFEROOM) จบก่อน ค่อยโชว์แบนเนอร์ Tutorial จะได้ไม่ทับกัน
        if (tutorialBannerRoot != null) tutorialBannerRoot.SetActive(false);
        while (RoomTransitionIntro.instance != null && RoomTransitionIntro.instance.IsPlaying)
        {
            yield return null;
        }

        // STEP 1: Movement, Jump & Dash (Keyboard + Gamepad)
        bool moved = false;
        bool jumped = false;
        bool dashed = false;
        float moveHoldTime = 0f;

        bool hasPad = Gamepad.current != null;
        string movePrompt = hasPad
            ? "Move [ L-STICK / ARROWS ], Jump [ A / UP ], Dash [ LB / SHIFT ]"
            : "Move [ LEFT / RIGHT ], Jump [ UP ], and Dash [ SHIFT ]";
        SetBanner("TUTORIAL  1 / 4  -  MOVEMENT", movePrompt);

        while (!(moved && jumped && dashed))
        {
            Gamepad pad = Gamepad.current;
            bool moveInput = Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.D);
            if (pad != null && (Mathf.Abs(pad.leftStick.x.ReadValue()) > 0.3f || Mathf.Abs(pad.dpad.x.ReadValue()) > 0.3f))
            {
                moveInput = true;
            }
            if (moveInput)
            {
                moveHoldTime += Time.deltaTime;
                if (moveHoldTime >= 0.4f) moved = true;
            }

            bool jumpInput = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.Space);
            if (pad != null && pad.buttonSouth.wasPressedThisFrame) jumpInput = true;
            if (jumpInput) jumped = true;

            bool dashInput = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
            if (pad != null && pad.leftShoulder.wasPressedThisFrame) dashInput = true;
            if (dashInput) dashed = true;

            yield return null;
        }

        PlaySfx(stepCompleteSfx);
        SetBanner("NICE!", "Movement & Dash Complete");
        yield return new WaitForSeconds(0.9f);

        // STEP 2: Elemental Auto-Shoot (Keyboard Z/X/C + Gamepad X/Y/B)
        int elementPresses = 0;
        hasPad = Gamepad.current != null;
        string elementKeys = hasPad ? "[X/Z] Fire  [Y/X] Water  [B/C] Lightning" : "[Z] Fire  [X] Water  [C] Lightning";
        SetBanner("TUTORIAL  2 / 4  -  ELEMENTAL CAST", $"Press {elementKeys}  (3 orbs = Auto-Shoot!)");

        while (elementPresses < 3)
        {
            Gamepad pad = Gamepad.current;
            bool elemPressed = Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.C);
            if (pad != null && (pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame))
            {
                elemPressed = true;
            }

            if (elemPressed)
            {
                elementPresses++;
                SetBanner("TUTORIAL  2 / 4  -  ELEMENTAL CAST", $"Orbs Charged: {elementPresses} / 3   ({elementKeys})");
            }
            yield return null;
        }

        PlaySfx(stepCompleteSfx);
        SetBanner("GREAT SHOT!", "Now let's break a Dummy's Elemental Armor!");
        yield return new WaitForSeconds(1.1f);

        // Spawn or activate dummy near the player for Steps 3 & 4
        _activeDummy = tutorialDummy;
        if (_activeDummy == null && dummyPrefab != null)
        {
            Vector3 spawnPos;
            if (dummySpawnPoint != null)
            {
                spawnPos = new Vector3(dummySpawnPoint.position.x, dummySpawnPoint.position.y, 0f);
            }
            else
            {
                Transform player = GameObject.FindGameObjectWithTag("Player")?.transform;
                if (player != null)
                {
                    float dir = player.localScale.x < 0f ? -1f : 1f;
                    spawnPos = new Vector3(player.position.x + dir * dummySpawnDistanceFromPlayer, player.position.y, 0f);
                }
                else
                {
                    spawnPos = new Vector3(transform.position.x + dummySpawnDistanceFromPlayer, transform.position.y, 0f);
                }
            }
            _activeDummy = Instantiate(dummyPrefab, spawnPos, Quaternion.identity);
        }
        else if (_activeDummy != null)
        {
            _activeDummy.SetActive(true);
        }

        // STEP 3 & 4: Break Dummy's Elemental Puzzle & Defeat It
        if (_activeDummy != null)
        {
            KeepDummyPuzzleUpright(_activeDummy);
            SetBanner("TUTORIAL  3 / 4  -  BREAK ARMOR", "Match the 3 icons above the Dummy!  [Z] Fire  [X] Water  [C] Lightning");
            while (_activeDummy != null && !IsDummyBroken(_activeDummy))
            {
                KeepDummyPuzzleUpright(_activeDummy);
                yield return null;
            }

            if (_activeDummy != null)
            {
                PlaySfx(stepCompleteSfx);
                SetBanner("TUTORIAL  4 / 4  -  FINISH IT!", "ARMOR BROKEN! Keep firing [Z / X / C] to defeat the Dummy!");
                while (_activeDummy != null)
                {
                    KeepDummyPuzzleUpright(_activeDummy);
                    yield return null;
                }
            }
        }

        // COMPLETE & GRANT REWARD
        CompleteTutorialAndReward();
    }

    private void LateUpdate()
    {
        if (_activeDummy != null)
        {
            KeepDummyPuzzleUpright(_activeDummy);
        }
    }

    private void KeepDummyPuzzleUpright(GameObject dummy)
    {
        if (dummy == null) return;

        GameObject puzzleCanvas = null;
        Enemy enemy = dummy.GetComponent<Enemy>();
        if (enemy != null) puzzleCanvas = enemy.puzzleCanvas;
        else
        {
            PenguinEnemy penguin = dummy.GetComponent<PenguinEnemy>();
            if (penguin != null) puzzleCanvas = penguin.puzzleCanvas;
            else
            {
                GoblinEnemy goblin = dummy.GetComponent<GoblinEnemy>();
                if (goblin != null) puzzleCanvas = goblin.puzzleCanvas;
            }
        }

        if (puzzleCanvas != null)
        {
            if (puzzleCanvas.transform.lossyScale.x < 0f)
            {
                Vector3 scale = puzzleCanvas.transform.localScale;
                scale.x = -scale.x;
                puzzleCanvas.transform.localScale = scale;
            }

            Vector3 rot = puzzleCanvas.transform.eulerAngles;
            if (Mathf.Abs(Mathf.DeltaAngle(rot.y, 0f)) > 1f)
            {
                rot.y = 0f;
                puzzleCanvas.transform.eulerAngles = rot;
            }
        }
    }

    private bool IsDummyBroken(GameObject dummy)
    {
        Enemy enemy = dummy.GetComponent<Enemy>();
        if (enemy != null) return enemy.isBroken;

        PenguinEnemy penguin = dummy.GetComponent<PenguinEnemy>();
        if (penguin != null) return penguin.isBroken;

        GoblinEnemy goblin = dummy.GetComponent<GoblinEnemy>();
        if (goblin != null) return goblin.isBroken;

        IceGolemBoss boss = dummy.GetComponent<IceGolemBoss>();
        if (boss != null) return boss.isBroken;

        return false;
    }

    private void CompleteTutorialAndReward()
    {
        PlayerPrefs.SetInt(TutorialDoneKey, 1);

        bool firstTimeReward = (PlayerPrefs.GetInt(TutorialRewardKey, 0) == 0) || replayTutorialInEditor;
        if (firstTimeReward)
        {
            if (rewardSouls > 0)
            {
                int currentSouls = PlayerPrefs.GetInt(PlayerSoulsKey, 0);
                PlayerPrefs.SetInt(PlayerSoulsKey, currentSouls + rewardSouls);
                SpawnSoulVisuals();
            }

            PlayerPrefs.SetInt(TutorialRewardKey, 1);
            PlayerPrefs.Save();

            PlaySfx(rewardSfx != null ? rewardSfx : stepCompleteSfx);

            string rewardMsg = rewardSouls > 0 && grantFreeStarterBuff
                ? $"Reward Earned: +{rewardSouls} SOULS & 1 FREE BUFF!"
                : (grantFreeStarterBuff ? "Reward Earned: Choose 1 FREE STARTER BUFF!" : $"Reward Earned: +{rewardSouls} SOULS");
            SetBanner("TUTORIAL COMPLETE!", rewardMsg);

            if (grantFreeStarterBuff && BuffManager.instance != null)
            {
                StartCoroutine(OpenStarterBuffAfterDelay(1.5f));
            }
        }
        else
        {
            PlayerPrefs.Save();
            PlaySfx(stepCompleteSfx);
            SetBanner("TUTORIAL COMPLETE!", "You are ready for the dungeon!");
        }

        if (exitPortalToUnlock != null)
        {
            exitPortalToUnlock.SetActive(true);
        }

        StartCoroutine(HideBannerAfterDelay(3.5f));
    }

    private void SpawnSoulVisuals()
    {
        if (soulVisualPrefab == null) return;

        Transform player = GameObject.FindGameObjectWithTag("Player")?.transform;
        Vector3 origin = rewardSpawnPoint != null
            ? rewardSpawnPoint.position
            : (player != null ? player.position + Vector3.up * 1.5f : transform.position);

        int visualCount = Mathf.Min(rewardSouls, 8);
        for (int i = 0; i < visualCount; i++)
        {
            GameObject orb = Instantiate(soulVisualPrefab, origin, Quaternion.identity);
            Rigidbody2D rb = orb.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                Vector2 burst = new Vector2(Random.Range(-2.5f, 2.5f), Random.Range(2.5f, 4.5f));
                rb.AddForce(burst, ForceMode2D.Impulse);
            }
        }
    }

    private IEnumerator OpenStarterBuffAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (BuffManager.instance != null)
        {
            BuffManager.instance.ShowBuffSelection(false);
        }
    }

    private IEnumerator HideBannerAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (tutorialBannerRoot != null)
        {
            tutorialBannerRoot.SetActive(false);
        }
    }

    private void SetBanner(string title, string instruction)
    {
        if (tutorialBannerRoot != null) tutorialBannerRoot.SetActive(true);
        if (stepTitleText != null) stepTitleText.text = title;
        if (stepInstructionText != null) stepInstructionText.text = instruction;

        if (autoResizeBannerWidth && tutorialBannerRoot != null)
        {
            float titleW = 0f;
            float instW = 0f;

            if (stepTitleText != null)
            {
                stepTitleText.ForceMeshUpdate();
                titleW = stepTitleText.preferredWidth;
            }
            if (stepInstructionText != null)
            {
                stepInstructionText.ForceMeshUpdate();
                instW = stepInstructionText.preferredWidth;
            }

            RectTransform rt = tutorialBannerRoot.GetComponent<RectTransform>();
            if (rt != null)
            {
                float targetWidth = Mathf.Clamp(Mathf.Max(titleW, instW) + bannerHorizontalPadding, minBannerWidth, maxBannerWidth);
                rt.sizeDelta = new Vector2(targetWidth, rt.sizeDelta.y);
            }
        }
    }

    private void PlaySfx(AudioClip clip)
    {
        if (clip != null)
        {
            SFX2D.Play(clip, 1f);
        }
    }

    private void SetupBannerUIIfNeeded()
    {
        // ถ้าลาก Text ครบทั้ง 2 ช่องแล้ว ให้ใช้ UI ที่จัดไว้เองและเปลี่ยนฟอนต์ถ้าใส่ pixelFont มา
        if (stepTitleText != null && stepInstructionText != null)
        {
            if (pixelFont != null)
            {
                stepTitleText.font = pixelFont;
                stepInstructionText.font = pixelFont;
            }
            if (bannerFrameSprite != null && tutorialBannerRoot != null)
            {
                Image existingBg = tutorialBannerRoot.GetComponent<Image>();
                if (existingBg != null)
                {
                    existingBg.sprite = bannerFrameSprite;
                    existingBg.color = Color.white;
                }
            }
            return;
        }

        // ถ้ายังไม่ได้ลาก Text ไว้ ให้สร้าง Canvas + กรอบจาก bannerFrameSprite และฟอนต์จาก pixelFont
        GameObject canvasObj = new GameObject("SaferoomTutorialCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        GameObject panelObj = new GameObject("TutorialBanner");
        panelObj.transform.SetParent(canvasObj.transform, false);
        tutorialBannerRoot = panelObj;

        Image bg = panelObj.AddComponent<Image>();
        bg.raycastTarget = false;
        if (bannerFrameSprite != null)
        {
            bg.sprite = bannerFrameSprite;
            bg.type = bannerFrameSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = Color.white;
        }
        else
        {
            bg.color = new Color(0.05f, 0.08f, 0.14f, 0.85f);
        }

        RectTransform panelRt = bg.rectTransform;
        panelRt.anchorMin = new Vector2(0.5f, 1f);
        panelRt.anchorMax = new Vector2(0.5f, 1f);
        panelRt.pivot = new Vector2(0.5f, 1f);
        panelRt.anchoredPosition = new Vector2(0f, -28f);
        panelRt.sizeDelta = bannerSize;

        GameObject titleObj = new GameObject("StepTitle");
        titleObj.transform.SetParent(panelObj.transform, false);
        stepTitleText = titleObj.AddComponent<TextMeshProUGUI>();
        if (pixelFont != null) stepTitleText.font = pixelFont;
        stepTitleText.fontSize = 24f;
        stepTitleText.fontStyle = FontStyles.Bold;
        stepTitleText.color = Color.white;
        stepTitleText.alignment = TextAlignmentOptions.Bottom;
        RectTransform titleRt = stepTitleText.rectTransform;
        titleRt.anchorMin = new Vector2(0f, 0.54f);
        titleRt.anchorMax = new Vector2(1f, 0.80f);
        titleRt.offsetMin = new Vector2(40f, 4f);
        titleRt.offsetMax = new Vector2(-40f, 0f);

        GameObject instObj = new GameObject("StepInstruction");
        instObj.transform.SetParent(panelObj.transform, false);
        stepInstructionText = instObj.AddComponent<TextMeshProUGUI>();
        if (pixelFont != null) stepInstructionText.font = pixelFont;
        stepInstructionText.fontSize = 20f;
        stepInstructionText.color = Color.white;
        stepInstructionText.alignment = TextAlignmentOptions.Top;
        RectTransform instRt = stepInstructionText.rectTransform;
        instRt.anchorMin = new Vector2(0f, 0.20f);
        instRt.anchorMax = new Vector2(1f, 0.48f);
        instRt.offsetMin = new Vector2(40f, 0f);
        instRt.offsetMax = new Vector2(-40f, -4f);
    }

    [ContextMenu("Reset Tutorial Save")]
    public void ResetTutorialSave()
    {
        PlayerPrefs.DeleteKey(TutorialDoneKey);
        PlayerPrefs.DeleteKey(TutorialRewardKey);
        PlayerPrefs.Save();
        Debug.Log("Saferoom Tutorial save reset.");
    }
}
