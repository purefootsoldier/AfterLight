using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterLight
{
    [RequireComponent(typeof(PlayerController), typeof(PlayerCombat))]
    public class InputHandler : MonoBehaviour
    {
        [SerializeField] private PlayerController playerController;
        [SerializeField] private PlayerCombat playerCombat;
        private InputAction _moveAction, _attackAction, _reloadAction, _sprintAction;

        private void Start()
        {
            if (playerController == null) playerController = GetComponent<PlayerController>();
            if (playerCombat == null) playerCombat = GetComponent<PlayerCombat>();
            _moveAction = InputSystem.actions.FindAction("Player/Move");
            _attackAction = InputSystem.actions.FindAction("Player/Attack");
            _reloadAction = InputSystem.actions.FindAction("Player/Reload");
            _sprintAction = InputSystem.actions.FindAction("Player/Sprint");
        }

        private void Update()
        {
            // Camina por defecto; corre mientras se mantiene Sprint (Shift izquierdo / pulsar el stick).
            playerController.Move(_moveAction.ReadValue<Vector2>(), _sprintAction != null && _sprintAction.IsPressed());
            if (Mouse.current != null) playerController.AimAt(Mouse.current.position.ReadValue());

            // Después de apuntar, para que la bala salga hacia donde está el cursor en este frame.
            if (_reloadAction.WasPressedThisFrame()) playerCombat.TryReload();
            if (_attackAction.IsPressed()) playerCombat.TryShoot();
        }
    }
}
