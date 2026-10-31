using UnityEngine;

namespace AfterLight
{
    public class PlayerCombat : MonoBehaviour
    {
        public Projectile BulletPrefab;
        public Transform Muzzle;

        // Arma inicial de referencia (AfterLight_Stats.xlsx, hoja Estadísticas base).
        public float Damage = 20f;
        [Tooltip("Disparos por segundo")] public float FireRate = 3f;
        public float Range = 12f;
        public int MagazineSize = 12;
        [Tooltip("Segundos sin poder disparar mientras se recarga")] public float ReloadTime = 1.8f;

        //TODO: Para el HUD de munición
        public int Ammo => _ammo;
        public bool IsReloading => _reloadEndTime > 0f;

        private int _ammo;
        private float _nextShotTime;
        private float _reloadEndTime;

        private void Awake()
        {
            _ammo = MagazineSize;
        }

        private void Update()
        {
            if (IsReloading && Time.time >= _reloadEndTime)
            {
                _ammo = MagazineSize;
                _reloadEndTime = 0f;
            }
        }

        // GDD, 04 - Controles: "el arma dispara si puede hacerlo": hay balas, no está recargando y respeta la cadencia.
        public void TryShoot()
        {
            if (IsReloading || _ammo <= 0 || Time.time < _nextShotTime) return;
            _nextShotTime = Time.time + 1f / FireRate;

            _ammo--;
            if (_ammo == 0) StartReload();

            Projectile bullet = Instantiate(BulletPrefab, Muzzle.position, Quaternion.LookRotation(transform.forward));
            bullet.Launch(Damage, Range);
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
