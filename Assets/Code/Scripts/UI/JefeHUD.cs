using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AfterLight
{
    // Barra del Ascendido (GDD: Interfaz Visual: «durante el combate final, la barra del Ascendido sustituye al reloj»;
    // Figma «HUD — Combate contra el Ascendido»): arriba al centro, el nombre en Kelly Slab 24, una barra roja de 640 px
    // y la vida «actual / máxima» debajo. Aparece con el jefe y se va cuando empieza su absorción.
    // También hace el fundido a negro que da paso a la Victoria. Lo añade el HUD al empezar y construye sus elementos solo.
    public class JefeHUD : MonoBehaviour
    {
        public static JefeHUD Actual { get; private set; }

        private const float AnchoBarra = 640f;
        private static readonly Color RojoInstitucional = new Color32(0xB5, 0x2D, 0x3A, 0xFF);

        private HUD _hud;
        private CanvasGroup _grupo;
        private TMP_Text _nombre, _valor;
        private RectTransform _relleno, _rastro;
        private Image _negro;
        private GameObject[] _reloj = new GameObject[0];
        private float _rastroFraccion = 1f;

        private void Awake()
        {
            Actual = this;
            _hud = GetComponent<HUD>();
            Construir();
            var reloj = new System.Collections.Generic.List<GameObject>();
            foreach (var nombre in new[] { "RelojEtiqueta", "Reloj", "RelojFondo", "RelojBarra" })
            {
                var r = transform.Find(nombre);
                if (r != null) reloj.Add(r.gameObject);
            }
            _reloj = reloj.ToArray();
        }

        private void OnDestroy() { if (Actual == this) Actual = null; }

        private void Construir()
        {
            var lienzo = _hud.Lienzo != null ? _hud.Lienzo : (RectTransform)transform;
            TMP_FontAsset kelly = _hud.Reloj != null ? _hud.Reloj.font : null;
            TMP_FontAsset inter = _hud.EnlaceTexto != null ? _hud.EnlaceTexto.font : null;

            var raiz = new GameObject("BarraAscendido", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            raiz.SetParent(lienzo, false);
            raiz.anchorMin = raiz.anchorMax = new Vector2(0.5f, 1f);
            raiz.pivot = new Vector2(0.5f, 1f);
            raiz.anchoredPosition = new Vector2(0f, -40f); raiz.sizeDelta = new Vector2(AnchoBarra, 90f);
            _grupo = raiz.GetComponent<CanvasGroup>(); _grupo.alpha = 0f; _grupo.blocksRaycasts = false; _grupo.interactable = false;

            // Centros a 58, 85 y 107 px desde arriba, como en el diseño de 1920 × 1080.
            _nombre = Texto(raiz, "Nombre", "ASCENDIDO", kelly != null ? kelly : inter, 24, HUD.Blanco, new Vector2(0f, -18f), 30f);
            var fondo = Rect(raiz, "Fondo", new Vector2(AnchoBarra, 10f), new Vector2(0f, -45f));
            fondo.gameObject.AddComponent<Image>().color = HUD.Vacio;
            _rastro = Rect(fondo, "Rastro", new Vector2(AnchoBarra, 10f), Vector2.zero, izquierda: true);
            _rastro.gameObject.AddComponent<Image>().color = HUD.Rosa;
            _relleno = Rect(fondo, "Relleno", new Vector2(AnchoBarra, 10f), Vector2.zero, izquierda: true);
            _relleno.gameObject.AddComponent<Image>().color = RojoInstitucional;
            _valor = Texto(raiz, "Valor", "", inter, 14, HUD.Gris, new Vector2(0f, -67f), 20f);

            // Negro a pantalla completa para el fundido final, por encima de todo el HUD.
            var negro = new GameObject("FundidoNegro", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            negro.SetParent(lienzo, false);
            negro.anchorMin = Vector2.zero; negro.anchorMax = Vector2.one; negro.offsetMin = negro.offsetMax = Vector2.zero;
            _negro = negro.GetComponent<Image>(); _negro.color = new Color(0f, 0f, 0f, 0f); _negro.raycastTarget = false;
            negro.SetAsLastSibling();
        }

        private void Update()
        {
            var a = Ascendido.Actual;
            bool visible = a != null && !a.Muerto && a.Estado != EstadoAscendido.Aparicion;
            _grupo.alpha = Mathf.MoveTowards(_grupo.alpha, visible ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            // La barra sustituye al reloj mientras dura el combate.
            bool reloj = a == null;
            foreach (var r in _reloj) if (r != null && r.activeSelf != reloj) r.SetActive(reloj);
            if (a == null || a.Health == null) return;

            float fraccion = a.Health.Fraction;
            _relleno.sizeDelta = new Vector2(AnchoBarra * fraccion, _relleno.sizeDelta.y);
            // El tramo perdido queda un momento en rosa y se va recortando.
            _rastroFraccion = Mathf.Max(fraccion, Mathf.MoveTowards(_rastroFraccion, fraccion, Time.deltaTime * 0.35f));
            _rastro.sizeDelta = new Vector2(AnchoBarra * _rastroFraccion, _rastro.sizeDelta.y);
            _nombre.text = a.Nombre;
            _valor.text = $"{Mathf.CeilToInt(a.Health.Current)} / {Mathf.CeilToInt(a.Health.MaxHealth)}";
        }

        public IEnumerator FundirANegro(float segundos)
        {
            for (float t = 0f; t < segundos; t += Time.unscaledDeltaTime)
            {
                _negro.color = new Color(0f, 0f, 0f, t / segundos);
                yield return null;
            }
            _negro.color = Color.black;
        }

        private static RectTransform Rect(RectTransform padre, string nombre, Vector2 tam, Vector2 pos, bool izquierda = false)
        {
            var r = new GameObject(nombre, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(padre, false);
            if (izquierda) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 0.5f); }
            else { r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f); r.pivot = new Vector2(0.5f, 0.5f); }
            r.sizeDelta = tam; r.anchoredPosition = pos;
            return r;
        }

        private static TMP_Text Texto(RectTransform padre, string nombre, string texto, TMP_FontAsset fuente, float tam, Color color, Vector2 pos, float alto)
        {
            var r = Rect(padre, nombre, new Vector2(AnchoBarra, alto), pos);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            if (fuente != null) t.font = fuente;
            t.text = texto; t.fontSize = tam; t.color = color; t.raycastTarget = false;
            t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }
    }
}
