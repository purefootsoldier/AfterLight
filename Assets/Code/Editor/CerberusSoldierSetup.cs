using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Monta el soldado CERBERUS animado (menú AfterLight > Montar soldado, o en modo batch con
// -executeMethod CerberusSoldierSetup.Run). Solo para el primer montaje: con el prefab Jugador ya creado queda
// deshabilitado, y las tomas nuevas se cargan con AfterLight > Actualizar tomas del soldado.
// - FBX de Assets/Art/Models/Soldier (exportados con Tools/Blender/exportar_soldado_unity.py): rig Generic,
//   escala 0.42923 (el soldado mide 1.85 m), una toma por archivo; materiales remapeados al del soldado y al del arma.
// - Cerberus_Soldier.controller: capa base quieto/caminar/correr por Speed; capa "Arriba" (torso y arma, máscara Cerberus_Arriba)
//   con Disparar, Recargar y Golpe. SoldierAnimator controla los parámetros y el peso de esa capa.
// - Prefab Assets/Level/Prefabs/Cerberus_Soldier.prefab con un hijo "Boca" en la punta del cañón y los agarres
//   de la mano izquierda (Agarre_Quieto, Agarre_Correr) para la IK de SoldierAnimator.
// - SampleScene: el soldado reemplaza a la cápsula de Character; Muzzle y MuzzleLight pasan a la Boca.
public static class CerberusSoldierSetup
{
    const string Dir = "Assets/Art/Models/Soldier/";
    const string ModelPath = Dir + "Cerberus_Soldier.fbx";
    const string ControllerPath = Dir + "Cerberus_Soldier.controller";
    const string MaskPath = Dir + "Cerberus_Arriba.mask";
    const string PrefabPath = "Assets/Level/Prefabs/Cerberus_Soldier.prefab";
    const string ScenePath = "Assets/Level/Scenes/SampleScene.unity";
    const string SoldierMat = "Assets/Art/Materials/Cerberus/Cerberus_Soldier.mat";
    const string WeaponMat = "Assets/Art/Materials/Weapon_Cerb.mat";
    const float Scale = 0.42923436f;
    const float WalkSpeed = 1.4f; // m/s con la que la caminata no patina (Walk_Rifle)
    const float RunSpeed = 5f;   // m/s con la que la carrera no patina (Run_Rifle_v2 se animó a esa velocidad)
    const string GunName = "Arma_CERBERUS";   // cuelga de RightHand/Rifle_Reference

    static readonly (string file, string clip, bool loop)[] Takes =
    {
        (ModelPath, "Idle_Aim", true),
        (Dir + "Cerberus_Soldier@Walk.fbx", "Walk_Rifle", true),
        (Dir + "Cerberus_Soldier@Run.fbx", "Run_Rifle_v2", true),
        (Dir + "Cerberus_Soldier@Shoot.fbx", "Shoot_Rifle", false),   // un retroceso por bala: SoldierAnimator lo reinicia
        (Dir + "Cerberus_Soldier@Reload.fbx", "Reload_Rifle", false),
        (Dir + "Cerberus_Soldier@Hit.fbx", "Hit_Rifle", false),       // golpe recibido: SoldierAnimator lo lanza con Health.Damaged
    };

    // Montar soldado es para el primer montaje: rehace el controller (GUID nuevo), el prefab del soldado y el Character de
    // SampleScene. Desde que existe el prefab Jugador (AfterLight > Construir interfaz y partida), el soldado vive dentro de él
    // y SampleScene tiene una instancia: borrar ese hijo falla y rehacer el prefab rompería los overrides del Jugador.
    // Entonces el menú queda deshabilitado; para nuevas tomas de Blender se usa Actualizar tomas del soldado.
    [MenuItem("AfterLight/Montar soldado", true)]
    static bool PuedeMontar() => !File.Exists(PlayerPrefabPath);

    [MenuItem("AfterLight/Montar soldado")]
    public static void Run()
    {
        if (!PuedeMontar())
        {
            Debug.LogError("[Soldado] Ya está montado dentro del prefab Jugador; Montar soldado lo rompería. " +
                           "Para cargar tomas nuevas exportadas desde Blender usa AfterLight > Actualizar tomas del soldado.");
            return;
        }
        foreach (var t in Takes) ConfigureModel(t.file, t.clip, t.loop, t.file == ModelPath);
        var clips = Takes.ToDictionary(t => t.clip, t => AssetDatabase.LoadAllAssetsAtPath(t.file).OfType<AnimationClip>().First(c => c.name == t.clip));
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var mask = BuildMask(model);
        var controller = BuildController(clips, mask);
        var prefab = BuildPrefab(model, controller, clips["Shoot_Rifle"], clips["Idle_Aim"], clips["Run_Rifle_v2"]);
        SetupScene(prefab, clips["Shoot_Rifle"]);
        AssetDatabase.SaveAssets();
        Debug.Log("[Soldado] montado");
    }

    // Tras reexportar las tomas desde Blender: reimporta cada FBX con su clip (nombre, bucle y duración nueva) sin rehacer
    // el controller, el prefab ni la escena, así no se pierden referencias del Jugador. Los clips conservan su nombre,
    // y con él su identificador dentro del FBX, de modo que el blend tree y la capa del torso los siguen encontrando.
    [MenuItem("AfterLight/Actualizar tomas del soldado")]
    public static void ActualizarTomas()
    {
        foreach (var t in Takes) ConfigureModel(t.file, t.clip, t.loop, t.file == ModelPath);
        var clips = Takes.ToDictionary(t => t.clip, t => AssetDatabase.LoadAllAssetsAtPath(t.file).OfType<AnimationClip>().First(c => c.name == t.clip));
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        ConfigureBaseLayer(ctrl, clips);
        ConfigureHitState(ctrl, clips);
        MeasureNeutralHips(clips["Shoot_Rifle"]);
        AssetDatabase.SaveAssets();
        int faltan = 0;
        foreach (var layer in ctrl.layers)
            foreach (var st in layer.stateMachine.states)
            {
                if (st.state.motion is BlendTree bt) { foreach (var ch in bt.children) if (ch.motion == null) faltan++; }
                else if (st.state.name != "Vacio" && st.state.motion == null) faltan++;
            }
        foreach (var t in Takes)
        {
            var c = AssetDatabase.LoadAllAssetsAtPath(t.file).OfType<AnimationClip>().First(x => x.name == t.clip);
            Debug.Log($"[Soldado] {t.clip}: {c.length:F2} s, bucle {c.isLooping}");
        }
        if (faltan > 0) Debug.LogError($"[Soldado] el controller perdió {faltan} clips: usa AfterLight > Montar soldado");
        else Debug.Log("[Soldado] tomas actualizadas; el controller conserva todos sus clips");
    }

    static Transform Find(Transform root, string name) =>
        root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

    static void ConfigureModel(string path, string clipName, bool loop, bool isModel)
    {
        var imp = (ModelImporter)AssetImporter.GetAtPath(path);
        imp.globalScale = Scale;
        imp.importCameras = false; imp.importLights = false; imp.importBlendShapes = false;
        imp.animationType = ModelImporterAnimationType.Generic;
        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        imp.importAnimation = true;
        if (isModel)
        {
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Material"), AssetDatabase.LoadAssetAtPath<Material>(SoldierMat));
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "CERBERUS_Arma_Pixel"), AssetDatabase.LoadAssetAtPath<Material>(WeaponMat));
        }
        else imp.materialImportMode = ModelImporterMaterialImportMode.None;
        imp.clipAnimations = new ModelImporterClipAnimation[0];
        imp.SaveAndReimport();
        var clip = imp.defaultClipAnimations[0];
        clip.name = clipName;
        clip.loopTime = loop;
        imp.clipAnimations = new[] { clip };
        imp.SaveAndReimport();
    }

    // Torso y arma: Spine con todo lo que cuelga de él (el arma va en RightHand). Caderas y piernas quedan en la capa base.
    static AvatarMask BuildMask(GameObject model)
    {
        var mask = new AvatarMask();
        mask.AddTransformPath(model.transform, true);
        for (int i = 0; i < mask.transformCount; i++)
        {
            string p = mask.GetTransformPath(i);
            mask.SetTransformActive(i, p.Contains("/Hips/Spine"));
        }
        AssetDatabase.DeleteAsset(MaskPath);
        AssetDatabase.CreateAsset(mask, MaskPath);
        return mask;
    }

    static AnimatorController BuildController(System.Collections.Generic.Dictionary<string, AnimationClip> clips, AvatarMask mask)
    {
        AssetDatabase.DeleteAsset(ControllerPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Disparando", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Recargar", AnimatorControllerParameterType.Trigger);

        // Capa del torso
        ctrl.AddLayer("Arriba");
        var layers = ctrl.layers;
        layers[1].avatarMask = mask;
        layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
        layers[1].defaultWeight = 0f;
        ctrl.layers = layers;
        var sm = ctrl.layers[1].stateMachine;
        var empty = sm.AddState("Vacio");
        empty.writeDefaultValues = false;
        var shoot = sm.AddState("Disparar"); shoot.motion = clips["Shoot_Rifle"];
        var reload = sm.AddState("Recargar"); reload.motion = clips["Reload_Rifle"];
        sm.defaultState = empty;

        var t = empty.AddTransition(shoot); t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.If, 0, "Disparando");
        t = shoot.AddTransition(empty); t.hasExitTime = false; t.duration = 0.15f;
        t.AddCondition(AnimatorConditionMode.IfNot, 0, "Disparando");
        t = sm.AddAnyStateTransition(reload); t.hasExitTime = false; t.duration = 0.1f; t.canTransitionToSelf = false;
        t.AddCondition(AnimatorConditionMode.If, 0, "Recargar");
        t = reload.AddTransition(empty); t.hasExitTime = true; t.exitTime = 0.95f; t.duration = 0.1f;
        ConfigureBaseLayer(ctrl, clips);
        ConfigureHitState(ctrl, clips);
        return ctrl;
    }

    // Golpe recibido en la capa del torso (se puede aplicar sobre el controller existente). SoldierAnimator lo lanza con
    // Animator.Play al recibir daño, como el disparo. Hit_Rifle empieza y acaba en la pose de apuntar (= Shoot_Rifle f1),
    // así que al terminar sigue disparando si el jugador dispara, o se suelta.
    static void ConfigureHitState(AnimatorController ctrl, System.Collections.Generic.Dictionary<string, AnimationClip> clips)
    {
        if (ctrl.layers.Length < 2) return;
        var sm = ctrl.layers[1].stateMachine;
        var states = sm.states.Select(s => s.state).ToArray();
        var empty = states.FirstOrDefault(s => s.name == "Vacio");
        var shoot = states.FirstOrDefault(s => s.name == "Disparar");
        if (empty == null || shoot == null) { Debug.LogError("[Soldado] la capa Arriba no tiene Vacio/Disparar: usa AfterLight > Montar soldado"); return; }
        var hit = states.FirstOrDefault(s => s.name == "Golpe");
        if (hit == null) hit = sm.AddState("Golpe", new Vector3(520f, 240f, 0f));
        hit.motion = clips["Hit_Rifle"];
        foreach (var old in hit.transitions.ToArray()) hit.RemoveTransition(old);
        var t = hit.AddTransition(shoot); t.hasExitTime = true; t.exitTime = 0.95f; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.If, 0, "Disparando");
        t = hit.AddTransition(empty); t.hasExitTime = true; t.exitTime = 0.95f; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.IfNot, 0, "Disparando");
        EditorUtility.SetDirty(ctrl);
    }

    // Capa base y velocidades (se puede aplicar sobre el controller existente: no cambia su GUID).
    // - Quieto es un estado aparte. Dentro de un blend tree Unity iguala la duración de los clips: con el quieto de 5 s
    //   junto al caminar de 1.07 s, al arrancar, frenar o ir despacio con el mando la marcha iba al 35-50 % y los pies patinaban.
    // - Locomocion = caminar (1.4 m/s) y correr (5 m/s) por Speed. SoldierAnimator mueve VelLocomocion: por debajo de
    //   1.4 m/s frena el ciclo en proporción, y negativo reproduce la marcha al revés (caminar hacia atrás).
    // - VelDisparo acelera el retroceso cuando la cadencia supera los 3 disparos/s para los que se hizo el clip.
    static void ConfigureBaseLayer(AnimatorController ctrl, System.Collections.Generic.Dictionary<string, AnimationClip> clips)
    {
        void Param(string name, float value)
        {
            if (ctrl.parameters.Any(p => p.name == name)) return;
            ctrl.AddParameter(new AnimatorControllerParameter { name = name, type = AnimatorControllerParameterType.Float, defaultFloat = value });
        }
        Param("VelLocomocion", 1f);
        Param("VelDisparo", 1f);

        var sm = ctrl.layers[0].stateMachine;
        foreach (var cs in sm.states.ToArray())
        {
            var bt = cs.state.motion as BlendTree;
            sm.RemoveState(cs.state);
            if (bt != null && AssetDatabase.IsSubAsset(bt)) { AssetDatabase.RemoveObjectFromAsset(bt); Object.DestroyImmediate(bt); }
        }
        var idle = sm.AddState("Quieto", new Vector3(260f, 0f, 0f));
        idle.motion = clips["Idle_Aim"];
        var tree = new BlendTree { name = "Locomocion", blendParameter = "Speed", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(tree, ctrl);
        tree.AddChild(clips["Walk_Rifle"], WalkSpeed);
        tree.AddChild(clips["Run_Rifle_v2"], RunSpeed);
        var loco = sm.AddState("Locomocion", new Vector3(260f, 120f, 0f));
        loco.motion = tree;
        loco.speedParameter = "VelLocomocion"; loco.speedParameterActive = true;
        sm.defaultState = idle;
        var t = idle.AddTransition(loco); t.hasExitTime = false; t.duration = 0.15f;
        t.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");
        t = loco.AddTransition(idle); t.hasExitTime = false; t.duration = 0.2f;
        t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

        var shoot = ctrl.layers[1].stateMachine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Disparar");
        if (shoot != null) { shoot.speedParameter = "VelDisparo"; shoot.speedParameterActive = true; }
        EditorUtility.SetDirty(ctrl);
    }

    // Rotación local de Hips en la pose de tiro: SoldierAnimator la usa para dejar el torso estable al disparar o recargar
    // caminando. Se mide en una copia del soldado fuera de las escenas abiertas y se guarda en el prefab Jugador.
    const string PlayerPrefabPath = "Assets/Level/Prefabs/Jugador.prefab";
    static void MeasureNeutralHips(AnimationClip shootClip)
    {
        var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (player == null || player.GetComponent<AfterLight.SoldierAnimator>() == null) return;
        var preview = EditorSceneManager.NewPreviewScene();
        Quaternion hips;
        try
        {
            var copy = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), preview);
            shootClip.SampleAnimation(copy, 0f);
            hips = Find(copy.transform, "Hips").localRotation;
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
        var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            var sa = root.GetComponent<AfterLight.SoldierAnimator>();
            sa.NeutralHips = hips; sa.NeutralHipsMeasured = true;
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[Soldado] caderas en la pose de tiro: {hips.eulerAngles}");
    }

    static GameObject BuildPrefab(GameObject model, AnimatorController ctrl, AnimationClip shootClip, AnimationClip idleClip, AnimationClip runClip)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        go.name = "Cerberus_Soldier";

        // Boca: punta del cañón, con +Z apuntando hacia donde dispara (se mide en la pose de tiro).
        var gun = Find(go.transform, GunName);
        var mesh = gun.GetComponent<MeshFilter>().sharedMesh;
        shootClip.SampleAnimation(go, 0f);
        Bounds b = mesh.bounds;
        int axis = b.size.x >= b.size.y && b.size.x >= b.size.z ? 0 : (b.size.y >= b.size.z ? 1 : 2);
        Vector3 dir = Vector3.zero; dir[axis] = 1f;
        Vector3 a = b.center + Vector3.Scale(dir, b.extents), c = b.center - Vector3.Scale(dir, b.extents);
        Vector3 fwd = go.transform.forward;
        // En la pose de tiro la culata está en el hombro derecho: la boca es el extremo más lejano a él.
        Vector3 shoulder = go.GetComponentsInChildren<Transform>().First(t => t.name == "RightUpperArm").position;
        Vector3 tip = Vector3.Distance(gun.TransformPoint(a), shoulder) > Vector3.Distance(gun.TransformPoint(c), shoulder) ? a : c;
        Quaternion localRot = Quaternion.Inverse(gun.rotation) *
                              Quaternion.LookRotation((gun.TransformPoint(tip) - gun.TransformPoint(b.center)).normalized, Vector3.up);
        Debug.Log($"[Soldado] boca: eje {axis}, mundo {gun.TransformPoint(tip)}, adelante del modelo {fwd}");

        // Agarres de la mano izquierda en espacio del arma (los usa la IK de SoldierAnimator):
        // quieto y disparo comparten agarre (Idle_Aim f1 = Shoot_Rifle f1); la carrera lleva el arma cruzada.
        var grips = new (string name, AnimationClip clip, float t)[] { ("Agarre_Quieto", idleClip, 0f), ("Agarre_Correr", runClip, 0.1f) };
        var gripPose = new (Vector3 pos, Quaternion rot)[grips.Length];
        for (int i = 0; i < grips.Length; i++)
        {
            grips[i].clip.SampleAnimation(go, grips[i].t);
            var lh = Find(go.transform, "LeftHand");
            gripPose[i] = (gun.InverseTransformPoint(lh.position), Quaternion.Inverse(gun.rotation) * lh.rotation);
        }
        PrefabUtility.RevertPrefabInstance(go, InteractionMode.AutomatedAction);   // quita la pose muestreada
        gun = Find(go.transform, GunName);
        var boca = new GameObject("Boca").transform;
        boca.SetParent(gun, false);
        boca.localPosition = tip;
        boca.localRotation = localRot;
        for (int i = 0; i < grips.Length; i++)
        {
            var g = new GameObject(grips[i].name).transform;
            g.SetParent(gun, false);
            g.localPosition = gripPose[i].pos;
            g.localRotation = gripPose[i].rot;
        }
        var anim = go.GetComponent<Animator>();   // después del revert, que lo borraría
        if (anim == null) anim = go.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        Object.DestroyImmediate(go);
        return prefab;
    }

    static void SetupScene(GameObject prefab, AnimationClip shootClip)
    {
        // Se abre aparte (aditiva) para no tocar la escena que tenga abierta el editor.
        var open = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
        bool wasOpen = open.IsValid() && open.isLoaded;
        var scene = wasOpen ? open : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        var character = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).First(t => t.name == "Character");
        var old = character.Find("Cerberus_Soldier");
        var muzzle = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).First(t => t.name == "Muzzle");
        var light = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "MuzzleLight");
        if (old != null) { muzzle.SetParent(character, true); if (light) light.SetParent(character, true); Object.DestroyImmediate(old.gameObject); }

        var cc = character.GetComponent<CharacterController>();
        var soldier = (GameObject)PrefabUtility.InstantiatePrefab(prefab, character);
        soldier.transform.localPosition = new Vector3(0f, cc.center.y - cc.height / 2f, 0f);
        soldier.transform.localRotation = Quaternion.identity;
        // El soldado debe mirar al +Z del jugador (la bala sale por transform.forward de Character).
        shootClip.SampleAnimation(soldier, 0f);
        var boca = Find(soldier.transform, "Boca");
        bool flip = Vector3.Dot(boca.position - character.position, character.forward) < 0f;
        PrefabUtility.RevertPrefabInstance(soldier, InteractionMode.AutomatedAction);   // quita la pose muestreada
        soldier.transform.localPosition = new Vector3(0f, cc.center.y - cc.height / 2f, 0f);
        soldier.transform.localRotation = flip ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        boca = Find(soldier.transform, "Boca");
        Debug.Log($"[Soldado] escena: girado 180 = {flip}, pies en y = {soldier.transform.localPosition.y}");

        var renderer = character.GetComponent<MeshRenderer>();
        if (renderer) renderer.enabled = false;           // la cápsula queda solo como colisión
        var weaponHolder = character.Find("Weapon");
        muzzle.SetParent(boca, false); muzzle.localPosition = Vector3.zero; muzzle.localRotation = Quaternion.identity;
        if (light) { light.SetParent(boca, false); light.localPosition = new Vector3(0f, 0f, 0.05f); light.localRotation = Quaternion.identity; }
        if (weaponHolder) weaponHolder.gameObject.SetActive(false);   // arma estática anterior

        var sa = character.GetComponent<AfterLight.SoldierAnimator>();
        if (sa == null) sa = character.gameObject.AddComponent<AfterLight.SoldierAnimator>();
        sa.Anim = soldier.GetComponent<Animator>();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (!wasOpen && UnityEngine.SceneManagement.SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
    }
}
