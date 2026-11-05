using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Construye el mapa del Centro Hades (planos-centro-hades.html) con el kit CERBERUS sobre la cuadrícula de 2 m.
// Menú AfterLight > Construir mapa del Centro Hades: reemplaza solo el objeto raíz "CentroHades" de la escena
// (el Jugador, la cámara y la interfaz que monta AfterLightUIBuilder se conservan), hornea el NavMesh y guarda.
// Centro de 48 × 48 m más las alas de la ampliación (80 × 64 m en total). Sin luces nuevas (regla R5).
public static class CentroHadesBuilder
{
    const string MapScene = "Assets/Level/Scenes/CentroHades.unity";
    const string NavMeshPath = "Assets/Level/Scenes/CentroHades/NavMesh-CentroHades.asset";
    const string Kit = "Assets/Art/Kit_CERBERUS/Prefabs/";
    const string Gen = "Assets/Art/Generador/Prefabs/";

    static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
    static readonly Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
    static readonly List<Vector2> posts = new List<Vector2>();
    static Transform root;
    static int count;
    static readonly List<string> faltan = new List<string>();

    [MenuItem("AfterLight/Construir mapa del Centro Hades")]
    public static void Construir()
    {
        var abierta = SceneManager.GetSceneByPath(MapScene);
        if (abierta.IsValid() && abierta.isLoaded && abierta.isDirty)
        {
            Debug.LogError("CentroHades tiene cambios sin guardar; guárdala o descártala antes de reconstruir el mapa.");
            return;
        }
        var escena = abierta.IsValid() && abierta.isLoaded ? abierta : EditorSceneManager.OpenScene(MapScene, OpenSceneMode.Single);
        SceneManager.SetActiveScene(escena);
        foreach (var r in escena.GetRootGameObjects()) if (r.name == "CentroHades") Object.DestroyImmediate(r);

        cache.Clear(); groups.Clear(); posts.Clear(); faltan.Clear(); count = 0;
        root = new GameObject("CentroHades").transform;
        SceneManager.MoveGameObjectToScene(root.gameObject, escena);

        Bloque();
        Ampliacion();
        foreach (var v in posts) Put("Muros/Postes", "SM_CRB_Corner_Post", v.x, 0, v.y);

        RenderSettings.skybox = null;                                     // oscuridad (regla R5)
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.05f, 0.055f, 0.07f);
        RenderSettings.fog = false;

