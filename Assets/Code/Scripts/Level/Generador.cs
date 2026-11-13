using System;
using System.Collections.Generic;
using UnityEngine;

namespace AfterLight
{
    // Generador del Centro Hades (GDD: Diseño > Mecánicas > Reparación y defensa de generadores; Sistemas > Generadores).
    // - Empieza averiado. El soldado lo repara manteniendo E junto a su panel (InteraccionGenerador); el progreso se
    //   conserva aunque se interrumpa.
    // - Al completar la reparación queda operativo con la integridad al máximo e invulnerable unos segundos.
    // - Operativo: da luz y recarga la batería del soldado cercano (BatterySystem). Los infectados pueden dañarlo.
    //   Mientras recibe golpes está «bajo ataque» (baliza, fila del HUD con marco rojo y aviso de Enlace).
    // - Con la integridad a cero queda destruido: pierde la luz y la recarga hasta repararlo, sin provocar derrota.
    // - Tras dejarlo operativo o con la integridad llena no se puede volver a reparar durante EnfriamientoReparacion
    //   segundos: así el soldado tiene que ir rotando entre generadores en vez de quedarse junto a uno.
    // - Si lo destruyen, el enfriamiento es más largo (EnfriamientoTrasDestruccion): perder un generador cuesta.
    // Las balas del soldado no lo dañan: no es IDamageable; solo los enemigos llaman a RecibirDano.
    // Los valores son propuestas: el GDD los deja «por definir».
    [RequireComponent(typeof(GeneratorVisuals))]
    public class Generador : MonoBehaviour
    {
        [Tooltip("Nombre en el HUD y en los avisos. Vacío = el del objeto")] public string Nombre;
        [Tooltip("Fila del HUD. -1 = la que tenga su nombre, o la siguiente libre")] public int FilaHUD = -1;
        public bool OperativoAlEmpezar;

        [Header("Reparación e integridad")]
        [Tooltip("Puntos de reparación para dejarlo operativo (a 10 puntos/s son 10 s)")] public float ReparacionNecesaria = 100f;
        public float IntegridadMaxima = 100f;
        [Tooltip("Segundos invulnerable al completar la reparación")] public float InvulnerabilidadTrasReparar = 3f;
        [Tooltip("Segundos que sigue «bajo ataque» después del último golpe")] public float SegundosBajoAtaque = 2.5f;
        [Tooltip("Propuesta: segundos sin poder volver a repararlo después de dejarlo operativo o con la integridad llena")]
        public float EnfriamientoReparacion = 20f;
        [Tooltip("Propuesta: segundos sin poder empezar a repararlo después de que lo destruyan")]
        public float EnfriamientoTrasDestruccion = 60f;

        [Header("Sonido")]
        [Tooltip("Zumbido en bucle mientras está operativo")] public AudioClip SonidoZumbido;
        [Range(0f, 1f)] public float VolumenZumbido = 0.35f;
        [Tooltip("Al recibir un golpe (GDD: avisa que un generador está recibiendo daño)")]
        public GrupoSonido SonidoDano = new GrupoSonido();
        [Tooltip("Metros a los que deja de oírse")] public float DistanciaSonido = 14f;

        [Header("Beneficios")]
        [Tooltip("Metros dentro de los que recarga la batería del soldado")] public float RadioRecarga = 5f;
        [Tooltip("Energía por segundo que recarga (la batería tiene 100)")] public float VelocidadRecarga = 10f;

        public static readonly List<Generador> Todos = new List<Generador>();
        public event Action<Generador> Reparado, Destruido;

        public EstadoGenerador Estado { get; private set; } = EstadoGenerador.Averiado;
        public float Progreso { get; private set; }
        public float Integridad { get; private set; }

