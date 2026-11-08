using System.Linq;
using AfterLight;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Monta la subida de nivel y la selección de mejoras (GDD: Economía y Recursos, Objetos y Coleccionables, UI y Menús).
// Menú AfterLight > Montar subida de nivel y mejoras. Se puede repetir:
// - Cartas CAR-001 a CAR-021 en Assets/Level/Data/Mejoras (UpgradeData), con los valores de AfterLight_Stats.xlsx.
//   Las distancias y velocidades pasan a la escala del prototipo (× 12/28.8: el arma alcanza 12 m y no 28.8 m), así
//   que +2.4 m queda en +1 m, +0.72 m/s en +0.3 m/s y +1.2 m en +0.5 m. CAR-006 y CAR-018 no aplican en el
//   prototipo (GDD) y no se ofrecen.
// - Iconos de Assets/Art/UI/Mejoras (exportados del Figma, «Icono mejora / …»).
// - Prefab Assets/Level/Prefabs/Cristal.prefab: cristal violeta #C18AFF con luz propia.
// - Jugador.prefab: FlashlightSystem, UpgradeSystem y ProgressionSystem.
// - Prefab de interfaz PantallaMejoras (AfterLightUIBuilder) y su instancia en CentroHades.unity.
public static class ProgresionSetup
{
    const string DataDir = "Assets/Level/Data/Mejoras";
    const string IconDir = "Assets/Art/UI/Mejoras/";
    const string CristalPath = "Assets/Level/Prefabs/Cristal.prefab";
    const string PickupPath = "Assets/Art/Kit_CERBERUS/FBX/SM_CRY_Pickup.fbx";
    const string PlayerPrefab = "Assets/Level/Prefabs/Jugador.prefab";
    const string MapScene = "Assets/Level/Scenes/CentroHades.unity";
    static readonly Color Violeta = new Color32(0xC1, 0x8A, 0xFF, 0xFF);

    // Id, nombre, categoría, estadística, valor por nivel, nivel máximo, efecto, disponible
    static readonly (string id, string nombre, string cat, UpgradeStat stat, float valor, int max, string efecto, bool disp)[] Cartas =
    {
        ("CAR-001", "Vitalidad reforzada", "Supervivencia", UpgradeStat.VidaMaxima, 20f, 5, "{0} PV máximos", true),
        ("CAR-002", "Blindaje reactivo", "Supervivencia", UpgradeStat.ReduccionDano, 0.05f, 5, "{0} de reducción de daño", true),
        ("CAR-003", "Respuesta de emergencia", "Supervivencia", UpgradeStat.Invulnerabilidad, 0.1f, 3, "{0} s de invulnerabilidad tras un golpe", true),
        ("CAR-004", "Celdas de reserva", "Batería", UpgradeStat.CapacidadBateria, 20f, 5, "{0} de capacidad de batería", true),
        ("CAR-005", "Consumo eficiente", "Batería", UpgradeStat.ConsumoLinternaEncendida, -0.1f, 5, "{0} de consumo con la linterna encendida", true),
        ("CAR-006", "Circuito de bajo consumo", "Batería", UpgradeStat.ConsumoLinternaApagada, -0.15f, 4, "{0} de consumo con la linterna apagada", false),
        ("CAR-007", "Última reserva", "Batería", UpgradeStat.MargenBateriaVacia, 1f, 3, "{0} s de margen con la batería vacía", true),
        ("CAR-008", "Óptica de largo alcance", "Linterna", UpgradeStat.AlcanceLinterna, 1f, 4, "{0} m de alcance de la linterna", true),
        ("CAR-009", "Haz expandido", "Linterna", UpgradeStat.AperturaHaz, 10f, 3, "{0}° de apertura del haz", true),
        ("CAR-010", "Exposición intensificada", "Linterna", UpgradeStat.DanoPorLuz, 0.05f, 5, "{0} al daño extra por luz", true),
        ("CAR-011", "Marca luminosa", "Linterna", UpgradeStat.PersistenciaDebilidad, 0.25f, 4, "{0} s de debilidad al salir del haz", true),
        ("CAR-012", "Munición reforzada", "Combate", UpgradeStat.DanoArma, 0.1f, 5, "{0} de daño del arma", true),
        ("CAR-013", "Gatillo optimizado", "Combate", UpgradeStat.Cadencia, 0.1f, 4, "{0} de cadencia de disparo", true),
        ("CAR-014", "Recarga táctica", "Combate", UpgradeStat.TiempoRecarga, -0.1f, 4, "{0} de tiempo de recarga", true),
        ("CAR-015", "Cargador ampliado", "Combate", UpgradeStat.Cargador, 2f, 4, "{0} balas por cargador", true),
        ("CAR-016", "Calibración balística", "Combate", UpgradeStat.AlcanceArma, 1f, 4, "{0} m de alcance del arma", true),
        ("CAR-017", "Paso ligero", "Movimiento", UpgradeStat.Velocidad, 0.3f, 4, "{0} m/s de velocidad al correr", true),
        ("CAR-018", "Avance táctico", "Movimiento", UpgradeStat.VelocidadApuntando, 0.25f, 4, "{0} m/s al apuntar", false),
        ("CAR-019", "Herramientas de campo", "Interacción", UpgradeStat.VelocidadReparacion, 2f, 5, "{0} puntos/s de reparación", true),
        ("CAR-020", "Recolector magnético", "Interacción", UpgradeStat.RadioRecoleccion, 0.5f, 4, "{0} m al radio de recolección", true),
        ("CAR-021", "Restauración vital", "Interacción", UpgradeStat.CuracionGenerador, 5f, 4, "{0} PV al restaurar un generador", true),
    };

