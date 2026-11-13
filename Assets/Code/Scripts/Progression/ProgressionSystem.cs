using System;
using UnityEngine;

namespace AfterLight
{
    // Sistema de progresión (GDD: Diseño > Economía y Recursos; Contenido > Objetos y Coleccionables > Cristal).
    // - Cada enemigo eliminado suelta cristales (1 por Cáscara) y suma 1 a la racha.
    // - La racha cuenta eliminaciones seguidas sin recibir daño: un golpe la vuelve a cero.
    // - Al juntar los cristales del nivel (5 el primero y 3 más por cada siguiente) se abre «Elige una mejora» con la
    //   partida en pausa. Al confirmar se aplica la carta, se sube de nivel y el contador vuelve a cero, sobrantes incluidos.
    // - Potenciadores de racha (GDD: Economía y Recursos > Rachas y potenciadores): al llegar a 5, 10 y 20 eliminaciones
    //   se activan +15 % de daño, +15 % de cadencia y +10 % de velocidad al correr. Se acumulan y duran mientras dure la
    //   racha: recibir daño los anula todos.
    // Va en el Jugador y pinta nivel, cristales, racha y potenciadores en el HUD.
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

        [Header("Potenciadores de racha")]
        [Tooltip("Eliminaciones seguidas sin recibir daño para cada potenciador")] public int RachaDano = 5, RachaCadencia = 10, RachaVelocidad = 20;
        [Tooltip("Fracción que suma cada potenciador sobre la estadística base (0.15 = +15 %)")]
        public float BonoDano = 0.15f, BonoCadencia = 0.15f, BonoVelocidad = 0.10f;

        public static ProgressionSystem Actual { get; private set; }
        public event Action<int> NivelSubido;

        private UpgradeSystem _mejoras;

        private void Awake()
        {
            Actual = this;
            _mejoras = GetComponent<UpgradeSystem>();
            var vida = GetComponent<Health>();
            if (vida != null) vida.Damaged += (dano, _) => { if (dano > 0f && Racha > 0) { Racha = 0; ActualizarPotenciadores(); ActualizarHUD(); } };
        }

        private void OnEnable() => Cascara.Eliminada += AlEliminar;
        private void OnDisable() => Cascara.Eliminada -= AlEliminar;
        private void Start() => ActualizarHUD();

        private void AlEliminar(Cascara enemigo)
        {
            Racha++;
            ActualizarPotenciadores();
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

        private void ActualizarPotenciadores()
        {
            bool dano = Racha >= RachaDano, cadencia = Racha >= RachaCadencia, velocidad = Racha >= RachaVelocidad;
            _mejoras.SetPotenciadores(dano ? BonoDano : 0f, cadencia ? BonoCadencia : 0f, velocidad ? BonoVelocidad : 0f);
            var partes = new System.Collections.Generic.List<string>();
            if (dano) partes.Add($"+{BonoDano * 100f:0}% DAÑO");
            if (cadencia) partes.Add($"+{BonoCadencia * 100f:0}% CADENCIA");
            if (velocidad) partes.Add($"+{BonoVelocidad * 100f:0}% VELOCIDAD");
            if (HUD.Actual != null) HUD.Actual.SetPotenciadores(string.Join("  ·  ", partes));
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
