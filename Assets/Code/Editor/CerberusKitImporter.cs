using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Importación de los modelos de AfterLight (kit CERBERUS, laboratorio, cristales y generador).
// - Texturas T_CRB_*, T_LAB_*, T_CRY_* y T_GEN_*: filtrado Point, sin mipmaps ni compresión (acabado pixelado).
//   Los mapas *_MetallicSmoothness se importan como datos lineales (sin sRGB).
// - Modelos SM_CRB_*, SM_LAB_*, SM_CRY_* y SM_GEN_*: cada hijo *_COL<n> se convierte en un BoxCollider de su padre y se elimina.
// - Hijos *_Cristales: los cristales de la Cáscara, con sus materiales Cascara_Cristal_Cube*.mat (Materials/Enemigos),
//   reasignados en el .meta de cada FBX (también con el menú AfterLight > Asignar cristales de la Cáscara al kit).
// - Hijos TRG_*: conservan su GameObject, pierden la malla y reciben un BoxCollider en modo trigger.
// - Hijos FX_Luz_Emergencia*: reciben una luz puntual roja de poco alcance (regla R5 del plano: solo marcan las esquinas del anillo).
// - Menú AfterLight > Crear prefabs: un prefab por modelo en la carpeta Prefabs; el generador
//   recibe los componentes GeneratorVisuals y Generador si los scripts están en el proyecto.
public class CerberusKitImporter : AssetPostprocessor
{
    static readonly string[] ModelPrefixes = { "SM_CRB_", "SM_LAB_", "SM_CRY_", "SM_GEN_" };
    static readonly string[] TexturePrefixes = { "T_CRB_", "T_LAB_", "T_CRY_", "T_GEN_" };

    void OnPreprocessTexture()
    {
        var file = Path.GetFileName(assetPath);
        if (!TexturePrefixes.Any(file.StartsWith)) return;
        var importer = (TextureImporter)assetImporter;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        if (Path.GetFileNameWithoutExtension(file).EndsWith("_MetallicSmoothness")) importer.sRGBTexture = false;
    }

    // Los cristales del kit son los de la Cáscara (hijo <pieza>_Cristales): usan sus mismos materiales.
    static readonly string[] CristalesCascara = { "Cascara_Cristal_Cube", "Cascara_Cristal_Cube_002", "Cascara_Cristal_Cube_003", "Cascara_Cristal_Cube_004" };
    const string CristalesDir = "Assets/Art/Materials/Enemigos/";

    // La reasignación se guarda en el .meta del FBX (externalObjects, por GUID). Si se resolviera durante la importación
    // (cargando el .mat en OnPostprocessModel), al cambiar de rama Unity podía importar el FBX antes que los materiales
    // y los cristales se quedaban con el material blanco que trae el FBX. Por eso, al terminar cada importación, las
    // piezas que todavía traen esos materiales reciben la reasignación y se reimportan una vez.
    static void OnPostprocessAllAssets(string[] importados, string[] borrados, string[] movidos, string[] movidosDesde)
    {
        var modelos = importados.Where(EsModeloDelKit).ToList();
        if (modelos.Count > 0) EditorApplication.delayCall += () => AsignarCristalesCascara(modelos);
    }

