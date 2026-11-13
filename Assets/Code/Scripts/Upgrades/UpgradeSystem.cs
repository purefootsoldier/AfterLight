using System;
using System.Collections.Generic;
using UnityEngine;

namespace AfterLight
{
    // Sistema de mejoras (GDD: Tecnología > Arquitectura > UpgradeData → UpgradeSystem → efecto → objetivo).
    // Guarda el nivel de cada carta, sortea las opciones de cada subida y recalcula las estadísticas del soldado:
    // estadística final = base sin mejoras + suma de niveles × valor por nivel (los % se calculan sobre la base).
    // Va en el Jugador; las mejoras no se conservan entre partidas.
    public class UpgradeSystem : MonoBehaviour
    {
        [Tooltip("Catálogo de cartas (Assets/Level/Data/Mejoras)")]
        public List<UpgradeData> Catalogo = new List<UpgradeData>();
        [Tooltip("Opciones por subida de nivel (GDD: 3)")]
        public int OpcionesPorSeleccion = 3;

        public event Action<UpgradeData, int> MejoraElegida;      // carta y su nuevo nivel

        private readonly Dictionary<UpgradeData, int> _niveles = new Dictionary<UpgradeData, int>();
        // Generadores: integridad máxima y recarga de batería base de cada uno (GEN-001 y GEN-002).
        private readonly Dictionary<Generador, Vector2> _generadoresBase = new Dictionary<Generador, Vector2>();

        // Potenciadores de racha (ProgressionSystem): se suman a las cartas mientras dura la racha.
        public float PotenciadorDano { get; private set; }
        public float PotenciadorCadencia { get; private set; }
        public float PotenciadorVelocidad { get; private set; }

        public void SetPotenciadores(float dano, float cadencia, float velocidad)
        {
            if (Mathf.Approximately(dano, PotenciadorDano) && Mathf.Approximately(cadencia, PotenciadorCadencia) &&
                Mathf.Approximately(velocidad, PotenciadorVelocidad)) return;
            PotenciadorDano = dano; PotenciadorCadencia = cadencia; PotenciadorVelocidad = velocidad;
            Recalcular();
        }
        private Health _vida;
        private PlayerCombat _combate;
        private PlayerController _movimiento;
        private FlashlightSystem _linterna;
        private ProgressionSystem _progresion;
        private BatterySystem _bateria;
        private InteraccionGenerador _reparacion;

        // Estadísticas base (sin mejoras), leídas al empezar.
        private float _vidaBase, _danoBase, _cadenciaBase, _recargaBase, _alcanceBase, _velocidadBase, _luzBase, _persistenciaBase;
        private float _capacidadBase, _margenBase, _reparacionBase, _curacionBase;
        private int _cargadorBase;

        private void Awake()
        {
            _vida = GetComponent<Health>();
            _combate = GetComponent<PlayerCombat>();
            _movimiento = GetComponent<PlayerController>();
            _linterna = GetComponent<FlashlightSystem>();
            _progresion = GetComponent<ProgressionSystem>();
            _bateria = GetComponent<BatterySystem>();
            _reparacion = GetComponent<InteraccionGenerador>();
            if (_bateria) { _capacidadBase = _bateria.Capacity; _margenBase = _bateria.EmptyGrace; }
            if (_reparacion) { _reparacionBase = _reparacion.VelocidadReparacion; _curacionBase = _reparacion.CuracionAlRestaurar; }
            if (_vida) _vidaBase = _vida.MaxHealth;
            if (_combate)
            {
                _danoBase = _combate.Damage; _cadenciaBase = _combate.FireRate; _recargaBase = _combate.ReloadTime;
                _alcanceBase = _combate.Range; _cargadorBase = _combate.MagazineSize;
            }
            if (_movimiento) _velocidadBase = _movimiento.MovementSpeed;
            if (_linterna) { _luzBase = _linterna.DamageBonus; _persistenciaBase = _linterna.WeaknessPersistence; }
        }

        public int Nivel(UpgradeData carta) => carta != null && _niveles.TryGetValue(carta, out int n) ? n : 0;

        public bool PuedeOfrecerse(UpgradeData carta) => carta != null && carta.Disponible && Nivel(carta) < carta.NivelMaximo;

