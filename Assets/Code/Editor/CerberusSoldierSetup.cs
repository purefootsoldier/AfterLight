using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Monta el soldado CERBERUS animado (menú AfterLight > Montar soldado, o en modo batch con
// -executeMethod CerberusSoldierSetup.Run). Se puede repetir: rehace todo lo que crea.
// - FBX de Assets/Art/Models/Soldier (exportados con Tools/Blender/exportar_soldado_unity.py): rig Generic,
//   escala 0.42923 (el soldado mide 1.85 m), una toma por archivo; materiales remapeados al del soldado y al del arma.
// - Cerberus_Soldier.controller: capa base quieto/caminar/correr por Speed; capa "Arriba" (torso y arma, máscara Cerberus_Arriba)
//   con Disparar y Recargar. SoldierAnimator controla los parámetros y el peso de esa capa.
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
    };

    [MenuItem("AfterLight/Montar soldado")]
    public static void Run()
    {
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

        // Capa base: quieto <-> correr
        var loco = ctrl.CreateBlendTreeInController("Locomocion", out BlendTree tree, 0);
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(clips["Idle_Aim"], 0f);
        tree.AddChild(clips["Walk_Rifle"], WalkSpeed);
        tree.AddChild(clips["Run_Rifle_v2"], RunSpeed);
        ctrl.layers[0].stateMachine.defaultState = loco;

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
        EditorUtility.SetDirty(ctrl);
        return ctrl;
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
        var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();   // después del revert, que lo borraría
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

        var sa = character.GetComponent<AfterLight.SoldierAnimator>() ?? character.gameObject.AddComponent<AfterLight.SoldierAnimator>();
        sa.Anim = soldier.GetComponent<Animator>();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (!wasOpen && UnityEngine.SceneManagement.SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
    }
}
