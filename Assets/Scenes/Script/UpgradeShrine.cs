using UnityEngine;

public class UpgradeShrine : MonoBehaviour
{
    [Header("เป็นเสาของบอสไหม?")]
    public bool isBossShrine = false;

    [Header("เสียงรูปปั้น")]
    public AudioClip spawnSound;     // เสียงตอนรูปปั้นเสกลงมา
    public AudioClip landSound;      // เสียงตอนรูปปั้นตกกระแทกพื้น
    public AudioClip interactSound;  // เสียงตอนเดินเข้าไปแตะรูปปั้น
    [Range(0f, 1f)] public float soundVolume = 1f;

    private Rigidbody2D _rb;
    private bool _hasLanded = false;

    void Start()
    {
        _rb = GetComponent<Rigidbody2D>();
        if (_rb != null)
        {
            _rb.constraints = RigidbodyConstraints2D.FreezePositionX | RigidbodyConstraints2D.FreezeRotation;
        }

        if (spawnSound != null)
        {
            SFX2D.Play(spawnSound, soundVolume);
        }
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (_hasLanded) return;

        if (collision.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            _hasLanded = true;
            if (_rb != null)
            {
                _rb.velocity = Vector2.zero;
                _rb.bodyType = RigidbodyType2D.Static; // ล็อกติดพื้นทันที ไม่ไหลและไม่โดนชนขยับ
            }

            if (landSound != null)
            {
                SFX2D.Play(landSound, soundVolume);
            }
        }
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        // ต้องมั่นใจว่าตัวละครผู้เล่น ตั้ง Tag เป็นคำว่า "Player" เป๊ะๆ นะครับ!
        if (collision.CompareTag("Player"))
        {
            Debug.Log("แตะเสาแล้ว! สุ่มบัฟเลย!");

            if (interactSound != null)
            {
                SFX2D.Play(interactSound, soundVolume);
            }

            // เรียกคำสั่งสุ่มการ์ดขึ้นมาโชว์ทันที
            if (BuffManager.instance != null)
            {
                BuffManager.instance.ShowBuffSelection(isBossShrine);
            }

            // เปิดหน้าต่างเสร็จ ก็ทำลายเสาทิ้งไปเลย
            Destroy(gameObject);
        }
    }
}