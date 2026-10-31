using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterLight
{
    [RequireComponent(typeof(PlayerController))]
    public class InputHandler : MonoBehaviour
    {
        [SerializeField] private PlayerController playerController;
        private InputAction _moveAction;

        private void Start()
        {
            if (playerController == null) playerController = GetComponent<PlayerController>();
            _moveAction = InputSystem.actions.FindAction("Player/Move");
        }

        private void Update()
        {
            playerController.Move(_moveAction.ReadValue<Vector2>());
            if (Mouse.current != null) playerController.AimAt(Mouse.current.position.ReadValue());
        }
    }
}
