using UnityEngine;

public class ParallaxBackground : MonoBehaviour
{
    private float length;
    private float startpos;
    public GameObject cam;

    [Range(0f, 1f)]
    public float parallaxEffect; // ความช้า/เร็วตามใจชอบเลยครับ สมูทแน่นอน
    [Tooltip("Tiny overlap to hide 1px seams between repeated background sprites.")]
    public float seamOverlap = 0.02f;

    void Start()
    {
        startpos = transform.position.x;

        // ดึงความกว้างจริงของรูปต้นฉบับมาเป็นเกณฑ์วนลูป
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null && sr.sprite != null)
        {
            length = Mathf.Max(0.5f, (sr.sprite.rect.width / sr.sprite.pixelsPerUnit) * Mathf.Abs(transform.lossyScale.x) - seamOverlap);
        }
        else
        {
            length = 20f;
        }

        if (cam == null && Camera.main != null)
        {
            cam = Camera.main.gameObject;
        }
    }

    void LateUpdate()
    {
        if (cam == null) return;

        float camX = cam.transform.position.x;
        float dist = camX * parallaxEffect;
        float targetX = startpos + dist;
        float offset = camX - targetX;

        // อัปเดต startpos และ targetX ในเฟรมเดียวกันเลย ไม่กระตุก 1 เฟรม
        if (offset > length)
        {
            startpos += length;
            targetX = startpos + dist;
        }
        else if (offset < -length)
        {
            startpos -= length;
            targetX = startpos + dist;
        }

        transform.position = new Vector3(targetX, transform.position.y, transform.position.z);
    }
}