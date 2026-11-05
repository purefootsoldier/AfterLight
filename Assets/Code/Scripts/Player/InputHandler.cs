using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterLight
{
    [RequireComponent(typeof(PlayerController), typeof(PlayerCombat))]
    public class InputHandler : MonoBehaviour
    {
        [SerializeField] private PlayerController playerController;
        [SerializeField] private PlayerCombat playerCombat;
        private InputAction _moveAction, _attackAction, _reloadAction;

        private void Start()
        {
            if (playerController == null) playerController = GetComponent<PlayerController>();
            if (playerCombat == null) playerCombat = GetComponent<PlayerCombat>();
            _moveAction = InputSystem.actions.FindAction("Player/Move");
            _attackAction = InputSystem.actions.FindAction("Player/Attack");
            _reloadAction = InputSystem.actions.FindAction("Player/Reload");
        }

        private void Update()
        {
            if (Juego.EntradaBloqueada) return;    // pausa o fin de partida
            playerController.Move(_moveAction.ReadValue<Vector2>());
            if (Mouse.current != null) playerController.AimAt(Mouse.current.position.ReadValue());

            // Después de apuntar, para que la bala salga hacia donde está el cursor en este frame.
            if (_reloadAction.WasPressedThisFrame()) playerCombat.TryReload();
            if (_attackAction.IsPressed()) playerCombat.TryShoot();
        }
    }
}
