using System;
using System.Collections.Generic;
using UnityEngine;

namespace AfterLight
{
    // Registro de un operativo fallecido, junto a su cuerpo o su equipo (GDD: Personajes > Operativos fallecidos;
    // Misiones y Desafíos > Voces del contingente). Se recupera pulsando E cerca (InteraccionObjetos) y su texto aparece
    // en el panel de comunicaciones. Cada registro cuenta una sola vez. Mientras no se recupera, su luz late para que se
    // vea en la oscuridad. Las peticiones de Issac (CadenaIssac) se fijan en los que necesitan por su Id.
    public class Registro : MonoBehaviour
    {
        // GDD: el archivo del jugador cuenta los registros sobre 28.
        public const int Total = 28;
        public static readonly List<Registro> Todos = new List<Registro>();
        public static event Action<Registro> Recuperado;
        public static int CantidadRecuperados { get { int n = 0; foreach (var r in Todos) if (r.EstaRecuperado) n++; return n; } }

        [Tooltip("Identificador estable, el que usan las peticiones de Issac")] public string Id;
        public string Autor;
        public string Cargo;
        [TextArea(3, 8)] public string Texto;
        [Tooltip("Metros a los que se puede recuperar")] public float Radio = 1.6f;
        [Tooltip("Luz que lo señala hasta recuperarlo")] public Light Luz;

        public bool EstaRecuperado { get; private set; }
        public string Encabezado => string.IsNullOrEmpty(Cargo) ? $"Registro · {Autor}" : $"Registro · {Autor}, {Cargo}";

        private float _intensidad;

        private void Awake() { if (Luz != null) _intensidad = Luz.intensity; }
        private void OnEnable() => Todos.Add(this);
        private void OnDisable() => Todos.Remove(this);

        private void Update()
        {
            if (Luz == null) return;
            Luz.enabled = !EstaRecuperado;
            if (!EstaRecuperado) Luz.intensity = _intensidad * (0.65f + 0.35f * Mathf.Sin(Time.time * 2.4f));
        }

        public bool Recuperar()
        {
            if (EstaRecuperado) return false;
            EstaRecuperado = true;
            Recuperado?.Invoke(this);
            return true;
        }

        public static Registro Buscar(string id)
        {
            foreach (var r in Todos) if (r.Id == id) return r;
            return null;
        }
    }
}
