using UnityEngine;
using TMPro;

public class DamagePopup : MonoBehaviour
{
    public float moveSpeed = 2f;
    public float fadeSpeed = 3f;
    public float destroyTime = 1f;

    private TextMeshPro textMesh;
    private Color textColor;
    private Vector3 moveVector;

    void Awake()
    {
        textMesh = GetComponent<TextMeshPro>();
    }

    // ฟังก์ชันใหม่ที่ให้เราสั่งสีและขนาดตัวอักษรได้โดยตรง
    public void SetupCustom(int damageAmount, Color customColor, float customSize)
    {
        if (damageAmount == 0) textMesh.SetText("Block!"); // ถ้าดาเมจ 0 ให้ขึ้นคำว่า Block
        else textMesh.SetText(damageAmount.ToString());

        textMesh.color = customColor;
        textMesh.fontSize = customSize;
        textColor = customColor;

        // 🌟 สุ่มทิศทางเบี่ยงซ้ายหรือขวาเล็กน้อย เพื่อไม่ให้ตัวเลขดาเมจลอยซ้อนทับกัน
        moveVector = new Vector3(Random.Range(-0.8f, 0.8f), moveSpeed, 0f);

        Destroy(gameObject, destroyTime);
    }

    void Update()
    {
        transform.position += moveVector * Time.deltaTime;
        moveVector.x = Mathf.Lerp(moveVector.x, 0f, Time.deltaTime * 3f);

        textColor.a -= fadeSpeed * Time.deltaTime;
        textMesh.color = textColor;
    }
}