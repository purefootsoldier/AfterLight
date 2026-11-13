using System;
using UnityEngine;
using UnityEngine.AI;

namespace AfterLight
{
    // Estados de IA del Ascendido (GDD: Contenido > Enemigos y NPC > Ascendido > Estados de IA).
    public enum EstadoAscendido { Aparicion, AdquirirObjetivo, Posicionarse, SeleccionarAtaque, PrepararAtaque, EjecutarAtaque, Recuperarse, Morir }

    // Ataques propuestos del GDD.
    public enum AtaqueAscendido { GolpeDirigido, Barrido, ImpactoConvergente }

    [Serializable]
    public class DatosAtaqueAscendido
    {
        [Tooltip("Daño al soldado si le alcanza")] public float Dano = 20f;
        [Tooltip("Distancia mínima y máxima (m) al soldado para elegirlo")] public Vector2 Distancia = new Vector2(0f, 10f);
        [Tooltip("Segundos de señal previa")] public float Preparacion = 1f;
        [Tooltip("Segundos del golpe")] public float Ejecucion = 0.3f;
        [Tooltip("Segundos de recuperación: la ventana para responder")] public float Recuperacion = 1.2f;
        [Tooltip("Segundos antes de poder repetir este ataque")] public float Recarga = 4f;
        [Tooltip("Probabilidad relativa frente a los demás ataques disponibles")] public float Peso = 1f;
    }

