using System.Collections;
using UnityEngine;

public class WarpPortal : MonoBehaviour
{
    [Header("Room Transition")]
    public string stageTitle = "STAGE 1";
    public string stageSubtitle = "ANCIENT DUNGEON";
    public AudioClip warpSound;
    public float warpAbsorbDuration = 0.45f;

    private bool hasWarped = false;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (hasWarped) return;

        if (collision.CompareTag("Player"))
        {
            hasWarped = true;
            if (HubRoomGuide.instance != null) HubRoomGuide.instance.TurnOffArrow();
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

        RoomTransitionIntro intro = RoomTransitionIntro.instance;
        if (intro == null)
        {
            GameObject introObj = new GameObject("RoomTransitionIntro");
            intro = introObj.AddComponent<RoomTransitionIntro>();
        }

        intro.PlayIntro(
            stageTitle,
            stageSubtitle,
            onMidpoint: () =>
            {
                if (GameManager.instance != null)
                {
                    GameManager.instance.LoadNextRandomMap();
                }
            }
        );
    }
}
