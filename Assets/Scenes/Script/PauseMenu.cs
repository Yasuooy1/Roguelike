using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PauseMenu : MonoBehaviour
{
    public static bool GameIsPaused = false;

    [Header("UI เมนูหยุดเกม")]
    public GameObject pauseMenuUI;
    [Header("ปุ่มแรกที่จะให้เลือก")]
    public GameObject firstSelectedButton;

    [Header("UI แสดงบัฟใน PauseMenu (ลากกรอบ Pixel UI ของทีมมาใส่)")]
    public TMP_FontAsset customFont;
    public RectTransform buffListContainer;
    public GameObject buffSlotPrefab;
    public Image selectedBuffIcon;
    public TextMeshProUGUI selectedBuffNameText;
    public TextMeshProUGUI selectedBuffDescText;

    private readonly List<Image> _slotBorders = new List<Image>();
    private readonly List<GameObject> _spawnedSlots = new List<GameObject>();
    private int _selectedBuffIndex = 0;

    private static readonly Color NormalBorderColor = new Color(0.35f, 0.45f, 0.6f, 0.8f);
    private static readonly Color SelectedBorderColor = new Color(0.45f, 0.9f, 1f, 1f);

    void Update()
    {
        // 🌟 ถ้าหน้าต่างเลือกการ์ด (BuffPanel) เปิดอยู่ ห้ามกดปุ่ม Pause ซ้ำเด็ดขาด!
        if (BuffManager.instance != null && BuffManager.instance.buffPanel != null && BuffManager.instance.buffPanel.activeSelf)
        {
            return;
        }

        // เช็กว่าผู้เล่นกดปุ่ม ESC หรือปุ่ม Start บนจอย
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton7))
        {
            if (GameIsPaused)
            {
                Resume();
            }
            else
            {
                Pause();
            }
            return;
        }

        // 🌟 ใช้คีย์บอร์ดซ้าย/ขวา (A/D หรือ Left/Right) เลื่อนดูรายละเอียดบัฟตอนเปิดเมนูอยู่
        if (GameIsPaused)
        {
            HandleBuffKeyboardNavigation();
        }
    }

    private void HandleBuffKeyboardNavigation()
    {
        if (BuffManager.instance == null || BuffManager.instance.currentActiveBuffs == null) return;
        int count = BuffManager.instance.currentActiveBuffs.Count;
        if (count == 0) return;

        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
        {
            _selectedBuffIndex = (_selectedBuffIndex + 1) % count;
            RefreshBuffHighlightAndDetails();
        }
        else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
        {
            _selectedBuffIndex = (_selectedBuffIndex - 1 + count) % count;
            RefreshBuffHighlightAndDetails();
        }
    }

    // ฟังก์ชันให้เกมเดินต่อ
    public void Resume()
    {
        if (pauseMenuUI != null) pauseMenuUI.SetActive(false);

        bool isBuffPanelActive = (BuffManager.instance != null && BuffManager.instance.buffPanel != null && BuffManager.instance.buffPanel.activeSelf);

        if (!isBuffPanelActive)
        {
            Time.timeScale = 1f;
            GameIsPaused = false;
        }
    }

    // ฟังก์ชันหยุดเกม
    void Pause()
    {
        if (pauseMenuUI != null) pauseMenuUI.SetActive(true);
        Time.timeScale = 0f;
        GameIsPaused = true;

        RebuildBuffListUI();

        if (firstSelectedButton != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(firstSelectedButton);
        }
    }

    // ฟังก์ชันสำหรับปุ่ม Quit ออกเกม
    public void QuitGame()
    {
        Time.timeScale = 1f;
        GameIsPaused = false;
        SceneManager.LoadScene("Menu");
    }

    private void RebuildBuffListUI()
    {
        foreach (GameObject slot in _spawnedSlots)
        {
            if (slot != null) Destroy(slot);
        }
        _spawnedSlots.Clear();
        _slotBorders.Clear();

        List<ActiveBuff> buffs = (BuffManager.instance != null) ? BuffManager.instance.currentActiveBuffs : null;

        if (buffs == null || buffs.Count == 0)
        {
            if (selectedBuffIcon != null) selectedBuffIcon.enabled = false;
            if (selectedBuffNameText != null) selectedBuffNameText.text = "No Buffs";
            if (selectedBuffDescText != null) selectedBuffDescText.text = "No active buffs yet.";
            return;
        }

        if (_selectedBuffIndex >= buffs.Count) _selectedBuffIndex = 0;

        if (buffListContainer != null)
        {
            for (int i = 0; i < buffs.Count; i++)
            {
                ActiveBuff buff = buffs[i];

                GameObject slotObj = new GameObject("BuffSlot_" + i);
                slotObj.transform.SetParent(buffListContainer, false);

                Image borderImg = slotObj.AddComponent<Image>();
                borderImg.color = NormalBorderColor;
                RectTransform slotRt = borderImg.rectTransform;
                slotRt.sizeDelta = new Vector2(68f, 68f);

                // รูปไอคอนบัฟด้านใน
                GameObject iconObj = new GameObject("Icon");
                iconObj.transform.SetParent(slotObj.transform, false);
                Image iconImg = iconObj.AddComponent<Image>();
                iconImg.sprite = buff.buffIcon;
                iconImg.preserveAspect = true;
                iconImg.color = buff.buffIcon != null ? Color.white : new Color(0.2f, 0.25f, 0.35f, 1f);
                RectTransform iconRt = iconImg.rectTransform;
                iconRt.anchorMin = Vector2.zero;
                iconRt.anchorMax = Vector2.one;
                iconRt.offsetMin = new Vector2(4f, 4f);
                iconRt.offsetMax = new Vector2(-4f, -4f);

                // ตัวเลข Stack มุมขวาล่าง
                if (buff.stackCount > 1)
                {
                    GameObject stackObj = new GameObject("Stack");
                    stackObj.transform.SetParent(slotObj.transform, false);
                    TextMeshProUGUI stackTmp = stackObj.AddComponent<TextMeshProUGUI>();
                    stackTmp.text = "x" + buff.stackCount;
                    stackTmp.fontSize = 18f;
                    stackTmp.fontStyle = FontStyles.Bold;
                    stackTmp.color = Color.yellow;
                    stackTmp.alignment = TextAlignmentOptions.BottomRight;
                    RectTransform stackRt = stackTmp.rectTransform;
                    stackRt.anchorMin = Vector2.zero;
                    stackRt.anchorMax = Vector2.one;
                    stackRt.offsetMin = new Vector2(4f, 2f);
                    stackRt.offsetMax = new Vector2(-4f, -2f);
                }

                _spawnedSlots.Add(slotObj);
                _slotBorders.Add(borderImg);
            }
        }

        RefreshBuffHighlightAndDetails();
    }

    private void RefreshBuffHighlightAndDetails()
    {
        if (BuffManager.instance == null || BuffManager.instance.currentActiveBuffs == null) return;
        List<ActiveBuff> buffs = BuffManager.instance.currentActiveBuffs;
        if (buffs.Count == 0) return;

        _selectedBuffIndex = Mathf.Clamp(_selectedBuffIndex, 0, buffs.Count - 1);

        for (int i = 0; i < _slotBorders.Count; i++)
        {
            bool isSelected = (i == _selectedBuffIndex);
            _slotBorders[i].color = isSelected ? SelectedBorderColor : NormalBorderColor;
            _slotBorders[i].transform.localScale = isSelected ? Vector3.one * 1.12f : Vector3.one;
        }

        ActiveBuff current = buffs[_selectedBuffIndex];
        string desc = !string.IsNullOrEmpty(current.description)
            ? current.description
            : BuffManager.instance.GetBuffDescription(current.buffName);

        if (selectedBuffIcon != null)
        {
            selectedBuffIcon.enabled = current.buffIcon != null;
            selectedBuffIcon.sprite = current.buffIcon;
        }

        if (selectedBuffNameText != null)
        {
            string stackLabel = current.stackCount > 1 ? $" (x{current.stackCount})" : "";
            selectedBuffNameText.text = current.buffName + stackLabel;
        }

        if (selectedBuffDescText != null)
        {
            selectedBuffDescText.text = string.IsNullOrEmpty(desc) ? "-" : desc;
        }
    }

    private TMP_FontAsset GetProjectFont()
    {
        if (customFont != null) return customFont;

        if (BuffManager.instance != null && BuffManager.instance.buffDescTexts != null)
        {
            foreach (TextMeshProUGUI tmp in BuffManager.instance.buffDescTexts)
            {
                if (tmp != null && tmp.font != null) return tmp.font;
            }
        }
        if (pauseMenuUI != null)
        {
            TextMeshProUGUI existing = pauseMenuUI.GetComponentInChildren<TextMeshProUGUI>(true);
            if (existing != null && existing.font != null) return existing.font;
        }
        return null;
    }
}
