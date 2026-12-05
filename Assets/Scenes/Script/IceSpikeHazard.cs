using UnityEngine;

/// <summary>
/// Ground-erupting ice spike hazard spawned by IceGolemBoss.
/// Waits briefly while the spike grows (telegraph) before dealing damage once.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class IceSpikeHazard : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    [SerializeField] private float damageActiveDelay = 0.25f;
    [SerializeField] private float damageDuration = 0.6f;

    private float _elapsed;
    private bool _hasDealtDamage;

    private void Update()
    {
        _elapsed += Time.deltaTime;
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (_hasDealtDamage) return;
        if (_elapsed < damageActiveDelay || _elapsed > damageActiveDelay + damageDuration) return;
        if (!other.CompareTag("Player")) return;

        _hasDealtDamage = true;
        other.SendMessage("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
    }
}
