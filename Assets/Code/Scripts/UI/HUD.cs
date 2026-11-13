using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AfterLight
{
    public enum EstadoGenerador { Operativo, Reparando, Averiado, Destruido }

    // HUD de la partida (GDD: Interfaz Visual > HUD). Munición, recarga y mira los lee del jugador; vida, batería,
    // generadores, nivel, cristales, racha e indicación de reparar los envían sus sistemas con Set*/Mostrar*.
    // El reloj del Ascendido lo actualiza RelojPartida; los potenciadores todavía no tienen sistema: muestran los
    // «Valores de prueba» del Inspector.
    public class HUD : MonoBehaviour
    {
        [Serializable]
        public class FilaGenerador
        {
            public TMP_Text Nombre, Estado, Porcentaje;
            public Image Rayo;
            public RectTransform Barra;
            public Image BarraImagen;
            public float AnchoBarra = 214f;
            [Tooltip("Marco rojo de la fila mientras el generador está bajo ataque. Vacío = se crea al empezar")]
            public Image[] Marco = new Image[0];
            [NonSerialized] public float Fraccion;
        }

        [Header("Referencias")]
        public PlayerCombat Combate;
        public RectTransform Lienzo;
        public TMP_Text VidaValor; public RectTransform VidaRelleno; public float VidaAncho = 330f;
        public TMP_Text BateriaValor; public Image[] BateriaCeldas;
        public FilaGenerador[] Generadores;
        public TMP_Text Reloj; public RectTransform RelojBarra; public float RelojAncho = 360f;
        public TMP_Text Nivel, CristalesTitulo, Racha, Potenciador;
        public Image[] Gemas; public Sprite GemaLlena, GemaVacia;
        public TMP_Text Municion, Cargador;
        public GameObject AvisoRecarga; public TMP_Text AvisoTexto;
        public RectTransform Mira;
        public CanvasGroup Enlace; public TMP_Text EnlaceTexto;
        [Tooltip("Indicación «E Mantén para reparar» con su barra. Vacío = se busca el hijo «Interaccion»")]
        public GameObject Interaccion; public TMP_Text InteraccionTexto; public RectTransform InteraccionRelleno; public float InteraccionAncho = 260f;

        [Header("Valores de prueba (hasta que existan esos sistemas)")]
        public int VidaActual = 78; public int VidaMaxima = 100;
        [Range(0, 100)] public int BateriaPorcentaje = 68;
        public string[] NombresGenerador = { "Generador Oeste", "Generador Este", "Generador Norte" };
        public EstadoGenerador[] EstadosGenerador = { EstadoGenerador.Operativo, EstadoGenerador.Reparando, EstadoGenerador.Averiado };
        public int[] PorcentajesGenerador = { 100, 54, 0 };
        public float SegundosAscendido = 298f; public float SegundosAscendidoTotal = 600f;
        public int NivelActual = 2; public int CristalesActuales = 3; public int CristalesNecesarios = 5;
        public int RachaActual = 5; public string PotenciadorActivo = "+15% DAÑO";

        public static readonly Color Blanco = new Color32(0xEC, 0xEA, 0xE4, 0xFF);
        public static readonly Color Gris = new Color32(0x8A, 0x8A, 0x8A, 0xFF);
        public static readonly Color Vacio = new Color32(0x22, 0x22, 0x22, 0xFF);
        public static readonly Color Rosa = new Color32(0xFF, 0xD9, 0xDC, 0xFF);
        public static readonly Color Verde = new Color32(0x8C, 0xCB, 0x9B, 0xFF);
        public static readonly Color Ambar = new Color32(0xF2, 0xB8, 0x5B, 0xFF);
        public static readonly Color Rojo = new Color32(0xFF, 0x59, 0x64, 0xFF);

        public static HUD Actual { get; private set; }
        private float _enlaceHasta = -1f;
        private float _enlaceTamano;
        // Cuánto crecen los mensajes de Enlace, Issac y los registros con «Tamaño de texto: grande».
        public const float FactorTextoGrande = 1.25f;

        private void Awake()
        {
            Actual = this;
            if (Combate == null) Combate = FindAnyObjectByType<PlayerCombat>();
            if (Enlace) Enlace.alpha = 0f;
            if (EnlaceTexto) _enlaceTamano = EnlaceTexto.fontSize;
            PrepararInteraccion();
            if (Interaccion) Interaccion.SetActive(false);
            // Viñeta de daño, oscuridad por batería, avisos de recarga e indicadores de generadores.
            if (GetComponent<RetroalimentacionHUD>() == null) gameObject.AddComponent<RetroalimentacionHUD>();
            // Iconos de las mejoras elegidas, en el sitio de «Potenciadores».
            if (GetComponent<MejorasHUD>() == null) gameObject.AddComponent<MejorasHUD>();
            // Barra del Ascendido durante el combate final y panel de Issac y de los registros.
            if (GetComponent<JefeHUD>() == null) gameObject.AddComponent<JefeHUD>();
            if (GetComponent<ComunicacionHUD>() == null) gameObject.AddComponent<ComunicacionHUD>();
        }

        private void Start() => AplicarValoresDePrueba();
#if UNITY_EDITOR
        // Al cambiar los valores de prueba en el Inspector se ven al momento (diferido: Unity no deja tocar
        // RectTransforms dentro de OnValidate).
        private void OnValidate()
        {
            UnityEditor.EditorApplication.delayCall += () => { if (this != null && Lienzo != null) AplicarValoresDePrueba(); };
        }
#endif

        public void AplicarValoresDePrueba()
        {
            SetVida(VidaActual, VidaMaxima);
            SetBateria(BateriaPorcentaje);
            for (int i = 0; i < Generadores.Length && i < NombresGenerador.Length; i++)
                SetGenerador(i, NombresGenerador[i], EstadosGenerador[i], PorcentajesGenerador[i]);
            SetReloj(SegundosAscendido, SegundosAscendidoTotal);
            SetProgreso(NivelActual, CristalesActuales, CristalesNecesarios, RachaActual);
            if (Potenciador) Potenciador.text = PotenciadorActivo;
        }

        // ---------- API para los sistemas que faltan ----------
        public void SetVida(int actual, int maxima)
        {
            if (VidaValor) VidaValor.text = $"{actual} / {maxima}";
            if (VidaRelleno) VidaRelleno.sizeDelta = new Vector2(VidaAncho * Mathf.Clamp01(maxima > 0 ? (float)actual / maxima : 0f), VidaRelleno.sizeDelta.y);
        }

        public void SetBateria(int porcentaje)
        {
            if (BateriaValor) { BateriaValor.text = $"{porcentaje}%"; BateriaValor.color = porcentaje <= 20 ? Ambar : Blanco; }
            int llenas = Mathf.CeilToInt(porcentaje / 10f);
            for (int i = 0; i < BateriaCeldas.Length; i++)
                if (BateriaCeldas[i]) BateriaCeldas[i].color = i < llenas ? (porcentaje <= 20 ? Ambar : Blanco) : Vacio;
        }

        public void SetGenerador(int indice, string nombre, EstadoGenerador estado, int porcentaje)
        {
            if (Generadores == null || indice < 0 || indice >= Generadores.Length) return;
            var g = Generadores[indice];
            Color c = estado == EstadoGenerador.Operativo ? Verde : estado == EstadoGenerador.Reparando ? Rosa : Rojo;
            if (g.Nombre) g.Nombre.text = nombre;
            if (g.Estado)
            {
                g.Estado.text = estado == EstadoGenerador.Operativo ? "OPERATIVO" : estado == EstadoGenerador.Reparando ? "REPARANDO"
                              : estado == EstadoGenerador.Destruido ? "DESTRUIDO" : "AVERIADO";
                g.Estado.color = c;
            }
            if (g.Porcentaje) g.Porcentaje.text = $"{porcentaje}%";
            if (g.Rayo) g.Rayo.color = estado == EstadoGenerador.Reparando ? Blanco : c;
            g.Fraccion = Mathf.Clamp01(porcentaje / 100f);
            AjustarBarra(g);
            if (g.BarraImagen) g.BarraImagen.color = estado == EstadoGenerador.Reparando ? Rosa : Blanco;
        }

        // Enfriamiento de reparación: la fila añade los segundos que faltan junto al porcentaje (en gris). Llamar después
        // de SetGenerador, que reescribe el porcentaje.
        public void SetGeneradorEnfriamiento(int indice, float segundos)
        {
            if (Generadores == null || indice < 0 || indice >= Generadores.Length || segundos <= 0f) return;
            var g = Generadores[indice];
            if (g.Porcentaje) g.Porcentaje.text += $"  <color=#{ColorUtility.ToHtmlStringRGB(Gris)}>· {Mathf.CeilToInt(segundos)} s</color>";
            AjustarBarra(g);
        }

        // La barra (y su fondo) termina 8 px antes del porcentaje: si el texto crece, por ejemplo con los segundos de
        // enfriamiento, la barra se acorta en lugar de quedar debajo del texto.
        private static void AjustarBarra(FilaGenerador g)
        {
            if (g.Barra == null) return;
            float ancho = g.AnchoBarra;
            if (g.Porcentaje != null)
            {
                var pr = g.Porcentaje.rectTransform;
                float inicioTexto = pr.anchoredPosition.x + pr.sizeDelta.x * (1f - pr.pivot.x) - g.Porcentaje.preferredWidth;
                ancho = Mathf.Clamp(inicioTexto - 8f - g.Barra.anchoredPosition.x, 40f, g.AnchoBarra);
            }
            g.Barra.sizeDelta = new Vector2(ancho * g.Fraccion, g.Barra.sizeDelta.y);
            var fondo = g.Barra.parent != null ? g.Barra.parent.Find("BarraFondo") as RectTransform : null;
            if (fondo != null) fondo.sizeDelta = new Vector2(ancho, fondo.sizeDelta.y);
        }

        // GDD: bajo ataque, texto y rayo rojos y la fila con marco rojo.
        public void SetGeneradorBajoAtaque(int indice, bool bajoAtaque)
        {
            if (Generadores == null || indice < 0 || indice >= Generadores.Length) return;
            var g = Generadores[indice];
            if ((g.Marco == null || g.Marco.Length == 0) && bajoAtaque && g.Nombre != null)
                g.Marco = CrearMarco((RectTransform)g.Nombre.rectTransform.parent, Rojo);
            foreach (var l in g.Marco) if (l) l.enabled = bajoAtaque;
            if (!bajoAtaque) return;
            if (g.Estado) { g.Estado.text = "BAJO ATAQUE"; g.Estado.color = Rojo; }
            if (g.Rayo) g.Rayo.color = Rojo;
        }

        // Batería vacía: cuenta atrás del margen antes de la derrota «Sin luz». Recargando: en verde.
        public void SetBateriaEstado(bool recargando, float segundosSinCarga)
        {
            if (!BateriaValor) return;
            if (segundosSinCarga >= 0f) { BateriaValor.text = $"0%  ·  {segundosSinCarga:0.0} s"; BateriaValor.color = Rojo; }
            else if (recargando) BateriaValor.color = Verde;
        }

        public void MostrarInteraccion(string texto, float progreso)
        {
            if (!Interaccion) return;
            if (!Interaccion.activeSelf) Interaccion.SetActive(true);
            if (InteraccionTexto) InteraccionTexto.text = texto;
            if (InteraccionRelleno) InteraccionRelleno.sizeDelta = new Vector2(InteraccionAncho * Mathf.Clamp01(progreso), InteraccionRelleno.sizeDelta.y);
        }

        public void OcultarInteraccion()
        {
            if (Interaccion && Interaccion.activeSelf) Interaccion.SetActive(false);
        }

        // El HUD montado antes de que existiera la reparación tiene la indicación sin referencias ni relleno en la barra.
        private void PrepararInteraccion()
        {
            if (Interaccion == null) { var t = transform.Find("Interaccion"); if (t != null) Interaccion = t.gameObject; }
            if (Interaccion == null) return;
            if (InteraccionTexto == null) { var t = Interaccion.transform.Find("Texto"); if (t != null) InteraccionTexto = t.GetComponent<TMP_Text>(); }
            if (InteraccionRelleno == null)
            {
                var barra = Interaccion.transform.Find("Barra") as RectTransform;
                if (barra == null) return;
                var r = new GameObject("Relleno", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                r.SetParent(barra, false);
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 0.5f);
                r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(0f, barra.sizeDelta.y);
                var img = r.GetComponent<Image>(); img.color = Rosa; img.raycastTarget = false;
                InteraccionRelleno = r; InteraccionAncho = barra.sizeDelta.x;
            }
        }

        private static Image[] CrearMarco(RectTransform fila, Color c)
        {
            var lados = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                var l = new GameObject("Marco" + i, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                l.SetParent(fila, false);
                bool horizontal = i < 2;
                l.anchorMin = horizontal ? new Vector2(0, i) : new Vector2(i - 2, 0);
                l.anchorMax = horizontal ? new Vector2(1, i) : new Vector2(i - 2, 1);
                l.pivot = horizontal ? new Vector2(0.5f, i) : new Vector2(i - 2, 0.5f);
                l.anchoredPosition = Vector2.zero; l.sizeDelta = horizontal ? new Vector2(0, 1.5f) : new Vector2(1.5f, 0);
                var img = l.GetComponent<Image>(); img.color = c; img.raycastTarget = false;
                lados[i] = img;
            }
            return lados;
        }

        public void SetReloj(float segundosRestantes, float segundosTotales)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(segundosRestantes));
            if (Reloj) Reloj.text = $"{s / 60:00}:{s % 60:00}";
            float transcurrido = segundosTotales > 0 ? 1f - segundosRestantes / segundosTotales : 0f;
            if (RelojBarra) RelojBarra.sizeDelta = new Vector2(RelojAncho * Mathf.Clamp01(transcurrido), RelojBarra.sizeDelta.y);
        }

        public void SetProgreso(int nivel, int cristales, int necesarios, int racha)
        {
            if (Nivel) Nivel.text = nivel.ToString();
            if (Racha) Racha.text = racha.ToString();
            if (CristalesTitulo) CristalesTitulo.text = $"CRISTALES {cristales}/{necesarios}";
            // Con más cristales necesarios que gemas, cada gema representa una parte proporcional del nivel.
            int gemas = Mathf.Min(necesarios, Gemas.Length);
            int llenas = necesarios > Gemas.Length ? Mathf.FloorToInt((float)cristales * gemas / necesarios) : cristales;
            for (int i = 0; i < Gemas.Length; i++)
            {
                if (!Gemas[i]) continue;
                Gemas[i].gameObject.SetActive(i < gemas);
                Gemas[i].sprite = i < llenas ? GemaLlena : GemaVacia;
            }
        }

        // Potenciadores de racha activos, en rojo bajo el número de la racha. Al ganar uno nuevo laten un momento.
        private TMP_Text _potenciadores;
        private float _potenciadoresDesde = -10f;
        public void SetPotenciadores(string texto)
        {
            if (_potenciadores == null)
            {
                var r = new GameObject("PotenciadoresRacha", typeof(RectTransform)).GetComponent<RectTransform>();
                r.SetParent(Lienzo != null ? Lienzo : (RectTransform)transform, false);
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 1f);
                r.anchoredPosition = new Vector2(-64f, -136f); r.sizeDelta = new Vector2(460f, 20f);
                _potenciadores = r.gameObject.AddComponent<TextMeshProUGUI>();
                if (Potenciador != null) _potenciadores.font = Potenciador.font;
                _potenciadores.fontSize = 14; _potenciadores.color = Rojo; _potenciadores.characterSpacing = 2f;
                _potenciadores.alignment = TextAlignmentOptions.Right; _potenciadores.textWrappingMode = TextWrappingModes.NoWrap;
                _potenciadores.raycastTarget = false;
            }
            if (texto.Length > (_potenciadores.text ?? "").Length) _potenciadoresDesde = Time.unscaledTime;
            _potenciadores.text = texto;
        }

        public void MostrarEnlace(string texto, float segundos = 6f)
        {
            if (EnlaceTexto)
            {
                EnlaceTexto.text = texto;
                // Opciones > Accesibilidad > Tamaño de texto (GDD: Guardado y Configuración).
                if (_enlaceTamano > 0f) EnlaceTexto.fontSize = _enlaceTamano * (Configuracion.TextoGrande ? FactorTextoGrande : 1f);
            }
            _enlaceHasta = Time.unscaledTime + segundos;
        }

        // ---------- Datos reales ----------
        private void Update()
        {
            Cursor.visible = Juego.EntradaBloqueada;
            // Jugando, el ratón no puede salir de la ventana (con dos monitores o en ventana se escapaba y se perdía la
            // mira); en menús, pausa y fin de partida queda libre.
            var bloqueo = Juego.EntradaBloqueada ? CursorLockMode.None : CursorLockMode.Confined;
            if (Cursor.lockState != bloqueo) Cursor.lockState = bloqueo;
            if (Mira)
            {
                Mira.gameObject.SetActive(!Juego.EntradaBloqueada && Mouse.current != null);
                if (Mouse.current != null && Lienzo != null &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(Lienzo, Mouse.current.position.ReadValue(), null, out var local))
                    Mira.anchoredPosition = local;
            }

            if (Combate != null)
            {
                if (Municion) Municion.text = Combate.Ammo.ToString();
                if (Cargador) Cargador.text = $"/ {Combate.MagazineSize}";
                bool recargando = Combate.IsReloading;
                bool poca = Combate.Ammo <= Mathf.Max(1, Combate.MagazineSize / 3);
                if (AvisoRecarga) AvisoRecarga.SetActive(recargando || poca);
                if (AvisoTexto) { AvisoTexto.text = recargando ? "RECARGANDO" : "R  RECARGAR"; AvisoTexto.color = recargando ? Rosa : Blanco; }
            }

            if (_potenciadores != null)
            {
                float k = Mathf.Clamp01((Time.unscaledTime - _potenciadoresDesde) / 0.6f);
                _potenciadores.rectTransform.localScale = Vector3.one * (1f + 0.25f * (1f - k));
                _potenciadores.color = Color.Lerp(Blanco, Rojo, k);
            }
            if (Enlace)
            {
                // El panel de comunicaciones ocupa el mismo sitio: mientras se ve, Enlace espera oculto.
                float objetivo = Time.unscaledTime < _enlaceHasta && !ComunicacionHUD.Visible ? 1f : 0f;
                Enlace.alpha = Mathf.MoveTowards(Enlace.alpha, objetivo, Time.unscaledDeltaTime * 2f);
            }
        }

        private void OnDisable()
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }
    }
}