    // Ascendido, jefe final (GDD: Enemigos y NPC > Ascendido; Diálogos y Narrativa > Muerte del Ascendido).
    // - Aparece una sola vez, a los 10 minutos (RelojPartida), surgiendo del foso del núcleo; mientras emerge no recibe daño.
    // - El cuerpo se acerca hasta su distancia de combate y coordina los cuatro brazos suspendidos: un solo ataque a la vez,
    //   siempre con señal previa en el suelo y una recuperación después en la que queda expuesto.
    //   · Golpe dirigido: un brazo retrocede, se orienta hacia la posición marcada del soldado y se proyecta en línea recta.
    //   · Barrido: un brazo se extiende hacia un costado y recorre un arco delante del cuerpo a corta distancia.
    //   · Impacto convergente: los cuatro brazos se separan sobre una zona señalada alrededor del soldado y la golpean juntos.
    // - Los brazos no reciben daño ni bloquean las balas; el halo tampoco es un punto débil (el GDD no lo define).
    // - La linterna lo debilita como a cualquier entidad con Health (+25 % de daño); sus ojos y su halo laten mientras tanto.
    // - Al morir cancela sus acciones y las de los brazos, que son arrastrados hacia el halo; después el cuerpo se contrae
    //   dentro de él, el resplandor sube y se corta de golpe. Entonces avisa Derrotado y RelojPartida muestra la victoria.
    // No suelta cristales ni cuenta para la racha. El modelo es de primitivas: para cambiarlo por el definitivo se
    // sustituyen los hijos de «Modelo» y de cada brazo, conservando Cuerpo, Halo, los anclajes y las referencias.
    // Los valores son propuestas del prototipo: el GDD los deja por definir.
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    public class Ascendido : MonoBehaviour
    {
        public static Ascendido Actual { get; private set; }
        // Al terminar la absorción por el halo (no al recibir el golpe final).
        public static event Action<Ascendido> Derrotado;

        [Header("Partes")]
        [Tooltip("Lo que se contrae dentro del halo al morir (el modelo del cuerpo, sin el halo)")] public Transform Cuerpo;
        public Transform Halo;
        public Light LuzHalo;
        public AscendidoBrazo[] Brazos = new AscendidoBrazo[4];
        [Tooltip("Destello blanco al recibir daño")] public Renderer[] FlashRenderers = new Renderer[0];
        [Tooltip("Ojos y halo: su emisión late mientras la linterna lo debilita")] public Renderer[] RenderersBrillo = new Renderer[0];
        [ColorUsage(false, true)] public Color Brillo = new Color(3.2f, 1.2f, 6f);
        [Tooltip("Material sin iluminación para las señales en el suelo")] public Material MaterialSenal;
        public Color ColorSenal = new Color(1f, 0.35f, 0.39f, 1f);

        [Header("Combate")]
        public string Nombre = "ASCENDIDO";
        [Tooltip("Segundos que tarda en emerger del foso")] public float DuracionAparicion = 3f;
        [Tooltip("Metros por debajo del suelo desde los que emerge")] public float ProfundidadAparicion = 3.5f;
        [Tooltip("Propuesta: m/s del cuerpo al reposicionarse")] public float Velocidad = 1.6f;
        [Tooltip("Grados por segundo al girar hacia el soldado")] public float Giro = 140f;
        [Tooltip("Metros a los que deja de acercarse")] public float DistanciaCombate = 6f;
        [Tooltip("Segundos máximos reposicionándose antes de elegir un ataque")] public float TiempoPosicionarse = 2.5f;
        [Tooltip("Segundos mínimos reposicionándose entre ataques")] public float PausaEntreAtaques = 0.6f;

        [Header("Golpe dirigido")]
        public DatosAtaqueAscendido GolpeDirigido = new DatosAtaqueAscendido
            { Dano = 25f, Distancia = new Vector2(3f, 12f), Preparacion = 0.9f, Ejecucion = 0.3f, Recuperacion = 1.2f, Recarga = 3f, Peso = 1.2f };
        [Tooltip("Metros de alcance del brazo proyectado")] public float AlcanceGolpe = 13f;
        [Tooltip("Radio (m) alrededor de la trayectoria en el que alcanza")] public float AnchoGolpe = 1.1f;

        [Header("Barrido")]
        public DatosAtaqueAscendido Barrido = new DatosAtaqueAscendido
            { Dano = 20f, Distancia = new Vector2(0f, 5.5f), Preparacion = 0.8f, Ejecucion = 0.45f, Recuperacion = 1f, Recarga = 4f, Peso = 1.5f };
        [Tooltip("Metros del centro a la punta del brazo durante el barrido")] public float RadioBarrido = 5f;
        [Tooltip("Grados que recorre el barrido delante del cuerpo")] public float ArcoBarrido = 200f;

        [Header("Impacto convergente")]
        public DatosAtaqueAscendido ImpactoConvergente = new DatosAtaqueAscendido
            { Dano = 35f, Distancia = new Vector2(0f, 14f), Preparacion = 1.3f, Ejecucion = 0.25f, Recuperacion = 1.6f, Recarga = 10f, Peso = 1f };
        [Tooltip("Radio (m) de la zona señalada")] public float RadioImpacto = 2.6f;

        [Header("Muerte")]
        public float DuracionArrastreBrazos = 1f;
        public float DuracionContraccion = 1.3f;
        public float DuracionApagado = 0.7f;

        public EstadoAscendido Estado { get; private set; } = EstadoAscendido.Aparicion;
        public AtaqueAscendido AtaqueActual { get; private set; }
        public Health Health { get; private set; }
        public bool Muerto => Estado == EstadoAscendido.Morir;
        public event Action<EstadoAscendido> CambioEstado;

        private NavMeshAgent _agente;
        private Collider _colisionador;
        private Transform _jugador;
        private Health _vidaJugador;
        private float _desde;                       // Time.time al entrar en el estado actual
        private readonly float[] _recargaHasta = new float[3];
        private bool _golpeAplicado;
        private int _brazo;                         // brazo del golpe dirigido o del barrido
        private Vector3 _origen, _destino;          // golpe dirigido: base del brazo al empezar y al terminar
        private Vector3 _zona;                      // impacto convergente: centro de la zona
        private float _anguloInicio, _anguloFin;    // barrido, en grados alrededor del cuerpo (0 = delante)
        private float _anguloAnterior;
        private Vector3 _puntaAnterior;
        private Vector3[] _poseInicio = new Vector3[4];
        private Quaternion[] _rotInicio = new Quaternion[4];
        private float _alturaBase;
        private float _flashHasta = -1f;
        private float _intensidadHalo;
        private MaterialPropertyBlock _bloque;
        private LineRenderer _linea, _circulo, _relleno;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmisionId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            Actual = this;
            Health = GetComponent<Health>();
            _agente = GetComponent<NavMeshAgent>();
            _colisionador = GetComponent<Collider>();
            _bloque = new MaterialPropertyBlock();
            Health.Damaged += (dano, _) => { if (dano > 0f) _flashHasta = Time.time + 0.08f; };
            Health.Died += Morir;
            if (LuzHalo != null) _intensidadHalo = LuzHalo.intensity;
            _linea = CrearLinea("SenalLinea", false);
            _circulo = CrearLinea("SenalCirculo", true);
            _relleno = CrearLinea("SenalRelleno", true);
        }

