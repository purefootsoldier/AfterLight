using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AfterLight
{
    // Retroalimentación de la partida, por debajo del HUD (GDD: Interfaz Visual; pantalla «HUD en riesgo»).
    // - Daño: viñeta roja en los bordes que destella con cada golpe y sacudida breve de la cámara. Con la vida baja la
    //   viñeta se queda tenue y «VIDA», su valor y su barra pasan a rojo. Mientras regenera, barra y valor en rosa claro.
    // - Recarga: con poca munición el aviso «R RECARGAR» late; al recargar se llena una barra dentro del aviso; intentar
    //   disparar sin balas lo sacude y hace parpadear la munición.
    // - Batería: por debajo del 25 % la pantalla se va oscureciendo desde los bordes hacia el soldado; vacía queda casi
    //   negra. La etiqueta pasa a «BATERÍA BAJA» (ámbar, parpadea) o «SIN CARGA» (rojo).
    // - Sin energía: con la batería vacía, alerta en el centro un poco arriba («ALERTA / SIN ENERGÍA») con la cuenta
    //   atrás del margen y qué hacer (volver a un generador operativo o reparar uno). Va por encima de la oscuridad.
    // - Generadores: un rayo sobre cada generador con su distancia, del color de su estado. Si queda fuera de la
    //   pantalla se pega al borde con una flecha hacia él; bajo ataque parpadea.
    // - Avisos arriba al centro, debajo del reloj del Ascendido: «GENERADOR BAJO ATAQUE» (nombre, integridad y
    //   distancia) y «SIN MUNICIÓN» (con el cargador vacío, mientras se recarga). El generador manda sobre la munición; disparar sin balas sacude el aviso.
    // - Ascendido: al aparecer, aviso central «EL ASCENDIDO HA APARECIDO» con la zona y la distancia, y sacudida de
    //   cámara; durante el combate, un rombo rojo con su distancia lo sigue o se pega al borde con una flecha.
    // Lo añade el HUD al empezar y construye sus elementos solo: no hace falta rehacer el prefab del HUD.
    [DefaultExecutionOrder(1000)]       // después de la cámara: los marcadores no tiemblan
    public class RetroalimentacionHUD : MonoBehaviour
    {
        [Header("Daño")]
        [Tooltip("Segundos que tarda en apagarse el destello rojo")] public float DuracionDestello = 0.6f;
        [Tooltip("Metros de sacudida de cámara con un golpe de 10 PV")] public float Sacudida = 0.08f;
        [Tooltip("Fracción de vida por debajo de la que se considera vida baja")] public float VidaBaja = 0.3f;

        [Header("Batería")]
        [Tooltip("Fracción de batería a la que empieza a oscurecerse la pantalla")] public float EmpiezaOscurecer = 0.25f;
        [Tooltip("Oscuridad con la batería vacía (0 a 1)")] public float OscuridadMaxima = 0.92f;

        [Header("Generadores")]
        [Tooltip("Metros sobre la base del generador donde va su icono")] public float AlturaIcono = 3.2f;
        [Tooltip("Zona (en píxeles del diseño 1920 × 1080) que dejan libre los marcadores fuera de pantalla: el HUD ocupa" +
                 " la franja de arriba (con las mejoras), la columna de la vida y los generadores y la esquina de la munición")]
        public float MargenSuperior = 300f, MargenInferior = 150f, MargenIzquierdo = 440f, MargenDerecho = 120f;

        private HUD _hud;
        private PlayerCombat _combate;
        private Health _vida;
        private PlayerHealth _vidaJugador;
        private BatterySystem _bateria;
        private CamaraSeguimiento _camara;
        private RectTransform _lienzo;
        private Image _oscuridad, _vinetaBateria, _vinetaDano, _progresoRecarga;
        private CanvasGroup _alerta;
        private RectTransform _alertaRaiz;
        private TMP_Text _alertaTitulo, _alertaDetalle;
        private float _alertaDesde = -1f;
        private CanvasGroup _aviso;
        private RectTransform _avisoRaiz;
        private TMP_Text _avisoAntetitulo, _avisoTitulo, _avisoDetalle;
        private Image[] _avisoLineas;
        private int _avisoTipo;              // 0 ninguno, 1 generador, 2 munición
        private float _avisoDesde = -1f, _sacudirAvisoCentralHasta = -1f;
        private readonly List<Generador> _atacados = new List<Generador>();
        [Tooltip("Segundos que dura el aviso central cuando aparece el Ascendido")] public float AvisoJefeSegundos = 6f;
        private Marcador _marcadorJefe;
        private Ascendido _jefeVisto;
        private float _avisoJefeHasta = -1f;
        private TMP_Text _vidaEtiqueta, _bateriaEtiqueta;
        private Image _vidaRelleno;
        private float _destello, _sacudirAvisoHasta = -1f, _parpadeoMunicionHasta = -1f;
        private Vector3 _escalaAviso = Vector3.one;
        private Vector2 _posAviso;
        private readonly Dictionary<Generador, Marcador> _marcadores = new Dictionary<Generador, Marcador>();
        private static Sprite _spriteVineta;

        private class Marcador
        {
            public RectTransform Raiz, Flecha;
            public Image Icono, FlechaImg;
            public TMP_Text Distancia;
        }

        private static readonly Color RojoOscuro = new Color(0.3f, 0.03f, 0.05f, 1f);    // tono del diseño «HUD en riesgo»
        private static readonly Color RojoInst = new Color32(0xB5, 0x2D, 0x3A, 0xFF);

        private void Awake()
        {
            _hud = GetComponent<HUD>();
            Construir();
        }

        private void Start()
        {
            _combate = _hud.Combate != null ? _hud.Combate : FindAnyObjectByType<PlayerCombat>();
            if (_combate != null)
            {
                _vida = _combate.GetComponent<Health>();
                _vidaJugador = _combate.GetComponent<PlayerHealth>();
                _bateria = _combate.GetComponent<BatterySystem>();
                _combate.DryFire += AlDispararSinBalas;
            }
            if (_vida != null) _vida.Damaged += AlRecibirDano;
            var cam = Camera.main;
            if (cam != null) _camara = cam.GetComponent<CamaraSeguimiento>();
            if (_hud.AvisoRecarga != null)
            {
                var r = (RectTransform)_hud.AvisoRecarga.transform;
                _escalaAviso = r.localScale; _posAviso = r.anchoredPosition;
            }
        }

        private void OnDestroy()
        {
            if (_combate != null) _combate.DryFire -= AlDispararSinBalas;
            if (_vida != null) _vida.Damaged -= AlRecibirDano;
        }

        // ------------------------------------------------------------------ construcción
        private void Construir()
        {
            // Lienzo propio por debajo del HUD (orden 10) y por encima de la escena.
            var go = new GameObject("Retroalimentacion", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            _lienzo = (RectTransform)go.transform;
            _lienzo.anchorMin = Vector2.zero; _lienzo.anchorMax = Vector2.one; _lienzo.offsetMin = _lienzo.offsetMax = Vector2.zero;
            var c = go.GetComponent<Canvas>(); c.overrideSorting = true; c.sortingOrder = 5;

            _oscuridad = Capa("Oscuridad", null, Color.black);
            _vinetaBateria = Capa("VinetaBateria", SpriteVineta(), Color.black);
            // El doble de la pantalla: al cerrarse hacia el soldado nunca queda más pequeña que ella (si no, los bordes
            // de la pantalla quedaban sin oscurecer).
            var rv = _vinetaBateria.rectTransform;
            rv.anchorMin = new Vector2(-0.5f, -0.5f); rv.anchorMax = new Vector2(1.5f, 1.5f);
            _vinetaDano = Capa("VinetaDano", SpriteVineta(), RojoOscuro);
            CrearAlerta();
            CrearAviso();

            var t = transform;
            _vidaEtiqueta = Buscar<TMP_Text>(t, "VidaEtiqueta");
            _bateriaEtiqueta = Buscar<TMP_Text>(t, "BateriaEtiqueta");
            if (_hud.VidaRelleno != null) _vidaRelleno = _hud.VidaRelleno.GetComponent<Image>();

            // Barra de recarga dentro del aviso «R RECARGAR», detrás del texto.
            if (_hud.AvisoRecarga != null)
            {
                var barra = new GameObject("ProgresoRecarga", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                barra.SetParent(_hud.AvisoRecarga.transform, false);
                barra.SetSiblingIndex(0);
                barra.anchorMin = new Vector2(0f, 0f); barra.anchorMax = new Vector2(0f, 1f); barra.pivot = new Vector2(0f, 0.5f);
                barra.anchoredPosition = Vector2.zero; barra.sizeDelta = Vector2.zero;
                _progresoRecarga = barra.GetComponent<Image>();
                _progresoRecarga.color = new Color(RojoInst.r, RojoInst.g, RojoInst.b, 0.85f);
                _progresoRecarga.raycastTarget = false;
            }
        }

        // «ALERTA / SIN ENERGÍA»: centrada, 170 px por encima del centro (y 370 en el diseño de 1920 × 1080).
        private void CrearAlerta()
        {
            _alertaRaiz = new GameObject("AlertaSinEnergia", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            _alertaRaiz.SetParent(_lienzo, false);
            _alertaRaiz.anchorMin = _alertaRaiz.anchorMax = new Vector2(0.5f, 0.5f);
            _alertaRaiz.anchoredPosition = new Vector2(0f, 170f); _alertaRaiz.sizeDelta = new Vector2(900f, 170f);
            _alerta = _alertaRaiz.GetComponent<CanvasGroup>(); _alerta.alpha = 0f; _alerta.blocksRaycasts = false; _alerta.interactable = false;

            TMP_FontAsset kelly = _hud.Reloj != null ? _hud.Reloj.font : null;
            TMP_FontAsset inter = _hud.EnlaceTexto != null ? _hud.EnlaceTexto.font : null;
            var etiqueta = Buscar<TMP_Text>(transform, "VidaEtiqueta");        // Inter Bold en el HUD
            TMP_FontAsset interBold = etiqueta != null ? etiqueta.font : inter;

            Linea(_alertaRaiz, 528f, new Vector2(0f, 74f));
            Texto(_alertaRaiz, "Antetitulo", "ALERTA  ·  LINTERNA", interBold, 16, HUD.Rojo, new Vector2(0f, 52f), 4f);
            _alertaTitulo = Texto(_alertaRaiz, "Titulo", "SIN ENERGÍA", kelly != null ? kelly : inter, 72, HUD.Blanco, new Vector2(0f, 0f), 8f);
            _alertaDetalle = Texto(_alertaRaiz, "Detalle", "", inter, 20, new Color32(0xC9, 0xC9, 0xC9, 0xFF), new Vector2(0f, -52f), 0f);
            Linea(_alertaRaiz, 528f, new Vector2(0f, -76f));
        }

        // Aviso arriba al centro, debajo del reloj del Ascendido (que ocupa de 24 a 77 px desde arriba) o de su barra en el
        // combate final (hasta 117 px): generador bajo ataque o sin munición.
        private static readonly Vector2 PosAviso = new Vector2(0f, -190f);
        private void CrearAviso()
        {
            _avisoRaiz = new GameObject("AvisoCentral", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            _avisoRaiz.SetParent(_lienzo, false);
            _avisoRaiz.anchorMin = _avisoRaiz.anchorMax = new Vector2(0.5f, 1f);
            _avisoRaiz.anchoredPosition = PosAviso; _avisoRaiz.sizeDelta = new Vector2(900f, 120f);
            _aviso = _avisoRaiz.GetComponent<CanvasGroup>(); _aviso.alpha = 0f; _aviso.blocksRaycasts = false; _aviso.interactable = false;

            TMP_FontAsset kelly = _hud.Reloj != null ? _hud.Reloj.font : null;
            TMP_FontAsset inter = _hud.EnlaceTexto != null ? _hud.EnlaceTexto.font : null;
            var etiqueta = Buscar<TMP_Text>(transform, "VidaEtiqueta");
            TMP_FontAsset interBold = etiqueta != null ? etiqueta.font : inter;

            _avisoLineas = new[] { Linea(_avisoRaiz, 380f, new Vector2(0f, 52f)), Linea(_avisoRaiz, 380f, new Vector2(0f, -54f)) };
            _avisoAntetitulo = Texto(_avisoRaiz, "Antetitulo", "", interBold, 14, HUD.Rojo, new Vector2(0f, 34f), 4f);
            _avisoTitulo = Texto(_avisoRaiz, "Titulo", "", kelly != null ? kelly : inter, 44, HUD.Blanco, new Vector2(0f, 0f), 6f);
            _avisoDetalle = Texto(_avisoRaiz, "Detalle", "", inter, 18, new Color32(0xC9, 0xC9, 0xC9, 0xFF), new Vector2(0f, -36f), 0f);
        }

        private Image Linea(RectTransform padre, float ancho, Vector2 pos)
        {
            var r = Hijo(padre, "Linea", new Vector2(ancho, 1.5f), pos);
            var img = r.gameObject.AddComponent<Image>(); img.color = HUD.Rojo; img.raycastTarget = false;
            return img;
        }

        private TMP_Text Texto(RectTransform padre, string nombre, string texto, TMP_FontAsset fuente, float tam, Color color, Vector2 pos, float espaciado)
        {
            var t = Hijo(padre, nombre, new Vector2(900f, tam * 1.25f), pos).gameObject.AddComponent<TextMeshProUGUI>();
            if (fuente != null) t.font = fuente;
            t.text = texto; t.fontSize = tam; t.color = color; t.characterSpacing = espaciado;
            t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
            return t;
        }

        private Image Capa(string nombre, Sprite sprite, Color color)
        {
            var r = new GameObject(nombre, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            r.SetParent(_lienzo, false);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var img = r.GetComponent<Image>();
            img.sprite = sprite; img.color = new Color(color.r, color.g, color.b, 0f); img.raycastTarget = false;
            return img;
        }

        // Degradado radial: transparente en el centro y opaco en los bordes (estirado a la pantalla queda elíptico).
        private static Sprite SpriteVineta()
        {
            if (_spriteVineta != null) return _spriteVineta;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Vineta" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.25f, d));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            _spriteVineta = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            return _spriteVineta;
        }

        private static T Buscar<T>(Transform raiz, string nombre) where T : Component
        {
            var t = raiz.Find(nombre);
            return t != null ? t.GetComponent<T>() : null;
        }

        // ------------------------------------------------------------------ eventos
        private void AlRecibirDano(float dano, float restante)
        {
            if (dano <= 0f) return;
            float maxima = _vida != null ? _vida.MaxHealth : 100f;
            _destello = Mathf.Clamp(0.35f + dano / maxima * 2f, 0f, 0.75f);
            if (_camara != null) _camara.Sacudir(Sacudida * Mathf.Clamp(dano / 10f, 0.6f, 2.5f));
        }

        private void AlDispararSinBalas()
        {
            _sacudirAvisoHasta = Time.unscaledTime + 0.25f;
            _sacudirAvisoCentralHasta = Time.unscaledTime + 0.25f;
            _parpadeoMunicionHasta = Time.unscaledTime + 0.3f;
        }

        // ------------------------------------------------------------------ cada fotograma
        private void LateUpdate()
        {
            ActualizarDano();
            ActualizarRecarga();
            ActualizarBateria();
            ActualizarAviso();
            ActualizarMarcadores();
        }

        private void ActualizarDano()
        {
            if (Time.timeScale > 0f) _destello = Mathf.MoveTowards(_destello, 0f, Time.deltaTime / DuracionDestello);
            float fraccion = _vida != null && _vida.MaxHealth > 0f ? _vida.Current / _vida.MaxHealth : 1f;
            bool baja = _vida != null && fraccion <= VidaBaja;
            // Con la vida baja la viñeta late suavemente.
            float fondo = baja ? Mathf.Lerp(0.5f, 0.2f, fraccion / VidaBaja) * (0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f)) : 0f;
            SetAlfa(_vinetaDano, Mathf.Max(_destello, fondo));

            // Regenerando: barra y valor en rosa claro (GDD: «en progreso»); la etiqueta sigue avisando si es baja.
            bool regenera = _vidaJugador != null && _vidaJugador.Regenerando;
            if (_vidaEtiqueta) _vidaEtiqueta.color = baja ? HUD.Rojo : HUD.Gris;
            if (_hud.VidaValor) _hud.VidaValor.color = regenera ? HUD.Rosa : baja ? HUD.Rojo : HUD.Blanco;
            if (_vidaRelleno) _vidaRelleno.color = regenera ? HUD.Rosa : baja ? RojoInst : HUD.Blanco;
        }

        private void ActualizarRecarga()
        {
            if (_combate == null || _hud.AvisoRecarga == null) return;
            var r = (RectTransform)_hud.AvisoRecarga.transform;
            bool recargando = _combate.IsReloading;
            bool poca = !recargando && _combate.Ammo <= Mathf.Max(1, _combate.MagazineSize / 3);

            if (_progresoRecarga != null)
            {
                float ancho = r.rect.width;
                _progresoRecarga.rectTransform.sizeDelta = new Vector2(ancho * _combate.ReloadProgress, 0f);
                _progresoRecarga.enabled = recargando;
            }
            // Latido con poca munición; sacudida al intentar disparar sin balas.
            float latido = poca ? 1f + 0.07f * Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * 9f)) : 1f;
            r.localScale = _escalaAviso * latido;
            float sacudida = Time.unscaledTime < _sacudirAvisoHasta ? Mathf.Sin(Time.unscaledTime * 80f) * 6f : 0f;
            r.anchoredPosition = _posAviso + new Vector2(sacudida, 0f);

            if (_hud.Municion != null)
            {
                bool parpadeo = Time.unscaledTime < _parpadeoMunicionHasta && Mathf.Repeat(Time.unscaledTime * 20f, 1f) < 0.5f;
                _hud.Municion.color = parpadeo ? HUD.Blanco : RojoInst;
            }
        }

        private void ActualizarBateria()
        {
            if (_bateria == null) return;
            float f = _bateria.Fraction;
            float oscuro = EmpiezaOscurecer > 0f ? Mathf.Clamp01(1f - f / EmpiezaOscurecer) : 0f;
            oscuro = oscuro * oscuro * (3f - 2f * oscuro);                  // suave al principio y al final
            if (_bateria.Empty) oscuro = 1f;
            SetAlfa(_vinetaBateria, oscuro);
            // La viñeta se cierra hacia el soldado y una capa uniforme oscurece todo.
            _vinetaBateria.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.95f, 0.5f, oscuro);
            SetAlfa(_oscuridad, oscuro * oscuro * OscuridadMaxima);
            ActualizarAlerta();

            if (_bateriaEtiqueta == null) return;
            if (_bateria.Empty) { _bateriaEtiqueta.text = "SIN CARGA"; _bateriaEtiqueta.color = HUD.Rojo; }
            else if (f <= 0.2f)
            {
                _bateriaEtiqueta.text = "BATERÍA BAJA";
                _bateriaEtiqueta.color = Mathf.Repeat(Time.unscaledTime * 1.5f, 1f) < 0.7f ? HUD.Ambar : HUD.Gris;
            }
            else { _bateriaEtiqueta.text = "BATERÍA"; _bateriaEtiqueta.color = HUD.Gris; }
        }

        private void ActualizarAlerta()
        {
            if (_alerta == null) return;
            bool vacia = _bateria.Empty && !Juego.PartidaTerminada;
            if (!vacia) { _alertaDesde = -1f; _alerta.alpha = Mathf.MoveTowards(_alerta.alpha, 0f, Time.unscaledDeltaTime * 4f); return; }
            if (_alertaDesde < 0f) _alertaDesde = Time.unscaledTime;
            float t = Time.unscaledTime - _alertaDesde;
            _alerta.alpha = Mathf.Clamp01(t * 6f);
            // Entra un poco más grande y se asienta; luego el título late en rojo y blanco.
            _alertaRaiz.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, Mathf.Clamp01(t * 5f));
            _alertaTitulo.color = Color.Lerp(HUD.Blanco, HUD.Rojo, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f));

            bool hayGenerador = Generador.Todos.Exists(g => g.Operativo);
            string accion = hayGenerador ? "Vuelve a un generador operativo para recargar" : "Repara un generador para recargar";
            float resto = _bateria.GraceRemaining;
            _alertaDetalle.text = resto >= 0f ? $"{accion}  ·  <color=#FF5964>{resto:0.0} s</color>" : accion;
        }

        private void ActualizarAviso()
        {
            if (_aviso == null) return;
            _atacados.Clear();
            foreach (var g in Generador.Todos) if (g.BajoAtaque) _atacados.Add(g);
            bool sinBalas = _combate != null && _combate.Ammo <= 0;
            bool jefe = Time.unscaledTime < _avisoJefeHasta && Ascendido.Actual != null && !Ascendido.Actual.Muerto;
            int tipo = Juego.PartidaTerminada ? 0 : jefe ? 3 : _atacados.Count > 0 ? 1 : sinBalas ? 2 : 0;

            if (tipo == 0) { _avisoDesde = -1f; _aviso.alpha = Mathf.MoveTowards(_aviso.alpha, 0f, Time.unscaledDeltaTime * 5f); return; }
            if (tipo != _avisoTipo || _avisoDesde < 0f) { _avisoTipo = tipo; _avisoDesde = Time.unscaledTime; }
            float t = Time.unscaledTime - _avisoDesde;
            _aviso.alpha = Mathf.Clamp01(t * 8f);
            _avisoRaiz.localScale = Vector3.one * Mathf.Lerp(1.12f, 1f, Mathf.Clamp01(t * 6f));
            float sacudida = Time.unscaledTime < _sacudirAvisoCentralHasta ? Mathf.Sin(Time.unscaledTime * 80f) * 6f : 0f;
            _avisoRaiz.anchoredPosition = PosAviso + new Vector2(sacudida, 0f);

            Color acento;
            if (tipo == 1)
            {
                acento = HUD.Rojo;
                _avisoAntetitulo.text = "ALERTA  ·  GENERADOR";
                _avisoTitulo.text = _atacados.Count > 1 ? "GENERADORES BAJO ATAQUE" : "GENERADOR BAJO ATAQUE";
                _avisoTitulo.color = Color.Lerp(HUD.Blanco, HUD.Rojo, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f));
                Vector3 jugador = _combate != null ? _combate.transform.position : Vector3.zero;
                var partes = new List<string>();
                foreach (var g in _atacados)
                {
                    Vector3 d = g.transform.position - jugador; d.y = 0f;
                    partes.Add($"{g.Nombre}  <color=#FF5964>{Mathf.CeilToInt(g.Fraccion * 100f)} %</color>  ·  {d.magnitude:0} m");
                }
                _avisoDetalle.text = string.Join("     ", partes);
            }
            else if (tipo == 3)
            {
                acento = HUD.Rojo;
                var a = Ascendido.Actual;
                Vector3 jugador = _combate != null ? _combate.transform.position : Vector3.zero;
                Vector3 d = a.transform.position - jugador; d.y = 0f;
                _avisoAntetitulo.text = "ALERTA  ·  JEFE FINAL";
                _avisoTitulo.text = "EL ASCENDIDO HA APARECIDO";
                _avisoTitulo.color = Color.Lerp(HUD.Blanco, HUD.Rojo, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f));
                string zona = RelojPartida.Actual != null ? RelojPartida.Actual.ZonaAparicion : "";
                _avisoDetalle.text = (string.IsNullOrEmpty(zona) ? "" : zona + "  ·  ") +
                                     $"<color=#FF5964>{d.magnitude:0} m</color>  ·  Sigue el rombo rojo";
            }
            else
            {
                acento = HUD.Ambar;
                _avisoAntetitulo.text = "AVISO  ·  ARMA";
                _avisoTitulo.text = "SIN MUNICIÓN";
                _avisoTitulo.color = HUD.Blanco;
                _avisoDetalle.text = _combate.IsReloading
                    ? $"Recargando  ·  <color=#F2B85B>{_combate.ReloadProgress * 100f:0} %</color>"
                    : "Pulsa <color=#F2B85B>R</color> para recargar";
            }
            _avisoAntetitulo.color = acento;
            // Las líneas enmarcan el texto: tan anchas como el título o el detalle, con 40 px de margen a cada lado.
            float ancho = Mathf.Max(380f, Mathf.Max(_avisoTitulo.preferredWidth, _avisoDetalle.preferredWidth) + 80f);
            foreach (var l in _avisoLineas)
            {
                l.color = acento;
                l.rectTransform.sizeDelta = new Vector2(ancho, l.rectTransform.sizeDelta.y);
            }
        }

        private void ActualizarMarcadores()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector2 mitad = _lienzo.rect.size * 0.5f;
            // Rectángulo donde pueden ir los marcadores (centro de la pantalla = 0, 0).
            Vector2 min = new Vector2(-mitad.x + MargenIzquierdo, -mitad.y + MargenInferior);
            Vector2 max = new Vector2(mitad.x - MargenDerecho, mitad.y - MargenSuperior);
            Vector2 centro = (min + max) * 0.5f, semi = (max - min) * 0.5f;
            Vector3 jugador = _combate != null ? _combate.transform.position : cam.transform.position;

            foreach (var g in Generador.Todos)
            {
                if (!_marcadores.TryGetValue(g, out var m)) _marcadores[g] = m = CrearMarcador(g);
                Colocar(m, g.transform.position + Vector3.up * AlturaIcono, cam, centro, semi);

                Color color = g.BajoAtaque ? (Mathf.Repeat(Time.unscaledTime * 3f, 1f) < 0.5f ? HUD.Rojo : HUD.Blanco)
                            : g.Operativo ? HUD.Verde
                            : g.Estado == EstadoGenerador.Reparando ? HUD.Rosa : HUD.Rojo;
                m.Icono.color = color; m.FlechaImg.color = color;
                Vector3 d = g.transform.position - jugador; d.y = 0f;
                m.Distancia.text = $"{d.magnitude:0} m";
                m.Raiz.localScale = Vector3.one * (g.BajoAtaque ? 1.25f : 1f);
            }
            ActualizarJefe(cam, centro, semi, jugador);
        }

        // Pone el marcador sobre el punto del mundo; si queda fuera de la pantalla (o detrás de la cámara) lo pega al borde
        // con una flecha hacia él.
        private void Colocar(Marcador m, Vector3 mundo, Camera cam, Vector2 centro, Vector2 semi)
        {
            Vector3 sp = cam.WorldToScreenPoint(mundo);
            bool detras = sp.z < 0f;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_lienzo, sp, null, out Vector2 local);
            local -= _lienzo.rect.center;
            if (detras) local = -local;                            // detrás de la cámara: hacia el lado contrario

            Vector2 rel = local - centro;
            bool fuera = detras || Mathf.Abs(rel.x) > semi.x || Mathf.Abs(rel.y) > semi.y;
            Vector2 dir = rel.sqrMagnitude > 1e-4f ? rel.normalized : Vector2.down;
            if (fuera)
            {
                float k = Mathf.Min(semi.x / Mathf.Max(Mathf.Abs(rel.x), 1e-3f), semi.y / Mathf.Max(Mathf.Abs(rel.y), 1e-3f));
                local = centro + rel * k;
            }
            m.Raiz.anchoredPosition = local;
            m.Flecha.gameObject.SetActive(fuera);
            if (fuera)
            {
                m.Flecha.anchoredPosition = dir * 30f;
                m.Flecha.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 45f);
            }
        }

        // ------------------------------------------------------------------ Ascendido
        // Al aparecer: aviso central durante AvisoJefeSegundos, sacudida de cámara y un rombo rojo que lo sigue toda la
        // pelea (pegado al borde con una flecha si queda fuera de la pantalla) con su distancia.
        private void ActualizarJefe(Camera cam, Vector2 centro, Vector2 semi, Vector3 jugador)
        {
            var a = Ascendido.Actual;
            if (a != _jefeVisto)
            {
                _jefeVisto = a;
                if (a != null)
                {
                    _avisoJefeHasta = Time.unscaledTime + AvisoJefeSegundos;
                    if (_camara != null) _camara.Sacudir(0.35f);
                }
            }
            bool vivo = a != null && !a.Muerto;
            if (_marcadorJefe == null && vivo) _marcadorJefe = CrearMarcadorJefe();
            if (_marcadorJefe == null) return;
            _marcadorJefe.Raiz.gameObject.SetActive(vivo);
            if (!vivo) return;

            Colocar(_marcadorJefe, a.transform.position + Vector3.up * 4.2f, cam, centro, semi);
            Color color = Mathf.Repeat(Time.unscaledTime * 2f, 1f) < 0.6f ? HUD.Rojo : HUD.Blanco;
            _marcadorJefe.Icono.color = color; _marcadorJefe.FlechaImg.color = color;
            Vector3 d = a.transform.position - jugador; d.y = 0f;
            _marcadorJefe.Distancia.text = $"ASCENDIDO  ·  {d.magnitude:0} m";
            float latido = Time.unscaledTime < _avisoJefeHasta ? 1.25f + 0.15f * Mathf.Sin(Time.unscaledTime * 8f) : 1.1f;
            _marcadorJefe.Raiz.localScale = Vector3.one * latido;
        }

        private Marcador CrearMarcadorJefe()
        {
            var m = new Marcador();
            m.Raiz = new GameObject("Marcador_Ascendido", typeof(RectTransform)).GetComponent<RectTransform>();
            m.Raiz.SetParent(_lienzo, false);
            m.Raiz.anchorMin = m.Raiz.anchorMax = new Vector2(0.5f, 0.5f);
            m.Raiz.sizeDelta = new Vector2(48f, 48f);
            // Rombo grande: distinto del rayo de los generadores.
            var icono = Hijo(m.Raiz, "Icono", new Vector2(22f, 22f), Vector2.zero);
            icono.localRotation = Quaternion.Euler(0f, 0f, 45f);
            m.Icono = icono.gameObject.AddComponent<Image>(); m.Icono.raycastTarget = false;
            m.Flecha = Hijo(m.Raiz, "Flecha", new Vector2(12f, 12f), Vector2.zero);
            m.FlechaImg = m.Flecha.gameObject.AddComponent<Image>(); m.FlechaImg.raycastTarget = false;
            m.Distancia = Hijo(m.Raiz, "Distancia", new Vector2(220f, 20f), new Vector2(0f, -32f)).gameObject.AddComponent<TextMeshProUGUI>();
            var etiqueta = Buscar<TMP_Text>(transform, "VidaEtiqueta");
            if (etiqueta != null) m.Distancia.font = etiqueta.font;
            else if (_hud.EnlaceTexto != null) m.Distancia.font = _hud.EnlaceTexto.font;
            m.Distancia.fontSize = 14; m.Distancia.alignment = TextAlignmentOptions.Center; m.Distancia.color = HUD.Rojo;
            m.Distancia.characterSpacing = 3f;
            m.Distancia.raycastTarget = false; m.Distancia.textWrappingMode = TextWrappingModes.NoWrap;
            return m;
        }

        private Marcador CrearMarcador(Generador g)
        {
            var m = new Marcador();
            m.Raiz = new GameObject("Marcador_" + g.Nombre, typeof(RectTransform)).GetComponent<RectTransform>();
            m.Raiz.SetParent(_lienzo, false);
            m.Raiz.anchorMin = m.Raiz.anchorMax = new Vector2(0.5f, 0.5f);
            m.Raiz.sizeDelta = new Vector2(40f, 40f);

            Sprite rayo = _hud.Generadores != null && _hud.Generadores.Length > 0 && _hud.Generadores[0].Rayo != null ? _hud.Generadores[0].Rayo.sprite : null;
            m.Icono = Hijo(m.Raiz, "Icono", new Vector2(16f, 30f), Vector2.zero).gameObject.AddComponent<Image>();
            m.Icono.sprite = rayo; m.Icono.raycastTarget = false; m.Icono.preserveAspect = true;

            m.Flecha = Hijo(m.Raiz, "Flecha", new Vector2(10f, 10f), Vector2.zero);
            m.FlechaImg = m.Flecha.gameObject.AddComponent<Image>(); m.FlechaImg.raycastTarget = false;   // rombo: una esquina apunta al generador

            m.Distancia = Hijo(m.Raiz, "Distancia", new Vector2(80f, 20f), new Vector2(0f, -28f)).gameObject.AddComponent<TextMeshProUGUI>();
            if (_hud.EnlaceTexto != null) m.Distancia.font = _hud.EnlaceTexto.font;
            m.Distancia.fontSize = 14; m.Distancia.alignment = TextAlignmentOptions.Center; m.Distancia.color = HUD.Gris;
            m.Distancia.raycastTarget = false; m.Distancia.textWrappingMode = TextWrappingModes.NoWrap;
            return m;
        }

        private static RectTransform Hijo(RectTransform padre, string nombre, Vector2 tam, Vector2 pos)
        {
            var r = new GameObject(nombre, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(padre, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.sizeDelta = tam; r.anchoredPosition = pos;
            return r;
        }

        private static void SetAlfa(Image img, float a)
        {
            if (img == null) return;
            var c = img.color; c.a = Mathf.Clamp01(a); img.color = c;
            img.enabled = c.a > 0.001f;
        }
    }
}
