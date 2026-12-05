using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using System.Collections; // 🌟 เพิ่มสำหรับใช้ Coroutine

public class NPCShop : MonoBehaviour
{
    [Header("Shop UI")]
    public GameObject shopCanvas;
    public Text messageText;
    public GameObject firstShopButton;

    [Header("ปุ่ม F ลอยบนหัว (Interact UI)")]
    public GameObject interactUI;

    [Header("🌟 UI แจ้งเตือนเด้งกลางหน้าจอ (Popup Notice)")]
    public GameObject popupPanel;     // วัตถุกรอบป๊อปอัปเด้ง
    public Text popupText;            // ข้อความในป๊อปอัป
    private Coroutine popupCoroutine;

    [Header("Item To Sell (ยาเลือด)")]
    public string potionName = "HealPotion";
    public Sprite potionIcon;
    public int potionPrice = 10;
    public float potionCooldown = 2f;

    [Header("Item To Sell (ยามานา)")]
    public string manaPotionName = "ManaPotion";
    public Sprite manaPotionIcon;
    public int manaPotionPrice = 15;
    public float manaPotionCooldown = 2f;

    [Header("Item To Sell (คัมภีร์หยุดเวลา - ช่องกลาง)")]
    public int recipePrice = 100;
    public Button recipeBuyButton;

    private PlayerInventory playerInventory;
    private bool canInteract = false;
    private bool isShopOpen = false;

    void Start()
    {
        if (shopCanvas == null)
        {
            Transform canvasTrans = transform.Find("Shop Canvas");
            if (canvasTrans == null) canvasTrans = transform.Find("Canvas");
            if (canvasTrans == null) canvasTrans = transform.Find("ShopPanel");

            if (canvasTrans != null) shopCanvas = canvasTrans.gameObject;
            else
            {
                Canvas foundCanvas = GetComponentInChildren<Canvas>(true);
                if (foundCanvas != null) shopCanvas = foundCanvas.gameObject;
            }
        }

        if (shopCanvas != null) shopCanvas.SetActive(false);
        if (interactUI != null) interactUI.SetActive(false);
        if (popupPanel != null) popupPanel.SetActive(false); // ซ่อนป๊อปอัปตอนเริ่ม
    }

    void Update()
    {
        Gamepad pad = Gamepad.current;
        bool interactPressed = Input.GetKeyDown(KeyCode.F);
        if (pad != null && pad.dpad.up.wasPressedThisFrame)
        {
            interactPressed = true;
        }

        if (canInteract && interactPressed)
        {
            ToggleShop();
            return;
        }

        // กดปุ่ม B / Circle บนจอย หรือ ESC เพื่อปิดหน้าร้านค้าได้ทันที
        if (isShopOpen && ((pad != null && pad.buttonEast.wasPressedThisFrame) || Input.GetKeyDown(KeyCode.Escape)))
        {
            ToggleShop();
        }
    }

    public void ToggleShop()
    {
        if (shopCanvas != null)
        {
            isShopOpen = !shopCanvas.activeSelf;
            shopCanvas.SetActive(isShopOpen);

            Time.timeScale = isShopOpen ? 0f : 1f;

            if (isShopOpen)
            {
                EventSystem.current.SetSelectedGameObject(null);
                EventSystem.current.SetSelectedGameObject(firstShopButton);

                if (messageText != null)
                {
                    int currentSouls = PlayerPrefs.GetInt("Player_Souls", 0);
                    messageText.text = "ยินดีต้อนรับ! ตอนนี้คุณมี " + currentSouls + " วิญญาณ\nต้องการซื้ออะไรดี?";
                }

                if (PlayerPrefs.GetInt("Unlock_Ultimate", 0) == 1 && recipeBuyButton != null)
                {
                    recipeBuyButton.interactable = false;
                }

                if (interactUI != null) interactUI.SetActive(false);
            }
            else
            {
                if (interactUI != null && canInteract) interactUI.SetActive(true);
            }
        }
    }

