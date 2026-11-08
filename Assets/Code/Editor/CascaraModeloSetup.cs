using System.Collections.Generic;
using System.IO;
using System.Linq;
using AfterLight;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Modelo animado de la Cáscara (Vimer_Compartir.blend) en lugar del cuerpo de primitivas.
// Menú AfterLight > Montar modelo de la Cáscara (también lo usa AfterLight > Montar enemigo Cáscara si el modelo existe):
// - Texturas de Assets/Art/Models/Cascara/Texturas (Tools/Blender/exportar_cascara_unity.py -- texturas): normales como
//   Normal Map, MetallicSmoothness lineal. Materiales URP Lit en Assets/Art/Materials/Enemigos/Cascara_<material>.mat.
// - FBX de Assets/Art/Models/Cascara (exportar_cascara_unity.py -- fbx): rig Generic, escala 0.42923 (la de Eco-10),
//   una toma por archivo. Cascara@Attack se parte en Preparar (0.6 s), Atacar (0.2 s) y Recuperarse (0.9 s), los tiempos
//   de Cascara.cs; Cascara@Hit es aditiva respecto a su primer fotograma (= reposo).
// - Cascara.controller con los parámetros que lee Cascara.cs: Speed, Preparar, Atacar, Golpeado y Morir.
//   Capa base: Quieto, Perseguir (caminar a 1 m/s y correr a 3.2 m/s), Preparar > Atacar > Recuperarse y Muerte.
//   Capa "Golpe", aditiva: la sacudida al recibir un disparo se suma a lo que esté haciendo (también corriendo).
// - Prefab Cascara: el hijo "Cuerpo" pasa a ser el modelo con su Animator; se conservan los valores del Inspector.
public static class CascaraModeloSetup
{
    const string Dir = "Assets/Art/Models/Cascara/";
    const string ModelPath = Dir + "Cascara.fbx";
    const string ControllerPath = Dir + "Cascara.controller";
    const string TexDir = Dir + "Texturas/";
    const string MatDir = "Assets/Art/Materials/Enemigos";
    const string PrefabPath = "Assets/Level/Prefabs/Cascara.prefab";
    const float Scale = 0.42923436f;        // misma escala que Eco-10: 4.31 u de Blender = 1.85 m
    const float ChaseSpeed = 3.2f;          // m/s a los que se animó Cascara_Chase (Cascara.Speed)
    const float WalkSpeed = 1f;             // m/s a los que se animó Cascara_Walk
    const float EmisionFuerza = 4f;         // Emission Strength de los materiales en Blender

    static readonly string[] Materiales = { "Cerberus_Infectado", "Cristal_Cube", "Cristal_Cube_002", "Cristal_Cube_003", "Cristal_Cube_004" };

    public static bool HayModelo => File.Exists(ModelPath);

