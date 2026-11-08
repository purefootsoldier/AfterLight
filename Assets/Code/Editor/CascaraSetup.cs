using System.Linq;
using AfterLight;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Monta el enemigo básico (GDD: Cáscara) y lo conecta con el jugador y el Centro Hades.
// Menú AfterLight > Montar enemigo Cáscara:
// - Prefab Assets/Level/Prefabs/Cascara.prefab: el hijo "Cuerpo" es el modelo animado si ya se exportó a
//   Assets/Art/Models/Cascara (CascaraModeloSetup) y, si no, el cuerpo provisional de primitivas; NavMeshAgent,
//   CapsuleCollider, Health, Cascara y la luz roja que anuncia el golpe. Si el prefab ya existe solo se rehace "Cuerpo"
//   y se conservan los valores del Inspector.
// - Jugador.prefab: Health (100) y PlayerHealth, que mueven la barra de vida del HUD y abren el Game Over.
// - CentroHades.unity: objeto raíz "Enemigos" con el DirectorIA, que compra Cáscaras con tickets (reemplaza solo ese objeto).
public static class CascaraSetup
{
    const string PrefabPath = "Assets/Level/Prefabs/Cascara.prefab";
    const string PlayerPrefab = "Assets/Level/Prefabs/Jugador.prefab";
    const string MapScene = "Assets/Level/Scenes/CentroHades.unity";
    const string MatDir = "Assets/Art/Materials/Enemigos";
    const float Alto = 1.8f, Radio = 0.35f;

    [MenuItem("AfterLight/Montar enemigo Cáscara")]
    public static void Montar()
    {
        var prefab = CrearPrefab();
        PrepararJugador();
        ColocarEnEscena(prefab);
        AssetDatabase.SaveAssets();
        Debug.Log("Cáscara montada: prefab, vida del jugador y spawner del Centro Hades.");
    }

    // ------------------------------------------------------------------ prefab
    static Cascara CrearPrefab()
    {
        var piel = CrearMaterial("Cascara_Piel", new Color(0.32f, 0.30f, 0.33f), Color.black, 0.25f);
        var cristal = CrearMaterial("Cascara_Cristal", new Color(0.55f, 0.25f, 0.95f), new Color(0.55f, 0.25f, 0.95f) * 2.2f, 0.8f);

        bool existia = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
        var root = existia ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("Cascara");
        try
        {
            var viejo = root.transform.Find("Cuerpo");
            if (viejo != null) Object.DestroyImmediate(viejo.gameObject);
            var cuerpo = new GameObject("Cuerpo").transform;
            cuerpo.SetParent(root.transform, false);

            // Con el modelo exportado (Assets/Art/Models/Cascara) el cuerpo es el modelo animado; si no, primitivas.
            Animator animador = null;
            if (CascaraModeloSetup.HayModelo) animador = CascaraModeloSetup.LlenarCuerpo(cuerpo, CascaraModeloSetup.PrepararAssets());
            else
            {
                // Silueta humana encorvada, con los brazos tendidos hacia delante (persecución).
                Pieza(cuerpo, PrimitiveType.Capsule, "Torso", new Vector3(0f, 1.0f, 0.02f), new Vector3(8f, 0f, 0f), new Vector3(0.52f, 0.42f, 0.4f), piel);
                Pieza(cuerpo, PrimitiveType.Sphere, "Cabeza", new Vector3(0f, 1.58f, 0.12f), Vector3.zero, new Vector3(0.28f, 0.3f, 0.28f), piel);
                Pieza(cuerpo, PrimitiveType.Capsule, "Pierna_I", new Vector3(-0.13f, 0.42f, 0f), Vector3.zero, new Vector3(0.18f, 0.42f, 0.18f), piel);
                Pieza(cuerpo, PrimitiveType.Capsule, "Pierna_D", new Vector3(0.13f, 0.42f, 0f), Vector3.zero, new Vector3(0.18f, 0.42f, 0.18f), piel);
                Pieza(cuerpo, PrimitiveType.Capsule, "Brazo_I", new Vector3(-0.3f, 1.2f, 0.3f), new Vector3(75f, 0f, 0f), new Vector3(0.14f, 0.34f, 0.14f), piel);
                Pieza(cuerpo, PrimitiveType.Capsule, "Brazo_D", new Vector3(0.3f, 1.2f, 0.3f), new Vector3(70f, 0f, 0f), new Vector3(0.14f, 0.34f, 0.14f), piel);
                // Primeros crecimientos cristalinos, todavía limitados (GDD).
                Pieza(cuerpo, PrimitiveType.Cube, "Cristal_Hombro", new Vector3(-0.22f, 1.38f, -0.05f), new Vector3(30f, 20f, 45f), new Vector3(0.1f, 0.22f, 0.1f), cristal);
                Pieza(cuerpo, PrimitiveType.Cube, "Cristal_Espalda", new Vector3(0.08f, 1.18f, -0.2f), new Vector3(-35f, 10f, 30f), new Vector3(0.08f, 0.18f, 0.08f), cristal);
                Pieza(cuerpo, PrimitiveType.Cube, "Cristal_Cabeza", new Vector3(0.1f, 1.72f, 0.08f), new Vector3(10f, 0f, -30f), new Vector3(0.06f, 0.14f, 0.06f), cristal);
            }

            var agente = Componente<NavMeshAgent>(root);
            agente.radius = Radio; agente.height = Alto; agente.baseOffset = 0f;
            agente.angularSpeed = 540f; agente.acceleration = 14f; agente.autoBraking = true;
            agente.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;

            var col = Componente<CapsuleCollider>(root);
            col.center = new Vector3(0f, Alto / 2f, 0f); col.height = Alto; col.radius = Radio;

            var vida = Componente<Health>(root);
            var c = Componente<Cascara>(root);
            if (!existia) vida.MaxHealth = 60f;    // propuesta: tres disparos del arma inicial

            var senal = root.transform.Find("Senal");
            if (senal == null) { senal = new GameObject("Senal").transform; senal.SetParent(root.transform, false); }
            senal.localPosition = new Vector3(0f, 1.3f, 0.45f);
            var luz = senal.GetComponent<Light>();
            if (luz == null) luz = senal.gameObject.AddComponent<Light>();
            luz.type = LightType.Point; luz.range = 3f; luz.color = HUD.Rojo; luz.shadows = LightShadows.None; luz.enabled = false;
            c.TelegraphLight = luz;
            c.FlashRenderers = cuerpo.GetComponentsInChildren<Renderer>();
            c.Animator = animador;

            var guardado = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            return guardado.GetComponent<Cascara>();
        }
        finally
        {
            if (existia) PrefabUtility.UnloadPrefabContents(root);
            else Object.DestroyImmediate(root);
        }
    }