    [MenuItem("AfterLight/Montar subida de nivel y mejoras")]
    public static void Montar()
    {
        var escenaMapa = SceneManager.GetSceneByPath(MapScene);
        if (escenaMapa.IsValid() && escenaMapa.isLoaded && escenaMapa.isDirty)
        {
            Debug.LogError("CentroHades tiene cambios sin guardar; guárdala o descártala y vuelve a montar la progresión.");
            return;
        }
        PrepararIconos();
        var catalogo = CrearCartas();
        var cristal = CrearCristal();
        PrepararJugador(catalogo, cristal);
        var pantalla = AfterLightUIBuilder.ConstruirPantallaMejoras();
        ColocarEnEscena(pantalla);
        AssetDatabase.SaveAssets();
        Debug.Log($"Progresión montada: {catalogo.Length} cartas ({catalogo.Count(c => c.Disponible)} disponibles), cristal, sistemas del jugador y pantalla de mejoras.");
    }

    static void PrepararIconos()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { IconDir.TrimEnd('/') }))
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            if (imp.textureType == TextureImporterType.Sprite && !imp.mipmapEnabled) continue;
            imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }
    }

    static UpgradeData[] CrearCartas()
    {
        Carpeta(DataDir);
        var lista = new UpgradeData[Cartas.Length];
        for (int i = 0; i < Cartas.Length; i++)
        {
            var c = Cartas[i];
            string ruta = $"{DataDir}/{c.id}.asset";
            var d = AssetDatabase.LoadAssetAtPath<UpgradeData>(ruta);
            if (d == null) { d = ScriptableObject.CreateInstance<UpgradeData>(); AssetDatabase.CreateAsset(d, ruta); }
            d.Id = c.id; d.Nombre = c.nombre; d.Categoria = c.cat; d.Stat = c.stat; d.ValorPorNivel = c.valor;
            d.NivelMaximo = c.max; d.Efecto = c.efecto; d.Disponible = c.disp;
            d.Icono = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconDir}Icono_{c.id}.png");
            EditorUtility.SetDirty(d);
            lista[i] = d;
        }
        return lista;
    }

    static Cristal CrearCristal()
    {
        Carpeta("Assets/Art/Materials/Enemigos");
        const string matRuta = "Assets/Art/Materials/Enemigos/Cristal_Experiencia.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matRuta);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matRuta); }
        mat.SetColor("_BaseColor", Violeta);
        mat.SetFloat("_Smoothness", 0.85f);
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        mat.SetColor("_EmissionColor", Violeta * 2.5f);
        EditorUtility.SetDirty(mat);

        var root = new GameObject("Cristal");
        try
        {
            var c = root.AddComponent<Cristal>();
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            visual.localPosition = new Vector3(0f, 0.45f, 0f);
            // El cristal de la Cáscara (SM_CRY_Pickup del kit); sin el kit, un octaedro de cubos girados.
            var pickup = AssetDatabase.LoadAssetAtPath<GameObject>(PickupPath);
            if (pickup != null)
            {
                var modelo = (GameObject)PrefabUtility.InstantiatePrefab(pickup, visual);
                modelo.name = "Cuerpo";
            }
            else
            {
                Pieza(visual, "Cuerpo", new Vector3(0f, 0f, 0f), new Vector3(45f, 0f, 45f), new Vector3(0.2f, 0.2f, 0.2f), mat);
                Pieza(visual, "Punta", new Vector3(0f, 0.12f, 0f), new Vector3(45f, 0f, 45f), new Vector3(0.11f, 0.11f, 0.11f), mat);
            }
            c.Visual = visual;
            var luz = new GameObject("Luz").AddComponent<Light>();
            luz.transform.SetParent(visual, false);
            luz.type = LightType.Point; luz.range = 2f; luz.intensity = 1.5f; luz.color = Violeta; luz.shadows = LightShadows.None;
            var guardado = PrefabUtility.SaveAsPrefabAsset(root, CristalPath);
            return guardado.GetComponent<Cristal>();
        }
        finally { Object.DestroyImmediate(root); }
    }

    static void Pieza(Transform padre, string nombre, Vector3 pos, Vector3 rot, Vector3 escala, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos; go.transform.localEulerAngles = rot; go.transform.localScale = escala;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static void PrepararJugador(UpgradeData[] catalogo, Cristal cristal)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab) == null)
        {
            Debug.LogWarning("No existe Jugador.prefab: monta antes la interfaz (AfterLight > Construir interfaz y partida).");
            return;
        }
        var root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
        try
        {
            if (root.GetComponent<Health>() == null) root.AddComponent<Health>().MaxHealth = 100f;
            if (root.GetComponent<PlayerHealth>() == null) root.AddComponent<PlayerHealth>();
            var linterna = Componente<FlashlightSystem>(root);
            var luz = root.transform.Find("Linterna");
            if (luz != null) linterna.Luz = luz.GetComponent<Light>();
            var mejoras = Componente<UpgradeSystem>(root);
            mejoras.Catalogo = catalogo.ToList();
            var progresion = Componente<ProgressionSystem>(root);
            progresion.CristalPrefab = cristal;
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void ColocarEnEscena(GameObject pantalla)
    {
        var abierta = SceneManager.GetSceneByPath(MapScene);
        bool estaba = abierta.IsValid() && abierta.isLoaded;
        var escena = estaba ? abierta : EditorSceneManager.OpenScene(MapScene, OpenSceneMode.Additive);
        foreach (var r in escena.GetRootGameObjects().Where(r => r.name == "PantallaMejoras")) Object.DestroyImmediate(r);
        var i = (GameObject)PrefabUtility.InstantiatePrefab(pantalla, escena);
        i.name = "PantallaMejoras";
        EditorSceneManager.MarkSceneDirty(escena);
        EditorSceneManager.SaveScene(escena);
        if (!estaba) EditorSceneManager.CloseScene(escena, true);
    }

    static void Carpeta(string ruta)
    {
        if (AssetDatabase.IsValidFolder(ruta)) return;
        int barra = ruta.LastIndexOf('/');
        Carpeta(ruta.Substring(0, barra));
        AssetDatabase.CreateFolder(ruta.Substring(0, barra), ruta.Substring(barra + 1));
    }

    // Sin ??: no sirve con los nulos falsos de Unity.
    static T Componente<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }
}
