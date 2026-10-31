using UnityEngine;

namespace AfterLight
{
    public class Projectile : MonoBehaviour
    {
        [Tooltip("Propuesta")] public float Speed = 35f;

        private float _damage;
        private float _remainingRange;
        private bool _stopped;
        private TrailRenderer _trail;

        private void Awake()
        {
            _trail = GetComponent<TrailRenderer>();
        }

        public void Launch(float damage, float range)
        {
            _damage = damage;
            _remainingRange = range;
        }

        private void Update()
        {
            if (_stopped) return;

            float step = Mathf.Min(Speed * Time.deltaTime, _remainingRange);

            if (Physics.Raycast(transform.position, transform.forward, out RaycastHit hit, step, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                transform.position = hit.point;
                var damageable = hit.collider.GetComponentInParent<IDamageable>();
                if (damageable != null) damageable.TakeDamage(_damage);
                Stop();
                return;
            }

            transform.position += transform.forward * step;
            _remainingRange -= step;
            if (_remainingRange <= 0f) Stop();
        }
        private void Stop()
        {
            _stopped = true;
            Destroy(gameObject, _trail != null ? _trail.time : 0f);
        }
    }
}
