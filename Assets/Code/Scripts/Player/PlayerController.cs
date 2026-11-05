using UnityEngine;

namespace AfterLight
{
    
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Tooltip("Propuesta: velocidad al correr (manteniendo Sprint)")] public float MovementSpeed = 5f;
        [Tooltip("Propuesta: velocidad al caminar, la de por defecto. La animación de caminar está hecha para 1.4 m/s; con otro valor los pies patinan")]
        public float WalkSpeed = 1.4f;
        [Tooltip("Ángulo máximo (grados) entre hacia donde mira el soldado y hacia donde se mueve para poder correr. " +
                 "Con más ángulo camina aunque se mantenga Sprint: no se corre hacia atrás. 100 deja correr de lado")]
        [Range(0f, 180f)] public float MaxSprintAngle = 100f;
        [Tooltip("Grados por segundo con que el soldado gira hacia el cursor (0 = al instante). 1080 da media vuelta en 0.17 s")]
        public float TurnSpeed = 1080f;
        public float Gravity = -20f;

        private CharacterController _characterController;
        private Camera _camera;
        private float _verticalVelocity;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _camera = Camera.main;
        }

        public void Move(Vector2 movementVector, bool sprint = false)
        {
            Vector3 direction = CameraRelative(movementVector);
            // El soldado mira al cursor: si se mueve hacia atrás (o en diagonal hacia atrás) solo camina.
            if (sprint && direction.sqrMagnitude > 1e-4f && Vector3.Angle(transform.forward, direction) > MaxSprintAngle)
                sprint = false;
            Vector3 move = direction * (sprint ? MovementSpeed : WalkSpeed);
            _verticalVelocity = _characterController.isGrounded ? -2f : _verticalVelocity + Gravity * Time.deltaTime;
            move.y = _verticalVelocity;

            _characterController.Move(move * Time.deltaTime);
        }

        public void AimAt(Vector2 screenPosition)
        {
            if (_camera == null) return;
            var ground = new Plane(Vector3.up, transform.position);
            Ray ray = _camera.ScreenPointToRay(screenPosition);
            if (!ground.Raycast(ray, out float distance)) return;

            Vector3 direction = ray.GetPoint(distance) - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) return; 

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
