using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace AfterLight
{
    /// <summary>
    /// Brillo y filtro VHS de Opciones (GDD: Guardado y Configuración > Video). Va en el renderer de URP (PC_Renderer)
    /// después del pixelado y lee los valores de Configuracion en cada fotograma, así que los cambios de Opciones se ven
    /// al instante. La interfaz (Canvas en Screen Space Overlay) se dibuja después y no se ve afectada.
    /// Con el brillo al 50 % y el VHS apagado no hace nada.
    /// </summary>
    public class AjustesImagenFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public class Ajustes
        {
            [Tooltip("Gamma con el brillo al 0 %; al 100 % se usa la inversa. 1.6 oscurece y aclara de forma notable")]
            [Range(1f, 3f)] public float GammaExtremo = 1.6f;

            [Header("Filtro VHS")]
            [Tooltip("Líneas de barrido en el alto de la imagen. 150 = una cada dos filas del pixelado de 300")]
            [Range(50, 540)] public float Lineas = 150f;
            [Tooltip("Desfase de rojo y azul, en fracción del ancho")]
            [Range(0f, 0.01f)] public float Desfase = 0.0008f;
            [Range(0f, 0.2f)] public float Grano = 0.015f;
            [Tooltip("Fuerza de la banda de seguimiento que baja por la imagen")]
            [Range(0f, 1f)] public float Banda = 0.4f;
            [Range(0f, 1.5f)] public float Vineta = 0.3f;

            [Tooltip("Aplicar también en la vista Scene del editor")]
            public bool EnVistaEscena;
        }

        public Ajustes ajustes = new Ajustes();

        [SerializeField, Tooltip("Hidden/AfterLight/AjustesImagen. Referenciado aquí para que entre en el build")]
        Shader shader;

        Material _material;
        AjustesPass _pass;

        public override void Create()
        {
            if (shader == null) shader = Shader.Find("Hidden/AfterLight/AjustesImagen");
            if (shader == null) return;
            _material = CoreUtils.CreateEngineMaterial(shader);
            // Después del pixelado (AfterRenderingPostProcessing): las líneas y el grano no se pixelan.
            _pass = new AjustesPass(_material, ajustes) { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing + 1 };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (_pass == null || _material == null) return;
            var tipo = renderingData.cameraData.cameraType;
            if (tipo != CameraType.Game && !(tipo == CameraType.SceneView && ajustes.EnVistaEscena)) return;
            if (!Configuracion.FiltroVHS && Mathf.Abs(Configuracion.Brillo - 0.5f) < 0.001f) return;
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_material);
            _material = null;
            _pass = null;
        }

        class AjustesPass : ScriptableRenderPass
        {
            static readonly int GammaId = Shader.PropertyToID("_Gamma");
            static readonly int VhsId = Shader.PropertyToID("_VHS");
            static readonly int LineasId = Shader.PropertyToID("_Lineas");
            static readonly int DesfaseId = Shader.PropertyToID("_Desfase");
            static readonly int GranoId = Shader.PropertyToID("_Grano");
            static readonly int BandaId = Shader.PropertyToID("_Banda");
            static readonly int VinetaId = Shader.PropertyToID("_Vineta");
            static readonly int TiempoId = Shader.PropertyToID("_Tiempo");

            readonly Material _material;
            readonly Ajustes _ajustes;

            public AjustesPass(Material material, Ajustes ajustes)
            {
                _material = material;
                _ajustes = ajustes;
                profilingSampler = new ProfilingSampler("Ajustes de imagen");
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var recursos = frameData.Get<UniversalResourceData>();
                if (recursos.isActiveTargetBackBuffer) return;

                // Brillo 0..1 → gamma GammaExtremo..1/GammaExtremo, con 0.5 = 1.
                float gamma = Mathf.Pow(_ajustes.GammaExtremo, (0.5f - Configuracion.Brillo) * 2f);
                _material.SetFloat(GammaId, gamma);
                _material.SetFloat(VhsId, Configuracion.FiltroVHS ? 1f : 0f);
                _material.SetFloat(LineasId, _ajustes.Lineas);
                _material.SetFloat(DesfaseId, _ajustes.Desfase);
                _material.SetFloat(GranoId, _ajustes.Grano);
                _material.SetFloat(BandaId, _ajustes.Banda);
                _material.SetFloat(VinetaId, _ajustes.Vineta);
                _material.SetFloat(TiempoId, Time.unscaledTime);

                TextureHandle origen = recursos.activeColorTexture;
                TextureDesc desc = renderGraph.GetTextureDesc(origen);
                desc.name = "_AjustesImagen";
                desc.msaaSamples = MSAASamples.None;
                desc.clearBuffer = false;
                TextureHandle destino = renderGraph.CreateTexture(desc);

                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(origen, destino, _material, 0),
                    "Ajustes de imagen: brillo y VHS");
                recursos.cameraColor = destino;
            }
        }
    }
}
