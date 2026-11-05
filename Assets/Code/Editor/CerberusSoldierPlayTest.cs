using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Prueba en Play del soldado animado (menú AfterLight > Probar soldado, o en modo batch con
// -executeMethod CerberusSoldierPlayTest.Run). Abre SampleScene, entra en Play y maneja al jugador con un teclado
// y un ratón virtuales (W para correr, clic para disparar, R para recargar), así pasa por InputHandler como en el juego.
// Guarda capturas de una cámara de prueba y resultado.txt en la carpeta de la variable SOLDIER_TEST_OUT
// (por defecto Temp/SoldierTest). En modo batch cierra Unity al terminar.
[InitializeOnLoad]
public static class CerberusSoldierPlayTest
{
    const string Flag = "CerberusSoldierPlayTest", OutKey = "CerberusSoldierPlayTestOut";
    const string ScenePath = "Assets/Level/Scenes/SampleScene.unity";

    static bool _init;
    static float _t0;
    static Transform _character;
    static Animator _anim;
    static AfterLight.PlayerCombat _combat;
    static Keyboard _kb;
    static Mouse _mouse;
    static Camera _cam;
    static RenderTexture _rt;
    static readonly StringBuilder _log = new StringBuilder();
    static Vector3 _runStart; static float _runStartT = -1f;
    static int _captures;
    static InputSettings _savedSettings;
    static float _lastShotCaptured = -1f;

    static CerberusSoldierPlayTest()
    {
        if (!SessionState.GetBool(Flag, false)) return;
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += OnState;
    }

    [MenuItem("AfterLight/Probar soldado")]
    public static void Run()
    {
        string outDir = Environment.GetEnvironmentVariable("SOLDIER_TEST_OUT");
        if (string.IsNullOrEmpty(outDir)) outDir = Path.GetFullPath("Temp/SoldierTest");
        Directory.CreateDirectory(outDir);
        SessionState.SetString(OutKey, outDir);
        SessionState.SetBool(Flag, true);
        _init = false; _done.Clear(); _log.Clear(); _runStartT = -1f; _lastShotCaptured = -1f;
        // Con "Enter Play Mode Options" sin recarga de dominio el constructor estático no vuelve a correr.
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged -= OnState; EditorApplication.playModeStateChanged += OnState;
        EditorSceneManager.OpenScene(ScenePath);
        EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
    }

    static void OnState(PlayModeStateChange s)
    {
        if (s != PlayModeStateChange.EnteredEditMode) return;
        SessionState.SetBool(Flag, false);
        EditorApplication.update -= Tick;
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        if (!_init)
        {
            _init = true;
            _t0 = Time.time;
            _savedSettings = InputSystem.settings;
            var s = ScriptableObject.Instantiate(InputSystem.settings);
            s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = s;
            _kb = InputSystem.AddDevice<Keyboard>("TestKeyboard");
            _mouse = InputSystem.AddDevice<Mouse>("TestMouse");
            _character = GameObject.Find("Character").transform;
            _anim = _character.GetComponentInChildren<Animator>();
            _combat = _character.GetComponent<AfterLight.PlayerCombat>();
            foreach (var smr in _character.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
            _cam = new GameObject("CamaraPrueba").AddComponent<Camera>();
            _cam.fieldOfView = 40f;
            _rt = new RenderTexture(720, 720, 24);
            _log.AppendLine("t | fase | Speed | capa Arriba (peso, estado) | posición | munición");
            return;
        }
        float t = Time.time - _t0;

        bool w = t >= 0.8f && t < 2.8f || t >= 7.0f && t < 8.3f;
        bool fire = t >= 3.0f && t < 4.5f || t >= 7.3f && t < 8.3f;
        bool r = t >= 4.7f && t < 4.8f;
        var keys = new System.Collections.Generic.List<Key>();
        if (w) { keys.Add(Key.W); keys.Add(Key.LeftShift); }   // corre (Sprint); sin Shift camina
        if (r) keys.Add(Key.R);
        InputSystem.QueueStateEvent(_kb, new KeyboardState(keys.ToArray()));
        // Apunta hacia delante de la cámara del juego para que corra mirando adonde va.
        var main = Camera.main;
        Vector3 ahead = Vector3.ProjectOnPlane(main.transform.forward, Vector3.up).normalized;
        Vector2 aim = main.WorldToScreenPoint(_character.position + ahead * 6f);
        var ms = new MouseState { position = aim };
        if (fire) ms = ms.WithButton(MouseButton.Left);
        InputSystem.QueueStateEvent(_mouse, ms);

        if (w && _runStartT < 0f && t > 1.4f) { _runStart = _character.position; _runStartT = t; }
        if (!w && _runStartT > 0f && t < 3f)
        {
            float v = Vector3.Distance(Flat(_character.position), Flat(_runStart)) / (2.6f - _runStartT);
            _log.AppendLine($"velocidad media corriendo: {v:F2} m/s");
            _runStartT = -2f;
        }
        if (_runStartT > 0f && t >= 2.6f)
        {
            float v = Vector3.Distance(Flat(_character.position), Flat(_runStart)) / (t - _runStartT);
            _log.AppendLine($"velocidad media corriendo: {v:F2} m/s");
            _runStartT = -2f;
        }

        Capture(t, 0.6f, "1_quieto");
        Capture(t, 1.7f, "2_corriendo_a");
        Capture(t, 1.86f, "2_corriendo_b");
        if (_combat.LastShotTime > _lastShotCaptured && Time.time - _combat.LastShotTime > 0.05f && t > 3.4f && t < 4.5f)
        {
            _lastShotCaptured = float.MaxValue;
            Shot(t, "3_disparo_retroceso");
        }
        Capture(t, 4.2f, "3_disparando");
        Capture(t, 5.3f, "4_recargando_a");
        Capture(t, 6.0f, "4_recargando_b");
        Capture(t, 7.9f, "5_corre_y_dispara");
        if (t > 8.6f)
        {
            File.WriteAllText(Path.Combine(SessionState.GetString(OutKey, "Temp"), "resultado.txt"), _log.ToString());
            InputSystem.RemoveDevice(_kb); InputSystem.RemoveDevice(_mouse);
            if (_savedSettings != null) InputSystem.settings = _savedSettings;
            _rt.Release();
            EditorApplication.isPlaying = false;
        }
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    static readonly System.Collections.Generic.HashSet<string> _done = new System.Collections.Generic.HashSet<string>();
    static void Capture(float t, float at, string name)
    {
        if (t < at || _done.Contains(name)) return;
        _done.Add(name);
        Shot(t, name);
    }

    static void Shot(float t, string name)
    {
        var c = _character;
        _cam.transform.position = c.position + c.right * 2.4f + c.forward * 3.2f + Vector3.up * 1.7f;
        _cam.transform.LookAt(c.position + Vector3.up * 0.95f);
        _cam.targetTexture = _rt;
        _cam.Render();
        RenderTexture.active = _rt;
        var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(SessionState.GetString(OutKey, "Temp"), name + ".png"), tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);

        var upper = _anim.GetCurrentAnimatorStateInfo(1);
        string st = upper.IsName("Disparar") ? "Disparar" : upper.IsName("Recargar") ? "Recargar" : "Vacio";
        _log.AppendLine($"{t:F2} | {name} | {_anim.GetFloat("Speed"):F2} | {_anim.GetLayerWeight(1):F2} {st} {upper.normalizedTime:F2} | {c.position} | {_combat.Ammo}");
        _captures++;
    }
}
