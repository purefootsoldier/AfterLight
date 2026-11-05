using AfterLight;
using UnityEditor;
using UnityEngine;

// Monta los generadores jugables (GDD: Mecánica 03 y Sistema de generadores).
// Menú AfterLight > Montar generadores. Se puede repetir:
// - SM_GEN_Generator.prefab recibe el componente Generador: los tres del Centro Hades (Oeste, Este y Norte) lo heredan
//   aunque se reconstruya el mapa. AfterLight > Crear prefabs (kit y generador) también lo añade al rehacer el prefab.
// - Jugador.prefab recibe BatterySystem (batería de la linterna) e InteraccionGenerador (reparar con E).
// Después vuelve a montar la progresión para que las cartas de batería y generadores se ofrezcan.
public static class GeneradoresSetup
{
    const string GeneradorPrefab = "Assets/Art/Generador/Prefabs/SM_GEN_Generator.prefab";
    const string PlayerPrefab = "Assets/Level/Prefabs/Jugador.prefab";

    [MenuItem("AfterLight/Montar generadores")]
    public static void Montar()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(GeneradorPrefab) == null) { Debug.LogError("No existe " + GeneradorPrefab); return; }
        var gen = PrefabUtility.LoadPrefabContents(GeneradorPrefab);
        try
        {
            if (gen.GetComponent<Generador>() == null) gen.AddComponent<Generador>();
            PrefabUtility.SaveAsPrefabAsset(gen, GeneradorPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(gen); }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab) == null)
        {
            Debug.LogWarning("No existe Jugador.prefab: monta antes la interfaz (AfterLight > Construir interfaz y partida).");
            return;
        }
        var jugador = PrefabUtility.LoadPrefabContents(PlayerPrefab);
        try
        {
            if (jugador.GetComponent<BatterySystem>() == null) jugador.AddComponent<BatterySystem>();
            if (jugador.GetComponent<InteraccionGenerador>() == null) jugador.AddComponent<InteraccionGenerador>();
            PrefabUtility.SaveAsPrefabAsset(jugador, PlayerPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(jugador); }

        AssetDatabase.SaveAssets();
        ProgresionSetup.Montar();      // cartas de batería y generadores disponibles
        Debug.Log("Generadores montados: componente en el prefab del generador, batería y reparación en el Jugador.");
    }
}
