using System.Collections.Generic;
using System.IO;
using System.Linq;
using AfterLight;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

// Construye la interfaz del GDD (05 - Arte y Audio / 04 - Interfaz Visual; pantallas en 06 - Experiencia / 02 - UI y Menús)
// y monta la partida: menú principal → carga → Centro Hades con el soldado, HUD, pausa y fin de partida.
// Menú AfterLight > Construir interfaz y partida. Se puede repetir: rehace prefabs y objetos que crea.
// Medidas a 1920 × 1080, como el diseño. No guarda escenas que tengan cambios sin guardar.
public static class AfterLightUIBuilder
{
    const string FontsDir = "Assets/Art/Fonts/", SpritesDir = "Assets/Art/UI/";
    const string UiDir = "Assets/Level/UI/", ResDir = "Assets/Level/UI/Resources/UI/";
    const string MenuScene = "Assets/Level/Scenes/MenuPrincipal.unity", MapScene = "Assets/Level/Scenes/CentroHades.unity";
    const string TestScene = "Assets/Level/Scenes/SampleScene.unity", PlayerPrefab = "Assets/Level/Prefabs/Jugador.prefab";
    const string CameraPrefab = "Assets/Level/Prefabs/CamaraJuego.prefab";

    static readonly Color Blanco = Hex(0xECEAE4), Secundario = Hex(0xC9C9C9), Gris = Hex(0x8A8A8A), RojoTexto = Hex(0xFF5964);
    static readonly Color RojoInst = Hex(0xB52D3A), Linea = Hex(0x2E2E2E), FondoBarra = Hex(0x2A2A2A);
    static Color Hex(int rgb, float a = 1f) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

    static TMP_FontAsset FKelly, FInter, FInterBold, FKdam;
    static Sprite SLobo, SDestello, SMira, SGemaLlena, SGemaVacia, SRayo, SPanel, SSolido, SPildora, SHaz;

