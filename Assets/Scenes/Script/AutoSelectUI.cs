using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

public class AutoSelectUI : MonoBehaviour
{
    [Header("ลากปุ่มที่จะให้เลือกเป็นปุ่มแรกมาใส่")]
    public GameObject firstSelectedButton;

    void OnEnable()
    {
        if (firstSelectedButton != null)
        {
            StopAllCoroutines();
            StartCoroutine(SelectButtonRoutine());
        }
    }

    private IEnumerator SelectButtonRoutine()
    {
        // 🌟 รอ 1 เฟรม ให้ระบบ UI และ EventSystem ของ Unity พร้อมก่อน
        yield return null;

        if (EventSystem.current != null && firstSelectedButton != null && firstSelectedButton.activeInHierarchy)
        {
            // 🌟 อัปเดตตัวแปร static ของ MenuButtonController เพื่อไม่ให้ดึงโฟกัสกลับไปปุ่มเก่า
            MenuButtonController.lastSelectedButton = firstSelectedButton;

            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(firstSelectedButton);
        }
    }
}