    [MenuItem("AfterLight/Montar modelo de la Cáscara")]
    public static void Montar()
    {
        if (!HayModelo) { Debug.LogError($"[Cáscara] falta {ModelPath}: exporta antes con Tools/Blender/exportar_cascara_unity.py"); return; }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) { Debug.LogError("[Cáscara] falta el prefab: usa AfterLight > Montar enemigo Cáscara"); return; }
        var ctrl = PrepararAssets();
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var viejo = root.transform.Find("Cuerpo");
            if (viejo != null) Object.DestroyImmediate(viejo.gameObject);
            var cuerpo = new GameObject("Cuerpo").transform;
            cuerpo.SetParent(root.transform, false);
            var anim = LlenarCuerpo(cuerpo, ctrl);
            var c = root.GetComponent<Cascara>();
            c.Animator = anim;
            c.FlashRenderers = cuerpo.GetComponentsInChildren<Renderer>();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Debug.Log("[Cáscara] modelo animado montado en Cascara.prefab");
    }

    // ------------------------------------------------------------------ assets
    public static AnimatorController PrepararAssets()
    {
        var mats = CrearMateriales();
        var clips = new Dictionary<string, AnimationClip>();
        Importar(ModelPath, mats, (d, l) => new[] { Clip(d, "Cascara_Idle", true) });
        Importar(Dir + "Cascara@Chase.fbx", null, (d, l) => new[] { Clip(d, "Cascara_Chase", true) });
        Importar(Dir + "Cascara@Walk.fbx", null, (d, l) => new[] { Clip(d, "Cascara_Walk", true) });
        // Fotogramas de Blender 1-19 / 19-25 / 25-52 (30 fps): 0.6 s, 0.2 s y 0.9 s.
        Importar(Dir + "Cascara@Attack.fbx", null, (d, l) => new[]
        {
            Tramo(d, "Cascara_Preparar", d.firstFrame, d.firstFrame + 18),
            Tramo(d, "Cascara_Atacar", d.firstFrame + 18, d.firstFrame + 24),
            Tramo(d, "Cascara_Recuperarse", d.firstFrame + 24, d.lastFrame),
        });
        Importar(Dir + "Cascara@Hit.fbx", null, (d, l) =>
        {
            var c = Clip(d, "Cascara_Hit", false);
            c.hasAdditiveReferencePose = true; c.additiveReferencePoseFrame = d.firstFrame;
            return new[] { c };
        });
        Importar(Dir + "Cascara@Death.fbx", null, (d, l) => new[] { Clip(d, "Cascara_Death", false) });
        foreach (var f in new[] { ModelPath, Dir + "Cascara@Chase.fbx", Dir + "Cascara@Walk.fbx", Dir + "Cascara@Attack.fbx", Dir + "Cascara@Hit.fbx", Dir + "Cascara@Death.fbx" })
            foreach (var c in AssetDatabase.LoadAllAssetsAtPath(f).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")))
                clips[c.name] = c;
        foreach (var c in clips.Values) Debug.Log($"[Cáscara] {c.name}: {c.length:F2} s, bucle {c.isLooping}");
        return CrearController(clips);
    }

    static ModelImporterClipAnimation Clip(ModelImporterClipAnimation d, string nombre, bool bucle)
    {
        d.name = nombre; d.loopTime = bucle; d.loopPose = false;
        return d;
    }

    static ModelImporterClipAnimation Tramo(ModelImporterClipAnimation d, string nombre, float f0, float f1) =>
        new ModelImporterClipAnimation { name = nombre, takeName = d.takeName, firstFrame = f0, lastFrame = f1, loopTime = false };

    static void Importar(string path, Dictionary<string, Material> mats,
                         System.Func<ModelImporterClipAnimation, float, ModelImporterClipAnimation[]> clips)
    {
        var imp = (ModelImporter)AssetImporter.GetAtPath(path);
        if (imp == null) { Debug.LogError($"[Cáscara] falta {path}"); return; }
        imp.globalScale = Scale;
        imp.importCameras = false; imp.importLights = false; imp.importBlendShapes = false;
        imp.animationType = ModelImporterAnimationType.Generic;
        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        imp.importAnimation = true;
        if (mats != null)
        {
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var kv in mats) imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
        }
        else imp.materialImportMode = ModelImporterMaterialImportMode.None;
        imp.clipAnimations = new ModelImporterClipAnimation[0];
        imp.SaveAndReimport();
        var d = imp.defaultClipAnimations[0];
        imp.clipAnimations = clips(d, d.lastFrame);
        imp.SaveAndReimport();
    }

    static Dictionary<string, Material> CrearMateriales()
    {
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Art/Materials", "Enemigos");
        var res = new Dictionary<string, Material>();
        foreach (var m in Materiales)
        {
            Texture2D Tex(string sufijo, bool normal, bool srgb)
            {
                string p = $"{TexDir}{m}_{sufijo}.png";
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                if (ti == null) return null;
                var tipo = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (ti.textureType != tipo || ti.sRGBTexture != srgb)
                {
                    ti.textureType = tipo; ti.sRGBTexture = srgb;
                    ti.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            string ruta = $"{MatDir}/Cascara_{m}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, ruta);
            }
            mat.SetTexture("_BaseMap", Tex("BaseColor", false, true));
            mat.SetColor("_BaseColor", Color.white);
            var nrm = Tex("Normal", true, false);
            mat.SetTexture("_BumpMap", nrm);
            if (nrm != null) mat.EnableKeyword("_NORMALMAP");
            var ms = Tex("MetallicSmoothness", false, false);
            mat.SetTexture("_MetallicGlossMap", ms);
            if (ms != null) { mat.EnableKeyword("_METALLICSPECGLOSSMAP"); mat.SetFloat("_Smoothness", 1f); mat.SetFloat("_SmoothnessTextureChannel", 0f); }
            var em = Tex("Emision", false, true);
            if (em != null)
            {
                mat.SetTexture("_EmissionMap", em);
                mat.SetColor("_EmissionColor", Color.white * EmisionFuerza);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(mat);
            res[m] = mat;
        }
        return res;
    }

    // ------------------------------------------------------------------ controller
    static AnimatorController CrearController(Dictionary<string, AnimationClip> clips)
    {
        AssetDatabase.DeleteAsset(ControllerPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        foreach (var t in new[] { "Preparar", "Atacar", "Golpeado", "Morir" }) ctrl.AddParameter(t, AnimatorControllerParameterType.Trigger);

        var sm = ctrl.layers[0].stateMachine;
        var quieto = sm.AddState("Quieto", new Vector3(260f, 0f, 0f));
        quieto.motion = clips["Cascara_Idle"];
        // Caminar (1 m/s) y correr (3.2 m/s) por Speed: al arrancar o frenar el NavMeshAgent pasa por la caminata, que
        // por debajo de 1 m/s se frena en proporción. El reposo va aparte porque Unity iguala la duración de los clips
        // dentro de un blend tree.
        var arbol = new BlendTree { name = "Perseguir", blendParameter = "Speed", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(arbol, ctrl);
        arbol.AddChild(clips["Cascara_Walk"], 0.4f);
        arbol.AddChild(clips["Cascara_Walk"], WalkSpeed);
        arbol.AddChild(clips["Cascara_Chase"], ChaseSpeed);
        var hijos = arbol.children;
        hijos[0].timeScale = 0.4f / WalkSpeed;
        arbol.children = hijos;
        var perseguir = sm.AddState("Perseguir", new Vector3(260f, 120f, 0f));
        perseguir.motion = arbol;
        var preparar = sm.AddState("Preparar", new Vector3(560f, 0f, 0f)); preparar.motion = clips["Cascara_Preparar"];
        var atacar = sm.AddState("Atacar", new Vector3(560f, 80f, 0f)); atacar.motion = clips["Cascara_Atacar"];
        var recuperarse = sm.AddState("Recuperarse", new Vector3(560f, 160f, 0f)); recuperarse.motion = clips["Cascara_Recuperarse"];
        var muerte = sm.AddState("Muerte", new Vector3(560f, 260f, 0f)); muerte.motion = clips["Cascara_Death"];
        sm.defaultState = quieto;

        var t1 = quieto.AddTransition(perseguir); t1.hasExitTime = false; t1.duration = 0.15f;
        t1.AddCondition(AnimatorConditionMode.Greater, 0.3f, "Speed");
        t1 = perseguir.AddTransition(quieto); t1.hasExitTime = false; t1.duration = 0.2f;
        t1.AddCondition(AnimatorConditionMode.Less, 0.2f, "Speed");
        // Cascara.cs: Preparar al empezar la preparación (también desde Recuperarse si sigue en alcance), Atacar al soltar el golpe.
        t1 = sm.AddAnyStateTransition(preparar); t1.hasExitTime = false; t1.duration = 0.12f; t1.canTransitionToSelf = false;
        t1.AddCondition(AnimatorConditionMode.If, 0f, "Preparar");
        t1 = preparar.AddTransition(atacar); t1.hasExitTime = false; t1.duration = 0.02f;
        t1.AddCondition(AnimatorConditionMode.If, 0f, "Atacar");
        t1 = atacar.AddTransition(recuperarse); t1.hasExitTime = true; t1.exitTime = 1f; t1.duration = 0f;
        t1 = recuperarse.AddTransition(perseguir); t1.hasExitTime = true; t1.exitTime = 0.85f; t1.duration = 0.15f;
        t1.AddCondition(AnimatorConditionMode.Greater, 0.3f, "Speed");
        t1 = recuperarse.AddTransition(quieto); t1.hasExitTime = true; t1.exitTime = 0.85f; t1.duration = 0.15f;
        t1 = sm.AddAnyStateTransition(muerte); t1.hasExitTime = false; t1.duration = 0.1f; t1.canTransitionToSelf = false;
        t1.AddCondition(AnimatorConditionMode.If, 0f, "Morir");

        // Capa aditiva del golpe: Cascara_Hit empieza y acaba en el reposo, así solo suma la sacudida.
        ctrl.AddLayer("Golpe");
        var capas = ctrl.layers;
        capas[1].blendingMode = AnimatorLayerBlendingMode.Additive;
        capas[1].defaultWeight = 1f;
        ctrl.layers = capas;
        var sg = ctrl.layers[1].stateMachine;
        var vacio = sg.AddState("Vacio", new Vector3(260f, 0f, 0f));
        vacio.writeDefaultValues = false;
        var golpe = sg.AddState("Golpe", new Vector3(260f, 120f, 0f)); golpe.motion = clips["Cascara_Hit"];
        sg.defaultState = vacio;
        t1 = sg.AddAnyStateTransition(golpe); t1.hasExitTime = false; t1.duration = 0.03f; t1.canTransitionToSelf = true;
        t1.AddCondition(AnimatorConditionMode.If, 0f, "Golpeado");
        t1 = golpe.AddTransition(vacio); t1.hasExitTime = true; t1.exitTime = 1f; t1.duration = 0.05f;

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        return ctrl;
    }

    // ------------------------------------------------------------------ cuerpo
    // Mete el modelo dentro de "Cuerpo" mirando al +Z de la Cáscara (hacia donde la gira el NavMeshAgent).
    public static Animator LlenarCuerpo(Transform cuerpo, AnimatorController ctrl)
    {
        var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(modelo);
        go.name = "Modelo";
        var anim = go.GetComponent<Animator>();
        if (anim == null) anim = go.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        // Dónde mira: la punta del pie queda delante del tobillo.
        var t = go.GetComponentsInChildren<Transform>();
        var pie = t.First(x => x.name == "LeftFoot"); var dedos = t.First(x => x.name == "LeftToes");
        bool girar = dedos.position.z < pie.position.z;
        go.transform.SetParent(cuerpo, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = girar ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        Debug.Log($"[Cáscara] modelo girado 180 = {girar}");
        return anim;
    }
}
