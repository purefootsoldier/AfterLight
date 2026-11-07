using UnityEngine;

namespace AfterLight
{
    // Pasa el estado del jugador al Animator del soldado (Cerberus_Soldier.controller):
    // Speed = velocidad horizontal en la escala de los clips (ver ClipSpeed), Disparando mientras dispara, Recargar al empezar a recargar.
    // La capa "Arriba" (torso y arma) solo pesa mientras dispara, recarga o acusa un golpe; el resto del tiempo manda la carrera.
    // Golpe: con cada daño de Health (que no mate) se lanza Hit_Rifle en esa capa; empieza y acaba en la pose de apuntar,
    // así que encaja con el disparo y se ve también corriendo. No interrumpe la recarga.
    //
    // Mano izquierda: el arma cuelga de la mano derecha, pero quieto/caminar/disparo la llevan al hombro y la carrera cruzada,
    // así que al mezclarse (arrancar, frenar, empezar a disparar corriendo) la mano izquierda se separaba del arma.
    // Después de la animación se clava con IK de 2 huesos a un agarre del arma (Agarre_Quieto / Agarre_Correr, hijos
    // de Arma_CERBERUS que crea CerberusSoldierSetup), mezclado como la animación. Durante la recarga se suelta.
    //
    // Piernas: solo hay animaciones hacia delante, y el soldado mira al cursor. Las caderas giran hacia donde camina
    // (hasta MaxLegTurn) y, si va hacia atrás, la marcha se reproduce al revés; el torso se contragira y sigue apuntando.
    // Torso: el disparo y la recarga están hechos sobre caderas quietas; sobre las de caminar el arma cabeceaba y se
    // balanceaba, así que con la capa del torso activa la columna se coloca como si las caderas estuvieran neutras.
    [RequireComponent(typeof(CharacterController))]
    public class SoldierAnimator : MonoBehaviour
    {
        public Animator Anim;
        [Tooltip("Segundos que sigue en pose de tiro después del último disparo")] public float ShootHold = 0.4f;
        [Tooltip("Velocidad a la que entra y sale la capa del torso al disparar")] public float UpperBlendSpeed = 14f;
        [Tooltip("Velocidad a la que entra y sale la capa del torso al recargar (más suave: la recarga empieza bajando el arma)")]
        public float ReloadBlendSpeed = 7f;
        [Tooltip("Segundos mínimos entre dos golpes: con daño continuo no se reinicia a cada fotograma")]
        public float MinHitInterval = 0.25f;
        // El jugador puede ir a otras velocidades (PlayerController.WalkSpeed / MovementSpeed, la mejora de velocidad):
        // Speed se pasa al blend tree en la escala de los clips y VelLocomocion acelera el ciclo para que los pies no patinen.
        [Tooltip("Velocidad (m/s) del clip de caminar en el blend tree")] public float WalkSpeed = 1.4f;
        [Tooltip("Velocidad (m/s) del clip de carrera en el blend tree")] public float RunSpeed = 5f;
        public bool LeftHandIK = true;
        [Tooltip("Giro máximo (grados) de caderas y piernas hacia la dirección de marcha")] public float MaxLegTurn = 45f;
        [Tooltip("Grados por segundo con que las piernas se orientan a la marcha")] public float LegTurnSpeed = 360f;
        [Tooltip("Rotación local de Hips en la pose de tiro; la mide AfterLight > Actualizar tomas del soldado")]
        public Quaternion NeutralHips = Quaternion.identity;
        public bool NeutralHipsMeasured;

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int ShootingId = Animator.StringToHash("Disparando");
        private static readonly int ReloadId = Animator.StringToHash("Recargar");
        private static readonly int LocoSpeedId = Animator.StringToHash("VelLocomocion");
        private static readonly int ShotSpeedId = Animator.StringToHash("VelDisparo");
        private static readonly int ShootStateId = Animator.StringToHash("Arriba.Disparar");
        private static readonly int HitStateId = Animator.StringToHash("Arriba.Golpe");
        private const int UpperLayer = 1;
        private float _lastShotSeen = float.NegativeInfinity;

