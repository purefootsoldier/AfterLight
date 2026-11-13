using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterLight
{
    [RequireComponent(typeof(PlayerController), typeof(PlayerCombat))]
    public class InputHandler : MonoBehaviour
    {
        [SerializeField] private PlayerController playerController;
        [SerializeField] private PlayerCombat playerCombat;
        [Tooltip("Corre por defecto. Shift activa el dash")]
        public bool RunByDefault = true;
        private InputAction _moveAction, _attackAction, _reloadAction, _dashAction;
        private bool _esperaSoltarDisparo;

        private void Start()
        {
            if (playerController == null) playerController = GetComponent<PlayerController>();
            if (playerCombat == null) playerCombat = GetComponent<PlayerCombat>();
            _moveAction = InputSystem.actions.FindAction("Player/Move");
            _attackAction = InputSystem.actions.FindAction("Player/Attack");
            _reloadAction = InputSystem.actions.FindAction("Player/Reload");
            _dashAction = InputSystem.actions.FindAction("Player/Dash") ?? InputSystem.actions.FindAction("Player/Sprint");
        }

        private void Update()
        {
            if (Juego.EntradaBloqueada)
            {
                _esperaSoltarDisparo = true;
                return;
            }
            // Mantener Shift repite el dash cuando termina su recarga.
            bool attackHeld = _attackAction.IsPressed();
            if (!attackHeld) _esperaSoltarDisparo = false;
            bool firing = attackHeld && !_esperaSoltarDisparo;
            Vector2 movement = _moveAction.ReadValue<Vector2>();
            if (_dashAction != null && _dashAction.IsPressed()) playerController.IntentarDash(movement);
            playerController.Move(movement, RunByDefault && !firing);
            if (Mouse.current != null) playerController.AimAt(Mouse.current.position.ReadValue());

            // Después de apuntar, para que la bala salga hacia donde está el cursor en este frame.
            if (_reloadAction.WasPressedThisFrame()) playerCombat.TryReload();
            if (firing) playerCombat.TryShoot();
        }
    }
}
