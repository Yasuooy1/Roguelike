using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

[RequireComponent(typeof(Outline))]
public class UIGlowPulse : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private Outline outline;
    private Color baseColor;
    public float speed = 6f; // ความเร็วในการวิบวับ
    private bool isHovered = false;

    void Awake()
    {
        outline = GetComponent<Outline>();
        if (outline != null)
        {
            baseColor = outline.effectColor;
        }
    }

    void OnEnable()
    {
        if (outline == null) outline = GetComponent<Outline>();
        if (outline != null)
        {
            Color startColor = baseColor;
            startColor.a = 0f;
            outline.effectColor = startColor;
        }
    }

    public void OnPointerEnter(PointerEventData eventData) { isHovered = true; }
    public void OnPointerExit(PointerEventData eventData) { isHovered = false; }

    void Update()
    {
        if (outline == null) return;

        // 🌟 เช็กตรงๆ จาก EventSystem เลยว่าปุ่มนี้ถูกเลือกอยู่หรือไม่ (รวมถึงเมาส์ชี้)
        bool isSelected = (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject);
        bool shouldGlow = isSelected || isHovered;

        if (shouldGlow)
        {
            // ใช้ Time.unscaledTime เพื่อให้วิบวับได้แม้เกมจะหยุดเวลา (Time.timeScale = 0f) ตอน Game Over
            float alpha = Mathf.Lerp(0.2f, 1f, (Mathf.Sin(Time.unscaledTime * speed) + 1f) / 2f);
            Color newColor = baseColor;
            newColor.a = alpha;
            outline.effectColor = newColor;
        }
        else
        {
            Color newColor = baseColor;
            newColor.a = 0f;
            outline.effectColor = newColor;
        }
    }
}