        // GEN-001 Carcasa reforzada: sube la integridad máxima; si está operativo, la integridad sube lo mismo.
        public void SetIntegridadMaxima(float maxima)
        {
            float delta = maxima - IntegridadMaxima;
            IntegridadMaxima = Mathf.Max(1f, maxima);
            if (Operativo) Integridad = Mathf.Clamp(Integridad + Mathf.Max(0f, delta), 0f, IntegridadMaxima);
        }
        public bool Operativo => Estado == EstadoGenerador.Operativo;
        public bool BajoAtaque => Operativo && Time.time < _ataqueHasta;
        public bool Invulnerable => Time.time < _invulnerableHasta;
        // No admite reparación todavía (ver EnfriamientoReparacion).
        public bool EnEnfriamiento => Time.time < _enfriamientoHasta;
        public float EnfriamientoRestante => Mathf.Max(0f, _enfriamientoHasta - Time.time);
        // 0 a 1: cuánto falta del enfriamiento (1 = recién empezado).
        public float FraccionEnfriamiento => _enfriamientoDuracion > 0f ? EnfriamientoRestante / _enfriamientoDuracion : 0f;
        public bool NecesitaReparacion => !Operativo || Integridad < IntegridadMaxima;
        // 0 a 1: integridad si está operativo, avance de la reparación si no.
        public float Fraccion => Operativo ? Integridad / IntegridadMaxima : Progreso / ReparacionNecesaria;
        public Bounds ZonaInteraccion => _trigger != null ? _trigger.bounds : new Bounds(transform.position + transform.forward * 1.3f, new Vector3(1.2f, 1.8f, 1f));

        private GeneratorVisuals _visuals;
        private Collider[] _colisiones;
        private Collider _trigger;
        private float _ataqueHasta = float.NegativeInfinity, _invulnerableHasta = float.NegativeInfinity, _avisoHasta = float.NegativeInfinity;
        private float _enfriamientoHasta = float.NegativeInfinity, _enfriamientoDuracion;
        private GeneratorVisualState _estadoVisual = (GeneratorVisualState)(-1);
        private float _fraccionVisual = -1f;
        private bool _ataqueVisual;
        private AudioSource _fuente, _fuenteZumbido;

        private void Awake()
        {
            if (string.IsNullOrEmpty(Nombre)) Nombre = gameObject.name;
            _visuals = GetComponent<GeneratorVisuals>();
            var todos = GetComponentsInChildren<Collider>(true);
            _colisiones = Array.FindAll(todos, c => !c.isTrigger);
            _trigger = Array.Find(todos, c => c.isTrigger && c.name.StartsWith("TRG_"));
            if (OperativoAlEmpezar) { Estado = EstadoGenerador.Operativo; Integridad = IntegridadMaxima; }
            _fuente = Sonido.CrearFuente3D(gameObject, DistanciaSonido);
            if (SonidoZumbido != null)
            {
                _fuenteZumbido = Sonido.CrearFuente3D(gameObject, DistanciaSonido);
                _fuenteZumbido.clip = SonidoZumbido;
                _fuenteZumbido.loop = true;
                _fuenteZumbido.volume = 0f;
            }
        }

        private void OnEnable() => Todos.Add(this);
        private void OnDisable() => Todos.Remove(this);

        private void Start()
        {
            AsignarFila();
            ActualizarVisuales();
        }

        // Repara (si está averiado o destruido) o restaura integridad (si está operativo). Devuelve true si con estos
        // puntos queda operativo de nuevo. En enfriamiento no hace nada.
        public bool Reparar(float puntos)
        {
            if (puntos <= 0f || EnEnfriamiento) return false;
            if (Operativo)
            {
                Integridad = Mathf.Min(IntegridadMaxima, Integridad + puntos);
                if (Integridad >= IntegridadMaxima) EmpezarEnfriamiento(EnfriamientoReparacion);
                return false;
            }
            Progreso = Mathf.Min(ReparacionNecesaria, Progreso + puntos);
            if (Progreso < ReparacionNecesaria)
            {
                Estado = EstadoGenerador.Reparando;
                return false;
            }
            Estado = EstadoGenerador.Operativo;
            Integridad = IntegridadMaxima;
            Progreso = 0f;
            _invulnerableHasta = Time.time + InvulnerabilidadTrasReparar;
            _ataqueHasta = float.NegativeInfinity;
            EmpezarEnfriamiento(EnfriamientoReparacion);
            Avisar($"{Nombre} operativo.");
            Reparado?.Invoke(this);
            return true;
        }

        private void EmpezarEnfriamiento(float segundos)
        {
            _enfriamientoDuracion = segundos;
            _enfriamientoHasta = Time.time + segundos;
        }

        public void RecibirDano(float dano)
        {
            if (!Operativo || dano <= 0f || Invulnerable) return;
            if (!BajoAtaque && Time.unscaledTime >= _avisoHasta)
            {
                Avisar($"{Nombre} bajo ataque.");
                _avisoHasta = Time.unscaledTime + 12f;     // sin repetir el aviso a cada golpe
            }
            _ataqueHasta = Time.time + SegundosBajoAtaque;
            Integridad = Mathf.Max(0f, Integridad - dano);
            Sonido.Reproducir(_fuente, SonidoDano);
            if (Integridad > 0f) return;
            Estado = EstadoGenerador.Destruido;
            Progreso = 0f;
            EmpezarEnfriamiento(EnfriamientoTrasDestruccion);
            Avisar($"{Nombre} destruido. Sin él no hay recarga en la zona. Reparable en {Mathf.CeilToInt(EnfriamientoTrasDestruccion)} s.");
            Destruido?.Invoke(this);
        }

