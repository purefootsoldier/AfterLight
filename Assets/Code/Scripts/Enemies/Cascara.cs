using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace AfterLight
{
    // Estados de IA de la Cáscara (GDD: Contenido > Enemigos y NPC > Cáscara > Estados de IA).
    public enum EstadoCascara { AdquirirObjetivo, Perseguir, PrepararAtaque, Atacar, Recuperarse, Buscar, Morir }

    // Cáscara: enemigo básico de persecución. Detecta al jugador, lo persigue por el NavMesh y, al entrar en alcance,
    // prepara un golpe cuerpo a cuerpo con una preparación visible (la animación de preparar), golpea y queda expuesto mientras se
    // recupera. Si pierde al jugador de vista va a la última posición conocida y, si no lo encuentra, vuelve a esperar.
    // Recibir un disparo le revela al jugador. Con pausa, fin de partida o carga no hace nada (Juego.EntradaBloqueada).
    // El spawner puede mandarla contra un generador operativo (AtacarGenerador): va a por él sin necesidad de verlo y lo
    // golpea hasta destruirlo; si el soldado la hiere o el generador deja de estar operativo, pasa a por el soldado.
    // Los valores son propuestas: el GDD los deja «por definir».
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    public class Cascara : MonoBehaviour
    {
        [Header("Movimiento")]
        [Tooltip("Propuesta: m/s. Entre la caminata (1.4) y la carrera (5) del soldado: corriendo se le saca distancia")]
        public float Speed = 3.2f;
        [Tooltip("Grados por segundo al girar hacia el jugador mientras prepara el golpe")]
        public float TurnSpeed = 540f;

        [Header("Detección")]
        [Tooltip("Propuesta: metros a los que ve al jugador (con línea de visión)")]
        public float DetectionRange = 14f;
        [Tooltip("Propuesta: metros a los que lo nota aunque haya algo en medio")]
        public float HearingRange = 4f;
        [Tooltip("Ya persiguiendo, lo sigue viendo hasta esta distancia")]
        public float LoseRange = 20f;
        [Tooltip("Segundos sin verlo antes de pasar a Buscar")]
        public float LoseTargetTime = 2.5f;
        [Tooltip("Segundos que espera en la última posición conocida antes de rendirse")]
        public float SearchTime = 4f;
        [Tooltip("Altura de los ojos para la línea de visión")]
        public float EyeHeight = 1.5f;
        [Tooltip("Sabe más o menos dónde está el jugador aunque no lo vea: en vez de quedarse esperando va a buscarlo a su " +
                 "posición actual. Lo activa el spawner (las Cáscaras de la horda vienen a por él)")]
        public bool Acechar;

        [Header("Ataque")]
        [Tooltip("Propuesta: distancia (m) a la que empieza a preparar el golpe")]
        public float AttackRange = 1.5f;
        [Tooltip("Distancia (m) a la que el golpe conecta al soltarse: alejarse durante la preparación lo esquiva")]
        public float HitRange = 1.9f;
        [Tooltip("Ángulo (grados) delante de la Cáscara en el que el golpe conecta")]
        [Range(0f, 180f)] public float HitAngle = 70f;
        [Tooltip("Propuesta: daño por golpe. Bajo, peligroso si alcanzan varias")]
        public float Damage = 10f;
        [Tooltip("Propuesta: segundos de preparación (la señal)")]
        public float PrepareTime = 0.6f;
        [Tooltip("Segundos que dura el golpe")]
        public float StrikeTime = 0.2f;
        [Tooltip("Propuesta: segundos expuesta tras golpear")]
        public float RecoveryTime = 0.9f;

        [Header("Recompensa")]
        [Tooltip("Cristales que suelta al morir (GDD: 1 por Cáscara)")]
        public int Cristales = 1;

        [Header("Muerte")]
        [Tooltip("Segundos que queda el cuerpo antes de desaparecer")]
        public float CorpseTime = 3f;

        [Header("Señales")]
        [Tooltip("Luz que anuncia el golpe: crece durante la preparación y destella al golpear")]
        public Light TelegraphLight;
        public float TelegraphIntensity = 6f;
        [Tooltip("Destello blanco al recibir daño. Vacío = todos los renderers hijos")]
        public Renderer[] FlashRenderers;
        public Color FlashColor = Color.white;
        public float FlashTime = 0.08f;
        [Tooltip("Mientras la linterna la debilita, su emisión (ojos, cristales) late con este color HDR. GDD: Dirección " +
                 "de Arte, regla 7: la debilidad por la linterna debe producir una respuesta visible")]
        [ColorUsage(false, true)] public Color DebilitadaEmision = new Color(9f, 8.5f, 10f);
        [Tooltip("Latidos por segundo del brillo de la debilidad")]
        public float DebilitadaPulso = 5f;

        [Header("Sonido")]
        [Tooltip("Al recibir un disparo (y al morir)")] public GrupoSonido SonidoDano = new GrupoSonido();
        [Tooltip("Gruñidos: al preparar el golpe y de vez en cuando mientras persigue o busca")]
        public GrupoSonido SonidoVoz = new GrupoSonido();
        [Tooltip("Segundos entre gruñidos mientras persigue (mínimo y máximo)")] public Vector2 IntervaloVoz = new Vector2(4f, 9f);
        [Tooltip("Arrastre al caminar, en bucle: sube con la velocidad (GDD: indica que un Vimer se acerca)")]
        public GrupoSonido SonidoPasos = new GrupoSonido();
        [Tooltip("Metros a los que deja de oírse")] public float DistanciaSonido = 18f;

        [Header("Animación (opcional)")]
        [Tooltip("Parámetros que se usan si existen: Speed (float), Preparar, Atacar, Golpeado, Morir (triggers)")]
        public Animator Animator;

        // Se avisa una sola vez por muerte: cristales y racha se engancharán aquí.
        public static event Action<Cascara> Eliminada;
        public event Action<EstadoCascara> CambioEstado;

        public EstadoCascara Estado { get; private set; } = EstadoCascara.AdquirirObjetivo;
        public Transform Objetivo { get; private set; }
        public Generador ObjetivoGenerador { get; private set; }
        public Health Health { get; private set; }

        private NavMeshAgent _agent;
        private Transform _jugador;
        private IDamageable _objetivoDanable;
        private Health _objetivoVida;
        private float _estadoInicio;
        private float _ultimaVezVisto = float.NegativeInfinity;
        private Vector3 _ultimaPosicion;
        private float _llegadaBusqueda = -1f;
        private float _siguienteRuta;
        private float _flashHasta = -1f;
        private bool _bloqueActivo;
        private MaterialPropertyBlock _block;
        private readonly HashSet<int> _parametros = new HashSet<int>();
        private AudioSource _fuente, _fuentePasos;
        private float _siguienteVoz;
        // Con una horda, los gruñidos de todas se reparten: nunca dos casi a la vez.
        private static float _ultimaVozGlobal = float.NegativeInfinity;

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int PrepararId = Animator.StringToHash("Preparar");
        private static readonly int AtacarId = Animator.StringToHash("Atacar");
        private static readonly int GolpeadoId = Animator.StringToHash("Golpeado");
        private static readonly int MorirId = Animator.StringToHash("Morir");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly RaycastHit[] Impactos = new RaycastHit[16];

        private float EnEstado => Time.time - _estadoInicio;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            Health = GetComponent<Health>();
            _agent.speed = Speed;
            _agent.stoppingDistance = AttackRange * 0.8f;
            if (Animator == null) Animator = GetComponentInChildren<Animator>();
            if (Animator != null)
                foreach (var p in Animator.parameters) _parametros.Add(p.nameHash);
            if (FlashRenderers == null || FlashRenderers.Length == 0) FlashRenderers = GetComponentsInChildren<Renderer>();
            _block = new MaterialPropertyBlock();
            if (TelegraphLight != null) TelegraphLight.enabled = false;
            PrepararSonido();

            Health.Damaged += AlRecibirDano;
            Health.Died += Morir;
        }

        private void Start()
        {
            if (_jugador == null)
            {
                var jugador = FindAnyObjectByType<PlayerController>();
                if (jugador != null) _jugador = jugador.transform;
            }
            if (Objetivo == null && _jugador != null) AsignarObjetivo(_jugador);
            _estadoInicio = Time.time;
        }

        // El spawner (o un futuro director) puede dar el objetivo; también podrá ser un generador.
        public void AsignarObjetivo(Transform objetivo)
        {
            if (objetivo != null && objetivo.GetComponentInParent<PlayerController>() != null) _jugador = objetivo;
            Objetivo = objetivo;
            _objetivoDanable = objetivo != null ? objetivo.GetComponentInParent<IDamageable>() : null;
            _objetivoVida = objetivo != null ? objetivo.GetComponentInParent<Health>() : null;
        }

        // La manda contra un generador operativo; con null (o si no está operativo) vuelve a por el soldado.
        public void AtacarGenerador(Generador generador)
        {
            if (generador == null || !generador.Operativo) { VolverAlJugador(); return; }
            ObjetivoGenerador = generador;
            Objetivo = generador.transform;
            _objetivoDanable = null; _objetivoVida = null;
            _agent.stoppingDistance = 0.2f;      // el punto de acceso ya está pegado al generador
            if (Estado == EstadoCascara.AdquirirObjetivo || Estado == EstadoCascara.Buscar) Cambiar(EstadoCascara.Perseguir);
        }

        protected void VolverAlJugador()
        {
            ObjetivoGenerador = null;
            _agent.stoppingDistance = AttackRange * 0.8f;
            AsignarObjetivo(_jugador);
        }

        // Le dice dónde buscar (un ruido, un generador atacado, el director): va hasta ahí y retoma la persecución si lo ve.
        public void Alertar(Vector3 posicion)
        {
            if (Estado == EstadoCascara.Morir) return;
            _ultimaPosicion = posicion;
            if (Estado == EstadoCascara.AdquirirObjetivo || Estado == EstadoCascara.Buscar) Cambiar(EstadoCascara.Buscar);
        }

        private void Update()
        {
            ActualizarFlash();
            ActualizarSonido();
            if (Estado == EstadoCascara.Morir)
            {
                ActualizarCaida();
                return;
            }
            if (Juego.EntradaBloqueada) return;
            DecidirObjetivo();
            if (MovimientoPropio) return;          // la Quimera esquivando: su movimiento manda este fotograma

            bool visible = Ve();
            if (visible)
            {
                _ultimaVezVisto = Time.time;
                _ultimaPosicion = Destino();
            }

            switch (Estado)
            {
                case EstadoCascara.AdquirirObjetivo:
                    if (visible) Cambiar(EstadoCascara.Perseguir);
                    else if (Acechar && ObjetivoValido()) Alertar(Destino());
                    break;

                case EstadoCascara.Perseguir:
                    if (!ObjetivoValido()) { Cambiar(EstadoCascara.AdquirirObjetivo); break; }
                    if (Time.time - _ultimaVezVisto > LoseTargetTime) { Cambiar(EstadoCascara.Buscar); break; }
                    if (visible && DistanciaPlana(PuntoObjetivo()) <= AttackRange) { Cambiar(EstadoCascara.PrepararAtaque); break; }
                    if (Time.time >= _siguienteRuta)
                    {
                        _siguienteRuta = Time.time + 0.2f;
                        Ir(visible ? Destino() : _ultimaPosicion);
                    }
                    break;

                case EstadoCascara.PrepararAtaque:
                    Encarar(Objetivo != null ? PuntoObjetivo() : _ultimaPosicion);
                    if (TelegraphLight != null) TelegraphLight.intensity = TelegraphIntensity * Mathf.Clamp01(EnEstado / PrepareTime);
                    if (EnEstado >= PrepareTime) Cambiar(EstadoCascara.Atacar);
                    break;

                case EstadoCascara.Atacar:
                    if (EnEstado >= StrikeTime) Cambiar(EstadoCascara.Recuperarse);
                    break;

                case EstadoCascara.Recuperarse:
                    if (EnEstado < RecoveryTime) break;
                    if (!ObjetivoValido()) Cambiar(EstadoCascara.AdquirirObjetivo);
                    else if (visible && DistanciaPlana(PuntoObjetivo()) <= AttackRange) Cambiar(EstadoCascara.PrepararAtaque);
                    else Cambiar(visible ? EstadoCascara.Perseguir : EstadoCascara.Buscar);
                    break;

                case EstadoCascara.Buscar:
                    if (visible) { Cambiar(EstadoCascara.Perseguir); break; }
                    if (_llegadaBusqueda < 0f)
                    {
                        if (!_agent.pathPending && _agent.remainingDistance <= _agent.stoppingDistance + 0.1f) _llegadaBusqueda = Time.time;
                    }
                    else if (Time.time - _llegadaBusqueda >= SearchTime) Cambiar(EstadoCascara.AdquirirObjetivo);
                    // Acechando no espera: en cuanto llega va a donde está ahora el jugador.
                    if (Acechar && ObjetivoValido() && (_llegadaBusqueda >= 0f || Estado == EstadoCascara.AdquirirObjetivo))
                        Alertar(Destino());
                    break;
            }

            Parametro(SpeedId, _agent.velocity.magnitude);
        }

        // Elige a quién va cada fotograma, antes de la máquina de estados. La Cáscara deja un generador que ya no está
        // operativo y vuelve a por el soldado; la Quimera lo sobrescribe (prioriza los generadores).
        protected virtual void DecidirObjetivo()
        {
            if (ObjetivoGenerador != null && !ObjetivoGenerador.Operativo && Estado != EstadoCascara.Atacar)
            {
                VolverAlJugador();
                if (Acechar && _jugador != null) Alertar(_jugador.position);
            }
        }

        // Si al recibir un disparo mientras ataca un generador lo deja para ir a por el soldado.
        protected virtual bool DejaGeneradorAlSerHerida => true;

        // Mientras una subclase mueve al enemigo por su cuenta (la evasión de la Quimera), la máquina de estados espera.
        protected virtual bool MovimientoPropio => false;
        protected NavMeshAgent Agente => _agent;

        protected Transform Jugador => _jugador;

        // Preparando, golpeando o recuperándose: no cambia de objetivo a medias.
        protected bool EnAtaque => Estado == EstadoCascara.PrepararAtaque || Estado == EstadoCascara.Atacar ||
                                   Estado == EstadoCascara.Recuperarse;

        protected void Cambiar(EstadoCascara nuevo)
        {
            if (Estado == EstadoCascara.Morir) return;
            Estado = nuevo;
            _estadoInicio = Time.time;

            bool quieto = nuevo != EstadoCascara.Perseguir && nuevo != EstadoCascara.Buscar;
            if (_agent.isOnNavMesh)
            {
                _agent.isStopped = quieto;
                if (quieto) { _agent.ResetPath(); _agent.velocity = Vector3.zero; }
            }
            _agent.updateRotation = !quieto;
            if (TelegraphLight != null) TelegraphLight.enabled = nuevo == EstadoCascara.PrepararAtaque || nuevo == EstadoCascara.Atacar;

            switch (nuevo)
            {
                case EstadoCascara.Perseguir:
                    _siguienteRuta = 0f;
                    break;
                case EstadoCascara.PrepararAtaque:
                    if (TelegraphLight != null) TelegraphLight.intensity = 0f;
                    Disparador(PrepararId);
                    Rugir();
                    break;
                case EstadoCascara.Atacar:
                    if (TelegraphLight != null) TelegraphLight.intensity = TelegraphIntensity * 1.5f;
                    Disparador(AtacarId);
                    Golpear();
                    break;
                case EstadoCascara.Buscar:
                    _llegadaBusqueda = -1f;
                    Ir(_ultimaPosicion);
                    break;
            }
            CambioEstado?.Invoke(nuevo);
        }

        // El golpe conecta solo si el jugador sigue cerca y delante al soltarse: la preparación es su ventana para esquivar.
        private void Golpear()
        {
            if (ObjetivoGenerador != null)
            {
                if (!ObjetivoGenerador.Operativo) return;
                Vector3 punto = ObjetivoGenerador.PuntoMasCercano(transform.position);
                Vector3 h = punto - transform.position; h.y = 0f;
                if (h.magnitude > HitRange) return;
                if (h.sqrMagnitude > 1e-4f && Vector3.Angle(transform.forward, h) > HitAngle * 0.5f) return;
                ObjetivoGenerador.RecibirDano(Damage);
                return;
            }
            if (!ObjetivoValido() || _objetivoDanable == null) return;
            Vector3 hacia = Objetivo.position - transform.position;
            hacia.y = 0f;
            if (hacia.magnitude > HitRange) return;
            if (hacia.sqrMagnitude > 1e-4f && Vector3.Angle(transform.forward, hacia) > HitAngle * 0.5f) return;
            if (!LineaDeVision()) return;
            _objetivoDanable.TakeDamage(Damage);
        }

        private void AlRecibirDano(float dano, float restante)
        {
            if (dano <= 0f || Health.IsDead) return;
            _flashHasta = Time.time + FlashTime;
            Disparador(GolpeadoId);
            Sonido.Reproducir(_fuente, SonidoDano);
            // Herida mientras ataca un generador: deja el generador y va a por el soldado.
            if (ObjetivoGenerador != null && DejaGeneradorAlSerHerida) VolverAlJugador();
            // Un disparo le revela dónde está el jugador.
            if (ObjetivoValido())
            {
                _ultimaVezVisto = Time.time;
                _ultimaPosicion = Objetivo.position;
                if (Estado == EstadoCascara.AdquirirObjetivo || Estado == EstadoCascara.Buscar) Cambiar(EstadoCascara.Perseguir);
            }
        }

        private void Morir()
        {
            Cambiar(EstadoCascara.Morir);
            if (_agent.isOnNavMesh) _agent.isStopped = true;
            _agent.enabled = false;
            // Sin colisión: las balas y el jugador pasan a través del cuerpo.
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (TelegraphLight != null) TelegraphLight.enabled = false;
            Disparador(MorirId);
            Eliminada?.Invoke(this);
            Destroy(gameObject, CorpseTime);
        }

        // Sin animación de muerte, el cuerpo provisional cae hacia atrás.
        private void ActualizarCaida()
        {
            if (Animator != null && _parametros.Contains(MorirId)) return;
            float t = Mathf.Clamp01(EnEstado / 0.4f);
            Vector3 e = transform.eulerAngles;
            transform.rotation = Quaternion.Euler(Mathf.LerpAngle(0f, -85f, t * t), e.y, 0f);
        }

        // ---------- Sonido ----------
        private void PrepararSonido()
        {
            _fuente = Sonido.CrearFuente3D(gameObject, DistanciaSonido);
            _siguienteVoz = Time.time + UnityEngine.Random.Range(IntervaloVoz.x, IntervaloVoz.y);
            var pasos = SonidoPasos.Elegir();
            if (pasos == null) return;
            _fuentePasos = Sonido.CrearFuente3D(gameObject, DistanciaSonido);
            _fuentePasos.clip = pasos;
            _fuentePasos.loop = true;
            _fuentePasos.volume = 0f;
            _fuentePasos.pitch = 1f + UnityEngine.Random.Range(-SonidoPasos.VariacionTono, SonidoPasos.VariacionTono);
            _fuentePasos.Play();
            _fuentePasos.time = UnityEngine.Random.Range(0f, pasos.length);     // varias Cáscaras no arrastran al compás
        }

        private void ActualizarSonido()
        {
            bool viva = Estado != EstadoCascara.Morir;
            if (_fuentePasos != null)
            {
                float objetivo = viva && _agent.enabled ? Mathf.Clamp01(_agent.velocity.magnitude / Mathf.Max(Speed, 0.1f)) : 0f;
                objetivo *= SonidoPasos.Volumen * Configuracion.Efectos;
                _fuentePasos.volume = Mathf.MoveTowards(_fuentePasos.volume, objetivo, Time.deltaTime * 3f);
            }
            if (!viva || Juego.EntradaBloqueada) return;
            bool activa = Estado == EstadoCascara.Perseguir || Estado == EstadoCascara.Buscar;
            if (activa && Time.time >= _siguienteVoz) Rugir();
        }

        private void Rugir()
        {
            _siguienteVoz = Time.time + UnityEngine.Random.Range(IntervaloVoz.x, IntervaloVoz.y);
            if (Time.time - _ultimaVozGlobal < 1.2f) return;
            _ultimaVozGlobal = Time.time;
            Sonido.Reproducir(_fuente, SonidoVoz);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ReiniciarVoz() => _ultimaVozGlobal = float.NegativeInfinity;

        // ---------- Percepción ----------
        private bool ObjetivoValido() => ObjetivoGenerador != null ? ObjetivoGenerador.Operativo
                                          : Objetivo != null && (_objetivoVida == null || !_objetivoVida.IsDead);

        // Dónde golpear: el soldado o el punto del generador más cercano.
        private Vector3 PuntoObjetivo() => ObjetivoGenerador != null ? ObjetivoGenerador.PuntoMasCercano(transform.position) : Objetivo.position;

        // A dónde caminar: el soldado o el punto del NavMesh pegado al generador.
        private Vector3 Destino()
        {
            if (ObjetivoGenerador == null) return Objetivo.position;
            Vector3 p = ObjetivoGenerador.PuntoMasCercano(transform.position);
            return NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas) ? hit.position : p;
        }

        private bool Ve()
        {
            if (!ObjetivoValido()) return false;
            if (ObjetivoGenerador != null) return true;      // sabe dónde está su generador
            float d = DistanciaPlana(Objetivo.position);
            if (d <= HearingRange) return true;
            bool persiguiendo = Estado != EstadoCascara.AdquirirObjetivo && Estado != EstadoCascara.Buscar;
            if (d > (persiguiendo ? LoseRange : DetectionRange)) return false;
            return LineaDeVision();
        }

        // Las otras Cáscaras no tapan la vista: solo paredes y objetos del mapa.
        private bool LineaDeVision()
        {
            Vector3 ojos = transform.position + Vector3.up * EyeHeight;
            Vector3 pecho = Objetivo.position + Vector3.up * 1.2f;
            Vector3 dir = pecho - ojos;
            float dist = dir.magnitude;
            if (dist < 1e-3f) return true;
            int n = Physics.RaycastNonAlloc(ojos, dir / dist, Impactos, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float masCercano = float.PositiveInfinity;
            Transform tapa = null;
            for (int i = 0; i < n; i++)
            {
                var h = Impactos[i];
                if (h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<Cascara>() != null) continue;
                if (h.distance < masCercano) { masCercano = h.distance; tapa = h.collider.transform; }
            }
            return tapa == null || tapa.IsChildOf(Objetivo);
        }

        // ---------- Utilidades ----------
        protected float DistanciaPlana(Vector3 p)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        private void Ir(Vector3 destino)
        {
            if (_agent.isOnNavMesh) _agent.SetDestination(destino);
        }

        private void Encarar(Vector3 punto)
        {
            Vector3 d = punto - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 1e-4f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), TurnSpeed * Time.deltaTime);
        }

        // Destello blanco al recibir daño y, mientras la linterna la debilita, emisión que late (más brillante y fría).
        private void ActualizarFlash()
        {
            bool flash = _flashHasta >= 0f && Time.time < _flashHasta;
            bool debil = Health != null && Health.Iluminada && Estado != EstadoCascara.Morir;
            if (!flash && !debil && !_bloqueActivo) return;
            float pulso = 0.6f + 0.4f * Mathf.Sin(Time.time * DebilitadaPulso * 2f * Mathf.PI);
            foreach (var r in FlashRenderers)
            {
                if (r == null) continue;
                _block.Clear();
                if (flash)
                {
                    _block.SetColor(BaseColorId, FlashColor);
                    _block.SetColor(ColorId, FlashColor);
                }
                else if (debil) _block.SetColor(EmissionId, DebilitadaEmision * pulso);
                r.SetPropertyBlock(_block);
            }
            _bloqueActivo = flash || debil;
            if (!flash) _flashHasta = -1f;
        }

        private void Parametro(int id, float valor)
        {
            if (Animator != null && _parametros.Contains(id)) Animator.SetFloat(id, valor);
        }

        private void Disparador(int id)
        {
            if (Animator != null && _parametros.Contains(id)) Animator.SetTrigger(id);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, DetectionRange);
            Gizmos.color = new Color(1f, 0.35f, 0.4f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, AttackRange);
            if (Application.isPlaying && Estado == EstadoCascara.Buscar)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(transform.position, _ultimaPosicion);
            }
        }
    }
}
