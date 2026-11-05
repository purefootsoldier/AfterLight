using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AfterLight
{
    public enum EstadoGenerador { Operativo, Reparando, Averiado }

    // HUD de la partida (GDD: Interfaz Visual > HUD). La munición, la recarga y la mira usan datos reales del jugador.
    // Vida, batería, generadores, reloj del Ascendido, nivel, cristales, racha y potenciadores todavía no tienen
    // sistema: muestran los «Valores de prueba» del Inspector (los del diseño) hasta que esos sistemas llamen a Set*.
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

        private void Awake()
        {
            Actual = this;
            if (Combate == null) Combate = FindAnyObjectByType<PlayerCombat>();
            if (Enlace) Enlace.alpha = 0f;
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
            if (Generadores == null || indice >= Generadores.Length) return;
            var g = Generadores[indice];
            Color c = estado == EstadoGenerador.Operativo ? Verde : estado == EstadoGenerador.Reparando ? Rosa : Rojo;
            if (g.Nombre) g.Nombre.text = nombre;
            if (g.Estado) { g.Estado.text = estado == EstadoGenerador.Operativo ? "OPERATIVO" : estado == EstadoGenerador.Reparando ? "REPARANDO" : "AVERIADO"; g.Estado.color = c; }
            if (g.Porcentaje) g.Porcentaje.text = $"{porcentaje}%";
            if (g.Rayo) g.Rayo.color = estado == EstadoGenerador.Reparando ? Blanco : c;
            if (g.Barra) g.Barra.sizeDelta = new Vector2(g.AnchoBarra * Mathf.Clamp01(porcentaje / 100f), g.Barra.sizeDelta.y);
            if (g.BarraImagen) g.BarraImagen.color = estado == EstadoGenerador.Reparando ? Rosa : Blanco;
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

        public void MostrarEnlace(string texto, float segundos = 6f)
        {
            if (EnlaceTexto) EnlaceTexto.text = texto;
            _enlaceHasta = Time.unscaledTime + segundos;
        }

        // ---------- Datos reales ----------
        private void Update()
        {
            Cursor.visible = Juego.EntradaBloqueada;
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

            if (Enlace)
            {
                float objetivo = Time.unscaledTime < _enlaceHasta ? 1f : 0f;
                Enlace.alpha = Mathf.MoveTowards(Enlace.alpha, objetivo, Time.unscaledDeltaTime * 2f);
            }
        }

        private void OnDisable() => Cursor.visible = true;
    }
}
