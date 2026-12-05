using System.Collections;
using UnityEngine;

public class NextWavePortal : MonoBehaviour
{
    public AudioClip warpSound;
    public float warpAbsorbDuration = 0.45f;

    private bool hasWarped = false;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (hasWarped) return;

        if (collision.CompareTag("Player"))
        {
            hasWarped = true;
            StartCoroutine(WarpPlayerRoutine(collision.gameObject));
        }
    }

    private IEnumerator WarpPlayerRoutine(GameObject player)
    {
        if (warpSound != null) SFX2D.Play(warpSound, 0.9f);

        PlayerController pc = player.GetComponent<PlayerController>();
        if (pc != null) pc.isActionLocked = true;

        Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            rb.gravityScale = 0f;
            rb.simulated = false;
        }

        SpriteRenderer[] renderers = player.GetComponentsInChildren<SpriteRenderer>();
        Vector3 startPos = player.transform.position;
        Vector3 startScale = player.transform.localScale;
        Vector3 targetPos = transform.position;

        float t = 0f;
        while (t < warpAbsorbDuration)
        {
            t += Time.deltaTime;
            float p = Mathf.SmoothStep(0f, 1f, t / warpAbsorbDuration);

            player.transform.position = Vector3.Lerp(startPos, targetPos, p);
            player.transform.localScale = Vector3.Lerp(startScale, startScale * 0.25f, p);

            foreach (SpriteRenderer sr in renderers)
            {
                if (sr != null)
                {
                    Color c = Color.Lerp(Color.white, new Color(0.75f, 0.95f, 1f, 0f), p);
                    c.a = 1f - p;
                    sr.color = c;
                }
            }

            yield return null;
        }

        if (WaveManager.instance != null)
        {
            WaveManager.instance.StartEndlessLoop();
        }

        Destroy(gameObject);
    }
}
