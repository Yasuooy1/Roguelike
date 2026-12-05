using UnityEngine;

/// <summary>
/// Arrow projectile fired by GoblinEnemy.
/// Attach to the Arrow Prefab (with Rigidbody2D and a Trigger Collider2D).
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class GoblinArrow : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    [SerializeField] private float lifetime = 4f;
    [SerializeField] private LayerMask groundLayer;

    private void Start()
    {
        Destroy(gameObject, lifetime);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            other.SendMessage("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
            Destroy(gameObject);
            return;
        }

        if (((1 << other.gameObject.layer) & groundLayer) != 0)
        {
            Destroy(gameObject);
        }
    }
}