        private void OnDestroy() { if (Actual == this) Actual = null; }

        private void Start()
        {
            var jugador = FindAnyObjectByType<PlayerController>();
            if (jugador != null) { _jugador = jugador.transform; _vidaJugador = jugador.GetComponent<Health>(); }
            _agente.speed = Velocidad;
            _agente.angularSpeed = 0f;              // gira él mismo hacia el soldado
            _agente.updateRotation = false;
            _alturaBase = _agente.baseOffset;
            foreach (var b in Brazos)
                if (b != null) { b.PoseReposo(out var p, out var r); b.Colocar(p, r); }
            Cambiar(EstadoAscendido.Aparicion);
        }

        private void Update()
        {
            ActualizarBrillo();
            if (Estado == EstadoAscendido.Morir) { ActualizarMuerte(); return; }
            if (Juego.EntradaBloqueada) return;
            float t = Time.time - _desde;

            switch (Estado)
            {
                case EstadoAscendido.Aparicion:
                    // Emerge del foso; los brazos ya lo acompañan.
                    _agente.baseOffset = _alturaBase - ProfundidadAparicion * (1f - Suave(t / DuracionAparicion));
                    ReposarBrazos();
                    if (t >= DuracionAparicion)
                    {
                        _agente.baseOffset = _alturaBase;
                        if (_colisionador != null) _colisionador.enabled = true;
                        Cambiar(EstadoAscendido.AdquirirObjetivo);
                    }
                    break;

                case EstadoAscendido.AdquirirObjetivo:
                    ReposarBrazos();
                    if (_jugador != null && !JugadorMuerto()) Cambiar(EstadoAscendido.Posicionarse);
                    break;

                case EstadoAscendido.Posicionarse:
                    ReposarBrazos();
                    Mirar(_jugador.position);
                    float d = DistanciaPlana(_jugador.position);
                    if (d > DistanciaCombate && _agente.isOnNavMesh) { _agente.isStopped = false; _agente.SetDestination(_jugador.position); }
                    else if (_agente.isOnNavMesh) _agente.isStopped = true;
                    if (t >= PausaEntreAtaques && (d <= DistanciaCombate + 1f || t >= TiempoPosicionarse || HayAtaque(d)))
                        Cambiar(EstadoAscendido.SeleccionarAtaque);
                    break;

                case EstadoAscendido.SeleccionarAtaque:
                    Detener();
                    if (Elegir(DistanciaPlana(_jugador.position), out var ataque))
                    {
                        AtaqueActual = ataque;
                        EmpezarPreparacion();
                        Cambiar(EstadoAscendido.PrepararAtaque);
                    }
                    else Cambiar(EstadoAscendido.Posicionarse);
                    break;

                case EstadoAscendido.PrepararAtaque:
                    Preparar(t);
                    if (t >= Datos(AtaqueActual).Preparacion) { EmpezarEjecucion(); Cambiar(EstadoAscendido.EjecutarAtaque); }
                    break;

                case EstadoAscendido.EjecutarAtaque:
                    Ejecutar(t);
                    if (t >= Datos(AtaqueActual).Ejecucion)
                    {
                        _recargaHasta[(int)AtaqueActual] = Time.time + Datos(AtaqueActual).Recarga;
                        OcultarSenales();
                        GuardarPoses();
                        Cambiar(EstadoAscendido.Recuperarse);
                    }
                    break;

                case EstadoAscendido.Recuperarse:
                    Recuperar(t);
                    if (t >= Datos(AtaqueActual).Recuperacion) Cambiar(JugadorMuerto() ? EstadoAscendido.AdquirirObjetivo : EstadoAscendido.Posicionarse);
                    break;
            }
        }

        // ---------- Selección ----------
        private DatosAtaqueAscendido Datos(AtaqueAscendido a) =>
            a == AtaqueAscendido.GolpeDirigido ? GolpeDirigido : a == AtaqueAscendido.Barrido ? Barrido : ImpactoConvergente;

        private bool Disponible(AtaqueAscendido a, float distancia)
        {
            var d = Datos(a);
            return Time.time >= _recargaHasta[(int)a] && distancia >= d.Distancia.x && distancia <= d.Distancia.y;
        }

        private bool HayAtaque(float distancia)
        {
            for (int i = 0; i < 3; i++) if (Disponible((AtaqueAscendido)i, distancia)) return true;
            return false;
        }