    static bool EsModeloDelKit(string ruta) =>
        ruta.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) && ModelPrefixes.Any(Path.GetFileName(ruta).StartsWith);

    [MenuItem("AfterLight/Asignar cristales de la Cáscara al kit")]
    static void AsignarCristalesMenu()
    {
        var rutas = ModelPrefixes.SelectMany(p => AssetDatabase.FindAssets(p + " t:Model")).Select(AssetDatabase.GUIDToAssetPath).Where(EsModeloDelKit).Distinct();
        Debug.Log($"AfterLight: cristales de la Cáscara asignados en {AsignarCristalesCascara(rutas)} modelos.");
    }

    static int AsignarCristalesCascara(IEnumerable<string> rutas)
    {
        var mats = CristalesCascara.Select(n => (n, m: AssetDatabase.LoadAssetAtPath<Material>(CristalesDir + n + ".mat")))
                                   .Where(x => x.m != null).ToList();
        int cambiados = 0;
        foreach (var ruta in rutas)
        {
            if (!(AssetImporter.GetAtPath(ruta) is ModelImporter imp)) continue;
            // Los materiales que el FBX trae sin reasignar aparecen como subassets del modelo.
            var internos = new HashSet<string>(AssetDatabase.LoadAllAssetsAtPath(ruta).OfType<Material>().Select(m => m.name));
            bool cambia = false;
            foreach (var (nombre, mat) in mats)
                if (internos.Contains(nombre)) { imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), nombre), mat); cambia = true; }
            if (cambia) { imp.SaveAndReimport(); cambiados++; }
        }
        return cambiados;
    }

    void OnPostprocessModel(GameObject root)
    {
        if (!ModelPrefixes.Any(root.name.StartsWith)) return;

        var colliders = new List<Transform>();
        var triggers = new List<Transform>();
        var emergencyLights = new List<Transform>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.Contains("_COL")) colliders.Add(t);
            else if (t.name.StartsWith("TRG_")) triggers.Add(t);
            else if (t.name.StartsWith("FX_Luz_Emergencia")) emergencyLights.Add(t);
        }

        foreach (var point in emergencyLights)
        {
            var light = point.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color32(0xFF, 0x59, 0x64, 0xFF);   // Alerta luminosa del GDD
            light.range = 4f;
            light.intensity = 2f;
            light.shadows = LightShadows.None;
        }

        foreach (var col in colliders)
        {
            var filter = col.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;

            var target = col.parent;
            var bounds = new Bounds();
            var first = true;
            foreach (var v in filter.sharedMesh.vertices)
            {
                var p = target.InverseTransformPoint(col.TransformPoint(v));
                if (first) { bounds = new Bounds(p, Vector3.zero); first = false; }
                else bounds.Encapsulate(p);
            }

            var box = target.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
            Object.DestroyImmediate(col.gameObject);
        }

        foreach (var trg in triggers)
        {
            var filter = trg.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;

            var box = trg.gameObject.AddComponent<BoxCollider>();
            box.center = filter.sharedMesh.bounds.center;
            box.size = filter.sharedMesh.bounds.size;
            box.isTrigger = true;
            var renderer = trg.GetComponent<MeshRenderer>();
            if (renderer != null) Object.DestroyImmediate(renderer);
            Object.DestroyImmediate(filter);
        }
    }

    [MenuItem("AfterLight/Crear prefabs (kit y generador)")]
    static void CreatePrefabs()
    {
        var visualsType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("GeneratorVisuals"))
            .FirstOrDefault(t => t != null);

        var created = 0;
        foreach (var prefix in ModelPrefixes)
        {
            foreach (var guid in AssetDatabase.FindAssets(prefix + " t:Model"))
            {
                var modelPath = AssetDatabase.GUIDToAssetPath(guid);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if (model == null || !model.name.StartsWith(prefix)) continue;

                var parent = Path.GetDirectoryName(Path.GetDirectoryName(modelPath)).Replace('\\', '/');
                var folder = parent + "/Prefabs";
                if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(parent, "Prefabs");

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
                if (prefix == "SM_GEN_" && visualsType != null && instance.GetComponent(visualsType) == null)
                {
                    var visuals = instance.AddComponent(visualsType);
                    visualsType.GetMethod("AutoAssign")?.Invoke(visuals, null);
                }
                // Lógica del generador (reparación, integridad, recarga): ver GeneradoresSetup.
                var generadorType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("AfterLight.Generador")).FirstOrDefault(t => t != null);
                if (prefix == "SM_GEN_" && generadorType != null && instance.GetComponent(generadorType) == null) instance.AddComponent(generadorType);
                PrefabUtility.SaveAsPrefabAsset(instance, $"{folder}/{model.name}.prefab");
                Object.DestroyImmediate(instance);
                created++;
            }
        }
        Debug.Log($"AfterLight: {created} prefabs creados.");
    }
}
