using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class StartWaveCrystal : MonoBehaviour
{
    [Header("ลาก WaveManager ในฉากมาใส่ช่องนี้")]
    public WaveManager waveManager;

    [Header("UI ปุ่มกด (ใส่ Sprite กรอบ + ฟอนต์พิกเซล หรือลาก Interact UI เอง)")]
    public GameObject interactUI;
    public Sprite promptFrameSprite;
    public TMP_FontAsset pixelFont;
    public float promptOffsetY = 2.3f;
    public Vector2 promptFrameSize = new Vector2(460f, 140f);
    public Vector2 promptTextOffset = Vector2.zero;

    [Header("เอฟเฟกต์ & เสียงตอนเริ่มเวฟ (ไม่ใส่ก็ได้)")]
    public GameObject effectOnStart;
    public AudioClip activateSound;
    [Range(0f, 1f)] public float soundVolume = 1f;

    private bool playerInRange = false;
    private bool hasStarted = false;
    private bool createdPromptInternally = false;

    void Start()
    {
        if (waveManager == null) waveManager = WaveManager.instance;
        if (interactUI == null)
        {
            interactUI = CreatePromptWithPixelStyle();
            createdPromptInternally = true;
        }
        if (interactUI != null) interactUI.SetActive(false);
    }

    GameObject CreatePromptWithPixelStyle()
    {
        GameObject canvasObj = new GameObject("CrystalInteractPrompt");
        canvasObj.transform.position = new Vector3(transform.position.x, transform.position.y + promptOffsetY, 0f);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        canvas.sortingOrder = 100;

        RectTransform canvasRt = canvasObj.GetComponent<RectTransform>();
        canvasRt.sizeDelta = new Vector2(300f, 64f);
        canvasRt.localScale = Vector3.one * 0.013f;

        Image bg = canvasObj.AddComponent<Image>();
        bg.raycastTarget = false;
        if (promptFrameSprite != null)
        {
            bg.sprite = promptFrameSprite;
            bg.type = promptFrameSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = Color.white;
        }
        else
        {
            bg.color = new Color(0.05f, 0.08f, 0.14f, 0.88f);
        }

        GameObject textObj = new GameObject("PromptText");
        textObj.transform.SetParent(canvasObj.transform, false);
        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        if (pixelFont != null) tmp.font = pixelFont;
        tmp.text = "[ F / D-PAD UP ]";
        tmp.fontSize = 22f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;

        RectTransform textRt = tmp.rectTransform;
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(20f + promptTextOffset.x, 8f + promptTextOffset.y);
        textRt.offsetMax = new Vector2(-20f + promptTextOffset.x, -8f + promptTextOffset.y);

        // ใช้ขนาดกรอบจาก promptFrameSize (หรือขยายเพิ่มถ้าข้อความกว้างกว่า)
        tmp.ForceMeshUpdate();
        float fitWidth = Mathf.Max(promptFrameSize.x, tmp.preferredWidth + 110f);
        canvasRt.sizeDelta = new Vector2(fitWidth, promptFrameSize.y);

        return canvasObj;
    }

    void Update()
    {
        if (!playerInRange || hasStarted) return;

        bool interactPressed = Input.GetKeyDown(KeyCode.F);
        Gamepad pad = Gamepad.current;
        if (pad != null && pad.dpad.up.wasPressedThisFrame)
        {
            interactPressed = true;
        }

        if (interactPressed)
        {
            ActivateCrystal();
        }
    }

    void ActivateCrystal()
    {
        hasStarted = true;
        if (interactUI != null) interactUI.SetActive(false);

        if (activateSound != null)
        {
            SFX2D.Play(activateSound, soundVolume);
        }

        if (effectOnStart != null)
        {
            Instantiate(effectOnStart, transform.position, Quaternion.identity);
        }

        if (waveManager == null) waveManager = WaveManager.instance;
        if (waveManager != null)
        {
            waveManager.BeginGame();
        }

        gameObject.SetActive(false);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (hasStarted) return;
        if (collision.CompareTag("Player"))
        {
            playerInRange = true;
            if (interactUI != null) interactUI.SetActive(true);
        }
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (hasStarted || playerInRange) return;
        if (collision.CompareTag("Player"))
        {
            playerInRange = true;
            if (interactUI != null) interactUI.SetActive(true);
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            playerInRange = false;
            if (interactUI != null) interactUI.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (createdPromptInternally && interactUI != null)
        {
            Destroy(interactUI);
        }
    }
}
