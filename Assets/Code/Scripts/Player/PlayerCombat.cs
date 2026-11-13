using UnityEngine;
using UnityEngine.VFX;

namespace AfterLight
{
    public class PlayerCombat : MonoBehaviour
    {
        public Projectile BulletPrefab;
        [Tooltip("Destello y luz: van en la boca del arma animada")] public Transform Muzzle;
        [Tooltip("De dónde sale la bala: la boca en la pose de apuntar, fija respecto al jugador. Así la bala no depende de " +
                 "cómo lleve el arma la animación (corriendo va cruzada). Vacío = sale de Muzzle")]
        public Transform BulletOrigin;
        public VisualEffect MuzzleFlash;
        public Light MuzzleLight;
        [Tooltip("Propuesta")] public float FlashIntensity = 4f;
        [Tooltip("Propuesta: segundos que tarda la luz en apagarse")] public float FlashDuration = 0.06f;
        [Tooltip("Una toma al azar por disparo")] public GrupoSonido SonidoDisparo = new GrupoSonido();
        public float Damage = 20f;
        [Tooltip("Disparos por segundo")] public float FireRate = 3f;
        public float Range = 12f;
        public int MagazineSize = 12;
        [Tooltip("Segundos sin poder disparar mientras se recarga")] public float ReloadTime = 1.8f;
        public int Ammo => _ammo;
        public bool IsReloading => _reloadEndTime > 0f;
        public float LastShotTime { get; private set; } = float.NegativeInfinity;
        // 0 a 1 durante la recarga (para la barra del aviso); 0 si no recarga.
        public float ReloadProgress => IsReloading ? Mathf.Clamp01(1f - (_reloadEndTime - Time.time) / ReloadTime) : 0f;
        // Se intentó disparar sin balas o recargando (el HUD lo señala).
        public event System.Action DryFire;

        private int _ammo;
        private float _nextShotTime;
        private float _reloadEndTime;
        private float _flashStartTime;
        private AudioSource _fuente;

        private void Awake()
        {
            _ammo = MagazineSize;
            _fuente = gameObject.AddComponent<AudioSource>();
            _fuente.playOnAwake = false;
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
            if (Juego.EntradaBloqueada || Time.frameCount == PantallaOpciones.FrameCerrado) return;
            if (IsReloading || _ammo <= 0)
            {
                if (Time.time >= _nextShotTime) { _nextShotTime = Time.time + 1f / FireRate; DryFire?.Invoke(); }
                return;
            }
            if (Time.time < _nextShotTime) return;
            _nextShotTime = Time.time + 1f / FireRate;
            LastShotTime = Time.time;

            _ammo--;
            if (_ammo == 0) StartReload();

            Vector3 origen = SpawnPoint();
            Projectile bullet = Instantiate(BulletPrefab, origen, Quaternion.LookRotation(DireccionDisparo(origen)));
            bullet.Launch(Damage, Range);

            Sonido.Reproducir(_fuente, SonidoDisparo);
            if (MuzzleFlash != null) MuzzleFlash.Play();
            if (MuzzleLight != null)
            {
                _flashStartTime = Time.time;
                MuzzleLight.intensity = FlashIntensity;
                MuzzleLight.enabled = true;
            }
        }

        // La boca queda por delante de la cápsula del jugador: pegado a una pared delgada o a una puerta puede quedar al otro
        // lado, y la bala la atravesaría. Si entre el cuerpo y la boca hay algo, la bala sale desde el cuerpo y choca con ello.
        private Vector3 SpawnPoint()
        {
            Vector3 origin = (BulletOrigin != null ? BulletOrigin : Muzzle).position;
            Vector3 body = new Vector3(transform.position.x, origin.y, transform.position.z);
            Vector3 toOrigin = origin - body;
            float distance = toOrigin.magnitude;
            if (distance > 1e-3f && Physics.Raycast(body, toOrigin / distance, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return body;
            return origin;
        }

        // En horizontal, de la boca al punto bajo el cursor. Si el cursor está encima del soldado, más cerca que la boca o
        // muy de lado (el soldado aún está girando más de MaxDesvio grados), sale hacia donde mira el soldado.
        [Tooltip("Grados máximos entre hacia donde mira el soldado y hacia el cursor para disparar directo al cursor")]
        public float MaxDesvio = 50f;
        private PlayerController _controller;

        private Vector3 DireccionDisparo(Vector3 origen)
        {
            if (_controller == null) _controller = GetComponent<PlayerController>();
            Vector3 frente = transform.forward; frente.y = 0f; frente.Normalize();
            if (_controller == null || !_controller.HasAimPoint) return frente;
            Vector3 alCursor = _controller.AimPoint - origen; alCursor.y = 0f;
            Vector3 cuerpoAlCursor = _controller.AimPoint - transform.position; cuerpoAlCursor.y = 0f;
            Vector3 cuerpoABoca = origen - transform.position; cuerpoABoca.y = 0f;
            if (cuerpoAlCursor.magnitude <= cuerpoABoca.magnitude + 0.3f || alCursor.sqrMagnitude < 1e-4f) return frente;
            alCursor.Normalize();
            return Vector3.Angle(frente, alCursor) <= MaxDesvio ? alCursor : frente;
        }

        public void TryReload()
        {
            if (Juego.EntradaBloqueada) return;
            if (IsReloading || _ammo >= MagazineSize) return;
            StartReload();
        }

        private void StartReload()
        {
            _reloadEndTime = Time.time + ReloadTime;
        }
    }
}