    public void BuyPotion()
    {
        int currentSouls = PlayerPrefs.GetInt("Player_Souls", 0);
        if (currentSouls >= potionPrice && playerInventory != null)
        {
            PlayerPrefs.SetInt("Player_Souls", currentSouls - potionPrice);
            PlayerPrefs.Save();

            ItemData boughtItem = new ItemData();
            boughtItem.itemName = potionName;
            boughtItem.itemIcon = potionIcon;
            boughtItem.amount = 1;
            boughtItem.cooldownTime = potionCooldown;

            playerInventory.AddItem(boughtItem);

            int remainingSouls = PlayerPrefs.GetInt("Player_Souls", 0);
            if (messageText != null) messageText.text = "ซื้อยาเลือดสำเร็จ! เหลือเงิน: " + remainingSouls + " Souls";
        }
        else if (messageText != null)
        {
            messageText.text = "เงินไม่พอนะ!";
        }
    }

    public void BuyManaPotion()
    {
        int currentSouls = PlayerPrefs.GetInt("Player_Souls", 0);
        if (currentSouls >= manaPotionPrice && playerInventory != null)
        {
            PlayerPrefs.SetInt("Player_Souls", currentSouls - manaPotionPrice);
            PlayerPrefs.Save();

            ItemData boughtItem = new ItemData();
            boughtItem.itemName = manaPotionName;
            boughtItem.itemIcon = manaPotionIcon;
            boughtItem.amount = 1;
            boughtItem.cooldownTime = manaPotionCooldown;

            playerInventory.AddItem(boughtItem);

            int remainingSouls = PlayerPrefs.GetInt("Player_Souls", 0);
            if (messageText != null) messageText.text = "ซื้อยามานาสำเร็จ! เหลือเงิน: " + remainingSouls + " Souls";
        }
        else if (messageText != null)
        {
            messageText.text = "เงินไม่พอนะ!";
        }
    }

    public void BuyTimeStopRecipe()
    {
        if (PlayerPrefs.GetInt("Unlock_Ultimate", 0) == 1)
        {
            if (messageText != null) messageText.text = "คุณปลดล็อกคัมภีร์นี้ไปแล้ว!";
            return;
        }
        int currentSouls = PlayerPrefs.GetInt("Player_Souls", 0);

        if (currentSouls >= recipePrice)
        {
            PlayerPrefs.SetInt("Player_Souls", currentSouls - recipePrice);
            PlayerPrefs.SetInt("Unlock_Ultimate", 1);
            PlayerPrefs.Save();
            

            if (PlayerCombat.instance != null)
            {
                PlayerCombat.instance.UnlockUltimate();
            }

            if (recipeBuyButton != null) recipeBuyButton.interactable = false;

            int remainingSouls = PlayerPrefs.GetInt("Player_Souls", 0);
            if (messageText != null) messageText.text = "ซื้อคัมภีร์สำเร็จ! เหลือเงิน: " + remainingSouls + " Souls";

            // 🌟 เรียกป๊อปอัปเด้งขึ้นมาบอกวิธีใช้งาน!
            ShowPopupNotification(" Unlock UltimateSkill \n[Press V]");
        }
        else if (messageText != null)
        {
            messageText.text = "เงินไม่พอนะ!";
        }
    }

    // 🌟 ฟังก์ชันสั่งป๊อปอัปเด้งขึ้นมา แล้วซ่อนเองเมื่อครบ 2.5 วินาที
    public void ShowPopupNotification(string message)
    {
        if (popupPanel != null && popupText != null)
        {
            if (popupCoroutine != null) StopCoroutine(popupCoroutine);
            popupCoroutine = StartCoroutine(PopupRoutine(message));
        }
    }

    private IEnumerator PopupRoutine(string message)
    {
        popupText.text = message;
        popupPanel.SetActive(true);

        // ใช้ WaitForSecondsRealtime เพื่อให้เวลาเดินแม้เปิดหน้าร้านค้าอยู่ (Time.timeScale = 0)
        yield return new WaitForSecondsRealtime(2.5f);

        popupPanel.SetActive(false);
    }

    public void CloseShop()
    {
        if (shopCanvas != null) shopCanvas.SetActive(false);
        Time.timeScale = 1f;
        isShopOpen = false;
        if (interactUI != null && canInteract) interactUI.SetActive(true);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            canInteract = true;
            playerInventory = collision.GetComponent<PlayerInventory>();
            if (playerInventory != null) playerInventory.currentNearbyShop = this;

            if (interactUI != null && !isShopOpen) interactUI.SetActive(true);
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            canInteract = false;
            if (interactUI != null) interactUI.SetActive(false);

            if (playerInventory != null) playerInventory.currentNearbyShop = null;
            playerInventory = null;
            CloseShop();
        }
    }
}