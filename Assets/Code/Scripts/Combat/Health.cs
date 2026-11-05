using System;
using UnityEngine;

namespace AfterLight
{
    // Vida genérica de cualquier entidad que recibe daño (jugador, enemigos). Las balas la encuentran por IDamageable.
    // La muerte se anuncia una sola vez (GDD: cada muerte se registra una sola vez).
    public class Health : MonoBehaviour, IDamageable
    {
        [Tooltip("Propuesta")] public float MaxHealth = 100f;
        [Tooltip("Multiplica el daño recibido. La linterna lo subirá mientras ilumine (GDD: +25 %)")]
        public float DamageMultiplier = 1f;

        public float Current { get; private set; }
        public bool IsDead { get; private set; }
        public float Fraction => MaxHealth > 0f ? Current / MaxHealth : 0f;

        // Daño ya aplicado (con el multiplicador) y vida que queda.
        public event Action<float, float> Damaged;
        public event Action Died;

        private void Awake() => Current = MaxHealth;

        public void TakeDamage(float damage)
        {
            if (IsDead || damage <= 0f) return;
            float applied = damage * DamageMultiplier;
            Current = Mathf.Max(0f, Current - applied);
            Damaged?.Invoke(applied, Current);
            if (Current <= 0f)
            {
                IsDead = true;
                Died?.Invoke();
            }
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            Current = Mathf.Min(MaxHealth, Current + amount);
            Damaged?.Invoke(0f, Current);
        }
    }
}
