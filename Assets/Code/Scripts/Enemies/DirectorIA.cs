using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace AfterLight
{
    // Un tipo de enemigo que el director puede comprar con tickets (GDD: Mecánica 04, Enemigos y NPC).
    [Serializable]
    public class TipoEnemigo
    {
        public string Nombre = "Cáscara";
        public Cascara Prefab;
        [Tooltip("Propuesta: tickets que cuesta cada uno (Arquitectura Técnica: Cáscara = 1, Quimera = 3)")]
        [Min(1)] public int Costo = 1;
        [Tooltip("Segundos de partida a partir de los que el director puede elegirlo")]
        [Min(0f)] public float DesdeSegundo = 0f;
        [Tooltip("Probabilidad relativa frente a los demás tipos que pueda pagar")]
        [Min(0f)] public float Peso = 1f;
        [Tooltip("Aparición garantizada: cada estos segundos (desde DesdeSegundo) el director aparta tickets hasta poder " +
                 "pagar uno y lo genera. 0 = solo cuando el azar lo elija")]
        [Min(0f)] public float IntervaloGarantizado = 0f;
        [NonSerialized] public float ProximaGarantia = -1f;
    }

    // Director de IA por tickets (GDD: Sistemas > Director de IA, Mecánica 04).
    // - Recibe tickets con el paso del tiempo; el ingreso y el tope de tickets acumulados crecen de forma lineal
    //   durante SegundosEscalada (los 10 minutos de la partida), así que con el tiempo compra más y mejores enemigos.
    // - Cada IntervaloDecision segundos arma un grupo con los tipos del catálogo que puede pagar y que ya están
    //   disponibles, nunca gasta más de lo que tiene y respeta el tope de enemigos vivos. Si no encuentra dónde
    //   generarlo, no gasta.
    // - Inicio tranquilo para explorar: la primera decisión llega a los InitialDelay segundos y el tope de enemigos vivos
    //   sube de VivasIniciales a MaxVivas durante SegundosHastaMaxVivas.
    // - Aparición garantizada: un tipo con IntervaloGarantizado (la Quimera, cada 45 s desde el minuto 3) se genera
    //   aunque el azar no lo elija; cuando le toca, el director ahorra tickets hasta poder pagarlo.
    // - El grupo aparece junto, lejos del jugador; una parte de los grupos va contra el generador operativo más cercano.
    // - Se detiene con la pausa, la selección de mejora y el fin de partida (Juego.EntradaBloqueada y Time.deltaTime),
    //   y mientras el jefe final esté vivo (PausarPorJefe): ni recibe tickets ni genera enemigos.
    // Todos los valores son propuestas del prototipo hasta que el xlsx defina el balance.
    public class DirectorIA : MonoBehaviour
    {
        public static DirectorIA Actual { get; private set; }

        public List<TipoEnemigo> Catalogo = new List<TipoEnemigo>();

        [Header("Tickets")]
        [Tooltip("Propuesta: presupuesto al empezar la partida")] public float TicketsIniciales = 3f;
        [Tooltip("Propuesta: tickets por segundo al empezar")] public float IngresoInicial = 0.25f;
        [Tooltip("Propuesta: tickets por segundo al final de la escalada")] public float IngresoFinal = 1f;
        [Tooltip("Propuesta: máximo de tickets acumulados al empezar")] public float TopeInicial = 4f;
        [Tooltip("Propuesta: máximo de tickets acumulados al final de la escalada")] public float TopeFinal = 20f;
        [Tooltip("Segundos que tarda en llegar a los valores finales (GDD: el Ascendido aparece a los 10 minutos)")]
        public float SegundosEscalada = 600f;

        [Header("Aparición")]
        [Tooltip("Segundos antes de la primera decisión")] public float InitialDelay = 3f;
        [Tooltip("Segundos entre decisiones de compra")] public float IntervaloDecision = 2f;
        [Tooltip("Propuesta: enemigos por grupo al empezar")] public int GrupoInicial = 1;
        [Tooltip("Propuesta: enemigos por grupo al final de la escalada")] public int GrupoFinal = 4;
        [Tooltip("Propuesta: enemigos vivos a la vez; con más no aparecen (GDD: casos límite)")] public int MaxVivas = 12;
        [Tooltip("Inicio tranquilo: enemigos vivos a la vez al empezar la partida; el tope sube hasta MaxVivas")]
        public int VivasIniciales = 3;
        [Tooltip("Segundos de partida en los que el tope de enemigos vivos pasa de VivasIniciales a MaxVivas")]
        public float SegundosHastaMaxVivas = 240f;
        [Tooltip("Vacío = puntos al azar del NavMesh alrededor del jugador")]
        public Transform[] SpawnPoints = new Transform[0];
        [Tooltip("No aparecen más cerca del jugador que esto (m)")] public float MinDistance = 12f;
        public float MaxDistance = 22f;
        [Tooltip("Separación entre los miembros de un grupo (m)")] public float DispersionGrupo = 1.5f;
        [Tooltip("Los que aparecen van a buscar al jugador aunque no lo vean (Cascara.Acechar)")]
        public bool HuntPlayer = true;
        [Tooltip("Parte de los grupos que van contra el generador operativo más cercano (si hay alguno)")]
        [Range(0f, 1f)] public float ProporcionContraGeneradores = 0.35f;

        [Header("Depuración")]
        [Tooltip("Muestra tickets, ingreso y enemigos vivos en pantalla (solo editor y builds de desarrollo)")]
        public bool MostrarDepuracion;

        public float Tickets { get; private set; }
        public float Tope { get; private set; }
        public float Ingreso { get; private set; }
        public float Tiempo { get; private set; }
        public int TicketsGastados { get; private set; }
        public int Spawned { get; private set; }
        public int Alive => _vivas.Count;
        public bool PausadoPorJefe { get; private set; }
        // Enemigos vivos permitidos ahora: pocos al principio para que el jugador explore, hasta MaxVivas.
        public int TopeVivas => SegundosHastaMaxVivas > 0f
            ? Mathf.RoundToInt(Mathf.Lerp(Mathf.Min(VivasIniciales, MaxVivas), MaxVivas, Tiempo / SegundosHastaMaxVivas)) : MaxVivas;

        // Para que el futuro sistema del jefe y el HUD se enteren de cada aparición.
        public event Action<Cascara, TipoEnemigo> Generado;

        private readonly List<Cascara> _vivas = new List<Cascara>();
        private readonly List<TipoEnemigo> _grupo = new List<TipoEnemigo>();
        private readonly List<TipoEnemigo> _candidatos = new List<TipoEnemigo>();
        private Transform _jugador;
        private float _siguienteDecision;

        private void Awake()
        {
            Actual = this;
            Tickets = TicketsIniciales;
            Tope = TopeInicial;
            Ingreso = IngresoInicial;
            _siguienteDecision = InitialDelay;
        }

        private void OnDestroy()
        {
            if (Actual == this) Actual = null;
        }

        private void Start()
        {
            var jugador = FindAnyObjectByType<PlayerController>();
            if (jugador != null) _jugador = jugador.transform;
        }

        // El sistema del jefe final lo llama al aparecer el Ascendido (true) y al morir (false).
        public void PausarPorJefe(bool pausa) => PausadoPorJefe = pausa;

        private void Update()
        {
            if (Juego.EntradaBloqueada || PausadoPorJefe) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Tiempo += dt;
            float k = SegundosEscalada > 0f ? Mathf.Clamp01(Tiempo / SegundosEscalada) : 1f;
            Tope = Mathf.Lerp(TopeInicial, TopeFinal, k);
            Ingreso = Mathf.Lerp(IngresoInicial, IngresoFinal, k);
            Tickets = Mathf.Min(Tickets + Ingreso * dt, Mathf.Max(Tope, Tickets));

            if (Tiempo < _siguienteDecision) return;
            _siguienteDecision = Tiempo + IntervaloDecision;
            Decidir(k);
        }

        private void Decidir(float k)
        {
            _vivas.RemoveAll(c => c == null || c.Health == null || c.Health.IsDead);
            int hueco = TopeVivas - _vivas.Count;
            if (hueco <= 0) return;

            // Arma el grupo con lo que puede pagar; se reserva el costo y solo se cobra si encuentra dónde generarlo.
            int tamano = Mathf.Min(Mathf.RoundToInt(Mathf.Lerp(GrupoInicial, GrupoFinal, k)), hueco);
            _grupo.Clear();
            int reservado = 0;
            // Un tipo con aparición garantizada que ya toca va primero; mientras no alcanzan los tickets, el director ahorra
            // (no compra nada) hasta poder pagarlo.
            var garantizado = GarantizadoPendiente();
            if (garantizado != null)
            {
                if (Tickets < garantizado.Costo) return;
                _grupo.Add(garantizado);
                reservado += garantizado.Costo;
            }
            for (int i = _grupo.Count; i < tamano; i++)
            {
                var tipo = Elegir(Tickets - reservado);
                if (tipo == null) break;
                _grupo.Add(tipo);
                reservado += tipo.Costo;
            }
            if (_grupo.Count == 0 || !BuscarPunto(out Vector3 punto)) return;

            if (garantizado != null) garantizado.ProximaGarantia = Tiempo + garantizado.IntervaloGarantizado;
            Generador generador = Random.value < ProporcionContraGeneradores ? Generador.MasCercanoOperativo(punto) : null;
            foreach (var tipo in _grupo)
            {
                Vector3 sitio = punto;
                if (_grupo.Count > 1)
                {
                    Vector2 r = Random.insideUnitCircle * DispersionGrupo;
                    if (NavMesh.SamplePosition(punto + new Vector3(r.x, 0f, r.y), out var hit, DispersionGrupo, NavMesh.AllAreas))
                        sitio = hit.position;
                }
                Generar(tipo, sitio, generador);
            }
        }

        private TipoEnemigo GarantizadoPendiente()
        {
            foreach (var t in Catalogo)
            {
                if (t == null || t.Prefab == null || t.IntervaloGarantizado <= 0f || Tiempo < t.DesdeSegundo) continue;
                if (t.ProximaGarantia < 0f) t.ProximaGarantia = t.DesdeSegundo;      // la primera, en cuanto se habilita
                if (Tiempo >= t.ProximaGarantia) return t;
            }
            return null;
        }

        // Elige al azar, según su peso, uno de los tipos disponibles que se pueden pagar con «presupuesto».
        private TipoEnemigo Elegir(float presupuesto)
        {
            _candidatos.Clear();
            float total = 0f;
            foreach (var t in Catalogo)
            {
                if (t == null || t.Prefab == null || t.Peso <= 0f) continue;
                if (t.Costo > presupuesto || Tiempo < t.DesdeSegundo) continue;
                _candidatos.Add(t);
                total += t.Peso;
            }
            if (_candidatos.Count == 0) return null;
            float r = Random.value * total;
            foreach (var t in _candidatos)
            {
                r -= t.Peso;
                if (r <= 0f) return t;
            }
            return _candidatos[_candidatos.Count - 1];
        }

        private void Generar(TipoEnemigo tipo, Vector3 punto, Generador generador)
        {
            Quaternion mira = Quaternion.identity;
            if (_jugador != null)
            {
                Vector3 d = _jugador.position - punto; d.y = 0f;
                if (d.sqrMagnitude > 1e-4f) mira = Quaternion.LookRotation(d);
            }
            var c = Instantiate(tipo.Prefab, punto, mira, transform);
            c.name = $"{tipo.Prefab.name}_{Spawned:00}";
            if (_jugador != null) c.AsignarObjetivo(_jugador);
            c.Acechar = HuntPlayer;
            if (generador != null) c.AtacarGenerador(generador);

            Tickets -= tipo.Costo;
            TicketsGastados += tipo.Costo;
            _vivas.Add(c);
            Spawned++;
            Generado?.Invoke(c, tipo);
        }

        private bool BuscarPunto(out Vector3 punto)
        {
            Vector3 centro = _jugador != null ? _jugador.position : transform.position;
            if (SpawnPoints != null && SpawnPoints.Length > 0)
            {
                // Empieza por uno al azar y toma el primero lo bastante lejos.
                int inicio = Random.Range(0, SpawnPoints.Length);
                for (int i = 0; i < SpawnPoints.Length; i++)
                {
                    var p = SpawnPoints[(inicio + i) % SpawnPoints.Length];
                    if (p == null || Plana(p.position - centro) < MinDistance) continue;
                    if (NavMesh.SamplePosition(p.position, out var hit, 2f, NavMesh.AllAreas)) { punto = hit.position; return true; }
                }
            }
            else
            {
                // La ruta se calcula hasta el pie del jugador sobre el NavMesh (su pivote puede quedar algo por encima).
                bool hayPie = NavMesh.SamplePosition(centro, out var pie, 3f, NavMesh.AllAreas);
                for (int i = 0; i < 12; i++)
                {
                    Vector2 r = Random.insideUnitCircle.normalized * Random.Range(MinDistance, MaxDistance);
                    Vector3 candidato = centro + new Vector3(r.x, 0f, r.y);
                    if (!NavMesh.SamplePosition(candidato, out var hit, 3f, NavMesh.AllAreas)) continue;
                    if (Plana(hit.position - centro) < MinDistance) continue;
                    // Que pueda llegar al jugador: descarta islas del NavMesh (encima de cajas, salas cerradas).
                    var ruta = new NavMeshPath();
                    if (hayPie && (!NavMesh.CalculatePath(hit.position, pie.position, NavMesh.AllAreas, ruta) || ruta.status != NavMeshPathStatus.PathComplete)) continue;
                    punto = hit.position;
                    return true;
                }
            }
            punto = default;
            return false;
        }

        private static float Plana(Vector3 v) { v.y = 0f; return v.magnitude; }

        private void OnGUI()
        {
            if (!MostrarDepuracion || !Debug.isDebugBuild) return;
            GUI.Label(new Rect(10f, 10f, 420f, 22f),
                $"Director  t={Tiempo:0}s  tickets={Tickets:0.0}/{Tope:0}  +{Ingreso:0.00}/s  vivas={Alive}/{TopeVivas}  gastados={TicketsGastados}" +
                (PausadoPorJefe ? "  [jefe]" : ""));
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.6f, 0.35f, 1f, 0.8f);
            if (SpawnPoints != null) foreach (var p in SpawnPoints) if (p != null) Gizmos.DrawWireSphere(p.position, 0.5f);
        }
    }
}
