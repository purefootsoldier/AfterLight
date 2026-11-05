using System;
using UnityEngine;

namespace AfterLight
{
    // Sistema de progresión (GDD: Diseño > Economía y Recursos; Contenido > Objetos y Coleccionables > Cristal).
    // - Cada enemigo eliminado suelta cristales (1 por Cáscara) y suma 1 a la racha.
    // - La racha cuenta eliminaciones seguidas sin recibir daño: un golpe la vuelve a cero.
    // - Al juntar los cristales del nivel (5 el primero y 3 más por cada siguiente) se abre «Elige una mejora» con la
    //   partida en pausa. Al confirmar se aplica la carta, se sube de nivel y el contador vuelve a cero, sobrantes incluidos.
    // Va en el Jugador y pinta nivel, cristales y racha en el HUD.
    [RequireComponent(typeof(UpgradeSystem))]
    public class ProgressionSystem : MonoBehaviour
    {
        public Cristal CristalPrefab;
        [Tooltip("Cristales para pasar del nivel 1 al 2")] public int CristalesPrimerNivel = 5;
        [Tooltip("Cristales extra que pide cada nivel siguiente")] public int IncrementoPorNivel = 3;
        [Tooltip("Metros. Prototipo: 1.5 (AfterLight_Stats.xlsx, hoja del prototipo)")] public float RadioRecoleccion = 1.5f;

        public int Nivel { get; private set; } = 1;
        public int Cristales { get; private set; }
        public int Racha { get; private set; }
        public int Necesarios => CristalesPrimerNivel + IncrementoPorNivel * (Nivel - 1);
        public float RadioExtra { get; set; }                     // CAR-020 Recolector magnético
        public float Radio => RadioRecoleccion + RadioExtra;
        public bool EsperandoMejora { get; private set; }

        public static ProgressionSystem Actual { get; private set; }
        public event Action<int> NivelSubido;

        private UpgradeSystem _mejoras;

        private void Awake()
        {
            Actual = this;
            _mejoras = GetComponent<UpgradeSystem>();
            var vida = GetComponent<Health>();
            if (vida != null) vida.Damaged += (dano, _) => { if (dano > 0f) { Racha = 0; ActualizarHUD(); } };
        }

        private void OnEnable() => Cascara.Eliminada += AlEliminar;
        private void OnDisable() => Cascara.Eliminada -= AlEliminar;
        private void Start() => ActualizarHUD();

        private void AlEliminar(Cascara enemigo)
        {
            Racha++;
            if (CristalPrefab != null)
            {
                for (int i = 0; i < enemigo.Cristales; i++)
                {
                    // Varios cristales se reparten un poco alrededor del cuerpo.
                    Vector2 r = enemigo.Cristales > 1 ? UnityEngine.Random.insideUnitCircle * 0.6f : Vector2.zero;
                    Instantiate(CristalPrefab, enemigo.transform.position + new Vector3(r.x, 0f, r.y), Quaternion.identity);
                }
            }
            ActualizarHUD();
        }

        public void SumarCristales(int cantidad)
        {
            if (cantidad <= 0) return;
            Cristales += cantidad;
            ActualizarHUD();
            if (Cristales >= Necesarios) AbrirSeleccion();
        }

        private void AbrirSeleccion()
        {
            if (EsperandoMejora || Juego.PartidaTerminada) return;
            var opciones = _mejoras.Sortear();
            var pantalla = PantallaMejoras.Actual;
            if (opciones.Count == 0 || pantalla == null)
            {
                // Sin cartas que ofrecer (todas al máximo) o sin pantalla: sube igualmente de nivel.
                SubirNivel();
                return;
            }
            EsperandoMejora = true;
            pantalla.Abrir(opciones, _mejoras, Elegida);
        }

        private void Elegida(UpgradeData carta)
        {
            EsperandoMejora = false;
            _mejoras.Aplicar(carta);
            SubirNivel();
        }

        private void SubirNivel()
        {
            Nivel++;
            Cristales = 0;
            ActualizarHUD();
            NivelSubido?.Invoke(Nivel);
        }

        private void ActualizarHUD()
        {
            var hud = HUD.Actual;
            if (hud == null) return;
            // También en los «valores de prueba» del HUD: su Start (y el resumen de la pausa) usan estos campos.
            hud.NivelActual = Nivel; hud.CristalesActuales = Cristales; hud.CristalesNecesarios = Necesarios; hud.RachaActual = Racha;
            hud.SetProgreso(Nivel, Cristales, Necesarios, Racha);
        }
    }
}
