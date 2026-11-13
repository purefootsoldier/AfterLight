using System.Collections.Generic;
using UnityEngine;

namespace AfterLight
{
    // Paredes que tapan al soldado (va en la cámara del juego). Cada fotograma lanza un rayo grueso de la cámara al
    // soldado; las piezas altas que corta (muros, columnas, máquinas) se vuelven translúcidas con un fundido y recuperan su
    // material cuando dejan de taparlo. No afecta a nada con Health (soldado, enemigos, jefe) ni al suelo.
    // Mientras está translúcida, la pieza usa MaterialTransparente (URP Lit transparente, un asset para que la build
    // incluya su variante) con la textura y el color de su material original; pierde el relieve solo durante ese tiempo.
    [RequireComponent(typeof(Camera))]
    public class OclusionCamara : MonoBehaviour
    {
        [Tooltip("URP Lit en modo transparente")] public Material MaterialTransparente;
        [Tooltip("Opacidad de una pieza que tapa al soldado")] [Range(0f, 1f)] public float Opacidad = 0.25f;
        [Tooltip("Radio (m) del rayo: cuanto más grande, más margen alrededor del soldado")] public float Radio = 0.6f;
        [Tooltip("Metros sobre los pies del soldado a los que apunta el rayo (pecho y cabeza)")] public float[] Alturas = { 0.9f, 1.7f };
        [Tooltip("Solo piezas cuyo borde superior quede al menos estos metros sobre los pies del soldado")] public float AlturaMinima = 1.3f;
        [Tooltip("Velocidad del fundido (opacidad por segundo)")] public float Rapidez = 4f;

        private class Pieza
        {
            public Renderer Renderer;
            public Material[] Originales;
            public float Alfa = 1f;
            public bool Tapa;
        }

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private readonly Dictionary<Renderer, Pieza> _piezas = new Dictionary<Renderer, Pieza>();
        private readonly List<Renderer> _quitar = new List<Renderer>();
        private readonly RaycastHit[] _golpes = new RaycastHit[32];
        private MaterialPropertyBlock _bloque;
        private Transform _jugador;

        private void Awake() => _bloque = new MaterialPropertyBlock();

        private void LateUpdate()
        {
            if (MaterialTransparente == null) return;
            if (_jugador == null)
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc == null) return;
                _jugador = pc.transform;
            }

            foreach (var p in _piezas.Values) p.Tapa = false;
            Vector3 pies = _jugador.position;
            var cc = _jugador.GetComponent<CharacterController>();
            if (cc != null) pies.y = cc.bounds.min.y;
            foreach (float h in Alturas) Marcar(pies + Vector3.up * h, pies.y);

            float dt = Time.unscaledDeltaTime;
            _quitar.Clear();
            foreach (var kv in _piezas)
            {
                var p = kv.Value;
                if (p.Renderer == null) { _quitar.Add(kv.Key); continue; }
                p.Alfa = Mathf.MoveTowards(p.Alfa, p.Tapa ? Opacidad : 1f, Rapidez * dt);
                if (p.Alfa >= 1f && !p.Tapa) { Restaurar(p); _quitar.Add(kv.Key); continue; }
                Pintar(p);
            }
            foreach (var r in _quitar) _piezas.Remove(r);
        }

        private void Marcar(Vector3 objetivo, float suelo)
        {
            Vector3 origen = transform.position;
            Vector3 d = objetivo - origen;
            float distancia = d.magnitude - Radio;
            if (distancia <= 0f) return;
            int n = Physics.SphereCastNonAlloc(origen, Radio, d.normalized, _golpes, distancia, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var col = _golpes[i].collider;
                if (col == null || col.GetComponentInParent<Health>() != null) continue;
                var r = col.GetComponent<Renderer>();
                if (r == null) r = col.GetComponentInParent<Renderer>();
                if (r == null || !r.enabled || r.bounds.max.y < suelo + AlturaMinima) continue;
                if (!_piezas.TryGetValue(r, out var p))
                {
                    p = new Pieza { Renderer = r, Originales = r.sharedMaterials };
                    var transparentes = new Material[p.Originales.Length];
                    for (int m = 0; m < transparentes.Length; m++) transparentes[m] = MaterialTransparente;
                    r.sharedMaterials = transparentes;
                    _piezas.Add(r, p);
                }
                p.Tapa = true;
            }
        }

        // Textura, escala y color del material original, con la opacidad actual.
        private void Pintar(Pieza p)
        {
            for (int m = 0; m < p.Originales.Length; m++)
            {
                var o = p.Originales[m];
                if (o == null) continue;
                _bloque.Clear();
                var tex = o.HasProperty(BaseMapId) ? o.GetTexture(BaseMapId) : null;
                if (tex != null)
                {
                    _bloque.SetTexture(BaseMapId, tex);
                    Vector2 escala = o.GetTextureScale(BaseMapId), desfase = o.GetTextureOffset(BaseMapId);
                    _bloque.SetVector(BaseMapStId, new Vector4(escala.x, escala.y, desfase.x, desfase.y));
                }
                Color c = o.HasProperty(BaseColorId) ? o.GetColor(BaseColorId) : Color.white;
                c.a = p.Alfa;
                _bloque.SetColor(BaseColorId, c);
                p.Renderer.SetPropertyBlock(_bloque, m);
            }
        }

        private static void Restaurar(Pieza p)
        {
            if (p.Renderer == null) return;
            p.Renderer.sharedMaterials = p.Originales;
            for (int m = 0; m < p.Originales.Length; m++) p.Renderer.SetPropertyBlock(null, m);
        }

        private void OnDisable()
        {
            foreach (var p in _piezas.Values) Restaurar(p);
            _piezas.Clear();
        }
    }
}
