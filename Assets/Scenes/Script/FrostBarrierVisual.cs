using UnityEngine;

/// <summary>
/// Procedural glowing frost/energy barrier visual for invisible map boundary walls
/// (e.g., Ground 5 and Ground 7). Attach directly to a wall with a Collider2D;
/// no external sprites or materials required.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class FrostBarrierVisual : MonoBehaviour
{
    [Header("Barrier Appearance")]
    [SerializeField] private Color barrierColor = new Color(0.45f, 0.9f, 1f, 1f);
    [SerializeField] private float idleAlpha = 0.28f;
    [SerializeField] private float nearAlpha = 0.85f;
    [SerializeField] private float proximityRange = 4.5f;
    [SerializeField] private float pulseSpeed = 2.5f;
    [SerializeField] private float pulseAmount = 0.1f;
    [SerializeField] private int sortingOrder = 25;

    [Header("Visual Size Override (0 = auto-fit Collider2D)")]
    [SerializeField] private float visualWidth = 0.7f;
    [SerializeField] private float visualHeight = 0f;

    [Header("Block Monsters")]
    [SerializeField] private bool blockEnemies = true;

    private GameObject _visualObj;
    private SpriteRenderer _sr;
    private Texture2D _generatedTex;
    private Sprite _generatedSprite;
    private Collider2D _wallCollider;
    private Transform _player;
    private float _flashAmount;

    private void Awake()
    {
        _wallCollider = GetComponent<Collider2D>();
        BuildVisual();
    }

    private void Update()
    {
        if (_sr == null) return;

        if (_player == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) _player = playerObj.transform;
        }

        float proximityFactor = 0f;
        if (_player != null)
        {
            float distX = Mathf.Abs(_player.position.x - transform.position.x);
            proximityFactor = 1f - Mathf.Clamp01(distX / Mathf.Max(0.1f, proximityRange));
        }

        float pulse = Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;
        float targetAlpha = Mathf.Lerp(idleAlpha, nearAlpha, proximityFactor) + pulse + _flashAmount;

        if (_flashAmount > 0f)
        {
            _flashAmount = Mathf.MoveTowards(_flashAmount, 0f, Time.deltaTime * 2.5f);
        }

        Color c = Color.Lerp(barrierColor, Color.white, _flashAmount * 0.7f);
        c.a = Mathf.Clamp01(targetAlpha);
        _sr.color = c;
    }

    private void FixedUpdate()
    {
        if (!blockEnemies || _wallCollider == null) return;

        Bounds b = _wallCollider.bounds;
        Collider2D[] hits = Physics2D.OverlapBoxAll(b.center, b.size + new Vector3(0.2f, 0.1f, 0f), 0f);
        foreach (Collider2D hit in hits)
        {
            if (hit == _wallCollider || hit.CompareTag("Player")) continue;

            bool isMonster = hit.GetComponent<Enemy>() != null
                || hit.GetComponent<PenguinEnemy>() != null
                || hit.GetComponent<GoblinEnemy>() != null
                || hit.GetComponent<IceGolemBoss>() != null
                || hit.GetComponent<FlyingEnemy>() != null
                || hit.GetComponent<Boss>() != null;

            if (!isMonster) continue;

            // Push monster back toward the arena interior (away from the barrier)
            float pushDir = _player != null
                ? Mathf.Sign(_player.position.x - b.center.x)
                : Mathf.Sign(hit.transform.position.x - b.center.x);
            if (pushDir == 0f) pushDir = 1f;

            float safeX = b.center.x + pushDir * (b.extents.x + hit.bounds.extents.x + 0.08f);
            Vector3 pos = hit.transform.position;
            pos.x = safeX;
            hit.transform.position = pos;

            Rigidbody2D rb = hit.attachedRigidbody;
            if (rb != null && Mathf.Sign(rb.velocity.x) != pushDir)
            {
                rb.velocity = new Vector2(0f, rb.velocity.y);
            }

            _flashAmount = Mathf.Max(_flashAmount, 0.45f);
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            _flashAmount = 0.75f;
        }
    }

    private void OnDestroy()
    {
        if (_visualObj != null) Destroy(_visualObj);
        if (_generatedSprite != null) Destroy(_generatedSprite);
        if (_generatedTex != null) Destroy(_generatedTex);
    }

    private void BuildVisual()
    {
        Bounds b = _wallCollider.bounds;

        float width = visualWidth > 0f ? visualWidth : Mathf.Max(0.5f, b.size.x);
        float height = visualHeight > 0f ? visualHeight : Mathf.Max(2f, b.size.y);

        // Create unparented in world space so parent's 90-degree rotation never tilts the barrier
        _visualObj = new GameObject(gameObject.name + "_BarrierGlow");
        _visualObj.transform.position = new Vector3(b.center.x, b.center.y, 0f);
        _visualObj.transform.rotation = Quaternion.identity;

        _sr = _visualObj.AddComponent<SpriteRenderer>();
        _sr.sortingOrder = sortingOrder;

        _generatedTex = CreateBarrierTexture(64, 128);
        _generatedSprite = Sprite.Create(
            _generatedTex,
            new Rect(0f, 0f, _generatedTex.width, _generatedTex.height),
            new Vector2(0.5f, 0.5f),
            64f
        );
        _sr.sprite = _generatedSprite;
        _sr.drawMode = SpriteDrawMode.Simple;

        // Sprite is 64x128 at PPU=64 => native size is 1x2 units
        _visualObj.transform.localScale = new Vector3(width, height * 0.5f, 1f);
    }

    private static Texture2D CreateBarrierTexture(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < h; y++)
        {
            float v = (float)y / (h - 1);
            // Soft fade at very top and bottom edges
            float verticalFade = Mathf.SmoothStep(0f, 1f, Mathf.Min(v, 1f - v) * 5f);
            // Subtle horizontal energy bands
            float wave = 0.85f + 0.15f * Mathf.Sin(v * Mathf.PI * 16f);

            for (int x = 0; x < w; x++)
            {
                float u = (float)x / (w - 1);
                float distFromCenter = Mathf.Abs(u - 0.5f) * 2f; // 0 at center, 1 at edges
                float core = Mathf.Pow(Mathf.Clamp01(1f - distFromCenter), 2.2f);
                float brightCenter = Mathf.Pow(Mathf.Clamp01(1f - distFromCenter * 3.5f), 2f);

                float alpha = Mathf.Clamp01((core * 0.75f + brightCenter * 0.5f) * verticalFade * wave);
                float whiten = brightCenter * 0.6f;
                tex.SetPixel(x, y, new Color(
                    Mathf.Lerp(0.75f, 1f, whiten),
                    Mathf.Lerp(0.95f, 1f, whiten),
                    1f,
                    alpha
                ));
            }
        }

        tex.Apply();
        return tex;
    }
}
