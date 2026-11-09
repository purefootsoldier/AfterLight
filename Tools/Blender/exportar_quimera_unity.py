# Exporta la Quimera (Quimera_Compartir.blend + tomas de animar_quimera.py) a Unity. No guarda el .blend.
# Uso (Blender 5.2):
#   Toma a FBX:  blender -b <archivo .blend> -P exportar_quimera_unity.py -- fbx <toma> <ruta .fbx>
#   Texturas:    blender -b Quimera_Compartir.blend -P exportar_cascara_unity.py -- texturas <carpeta>
#                (el mismo modo de la Cáscara: normal DirectX -> OpenGL y MetallicSmoothness de URP)
# Tomas (archivos en C:\Users\herre\Downloads, junto a Quimera_Compartir.blend) y FBX en Assets/Art/Models/Quimera:
#   Quimera_Idle    Quimera_Idle.blend       -> Quimera.fbx (malla + reposo)
#   Coloso_Caminar  Quimera_Compartir.blend  -> Quimera@Walk.fbx (la caminata del modelo, 24 fps)
#   Quimera_Attack  Quimera_Ataque.blend     -> Quimera@Attack.fbx (Unity la parte en Preparar/Atacar/Recuperarse)
#   Quimera_Hit     Quimera_Golpe.blend      -> Quimera@Hit.fbx
#   Quimera_Death   Quimera_Muerte.blend     -> Quimera@Death.fbx
# Cada uno de los cinco rigs lleva su acción <toma>_<Cuerpo|DelanteraIzq|...>. Se exporta Coloso_Root con todo lo que
# cuelga de él (rigs, patas, núcleo, cristales y ojo, con los modificadores aplicados), solo los huesos que deforman
# Coloso_Root se exporta donde está en el modelo, (-8, 0, -1.9): moverlo al origen descuadra la piel de las patas
# (sus huesos siguen restricciones en espacio de mundo). En Unity el hijo "Modelo" del prefab lo compensa con
# localPosition (-3.434, 0.8155, 0) (= -(8, 1.9) u × 0.4292, con X de Blender invertida).
import bpy, sys, json

argv = sys.argv[sys.argv.index("--") + 1:]
MODE = argv[0]
SUFIJOS = ("Cuerpo", "DelanteraIzq", "DelanteraDer", "TraseraIzq", "TraseraDer")


def local(nombre):
    return next(o for o in bpy.context.scene.objects if o.name == nombre and (o.library is None))


def huesos_unicos():
    """Los cuatro rigs de las patas son copias del de la Cáscara y repiten los nombres de los huesos; Unity engancha
    entonces las cuatro mallas al primero. Se hace todo local (en las tomas son overrides), cada rig recibe su propia
    copia del armature y sus huesos que deforman pasan a llamarse <Pata>_<hueso> (Blender renombra los grupos de
    vértices y los objetos colgados de esos huesos)."""
    if any(o.override_library or o.library for o in bpy.context.scene.objects):
        for o in bpy.context.scene.objects:
            o.hide_set(False); o.hide_viewport = False
        bpy.ops.object.select_all(action='SELECT')
        bpy.ops.object.make_local(type='SELECT_OBDATA')
    # Las cuatro patas comparten malla y los nombres de los grupos de vértices viven en la malla: una copia por pata.
    for o in bpy.context.scene.objects:
        if o.type == 'MESH' and "_Pata" in o.name and o.data.users > 1: o.data = o.data.copy()
    for suf in SUFIJOS[1:]:
        arm = local("Coloso_Rig_" + suf)
        if arm.data.users > 1: arm.data = arm.data.copy()
        arm.data.name = "Coloso_Rig_" + suf
        for b in list(arm.data.bones):
            if b.use_deform and not b.name.startswith(suf + "_"): b.name = suf + "_" + b.name
    for o in bpy.context.scene.objects:
        if o.type == 'MESH' and "_Pata" in o.name:
            print("GRUPOS", o.name, [g.name for g in o.vertex_groups][:2])


def exportar_fbx(take, out):
    sc = bpy.context.scene
    root = local("Coloso_Root")
    fs, fe = None, None
    for suf in SUFIJOS:
        arm = local("Coloso_Rig_" + suf)
        act = bpy.data.actions[take + "_" + suf]
        if arm.animation_data is None: arm.animation_data_create()
        arm.animation_data.action = act
        if act.slots and arm.animation_data.action_slot is None:
            arm.animation_data.action_slot = act.slots[0]
        for t in list(arm.animation_data.nla_tracks): arm.animation_data.nla_tracks.remove(t)
        a, b = int(act.frame_range[0]), int(act.frame_range[1])
        fs = a if fs is None else min(fs, a)
        fe = b if fe is None else max(fe, b)
    huesos_unicos()
    sc.frame_start, sc.frame_end = fs, fe
    sc.frame_set(fs)
    suelo = root.location.z
    bpy.context.view_layer.update()
    objs = [root] + list(root.children_recursive)
    # Las patas tienen una matriz de padre inversa (se emparentaron con el modelo en otro sitio) y el FBX descuadra
    # entonces el bind de la piel respecto a los huesos: se deja cada hijo con inversa identidad y la misma posición.
    prof = lambda o: 0 if o.parent is None else 1 + prof(o.parent)
    for o in sorted(objs[1:], key=prof):
        mw = o.matrix_world.copy()
        o.matrix_parent_inverse.identity()
        o.matrix_world = mw
        bpy.context.view_layer.update()
    for lc in bpy.context.view_layer.layer_collection.children: lc.exclude = False
    bpy.ops.object.mode_set(mode='OBJECT') if bpy.context.object and bpy.context.object.mode != 'OBJECT' else None
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.hide_set(False); o.hide_viewport = False; o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'ARMATURE', 'MESH', 'EMPTY'},
        apply_scale_options='FBX_SCALE_ALL', use_mesh_modifiers=True, mesh_smooth_type='FACE',
        use_armature_deform_only=True, add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        armature_nodetype='NULL', bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
        path_mode='STRIP', embed_textures=False)
    print("RESULT" + json.dumps({"fbx": out, "take": take, "frames": [fs, fe], "fps": sc.render.fps,
                                 "raiz": [round(v, 4) for v in root.location], "objs": len(objs),
                                 "materials": sorted({m.name for o in objs if o.type == 'MESH' for m in o.data.materials if m})}))


if MODE == "fbx": exportar_fbx(argv[1], argv[2])
