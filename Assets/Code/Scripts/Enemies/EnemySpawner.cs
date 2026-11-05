using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace AfterLight
{
    // Aparición provisional de Cáscaras para probar el combate mientras no exista el director de tickets del GDD.
    // Una parte va directa contra un generador operativo (ProporcionContraGeneradores); el resto, a por el soldado.
    // Mantiene hasta MaxAlive vivas, sacando una cada Interval segundos. Usa los SpawnPoints que estén lejos del
    // jugador; sin puntos, elige un sitio del NavMesh a entre MinDistance y MaxDistance de él. Se detiene con la pausa
    // porque cuenta con Time.time.
    public class EnemySpawner : MonoBehaviour
    {
        public Cascara Prefab;
        [Tooltip("Vacío = puntos al azar del NavMesh alrededor del jugador")]
        public Transform[] SpawnPoints = new Transform[0];
        [Tooltip("Propuesta")] public int MaxAlive = 5;
        [Tooltip("0 = sin límite")] public int TotalLimit = 0;
        [Tooltip("Segundos entre apariciones")] public float Interval = 4f;
        [Tooltip("Segundos antes de la primera aparición")] public float InitialDelay = 3f;
        [Tooltip("No aparecen más cerca del jugador que esto (m)")] public float MinDistance = 12f;
        public float MaxDistance = 22f;
        [Tooltip("Las que aparecen van a buscar al jugador aunque no lo vean (Cascara.Acechar)")]
        public bool HuntPlayer = true;
        [Tooltip("Parte de las que aparecen que van contra el generador operativo más cercano (si hay alguno)")]
        [Range(0f, 1f)] public float ProporcionContraGeneradores = 0.35f;

        public int Spawned { get; private set; }
        public int Alive => _vivas.Count;

        private readonly List<Cascara> _vivas = new List<Cascara>();
        private Transform _jugador;
        private float _siguiente;

        private void Start()
        {
            var jugador = FindAnyObjectByType<PlayerController>();
            if (jugador != null) _jugador = jugador.transform;
            _siguiente = Time.time + InitialDelay;
        }

        private void Update()
        {
            if (Prefab == null || Juego.EntradaBloqueada || Time.time < _siguiente) return;
            _vivas.RemoveAll(c => c == null || c.Health.IsDead);
            if (_vivas.Count >= MaxAlive || (TotalLimit > 0 && Spawned >= TotalLimit)) return;

            _siguiente = Time.time + Interval;
            if (!BuscarPunto(out Vector3 punto)) return;

            Quaternion mira = Quaternion.identity;
            if (_jugador != null)
            {
                Vector3 d = _jugador.position - punto; d.y = 0f;
                if (d.sqrMagnitude > 1e-4f) mira = Quaternion.LookRotation(d);
            }
            var c = Instantiate(Prefab, punto, mira, transform);
            c.name = $"{Prefab.name}_{Spawned:00}";
            if (_jugador != null) c.AsignarObjetivo(_jugador);
            c.Acechar = HuntPlayer;
            if (Random.value < ProporcionContraGeneradores)
            {
                var generador = Generador.MasCercanoOperativo(punto);
                if (generador != null) c.AtacarGenerador(generador);
            }
            _vivas.Add(c);
            Spawned++;
        }

        private bool BuscarPunto(out Vector3 punto)
        {
            Vector3 centro = _jugador != null ? _jugador.position : transform.position;
            if (SpawnPoints != null && SpawnPoints.Length > 0)
            {
                // Empieza por uno al azar y toma el primero lo bastante lejos.
                int inicio = Random.Range(0, SpawnPoints.Length);
                for (int i = 0; i < SpawnPoints.Length; i++)
                {
                    var p = SpawnPoints[(inicio + i) % SpawnPoints.Length];
                    if (p == null || Plana(p.position - centro) < MinDistance) continue;
                    if (NavMesh.SamplePosition(p.position, out var hit, 2f, NavMesh.AllAreas)) { punto = hit.position; return true; }
                }
            }
            else
            {
                // La ruta se calcula hasta el pie del jugador sobre el NavMesh (su pivote puede quedar algo por encima).
                bool hayPie = NavMesh.SamplePosition(centro, out var pie, 3f, NavMesh.AllAreas);
                for (int i = 0; i < 12; i++)
                {
                    Vector2 r = Random.insideUnitCircle.normalized * Random.Range(MinDistance, MaxDistance);
                    Vector3 candidato = centro + new Vector3(r.x, 0f, r.y);
                    if (!NavMesh.SamplePosition(candidato, out var hit, 3f, NavMesh.AllAreas)) continue;
                    if (Plana(hit.position - centro) < MinDistance) continue;
                    // Que pueda llegar al jugador: descarta islas del NavMesh (encima de cajas, salas cerradas).
                    var ruta = new NavMeshPath();
                    if (hayPie && (!NavMesh.CalculatePath(hit.position, pie.position, NavMesh.AllAreas, ruta) || ruta.status != NavMeshPathStatus.PathComplete)) continue;
                    punto = hit.position;
                    return true;
                }
            }
            punto = default;
            return false;
        }

        private static float Plana(Vector3 v) { v.y = 0f; return v.magnitude; }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.6f, 0.35f, 1f, 0.8f);
            if (SpawnPoints != null) foreach (var p in SpawnPoints) if (p != null) Gizmos.DrawWireSphere(p.position, 0.5f);
        }
    }
}
