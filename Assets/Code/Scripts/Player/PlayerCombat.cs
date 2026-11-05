using UnityEngine;
using UnityEngine.VFX;

namespace AfterLight
{
    public class PlayerCombat : MonoBehaviour
    {
        public Projectile BulletPrefab;
        public Transform Muzzle;
        public VisualEffect MuzzleFlash;
        public Light MuzzleLight;
        [Tooltip("Propuesta")] public float FlashIntensity = 4f;
        [Tooltip("Propuesta: segundos que tarda la luz en apagarse")] public float FlashDuration = 0.06f;
        public float Damage = 20f;
        [Tooltip("Disparos por segundo")] public float FireRate = 3f;
        public float Range = 12f;
        public int MagazineSize = 12;
        [Tooltip("Segundos sin poder disparar mientras se recarga")] public float ReloadTime = 1.8f;
        public int Ammo => _ammo;
        public bool IsReloading => _reloadEndTime > 0f;
        public float LastShotTime { get; private set; } = float.NegativeInfinity;

        private int _ammo;
        private float _nextShotTime;
        private float _reloadEndTime;
        private float _flashStartTime;

        private void Awake()
        {
            _ammo = MagazineSize;
            if (MuzzleLight != null) MuzzleLight.enabled = false;
        }

        private void Update()
        {
            if (IsReloading && Time.time >= _reloadEndTime)
            {
                _ammo = MagazineSize;
                _reloadEndTime = 0f;
            }

            UpdateFlash();
        }

        // La luz se enciende al máximo y se apaga en FlashDuration; apagada no cuesta nada al render.
        private void UpdateFlash()
        {
            if (MuzzleLight == null || !MuzzleLight.enabled) return;

            float t = (Time.time - _flashStartTime) / FlashDuration;
            if (t >= 1f)
            {
                MuzzleLight.enabled = false;
                return;
            }
            MuzzleLight.intensity = FlashIntensity * (1f - t);
        }

        public void TryShoot()
        {
            if (IsReloading || _ammo <= 0 || Time.time < _nextShotTime) return;
            _nextShotTime = Time.time + 1f / FireRate;
            LastShotTime = Time.time;

            _ammo--;
            if (_ammo == 0) StartReload();

            Projectile bullet = Instantiate(BulletPrefab, Muzzle.position, Quaternion.LookRotation(transform.forward));
            bullet.Launch(Damage, Range);

            if (MuzzleFlash != null) MuzzleFlash.Play();
            if (MuzzleLight != null)
            {
                _flashStartTime = Time.time;
                MuzzleLight.intensity = FlashIntensity;
                MuzzleLight.enabled = true;
            }
        }

        public void TryReload()
        {
            if (IsReloading || _ammo >= MagazineSize) return;
            StartReload();
        }

        private void StartReload()
        {
            _reloadEndTime = Time.time + ReloadTime;
        }
    }
}
