# Exporta la Cáscara (Vimer_Compartir.blend + tomas de animar_cascara.py) a Unity. No guarda el .blend.
# Uso (Blender 5.2):
#   Toma a FBX:   blender -b <Cascara_X.blend> -P exportar_cascara_unity.py -- fbx <acción> <ruta .fbx>
#   Texturas:     blender -b Vimer_Compartir.blend -P exportar_cascara_unity.py -- texturas <carpeta>
# Tomas (archivos en C:\Users\herre\Downloads, junto a Vimer_Compartir.blend) y FBX en Assets/Art/Models/Cascara:
#   Cascara_Idle    Cascara_Idle.blend       -> Cascara.fbx (malla + reposo)
#   Cascara_Chase   Cascara_Perseguir.blend  -> Cascara@Chase.fbx
#   Cascara_Walk    Cascara_Caminar.blend    -> Cascara@Walk.fbx
#   Cascara_Attack  Cascara_Ataque.blend     -> Cascara@Attack.fbx (Unity la parte en Preparar/Atacar/Recuperarse)
#   Cascara_Hit     Cascara_Golpe.blend      -> Cascara@Hit.fbx
#   Cascara_Death   Cascara_Muerte.blend     -> Cascara@Death.fbx
# Solo van los huesos que deforman (los CTRL/MCH del rig se hornean en ellos) y los pies quedan en el origen.
# Texturas: color y emisión tal cual; la normal pasa de DirectX a OpenGL (verde invertido) y metálico + rugosidad se
# juntan en un mapa MetallicSmoothness de URP (R = metálico, A = 1 - rugosidad).
import bpy, sys, os, json
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
MODE = argv[0]

def exportar_fbx(take, out):
    sc = bpy.context.scene
    arm = next(o for o in sc.objects if o.type == 'ARMATURE')
    act = bpy.data.actions[take]
    arm.animation_data.action = act
    for t in list(arm.animation_data.nla_tracks): arm.animation_data.nla_tracks.remove(t)
    fs, fe = int(act.frame_range[0]), int(act.frame_range[1])
    sc.frame_start, sc.frame_end = fs, fe
    sc.frame_set(fs)
    floor = (arm.matrix_world @ arm.data.bones["Root"].head_local).z
    arm.location.z -= floor
    bpy.context.view_layer.update()
    objs = [arm] + [o for o in arm.children if o.type == 'MESH']
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.hide_set(False); o.hide_viewport = False; o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'ARMATURE', 'MESH'},
        apply_scale_options='FBX_SCALE_ALL', use_mesh_modifiers=True, mesh_smooth_type='FACE',
        use_armature_deform_only=True, add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        armature_nodetype='NULL', bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
        path_mode='STRIP', embed_textures=False)
    print("RESULT" + json.dumps({"fbx": out, "take": take, "frames": [fs, fe], "suelo_movido": round(floor, 4),
                                 "objs": len(objs), "materials": sorted({m.name for o in objs if o.type == 'MESH' for m in o.data.materials if m})}))

def pixels(img):
    a = np.empty(img.size[0] * img.size[1] * 4, dtype=np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(img.size[1], img.size[0], 4)

def guardar(arr, name, folder, srgb):
    h, w = arr.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=True, float_buffer=False)
    img.colorspace_settings.name = 'sRGB' if srgb else 'Non-Color'
    img.pixels.foreach_set(arr.astype(np.float32).ravel())
    img.filepath_raw = os.path.join(folder, name + ".png"); img.file_format = 'PNG'
    img.save()
    return name + ".png"

def exportar_texturas(folder):
    os.makedirs(folder, exist_ok=True)
    out = {}
    for m in bpy.data.materials:
        if not m.use_nodes: continue
        bsdf = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if bsdf is None: continue
        def img_de(sock):
            for l in m.node_tree.links:
                if l.to_node == bsdf and l.to_socket.name == sock and l.from_node.type == 'TEX_IMAGE': return l.from_node.image
        def normal_img():
            for n in m.node_tree.nodes:
                if n.type == 'TEX_IMAGE' and "Normal" in n.image.name: return n.image
        files = {}
        base, emis = img_de("Base Color"), img_de("Emission Color")
        metal, rough, nrm = img_de("Metallic"), img_de("Roughness"), normal_img()
        if base: files["base"] = guardar(pixels(base), m.name + "_BaseColor", folder, True)
        if emis: files["emision"] = guardar(pixels(emis), m.name + "_Emision", folder, True)
        if nrm:
            a = pixels(nrm).copy(); a[..., 1] = 1.0 - a[..., 1]; a[..., 3] = 1.0
            files["normal"] = guardar(a, m.name + "_Normal", folder, False)
        if metal and rough:
            mt, rg = pixels(metal), pixels(rough)
            if mt.shape != rg.shape:
                rough.scale(metal.size[0], metal.size[1]); rg = pixels(rough)
            a = np.zeros_like(mt); a[..., 0] = mt[..., 0]; a[..., 1] = mt[..., 0]; a[..., 2] = mt[..., 0]
            a[..., 3] = 1.0 - rg[..., 0]
            files["metal_suavidad"] = guardar(a, m.name + "_MetallicSmoothness", folder, False)
        files["emision_fuerza"] = bsdf.inputs["Emission Strength"].default_value
        out[m.name] = files
    print("RESULT" + json.dumps(out))

if MODE == "fbx": exportar_fbx(argv[1], argv[2])
elif MODE == "texturas": exportar_texturas(argv[1])
