using System;
using UnityEngine;

namespace AfterLight
{
    // Vida genérica de cualquier entidad que recibe daño (jugador, enemigos). Las balas la encuentran por IDamageable.
    // La muerte se anuncia una sola vez (GDD: cada muerte se registra una sola vez).
    public class Health : MonoBehaviour, IDamageable
    {
        [Tooltip("Propuesta")] public float MaxHealth = 100f;
        [Tooltip("Multiplica el daño recibido. La linterna lo sube mientras ilumina (GDD: +25 %)")]
        public float DamageMultiplier = 1f;
        [Tooltip("Fracción del daño que se ignora (0 a 1). CAR-002 Blindaje reactivo")]
        [Range(0f, 0.9f)] public float DamageReduction;
        [Tooltip("Segundos sin recibir daño después de un golpe. CAR-003 Respuesta de emergencia")]
        public float InvulnerabilityTime;

        public float Current { get; private set; }
        public bool IsDead { get; private set; }
        public float Fraction => MaxHealth > 0f ? Current / MaxHealth : 0f;
        // Debilidad por la linterna: dura mientras la ilumina y la persistencia después de salir del haz.
        public bool Iluminada => Time.time < _iluminadaHasta;

        // Daño ya aplicado (con multiplicador y reducción) y vida que queda. Con daño 0 solo cambió el máximo o se curó.
        public event Action<float, float> Damaged;
        public event Action Died;

        private float _invulnerableHasta = float.NegativeInfinity;
        private float _iluminadaHasta = float.NegativeInfinity;
        private float _bonusLuz;

        private void Awake() => Current = MaxHealth;

        // Lo llama la linterna cada fotograma que ilumina a esta entidad.
        public void Iluminar(float bonusDano, float persistencia)
        {
            _bonusLuz = bonusDano;
            _iluminadaHasta = Mathf.Max(_iluminadaHasta, Time.time + persistencia);
        }

        public void TakeDamage(float damage)
        {
            if (IsDead || damage <= 0f || Time.time < _invulnerableHasta) return;
            float luz = Iluminada ? 1f + _bonusLuz : 1f;
            float applied = damage * DamageMultiplier * luz * (1f - Mathf.Clamp01(DamageReduction));
            Current = Mathf.Max(0f, Current - applied);
            if (InvulnerabilityTime > 0f) _invulnerableHasta = Time.time + InvulnerabilityTime;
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

        // Cambia la vida máxima sin curar (CAR-001: «No cura al adquirirla»); solo recorta si baja del valor actual.
        public void SetMaxHealth(float max)
        {
            MaxHealth = Mathf.Max(1f, max);
            Current = Mathf.Min(Current, MaxHealth);
            Damaged?.Invoke(0f, Current);
        }
    }
}