        private bool Elegir(float distancia, out AtaqueAscendido ataque)
        {
            float total = 0f;
            for (int i = 0; i < 3; i++) if (Disponible((AtaqueAscendido)i, distancia)) total += Datos((AtaqueAscendido)i).Peso;
            ataque = AtaqueAscendido.GolpeDirigido;
            if (total <= 0f) return false;
            float r = UnityEngine.Random.value * total;
            for (int i = 0; i < 3; i++)
            {
                var a = (AtaqueAscendido)i;
                if (!Disponible(a, distancia)) continue;
                r -= Datos(a).Peso;
                if (r <= 0f) { ataque = a; return true; }
            }
            ataque = AtaqueAscendido.ImpactoConvergente;
            return Disponible(ataque, distancia);
        }

        // ---------- Preparación (señal previa) ----------
        private void EmpezarPreparacion()
        {
            GuardarPoses();
            Vector3 objetivo = Plano(_jugador.position);
            switch (AtaqueActual)
            {
                case AtaqueAscendido.GolpeDirigido:
                {
                    // El brazo del lado del soldado; la posición marcada no sigue al soldado durante la señal.
                    _brazo = BrazoMasCercano(objetivo);
                    Vector3 dir = (objetivo - Plano(transform.position)); dir.y = 0f;
                    if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
                    dir.Normalize();
                    float largo = Mathf.Min(AlcanceGolpe, DistanciaPlana(objetivo) + 1.5f);
                    _destino = Plano(transform.position) + dir * largo + Vector3.up * 1.1f;
                    break;
                }
                case AtaqueAscendido.Barrido:
                {
                    // Empieza en el costado del brazo y recorre el arco hacia el otro lado, pasando por delante.
                    _brazo = UnityEngine.Random.value < 0.5f ? 0 : 1;
                    bool derecha = EsDerecho(_brazo);
                    _anguloInicio = derecha ? ArcoBarrido * 0.5f : -ArcoBarrido * 0.5f;
                    _anguloFin = -_anguloInicio;
                    break;
                }
                case AtaqueAscendido.ImpactoConvergente:
                    _zona = objetivo;
                    break;
            }
        }

        private void Preparar(float t)
        {
            var datos = Datos(AtaqueActual);
            float k = Mathf.Clamp01(t / datos.Preparacion);
            switch (AtaqueActual)
            {
                case AtaqueAscendido.GolpeDirigido:
                {
                    Mirar(_destino);
                    ReposarBrazos(_brazo);
                    var b = Brazos[_brazo];
                    Vector3 dir = Plano(_destino - transform.position).normalized;
                    // Retrocede detrás del hombro y apunta al destino.
                    b.PoseReposo(out var reposo, out _);
                    Vector3 atras = reposo - dir * 0.9f + Vector3.up * 0.5f;
                    b.Colocar(Vector3.Lerp(_poseInicio[_brazo], atras, Suave(k)),
                              Quaternion.Slerp(_rotInicio[_brazo], Quaternion.LookRotation(_destino - atras), Suave(k)));
                    _origen = b.transform.position;
                    MostrarLinea(Plano(b.transform.position), Plano(_destino), k);
                    break;
                }
                case AtaqueAscendido.Barrido:
                {
                    Mirar(_jugador.position);
                    ReposarBrazos(_brazo);
                    PoseBarrido(_anguloInicio, out var p, out var r);
                    var b = Brazos[_brazo];
                    b.Colocar(Vector3.Lerp(_poseInicio[_brazo], p, Suave(k)), Quaternion.Slerp(_rotInicio[_brazo], r, Suave(k)));
                    MostrarArco(k);
                    break;
                }
                case AtaqueAscendido.ImpactoConvergente:
                {
                    Mirar(_zona);
                    // Los brazos se separan y suben sobre la zona.
                    for (int i = 0; i < Brazos.Length; i++)
                    {
                        if (Brazos[i] == null) continue;
                        PoseImpacto(i, false, out var p, out var r);
                        Brazos[i].Colocar(Vector3.Lerp(_poseInicio[i], p, Suave(k)), Quaternion.Slerp(_rotInicio[i], r, Suave(k)));
                    }
                    MostrarZona(k);
                    break;
                }
            }
        }