    [MenuItem("AfterLight/Construir interfaz y partida")]
    public static void Construir()
    {
        foreach (var path in new[] { MenuScene, MapScene, TestScene })
        {
            var s = SceneManager.GetSceneByPath(path);
            if (s.IsValid() && s.isDirty) { Debug.LogError($"[Interfaz] {path} tiene cambios sin guardar. Guárdala y vuelve a construir."); return; }
        }
        if (AssetDatabase.FindAssets("t:TMP_Settings").Length == 0)
        {
            TMP_PackageResourceImporter.ImportResources(true, false, false);
            Debug.LogWarning("[Interfaz] Importados los recursos esenciales de TextMeshPro. Vuelve a ejecutar AfterLight > Construir interfaz y partida.");
            return;
        }
        Directory.CreateDirectory(UiDir); Directory.CreateDirectory(ResDir);
        PrepararSprites();
        PrepararFuentes();

        // La escena del menú se crea vacía primero: con la escena temporal abierta Unity no deja crear otra.
        if (!File.Exists(MenuScene))
        {
            var nueva = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SaveScene(nueva, MenuScene);
            EditorSceneManager.CloseScene(nueva, true);
        }

        // Los prefabs se arman en una escena temporal para no ensuciar la escena abierta.
        var activa = SceneManager.GetActiveScene();
        var temporal = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temporal);
        try
        {
            Guardar(CrearPantallaCarga(), ResDir + "PantallaCarga.prefab");
            Guardar(CrearPantallaOpciones(), ResDir + "PantallaOpciones.prefab");
            Guardar(CrearPantallaCreditos(), ResDir + "PantallaCreditos.prefab");
            var hud = Guardar(CrearHUD(), UiDir + "HUD.prefab");
            var pausa = Guardar(CrearPausa(), UiDir + "Pausa.prefab");
            var fin = Guardar(CrearFinPartida(), UiDir + "FinPartida.prefab");
            var mejoras = Guardar(CrearPantallaMejoras(), UiDir + "PantallaMejoras.prefab");
            var jugador = CrearPrefabJugador();
            CrearMenuPrincipal();
            MontarCentroHades(jugador, hud, pausa, fin, mejoras);
        }
        finally
        {
            if (activa.IsValid() && activa.isLoaded) SceneManager.SetActiveScene(activa);
            EditorSceneManager.CloseScene(temporal, true);
        }
        EditorBuildSettings.scenes = new[] { MenuScene, MapScene, TestScene }.Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("[Interfaz] Construida: menú principal, carga, HUD, pausa y fin de partida; Centro Hades montado con el jugador.");
    }

    // ---------------------------------------------------------------- recursos
    static void PrepararSprites()
    {
        var bordes = new Dictionary<string, Vector4> { { "UI_Panel", new Vector4(6, 6, 6, 6) }, { "UI_Solido", new Vector4(4, 4, 4, 4) }, { "UI_Pildora", new Vector4(15, 0, 15, 0) } };
        foreach (var path in Directory.GetFiles(SpritesDir, "*.png"))
        {
            var p = path.Replace('\\', '/');
            var imp = (TextureImporter)AssetImporter.GetAtPath(p);
            string n = Path.GetFileNameWithoutExtension(p);
            imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.spriteBorder = bordes.TryGetValue(n, out var b) ? b : Vector4.zero;
            imp.SaveAndReimport();
        }
        CargarSprites();
    }

    static void CargarSprites()
    {
        Sprite S(string n) => AssetDatabase.LoadAssetAtPath<Sprite>(SpritesDir + n + ".png");
        SLobo = S("UI_Lobo"); SDestello = S("UI_Destello"); SMira = S("UI_Mira"); SGemaLlena = S("UI_Gema_Llena"); SGemaVacia = S("UI_Gema_Vacia");
        SRayo = S("UI_Rayo"); SPanel = S("UI_Panel"); SSolido = S("UI_Solido"); SPildora = S("UI_Pildora"); SHaz = S("UI_Haz");
    }

    static void PrepararFuentes()
    {
        TMP_FontAsset F(string ttf, string nombre)
        {
            string path = FontsDir + nombre + ".asset";
            var existente = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existente != null) return existente;
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontsDir + ttf);
            var fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = nombre;
            AssetDatabase.CreateAsset(fa, path);
            fa.material.name = nombre + " Material"; AssetDatabase.AddObjectToAsset(fa.material, fa);
            foreach (var tex in fa.atlasTextures) { tex.name = nombre + " Atlas"; AssetDatabase.AddObjectToAsset(tex, fa); }
            EditorUtility.SetDirty(fa);
            return fa;
        }
        FKelly = F("KellySlab-Regular.ttf", "KellySlab SDF"); FInter = F("Inter-Regular.ttf", "Inter SDF");
        FInterBold = F("Inter-Bold.ttf", "Inter Bold SDF"); FKdam = F("KdamThmorPro-Regular.ttf", "KdamThmorPro SDF");
        AssetDatabase.SaveAssets();
    }

    // Solo la pantalla «Elige una mejora» (la usa AfterLight > Montar subida de nivel y mejoras sin rehacer el resto).
    public static GameObject ConstruirPantallaMejoras()
    {
        Directory.CreateDirectory(UiDir);
        CargarSprites();
        PrepararFuentes();
        var activa = SceneManager.GetActiveScene();
        var temporal = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temporal);
        try { return Guardar(CrearPantallaMejoras(), UiDir + "PantallaMejoras.prefab"); }
        finally
        {
            if (activa.IsValid() && activa.isLoaded) SceneManager.SetActiveScene(activa);
            EditorSceneManager.CloseScene(temporal, true);
        }
    }

    static GameObject Guardar(GameObject go, string path)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    // ---------------------------------------------------------------- utilidades de interfaz
    static GameObject Lienzo(string nombre, int orden)
    {
        var go = new GameObject(nombre, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = orden;
        var cs = go.GetComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080); cs.matchWidthOrHeight = 0.5f;
        return go;
    }

    static RectTransform Nodo(Transform padre, string nombre)
    {
        var go = new GameObject(nombre, typeof(RectTransform));
        go.transform.SetParent(padre, false);
        return (RectTransform)go.transform;
    }

    static RectTransform Estirar(Transform padre, string nombre)
    {
        var r = Nodo(padre, nombre); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; return r;
    }

    // Esquina superior izquierda en coordenadas del diseño (1920 × 1080, y hacia abajo)
    static RectTransform Arriba(Transform padre, string nombre, float x, float y, float w, float h)
    {
        var r = Nodo(padre, nombre); r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); return r;
    }

    // Centrado en x (desplazado dx) con el centro vertical en y del diseño
    static RectTransform Centro(Transform padre, string nombre, float y, float w, float h, float dx = 0)
    {
        var r = Nodo(padre, nombre); r.anchorMin = r.anchorMax = new Vector2(0.5f, 1); r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = new Vector2(dx, -y); r.sizeDelta = new Vector2(w, h); return r;
    }

    static Image Img(RectTransform r, Sprite s, Color c, bool cortada = false)
    {
        var i = r.gameObject.AddComponent<Image>(); i.sprite = s; i.color = c; i.raycastTarget = false;
        if (cortada) i.type = Image.Type.Sliced;
        return i;
    }

    static TextMeshProUGUI Txt(RectTransform r, string texto, TMP_FontAsset f, float tam, Color c, TextAlignmentOptions al = TextAlignmentOptions.Center, float espaciado = 0)
    {
        var t = r.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = f; t.fontSize = tam; t.color = c; t.alignment = al; t.characterSpacing = espaciado;
        t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow; t.raycastTarget = false;
        t.text = texto;
        return t;
    }

    static TextMeshProUGUI Titulo(Transform p, string nombre, string texto, float y, float tam)
    {
        var t = Txt(Centro(p, nombre, y, 1760, tam * 1.2f), texto, FKelly, tam, Blanco, TextAlignmentOptions.Center, 6);
        t.enableAutoSizing = true; t.fontSizeMax = tam; t.fontSizeMin = tam * 0.5f;
        return t;
    }

    static void LineaInferior(Transform p, string ayuda)
    {
        var l = Nodo(p, "LineaInferior"); l.anchorMin = new Vector2(0, 1); l.anchorMax = new Vector2(1, 1); l.pivot = new Vector2(0.5f, 0.5f);
        l.anchoredPosition = new Vector2(0, -1040); l.sizeDelta = new Vector2(0, 1); Img(l, null, Hex(0x3A3A3A));
        if (ayuda != null) Txt(Centro(p, "Ayuda", 1063, 1200, 20), ayuda, FInter, 14, Gris);
    }

    static void Separador(Transform p, float y) => Img(Centro(p, "Separador", y, 528, 1), null, Linea);

    // Opción de menú con sus dos estados (ver OpcionMenu). Los destellos y guiones se colocan según el ancho del texto.
    static OpcionMenu Opcion(Transform padre, ListaOpciones lista, string texto, float y, bool habilitada = true)
    {
        var fila = Centro(padre, "Opcion_" + texto, y, 760, 56);
        var hit = Img(fila, null, new Color(0, 0, 0, 0)); hit.raycastTarget = true;
        var et = Txt(Estirar(fila, "Texto"), texto, FInter, 22, Secundario);
        float wN = et.GetPreferredValues(texto, 2000, 100).x;
        et.font = FInterBold; et.fontSize = 26; float wS = et.GetPreferredValues(texto, 2000, 100).x;
        et.font = FInter; et.fontSize = 22;
        var o = fila.gameObject.AddComponent<OpcionMenu>();
        o.Etiqueta = et; o.FuenteNormal = FInter; o.FuenteSeleccionada = FInterBold; o.Habilitada = habilitada;
        RectTransform Pieza(string n, float x, float w, float h) { var r = Centro(fila, n, 28, w, h, x); r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(x, 0); return r; }
        o.DestelloIzq = Img(Pieza("DestelloIzq", -(wS / 2 + 80), 90, 10), SDestello, Blanco);
        o.DestelloDer = Img(Pieza("DestelloDer", wS / 2 + 80, 90, 10), SDestello, Blanco);
        o.GuionIzq = Img(Pieza("GuionIzq", -(wN / 2 + 30), 28, 1.5f), null, Hex(0x5A5A5A));
        o.GuionDer = Img(Pieza("GuionDer", wN / 2 + 30, 28, 1.5f), null, Hex(0x5A5A5A));
        if (lista != null) lista.Opciones.Add(o);     // sin lista es una opción suelta (Volver en Opciones)
        o.MostrarSeleccion(false);
        return o;
    }

    static void AlElegir(OpcionMenu o, UnityAction accion) => UnityEventTools.AddPersistentListener(o.AlElegir, accion);

    static TMP_Text[] Resumen(Transform p, float yValor, float[] xs, string[] etiquetas, string[] valores, int rojo = -1)
    {
        var campos = new TMP_Text[xs.Length];
        for (int i = 0; i < xs.Length; i++)
        {
            campos[i] = Txt(Centro(p, "Valor_" + etiquetas[i], yValor, 240, 40, xs[i]), valores[i], FInterBold, 28, i == rojo ? RojoTexto : Blanco);
            Txt(Centro(p, "Etiqueta_" + etiquetas[i], yValor + 30, 240, 20, xs[i]), etiquetas[i], FInterBold, 14, Gris);
        }
        return campos;
    }

    // ---------------------------------------------------------------- pantallas
    static GameObject CrearPantallaCarga()
    {
        var root = Lienzo("PantallaCarga", 100);
        var grupo = root.AddComponent<CanvasGroup>();
        var pc = root.AddComponent<PantallaCarga>(); pc.Grupo = grupo;
        Img(Estirar(root.transform, "Fondo"), null, Color.black).raycastTarget = true;

        var carga = Estirar(root.transform, "PanelCarga"); pc.PanelCarga = carga.gameObject;
        Txt(Centro(carga, "Antetitulo", 434, 1200, 30), "CENTRO CIENTÍFICO DE HADES", FInterBold, 22, RojoTexto);
        Titulo(carga, "Titulo", "PREPARANDO DESPLIEGUE", 497, 96);
        var barra = Centro(carga, "Barra", 581, 528, 3); Img(barra, null, FondoBarra);
        var relleno = Nodo(barra, "Relleno"); relleno.anchorMin = relleno.anchorMax = relleno.pivot = new Vector2(0, 0.5f);
        relleno.anchoredPosition = Vector2.zero; relleno.sizeDelta = new Vector2(0, 3); Img(relleno, null, RojoInst);
        pc.BarraRelleno = relleno; pc.AnchoBarra = 528;
        Txt(Centro(carga, "Enlace", 624, 400, 20), "ENLACE", FInterBold, 14, RojoTexto);
        pc.MensajeEnlace = Txt(Centro(carga, "Mensaje", 652, 1400, 30), "", FInter, 20, Blanco);
        LineaInferior(carga, null);

        var error = Estirar(root.transform, "PanelError"); pc.PanelError = error.gameObject;
        Txt(Centro(error, "Antetitulo", 314, 1200, 30), "ERROR DE CARGA", FInterBold, 22, RojoTexto);
        Titulo(error, "Titulo", "DESPLIEGUE INTERRUMPIDO", 378, 96);
        Separador(error, 450);
        Txt(Centro(error, "Detalle", 492, 1400, 30), "Faltan elementos indispensables para iniciar la partida.", FInter, 20, Secundario);
        var lista = error.gameObject.AddComponent<ListaOpciones>();
        AlElegir(Opcion(error, lista, "REINTENTAR", 656), pc.Reintentar);
        AlElegir(Opcion(error, lista, "MENÚ PRINCIPAL", 730), pc.IrAlMenu);
        pc.OpcionesError = lista;
        LineaInferior(error, "↑ ↓  SELECCIONAR      ENTER  CONFIRMAR");
        error.gameObject.SetActive(false);
        return root;
    }

    static GameObject CrearHUD()
    {
        var root = Lienzo("HUD", 10);
        var h = root.AddComponent<HUD>(); var t = root.transform;
        h.Lienzo = (RectTransform)t;

        // Vida y batería
        Txt(Arriba(t, "VidaEtiqueta", 64, 64, 200, 22), "VIDA", FInterBold, 14, Gris, TextAlignmentOptions.Left);
        h.VidaValor = Txt(Arriba(t, "VidaValor", 194, 62, 200, 26), "", FKelly, 18, Blanco, TextAlignmentOptions.Right);
        Img(Arriba(t, "VidaFondo", 64, 94, 330, 16), null, FondoBarra);
        var vr = Arriba(t, "VidaRelleno", 64, 94, 330, 16); Img(vr, null, Blanco); h.VidaRelleno = vr;
        Txt(Arriba(t, "BateriaEtiqueta", 64, 134, 200, 22), "BATERÍA", FInterBold, 14, Gris, TextAlignmentOptions.Left);
        h.BateriaValor = Txt(Arriba(t, "BateriaValor", 194, 132, 200, 26), "", FKelly, 18, Blanco, TextAlignmentOptions.Right);
        h.BateriaCeldas = new Image[10];
        for (int i = 0; i < 10; i++) h.BateriaCeldas[i] = Img(Arriba(t, "Celda" + i, 64 + i * 33.33f, 164, 30, 14), null, Blanco);

        // Generadores
        Txt(Arriba(t, "GeneradoresEtiqueta", 64, 297, 300, 22), "GENERADORES", FInterBold, 14, Gris, TextAlignmentOptions.Left);
        h.Generadores = new HUD.FilaGenerador[3];
        for (int i = 0; i < 3; i++)
        {
            float y = 326 + i * 56;
            var fila = Arriba(t, "Generador" + i, 56, y, 300, 57);
            var g = new HUD.FilaGenerador { AnchoBarra = 214 };
            g.Rayo = Img(Arriba(fila, "Rayo", 8, 12, 16, 30), SRayo, Blanco);
            g.Nombre = Txt(Arriba(fila, "Nombre", 36, 4, 200, 26), "", FKelly, 18, Blanco, TextAlignmentOptions.Left);
            g.Estado = Txt(Arriba(fila, "Estado", 191, 6, 100, 22), "", FKelly, 14, Blanco, TextAlignmentOptions.Right);
            Img(Arriba(fila, "BarraFondo", 36, 40, 214, 3), null, Hex(0x333333));
            var br = Arriba(fila, "Barra", 36, 40, 214, 3); g.BarraImagen = Img(br, null, Blanco); g.Barra = br;
            g.Porcentaje = Txt(Arriba(fila, "Porcentaje", 191, 31, 100, 22), "", FKelly, 14, Gris, TextAlignmentOptions.Right);
            h.Generadores[i] = g;
        }

        // Reloj del Ascendido
        Txt(Centro(t, "RelojEtiqueta", 72, 400, 22), "EL ASCENDIDO LLEGA EN", FInterBold, 14, Gris);
        h.Reloj = Txt(Centro(t, "Reloj", 108, 400, 60), "", FKelly, 52, Blanco);
        Img(Centro(t, "RelojFondo", 141, 360, 3), null, FondoBarra);
        var rb = Nodo(t, "RelojBarra"); rb.anchorMin = rb.anchorMax = new Vector2(0.5f, 1); rb.pivot = new Vector2(0, 0.5f);
        rb.anchoredPosition = new Vector2(-180, -141); rb.sizeDelta = new Vector2(0, 3); Img(rb, null, RojoTexto); h.RelojBarra = rb;

        // Nivel, cristales, racha y potenciadores
        Txt(Arriba(t, "NivelEtiqueta", 1444, 62, 100, 22), "NIVEL", FInterBold, 14, Gris, TextAlignmentOptions.Left);
        h.Nivel = Txt(Arriba(t, "Nivel", 1444, 78, 100, 60), "", FKelly, 52, Blanco, TextAlignmentOptions.Left);
        h.CristalesTitulo = Txt(Arriba(t, "CristalesEtiqueta", 1512, 62, 200, 22), "", FInterBold, 14, Gris, TextAlignmentOptions.Left);
        h.GemaLlena = SGemaLlena; h.GemaVacia = SGemaVacia; h.Gemas = new Image[5];
        for (int i = 0; i < 5; i++) h.Gemas[i] = Img(Arriba(t, "Gema" + i, 1510 + i * 57, 94, 50, 43), SGemaLlena, Color.white);
        Txt(Arriba(t, "RachaEtiqueta", 1756, 62, 100, 22), "RACHA", FInterBold, 14, Gris, TextAlignmentOptions.Right);
        h.Racha = Txt(Arriba(t, "Racha", 1756, 78, 100, 60), "", FKelly, 52, RojoInst, TextAlignmentOptions.Right);
        Txt(Arriba(t, "PotenciadoresEtiqueta", 1444, 165, 200, 20), "POTENCIADORES", FKelly, 14, Gris, TextAlignmentOptions.Left);
        var pill = Arriba(t, "Potenciador", 1444, 196, 112, 30); Img(pill, SPildora, Hex(0xECEAE4, 0.6f), true);
        h.Potenciador = Txt(Estirar(pill, "Texto"), "", FKelly, 14, Blanco);

        // Mira
        var mira = Nodo(t, "Mira"); mira.anchorMin = mira.anchorMax = mira.pivot = new Vector2(0.5f, 0.5f); mira.sizeDelta = new Vector2(48, 48);
        Img(mira, SMira, Blanco); h.Mira = mira;

        // Interacción con un generador: «E Mantén para reparar» y el avance (la muestra InteraccionGenerador)
        var inter = Arriba(t, "Interaccion", 794, 792, 320, 44);
        var tecla = Arriba(inter, "Tecla", 0, 0, 40, 40); Img(tecla, SSolido, Hex(0xB52D3A, 0.33f), true);
        Txt(Estirar(tecla, "E"), "E", FKelly, 24, Blanco);
        h.InteraccionTexto = Txt(Arriba(inter, "Texto", 58, 4, 260, 30), "Mantén para reparar", FKelly, 24, Blanco, TextAlignmentOptions.Left);
        var barraInter = Arriba(inter, "Barra", 56, 40, 260, 3); Img(barraInter, null, FondoBarra);
        var rellenoInter = Nodo(barraInter, "Relleno"); rellenoInter.anchorMin = rellenoInter.anchorMax = rellenoInter.pivot = new Vector2(0, 0.5f);
        rellenoInter.anchoredPosition = Vector2.zero; rellenoInter.sizeDelta = new Vector2(0, 3); Img(rellenoInter, null, HUD.Rosa);
        h.Interaccion = inter.gameObject; h.InteraccionRelleno = rellenoInter; h.InteraccionAncho = 260;
        inter.gameObject.SetActive(false);

        // Munición y aviso de recarga
        h.Municion = Txt(Arriba(t, "Municion", 1300, 833, 200, 110), "", FKelly, 92, RojoInst, TextAlignmentOptions.Right);
        h.Cargador = Txt(Arriba(t, "Cargador", 1510, 892, 150, 40), "", FKelly, 32, Secundario, TextAlignmentOptions.Left);
        var aviso = Arriba(t, "AvisoRecarga", 1720, 858, 136, 40); Img(aviso, SSolido, Hex(0xB52D3A, 0.33f), true);
        h.AvisoRecarga = aviso.gameObject; h.AvisoTexto = Txt(Estirar(aviso, "Texto"), "R  RECARGAR", FKelly, 14, Blanco);

        // Mensaje de Enlace (aparece cuando un sistema llama a MostrarEnlace)
        var enl = Arriba(t, "Enlace", 592, 948, 1000, 60); h.Enlace = enl.gameObject.AddComponent<CanvasGroup>();
        Txt(Arriba(enl, "Etiqueta", 0, 0, 200, 22), "ENLACE", FInterBold, 14, RojoTexto, TextAlignmentOptions.Left);
        h.EnlaceTexto = Txt(Arriba(enl, "Texto", 0, 26, 1000, 30), "", FInter, 20, Blanco, TextAlignmentOptions.Left);
        return root;
    }

    static GameObject CrearPausa()
    {
        var root = Lienzo("Pausa", 50);
        var mp = root.AddComponent<MenuPausa>();
        var panel = Estirar(root.transform, "Panel"); mp.Panel = panel.gameObject;
        Img(panel, null, new Color(0, 0, 0, 0.94f)).raycastTarget = true;
        Txt(Centro(panel, "Antetitulo", 372, 800, 30), "SISTEMA EN ESPERA", FInterBold, 22, RojoTexto);
        Titulo(panel, "Titulo", "PAUSA", 458, 150);
        Separador(panel, 567);
        Txt(Centro(panel, "Lema", 605, 800, 24), "LA PARTIDA ESPERA EN LA OSCURIDAD", FInter, 16, Gris);
        var lista = panel.gameObject.AddComponent<ListaOpciones>(); mp.Lista = lista;
        AlElegir(Opcion(panel, lista, "REANUDAR", 690), mp.Reanudar);
        AlElegir(Opcion(panel, lista, "OPCIONES", 762), mp.AbrirOpciones);
        AlElegir(Opcion(panel, lista, "REINICIAR PARTIDA", 832), mp.ReiniciarPartida);
        AlElegir(Opcion(panel, lista, "ABANDONAR SISTEMA", 902), mp.AbandonarSistema);
        var r = Resumen(panel, 971, new float[] { -340, -140, 60, 260 }, new[] { "EL ASCENDIDO", "NIVEL", "RACHA", "GENERADORES" }, new[] { "04:58", "2", "5", "1/3" }, 2);
        mp.ResumenReloj = r[0]; mp.ResumenNivel = r[1]; mp.ResumenRacha = r[2]; mp.ResumenGeneradores = r[3];
        LineaInferior(panel, "↑ ↓  SELECCIONAR      ENTER  CONFIRMAR      ESC  REANUDAR");
        mp.Dialogo = CrearDialogo(panel);
        panel.gameObject.SetActive(false);
        return root;
    }

    // «Subida de nivel / Elige una mejora»: tres cartas de 400 × 500 con 40 px entre ellas (centradas), desde y 382.
    static GameObject CrearPantallaMejoras()
    {
        var root = Lienzo("PantallaMejoras", 55);
        var pm = root.AddComponent<PantallaMejoras>();
        var panel = Estirar(root.transform, "Panel"); pm.Panel = panel.gameObject;
        Img(panel, null, Color.black).raycastTarget = true;     // en espacio lineal un negro al 96 % deja ver el HUD
        Txt(Centro(panel, "Antetitulo", 182, 800, 30), "SUBIDA DE NIVEL", FInterBold, 22, RojoTexto);
        Titulo(panel, "Titulo", "ELIGE UNA MEJORA", 250, 100);
        Separador(panel, 330);
        for (int i = 0; i < 3; i++)
        {
            var carta = Centro(panel, "Carta" + i, 382 + 250, 400, 500, (i - 1) * 440);
            var cm = carta.gameObject.AddComponent<CartaMejora>(); cm.Raiz = carta;
            cm.Fondo = Img(Estirar(carta, "Fondo"), SSolido, CartaMejora.FondoNormal, true); cm.Fondo.raycastTarget = true;
            cm.Borde = Marco(carta, CartaMejora.BordeNormal);
            cm.Icono = Img(Centro(carta, "Icono", 115, 96, 96), null, RojoTexto); cm.Icono.preserveAspect = true;
            cm.Categoria = Txt(Centro(carta, "Categoria", 210, 360, 22), "", FInterBold, 14, RojoTexto);
            cm.Nombre = Txt(Centro(carta, "Nombre", 252, 380, 40), "", FKelly, 28, Blanco);
            cm.Nombre.enableAutoSizing = true; cm.Nombre.fontSizeMax = 28; cm.Nombre.fontSizeMin = 18;
            cm.Nivel = Txt(Centro(carta, "Nivel", 287, 360, 22), "", FInterBold, 14, Gris);
            cm.Efecto = Txt(Centro(carta, "Efecto", 354, 360, 60), "", FInter, 20, Blanco);
            cm.Efecto.textWrappingMode = TextWrappingModes.Normal;
            var boton = Centro(carta, "Boton", 437, 280, 48);
            cm.Boton = Img(boton, SSolido, CartaMejora.BotonNormal, true);
            cm.BotonBorde = Marco(boton, CartaMejora.ContornoBoton);
            cm.BotonTexto = Txt(Estirar(boton, "Texto"), "ELEGIR", FInterBold, 16, Gris);
            pm.Cartas[i] = cm;
        }
        pm.MensajeEnlace = Txt(Centro(panel, "Enlace", 943, 1600, 30), "", FInter, 18, Secundario);
        string flechas = FInter.HasCharacter('←', true, true) && FInter.HasCharacter('→', true, true) ? "← →" : "A  D";
        LineaInferior(panel, flechas + "  SELECCIONAR      ENTER  CONFIRMAR");
        panel.gameObject.SetActive(false);
        return root;
    }

    // Borde de 1 px con cuatro líneas de color sólido (el sprite del panel tiene alfa bajo y en espacio lineal no se
    // puede aclarar para el estado seleccionado).
    static Image[] Marco(RectTransform r, Color c)
    {
        var lados = new Image[4];
        var marco = Estirar(r, "Marco");
        for (int i = 0; i < 4; i++)
        {
            var l = Nodo(marco, "Lado" + i);
            bool horizontal = i < 2;
            l.anchorMin = horizontal ? new Vector2(0, i) : new Vector2(i - 2, 0);
            l.anchorMax = horizontal ? new Vector2(1, i) : new Vector2(i - 2, 1);
            l.pivot = horizontal ? new Vector2(0.5f, i) : new Vector2(i - 2, 0.5f);
            l.anchoredPosition = Vector2.zero;
            l.sizeDelta = horizontal ? new Vector2(0, 1) : new Vector2(1, 0);
            lados[i] = Img(l, null, c);
        }
        return lados;
    }

    static DialogoConfirmacion CrearDialogo(Transform padre)
    {
        var raiz = Estirar(padre, "Dialogo");
        Img(raiz, null, new Color(0, 0, 0, 0.6f)).raycastTarget = true;
        var d = raiz.gameObject.AddComponent<DialogoConfirmacion>(); d.SpriteSolido = SSolido; d.SpritePanel = SPanel;
        var caja = Centro(raiz, "Caja", 540, 720, 317); Img(caja, SSolido, Hex(0x0E0E0E), true);
        Img(Estirar(caja, "Borde"), SPanel, Color.white, true);
        Txt(Centro(raiz, "Antetitulo", 440, 700, 24), "CONFIRMACIÓN REQUERIDA", FInterBold, 16, RojoTexto);
        d.Pregunta = Txt(Centro(raiz, "Pregunta", 500, 700, 54), "", FKelly, 44, Blanco, TextAlignmentOptions.Center, 3);
        d.Detalle = Txt(Centro(raiz, "Detalle", 563, 700, 30), "", FInter, 20, Secundario);
        for (int i = 0; i < 2; i++)
        {
            var b = Centro(raiz, i == 0 ? "Cancelar" : "Confirmar", 624, 280, 48, i == 0 ? -152 : 152);
            var img = Img(b, SSolido, Color.white, true); img.raycastTarget = true;
            var txt = Txt(Estirar(b, "Texto"), i == 0 ? "CANCELAR" : "CONFIRMAR", FInterBold, 16, Blanco);
            var bd = b.gameObject.AddComponent<BotonDialogo>(); bd.Dialogo = d; bd.Indice = i;
            if (i == 0) { d.FondoCancelar = img; d.TextoCancelar = txt; } else { d.FondoConfirmar = img; d.TextoConfirmar = txt; }
        }
        raiz.gameObject.SetActive(false);
        return d;
    }

    // «Configuración / Opciones»: cuatro paneles de 400 × 420 desde x 100, cada 440, en y 270; Volver debajo.
    static GameObject CrearPantallaOpciones()
    {
        var root = Lienzo("PantallaOpciones", 70); var t = root.transform;
        var po = root.AddComponent<PantallaOpciones>();
        Img(Estirar(t, "Fondo"), null, Color.black).raycastTarget = true;
        Txt(Centro(t, "Antetitulo", 84, 800, 30), "CONFIGURACIÓN", FInterBold, 22, RojoTexto);
        Titulo(t, "Titulo", "OPCIONES", 156, 96);
        po.SeparadorResolucion = FKelly.HasCharacter('×', true, true) ? " × " : " x ";

        var ajustes = new List<AjusteOpcion>();
        var audio = PanelOpciones(t, "Audio", "AUDIO", 100);
        float y = 68;
        foreach (var (clave, etiqueta) in new[] { ("VolumenGeneral", "Volumen general"), ("Musica", "Música"), ("Efectos", "Efectos"), ("Voces", "Voces") })
        { ajustes.Add(Ajuste(audio, clave, etiqueta, y, true)); y += 53; }

        var video = PanelOpciones(t, "Video", "VIDEO", 540);
        ajustes.Add(Ajuste(video, "Resolucion", "Resolución", 68, false));
        ajustes.Add(Ajuste(video, "PantallaCompleta", "Pantalla completa", 110, false));
        ajustes.Add(Ajuste(video, "FiltroVHS", "Filtro VHS", 152, false));
        ajustes.Add(Ajuste(video, "Brillo", "Brillo", 194, true));

        // Solo informativo: la reasignación de teclas está por definir (GDD: Guardado y Configuración).
        var controles = PanelOpciones(t, "Controles", "CONTROLES", 980);
        y = 68;
        foreach (var (etiqueta, valor) in new[] { ("Mover", "W A S D"), ("Correr", "SHIFT"), ("Interactuar", "E"), ("Recargar", "R"), ("Disparar", "CLIC IZQUIERDO"), ("Pausa", "ESC") })
        {
            var fila = Arriba(controles, etiqueta, 33, y, 334, 24);
            Txt(Arriba(fila, "Etiqueta", 0, 0, 200, 24), etiqueta, FInter, 20, Blanco, TextAlignmentOptions.Left);
            Txt(Arriba(fila, "Valor", 134, 1, 200, 22), valor, FKelly, 18, Blanco, TextAlignmentOptions.Right);
            y += 42;
        }

        var acceso = PanelOpciones(t, "Accesibilidad", "ACCESIBILIDAD", 1420);
        ajustes.Add(Ajuste(acceso, "Subtitulos", "Subtítulos", 68, false));
        ajustes.Add(Ajuste(acceso, "TamanoTexto", "Tamaño de texto", 110, false));
        Txt(Arriba(acceso, "Nota", 33, 152, 334, 20), "Las demás opciones están por definir.", FInter, 16, Gris, TextAlignmentOptions.Left);

        po.Ajustes = ajustes.ToArray();
        po.Volver = Opcion(t, null, "VOLVER", 775);
        string lados = FInter.HasCharacter('←', true, true) && FInter.HasCharacter('→', true, true) ? "← →" : "A  D";
        LineaInferior(t, "↑ ↓  SELECCIONAR      " + lados + "  CAMBIAR      ESC  VOLVER");
        return root;
    }

    static RectTransform PanelOpciones(Transform padre, string nombre, string seccion, float x)
    {
        var r = Arriba(padre, nombre, x, 270, 400, 420);
        Img(r, null, Hex(0x0A0A0A));
        Marco(r, Hex(0x2A2A2A));
        Txt(Arriba(r, "Seccion", 33, 33, 300, 17), seccion, FInterBold, 14, RojoTexto, TextAlignmentOptions.Left);
        return r;
    }

    // Fila ajustable: etiqueta a la izquierda, valor a la derecha y, si lleva barra, una línea de 3 px debajo.
    static AjusteOpcion Ajuste(RectTransform panel, string clave, string etiqueta, float y, bool barra)
    {
        var fila = Arriba(panel, clave, 33, y, 334, barra ? 35 : 24);
        Img(fila, null, new Color(0, 0, 0, 0)).raycastTarget = true;
        var a = fila.gameObject.AddComponent<AjusteOpcion>(); a.Clave = clave;
        a.Marca = Img(Arriba(fila, "Marca", -14, 2, 3, 20), null, RojoInst); a.Marca.enabled = false;
        a.Etiqueta = Txt(Arriba(fila, "Etiqueta", 0, 0, 250, 24), etiqueta, FInter, 20, Blanco, TextAlignmentOptions.Left);
        a.Valor = Txt(Arriba(fila, "Valor", 134, 1, 200, 22), "", FKelly, 18, Blanco, TextAlignmentOptions.Right);
        if (barra)
        {
            var b = Arriba(fila, "Barra", 0, 32, 334, 3); Img(b, null, FondoBarra);
            var rel = Nodo(b, "Relleno"); rel.anchorMin = rel.anchorMax = rel.pivot = new Vector2(0, 0.5f);
            rel.anchoredPosition = Vector2.zero; rel.sizeDelta = new Vector2(0, 3); Img(rel, null, Blanco);
            a.Barra = b; a.Relleno = rel;
        }
        return a;
    }

    // «AfterLight / Créditos». Nombres y roles de Roles y Responsabilidades del GDD.
    static GameObject CrearPantallaCreditos()
    {
        var root = Lienzo("PantallaCreditos", 70); var t = root.transform;
        var pc = root.AddComponent<PantallaCreditos>();
        Img(Estirar(t, "Fondo"), null, Color.black).raycastTarget = true;
        Txt(Centro(t, "Antetitulo", 184, 800, 30), "AFTERLIGHT", FInterBold, 22, RojoTexto);
        Titulo(t, "Titulo", "CRÉDITOS", 270, 96);
        Separador(t, 345);

        void Rol(string nombre, string texto, float y) => Txt(Centro(t, nombre, y, 800, 20), texto, FInterBold, 14, Gris);
        void Nombre(string nombre, string texto, float y) => Txt(Centro(t, nombre, y, 1200, 46), texto, FKelly, 32, Blanco);

        Rol("Rol_Responsable", "RESPONSABLE DEL PROYECTO", 403);
        Nombre("Nombre_Responsable", "Gael Yannik Gutiérrez Hernández", 440);
        Rol("Rol_Equipo", "EQUIPO", 500);
        var equipo = new[]
        {
            ("PROGRAMACIÓN Y MODELO 3D", "José Roberto Fuentes Salinas"),
            ("ARTE", "Enrique Herrera Loeza"),
            ("DISEÑO DE INTERFAZ", "Julián Hernández Primo"),
            ("AUDIO", "Diego Rubén Correa Chávez"),
            ("NARRATIVA", "Jorge Alberto Alcazar Castellanos"),
        };
        for (int i = 0; i < equipo.Length; i++)
        {
            float y = 536 + i * 38;
            Txt(Centro(t, "Area_" + i, y, 400, 20, -215), equipo[i].Item1, FInterBold, 14, Gris, TextAlignmentOptions.Right);
            Txt(Centro(t, "Integrante_" + i, y, 520, 34, 275), equipo[i].Item2, FKelly, 26, Blanco, TextAlignmentOptions.Left);
        }
        Rol("Rol_Guia", "GUÍA DEL GDD", 745);
        Nombre("Nombre_Guia", "Ing. Luis Fernando Villafaña Rejón", 782);

        var lista = root.AddComponent<ListaOpciones>(); pc.Lista = lista;
        AlElegir(Opcion(t, lista, "VOLVER", 875), pc.Cerrar);
        LineaInferior(t, "ENTER  CONFIRMAR      ESC  VOLVER");
        return root;
    }

    // Solo Opciones y Créditos, sin rehacer el resto de la interfaz: guarda sus prefabs y habilita sus botones en el
    // menú principal y en la pausa (que son los mismos que pone Construir interfaz y partida).
    [MenuItem("AfterLight/Construir opciones y créditos")]
    public static void ConstruirOpcionesYCreditos()
    {
        var menu = SceneManager.GetSceneByPath(MenuScene);
        if (menu.IsValid() && menu.isDirty) { Debug.LogError($"[Interfaz] {MenuScene} tiene cambios sin guardar. Guárdala y vuelve a construir."); return; }
        Directory.CreateDirectory(ResDir);
        CargarSprites();
        PrepararFuentes();
        var activa = SceneManager.GetActiveScene();
        var temporal = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temporal);
        try
        {
            Guardar(CrearPantallaOpciones(), ResDir + "PantallaOpciones.prefab");
            Guardar(CrearPantallaCreditos(), ResDir + "PantallaCreditos.prefab");
        }
        finally
        {
            if (activa.IsValid() && activa.isLoaded) SceneManager.SetActiveScene(activa);
            EditorSceneManager.CloseScene(temporal, true);
        }

        // Pausa: Opciones → MenuPausa.AbrirOpciones
        var pausa = PrefabUtility.LoadPrefabContents(UiDir + "Pausa.prefab");
        try
        {
            var mp = pausa.GetComponent<MenuPausa>();
            Conectar(pausa.transform, "Opcion_OPCIONES", mp.AbrirOpciones);
            PrefabUtility.SaveAsPrefabAsset(pausa, UiDir + "Pausa.prefab");
        }
        finally { PrefabUtility.UnloadPrefabContents(pausa); }

        // Menú principal: Opciones y Créditos
        bool estaba = menu.IsValid() && menu.isLoaded;
        var escena = estaba ? menu : EditorSceneManager.OpenScene(MenuScene, OpenSceneMode.Additive);
        var mpr = escena.GetRootGameObjects().Select(r => r.GetComponentInChildren<MenuPrincipal>(true)).First(x => x != null);
        mpr.Lista = mpr.GetComponent<ListaOpciones>();
        Conectar(mpr.transform, "Opcion_OPCIONES", mpr.AbrirOpciones);
        Conectar(mpr.transform, "Opcion_CRÉDITOS", mpr.AbrirCreditos);
        EditorUtility.SetDirty(mpr);
        EditorSceneManager.MarkSceneDirty(escena);
        EditorSceneManager.SaveScene(escena);
        if (!estaba && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(escena, true);
        AssetDatabase.SaveAssets();
        Debug.Log("[Interfaz] Opciones y Créditos construidos y conectados al menú principal y a la pausa.");
    }

    static void Conectar(Transform raiz, string nombre, UnityAction accion)
    {
        var o = raiz.GetComponentsInChildren<OpcionMenu>(true).First(x => x.name == nombre);
        for (int i = o.AlElegir.GetPersistentEventCount() - 1; i >= 0; i--) UnityEventTools.RemovePersistentListener(o.AlElegir, i);
        UnityEventTools.AddPersistentListener(o.AlElegir, accion);
        o.Habilitada = true;
        o.MostrarSeleccion(false);
        EditorUtility.SetDirty(o);
        if (o.Etiqueta != null) EditorUtility.SetDirty(o.Etiqueta);
    }

    static GameObject CrearFinPartida()
    {
        var root = Lienzo("FinPartida", 60);
        var fp = root.AddComponent<FinPartida>();
        float[] xs = { -278, -100, 82, 296 }; string[] etiquetas = { "TIEMPO", "NIVEL", "REGISTROS", "GENERADORES" };

        var go = Estirar(root.transform, "GameOver"); fp.PanelGameOver = go.gameObject;
        Img(go, null, Color.black).raycastTarget = true;
        Txt(Centro(go, "Antetitulo", 234, 800, 30), "GAME OVER", FInterBold, 22, RojoTexto);
        fp.GameOverTitulo = Titulo(go, "Titulo", "OPERATIVO CAÍDO", 318, 150);
        Separador(go, 410);
        fp.GameOverCausa = Txt(Centro(go, "Causa", 452, 1400, 30), "La salud del soldado llegó a cero.", FInter, 20, Secundario);
        fp.ResumenGameOver = Resumen(go, 556, xs, etiquetas, new[] { "07:36", "6", "4/28", "1/3" });
        var lgo = go.gameObject.AddComponent<ListaOpciones>();
        AlElegir(Opcion(go, lgo, "REINTENTAR", 706), fp.Reintentar);
        AlElegir(Opcion(go, lgo, "MENÚ PRINCIPAL", 780), fp.IrAlMenu);
        LineaInferior(go, "↑ ↓  SELECCIONAR      ENTER  CONFIRMAR");

        var vi = Estirar(root.transform, "Victoria"); fp.PanelVictoria = vi.gameObject;
        Img(vi, null, Color.black).raycastTarget = true;
        fp.VictoriaAntetitulo = Txt(Centro(vi, "Antetitulo", 244, 1200, 30), "OPERACIÓN UMBRAL COMPLETADA", FInterBold, 22, RojoTexto);
        fp.VictoriaTitulo = Titulo(vi, "Titulo", "INFORMACIÓN RECUPERADA", 318, 100);
        Separador(vi, 406);
        Txt(Centro(vi, "Enlace", 508, 400, 20), "ENLACE", FInterBold, 14, RojoTexto);
        fp.VictoriaMensaje = Txt(Centro(vi, "Mensaje", 538, 1600, 30), "Eco-10, objetivo neutralizado. Información asegurada. Procede al punto de extracción.", FInter, 20, Blanco);
        fp.ResumenVictoria = Resumen(vi, 656, xs, etiquetas, new[] { "12:41", "9", "11/28", "2/3" });
        var lvi = vi.gameObject.AddComponent<ListaOpciones>();
        AlElegir(Opcion(vi, lvi, "VOLVER AL MENÚ", 806), fp.IrAlMenu);
        LineaInferior(vi, "ENTER  CONFIRMAR");
        go.gameObject.SetActive(false); vi.gameObject.SetActive(false);
        return root;
    }

    static void CrearMenuPrincipal()
    {
        var yaAbierta = SceneManager.GetSceneByPath(MenuScene);
        bool estabaAbierta = yaAbierta.IsValid() && yaAbierta.isLoaded;
        Scene escena = estabaAbierta ? yaAbierta : EditorSceneManager.OpenScene(MenuScene, OpenSceneMode.Additive);
        foreach (var r in escena.GetRootGameObjects()) Object.DestroyImmediate(r);
        var anterior = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(escena);

        // Con AudioListener: sin él Unity avisa en consola y la música del menú no se oiría.
        var cam = new GameObject("Camara", typeof(Camera), typeof(UniversalAdditionalCameraData), typeof(AudioListener));
        var c = cam.GetComponent<Camera>(); c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Color.black; c.orthographic = true;
        cam.tag = "MainCamera";
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        var root = Lienzo("MenuPrincipal", 0); var t = root.transform;
        var mp = root.AddComponent<MenuPrincipal>();
        Img(Estirar(t, "Fondo"), null, Color.black);
        Img(Estirar(t, "Haz"), SHaz, new Color32(0x12, 0x12, 0x12, 0xFF));   // el sprite lleva la forma; el tono va aquí
        var lobo = Nodo(t, "Emblema"); lobo.anchorMin = lobo.anchorMax = lobo.pivot = new Vector2(0.5f, 1);
        lobo.anchoredPosition = new Vector2(0, -200); lobo.sizeDelta = new Vector2(320, 360); Img(lobo, SLobo, Color.white);
        Txt(Centro(t, "Logotipo", 535, 1400, 170), "AFTER <color=#B52D3A>LIGHT</color>", FKdam, 150, Blanco);
        Separador(t, 607);
        Txt(Centro(t, "Lema", 643, 800, 24), "LA OSCURIDAD TE ESPERA", FInter, 16, Gris);
        var lista = root.AddComponent<ListaOpciones>(); mp.Lista = lista;
        AlElegir(Opcion(t, lista, "INICIAR DESPLIEGUE", 780), mp.IniciarDespliegue);
        AlElegir(Opcion(t, lista, "OPCIONES", 860), mp.AbrirOpciones);
        AlElegir(Opcion(t, lista, "CRÉDITOS", 936), mp.AbrirCreditos);
        AlElegir(Opcion(t, lista, "ABANDONAR SISTEMA", 1012), mp.AbandonarSistema);
        LineaInferior(t, "↑ ↓  SELECCIONAR      ENTER  CONFIRMAR");

        EditorSceneManager.SaveScene(escena, MenuScene);
        if (anterior.IsValid()) SceneManager.SetActiveScene(anterior);
        // Solo se cierra si la abrió el constructor: si el usuario la tenía abierta, cerrarla dejaba el editor en una
        // escena vacía sin título al terminar.
        if (!estabaAbierta && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(escena, true);
    }

    // El Character de SampleScene (soldado, arma, scripts) pasa a ser el prefab Jugador.
    static GameObject CrearPrefabJugador()
    {
        var existente = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        if (existente != null) { AsegurarLinterna(); return existente; }
        var abierta = SceneManager.GetSceneByPath(TestScene);
        bool estaba = abierta.IsValid() && abierta.isLoaded;
        var escena = estaba ? abierta : EditorSceneManager.OpenScene(TestScene, OpenSceneMode.Additive);
        var character = escena.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).First(x => x.name == "Character").gameObject;
        var prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(character, PlayerPrefab, InteractionMode.AutomatedAction);
        EditorSceneManager.SaveScene(escena);
        if (!estaba) EditorSceneManager.CloseScene(escena, true);
        AsegurarLinterna();
        return prefab;
    }

    // Linterna del soldado (GDD: la batería del HUD es la de la linterna). El Centro Hades no tiene luz general,
    // así que sin ella apenas se ve. Luz focal a la altura del pecho, hacia donde mira el jugador.
    static void AsegurarLinterna()
    {
        // Salida de la bala: la boca del arma en la pose de tiro (Shoot_Rifle f1), medida en una copia aparte para no
        // guardar la pose muestreada en el prefab. PlayerCombat dispara desde ahí aunque la animación lleve el arma cruzada.
        Vector3? salida = null;
        var shoot = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Models/Soldier/Cerberus_Soldier@Shoot.fbx").OfType<AnimationClip>()
                                 .FirstOrDefault(c => !c.name.StartsWith("__preview"));
        var vista = EditorSceneManager.NewPreviewScene();      // fuera de las escenas abiertas: no las ensucia
        var copia = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), vista);
        try
        {
            var soldado = copia.transform.Find("Cerberus_Soldier");
            var boca = copia.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "Boca");
            if (shoot != null && soldado != null && boca != null)
            {
                copia.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                soldado.localPosition = new Vector3(0f, soldado.localPosition.y, 0f);   // como queda abajo
                shoot.SampleAnimation(soldado.gameObject, 0f);
                salida = copia.transform.InverseTransformPoint(boca.position);
            }
        }
        finally { Object.DestroyImmediate(copia); EditorSceneManager.ClosePreviewScene(vista); }

        var root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
        try
        {
            // El modelo va centrado sobre el CharacterController (en SampleScene se había quedado 1 m atrás).
            var soldado = root.transform.Find("Cerberus_Soldier");
            if (soldado != null) soldado.localPosition = new Vector3(0f, soldado.localPosition.y, 0f);

            var t = root.transform.Find("Linterna");
            if (t == null) { t = new GameObject("Linterna").transform; t.SetParent(root.transform, false); }
            t.localPosition = new Vector3(0.15f, 0.35f, 0.3f);
            t.localRotation = Quaternion.Euler(26f, 0f, 0f);
            var luz = t.GetComponent<Light>();
            if (luz == null) luz = t.gameObject.AddComponent<Light>();     // ?? no sirve con los nulos falsos de Unity
            luz.type = LightType.Spot; luz.range = 16f; luz.spotAngle = 72f; luz.innerSpotAngle = 36f;
            luz.intensity = 30f; luz.color = new Color(1f, 0.96f, 0.88f); luz.shadows = LightShadows.Soft;

            // Luz tenue sobre el soldado para que se distinga desde la cámara cenital (sin sombras).
            var c = root.transform.Find("LuzCercana");
            if (c == null) { c = new GameObject("LuzCercana").transform; c.SetParent(root.transform, false); }
            c.localPosition = new Vector3(0f, 2.2f, 0f);
            var lc = c.GetComponent<Light>();
            if (lc == null) lc = c.gameObject.AddComponent<Light>();
            lc.type = LightType.Point; lc.range = 4f; lc.intensity = 1.6f; lc.color = new Color(0.82f, 0.88f, 1f); lc.shadows = LightShadows.None;

            if (salida.HasValue)
            {
                var sb = root.transform.Find("SalidaBala");
                if (sb == null) { sb = new GameObject("SalidaBala").transform; sb.SetParent(root.transform, false); }
                sb.localPosition = salida.Value; sb.localRotation = Quaternion.identity;
                var combate = root.GetComponent<AfterLight.PlayerCombat>();
                if (combate != null) combate.BulletOrigin = sb;
            }
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // La cámara del juego es el prefab CamaraJuego, para afinarla a mano (inclinación, distancia, adelanto) sin que el
    // builder la pise: solo se crea si no existe, con los valores por defecto de CamaraSeguimiento.
    public static GameObject CrearPrefabCamara()
    {
        var existente = AssetDatabase.LoadAssetAtPath<GameObject>(CameraPrefab);
        if (existente != null) return existente;
        var cam = new GameObject("CamaraJuego", typeof(Camera), typeof(UniversalAdditionalCameraData), typeof(AudioListener), typeof(CamaraSeguimiento));
        cam.tag = "MainCamera";
        var c = cam.GetComponent<Camera>(); c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Color.black; c.fieldOfView = 60f;
        var prefab = PrefabUtility.SaveAsPrefabAsset(cam, CameraPrefab);
        Object.DestroyImmediate(cam);
        return prefab;
    }

    static void MontarCentroHades(GameObject jugadorPrefab, GameObject hud, GameObject pausa, GameObject fin, GameObject mejoras)
    {
        var abierta = SceneManager.GetSceneByPath(MapScene);
        bool estaba = abierta.IsValid() && abierta.isLoaded;
        var escena = estaba ? abierta : EditorSceneManager.OpenScene(MapScene, OpenSceneMode.Additive);
        var nombres = new[] { "Jugador", "CamaraJuego", "HUD", "Pausa", "FinPartida", "PantallaMejoras", "EventSystem" };
        foreach (var r in escena.GetRootGameObjects()) if (nombres.Contains(r.name)) Object.DestroyImmediate(r);

        var inicio = escena.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(x => x.name == "PlayerStart");
        var jugador = (GameObject)PrefabUtility.InstantiatePrefab(jugadorPrefab, escena);
        jugador.name = "Jugador";
        if (inicio != null) jugador.transform.SetPositionAndRotation(inicio.position + Vector3.up * 1.0f, inicio.rotation);

        var cam = (GameObject)PrefabUtility.InstantiatePrefab(CrearPrefabCamara(), escena);
        cam.name = "CamaraJuego";
        var seg = cam.GetComponent<CamaraSeguimiento>(); seg.Objetivo = jugador.transform;
        seg.Colocar();   // inclinación, distancia y giro salen del prefab: aquí no se cambia ningún valor
        PrefabUtility.RecordPrefabInstancePropertyModifications(seg);           // sin esto el objetivo no se guarda en la escena
        PrefabUtility.RecordPrefabInstancePropertyModifications(cam.transform);

        foreach (var p in new[] { hud, pausa, fin, mejoras }) { var i = (GameObject)PrefabUtility.InstantiatePrefab(p, escena); i.name = p.name; }
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        SceneManager.MoveGameObjectToScene(es, escena);

        EditorSceneManager.MarkSceneDirty(escena);
        EditorSceneManager.SaveScene(escena);
        if (!estaba) EditorSceneManager.CloseScene(escena, true);
    }
}
