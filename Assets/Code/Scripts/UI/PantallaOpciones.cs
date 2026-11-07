using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterLight
{
    // Pantalla «Configuración / Opciones» (GDD: UI y Menús). Se abre desde el menú principal y desde la pausa:
    // PantallaOpciones.Abrir(alCerrar). Vive en Resources/UI. Funciona con el tiempo detenido.
    // ↑ ↓ (W S) eligen el ajuste, ← → (A D) cambian su valor, Enter cambia los de sí/no o vuelve, ESC vuelve.
    // Los controles solo se muestran: la reasignación está por definir.
    public class PantallaOpciones : MonoBehaviour
    {
        public static PantallaOpciones Abierta { get; private set; }
        public static int FrameCerrado { get; private set; } = -1;

        public AjusteOpcion[] Ajustes = new AjusteOpcion[0];
        public OpcionMenu Volver;
        [Tooltip("Separador de la resolución; «×» si la fuente lo tiene")] public string SeparadorResolucion = " × ";
        public float Paso = 0.1f;

        private Action _alCerrar;
        private int _actual;
        private int _frameAbierta;
        private readonly List<Vector2Int> _resoluciones = new List<Vector2Int>();

        public static void Abrir(Action alCerrar)
        {
            var prefab = Resources.Load<PantallaOpciones>("UI/PantallaOpciones");
            if (prefab == null)
            {
                Debug.LogWarning("[Opciones] Falta Resources/UI/PantallaOpciones. Ejecuta AfterLight > Construir opciones y créditos.");
                alCerrar?.Invoke();
                return;
            }
            var p = Instantiate(prefab);
            p.name = prefab.name;
            p._alCerrar = alCerrar;
            Abierta = p;
        }

        private void Start()
        {
            _frameAbierta = Time.frameCount;     // la tecla que abrió la pantalla no cambia nada en el mismo fotograma
            foreach (var a in Ajustes) if (a != null) a.Pantalla = this;
            if (Volver != null)
            {
                Volver.AlPasar = _ => Seleccionar(Ajustes.Length);
                Volver.AlElegir.AddListener(Cerrar);
            }
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (!_resoluciones.Contains(v)) _resoluciones.Add(v);
            }
            Refrescar();
            Seleccionar(0);
        }

        private void OnDestroy()
        {
            if (Abierta == this) Abierta = null;
        }

        private void Update()
        {
            if (Time.frameCount == _frameAbierta) return;
            var kb = Keyboard.current; var pad = Gamepad.current;
            bool P(Func<Keyboard, bool> k, Func<Gamepad, bool> g) => kb != null && k(kb) || pad != null && g(pad);
            if (P(k => k.escapeKey.wasPressedThisFrame, g => g.buttonEast.wasPressedThisFrame || g.startButton.wasPressedThisFrame)) { Cerrar(); return; }
            if (P(k => k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame, g => g.dpad.up.wasPressedThisFrame)) Seleccionar(_actual - 1);
            if (P(k => k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame, g => g.dpad.down.wasPressedThisFrame)) Seleccionar(_actual + 1);
            bool enVolver = _actual >= Ajustes.Length;
            if (!enVolver && P(k => k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame, g => g.dpad.left.wasPressedThisFrame)) Cambiar(Ajustes[_actual], -1);
            if (!enVolver && P(k => k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame, g => g.dpad.right.wasPressedThisFrame)) Cambiar(Ajustes[_actual], +1);
            if (P(k => k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame, g => g.buttonSouth.wasPressedThisFrame))
            {
                if (enVolver) Cerrar();
                else if (!Ajustes[_actual].TieneBarra) Cambiar(Ajustes[_actual], +1);
            }
        }

        public void Seleccionar(AjusteOpcion a) => Seleccionar(Array.IndexOf(Ajustes, a));

        // 0..Ajustes.Length-1 son los ajustes; Ajustes.Length es Volver. Da la vuelta en los extremos.
        public void Seleccionar(int i)
        {
            int n = Ajustes.Length + 1;
            _actual = ((i % n) + n) % n;
            for (int k = 0; k < Ajustes.Length; k++) if (Ajustes[k] != null) Ajustes[k].MostrarSeleccion(k == _actual);
            if (Volver != null) Volver.MostrarSeleccion(_actual == Ajustes.Length);
        }

        public void Cerrar()
        {
            if (FrameCerrado == Time.frameCount) return;
            FrameCerrado = Time.frameCount;      // la pausa no debe tomar este mismo ESC como «reanudar»
            Abierta = null;
            Destroy(gameObject);
            var alCerrar = _alCerrar; _alCerrar = null;
            alCerrar?.Invoke();
        }

        public void FijarBarra(AjusteOpcion a, float t)
        {
            Seleccionar(a);
            t = Mathf.Round(t / Paso) * Paso;
            switch (a.Clave)
            {
                case "VolumenGeneral": Configuracion.SetVolumenGeneral(t); break;
                case "Musica": Configuracion.SetMusica(t); break;
                case "Efectos": Configuracion.SetEfectos(t); break;
                case "Voces": Configuracion.SetVoces(t); break;
                case "Brillo": Configuracion.SetBrillo(t); break;
            }
            Refrescar();
        }

        public void Cambiar(AjusteOpcion a, int dir)
        {
            if (a == null) return;
            Seleccionar(a);
            float d = dir * Paso;
            switch (a.Clave)
            {
                case "VolumenGeneral": Configuracion.SetVolumenGeneral(Redondear(Configuracion.VolumenGeneral + d)); break;
                case "Musica": Configuracion.SetMusica(Redondear(Configuracion.Musica + d)); break;
                case "Efectos": Configuracion.SetEfectos(Redondear(Configuracion.Efectos + d)); break;
                case "Voces": Configuracion.SetVoces(Redondear(Configuracion.Voces + d)); break;
                case "Brillo": Configuracion.SetBrillo(Redondear(Configuracion.Brillo + d)); break;
                case "PantallaCompleta": Configuracion.SetPantallaCompleta(!Configuracion.PantallaCompleta); break;
                case "FiltroVHS": Configuracion.SetFiltroVHS(!Configuracion.FiltroVHS); break;
                case "Subtitulos": Configuracion.SetSubtitulos(!Configuracion.Subtitulos); break;
                case "TamanoTexto": Configuracion.SetTextoGrande(!Configuracion.TextoGrande); break;
                case "Resolucion":
                    if (_resoluciones.Count > 0)
                    {
                        int i = _resoluciones.IndexOf(new Vector2Int(Screen.width, Screen.height));
                        i = i < 0 ? _resoluciones.Count - 1 : ((i + dir) % _resoluciones.Count + _resoluciones.Count) % _resoluciones.Count;
                        Configuracion.SetResolucion(_resoluciones[i].x, _resoluciones[i].y);
                        _resolucionPedida = _resoluciones[i];
                    }
                    break;
            }
            Refrescar();
        }

        // Screen.width no cambia hasta el fotograma siguiente: se muestra la resolución pedida.
        private Vector2Int? _resolucionPedida;

        private static float Redondear(float v) => Mathf.Clamp01(Mathf.Round(v * 10f) / 10f);

        private void Refrescar()
        {
            foreach (var a in Ajustes)
            {
                if (a == null) continue;
                switch (a.Clave)
                {
                    case "VolumenGeneral": Porcentaje(a, Configuracion.VolumenGeneral); break;
                    case "Musica": Porcentaje(a, Configuracion.Musica); break;
                    case "Efectos": Porcentaje(a, Configuracion.Efectos); break;
                    case "Voces": Porcentaje(a, Configuracion.Voces); break;
                    case "Brillo": Porcentaje(a, Configuracion.Brillo); break;
                    case "PantallaCompleta": a.Valor.text = Configuracion.PantallaCompleta ? "SÍ" : "NO"; break;
                    case "FiltroVHS": a.Valor.text = Configuracion.FiltroVHS ? "VHS" : "NO"; break;
                    case "Subtitulos": a.Valor.text = Configuracion.Subtitulos ? "SÍ" : "NO"; break;
                    case "TamanoTexto": a.Valor.text = Configuracion.TextoGrande ? "GRANDE" : "NORMAL"; break;
                    case "Resolucion":
                        var r = _resolucionPedida ?? new Vector2Int(Screen.width, Screen.height);
                        a.Valor.text = r.x + SeparadorResolucion + r.y;
                        break;
                }
            }
        }

        private static void Porcentaje(AjusteOpcion a, float v)
        {
            a.Valor.text = Mathf.RoundToInt(v * 100f) + "%";
            a.SetBarra(v);
        }
    }
}
