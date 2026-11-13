using System;
using UnityEngine;

namespace AfterLight
{
    // Grupo de variaciones de un mismo sonido (GDD: Arte y Audio > Audio y Música). Cada vez elige una toma al azar sin
    // repetir la anterior y le mueve un poco el tono, para que disparos y golpes seguidos no suenen idénticos.
    [Serializable]
    public class GrupoSonido
    {
        public AudioClip[] Clips;
        [Range(0f, 1f)] public float Volumen = 1f;
        [Tooltip("Variación de tono al azar (0.05 = ±5 %)")]
        [Range(0f, 0.3f)] public float VariacionTono = 0.05f;

        [NonSerialized] private int _ultimo = -1;

        public bool Vacio => Clips == null || Clips.Length == 0;

        public AudioClip Elegir()
        {
            if (Vacio) return null;
            int i = UnityEngine.Random.Range(0, Clips.Length);
            if (Clips.Length > 1 && i == _ultimo) i = (i + 1) % Clips.Length;
            _ultimo = i;
            return Clips[i];
        }
    }

    // Reproducción de efectos con el volumen de Efectos de Opciones (Configuracion). El volumen general lo aplica el
    // AudioListener; la música la lleva MusicaPartida.
    public static class Sonido
    {
        // Suena en la fuente indicada (con su ajuste 2D o 3D). El tono se fija en la fuente, así que lo comparten los
        // efectos que se solapen en ella.
        public static void Reproducir(AudioSource fuente, GrupoSonido grupo, float volumen = 1f)
        {
            if (fuente == null || grupo == null) return;
            var clip = grupo.Elegir();
            if (clip == null) return;
            fuente.pitch = 1f + UnityEngine.Random.Range(-grupo.VariacionTono, grupo.VariacionTono);
            fuente.PlayOneShot(clip, grupo.Volumen * volumen * Configuracion.Efectos);
        }

        // Línea hablada (Enlace, Issac) con el volumen de Voces de Opciones. Hoy no hay diálogos grabados: queda lista para
        // cuando se incorporen (GDD: Diálogos y Narrativa, voces y doblaje por definir).
        public static void ReproducirVoz(AudioSource fuente, AudioClip clip, float volumen = 1f)
        {
            if (fuente == null || clip == null) return;
            fuente.pitch = 1f;
            fuente.PlayOneShot(clip, volumen * Configuracion.Voces);
        }

        // Fuente 3D lista para un objeto del mapa: se oye de cerca y se apaga hacia DistanciaMaxima.
        public static AudioSource CrearFuente3D(GameObject objeto, float distanciaMaxima = 18f)
        {
            var fuente = objeto.AddComponent<AudioSource>();
            fuente.playOnAwake = false;
            fuente.spatialBlend = 1f;
            fuente.rolloffMode = AudioRolloffMode.Linear;
            fuente.minDistance = 2f;
            fuente.maxDistance = distanciaMaxima;
            fuente.dopplerLevel = 0f;
            return fuente;
        }
    }
}