        private CharacterController _characterController;
        private PlayerController _player;
        private float _speed;          // velocidad horizontal real, suavizada
        private float _cycleRate = 1f; // ritmo del ciclo de piernas (VelLocomocion, sin el signo de marcha atrás)
        private PlayerCombat _combat;
        private Health _health;
        private float _hitStart = float.NegativeInfinity;
        private float _hitClipLength;
        private bool _hitPending, _hasHitState;
        private bool _wasReloading;
        private bool _wasReloadingLayer;   // la capa sigue saliendo de una recarga: se suelta con la velocidad suave
        private float _upperWeight;
        private float _ikWeight = 1f;
        private float _legTurn;
        private bool _backwards;
        private float _shootClipLength;
        private bool _hasLocoSpeed, _hasShotSpeed;
        private Transform _upperArm, _lowerArm, _hand, _gripIdle, _gripRun, _hips, _spine;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _player = GetComponent<PlayerController>();
            _combat = GetComponent<PlayerCombat>();
            _health = GetComponent<Health>();
            if (Anim == null) Anim = GetComponentInChildren<Animator>();
            FindBones();
            if (Anim != null && Anim.runtimeAnimatorController != null)
            {
                foreach (var p in Anim.parameters)
                {
                    if (p.nameHash == LocoSpeedId) _hasLocoSpeed = true;
                    if (p.nameHash == ShotSpeedId) _hasShotSpeed = true;
                }
                foreach (var c in Anim.runtimeAnimatorController.animationClips)
                {
                    if (c.name == "Shoot_Rifle") _shootClipLength = c.length;
                    if (c.name == "Hit_Rifle") _hitClipLength = c.length;
                }
                _hasHitState = Anim.layerCount > UpperLayer && Anim.HasState(UpperLayer, HitStateId) && _hitClipLength > 0f;
            }
        }

        private void OnEnable() { if (_health != null) _health.Damaged += OnDamaged; }
        private void OnDisable() { if (_health != null) _health.Damaged -= OnDamaged; }

