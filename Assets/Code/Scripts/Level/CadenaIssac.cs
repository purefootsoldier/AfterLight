using UnityEngine;

namespace AfterLight
{
    // Etapas de la cadena opcional de Issac (GDD: Misiones y Desafíos > Cadena opcional de Issac).
    public enum EtapaIssac { SinContacto, LoSabian, FueraDeSuAlcance, Completa }

    // Cadena opcional de Issac:
    // 1. «Una voz entre los restos»: recuperar el registro de Lucía Ferrán establece el contacto.
    // 2. «Lo sabían»: recuperar los registros de Julián Ocampo, Rodrigo Valcárcel y Beatriz Alcázar, en cualquier orden;
    //    los recogidos antes de la petición cuentan. Al tener los tres se comparten solos con Issac.
    // 3. «Fuera de su alcance»: preparar la copia en la terminal del Archivo (TerminalIssac), con su generador operativo.
    // Completarla no da una victoria inmediata: al derrotar al Ascendido, RelojPartida muestra «Ni uno más».
    // Las peticiones no detienen el reloj y pueden seguirse durante el combate final (el GDD lo deja por definir).
    // Las frases de Issac que no están en el GDD son propuestas del prototipo.
    public class CadenaIssac : MonoBehaviour
    {
        public static CadenaIssac Actual { get; private set; }
        public static bool Completa => Actual != null && Actual.Etapa == EtapaIssac.Completa;

        public string Nombre = "Issac Ferrer";
        public Sprite Retrato;
        [Tooltip("Registro que establece el contacto")] public string RegistroContacto = "lucia_ferran";
        [Tooltip("Registros que pide en «Lo sabían»")] public string[] RegistrosPruebas = { "julian_ocampo", "rodrigo_valcarcel", "beatriz_alcazar" };
        public TerminalIssac Terminal;

        [Header("Frases")]
        [TextArea] public string[] Contacto =
        {
            "Antes de que sigas, necesito saber qué te dijeron sobre este lugar.",
            "Busca los informes originales. No te pido que me creas; te pido que los leas.",
        };
        [TextArea] public string PeticionPruebas =
            "Necesito tres archivos: los informes que llevaba el cabo Ocampo, la cronología del mayor Valcárcel y las órdenes de la comandante Alcázar.";
        [TextArea] public string PruebaRecibida = "Recibido el archivo de {0}. Faltan {1}.";
        [TextArea] public string PruebasCompletas = "Con esto basta: siguieron enviando gente después de conocer los riesgos.";
        [TextArea] public string PeticionTerminal =
            "Guardarlo aquí no sirve de nada. Hay una terminal de comunicaciones en el Archivo; prepara desde ahí una copia.";
        [TextArea] public string TerminalLista = "La copia está preparada. En cuanto salgas, la sacaré de aquí.";

        public EtapaIssac Etapa { get; private set; } = EtapaIssac.SinContacto;
        public int PruebasReunidas { get { int n = 0; foreach (var id in RegistrosPruebas) { var r = Registro.Buscar(id); if (r != null && r.EstaRecuperado) n++; } return n; } }

        private void Awake() => Actual = this;
        private void OnEnable() => Registro.Recuperado += AlRecuperar;
        private void OnDisable() => Registro.Recuperado -= AlRecuperar;
        private void OnDestroy() { if (Actual == this) Actual = null; }

        private void AlRecuperar(Registro r)
        {
            var com = ComunicacionHUD.Actual;
            if (com != null) com.Encolar(r.Encabezado, r.Texto);

            if (Etapa == EtapaIssac.SinContacto && r.Id == RegistroContacto)
            {
                Etapa = EtapaIssac.LoSabian;
                foreach (var frase in Contacto) Issac(frase);
                Issac(PeticionPruebas);
                RevisarPruebas();          // las recogidas antes de la petición cuentan
                return;
            }
            if (Etapa == EtapaIssac.LoSabian && System.Array.IndexOf(RegistrosPruebas, r.Id) >= 0)
            {
                int faltan = RegistrosPruebas.Length - PruebasReunidas;
                if (faltan > 0) Issac(string.Format(PruebaRecibida, r.Autor, faltan));
                RevisarPruebas();
            }
        }

        private void RevisarPruebas()
        {
            if (Etapa != EtapaIssac.LoSabian || PruebasReunidas < RegistrosPruebas.Length) return;
            Etapa = EtapaIssac.FueraDeSuAlcance;
            Issac(PruebasCompletas);
            Issac(PeticionTerminal);
        }

        public void TerminalPreparada()
        {
            if (Etapa != EtapaIssac.FueraDeSuAlcance) return;
            Etapa = EtapaIssac.Completa;
            Issac(TerminalLista);
        }

        private void Issac(string texto)
        {
            if (ComunicacionHUD.Actual != null) ComunicacionHUD.Actual.Encolar(Nombre, texto, Retrato);
        }
    }
}