        // ---------- Ejecución ----------
        private void EmpezarEjecucion()
        {
            _golpeAplicado = false;
            GuardarPoses();
            if (AtaqueActual == AtaqueAscendido.GolpeDirigido) _puntaAnterior = Brazos[_brazo].Punta;
            if (AtaqueActual == AtaqueAscendido.Barrido) _anguloAnterior = _anguloInicio;
        }

        private void Ejecutar(float t)
        {
            var datos = Datos(AtaqueActual);
            float k = Mathf.Clamp01(t / datos.Ejecucion);
            switch (AtaqueActual)
            {
                case AtaqueAscendido.GolpeDirigido:
                {
                    ReposarBrazos(_brazo);
                    var b = Brazos[_brazo];
                    Vector3 dir = (_destino - _origen).normalized;
                    Vector3 fin = _destino - dir * b.Largo;
                    b.Colocar(Vector3.Lerp(_origen, fin, k * k), Quaternion.LookRotation(dir));
                    // La punta barre el tramo recorrido en este fotograma.
                    Vector3 punta = b.Punta;
                    if (!_golpeAplicado && DistanciaASegmento(Plano(_jugador.position), Plano(_puntaAnterior), Plano(punta)) <= AnchoGolpe)
                        Golpear(datos.Dano);
                    _puntaAnterior = punta;
                    MostrarLinea(Plano(_origen), Plano(_destino), 1f);
                    break;
                }
                case AtaqueAscendido.Barrido:
                {
                    ReposarBrazos(_brazo);
                    float angulo = Mathf.Lerp(_anguloInicio, _anguloFin, Suave(k));
                    PoseBarrido(angulo, out var p, out var r);
                    Brazos[_brazo].Colocar(p, r);
                    if (!_golpeAplicado)
                    {
                        Vector3 rel = Plano(_jugador.position - transform.position);
                        float aJugador = Vector3.SignedAngle(Plano(transform.forward), rel, Vector3.up);
                        bool cruzado = (aJugador - _anguloAnterior) * (aJugador - angulo) <= 0f;
                        if (cruzado && rel.magnitude <= RadioBarrido + 0.5f) Golpear(datos.Dano);
                    }
                    _anguloAnterior = angulo;
                    MostrarArco(1f);
                    break;
                }
                case AtaqueAscendido.ImpactoConvergente:
                {
                    for (int i = 0; i < Brazos.Length; i++)
                    {
                        if (Brazos[i] == null) continue;
                        PoseImpacto(i, true, out var p, out var r);
                        Brazos[i].Colocar(Vector3.Lerp(_poseInicio[i], p, k * k), Quaternion.Slerp(_rotInicio[i], r, k));
                    }
                    if (!_golpeAplicado && k >= 1f && DistanciaPlana(_jugador.position, _zona) <= RadioImpacto) Golpear(datos.Dano);
                    MostrarZona(1f);
                    break;
                }
            }
        }

        // ---------- Recuperación ----------
        private void Recuperar(float t)
        {
            var datos = Datos(AtaqueActual);
            // Los brazos se quedan donde golpearon la primera mitad y después vuelven a su sitio.
            float espera = datos.Recuperacion * 0.45f;
            if (t < espera) return;
            ReposarBrazos(-1, 3f);
        }

        // ---------- Poses de los brazos ----------
        private void PoseBarrido(float angulo, out Vector3 posicion, out Quaternion rotacion)
        {
            var b = Brazos[_brazo];
            Vector3 dir = Quaternion.AngleAxis(angulo, Vector3.up) * Plano(transform.forward).normalized;
            float interior = Mathf.Max(0.8f, RadioBarrido - b.Largo);
            posicion = transform.position + dir * interior + Vector3.up * 1.2f;
            rotacion = Quaternion.LookRotation(dir + Vector3.down * 0.15f);
        }

        // Preparación: separados y altos alrededor de la zona. Golpe: las puntas se juntan en el centro.
        private void PoseImpacto(int i, bool golpe, out Vector3 posicion, out Quaternion rotacion)
        {
            float a = 45f + 90f * i;
            Vector3 lado = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward;
            var b = Brazos[i];
            Vector3 objetivo = _zona + lado * 0.35f + Vector3.up * 0.2f;
            Vector3 baseArriba = _zona + lado * (RadioImpacto + 0.8f) + Vector3.up * 3.6f;
            if (!golpe)
            {
                posicion = baseArriba;
                rotacion = Quaternion.LookRotation(_zona + Vector3.up * 0.5f - baseArriba);
                return;
            }
            Vector3 dir = (objetivo - baseArriba).normalized;
            posicion = objetivo - dir * b.Largo;
            rotacion = Quaternion.LookRotation(dir);
        }

