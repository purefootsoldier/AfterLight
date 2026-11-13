using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AfterLight
{
    // Panel de comunicaciones abajo al centro (GDD: Interfaz Visual > HUD; Figma «Contacto con Issac»): 960 × 172 px,
    // centrado en la pantalla y 28 px por encima del borde inferior, con el retrato de 130 px, el nombre en rojo y el texto
    // en Inter 24, centrados en vertical. El fondo es algo transparente y los textos largos lo agrandan hacia arriba,
    // empujando la indicación de E por encima.
    // Lo usan Issac y los registros recuperados (sin retrato). Los mensajes se encolan y se muestran uno tras otro; el
    // tiempo de cada uno depende de su largo. Mientras está visible, el mensaje de Enlace del HUD se oculta (ocupan el
    // mismo sitio). No detiene la partida: el GDD deja por definir si las conversaciones y la lectura de registros pausan.
    // Lo añade el HUD al empezar y construye sus elementos solo.
    public class ComunicacionHUD : MonoBehaviour
    {
        public static ComunicacionHUD Actual { get; private set; }
        public static bool Visible => Actual != null && Actual._grupo != null && Actual._grupo.alpha > 0.01f;

        private struct Mensaje { public string Hablante; public Sprite Retrato; public string Texto; public float Segundos; public AudioClip Voz; }

        private const float AnchoPanel = 960f, AltoMinimo = 172f, AnchoTexto = 760f;
        private const float Margen = 28f, AltoHablante = 20f, SeparacionTexto = 8f;
        // Algo transparente: deja ver lo que pasa detrás del panel.
        private static readonly Color Fondo = new Color32(0x11, 0x11, 0x11, 0xC4);
        private static readonly Color Borde = new Color32(0x2A, 0x2A, 0x2A, 0xFF);
        private static readonly Color RojoInstitucional = new Color32(0xB5, 0x2D, 0x3A, 0xFF);

        private readonly Queue<Mensaje> _cola = new Queue<Mensaje>();
        private HUD _hud;
        private CanvasGroup _grupo;
        private RectTransform _panel, _marcoRetrato;
        private Image _retrato;
        private TMP_Text _hablante, _texto;
        private float _hasta = -1f;
        private RectTransform _interaccion;
        private float _yInteraccion;
        private bool _mostrando;
        private bool _grupoVisible = true;
        private AudioSource _fuenteVoz;

        private void Awake()
        {
            Actual = this;
            _hud = GetComponent<HUD>();
            Construir();
            var interaccion = _hud.Interaccion != null ? _hud.Interaccion.transform : transform.Find("Interaccion");
            _interaccion = interaccion as RectTransform;
            if (_interaccion != null) _yInteraccion = _interaccion.anchoredPosition.y;
        }

        private void OnDestroy() { if (Actual == this) Actual = null; }

        // Segundos = 0: según el largo del texto (unas 15 letras por segundo, entre 4 y 14 s); con voz, lo que dure el clip
        // si es más largo. Voz: línea grabada con el volumen de Voces de Opciones. Hoy ningún mensaje la tiene.
        public void Encolar(string hablante, string texto, Sprite retrato = null, float segundos = 0f, AudioClip voz = null)
        {
            if (segundos <= 0f) segundos = Mathf.Clamp(2.5f + texto.Length / 15f, 4f, 14f);
            if (voz != null) segundos = Mathf.Max(segundos, voz.length + 0.5f);
            _cola.Enqueue(new Mensaje { Hablante = hablante, Texto = texto, Retrato = retrato, Segundos = segundos, Voz = voz });
        }

        private void Update()
        {
            // El tiempo de juego, no el real: con la pausa o eligiendo mejora el mensaje espera.
            if (_mostrando && Time.time >= _hasta) _mostrando = false;
            if (!_mostrando && _cola.Count > 0 && _grupo.alpha <= 0.01f && (_fuenteVoz == null || !_fuenteVoz.isPlaying)) Mostrar(_cola.Dequeue());
            _grupo.alpha = Mathf.MoveTowards(_grupo.alpha, _mostrando && _grupoVisible ? 1f : 0f, Time.deltaTime * 4f);
            ApartarInteraccion();
        }

        // La indicación de E (reparar, recuperar, preparar la copia) sube por encima del panel mientras se ve, para que
        // un registro largo no la tape.
        private void ApartarInteraccion()
        {
            if (_interaccion == null) return;
            float y = _yInteraccion;
            if (_grupo.alpha > 0.01f) y = Mathf.Max(y, _panel.anchoredPosition.y + _panel.sizeDelta.y + 16f);
            if (!Mathf.Approximately(_interaccion.anchoredPosition.y, y))
                _interaccion.anchoredPosition = new Vector2(_interaccion.anchoredPosition.x, y);
        }

        private void Mostrar(Mensaje m)
        {
            _mostrando = true;
            _hasta = Time.time + m.Segundos;
            if (m.Voz != null)
            {
                if (_fuenteVoz == null) { _fuenteVoz = gameObject.AddComponent<AudioSource>(); _fuenteVoz.playOnAwake = false; }
                Sonido.ReproducirVoz(_fuenteVoz, m.Voz);
            }
            // Opciones > Accesibilidad > Subtítulos (GDD: Guardado y Configuración). Solo se ocultan los mensajes con voz:
            // los que no tienen voz son la única vía de la información y siempre se leen (GDD: Diálogos y Narrativa).
            _grupoVisible = m.Voz == null || Configuracion.Subtitulos;
            bool conRetrato = m.Retrato != null;
            _marcoRetrato.gameObject.SetActive(conRetrato);
            if (conRetrato) _retrato.sprite = m.Retrato;
            float x = conRetrato ? 178f : Margen;
            float ancho = conRetrato ? AnchoTexto : AnchoPanel - 2f * Margen;
            // Opciones > Accesibilidad > Tamaño de texto: el panel crece con el texto, así que basta con cambiar el cuerpo.
            float escala = Configuracion.TextoGrande ? HUD.FactorTextoGrande : 1f;
            _hablante.fontSize = 14f * escala;
            _texto.fontSize = 24f * escala;
            _hablante.text = m.Hablante.ToUpperInvariant();
            _texto.text = m.Texto;
            // Nombre y texto forman un bloque centrado en vertical, con el mismo margen arriba y abajo. Con retrato el
            // panel mide al menos lo que el retrato (172 px, el diseño); sin él, solo lo que ocupa el texto.
            float altoTexto = _texto.GetPreferredValues(m.Texto, ancho, 0f).y;
            float bloque = AltoHablante + SeparacionTexto + altoTexto;
            float alto = Mathf.Max(conRetrato ? AltoMinimo : 0f, bloque + 2f * Margen);
            float arriba = (alto - bloque) * 0.5f;
            _hablante.rectTransform.anchoredPosition = new Vector2(x, -arriba);
            _hablante.rectTransform.sizeDelta = new Vector2(ancho, AltoHablante);
            _texto.rectTransform.anchoredPosition = new Vector2(x, -(arriba + AltoHablante + SeparacionTexto));
            _texto.rectTransform.sizeDelta = new Vector2(ancho, altoTexto + 4f);
            _panel.sizeDelta = new Vector2(AnchoPanel, alto);
        }

        private void Construir()
        {
            var lienzo = _hud.Lienzo != null ? _hud.Lienzo : (RectTransform)transform;
            TMP_FontAsset inter = _hud.EnlaceTexto != null ? _hud.EnlaceTexto.font : null;
            var etiqueta = transform.Find("VidaEtiqueta");
            TMP_FontAsset interBold = etiqueta != null && etiqueta.GetComponent<TMP_Text>() != null ? etiqueta.GetComponent<TMP_Text>().font : inter;

            _panel = new GameObject("Comunicacion", typeof(RectTransform), typeof(CanvasGroup), typeof(Image)).GetComponent<RectTransform>();
            _panel.SetParent(lienzo, false);
            // Anclado abajo al centro y centrado en la pantalla: en 1920 × 1080 va de x 480 a 1440. La munición y la recarga,
            // ancladas abajo a la derecha, empiezan después.
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 0f);
            _panel.sizeDelta = new Vector2(AnchoPanel, AltoMinimo);
            _panel.anchoredPosition = new Vector2(0f, 28f);
            var fondo = _panel.GetComponent<Image>(); fondo.color = Fondo; fondo.raycastTarget = false;
            Marco(_panel, Borde, 1f);
            _grupo = _panel.GetComponent<CanvasGroup>(); _grupo.alpha = 0f; _grupo.blocksRaycasts = false; _grupo.interactable = false;

            _marcoRetrato = Hijo(_panel, "Retrato", new Vector2(130f, 130f), new Vector2(20f, -20f));
            _retrato = _marcoRetrato.gameObject.AddComponent<Image>(); _retrato.preserveAspect = true; _retrato.raycastTarget = false;
            Marco(_marcoRetrato, RojoInstitucional, 1.5f);

            _hablante = Texto(_panel, "Hablante", interBold, 14, HUD.Rojo);
            _hablante.characterSpacing = 4f;
            _texto = Texto(_panel, "Texto", inter, 24, HUD.Blanco);
            _texto.textWrappingMode = TextWrappingModes.Normal;
        }

        private static RectTransform Hijo(RectTransform padre, string nombre, Vector2 tam, Vector2 pos)
        {
            var r = new GameObject(nombre, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(padre, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.sizeDelta = tam; r.anchoredPosition = pos;
            return r;
        }

        private static TMP_Text Texto(RectTransform padre, string nombre, TMP_FontAsset fuente, float tam, Color color)
        {
            var t = Hijo(padre, nombre, new Vector2(AnchoTexto, 30f), Vector2.zero).gameObject.AddComponent<TextMeshProUGUI>();
            if (fuente != null) t.font = fuente;
            t.fontSize = tam; t.color = color; t.raycastTarget = false;
            t.alignment = TextAlignmentOptions.TopLeft; t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        private static void Marco(RectTransform r, Color c, float grosor)
        {
            for (int i = 0; i < 4; i++)
            {
                var l = new GameObject("Borde" + i, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                l.SetParent(r, false);
                bool horizontal = i < 2;
                l.anchorMin = horizontal ? new Vector2(0, i) : new Vector2(i - 2, 0);
                l.anchorMax = horizontal ? new Vector2(1, i) : new Vector2(i - 2, 1);
                l.pivot = horizontal ? new Vector2(0.5f, i) : new Vector2(i - 2, 0.5f);
                l.anchoredPosition = Vector2.zero; l.sizeDelta = horizontal ? new Vector2(0, grosor) : new Vector2(grosor, 0);
                var img = l.GetComponent<Image>(); img.color = c; img.raycastTarget = false;
            }
        }
    }
}
