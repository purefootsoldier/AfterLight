using UnityEngine;

namespace AfterLight
{
    
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Tooltip("Velocidad al correr. La sube la mejora de velocidad")] public float MovementSpeed = 5f;
        [Tooltip("Velocidad al caminar disparando o hacia atrás. SoldierAnimator ajusta la animación al desplazamiento")]
        public float WalkSpeed = 1.8f;
        [Header("Dash")]
        [Min(0.1f)] public float DistanciaDash = 3f;
        [Min(0.05f)] public float DuracionDash = 0.2f;
        [Tooltip("Segundos entre el inicio de dos impulsos")]
        [Min(0.05f)] public float RecargaDash = 1.2f;
        [Tooltip("Ángulo máximo (grados) entre hacia donde mira el soldado y hacia donde se mueve para poder correr. " +
                 "Con más ángulo camina aunque vaya corriendo: no se corre hacia atrás. 100 deja correr de lado")]
        [Range(0f, 180f)] public float MaxSprintAngle = 100f;
        [Tooltip("Grados por segundo con que el soldado gira hacia el cursor (0 = al instante). 1080 da media vuelta en 0.17 s")]
        public float TurnSpeed = 1080f;
        [Tooltip("Metros sobre el pivote (centro de la cápsula) del plano en el que se busca el punto bajo el cursor. " +
                 "0.37 es la altura de la boca del arma: la bala sale en horizontal a esa altura, así que con el cursor sobre " +
                 "un enemigo va hacia él aunque la cámara esté inclinada")]
        public float AimHeight = 0.37f;
        [Tooltip("Con el cursor a menos de estos metros del soldado no gira: encima de él la dirección saltaría de un lado a otro")]
        [Min(0f)] public float AimDeadRadius = 0.5f;
        public float Gravity = -20f;

        // Punto bajo el cursor en el plano de la boca del arma (el último válido) y si está fuera de la zona muerta.
        // PlayerCombat dispara hacia él: así la bala va adonde apunta el cursor aunque el arma esté a un lado del cuerpo
        // o el soldado no haya terminado de girar.
        public Vector3 AimPoint { get; private set; }
        public bool HasAimPoint { get; private set; }
        public bool EnDash => _dashRestante > 0f;

        private CharacterController _characterController;
        private Camera _camera;
        private float _verticalVelocity;
        private Vector3 _direccionDash;
        private float _dashRestante, _dashDisponible;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _camera = Camera.main;
        }

        public void Move(Vector2 movementVector, bool sprint = false)
        {
            if (Juego.EntradaBloqueada) return;
            Vector3 direction = CameraRelative(movementVector);
            // El soldado mira al cursor: si se mueve hacia atrás (o en diagonal hacia atrás) solo camina.
            if (sprint && direction.sqrMagnitude > 1e-4f && Vector3.Angle(transform.forward, direction) > MaxSprintAngle)
                sprint = false;
            Vector3 move = direction * (sprint ? MovementSpeed : WalkSpeed);
            _verticalVelocity = _characterController.isGrounded ? -2f : _verticalVelocity + Gravity * Time.deltaTime;
            Vector3 displacement = move * Time.deltaTime;
            if (EnDash)
            {
                float step = Mathf.Min(Time.deltaTime, _dashRestante);
                displacement = _direccionDash * (DistanciaDash / Mathf.Max(DuracionDash, 0.05f)) * step;
                _dashRestante = Mathf.Max(0f, _dashRestante - step);
            }
            displacement.y = _verticalVelocity * Time.deltaTime;
            _characterController.Move(displacement);
        }

        public bool IntentarDash(Vector2 movementVector)
        {
            if (Juego.EntradaBloqueada || EnDash || Time.time < _dashDisponible) return false;
            _direccionDash = CameraRelative(movementVector);
            if (_direccionDash.sqrMagnitude < 0.001f) _direccionDash = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            _direccionDash.Normalize();
            _dashRestante = Mathf.Max(DuracionDash, 0.05f);
            _dashDisponible = Time.time + Mathf.Max(RecargaDash, _dashRestante);
            return true;
        }

        public void AimAt(Vector2 screenPosition)
        {
            if (_camera == null) return;
            var ground = new Plane(Vector3.up, transform.position + Vector3.up * AimHeight);
            Ray ray = _camera.ScreenPointToRay(screenPosition);
            if (!ground.Raycast(ray, out float distance)) { HasAimPoint = false; return; }

            AimPoint = ray.GetPoint(distance);
            Vector3 direction = AimPoint - transform.position;
            direction.y = 0f;
            HasAimPoint = direction.sqrMagnitude >= Mathf.Max(AimDeadRadius * AimDeadRadius, 0.01f);
            if (!HasAimPoint) return;

            Quaternion target = Quaternion.LookRotation(direction);
            transform.rotation = TurnSpeed > 0f ? Quaternion.RotateTowards(transform.rotation, target, TurnSpeed * Time.deltaTime) : target;
        }

        private Vector3 CameraRelative(Vector2 input)
        {
            if (_camera == null) return new Vector3(input.x, 0f, input.y);

            Transform cam = _camera.transform;
            Vector3 forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.ProjectOnPlane(cam.up, Vector3.up);
            forward.Normalize();
            Vector3 right = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;

            return Vector3.ClampMagnitude(forward * input.y + right * input.x, 1f);
        }
    }
}