        private void ReposarBrazos(int excepto = -1, float rapidez = 6f)
        {
            for (int i = 0; i < Brazos.Length; i++)
                if (i != excepto && Brazos[i] != null) Brazos[i].Reposar(rapidez);
        }

        private void GuardarPoses()
        {
            for (int i = 0; i < Brazos.Length; i++)
                if (Brazos[i] != null) { _poseInicio[i] = Brazos[i].transform.position; _rotInicio[i] = Brazos[i].transform.rotation; }
        }

        private int BrazoMasCercano(Vector3 punto)
        {
            int mejor = 0; float min = float.PositiveInfinity;
            for (int i = 0; i < Brazos.Length; i++)
            {
                if (Brazos[i] == null) continue;
                float d = (Plano(Brazos[i].transform.position) - punto).sqrMagnitude;
                if (d < min) { min = d; mejor = i; }
            }
            return mejor;
        }

        // Brazos 0 y 2 a la derecha, 1 y 3 a la izquierda (según su anclaje).
        private bool EsDerecho(int i) =>
            Brazos[i] != null && Brazos[i].Ancla != null && transform.InverseTransformPoint(Brazos[i].Ancla.position).x > 0f;

        // ---------- Daño al soldado ----------
        private void Golpear(float dano)
        {
            _golpeAplicado = true;
            if (_vidaJugador != null && !_vidaJugador.IsDead) _vidaJugador.TakeDamage(dano);
        }

        private bool JugadorMuerto() => _vidaJugador == null || _vidaJugador.IsDead;

        // ---------- Muerte: absorción por el halo ----------
        private void Morir()
        {
            if (Estado == EstadoAscendido.Morir) return;
            OcultarSenales();
            Detener();
            if (_colisionador != null) _colisionador.enabled = false;
            GuardarPoses();
            Cambiar(EstadoAscendido.Morir);
        }

        private bool _derrotaAvisada;
        private void ActualizarMuerte()
        {
            float t = Time.time - _desde;
            Vector3 centro = Halo != null ? Halo.position : transform.position + Vector3.up * 2.5f;

            // 1. Los brazos son arrastrados hacia el halo.
            float kb = Mathf.Clamp01(t / DuracionArrastreBrazos);
            for (int i = 0; i < Brazos.Length; i++)
            {
                if (Brazos[i] == null) continue;
                Brazos[i].Colocar(Vector3.Lerp(_poseInicio[i], centro - Brazos[i].transform.forward * Brazos[i].Largo * 0.5f * (1f - kb), kb * kb),
                                  Brazos[i].transform.rotation);
                Brazos[i].Encoger(kb * kb);
            }

            // 2. El cuerpo se contrae dentro del halo mientras el resplandor sube.
            float kc = Mathf.Clamp01((t - DuracionArrastreBrazos) / DuracionContraccion);
            if (Cuerpo != null && kc > 0f)
            {
                Cuerpo.localScale = Vector3.one * Mathf.Lerp(1f, 0f, kc * kc);
                Cuerpo.position = Vector3.Lerp(transform.position, centro, kc);
            }
            if (LuzHalo != null) LuzHalo.intensity = _intensidadHalo * (1f + 4f * kc);

            // 3. El resplandor se corta de golpe y el halo se apaga.
            float ka = Mathf.Clamp01((t - DuracionArrastreBrazos - DuracionContraccion) / DuracionApagado);
            if (ka > 0f)
            {
                if (LuzHalo != null) LuzHalo.enabled = false;
                if (Halo != null) Halo.localScale = Vector3.one * (1f - ka);
            }
            if (ka >= 1f && !_derrotaAvisada)
            {
                _derrotaAvisada = true;
                if (Halo != null) Halo.gameObject.SetActive(false);
                Derrotado?.Invoke(this);
            }
        }