    static void Pieza(Transform padre, PrimitiveType tipo, string nombre, Vector3 pos, Vector3 rot, Vector3 escala, Material mat)
    {
        var go = GameObject.CreatePrimitive(tipo);
        Object.DestroyImmediate(go.GetComponent<Collider>());    // la colisión es la cápsula del raíz
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = rot;
        go.transform.localScale = escala;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    static Material CrearMaterial(string nombre, Color color, Color emision, float suavidad)
    {
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Art/Materials", "Enemigos");
        string ruta = $"{MatDir}/{nombre}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, ruta);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", suavidad);
        if (emision.maxColorComponent > 0f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.SetColor("_EmissionColor", emision);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Sin ??: no sirve con los nulos falsos de Unity.
    static T Componente<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    // ------------------------------------------------------------------ jugador
    static void PrepararJugador()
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
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // ------------------------------------------------------------------ escena
    static void ColocarEnEscena(Cascara prefab)
    {
        var abierta = SceneManager.GetSceneByPath(MapScene);
        bool estaba = abierta.IsValid() && abierta.isLoaded;
        if (estaba && abierta.isDirty)
        {
            Debug.LogError("CentroHades tiene cambios sin guardar; guárdala o descártala y vuelve a montar la Cáscara.");
            return;
        }
        var escena = estaba ? abierta : EditorSceneManager.OpenScene(MapScene, OpenSceneMode.Additive);
        foreach (var r in escena.GetRootGameObjects().Where(r => r.name == "Enemigos")) Object.DestroyImmediate(r);

        var enemigos = new GameObject("Enemigos");
        SceneManager.MoveGameObjectToScene(enemigos, escena);
        var director = enemigos.AddComponent<DirectorIA>();
        director.Catalogo.Add(new TipoEnemigo { Nombre = "Cáscara", Prefab = prefab, Costo = 1, DesdeSegundo = 0f, Peso = 1f });

        EditorSceneManager.MarkSceneDirty(escena);
        EditorSceneManager.SaveScene(escena);
        if (!estaba) EditorSceneManager.CloseScene(escena, true);
    }
}
