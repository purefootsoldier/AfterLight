# Exporta el soldado CERBERUS (malla + rig + arma Arma_CERBERUS con su cargador) a FBX para Unity, una toma por archivo.
# No guarda el .blend. Uso (Blender 5.2):
#   blender -b <archivo.blend> -P exportar_soldado_unity.py -- <acción del armature> <ruta .fbx>
# Tomas y archivos de origen (todos en C:\Users\herre\Downloads, junto a Cerberus_Run_Testo.blend):
#   Idle_Aim      Cerberus_Idle.blend        arma: Rifle_Idle_Aim_Attachment (quieto apuntando = f1 del disparo; va en Cerberus_Soldier.fbx)
#   Idle_Rifle    Cerberus_Run_Testo.blend   quieto viejo, ya no se usa; el arma se pega a la mano derecha con el agarre de Run_Rifle f1
#   Walk_Rifle    Cerberus_Walk.blend        arma: Rifle_Walk_Attachment (al hombro, mismos agarres que Idle_Aim)
#   Run_Rifle_v2  Cerberus_Run.blend         arma: Rifle_Run_v2_Attachment
#   Shoot_Rifle   Cerberus_Shoot.blend       arma: Rifle_Shoot_Attachment
#   Reload_Rifle  Cerberus_Reload.blend      arma: Rifle_Reload_Attachment, cargador: Cargador_Reload_Attachment
#   Hit_Rifle     Cerberus_Hit.blend         arma: Rifle_Hit_Attachment (golpe recibido, empieza y acaba en Idle_Aim f1)
# En el FBX, Rifle_Reference queda como hijo del hueso RightHand, así su ruta es la misma en todas las tomas
# (.../RightHand/Rifle_Reference/Arma_CERBERUS/Arma_CERBERUS_Cargador) y el rig Generic de Unity la anima.
import bpy, sys, json

argv = sys.argv[sys.argv.index("--") + 1:]
TAKE, OUT = argv[0], argv[1]
REF_ACT = {"Idle_Rifle": None, "Idle_Aim": "Rifle_Idle_Aim_Attachment", "Walk_Rifle": "Rifle_Walk_Attachment",
           "Run_Rifle_v2": "Rifle_Run_v2_Attachment",
           "Shoot_Rifle": "Rifle_Shoot_Attachment", "Reload_Rifle": "Rifle_Reload_Attachment",
           "Hit_Rifle": "Rifle_Hit_Attachment"}
MAG_ACT = {"Reload_Rifle": "Cargador_Reload_Attachment"}

scn = bpy.context.scene
vl = bpy.context.view_layer
def get(n): return bpy.data.objects.get((n, None)) or bpy.data.objects[n]
def action(n): return bpy.data.actions.get((n, None)) or bpy.data.actions[n]
arm, ref = get("Unity_Humanoid_Rig"), get("Rifle_Reference")
gun, mag = get("Arma_CERBERUS"), get("Arma_CERBERUS_Cargador")
for o in (arm, ref, mag):
    if o.animation_data is None: o.animation_data_create()

act = action(TAKE)
fs, fe = int(act.frame_range[0]), int(act.frame_range[1])
scn.frame_start, scn.frame_end = fs, fe

if REF_ACT[TAKE]:
    ref.animation_data.action = action(REF_ACT[TAKE])
else:
    # Agarre de la mano derecha de Run_Rifle f1 aplicado a cada fotograma del idle.
    arm.animation_data.action = action("Run_Rifle"); ref.animation_data.action = action("Rifle_Run_Attachment")
    scn.frame_set(1)
    offR = (arm.matrix_world @ arm.pose.bones["RightHand"].matrix).inverted() @ ref.matrix_world
    arm.animation_data.action = act; ref.animation_data.action = None
    keys = []
    for f in range(fs, fe + 1):
        scn.frame_set(f)
        keys.append((f, (arm.matrix_world @ arm.pose.bones["RightHand"].matrix @ offR).decompose()))
    ra = bpy.data.actions.new("Rifle_Idle_Attachment"); ref.animation_data.action = ra
    ref.rotation_mode = 'QUATERNION'
    prevq = None
    for f, (l, q, s) in keys:
        if prevq is not None and q.dot(prevq) < 0: q.negate()
        prevq = q
        ref.location = l; ref.rotation_quaternion = q
        ref.keyframe_insert("location", frame=f); ref.keyframe_insert("rotation_quaternion", frame=f)
arm.animation_data.action = act
mag.animation_data.action = action(MAG_ACT[TAKE]) if TAKE in MAG_ACT else None
for o in (arm, ref, mag):
    for t in list(o.animation_data.nla_tracks): o.animation_data.nla_tracks.remove(t)

# Rifle_Reference pasa a ser hijo del hueso RightHand, horneado fotograma a fotograma con la misma posición en el mundo.
# En Unity el disparo y la recarga van en una capa solo del torso: si el arma colgara de la raíz del rig, al mezclarse
# con las caderas de quieto/correr las manos se separarían de ella.
world = {}
for f in range(fs, fe + 1):
    scn.frame_set(f); world[f] = ref.matrix_world.copy()
ref.animation_data.action = None
ref.parent = arm; ref.parent_type = 'BONE'; ref.parent_bone = "RightHand"
ref.matrix_parent_inverse.identity()
ref.rotation_mode = 'QUATERNION'
ra = bpy.data.actions.new("Rifle_Mano_Export"); ref.animation_data.action = ra
prevq = None
for f in range(fs, fe + 1):
    scn.frame_set(f)
    ref.matrix_world = world[f]
    vl.update()
    q = ref.rotation_quaternion.copy()
    if prevq is not None and q.dot(prevq) < 0: q.negate(); ref.rotation_quaternion = q
    prevq = q
    ref.keyframe_insert("location", frame=f); ref.keyframe_insert("rotation_quaternion", frame=f); ref.keyframe_insert("scale", frame=f)
err = 0.0
for f in range(fs, fe + 1):     # comprobación: el arma horneada coincide con la original
    scn.frame_set(f); err = max(err, (ref.matrix_world.translation - world[f].translation).length)
scn.frame_set(fs)

# Pies en el origen.
arm.location.z += 1.91
arm.location.y += 0.4

meshes = [o for o in arm.children if o.type == 'MESH' and o.visible_get()]
objs = [arm, ref, gun, mag] + meshes
bpy.ops.object.select_all(action='DESELECT')
for o in objs:
    o.hide_set(False); o.select_set(True)
vl.objects.active = arm
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'ARMATURE', 'MESH', 'EMPTY'},
    apply_scale_options='FBX_SCALE_ALL', use_mesh_modifiers=True, mesh_smooth_type='FACE',
    add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', armature_nodetype='NULL',
    bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
    bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
    path_mode='STRIP', embed_textures=False)
print("RESULT" + json.dumps({"fbx": OUT, "take": TAKE, "frames": [fs, fe], "err_arma_cm": round(err * 100, 3), "objs": [o.name for o in objs],
                             "materials": sorted({m.name for o in objs if o.type == 'MESH' for m in o.data.materials if m})}))