        // ---------- Señales en el suelo ----------
        private LineRenderer CrearLinea(string nombre, bool cerrada)
        {
            var go = new GameObject(nombre);
            go.transform.SetParent(transform, false);
            var l = go.AddComponent<LineRenderer>();
            l.useWorldSpace = true;
            l.loop = cerrada;
            l.material = MaterialSenal;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            l.receiveShadows = false;
            l.numCapVertices = 2;
            l.alignment = LineAlignment.TransformZ;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);     // plana sobre el suelo
            l.enabled = false;
            return l;
        }

        private void Pintar(LineRenderer l, float ancho, float alfa)
        {
            l.enabled = true;
            l.widthMultiplier = ancho;
            var c = ColorSenal; c.a *= alfa;
            l.startColor = l.endColor = c;
        }

        private const float AlturaSenal = 0.06f;

        private void MostrarLinea(Vector3 desde, Vector3 hasta, float k)
        {
            Pintar(_linea, Mathf.Lerp(0.15f, AnchoGolpe * 2f, k), Mathf.Lerp(0.35f, 0.85f, k));
            _linea.positionCount = 2;
            _linea.SetPosition(0, desde + Vector3.up * AlturaSenal);
            _linea.SetPosition(1, hasta + Vector3.up * AlturaSenal);
        }

        private void MostrarArco(float k)
        {
            const int n = 32;
            Pintar(_linea, Mathf.Lerp(0.1f, 0.35f, k), Mathf.Lerp(0.35f, 0.85f, k));
            _linea.positionCount = n + 1;
            Vector3 frente = Plano(transform.forward).normalized;
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(_anguloInicio, _anguloFin, i / (float)n);
                Vector3 p = Plano(transform.position) + Quaternion.AngleAxis(a, Vector3.up) * frente * RadioBarrido;
                _linea.SetPosition(i, p + Vector3.up * AlturaSenal);
            }
        }

        // Contorno de la zona y un círculo interior que crece hasta el borde: cuando lo toca, golpean.
        private void MostrarZona(float k)
        {
            Circulo(_circulo, RadioImpacto, 0.12f, 0.9f);
            Circulo(_relleno, Mathf.Max(0.05f, RadioImpacto * k), 0.3f, 0.5f);
        }

        private void Circulo(LineRenderer l, float radio, float ancho, float alfa)
        {
            const int n = 40;
            Pintar(l, ancho, alfa);
            l.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                l.SetPosition(i, _zona + new Vector3(Mathf.Cos(a) * radio, AlturaSenal, Mathf.Sin(a) * radio));
            }
        }

        private void OcultarSenales()
        {
            if (_linea) _linea.enabled = false;
            if (_circulo) _circulo.enabled = false;
            if (_relleno) _relleno.enabled = false;
        }

        // ---------- Aspecto ----------
        private void ActualizarBrillo()
        {
            bool flash = Time.time < _flashHasta;
            bool debil = Health != null && Health.Iluminada && !Muerto;
            float pulso = debil ? 1.6f + 0.8f * Mathf.Sin(Time.time * 10f * Mathf.PI) : 1f;
            foreach (var r in RenderersBrillo)
            {
                if (r == null) continue;
                _bloque.Clear();
                _bloque.SetColor(EmisionId, Brillo * pulso);
                r.SetPropertyBlock(_bloque);
            }
            foreach (var r in FlashRenderers)
            {
                if (r == null) continue;
                _bloque.Clear();
                if (flash) _bloque.SetColor(BaseColorId, Color.white);
                r.SetPropertyBlock(_bloque);
            }
        }

        // ---------- Utilidades ----------
        private void Cambiar(EstadoAscendido nuevo)
        {
            Estado = nuevo;
            _desde = Time.time;
            if (nuevo == EstadoAscendido.Aparicion && _colisionador != null) _colisionador.enabled = false;
            CambioEstado?.Invoke(nuevo);
        }

        private void Detener()
        {
            if (_agente != null && _agente.enabled && _agente.isOnNavMesh) { _agente.isStopped = true; _agente.ResetPath(); }
        }

        private void Mirar(Vector3 punto)
        {
            Vector3 dir = Plano(punto - transform.position);
            if (dir.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), Giro * Time.deltaTime);
        }

        private float DistanciaPlana(Vector3 punto) => DistanciaPlana(punto, transform.position);
        private static float DistanciaPlana(Vector3 a, Vector3 b) => Plano(a - b).magnitude;
        private static Vector3 Plano(Vector3 v) => new Vector3(v.x, 0f, v.z);
        private static float Suave(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        private static float DistanciaASegmento(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float l = ab.sqrMagnitude;
            if (l < 1e-6f) return (p - a).magnitude;
            float k = Mathf.Clamp01(Vector3.Dot(p - a, ab) / l);
            return (p - (a + ab * k)).magnitude;
        }
    }
}
