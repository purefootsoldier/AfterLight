using UnityEngine;

namespace AfterLight
{
    // Pasa el estado del jugador al Animator del soldado (Cerberus_Soldier.controller):
    // Speed = velocidad horizontal (m/s), Disparando mientras dispara, Recargar al empezar a recargar.
    // La capa "Arriba" (torso y arma) solo pesa mientras dispara o recarga; el resto del tiempo manda la carrera.
    //
    // Mano izquierda: el arma cuelga de la mano derecha, pero quieto/caminar/disparo la llevan al hombro y la carrera cruzada,
    // así que al mezclarse (arrancar, frenar, empezar a disparar corriendo) la mano izquierda se separaba del arma.
    // Después de la animación se clava con IK de 2 huesos a un agarre del arma (Agarre_Quieto / Agarre_Correr, hijos
    // de Arma_CERBERUS que crea CerberusSoldierSetup), mezclado como la animación. Durante la recarga se suelta.
    [RequireComponent(typeof(CharacterController))]
    public class SoldierAnimator : MonoBehaviour
    {
        public Animator Anim;
        [Tooltip("Segundos que sigue en pose de tiro después del último disparo")] public float ShootHold = 0.4f;
        [Tooltip("Velocidad a la que entra y sale la capa del torso")] public float UpperBlendSpeed = 20f;
        [Tooltip("Velocidad (m/s) del clip de caminar en el blend tree")] public float WalkSpeed = 1.4f;
        [Tooltip("Velocidad (m/s) del clip de carrera en el blend tree")] public float RunSpeed = 5f;
        public bool LeftHandIK = true;

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int ShootingId = Animator.StringToHash("Disparando");
        private static readonly int ReloadId = Animator.StringToHash("Recargar");
        private static readonly int ShootStateId = Animator.StringToHash("Arriba.Disparar");
        private const int UpperLayer = 1;
        private float _lastShotSeen = float.NegativeInfinity;

        private CharacterController _characterController;
        private PlayerCombat _combat;
        private bool _wasReloading;
        private float _upperWeight;
        private float _ikWeight = 1f;
        private Transform _upperArm, _lowerArm, _hand, _gripIdle, _gripRun;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _combat = GetComponent<PlayerCombat>();
            if (Anim == null) Anim = GetComponentInChildren<Animator>();
            FindBones();
        }

        public void FindBones()
        {
            if (Anim == null) return;
            foreach (var t in Anim.GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "LeftUpperArm": _upperArm = t; break;
                    case "LeftLowerArm": _lowerArm = t; break;
                    case "LeftHand": _hand = t; break;
                    case "Agarre_Quieto": _gripIdle = t; break;
                    case "Agarre_Correr": _gripRun = t; break;
                }
            }
        }

        private void Update()
        {
            if (Anim == null || Anim.runtimeAnimatorController == null) return;

            Vector3 velocity = _characterController.velocity;
            velocity.y = 0f;
            Anim.SetFloat(SpeedId, velocity.magnitude, 0.08f, Time.deltaTime);

            bool shooting = false, reloading = false;
            if (_combat != null)
            {
                shooting = Time.time - _combat.LastShotTime < ShootHold;
                reloading = _combat.IsReloading;
                // Un retroceso por bala: el clip de disparo no va en bucle y se reinicia en cada disparo.
                // Entre disparos se queda en su último fotograma, que es la pose de apuntar.
                if (_combat.LastShotTime > _lastShotSeen)
                {
                    _lastShotSeen = _combat.LastShotTime;
                    if (Anim.layerCount > UpperLayer) Anim.Play(ShootStateId, UpperLayer, 0f);
                }
                if (reloading && !_wasReloading) Anim.SetTrigger(ReloadId);
                _wasReloading = reloading;
            }
            Anim.SetBool(ShootingId, shooting);

            float target = shooting || reloading ? 1f : 0f;
            _upperWeight = Mathf.MoveTowards(_upperWeight, target, UpperBlendSpeed * Time.deltaTime);
            if (Anim.layerCount > UpperLayer) Anim.SetLayerWeight(UpperLayer, _upperWeight);

            _ikWeight = Mathf.MoveTowards(_ikWeight, reloading ? 0f : 1f, 6f * Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (!LeftHandIK || Anim == null || Anim.runtimeAnimatorController == null) return;
            // Peso de la carrera en el blend tree (quieto y caminar comparten agarre); con la capa del torso
            // (disparo) los brazos vuelven al agarre de quieto.
            float run = Mathf.Clamp01((Anim.GetFloat(SpeedId) - WalkSpeed) / (RunSpeed - WalkSpeed)) * (1f - _upperWeight);
            SolveLeftHand(run, _ikWeight);
        }

        // runBlend: 0 = agarre de quieto/disparo, 1 = agarre de la carrera. weight: 0 = animación tal cual.
        public void SolveLeftHand(float runBlend, float weight)
        {
            if (weight <= 0f || _hand == null || _lowerArm == null || _upperArm == null || _gripIdle == null || _gripRun == null) return;
            Vector3 tp = Vector3.Lerp(_gripIdle.position, _gripRun.position, runBlend);
            Quaternion tr = Quaternion.Slerp(_gripIdle.rotation, _gripRun.rotation, runBlend);
            SolveTwoBone(_upperArm, _lowerArm, _hand, tp, weight);
            _hand.rotation = Quaternion.Slerp(_hand.rotation, tr, weight);
        }

        // IK analítica de 2 huesos: conserva el plano del codo que trae la animación.
        private static void SolveTwoBone(Transform a, Transform b, Transform c, Vector3 t, float w)
        {
            Vector3 pa = a.position, pb = b.position, pc = c.position;
            float lab = (pb - pa).magnitude, lcb = (pc - pb).magnitude;
            float lat = Mathf.Clamp((t - pa).magnitude, 1e-4f, lab + lcb - 1e-4f);
            float acAb0 = Vector3.Angle(pc - pa, pb - pa) * Mathf.Deg2Rad;
            float baBc0 = Vector3.Angle(pa - pb, pc - pb) * Mathf.Deg2Rad;
            float acAt0 = Vector3.Angle(pc - pa, t - pa);
            float acAb1 = Mathf.Acos(Mathf.Clamp((lcb * lcb - lab * lab - lat * lat) / (-2f * lab * lat), -1f, 1f));
            float baBc1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lcb * lcb) / (-2f * lab * lcb), -1f, 1f));
            Vector3 axis0 = Vector3.Cross(pc - pa, pb - pa);
            if (axis0.sqrMagnitude < 1e-8f) axis0 = Vector3.Cross(pc - pa, a.right);
            axis0.Normalize();
            Vector3 axis1 = Vector3.Cross(pc - pa, t - pa);
            a.rotation = Quaternion.AngleAxis((acAb1 - acAb0) * Mathf.Rad2Deg * w, axis0) * a.rotation;
            b.rotation = Quaternion.AngleAxis((baBc1 - baBc0) * Mathf.Rad2Deg * w, axis0) * b.rotation;
            if (axis1.sqrMagnitude > 1e-8f)
                a.rotation = Quaternion.AngleAxis(acAt0 * w, axis1.normalized) * a.rotation;
        }
    }
}
