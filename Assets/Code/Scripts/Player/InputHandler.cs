using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterLight
{
    [RequireComponent(typeof(PlayerController), typeof(PlayerCombat))]
    public class InputHandler : MonoBehaviour
    {
        [SerializeField] private PlayerController playerController;
        [SerializeField] private PlayerCombat playerCombat;
        [Tooltip("Corre sin mantener nada y Sprint (Shift izquierdo / pulsar el stick) hace caminar. Desactivado: camina y Sprint corre")]
        public bool RunByDefault = true;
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
            if (Juego.EntradaBloqueada) return;    // pausa o fin de partida
            // Corre por defecto; mantener Sprint lo invierte (camina). Con RunByDefault apagado es al revés.
            // Disparar corta la carrera: se apunta caminando, con el arma al hombro y el torso estable.
            // Hacia atrás también camina (PlayerController.MaxSprintAngle).
            bool firing = _attackAction.IsPressed();
            bool sprintHeld = _sprintAction != null && _sprintAction.IsPressed();
            playerController.Move(_moveAction.ReadValue<Vector2>(), RunByDefault != sprintHeld && !firing);
            if (Mouse.current != null) playerController.AimAt(Mouse.current.position.ReadValue());

            // Después de apuntar, para que la bala salga hacia donde está el cursor en este frame.
            if (_reloadAction.WasPressedThisFrame()) playerCombat.TryReload();
            if (firing) playerCombat.TryShoot();
        }
    }
}