        // Punto de su volumen sólido más cercano a «desde»: para medir distancias y golpearlo desde cualquier lado.
        public Vector3 PuntoMasCercano(Vector3 desde)
        {
            Vector3 mejor = transform.position;
            float min = float.PositiveInfinity;
            foreach (var c in _colisiones)
            {
                if (c == null || !c.enabled) continue;
                Vector3 p = c.ClosestPoint(desde);
                float d = (p - desde).sqrMagnitude;
                if (d < min) { min = d; mejor = p; }
            }
            return mejor;
        }

        public static Generador MasCercanoOperativo(Vector3 punto)
        {
            Generador mejor = null;
            float min = float.PositiveInfinity;
            foreach (var g in Todos)
            {
                if (!g.Operativo) continue;
                float d = (g.transform.position - punto).sqrMagnitude;
                if (d < min) { min = d; mejor = g; }
            }
            return mejor;
        }

        private void Update()
        {
            ActualizarVisuales();
            ActualizarZumbido();
            var hud = HUD.Actual;
            if (hud == null || FilaHUD < 0) return;
            // Destruido con la reparación ya empezada se muestra como «en reparación».
            var estado = Estado == EstadoGenerador.Destruido && Progreso > 0f ? EstadoGenerador.Reparando : Estado;
            if (FilaHUD < hud.EstadosGenerador.Length) hud.EstadosGenerador[FilaHUD] = estado;
            hud.SetGenerador(FilaHUD, Nombre, estado, Mathf.FloorToInt(Fraccion * 100f + 0.001f));
            hud.SetGeneradorEnfriamiento(FilaHUD, EnfriamientoRestante);
            hud.SetGeneradorBajoAtaque(FilaHUD, BajoAtaque);
        }

        private void ActualizarVisuales()
        {
            if (_visuals == null) return;
            // Destruido muestra los restos hasta que empieza la reparación; después, el equipo apagado con su avance.
            var visual = Operativo ? GeneratorVisualState.Operativo
                       : Estado == EstadoGenerador.Destruido && Progreso <= 0f ? GeneratorVisualState.Destruido
                       : GeneratorVisualState.Apagado;
            float fraccion = Fraccion;
            if (visual != _estadoVisual) { _estadoVisual = visual; _visuals.SetState(visual); _fraccionVisual = -1f; _ataqueVisual = false; }
            if (Mathf.Abs(fraccion - _fraccionVisual) > 0.005f) { _fraccionVisual = fraccion; _visuals.SetProgress(fraccion); }
            bool ataque = BajoAtaque;
            if (ataque != _ataqueVisual) { _ataqueVisual = ataque; _visuals.SetUnderAttack(ataque); }
        }

        // El zumbido entra y sale con un fundido corto al repararlo o destruirlo.
        private void ActualizarZumbido()
        {
            if (_fuenteZumbido == null) return;
            float objetivo = Operativo ? VolumenZumbido * Configuracion.Efectos : 0f;
            _fuenteZumbido.volume = Mathf.MoveTowards(_fuenteZumbido.volume, objetivo, Time.deltaTime * 0.8f);
            if (_fuenteZumbido.volume > 0f && !_fuenteZumbido.isPlaying) _fuenteZumbido.Play();
            else if (_fuenteZumbido.volume <= 0f && _fuenteZumbido.isPlaying) _fuenteZumbido.Stop();
        }

        private void AsignarFila()
        {
            var hud = HUD.Actual;
            if (hud == null || FilaHUD >= 0) return;
            FilaHUD = Array.IndexOf(hud.NombresGenerador, Nombre);
            if (FilaHUD >= 0) return;
            for (int i = 0; i < hud.Generadores.Length; i++)
                if (!Todos.Exists(g => g != this && g.FilaHUD == i)) { FilaHUD = i; return; }
        }

        private static void Avisar(string texto)
        {
            if (HUD.Actual != null) HUD.Actual.MostrarEnlace(texto, 4f);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.55f, 0.8f, 0.6f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, RadioRecarga);
        }
    }
}