        HornearNavMesh();
        EditorSceneManager.MarkSceneDirty(escena);
        EditorSceneManager.SaveScene(escena);
        AssetDatabase.SaveAssets();
        if (faltan.Count > 0) Debug.LogError("Centro Hades: faltan prefabs: " + string.Join(", ", faltan.Distinct()));
        Debug.Log($"Centro Hades: {count} piezas y {posts.Count} postes.");
    }

    // ------------------------------------------------------------------ utilidades
    static GameObject Prefab(string n)
    {
        if (cache.TryGetValue(n, out var p)) return p;
        p = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + n + ".prefab") ?? AssetDatabase.LoadAssetAtPath<GameObject>(Gen + n + ".prefab");
        if (p == null) faltan.Add(n);
        cache[n] = p;
        return p;
    }

    static Transform Group(string path)
    {
        if (groups.TryGetValue(path, out var g)) return g;
        Transform parent = root; string name = path;
        int i = path.LastIndexOf('/');
        if (i >= 0) { parent = Group(path.Substring(0, i)); name = path.Substring(i + 1); }
        g = new GameObject(name).transform;
        g.SetParent(parent, false);
        groups[path] = g;
        return g;
    }

    static GameObject Put(string group, string n, float x, float y, float z, float rot = 0f, string rename = null)
    {
        var p = Prefab(n);
        if (p == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(p, Group(group));
        go.transform.localPosition = new Vector3(x, y, z);
        go.transform.localRotation = Quaternion.Euler(0f, rot, 0f);
        if (rename != null) go.name = rename;
        count++;
        return go;
    }

    static void AddPost(Vector2 v) { if (!posts.Any(p => (p - v).sqrMagnitude < 0.001f)) posts.Add(v); }

    // Piso invisible solo de colisión (cara superior en y = 0). Las grietas de piso y la losa del foso son decorativas
    // y no tienen colisión propia: sin esto el jugador cae al vacío.
    static void SueloColision(float x, float z, float sx, float sz)
    {
        var go = new GameObject("Suelo_Colision");
        go.transform.SetParent(Group("Pisos/Colision"), false);
        go.transform.localPosition = new Vector3(x, 0f, z);
        var box = go.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, -0.05f, 0f);
        box.size = new Vector3(sx, 0.1f, sz);
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.NavigationStatic);
    }

    static void Grieta(float x, float z)
    {
        Put("Pisos", "SM_CRY_Floor_Breach", x, 0, z);
        SueloColision(x, z, 2f, 2f);
    }

    static Dictionary<float, string> D(params object[] kv)
    {
        var d = new Dictionary<float, string>();
        for (int i = 0; i < kv.Length; i += 2) d[System.Convert.ToSingle(kv[i])] = (string)kv[i + 1];
        return d;
    }

    // Línea de muro sobre la cuadrícula de 2 m. Aberturas por centro: D1 puerta de 2 m, D2 doble de 4 m,
    // W ventana, WR ventana rota (el vidrio cae hacia el frente de la pieza) y GAP brecha.
    static void Line(string group, bool alongX, float c, float a, float b, string fam, Dictionary<float, string> open)
    {
        open = open ?? new Dictionary<float, string>();
        float rot = alongX ? 0f : 90f;
        float p = a;
        while (p < b - 0.01f)
        {
            string kind = null; float center = 0f; float len = 2f;
            foreach (var kv in open)
            {
                float l = kv.Value == "D2" ? 4f : 2f;
                if (Mathf.Abs(kv.Key - l * 0.5f - p) < 0.01f) { kind = kv.Value; center = kv.Key; len = l; }
            }
            string piece;
            if (kind == null) { piece = "SM_" + fam + "_Wall_5m"; center = p + 1f; }
            else if (kind == "D2") piece = "SM_" + fam + "_Wall_Door_10m";
            else if (kind == "D1") piece = "SM_" + fam + "_Wall_Door_5m";
            else if (kind == "W") piece = "SM_LAB_Wall_Window_5m";
            else if (kind == "WR") piece = "SM_LAB_Wall_Window_Broken";
            else piece = null;
            if (piece != null)
            {
                if (alongX) Put(group, piece, center, 0f, c, rot); else Put(group, piece, c, 0f, center, rot);
            }
            else
            {
                AddPost(alongX ? new Vector2(p, c) : new Vector2(c, p));
                AddPost(alongX ? new Vector2(p + len, c) : new Vector2(c, p + len));
            }
            p += len;
        }
        AddPost(alongX ? new Vector2(a, c) : new Vector2(c, a));
        AddPost(alongX ? new Vector2(b, c) : new Vector2(c, b));
    }

    // ------------------------------------------------------------------ bloque central (48 × 48 m)
    static void Bloque()
    {
        var breaches = new List<Vector2> { new Vector2(11, 19), new Vector2(17, 15), new Vector2(19, 17) };
        for (int x = -23; x <= 23; x += 2)
        for (int z = -23; z <= 23; z += 2)
        {
            if (Mathf.Abs(x) == 1 && Mathf.Abs(z) == 1) continue;           // la losa del foso sustituye estas celdas
            if (breaches.Contains(new Vector2(x, z))) { Grieta(x, z); continue; }
            bool lab = (Mathf.Abs(x) > 12 && Mathf.Abs(z) < 12) || (x < -8 && z < -12) || (x < -8 && z > 12);
            Put("Pisos", lab ? "SM_LAB_Floor_5x5" : "SM_CRB_Floor_5x5", x, 0, z);
        }

        // Perímetro con las puertas hacia las alas de la ampliación.
        Line("Muros/Perimetro", true, 24, -24, 24, "CRB", D(-19, "D1", 9, "D1"));                 // Archivo-Talleres, Pozo-Galería
        Line("Muros/Perimetro", true, -24, -24, 24, "CRB", D(0, "D2"));                          // acceso principal
        Line("Muros/Perimetro", false, -24, -24, 24, "CRB", D(-19, "D1", -9, "D1", 9, "D1"));    // Cuarentena y Contención
        Line("Muros/Perimetro", false, 24, -24, 24, "CRB", D(-18, "D2", -9, "D1", 13, "D1"));    // Procesamiento y Muelle
        Line("Muros/Sur", true, -12, -24, 24, "CRB", D(-18, "D2", 0, "D2", 18, "D2"));
        Line("Muros/Sur", false, -8, -24, -12, "LAB", D(-18, "D2"));
        Line("Muros/Sur", false, 8, -24, -12, "CRB", D(-18, "D2"));
        Line("Muros/Laboratorios", false, -12, -12, 12, "LAB", D(-6, "D2", -1, "W", 1, "WR", 6, "D2"));   // el espécimen rompió una ventana
        Line("Muros/Laboratorios", false, 12, -12, 12, "LAB", D(-6, "D2", -1, "W", 1, "W", 6, "D2"));
        Line("Muros/Nucleo", true, -8, -8, 8, "CRB", D(0, "D2"));
        Line("Muros/Nucleo", true, 8, -8, 8, "CRB", D(0, "D2"));
        Line("Muros/Nucleo", false, -8, -8, 8, "CRB", D(0, "D2"));
        Line("Muros/Nucleo", false, 8, -8, 8, "CRB", D(0, "D2"));
        Line("Muros/Norte", true, 12, -24, 24, "CRB", D(-19, "D1", -5, "D1", 5, "D1", 19, "D1"));
        Line("Muros/Norte", false, -8, 12, 24, "LAB", D(17, "D1"));
        Line("Muros/Norte", false, 8, 12, 24, "CRB", D(19, "GAP"));

        Put("Puertas", "SM_CRB_Door_Leaf_Half_4m", -0.8f, 0, -24, 0, "Acceso principal (hoja izquierda)");
        Put("Puertas", "SM_CRB_Door_Leaf_Half_4m", 0.8f, 0, -24, 0, "Acceso principal (hoja derecha)");
        Put("Puertas", "SM_CRB_Door_Leaf_Jammed", -19, 0, 12, 0, "Archivo - Lab. Oeste (atascada)");
        Put("Puertas", "SM_CRB_Quarantine_Plastic", -8, 0, 17, 90, "Archivo - Sala de máquinas (cuarentena)");
        Put("Puertas", "SM_CRB_Quarantine_Plastic", -24, 0, -19, 90, "Enfermería - Cuarentena (cuarentena)");

        Put("Generadores", "SM_GEN_Generator", -19, 0, 1, 90, "Generador Oeste");
        Put("Generadores", "SM_GEN_Generator", 19, 0, -1, -90, "Generador Este");
        Put("Generadores", "SM_GEN_Generator", -1, 0, 19, 180, "Generador Norte");

        // Respiraderos: aparición de Vimers, a más de 9 m de los generadores.
        Put("Respiraderos", "SM_CRB_Vent_Floor_Torn", -23, 0, -15, 180);
        Put("Respiraderos", "SM_CRB_Vent_Floor", 23, 0, -23, 0);
        Put("Respiraderos", "SM_CRB_Vent_Floor", -23, 0, -11, 0);
        Put("Respiraderos", "SM_CRB_Vent_Floor", -23, 0, 11, 0);
        Put("Respiraderos", "SM_CRB_Vent_Floor_Torn", 23, 0, -11, 0);
        Put("Respiraderos", "SM_CRB_Vent_Floor", 23, 0, 11, 0);
        Put("Respiraderos", "SM_CRB_Vent_Wall", -22, 0, 23.9f, 180);
        Put("Respiraderos", "SM_CRB_Vent_Wall_Torn", 23.9f, 0, 15, -90);
        Put("Respiraderos", "SM_CRB_Vent_Floor_Torn", 13, 0, 15, 0);

        // Luces de emergencia: solo las esquinas del anillo (regla R5).
        foreach (var s in new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) })
            Put("Luces", "SM_CRB_Emergency_Light", s.x * 11.75f, 2.4f, s.y * 11.75f, Mathf.Atan2(-s.x, -s.y) * Mathf.Rad2Deg);

        Put("Senales", "SM_CRB_FloorSign_Vestibulo", 0, 0, -10, 180);
        Put("Senales", "SM_CRB_FloorSign_Enfermeria", -6.5f, 0, -18);
        Put("Senales", "SM_CRB_FloorSign_Almacen", 6.5f, 0, -18);
        Put("Senales", "SM_CRB_FloorSign_Laboratorio", -10, 0, -6);
        Put("Senales", "SM_CRB_FloorSign_Laboratorio", 10, 0, -6);
        Put("Senales", "SM_CRB_FloorSign_Maquinas", -5, 0, 10);
        Put("Senales", "SM_CRB_FloorSign_Archivo", -19, 0, 10);
        Put("Senales", "SM_CRB_FloorSign_Pozo", 19, 0, 10);

        // Vestíbulo: control de CERBERUS y lo que dejó la evacuación.
        const string V = "Sectores/Vestibulo";
        Put(V, "SM_LAB_Decon_Arch", 0, 0, -21.5f);
        Put(V, "SM_CRB_Containment_Barrier", -4, 0, -17.5f);
        Put(V, "SM_CRB_Containment_Barrier", 4, 0, -17.5f);
        Put(V, "SM_CRB_Panel_Wall", -7.9f, 1f, -14.5f, 90);
        Put(V, "SM_CRB_Puddle", 3, 0, -14, 20);
        Put(V, "SM_LAB_Evacuation_Debris", -3.5f, 0, -15, 20);
        var start = new GameObject("PlayerStart");
        start.transform.SetParent(Group(V), false);
        start.transform.localPosition = new Vector3(0f, 0f, -19f);

        // Enfermería.
        const string E = "Sectores/Enfermeria";
        foreach (var bx in new[] { -22.5f, -19.5f, -16.5f }) Put(E, "SM_LAB_Med_Bed", bx, 0, -22.8f);
        Put(E, "SM_LAB_Med_Curtain", -21, 0, -22, 90);
        Put(E, "SM_LAB_Med_Curtain", -18, 0, -22, 90);
        Put(E, "SM_LAB_Med_Cabinet", -22.5f, 0, -12.1f, 180);
        Put(E, "SM_LAB_Med_Cabinet", -14.5f, 0, -12.1f, 180);
        Put(E, "SM_LAB_Surgical_Lamp", -12, 0, -20, 200);
        Put(E, "SM_LAB_Med_Wall_Kit", -8.1f, 1.2f, -14, -90);
        Put(E, "SM_LAB_Papers", -13, 0, -16, 30);
        Put(E, "SM_CRB_Puddle", -15, 0, -15, -35);
        Put(E, "SM_LAB_Gurney_Overturned", -18, 0, -18.6f, 15);

        // Almacén.
        const string A = "Sectores/Almacen";
        Put(A, "SM_CRB_Crate_2m5", 10.6f, 0, -23.3f, 0);
        Put(A, "SM_CRB_Crate_2m5", 11.7f, 0, -23.3f, 8);
        Put(A, "SM_CRB_Crate_2m5", 10.6f, 0, -22.2f, -5);
        Put(A, "SM_CRB_Crate_1m25", 10.8f, 1f, -23.2f, 15);
        Put(A, "SM_CRB_Crate_2m5", 15.5f, 0, -15.5f, 12);
        Put(A, "SM_CRB_Crate_1m25", 16.4f, 0, -15.3f, -20);
        Put(A, "SM_CRB_Crate_2m5", 19.5f, 0, -20.5f, 0);
        Put(A, "SM_CRB_Crate_2m5", 19.5f, 0, -19.4f, 4);
        Put(A, "SM_CRB_Crate_2m5", 14, 0, -18, -10);
        Put(A, "SM_LAB_Instrument_Platform", 17, 0, -23.36f, 0);
        Put(A, "SM_LAB_Survey_Tripod", 20.5f, 0, -15, -135);
        Put(A, "SM_CRB_Panel_Wall_Damaged", 23.9f, 0.6f, -15, -90);

        // Laboratorio Oeste: contención biológica. Una ventana al anillo está reventada.
        const string LO = "Sectores/Lab_Oeste";
        Put(LO, "SM_LAB_Containment_Tube", -22.6f, 0, -7, 90);
        Put(LO, "SM_LAB_Containment_Tube", -22.6f, 0, -5, 90);
        Put(LO, "SM_LAB_Containment_Tube", -22.6f, 0, 5, 90);
        Put(LO, "SM_LAB_Containment_Tube_Broken", -22.6f, 0, 7, 90);
        Put(LO, "SM_LAB_Fume_Hood", -14, 0, -11.9f, 0);
        Put(LO, "SM_LAB_Glovebox", -21, 0, -10.4f, 0);
        Put(LO, "SM_LAB_Workbench", -15, 0, 11.9f, 180);
        Put(LO, "SM_LAB_Sample_Shelf", -21.5f, 0, 11.9f, 180);
        Put(LO, "SM_LAB_Eyewash", -12.6f, 0, 10, -90);
        Put(LO, "SM_LAB_Chair", -15, 0, 10.4f, 200);
        Put(LO, "SM_LAB_Papers", -17, 0, -3, 15);
        Put(LO, "SM_LAB_Sign_Crystal_Hazard", -23.9f, 1.8f, 0, 90);

        // Laboratorio Este: cristalografía; un archivador quedó engullido por los cristales.
        const string LE = "Sectores/Lab_Este";
        Put(LE, "SM_LAB_Crystal_Analyzer", 21, 0, -7, -90);
        Put(LE, "SM_LAB_Workbench", 14, 0, -11.9f, 0);
        Put(LE, "SM_LAB_Workbench", 15, 0, 11.9f, 180);
        Put(LE, "SM_LAB_Terminal", 16.5f, 0, 3.5f, 180);
        Put(LE, "SM_LAB_Sample_Shelf", 23.9f, 0, 6, -90);
        Put(LE, "SM_LAB_Containment_Tube_Broken", 21.5f, 0, 8.5f, -90);
        Put(LE, "SM_CRY_Wall_Growth", 23.9f, 0, 2, -90);
        Put(LE, "SM_CRY_Cluster_S", 22.6f, 0, 3.3f, 40);
        Put(LE, "SM_CRY_Overgrown_Cabinet", 22, 0, 11.9f, 180);
        Put(LE, "SM_LAB_Chair", 15, 0, 10.4f, 160);
        Put(LE, "SM_LAB_Papers", 16, 0, -4, -20);

        // Núcleo: arena del Ascendido.
        const string N = "Sectores/Nucleo";
        Put(N, "SM_CRY_Core_Pit", 0, 0, 0);
        SueloColision(0, 0, 4f, 4f);                                          // losa del foso (el brocal impide entrar al pozo)
        Put(N, "SM_CRY_Core_Emitter_Ring", 0, 0, 0);
        foreach (var s in new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) })
            Put(N, "SM_CRB_Column", s.x * 5, 0, s.y * 5);
        Put(N, "SM_CRY_Wall_Growth", -5, 0, 5.3f, 0);
        Put(N, "SM_CRY_Cluster_S", 3, 0, -2.6f, 40);
        Put(N, "SM_CRY_Cluster_S", -2.8f, 0, 2.9f, 200);

        // Anillo de servicio.
        const string R = "Sectores/Anillo";
        Put(R, "SM_CRB_FloorMark_Hazard_5m", 0, 0, -9, 0);
        Put(R, "SM_CRB_FloorMark_Hazard_5m", 0, 0, 9, 0);
        Put(R, "SM_CRB_FloorMark_Hazard_5m", -9, 0, 0, 90);
        Put(R, "SM_CRB_FloorMark_Hazard_5m", 9, 0, 0, 90);
        Put(R, "SM_CRB_Panel_Wall", -5, 1f, -8.1f, 180);
        Put(R, "SM_CRB_Panel_Wall_Damaged", 8.1f, 0.6f, 5, 90);
        foreach (var x in new[] { -6f, -4f, 4f, 6f }) Put(R, "SM_CRB_Cable_Tray", x, 2.6f, 8.1f, 0);
        Put(R, "SM_CRB_Containment_Barrier", -10.5f, 0, -2, 90);
        Put(R, "SM_CRB_Containment_Barrier", 10.5f, 0, 2, 90);
        Put(R, "SM_CRB_Puddle", 10, 0, -3, 90);

        // Archivo: servidores y terminal de Issac. El personal se atrincheró contra la puerta del Lab. Oeste.
        const string AR = "Sectores/Archivo";
        for (int i = 0; i < 10; i++)
        {
            Put(AR, "SM_LAB_Server_Rack", -22.3f, 0, 15f + i * 0.62f, 90);
            Put(AR, "SM_LAB_Server_Rack", -18.8f, 0, 15f + i * 0.62f, -90);
        }
        Put(AR, "SM_LAB_Tape_Rack", -23.6f, 0, 22.5f, 90);
        Put(AR, "SM_LAB_Tape_Drive", -16, 0, 23.5f, 180);
        Put(AR, "SM_LAB_Issac_Terminal", -12, 0, 23.9f, 180, "Terminal de Issac");
        foreach (var x in new[] { -15.5f, -15f, -14.5f }) Put(AR, "SM_LAB_File_Cabinet", x, 0, 12.1f, 0);
        Put(AR, "SM_LAB_Chair", -12, 0, 21.5f, 170);
        Put(AR, "SM_LAB_Papers", -13, 0, 16, 70);
        Put(AR, "SM_LAB_Barricade_Desks", -19, 0, 12.1f, 0);

        // Sala de máquinas.
        const string SM = "Sectores/Sala_Maquinas";
        for (int x = -6; x <= 6; x += 2) Put(SM, "SM_CRB_Pipe_Straight_5m", x, 2.3f, 23.72f, 0);
        Put(SM, "SM_LAB_Instrument_Platform", 6.4f, 0, 15, 90);
        Put(SM, "SM_LAB_Survey_Tripod", -6, 0, 22, 135);
        Put(SM, "SM_CRB_Panel_Wall", 3, 1f, 23.9f, 180);
        Put(SM, "SM_CRB_Panel_Wall", -3.5f, 1f, 23.9f, 180);
        Put(SM, "SM_CRB_Crate_1m25", -7.2f, 0, 14.5f, 10);
        Put(SM, "SM_CRB_Crate_1m25", -7.2f, 0, 13.9f, -15);
        Put(SM, "SM_CRB_Cable_Tray", -7.9f, 2.6f, 21, 90);
        Put(SM, "SM_CRB_Cable_Tray", -7.9f, 2.6f, 23, 90);

        // Pozo de extracción: estación de muestreo.
        const string P = "Sectores/Pozo";
        Put(P, "SM_LAB_Sample_Lift", 21, 0, 21, 180);
        foreach (var z in new[] { 19f, 17f, 15f }) Put(P, "SM_LAB_Sample_Track", 21, 0, z, 90);
        Put(P, "SM_LAB_Sample_Carrier", 21, 0, 16.2f, 90);
        Put(P, "SM_LAB_Core_Drill", 13, 0, 23.2f, 180);
        Put(P, "SM_CRY_Cluster_L", 16, 0, 19, 20);
        Put(P, "SM_CRY_Cluster_M", 23, 0, 17.5f, 0);
        Put(P, "SM_CRY_Beam", 19, 0, 23, 0);
        Put(P, "SM_CRY_Cluster_S", 9.2f, 0, 17.6f, 0);
        Put(P, "SM_CRY_Cluster_S", 9f, 0, 20.5f, 90);
        Put(P, "SM_CRY_Wall_Growth", 8.1f, 0, 16.8f, 90);
        Put(P, "SM_LAB_Sample_Cart", 10.5f, 0, 13.6f, 0, "Carro de muestra");
        Put(P, "SM_LAB_Survey_Tripod", 13.5f, 0, 20.5f, 45);
        Put(P, "SM_CRB_Quarantine_Tape", 16, 0, 13.4f, 0);
        Put(P, "SM_LAB_Sign_Crystal_Hazard", 15, 1.8f, 12.1f, 0);
    }

    // ------------------------------------------------------------------ alas de la ampliación
    static void Ampliacion()
    {
        Line("Muros/Ampliacion", false, -40, -24, 40, "CRB", null);
        Line("Muros/Ampliacion", false, 40, -24, 40, "CRB", null);
        Line("Muros/Ampliacion", true, 40, -40, 40, "CRB", null);
        Line("Muros/Ampliacion", true, -24, -40, -24, "CRB", null);
        Line("Muros/Ampliacion", true, -24, 24, 40, "CRB", null);
        Line("Muros/Ampliacion", true, 0, -40, -24, "LAB", D(-32, "D2"));
        Line("Muros/Ampliacion", true, 24, -40, -24, "CRB", D(-32, "D2"));
        Line("Muros/Ampliacion", true, 0, 24, 40, "CRB", D(32, "D2"));
        Line("Muros/Ampliacion", true, 24, 24, 40, "CRB", D(32, "D2"));
        Line("Muros/Ampliacion", false, -8, 24, 40, "CRB", D(32, "D2"));
        AddPost(new Vector2(-24, 0));
        AddPost(new Vector2(24, 0));

        var breaches = new List<Vector2> { new Vector2(-27, 13), new Vector2(9, 29), new Vector2(19, 35), new Vector2(29, 29), new Vector2(-1, 27), new Vector2(35, -17) };
        for (int x = -39; x <= 39; x += 2)
        for (int z = -23; z <= 39; z += 2)
        {
            if (Mathf.Abs(x) < 24 && z < 24) continue;
            if (breaches.Contains(new Vector2(x, z))) { Grieta(x, z); continue; }
            Put("Pisos", x < -24 && z < 24 ? "SM_LAB_Floor_5x5" : "SM_CRB_Floor_5x5", x, 0, z);
        }

        Put("Respiraderos", "SM_CRB_Vent_Floor_Torn", -37, 0, -19, 180);
        Put("Respiraderos", "SM_CRB_Vent_Wall", -39.9f, 0, -5, 90);
        Put("Respiraderos", "SM_CRB_Vent_Floor", -37, 0, 21, 0);
        Put("Respiraderos", "SM_CRB_Vent_Floor", -27, 0, 21, 0);
        Put("Respiraderos", "SM_CRB_Vent_Floor", -37, 0, 35, 0);
        Put("Respiraderos", "SM_CRB_Vent_Wall", -18, 0, 39.9f, 180);
        Put("Respiraderos", "SM_CRB_Vent_Floor_Torn", 1, 0, 35, 0);
        Put("Respiraderos", "SM_CRB_Vent_Floor_Torn", 35, 0, 35, 0);
        Put("Respiraderos", "SM_CRB_Vent_Wall_Torn", 20, 0, 39.9f, 180);
        Put("Respiraderos", "SM_CRB_Vent_Floor", 37, 0, 21, 0);
        Put("Respiraderos", "SM_CRB_Vent_Wall", 39.9f, 0, 9, -90);
        Put("Respiraderos", "SM_CRB_Vent_Floor_Torn", 37, 0, -23, 0);
        Put("Respiraderos", "SM_CRB_Vent_Wall", 39.9f, 0, -10, -90);

        // Cuarentena: pabellón de aislamiento.
        const string Q = "Sectores/Cuarentena";
        Put(Q, "SM_LAB_Decon_Arch", -26, 0, -19, 90);
        foreach (var bx in new[] { -38.5f, -35.5f, -32.5f, -29.5f }) Put(Q, "SM_LAB_Med_Bed", bx, 0, -22.8f);
        foreach (var cx in new[] { -37f, -34f, -31f }) Put(Q, "SM_LAB_Med_Curtain", cx, 0, -22, 90);
        Put(Q, "SM_LAB_Med_Bed", -38.8f, 0, -15, 90);
        Put(Q, "SM_LAB_Med_Bed", -38.8f, 0, -12, 90);
        Put(Q, "SM_LAB_Med_Curtain", -38.5f, 0, -13.5f, 0);
        Put(Q, "SM_LAB_Med_Cabinet", -26.5f, 0, -23.9f, 0);
        Put(Q, "SM_LAB_Surgical_Lamp", -30, 0, -18, 30);
        Put(Q, "SM_LAB_Eyewash", -24.5f, 0, -13, -90);
        Put(Q, "SM_CRB_Quarantine_Tape", -36, 0, -7, 0);
        Put(Q, "SM_CRB_Quarantine_Tape", -27, 0, -6, 0);
        Put(Q, "SM_CRB_Containment_Barrier", -37, 0, -2.5f, 0);
        Put(Q, "SM_LAB_Survey_Tripod", -34, 0, -10, 160);
        Put(Q, "SM_LAB_Papers", -31, 0, -13, 40);
        Put(Q, "SM_CRB_Puddle", -28, 0, -16, 60);
        Put(Q, "SM_LAB_Sign_Crystal_Hazard", -24.1f, 1.8f, -4, -90);
        Put(Q, "SM_LAB_Gurney_Overturned", -34.5f, 0, -18.2f, -20);

        // Contención de especímenes: aquí se hacían las exposiciones.
        const string C = "Sectores/Contencion";
        foreach (var z in new[] { 4f, 6f, 8f, 12f, 14f }) Put(C, "SM_LAB_Containment_Tube", -38.6f, 0, z, 90);
        Put(C, "SM_LAB_Containment_Tube_Broken", -38.6f, 0, 10, 90);
        Put(C, "SM_LAB_Containment_Tube_Broken", -38.6f, 0, 16.2f, 90);
        foreach (var z in new[] { 6f, 8f, 12f, 14f })
        {
            Put(C, "SM_LAB_Containment_Tube", -32, 0, z, -90);
            Put(C, "SM_LAB_Containment_Tube", -30, 0, z, 90);
        }
        Put(C, "SM_LAB_Fume_Hood", -24.1f, 0, 4, -90);
        Put(C, "SM_LAB_Glovebox", -26.5f, 0, 18.5f, 0);
        Put(C, "SM_LAB_Sample_Shelf", -29, 0, 23.9f, 180);
        Put(C, "SM_CRY_Wall_Growth", -26.5f, 0, 23.9f, 180);
        Put(C, "SM_CRY_Cluster_M", -35.5f, 0, 19.5f, 30);
        Put(C, "SM_CRY_Cluster_S", -37.4f, 0, 11.2f, 0);
        Put(C, "SM_CRY_Cluster_S", -36.8f, 0, 17.2f, 120);
        Put(C, "SM_LAB_Sign_Crystal_Hazard", -24.1f, 1.8f, 14, -90);
        Put(C, "SM_LAB_Chair", -27.5f, 0, 6, 250);
        Put(C, "SM_LAB_Papers", -34, 0, 2.5f, 10);
        Put(C, "SM_LAB_Exposure_Chair", -26.8f, 0, 16, 90);

        // Talleres de mantenimiento.
        const string T = "Sectores/Talleres";
        Put(T, "SM_LAB_Instrument_Platform", -36, 0, 39.36f, 180);
        Put(T, "SM_LAB_Instrument_Platform", -30, 0, 39.36f, 180);
        Put(T, "SM_LAB_Workbench", -26, 0, 39.9f, 180);
        Put(T, "SM_CRB_Panel_Wall", -22.5f, 1f, 39.9f, 180);
        Put(T, "SM_CRB_Panel_Wall_Damaged", -14, 0.6f, 39.9f, 180);
        foreach (var x in new[] { -16f, -14f, -12f, -10f }) Put(T, "SM_CRB_Pipe_Straight_5m", x, 2.3f, 24.25f, 0);
        foreach (var z in new[] { 27f, 29f, 31f }) Put(T, "SM_CRB_Cable_Tray", -39.9f, 2.6f, z, 90);
        Put(T, "SM_CRB_Crate_2m5", -38.3f, 0, 25.8f, 0);
        Put(T, "SM_CRB_Crate_2m5", -37.2f, 0, 25.8f, 6);
        Put(T, "SM_CRB_Crate_1m25", -38.2f, 1f, 25.9f, 20);
        Put(T, "SM_CRB_Crate_2m5", -23, 0, 27, 15);
        Put(T, "SM_CRB_Crate_1m25", -22, 0, 26.6f, -10);
        Put(T, "SM_LAB_Survey_Tripod", -28, 0, 30, 200);
        Put(T, "SM_CRB_Containment_Barrier", -13, 0, 33, 90);
        Put(T, "SM_LAB_Terminal", -11, 0, 37.5f, 0);
        Put(T, "SM_CRB_Puddle", -20, 0, 31, 10);

        // Galería de extracción: muestreo profundo.
        const string G = "Sectores/Galeria";
        for (int x = -5; x <= 35; x += 2) Put(G, "SM_LAB_Sample_Track", x, 0, 32, 0);
        Put(G, "SM_LAB_Sample_Carrier", 3, 0, 32, 0);
        Put(G, "SM_LAB_Sample_Carrier", 22, 0, 32, 0);
        Put(G, "SM_LAB_Sample_Lift", 37, 0, 37, 180);
        Put(G, "SM_LAB_Core_Drill", -2, 0, 39.2f, 180);
        Put(G, "SM_CRY_Beam", 14, 0, 38, 0);
        Put(G, "SM_CRY_Beam", 26, 0, 27, 180);
        Put(G, "SM_CRY_Cluster_L", 6, 0, 37, 0);
        Put(G, "SM_CRY_Cluster_L", 24, 0, 37.5f, 60);
        Put(G, "SM_CRY_Cluster_L", 37, 0, 27, 140);
        Put(G, "SM_CRY_Cluster_M", 17, 0, 27, 90);
        Put(G, "SM_CRY_Cluster_M", 4, 0, 27.5f, 200);
        foreach (var p in new[] { new Vector3(10, 0, 30), new Vector3(20.5f, 0, 35.5f), new Vector3(29.5f, 0, 30), new Vector3(-0.5f, 0, 28.5f), new Vector3(12, 0, 36) })
            Put(G, "SM_CRY_Cluster_S", p.x, 0, p.z, p.x * 37f % 360f);
        Put(G, "SM_LAB_Instrument_Platform", 12, 0, 24.64f, 0);
        Put(G, "SM_LAB_Survey_Tripod", 18, 0, 29.5f, 30);
        Put(G, "SM_LAB_Sign_Crystal_Hazard", -7.9f, 1.8f, 28, 90);

        // Muelle de carga.
        const string M = "Sectores/Muelle";
        foreach (var p in new[] { new Vector3(26.5f, 0, 3.5f), new Vector3(27.6f, 0, 3.5f), new Vector3(26.5f, 0, 4.6f), new Vector3(36.5f, 0, 4.5f), new Vector3(37.6f, 0, 4.5f), new Vector3(37.6f, 0, 5.6f), new Vector3(26.5f, 0, 19), new Vector3(27.6f, 0, 19.2f), new Vector3(36.5f, 0, 17), new Vector3(37.6f, 0, 17), new Vector3(36.5f, 0, 18.1f) })
            Put(M, "SM_CRB_Crate_2m5", p.x, 0, p.z, (p.x + p.z) * 7f % 12f - 6f);
        Put(M, "SM_CRB_Crate_1m25", 26.7f, 1f, 3.6f, 15);
        Put(M, "SM_CRB_Crate_1m25", 37f, 1f, 17.4f, -20);
        Put(M, "SM_LAB_Sample_Carrier", 38, 0, 11, 0);
        Put(M, "SM_CRB_Containment_Barrier", 28, 0, 9, 0);
        Put(M, "SM_LAB_Survey_Tripod", 34.5f, 0, 21, 225);
        Put(M, "SM_LAB_Instrument_Platform", 39.36f, 0, 14, -90);
        Put(M, "SM_CRB_Puddle", 33, 0, 12, 0);

        // Procesamiento de muestras.
        const string PR = "Sectores/Procesamiento";
        Put(PR, "SM_LAB_Core_Drill", 39.2f, 0, -6, -90);
        Put(PR, "SM_LAB_Core_Drill", 39.2f, 0, -14, -90);
        for (int x = 27; x <= 35; x += 2) Put(PR, "SM_LAB_Sample_Track", x, 0, -6, 0);
        Put(PR, "SM_LAB_Sample_Carrier", 31, 0, -6, 0);
        Put(PR, "SM_LAB_Crystal_Analyzer", 29, 0, -21.5f, 0);
        Put(PR, "SM_LAB_Instrument_Platform", 32.5f, 0, -23.36f, 0);
        Put(PR, "SM_CRB_Crate_2m5", 34, 0, -21, 5);
        Put(PR, "SM_CRB_Crate_2m5", 35.1f, 0, -21, -8);
        Put(PR, "SM_LAB_Terminal", 26.5f, 0, -12, 90);
        Put(PR, "SM_CRY_Cluster_M", 37, 0, -18.5f, 70);
        Put(PR, "SM_CRY_Wall_Growth", 27, 0, -0.1f, 180);
        Put(PR, "SM_LAB_Survey_Tripod", 30, 0, -15, 300);
    }

    // ------------------------------------------------------------------ NavMesh
    static void HornearNavMesh()
    {
        var surface = root.gameObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        Physics.SyncTransforms();
        surface.BuildNavMesh();
        var existente = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath);
        if (existente != null)
        {
            EditorUtility.CopySerialized(surface.navMeshData, existente);   // conserva el GUID del asset
            existente.name = System.IO.Path.GetFileNameWithoutExtension(NavMeshPath);
            surface.RemoveData();
            surface.navMeshData = existente;
            surface.AddData();
            EditorUtility.SetDirty(existente);
        }
        else
        {
            if (!AssetDatabase.IsValidFolder("Assets/Level/Scenes/CentroHades")) AssetDatabase.CreateFolder("Assets/Level/Scenes", "CentroHades");
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
        }
        EditorUtility.SetDirty(surface);
    }
}
