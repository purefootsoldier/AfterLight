using UnityEngine;

namespace AfterLight
{
    // Estadística que modifica una carta. Cada una la aplica UpgradeSystem sobre su objetivo (jugador, arma, linterna...).
    public enum UpgradeStat
    {
        VidaMaxima, ReduccionDano, Invulnerabilidad,
        CapacidadBateria, ConsumoLinternaEncendida, ConsumoLinternaApagada, MargenBateriaVacia,
        AlcanceLinterna, AperturaHaz, DanoPorLuz, PersistenciaDebilidad,
        DanoArma, Cadencia, TiempoRecarga, Cargador, AlcanceArma,
        Velocidad, VelocidadApuntando,
        VelocidadReparacion, RadioRecoleccion, CuracionGenerador,
        IntegridadGenerador, RecargaGenerador,          // GEN-001 y GEN-002 (al final: no cambia el número de las demás)
    }

    // Carta de mejora (GDD: Contenido > Objetos y Coleccionables > Mejora; catálogo en AfterLight_Stats.xlsx).
    // Los efectos son aditivos por nivel; los porcentajes se calculan sobre la estadística base sin mejoras.
    [CreateAssetMenu(menuName = "AfterLight/Carta de mejora", fileName = "CAR-000")]
    public class UpgradeData : ScriptableObject
    {
        public string Id = "CAR-000";
        public string Nombre;
        [Tooltip("Supervivencia, Batería, Linterna, Combate, Movimiento o Interacción")]
        public string Categoria;
        public Sprite Icono;
        public UpgradeStat Stat;
        [Tooltip("Valor que suma cada nivel. Los porcentajes van de 0 a 1 (0.1 = 10 %); las reducciones, en negativo")]
        public float ValorPorNivel;
        [Range(1, 5)] public int NivelMaximo = 5;
        [Tooltip("Efecto por nivel tal como se lee en la carta. {0} se sustituye por el valor")]
        public string Efecto = "{0}";
        [Tooltip("Desmarcada no se ofrece: su sistema todavía no existe en el prototipo (batería, generadores) o el GDD la excluye")]
        public bool Disponible = true;

        public string TextoEfecto => Efecto.Replace("{0}", ValorTexto());

        private string ValorTexto()
        {
            bool porcentaje = Stat == UpgradeStat.ReduccionDano || Stat == UpgradeStat.DanoPorLuz || Stat == UpgradeStat.DanoArma
                              || Stat == UpgradeStat.Cadencia || Stat == UpgradeStat.TiempoRecarga
                              || Stat == UpgradeStat.ConsumoLinternaEncendida || Stat == UpgradeStat.ConsumoLinternaApagada;
            float v = porcentaje ? ValorPorNivel * 100f : ValorPorNivel;
            string signo = v >= 0f ? "+" : "−";
            string num = Mathf.Abs(v).ToString(Mathf.Approximately(v, Mathf.Round(v)) ? "0" : "0.##", System.Globalization.CultureInfo.InvariantCulture);
            return signo + num + (porcentaje ? "%" : "");
        }
    }
}