        // Daño 0 es curación o cambio de vida máxima; el golpe que mata lo deja para la muerte.
        private void OnDamaged(float damage, float remaining)
        {
            if (damage <= 0f || remaining <= 0f || !_hasHitState) return;
            if (Time.time - _hitStart < MinHitInterval) return;
            _hitPending = true;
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
                    case "Hips": _hips = t; break;
                    case "Spine": _spine = t; break;
                }
            }
        }

        private void Update()
        {
            if (Anim == null || Anim.runtimeAnimatorController == null) return;

            Vector3 velocity = _characterController.velocity;
            velocity.y = 0f;
            _speed = Mathf.Lerp(_speed, velocity.magnitude, 1f - Mathf.Exp(-Time.deltaTime / 0.08f));
            Anim.SetFloat(SpeedId, ClipSpeed(_speed, out _cycleRate));

            bool shooting = false, reloading = false;
            if (_combat != null) reloading = _combat.IsReloading;
            if (_hitPending)
            {
                _hitPending = false;
                if (!reloading) { _hitStart = Time.time; Anim.Play(HitStateId, UpperLayer, 0f); }
            }
            if (reloading) _hitStart = float.NegativeInfinity;   // la recarga (trigger) le quita la capa al golpe
            bool hit = Time.time - _hitStart < _hitClipLength;
            if (_combat != null)
            {
                shooting = Time.time - _combat.LastShotTime < ShootHold;
                // Un retroceso por bala: el clip de disparo no va en bucle y se reinicia en cada disparo.
                // Entre disparos se queda en su último fotograma, que es la pose de apuntar. Durante el golpe no se
                // reinicia (cortaría el golpe); al terminar, el golpe pasa solo a Disparar si sigue disparando.
                if (_combat.LastShotTime > _lastShotSeen)
                {
                    _lastShotSeen = _combat.LastShotTime;
                    if (!hit && Anim.layerCount > UpperLayer) Anim.Play(ShootStateId, UpperLayer, 0f);
                }
                if (reloading && !_wasReloading) Anim.SetTrigger(ReloadId);
                _wasReloading = reloading;
                // El retroceso dura lo que el clip (hecho para 3 disparos/s); con más cadencia se acelera para terminar
                // antes de la bala siguiente en vez de reiniciarse a medias.
                if (_hasShotSpeed && _shootClipLength > 0f)
                    Anim.SetFloat(ShotSpeedId, Mathf.Max(1f, _shootClipLength * _combat.FireRate));
            }
            Anim.SetBool(ShootingId, shooting);

            float target = shooting || reloading || hit ? 1f : 0f;
            float blendSpeed = reloading || _wasReloadingLayer ? ReloadBlendSpeed : UpperBlendSpeed;
            _upperWeight = Mathf.MoveTowards(_upperWeight, target, blendSpeed * Time.deltaTime);
            if (reloading) _wasReloadingLayer = true;
            else if (_upperWeight <= 0f || shooting) _wasReloadingLayer = false;
            if (Anim.layerCount > UpperLayer) Anim.SetLayerWeight(UpperLayer, _upperWeight);

            _ikWeight = Mathf.MoveTowards(_ikWeight, reloading ? 0f : 1f, 6f * Time.deltaTime);

            UpdateLegs(velocity);
        }

        // Dirección de las piernas y sentido de la marcha. Hacia atrás (más de 100° respecto a donde mira; vuelve hacia
        // delante por debajo de 85°) la caminata se reproduce al revés, con las piernas apuntando al lado contrario.
        private void UpdateLegs(Vector3 velocity)
        {
            float turnTarget = 0f;
            if (velocity.sqrMagnitude > 0.04f)
            {
                float angle = Vector3.SignedAngle(transform.forward, velocity, Vector3.up);
                float abs = Mathf.Abs(angle);
                if (_backwards ? abs < 85f : abs > 100f) _backwards = !_backwards;
                float relative = _backwards ? angle - Mathf.Sign(angle) * 180f : angle;
                turnTarget = Mathf.Clamp(relative, -MaxLegTurn, MaxLegTurn);
            }
            _legTurn = Mathf.MoveTowards(_legTurn, turnTarget, LegTurnSpeed * Time.deltaTime);

            if (!_hasLocoSpeed) return;
            Anim.SetFloat(LocoSpeedId, _backwards ? -_cycleRate : _cycleRate);
        }

        // Pasa la velocidad real a la escala del blend tree: la de caminar del jugador cae en el clip de caminar y la de correr
        // en el de carrera. rate es cuánto acelerar el ciclo para que los pies avancen lo mismo que el cuerpo; por debajo
        // de caminar el ciclo se frena en proporción.
        private float ClipSpeed(float speed, out float rate)
        {
            float walk = _player != null ? Mathf.Max(_player.WalkSpeed, 0.1f) : WalkSpeed;
            float run = _player != null ? Mathf.Max(_player.MovementSpeed, walk + 0.1f) : RunSpeed;
            if (speed <= walk)
            {
                rate = Mathf.Max(speed / WalkSpeed, 0.25f);
                return speed * WalkSpeed / walk;
            }
            if (speed >= run)
            {
                rate = speed / RunSpeed;
                return RunSpeed;
            }
            float t = (speed - walk) / (run - walk);
            rate = Mathf.Lerp(walk / WalkSpeed, run / RunSpeed, t);
            return Mathf.Lerp(WalkSpeed, RunSpeed, t);
        }

        private void LateUpdate()
        {
            if (Anim == null || Anim.runtimeAnimatorController == null) return;
            OrientLegsAndSteadyTorso();
            if (!LeftHandIK) return;
            // Peso de la carrera en el blend tree (quieto y caminar comparten agarre); con la capa del torso
            // (disparo) los brazos vuelven al agarre de quieto.
            float run = Mathf.Clamp01((Anim.GetFloat(SpeedId) - WalkSpeed) / (RunSpeed - WalkSpeed)) * (1f - _upperWeight);
            SolveLeftHand(run, _ikWeight);
        }

        // Gira caderas y piernas hacia la marcha sin mover el torso; con la capa del torso activa, además deja la columna
        // como si las caderas estuvieran en la pose de tiro (sin cabeceo ni balanceo de la marcha).
        private void OrientLegsAndSteadyTorso()
        {
            if (_hips == null || _spine == null) return;
            bool turn = Mathf.Abs(_legTurn) > 0.01f;
            bool steady = NeutralHipsMeasured && _upperWeight > 0f && _hips.parent != null;
            if (!turn && !steady) return;
            Quaternion spineWorld = _spine.rotation;
            if (steady)
            {
                Quaternion neutral = _hips.parent.rotation * NeutralHips * _spine.localRotation;
                spineWorld = Quaternion.Slerp(spineWorld, neutral, _upperWeight);
            }
            if (turn) _hips.rotation = Quaternion.AngleAxis(_legTurn, Vector3.up) * _hips.rotation;
            _spine.rotation = spineWorld;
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