        // Cartas distintas al azar entre las disponibles que no están al máximo. Pueden salir menos si quedan pocas.
        public List<UpgradeData> Sortear()
        {
            var candidatas = Catalogo.FindAll(PuedeOfrecerse);
            for (int i = candidatas.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (candidatas[i], candidatas[j]) = (candidatas[j], candidatas[i]);
            }
            if (candidatas.Count > OpcionesPorSeleccion) candidatas.RemoveRange(OpcionesPorSeleccion, candidatas.Count - OpcionesPorSeleccion);
            return candidatas;
        }

        public void Aplicar(UpgradeData carta)
        {
            if (!PuedeOfrecerse(carta)) return;
            _niveles[carta] = Nivel(carta) + 1;
            Recalcular();
            MejoraElegida?.Invoke(carta, _niveles[carta]);
        }

        private float Suma(UpgradeStat stat)
        {
            float total = 0f;
            foreach (var par in _niveles) if (par.Key.Stat == stat) total += par.Key.ValorPorNivel * par.Value;
            return total;
        }

        private void Recalcular()
        {
            if (_vida)
            {
                _vida.SetMaxHealth(_vidaBase + Suma(UpgradeStat.VidaMaxima));
                _vida.DamageReduction = Mathf.Clamp(Suma(UpgradeStat.ReduccionDano), 0f, 0.9f);
                _vida.InvulnerabilityTime = Suma(UpgradeStat.Invulnerabilidad);
            }
            if (_combate)
            {
                _combate.Damage = _danoBase * (1f + Suma(UpgradeStat.DanoArma) + PotenciadorDano);
                _combate.FireRate = _cadenciaBase * (1f + Suma(UpgradeStat.Cadencia) + PotenciadorCadencia);
                _combate.ReloadTime = _recargaBase * Mathf.Max(0.1f, 1f + Suma(UpgradeStat.TiempoRecarga));
                _combate.Range = _alcanceBase + Suma(UpgradeStat.AlcanceArma);
                _combate.MagazineSize = _cargadorBase + Mathf.RoundToInt(Suma(UpgradeStat.Cargador));   // no rellena el cargador
            }
            if (_movimiento) _movimiento.MovementSpeed = _velocidadBase * (1f + PotenciadorVelocidad) + Suma(UpgradeStat.Velocidad);
            if (_linterna)
            {
                _linterna.AplicarMejoras(Suma(UpgradeStat.AlcanceLinterna), Suma(UpgradeStat.AperturaHaz));
                _linterna.DamageBonus = _luzBase + Suma(UpgradeStat.DanoPorLuz);
                _linterna.WeaknessPersistence = _persistenciaBase + Suma(UpgradeStat.PersistenciaDebilidad);
            }
            if (_progresion) _progresion.RadioExtra = Suma(UpgradeStat.RadioRecoleccion);
            if (_bateria)
            {
                _bateria.SetCapacity(_capacidadBase + Suma(UpgradeStat.CapacidadBateria));        // no rellena la batería
                _bateria.ConsumptionMultiplier = Mathf.Max(0f, 1f + Suma(UpgradeStat.ConsumoLinternaEncendida));
                _bateria.EmptyGrace = _margenBase + Suma(UpgradeStat.MargenBateriaVacia);
            }
            if (_reparacion)
            {
                _reparacion.VelocidadReparacion = _reparacionBase + Suma(UpgradeStat.VelocidadReparacion);
                _reparacion.CuracionAlRestaurar = _curacionBase + Suma(UpgradeStat.CuracionGenerador);
            }
            foreach (var g in Generador.Todos)
            {
                if (g == null) continue;
                if (!_generadoresBase.TryGetValue(g, out var b)) _generadoresBase[g] = b = new Vector2(g.IntegridadMaxima, g.VelocidadRecarga);
                g.SetIntegridadMaxima(b.x + Suma(UpgradeStat.IntegridadGenerador));
                g.VelocidadRecarga = b.y + Suma(UpgradeStat.RecargaGenerador);
            }
            // CAR-006 (linterna apagada) y CAR-018 (velocidad al apuntar) no aplican en el prototipo: la linterna no se
            // apaga a voluntad y apuntar no reduce la velocidad.
        }
    }
}
