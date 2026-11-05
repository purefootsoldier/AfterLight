using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AfterLight
{
    // Mejoras elegidas en el HUD, arriba a la derecha bajo nivel, cristales y racha (donde estaba la píldora de prueba
    // «POTENCIADORES +15% DAÑO», que todavía no tenía sistema). Cada carta elegida añade su icono en una casilla con el
    // nivel que lleva; al subirla de nuevo la casilla destella y el número sube. Al llegar a su máximo el número pasa a
    // ámbar. Hasta 9 por fila; si hay más, sigue debajo.
    // Lo añade el HUD al empezar y construye sus elementos solo: no hace falta rehacer el prefab del HUD.
    public class MejorasHUD : MonoBehaviour
    {
        [Tooltip("Esquina superior izquierda de la fila, en el diseño de 1920 × 1080 (la de «Potenciadores»)")]
        public Vector2 Posicion = new Vector2(1444f, 192f);
        public float Casilla = 40f, Separacion = 6f;
        public int PorFila = 9;

        private class Ficha
        {
            public RectTransform Raiz;
            public Image Fondo, Icono, Insignia;
            public Image[] Borde;
            public TMP_Text Nivel;
            public float Destello = -10f;
        }

        private HUD _hud;
        private UpgradeSystem _mejoras;
        private RectTransform _fila;
        private TMP_Text _vacio;
        private TMP_FontAsset _negrita;
        private readonly List<UpgradeData> _orden = new List<UpgradeData>();
        private readonly Dictionary<UpgradeData, Ficha> _fichas = new Dictionary<UpgradeData, Ficha>();

        private static readonly Color FondoCasilla = new Color32(0x0E, 0x0E, 0x0E, 0xFF);
        private static readonly Color BordeCasilla = new Color32(0x30, 0x30, 0x30, 0xFF);
        private static readonly Color RojoInst = new Color32(0xB5, 0x2D, 0x3A, 0xFF);

        private void Awake()
        {
            _hud = GetComponent<HUD>();
            var t = transform;
            // El título pasa a «MEJORAS» y la píldora de prueba se oculta.
            var titulo = t.Find("PotenciadoresEtiqueta");
            if (titulo != null && titulo.TryGetComponent(out TMP_Text tt)) tt.text = "MEJORAS";
            var pildora = t.Find("Potenciador");
            if (pildora != null) pildora.gameObject.SetActive(false);
            var etiqueta = t.Find("VidaEtiqueta");
            _negrita = etiqueta != null && etiqueta.TryGetComponent(out TMP_Text et) ? et.font : null;

            _fila = new GameObject("Mejoras", typeof(RectTransform)).GetComponent<RectTransform>();
            _fila.SetParent(t, false);
            _fila.anchorMin = _fila.anchorMax = _fila.pivot = new Vector2(0f, 1f);
            _fila.anchoredPosition = new Vector2(Posicion.x, -Posicion.y);
            _fila.sizeDelta = new Vector2(PorFila * (Casilla + Separacion), Casilla);

            _vacio = Nodo(_fila, "Ninguna", new Vector2(120f, -12f), new Vector2(240f, 20f)).gameObject.AddComponent<TextMeshProUGUI>();
            if (_hud.EnlaceTexto != null) _vacio.font = _hud.EnlaceTexto.font;
            _vacio.text = "Ninguna todavía"; _vacio.fontSize = 14; _vacio.color = HUD.Gris; _vacio.raycastTarget = false;
            _vacio.alignment = TextAlignmentOptions.MidlineLeft; _vacio.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private void Start()
        {
            _mejoras = FindAnyObjectByType<UpgradeSystem>();
            if (_mejoras != null) _mejoras.MejoraElegida += AlElegir;
        }

        private void OnDestroy()
        {
            if (_mejoras != null) _mejoras.MejoraElegida -= AlElegir;
        }

        private void AlElegir(UpgradeData carta, int nivel)
        {
            if (!_fichas.TryGetValue(carta, out var f))
            {
                f = Crear(carta);
                _fichas[carta] = f;
                _orden.Add(carta);
                Colocar();
            }
            bool maximo = nivel >= carta.NivelMaximo;
            f.Nivel.text = maximo ? "MAX" : nivel.ToString();
            f.Insignia.color = maximo ? HUD.Ambar : RojoInst;
            f.Nivel.color = maximo ? Color.black : HUD.Blanco;
            f.Insignia.gameObject.SetActive(nivel > 1 || maximo);
            float ancho = maximo ? 28f : 16f;
            f.Insignia.rectTransform.sizeDelta = new Vector2(ancho, 13f);
            f.Nivel.rectTransform.sizeDelta = new Vector2(ancho, 13f);
            f.Destello = Time.unscaledTime;
            _vacio.gameObject.SetActive(false);
        }

        private void Colocar()
        {
            for (int i = 0; i < _orden.Count; i++)
            {
                int col = i % PorFila, fila = i / PorFila;
                _fichas[_orden[i]].Raiz.anchoredPosition = new Vector2(col * (Casilla + Separacion) + Casilla / 2f, -fila * (Casilla + Separacion) - Casilla / 2f);
            }
        }

        // Al aparecer o subir de nivel: crece y vuelve, con el borde en blanco que se apaga.
        private void Update()
        {
            foreach (var f in _fichas.Values)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - f.Destello) / 0.45f);
                float pop = 1f + 0.35f * (1f - t) * (1f - t);
                f.Raiz.localScale = Vector3.one * pop;
                var c = Color.Lerp(HUD.Blanco, BordeCasilla, t);
                foreach (var b in f.Borde) b.color = c;
            }
        }

        private Ficha Crear(UpgradeData carta)
        {
            var f = new Ficha();
            f.Raiz = Nodo(_fila, carta.Id, Vector2.zero, new Vector2(Casilla, Casilla));
            f.Raiz.anchorMin = f.Raiz.anchorMax = new Vector2(0f, 1f);
            f.Fondo = f.Raiz.gameObject.AddComponent<Image>(); f.Fondo.color = FondoCasilla; f.Fondo.raycastTarget = false;
            f.Borde = Marco(f.Raiz);

            f.Icono = Nodo(f.Raiz, "Icono", Vector2.zero, new Vector2(Casilla - 10f, Casilla - 10f)).gameObject.AddComponent<Image>();
            f.Icono.rectTransform.anchorMin = f.Icono.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            f.Icono.sprite = carta.Icono; f.Icono.preserveAspect = true; f.Icono.color = HUD.Rojo; f.Icono.raycastTarget = false;
            f.Icono.enabled = carta.Icono != null;

            // Insignia con el nivel en la esquina inferior derecha.
            var ins = Nodo(f.Raiz, "Nivel", Vector2.zero, new Vector2(20f, 13f));
            ins.anchorMin = ins.anchorMax = ins.pivot = new Vector2(1f, 0f);
            ins.anchoredPosition = new Vector2(3f, -3f);
            f.Insignia = ins.gameObject.AddComponent<Image>(); f.Insignia.raycastTarget = false;
            f.Nivel = Nodo(ins, "Texto", Vector2.zero, new Vector2(20f, 13f)).gameObject.AddComponent<TextMeshProUGUI>();
            f.Nivel.rectTransform.anchorMin = f.Nivel.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            if (_negrita != null) f.Nivel.font = _negrita;
            f.Nivel.fontSize = 10; f.Nivel.alignment = TextAlignmentOptions.Center; f.Nivel.raycastTarget = false;
            f.Nivel.textWrappingMode = TextWrappingModes.NoWrap;
            return f;
        }

        private static RectTransform Nodo(Transform padre, string nombre, Vector2 pos, Vector2 tam)
        {
            var r = new GameObject(nombre, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(padre, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = pos; r.sizeDelta = tam;
            r.pivot = new Vector2(0.5f, 0.5f);
            return r;
        }

        private static Image[] Marco(RectTransform r)
        {
            var lados = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                var l = new GameObject("Borde" + i, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                l.SetParent(r, false);
                bool horizontal = i < 2;
                l.anchorMin = horizontal ? new Vector2(0, i) : new Vector2(i - 2, 0);
                l.anchorMax = horizontal ? new Vector2(1, i) : new Vector2(i - 2, 1);
                l.pivot = horizontal ? new Vector2(0.5f, i) : new Vector2(i - 2, 0.5f);
                l.anchoredPosition = Vector2.zero; l.sizeDelta = horizontal ? new Vector2(0, 1) : new Vector2(1, 0);
                var img = l.GetComponent<Image>(); img.color = BordeCasilla; img.raycastTarget = false;
                lados[i] = img;
            }
            return lados;
        }
    }
}
