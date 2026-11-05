using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace AfterLight
{
    /// <summary>
    /// Efecto de cámara pixelada: la imagen 3D se reduce a una altura fija en píxeles, se limitan sus colores con un
    /// tramado leve y se vuelve a ampliar sin filtrar. La interfaz (Canvas en Screen Space Overlay) se dibuja después
    /// y queda nítida. Va en el renderer de URP (PC_Renderer); se activa o desactiva desde ahí.
    /// </summary>
    public class PixeladoCamaraFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public class Ajustes
        {
            [Tooltip("Alto de la imagen en píxeles; el ancho sale de la proporción de la pantalla. 240-360 da el aspecto " +
                     "de cámara vieja; más alto, más nítido")]
            [Range(90, 1080)] public int AlturaPixeles = 300;

            [Tooltip("Tonos por canal de color. Menos tonos, más marcado el posterizado. 0 = sin limitar colores")]
            [Range(0, 64)] public int NivelesColor = 24;

            [Tooltip("Tramado entre tonos (Bayer 4×4). 0 = escalones limpios, 1 = tramado completo")]
            [Range(0f, 1f)] public float Tramado = 0.6f;

            [Tooltip("Promedia cada bloque al reducir. 0 = un solo texel (más dentado, titila al girar), 1 = más estable")]
            [Range(0f, 1f)] public float Suavizado = 1f;

            [Tooltip("Aplicar también en la vista Scene del editor")]
            public bool EnVistaEscena;
        }

        public Ajustes ajustes = new Ajustes();

        [SerializeField, Tooltip("Hidden/AfterLight/Pixelado. Referenciado aquí para que entre en el build")]
        Shader shader;

        Material _material;
        PixeladoPass _pass;

        public override void Create()
        {
            if (shader == null) shader = Shader.Find("Hidden/AfterLight/Pixelado");
            if (shader == null) return;
            _material = CoreUtils.CreateEngineMaterial(shader);
            _pass = new PixeladoPass(_material, ajustes)
            {
                // Después del posprocesado: el tonemapping ya está aplicado y el bloom no difumina los píxeles.
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (_pass == null || _material == null) return;
            var tipo = renderingData.cameraData.cameraType;
            if (tipo != CameraType.Game && !(tipo == CameraType.SceneView && ajustes.EnVistaEscena)) return;
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_material);
            _material = null;
            _pass = null;
        }

        class PixeladoPass : ScriptableRenderPass
        {
            static readonly int NivelesId = Shader.PropertyToID("_Niveles");
            static readonly int TramadoId = Shader.PropertyToID("_Tramado");
            static readonly int SuavizadoId = Shader.PropertyToID("_Suavizado");

            readonly Material _material;
            readonly Ajustes _ajustes;

            public PixeladoPass(Material material, Ajustes ajustes)
            {
                _material = material;
                _ajustes = ajustes;
                profilingSampler = new ProfilingSampler("Pixelado de cámara");
                // Sin esto URP puede escribir el posprocesado directo a pantalla y no habría imagen que leer.
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var recursos = frameData.Get<UniversalResourceData>();
                if (recursos.isActiveTargetBackBuffer) return;

                TextureHandle origen = recursos.activeColorTexture;
                TextureDesc descOrigen = renderGraph.GetTextureDesc(origen);
                int alto = Mathf.Clamp(_ajustes.AlturaPixeles, 1, descOrigen.height);
                int ancho = Mathf.Max(1, Mathf.RoundToInt(alto * (float)descOrigen.width / descOrigen.height));

                _material.SetFloat(NivelesId, _ajustes.NivelesColor);
                _material.SetFloat(TramadoId, _ajustes.Tramado);
                _material.SetFloat(SuavizadoId, _ajustes.Suavizado);

                TextureDesc descBaja = descOrigen;
                descBaja.name = "_PixeladoBaja";
                descBaja.width = ancho;
                descBaja.height = alto;
                descBaja.msaaSamples = MSAASamples.None;
                descBaja.filterMode = FilterMode.Point;
                descBaja.clearBuffer = false;
                TextureHandle baja = renderGraph.CreateTexture(descBaja);

                TextureDesc descFinal = descOrigen;
                descFinal.name = "_PixeladoFinal";
                descFinal.msaaSamples = MSAASamples.None;
                descFinal.clearBuffer = false;
                TextureHandle final = renderGraph.CreateTexture(descFinal);

                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(origen, baja, _material, 0),
                    "Pixelado: reducir y posterizar");
                renderGraph.AddBlitPass(baja, final, Vector2.one, Vector2.zero,
                    filterMode: RenderGraphUtils.BlitFilterMode.ClampNearest, passName: "Pixelado: ampliar");

                recursos.cameraColor = final;
            }
        }
    }
}
