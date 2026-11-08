# Tomas de la Cáscara (enemigo básico) sobre el modelo Vimer_Compartir.blend.
# Cada toma vive en su propio .blend, que enlaza el modelo con Library Override (el modelo no se toca).
# Uso (Blender 5.2), con el .blend de salida junto a Vimer_Compartir.blend:
#   blender -b --factory-startup -P animar_cascara.py -- <toma> <salida.blend>
# Tomas (30 fps, en el sitio, mirando a -Y):
#   Cascara_Idle    Cascara_Idle.blend      90 f en bucle (f91 = f1): encorvada, jadeo, balanceo y un tic de cabeza.
#   Cascara_Chase   Cascara_Perseguir.blend 20 f en bucle (f21 = f1): carrera torpe a 3.2 m/s, pie izquierdo apoya en f1.
#   Cascara_Walk    Cascara_Caminar.blend   32 f en bucle (f33 = f1): marcha a 1 m/s arrastrando la pierna derecha.
#   Cascara_Attack  Cascara_Ataque.blend    52 f (f52 = f1 = reposo): preparar 1-19 (0.6 s), golpe 19-25 (0.2 s),
#                                           recuperarse 25-52 (0.9 s). En Unity son tres clips de la misma toma.
#   Cascara_Hit     Cascara_Golpe.blend     16 f (f17 = f1 = reposo): sacudida al recibir un disparo (capa aditiva).
#   Cascara_Death   Cascara_Muerte.blend    48 f: se dobla, cae de rodillas y de bruces; el último fotograma se mantiene.
# Se animan los controles CTRL-* del rig (brazos FK, piernas IK); el FBX hornea los huesos que deforman.
# Unidades: espacio del armature (1 u = 2.873 u de Blender = 1.2325 m en Unity, con 4.31 u de Blender = 1.85 m).
import bpy, sys, math, json
from mathutils import Matrix, Vector, Quaternion, Euler

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
TAKE = argv[0] if argv else "Cascara_Idle"
OUT = argv[1] if len(argv) > 1 else None
MODEL = "Vimer_Compartir.blend"
FPS = 30
M_PER_U = 1.2325
RIG = "UnityRig_Metarig"

# ---------------------------------------------------------------------------------------------------------------
# Archivo: enlaza el modelo y crea overrides de cada objeto colgados del mismo rig.
# (override_hierarchy_create por colección duplica el rig, porque el cuerpo y los cristales están en otras colecciones.)
def montar_archivo():
    sc = bpy.context.scene
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    if OUT: bpy.ops.wm.save_as_mainfile(filepath=OUT)      # para que //Vimer_Compartir.blend sea relativo
    src = bpy.path.abspath("//" + MODEL)
    with bpy.data.libraries.load(src, link=True, relative=True) as (fr, to):
        to.objects = [n for n in fr.objects if not n.startswith("WGT")]
    coll = bpy.data.collections.new("Cascara"); sc.collection.children.link(coll)
    arm_l = next(o for o in to.objects if o.name == RIG)
    kids = [o for o in to.objects if o.parent == arm_l]
    for o in [arm_l] + kids: coll.objects.link(o)
    arm = arm_l.override_create(remap_local_usages=True)
    for k in kids:
        ov = k.override_create(remap_local_usages=True)
        mpi = ov.matrix_parent_inverse.copy()
        ov.parent = arm; ov.matrix_parent_inverse = mpi
        for m in ov.modifiers:
            if m.type == 'ARMATURE': m.object = arm
    sc.render.fps = FPS
    bpy.context.view_layer.update()
    return arm

# ---------------------------------------------------------------------------------------------------------------
# Pose: rotaciones en grados en los ejes del armature en reposo (X+: inclina hacia delante / brazo hacia atrás,
# Y+: ladea a la izquierda del personaje, Z+: gira el lado derecho hacia delante). Cada hueso rota respecto a su padre.
# Pies: posición del tobillo en el espacio del armature y rotación del pie (X+: punta abajo).
CTRL = {"Hips": "CTRL-Hips", "Spine": "CTRL-Spine", "Chest": "CTRL-Chest", "UpperChest": "CTRL-UpperChest",
        "Neck": "CTRL-Neck", "Head": "CTRL-Head", "LeftShoulder": "CTRL-LeftShoulder", "RightShoulder": "CTRL-RightShoulder"}
for s in ("Left", "Right"):
    for b in ("UpperArm", "LowerArm", "Hand"): CTRL[s + b] = "CTRL-FK-" + s + b
ROT_BONES = [k for k in CTRL]

class Rig:
    def __init__(self, arm):
        self.arm = arm
        self.pb = arm.pose.bones
        self.rest = {b.name: b.matrix_local.copy() for b in arm.data.bones}
        self.rest_q = {n: m.to_quaternion() for n, m in self.rest.items()}
        h = lambda n: self.rest[n].translation.copy()
        self.floor = h("Root").z
        self.hip = {s: h(s + "UpperLeg") for s in ("Left", "Right")}
        self.ankle = {s: h(s + "Foot") for s in ("Left", "Right")}
        self.leg_len = {s: (h(s + "LowerLeg") - h(s + "UpperLeg")).length + (h(s + "Foot") - h(s + "LowerLeg")).length
                        for s in ("Left", "Right")}
        self.medir_pie()
        self.prev = {}

    def medir_pie(self):
        # Punta y talón de la suela en reposo (vértices bajos del cuerpo, lado izquierdo), relativos al tobillo.
        body = next(o for o in self.arm.children if o.type == 'MESH' and o.modifiers)
        inv = self.arm.matrix_world.inverted() @ body.matrix_world
        pts = [inv @ v.co for v in body.data.vertices]
        a = self.ankle["Left"]
        low = [p for p in pts if p.x > 0.04 and p.z < self.floor + 0.05]
        toe_y = min(p.y for p in low); heel_y = max(p.y for p in low)
        self.ball = Vector((0, (toe_y - a.y) * 0.62, self.floor - a.z))     # metatarso aprox.
        self.heel = Vector((0, heel_y - a.y, self.floor - a.z))
        self.mesh_min_z = min(p.z for p in pts)

    def _set_rot(self, name, q):
        pb = self.pb[name]
        if pb.rotation_mode == 'QUATERNION':
            prev = self.prev.get(name)
            if prev is not None and q.dot(prev) < 0: q = -q
            self.prev[name] = q
            pb.rotation_quaternion = q
        elif pb.rotation_mode == 'AXIS_ANGLE':
            ax, ang = q.to_axis_angle(); pb.rotation_axis_angle = (ang, *ax)
        else:
            prev = self.prev.get(name)
            e = q.to_euler(pb.rotation_mode, prev) if prev is not None else q.to_euler(pb.rotation_mode)
            self.prev[name] = e.copy()
            pb.rotation_euler = e

    def rot_local(self, ctrl, deg):
        r = self.rest_q[ctrl]
        qa = Euler([math.radians(d) for d in deg], 'XYZ').to_quaternion()
        return r.inverted() @ qa @ r

    def foot_matrix(self, side, ankle_pos, deg):
        n = "CTRL-IK-" + side + "Foot"
        rest = self.rest[n]
        qa = Euler([math.radians(d) for d in deg], 'XYZ').to_quaternion()
        M = Matrix.Translation(ankle_pos) @ (qa @ self.rest_q[n]).to_matrix().to_4x4()
        return rest.inverted() @ M

    def aplicar(self, P, frame):
        for k in ROT_BONES:
            c = CTRL[k]
            self._set_rot(c, self.rot_local(c, P.get(k, (0, 0, 0))))
        hl = P.get("hips_loc", Vector())
        self.pb["CTRL-Hips"].location = self.rest_q["CTRL-Hips"].inverted() @ Vector(hl)
        for s in ("Left", "Right"):
            pos, deg = P[s + "Foot"]
            mb = self.foot_matrix(s, Vector(pos), deg)
            pb = self.pb["CTRL-IK-" + s + "Foot"]
            l, q, _ = mb.decompose()
            pb.location = l
            self._set_rot(pb.name, q)
            # Polo de la rodilla: delante de la rodilla, siguiendo el giro del pie y de la cadera.
            yaw = math.radians(deg[2] * 0.5 + P.get("Hips", (0, 0, 0))[2] * 0.5)
            fwd = Vector((math.sin(yaw), -math.cos(yaw), 0))
            hip_w = self.hip[s] + Vector(hl)
            mid = (hip_w + Vector(pos)) * 0.5
            pole = mid + fwd * 0.45 + Vector(P.get(s + "Knee", (0, 0, 0)))
            pn = "CTRL-Pole-" + s + "Knee"
            rp = self.rest[pn]
            self.pb[pn].location = (rp.inverted() @ Matrix.Translation(pole) @ rp.to_3x3().to_4x4()).translation
            # Dedos del pie: con la punta abajo cerca del suelo se doblan para quedarse planos.
            lift = Vector(pos).z - self.ankle[s].z
            k = 1 - smooth((lift - 0.10) / 0.10)
            bend = -max(0.0, deg[0]) * k + P.get(s + "ToesExtra", 0.0)
            self._set_rot(s + "Toes", self.rot_local(s + "Toes", (bend, 0, 0)))
        for s, side in (("L", "Left"), ("R", "Right")):
            self.pb["CTRL-Fist-" + side]["fist"] = float(P.get("fist_" + s, 0.3))
            self.pb["CTRL-Spread-" + side]["spread"] = float(P.get("spread_" + s, 0.0))
        self.key(frame)

    def key(self, f):
        for k in ROT_BONES:
            pb = self.pb[CTRL[k]]
            pb.keyframe_insert(rot_path(pb), frame=f, group=pb.name)
        self.pb["CTRL-Hips"].keyframe_insert("location", frame=f, group="CTRL-Hips")
        for s in ("Left", "Right"):
            pb = self.pb["CTRL-IK-" + s + "Foot"]
            pb.keyframe_insert("location", frame=f, group=pb.name)
            pb.keyframe_insert(rot_path(pb), frame=f, group=pb.name)
            pn = self.pb["CTRL-Pole-" + s + "Knee"]
            pn.keyframe_insert("location", frame=f, group=pn.name)
            pt = self.pb[s + "Toes"]
            pt.keyframe_insert(rot_path(pt), frame=f, group=pt.name)
            self.pb["CTRL-Fist-" + s].keyframe_insert('["fist"]', frame=f, group="CTRL-Fist-" + s)
            self.pb["CTRL-Spread-" + s].keyframe_insert('["spread"]', frame=f, group="CTRL-Spread-" + s)

def rot_path(pb):
    return {"QUATERNION": "rotation_quaternion", "AXIS_ANGLE": "rotation_axis_angle"}.get(pb.rotation_mode, "rotation_euler")

# ---------------------------------------------------------------------------------------------------------------
# Utilidades
def lerp(a, b, t): return a + (b - a) * t
def smooth(t): t = min(max(t, 0.0), 1.0); return t * t * (3 - 2 * t)
def ease_in(t, p=2.0): t = min(max(t, 0.0), 1.0); return t ** p
def ease_out(t, p=2.0): t = min(max(t, 0.0), 1.0); return 1 - (1 - t) ** p
def cyc(p): return math.cos(2 * math.pi * p)
def syc(p): return math.sin(2 * math.pi * p)
def v3(a, b, c): return Vector((a, b, c))
def add(*ts): return tuple(sum(t[i] for t in ts) for i in range(3))
def scl(t, k): return tuple(x * k for x in t)
def mirror(t): return (t[0], -t[1], -t[2])        # rotación del lado izquierdo -> derecho

def blend_pose(A, B, t):
    # Mezcla dos poses (dicts) campo a campo.
    out = {}
    for k in A:
        a, b = A[k], B.get(k, A[k])
        if isinstance(a, tuple) and len(a) == 2 and not isinstance(a[0], (int, float)):
            out[k] = (lerp(Vector(a[0]), Vector(b[0]), t), tuple(lerp(x, y, t) for x, y in zip(a[1], b[1])))
        elif isinstance(a, (tuple, list, Vector)):
            out[k] = tuple(lerp(x, y, t) for x, y in zip(a, b)) if not isinstance(a, Vector) else lerp(a, Vector(b), t)
        else:
            out[k] = lerp(a, b, t)
    return out

def interp_keys(keys, f):
    # keys: [(frame, pose, ease_fn)]; la ease de cada clave se usa en el tramo que llega a ella.
    if f <= keys[0][0]: return keys[0][1]
    for (f0, p0, _), (f1, p1, e) in zip(keys, keys[1:]):
        if f <= f1:
            t = (f - f0) / (f1 - f0)
            return blend_pose(p0, p1, e(t))
    return keys[-1][1]

# ---------------------------------------------------------------------------------------------------------------
# Postura base: encorvada, cabeza adelantada y ladeada hacia el hombro con cristales, brazos colgando por delante.
def postura_base(R, crouch=0.05, stance=True):
    fl = R.floor
    aL, aR = R.ankle["Left"], R.ankle["Right"]
    P = {
        "hips_loc": v3(0, 0.02, -crouch),
        "Hips": (14, 0, 0),
        "Spine": (10, 0, 2), "Chest": (11, 0, 2), "UpperChest": (9, -3, 0),
        "Neck": (-18, 0, 0), "Head": (-16, -14, 6),
        "LeftShoulder": (0, 0, 4), "RightShoulder": (0, 0, -8),
        "LeftUpperArm": (-14, 16, 4), "LeftLowerArm": (-28, 0, 0), "LeftHand": (10, 0, 0),
        "RightUpperArm": (-8, -7, -6), "RightLowerArm": (-18, 0, 0), "RightHand": (6, 0, 0),
        "LeftFoot": (v3(aL.x + 0.02, aL.y - 0.07, aL.z), (0, 0, 6)),
        "RightFoot": (v3(aR.x - 0.03, aR.y + 0.06, aR.z), (0, 0, -10)),
        "fist_L": 0.35, "fist_R": 0.2, "spread_L": 0.2, "spread_R": 0.5,
    }
    return P

# ---------------------------------------------------------------------------------------------------------------
IDLE_N = 90

def pose_idle(R, f):
    N = IDLE_N
    base = postura_base(R)
    if True:
        p = (f - 1) / N
        P = dict(base)
        br = syc(2 * p)                 # jadeo: dos respiraciones por bucle
        br2 = syc(2 * p - 0.15)
        sw = syc(p); swc = cyc(p)
        P["hips_loc"] = base["hips_loc"] + v3(0.018 * sw, 0.006 * swc, -0.006 * (0.5 + 0.5 * cyc(2 * p)))
        P["Hips"] = add(base["Hips"], (0, -2.5 * sw, 3 * swc))
        P["Spine"] = add(base["Spine"], (1.0 * br, 1.0 * sw, -1.5 * swc))
        P["Chest"] = add(base["Chest"], (-2.0 * br, 0.8 * sw, -1.0 * swc))
        P["UpperChest"] = add(base["UpperChest"], (-2.5 * br2, 0, 0))
        P["LeftShoulder"] = add(base["LeftShoulder"], (0, 0, 0)); P["LeftShoulder"] = add(P["LeftShoulder"], (0, -3 * br2, 0))
        P["RightShoulder"] = add(base["RightShoulder"], (0, 3 * br2, 0))
        # tic: la cabeza da un tirón hacia el lado de los cristales y vuelve (f52-66)
        tic = 0.0
        if 52 <= f <= 66:
            u = (f - 52) / 14.0
            tic = ease_out(u / 0.15, 2) if u < 0.15 else (1 - smooth((u - 0.15) / 0.85))
        jit = 0.6 * math.sin(f * 2.3) * tic
        P["Neck"] = add(base["Neck"], (2.5 * br2 + 3 * tic, 6 * swc * 0.5, -10 * tic))
        P["Head"] = add(base["Head"], (2 * br + 4 * tic, -14 * tic + jit, -6 * syc(p + 0.1) - 14 * tic))
        # brazos: cuelgan y se balancean con retraso respecto al cuerpo
        lag = syc(p - 0.12); lag2 = syc(2 * p - 0.25)
        P["LeftUpperArm"] = add(base["LeftUpperArm"], (3 * lag + 2 * br2, -2 * lag, 0))
        P["LeftLowerArm"] = add(base["LeftLowerArm"], (-3 * lag2, 0, 0))
        P["LeftHand"] = add(base["LeftHand"], (5 * syc(p - 0.25), 0, 0))
        P["RightUpperArm"] = add(base["RightUpperArm"], (2 * lag + 1.5 * br2, 1.5 * lag, 0))
        P["RightLowerArm"] = add(base["RightLowerArm"], (-2 * lag2 - 4 * tic, 0, 0))
        P["RightHand"] = add(base["RightHand"], (3 * syc(p - 0.3), 0, 0))
        P["fist_R"] = base["fist_R"] + 0.35 * tic
        P["fist_L"] = base["fist_L"] + 0.05 * br
    return P

def toma_idle(R):
    for f in range(1, IDLE_N + 2): R.aplicar(pose_idle(R, f), f)
    return 1, IDLE_N + 1

# ---------------------------------------------------------------------------------------------------------------
# Carrera: 20 f por ciclo = 3 pasos/s; 3.2 m/s -> 1.07 m por paso. Apoyo 36 % del ciclo con vuelo entre pasos.
CHASE = dict(N=20, speed=3.2, duty=0.36, step_w=0.115, front=-0.22, lift=0.20, crouch=0.07, bob=0.028,
             pelvis_yaw=9, chest_yaw=13, roll=5, sway=0.022, arm_L=34, arm_R=20, lean=20)

def pie_carrera(R, side, p, C):
    # Fase local: 0 = contacto con el talón.
    N = C["N"]; T = N / FPS
    v = C["speed"] / M_PER_U
    travel = v * T * C["duty"]
    a = R.ankle[side]
    x = a.x + (0.01 if side == "Left" else -0.01)
    y_front = C["front"]; y_back = y_front + travel
    hz = a.z      # tobillo a su altura de reposo con el pie plano
    def apoyo(u):
        y = lerp(y_front, y_back, u)
        # rodado del pie: talón al principio, plano, punta al final
        if u < 0.18:
            pitch = lerp(-14, 0, smooth(u / 0.18)); piv = R.heel
        elif u < 0.55:
            pitch = 0.0; piv = R.heel
        else:
            pitch = lerp(0, 38, ease_in((u - 0.55) / 0.45, 1.6)); piv = R.ball
        contact = v3(x, y, R.floor) + v3(0, piv.y, 0)          # punto de apoyo en el suelo
        q = Euler((math.radians(pitch), 0, 0), 'XYZ').to_quaternion()
        ank = contact - (q @ piv)
        return ank, pitch
    if p < C["duty"]:
        ank, pitch = apoyo(p / C["duty"])
    else:
        s = (p - C["duty"]) / (1 - C["duty"])
        a0, p0 = apoyo(1.0)
        a1, p1 = apoyo(0.0)
        e = 0.5 - 0.5 * math.cos(math.pi * s)
        e = lerp(e, smooth(s), 0.4)
        y = lerp(a0.y, a1.y, e)
        lift = C["lift"] * C.get("lift_" + side, 1.0)
        z = lerp(a0.z, a1.z, s) + lift * math.sin(math.pi * min(1, s ** 0.75)) ** 1.1
        y -= C.get("kick", 0.06) * math.sin(math.pi * s) * (1 - s)     # el talón sube por detrás antes de ir delante
        ank = v3(x, y, z)
        pitch = lerp(p0, p1, smooth(s)) + C.get("swing_pitch", 30) * math.sin(math.pi * min(1, s * 1.6)) * (1 - s)
    yaw = 4 if side == "Left" else -6
    return (ank, (pitch, 0, yaw))

def toma_chase(R):
    C = CHASE; N = C["N"]
    base = postura_base(R, crouch=C["crouch"])
    for f in range(1, N + 2):
        p = (f - 1) / N
        P = dict(base)
        P["LeftFoot"] = pie_carrera(R, "Left", p % 1.0, C)
        P["RightFoot"] = pie_carrera(R, "Right", (p + 0.5) % 1.0, C)
        c1 = cyc(p); s1 = syc(p)
        low = cyc(2 * (p - C["duty"] * 0.5))     # 1 en la mitad del apoyo
        P["hips_loc"] = v3(C["sway"] * c1, 0.03, -C["crouch"] - C["bob"] * low + C["bob"] * 0.3)
        P["Hips"] = (C["lean"] + 2 * low, -C["roll"] * c1, -C["pelvis_yaw"] * c1)
        P["Spine"] = (12 + 1.5 * low, C["roll"] * 0.4 * c1, C["chest_yaw"] * 0.35 * c1)
        P["Chest"] = (13, C["roll"] * 0.3 * c1, C["chest_yaw"] * 0.4 * c1)
        P["UpperChest"] = (10 - 1.5 * low, -3, C["chest_yaw"] * 0.35 * c1)
        P["Neck"] = (-24 - 2 * low, 0, -C["chest_yaw"] * 0.3 * c1)
        P["Head"] = (-26 + 3 * low, -16 + 2 * s1, 4 - C["chest_yaw"] * 0.3 * c1 + 3 * syc(2 * p))
        # brazos sueltos, opuestos a las piernas; el derecho (cristales) pesa: menos vaivén y más retraso
        lagL = cyc(p - 0.06); lagR = cyc(p - 0.1)
        P["LeftUpperArm"] = (-18 + C["arm_L"] * lagL, 12, 4 + 6 * lagL)
        P["LeftLowerArm"] = (-48 - 22 * max(0, -lagL) + 6 * cyc(2 * p), 0, 0)
        P["LeftHand"] = (12 + 14 * cyc(p - 0.2), 0, 0)
        P["RightUpperArm"] = (-10 - C["arm_R"] * lagR, -4, -6 - 4 * lagR)
        P["RightLowerArm"] = (-30 - 14 * max(0, lagR) + 4 * cyc(2 * p - 0.1), 0, 0)
        P["RightHand"] = (8 + 10 * cyc(p - 0.25), 0, 0)
        P["LeftShoulder"] = (0, 2 * low, 4 + 5 * lagL)
        P["RightShoulder"] = (0, -2 * low, -8 - 4 * lagR)
        R.aplicar(P, f)
    return 1, N + 1

# Caminata: 32 f por ciclo a 1 m/s (cuando el NavMeshAgent arranca o frena). Arrastra la pierna derecha (la de los
# cristales): la levanta menos y el cuerpo cae hacia ese lado al apoyarla. Apoyo 62 %: siempre hay un pie en el suelo.
WALK = dict(N=32, speed=1.0, duty=0.62, front=-0.22, lift=0.10, lift_Right=0.5, crouch=0.06, bob=0.014,
            pelvis_yaw=6, chest_yaw=8, roll=6, sway=0.03, arm_L=16, arm_R=7, lean=16, kick=0.02, swing_pitch=14)

def toma_walk(R):
    C = WALK; N = C["N"]
    base = postura_base(R, crouch=C["crouch"])
    for f in range(1, N + 2):
        p = (f - 1) / N
        P = dict(base)
        P["LeftFoot"] = pie_carrera(R, "Left", p % 1.0, C)
        P["RightFoot"] = pie_carrera(R, "Right", (p + 0.5) % 1.0, C)
        c1 = cyc(p - 0.15); s1 = syc(p)
        high = cyc(2 * (p - C["duty"] * 0.5))     # al caminar la cadera sube en mitad del apoyo
        cojera = max(0.0, -c1)                    # apoyo de la pierna derecha
        P["hips_loc"] = v3(C["sway"] * c1 - 0.012 * cojera, 0.03, -C["crouch"] + C["bob"] * high - 0.018 * cojera)
        P["Hips"] = (C["lean"], -C["roll"] * c1 + 3 * cojera, -C["pelvis_yaw"] * cyc(p))
        P["Spine"] = (11, C["roll"] * 0.5 * c1, C["chest_yaw"] * 0.4 * cyc(p))
        P["Chest"] = (11, C["roll"] * 0.4 * c1 - 2 * cojera, C["chest_yaw"] * 0.4 * cyc(p))
        P["UpperChest"] = (9, -3, C["chest_yaw"] * 0.3 * cyc(p))
        P["Neck"] = (-20, 0, -C["chest_yaw"] * 0.3 * cyc(p))
        P["Head"] = (-20 + 2 * high, -16 + 3 * s1 + 4 * cojera, 4 - C["chest_yaw"] * 0.3 * cyc(p))
        lagL = cyc(p - 0.1); lagR = cyc(p - 0.16)
        P["LeftUpperArm"] = (-14 + C["arm_L"] * lagL, 15, 4)
        P["LeftLowerArm"] = (-30 - 10 * max(0, -lagL), 0, 0)
        P["LeftHand"] = (10 + 8 * cyc(p - 0.25), 0, 0)
        P["RightUpperArm"] = (-8 - C["arm_R"] * lagR, -6 - 3 * cojera, -6)
        P["RightLowerArm"] = (-20 - 6 * max(0, lagR), 0, 0)
        P["RightHand"] = (6 + 6 * cyc(p - 0.3), 0, 0)
        P["LeftShoulder"] = (0, 0, 4 + 3 * lagL)
        P["RightShoulder"] = (0, -3 * cojera, -8 - 2 * lagR)
        R.aplicar(P, f)
    return 1, N + 1

# ---------------------------------------------------------------------------------------------------------------
# Poses relativas: suma rotaciones/desplazamientos a una pose (los pies y los dedos se sustituyen).
def rel(P, d):
    Q = dict(P)
    for k, v in d.items():
        if k.startswith("="): Q[k[1:]] = v          # valor absoluto
        elif k == "hips_loc": Q[k] = Vector(P[k]) + Vector(v)
        elif k.endswith("Foot") or k.startswith(("fist", "spread")) or k.endswith("ToesExtra"): Q[k] = v
        else: Q[k] = add(P.get(k, (0, 0, 0)), v)
    return Q

def pie(R, P, side, dy=0.0, dz=0.0, pitch=0.0, yaw=None, piv="ankle"):
    a, d = P[side + "Foot"]
    a = Vector(a)
    yw = d[2] if yaw is None else yaw
    q = Euler((math.radians(pitch), 0, math.radians(yw)), 'XYZ').to_quaternion()
    if piv == "ball":   # gira sobre el metatarso, que sigue en el suelo
        q0 = Euler((0, 0, math.radians(d[2])), 'XYZ').to_quaternion()
        a = a + q0 @ R.ball - q @ R.ball
    return (a + v3(0, dy, dz), (pitch, d[1], yw))

def bake(R, keys, f0, f1, extra=None):
    for f in range(f0, f1 + 1):
        P = interp_keys(keys, f)
        if extra: P = extra(P, f)
        R.aplicar(P, f)

# Ataque: zarpazo diagonal con el brazo derecho (el de los cristales), de arriba a la derecha hacia abajo a la izquierda.
def toma_attack(R):
    I = pose_idle(R, 1)
    wind = rel(I, {"hips_loc": (0, 0.05, -0.05), "Hips": (-4, 0, -12), "Spine": (-4, 2, -10), "Chest": (-5, 2, -14),
                   "UpperChest": (-5, 1, -10), "Neck": (4, 0, 10), "Head": (-2, 6, 12),
                   "RightShoulder": (0, 15, -10), "RightUpperArm": (43, 132, 6), "RightLowerArm": (-62, 0, 0),
                   "RightHand": (14, 0, 0), "LeftShoulder": (0, 0, 6), "LeftUpperArm": (-32, 0, 0), "LeftLowerArm": (-16, 0, 0),
                   "fist_R": 0.0, "spread_R": 1.0, "fist_L": 0.55})
    wind2 = rel(wind, {"Chest": (0, 0, -5), "UpperChest": (0, 0, -3), "RightUpperArm": (6, 5, 0), "hips_loc": (0, 0.01, -0.01)})
    hit = rel(I, {"hips_loc": (0, -0.09, -0.08), "Hips": (8, 0, 11), "Spine": (4, -2, 10), "Chest": (5, -2, 14),
                  "UpperChest": (4, 0, 10), "Neck": (-4, 0, -8), "Head": (-4, -4, -10),
                  "RightShoulder": (0, -6, 16), "RightUpperArm": (-60, 4, 34), "RightLowerArm": (8, 0, 0),
                  "RightHand": (-12, 0, 0), "LeftShoulder": (0, 0, -6), "LeftUpperArm": (26, 0, 0), "LeftLowerArm": (-24, 0, 0),
                  "fist_R": 0.1, "spread_R": 0.9, "fist_L": 0.6,
                  "RightFoot": pie(R, I, "Right", pitch=24, piv="ball")})
    follow = rel(hit, {"hips_loc": (0, -0.02, -0.02), "Hips": (3, 0, 4), "Chest": (3, 0, 6), "UpperChest": (2, 0, 4),
                       "RightUpperArm": (22, 0, 12), "RightLowerArm": (-6, 0, 0), "RightHand": (-10, 0, 0)})
    slump = rel(I, {"hips_loc": (0, -0.06, -0.09), "Hips": (9, 0, 7), "Spine": (5, 0, 5), "Chest": (6, 0, 6),
                    "UpperChest": (4, 0, 4), "Neck": (14, 0, -4), "Head": (12, 6, -6),
                    "RightShoulder": (0, -8, 10), "RightUpperArm": (-14, 6, 18), "RightLowerArm": (8, 0, 0), "RightHand": (8, 0, 0),
                    "LeftUpperArm": (6, 0, 0), "fist_R": 0.15, "spread_R": 0.6,
                    "RightFoot": pie(R, I, "Right", pitch=10, piv="ball")})
    keys = [(1, I, smooth), (12, wind, lambda t: ease_out(t, 2.2)), (19, wind2, smooth),
            (23, hit, lambda t: ease_in(t, 2.6)), (25, follow, ease_out), (35, slump, smooth), (52, I, smooth)]
    def temblor(P, f):
        if 13 <= f <= 19:      # tiembla de tensión antes de soltar el golpe
            k = math.sin(math.pi * (f - 13) / 6)
            P = rel(P, {"RightUpperArm": (1.8 * k * math.sin(f * 2.9), 1.5 * k * math.cos(f * 3.7), 0),
                        "Head": (0, 0, 2.5 * k * math.sin(f * 4.1))})
        return P
    bake(R, keys, 1, 52, temblor)
    return 1, 52

# Golpe recibido (para una capa aditiva en Unity: f1 y f17 son el reposo, solo cuenta la diferencia).
def toma_hit(R):
    I = pose_idle(R, 1)
    jolt = rel(I, {"hips_loc": (0, 0.03, 0.0), "Hips": (-4, 0, 3), "Spine": (-5, 0, 2), "Chest": (-8, 2, 4),
                   "UpperChest": (-8, 0, 3), "Neck": (-8, 0, 0), "Head": (-16, 10, 8),
                   "LeftUpperArm": (14, -6, 0), "LeftLowerArm": (14, 0, 0), "RightUpperArm": (10, 6, 0), "RightLowerArm": (10, 0, 0),
                   "LeftHand": (-12, 0, 0), "RightHand": (-10, 0, 0), "fist_L": 0.0, "spread_L": 0.9, "fist_R": 0.0, "spread_R": 1.0})
    back = rel(I, {"hips_loc": (0, -0.01, 0), "Hips": (2, 0, -1), "Chest": (3, 0, -1), "UpperChest": (3, 0, 0),
                   "Neck": (4, 0, 0), "Head": (6, -3, -2), "fist_L": 0.5, "fist_R": 0.4})
    keys = [(1, I, smooth), (3, jolt, lambda t: ease_out(t, 2.5)), (8, back, smooth), (17, I, smooth)]
    bake(R, keys, 1, 17)
    return 1, 17

# Muerte: sacudida, se le doblan las rodillas, cae de rodillas y luego de bruces.
def toma_death(R):
    I = pose_idle(R, 1)
    fl = R.floor
    jolt = rel(I, {"hips_loc": (0, 0.04, 0), "Hips": (-6, 0, 4), "Chest": (-10, 0, 4), "UpperChest": (-8, 0, 0),
                   "Neck": (-10, 0, 0), "Head": (-22, 12, 10),
                   "LeftUpperArm": (18, -8, 0), "RightUpperArm": (14, 8, 0), "LeftLowerArm": (18, 0, 0), "RightLowerArm": (12, 0, 0),
                   "fist_L": 0.0, "spread_L": 1.0, "fist_R": 0.0, "spread_R": 1.0})
    kneel = rel(I, {"hips_loc": (0, 0.02, -0.27), "Hips": (14, -6, 6), "Spine": (6, 0, 0), "Chest": (8, 0, 0),
                    "UpperChest": (8, 0, 0), "Neck": (18, 0, 0), "Head": (14, 10, 4),
                    "LeftUpperArm": (10, -4, 0), "RightUpperArm": (6, 4, 0), "LeftLowerArm": (20, 0, 0), "RightLowerArm": (14, 0, 0),
                    "fist_L": 0.3, "spread_L": 0.2, "fist_R": 0.2, "spread_R": 0.3,
                    "LeftFoot": pie(R, I, "Left", pitch=55, piv="ball"), "RightFoot": pie(R, I, "Right", pitch=60, piv="ball")})
    aL, aR = Vector(I["LeftFoot"][0]), Vector(I["RightFoot"][0])
    tilt = rel(I, {"hips_loc": (0, -0.24, -0.31), "Hips": (40, -6, 8), "Spine": (6, 0, 2), "Chest": (6, 0, 0),
                   "UpperChest": (4, 0, 0), "Neck": (8, 0, 10), "Head": (2, 14, 20),
                   "=LeftUpperArm": (-10, -55, 0), "=LeftLowerArm": (-20, 0, 0), "RightUpperArm": (-20, 10, 0), "RightLowerArm": (0, 0, 0),
                   "fist_L": 0.1, "spread_L": 0.8, "fist_R": 0.1, "spread_R": 0.8,
                   "LeftFoot": (v3(aL.x, aL.y + 0.10, fl + 0.13), (75, 0, 4)), "RightFoot": (v3(aR.x, aR.y + 0.06, fl + 0.13), (78, 0, -8))})
    prone = rel(I, {"hips_loc": (0, -0.50, -0.58), "Hips": (66, -4, 6), "Spine": (0, 0, 2), "Chest": (-4, 0, 0),
                    "UpperChest": (-10, 0, 0), "Neck": (-14, 0, 25), "Head": (-6, 20, 40),
                    "RightShoulder": (0, 6, 0),
                    "=LeftUpperArm": (0, -85, 0), "=LeftLowerArm": (-10, 0, 0), "=LeftHand": (0, 0, 0),
                    "RightUpperArm": (14, -2, 0), "RightLowerArm": (8, 0, 0),
                    "fist_L": 0.2, "spread_L": 0.6, "fist_R": 0.35, "spread_R": 0.5,
                    "LeftFoot": (v3(aL.x + 0.02, aL.y + 0.08, fl + 0.10), (95, 0, 8)),
                    "RightFoot": (v3(aR.x - 0.05, aR.y + 0.04, fl + 0.10), (95, 0, -14))})
    # a mitad de la caída las rodillas siguen apoyadas: la cadera va algo más alta para que no se hundan
    cae = rel(blend_pose(tilt, prone, 0.55), {"hips_loc": (0, 0, 0.08)})
    bounce = rel(prone, {"hips_loc": (0, 0, 0.025), "Chest": (-3, 0, 0), "Neck": (-4, 0, 0), "Head": (-6, 0, 0)})
    rest = rel(prone, {"Head": (2, 0, 2), "fist_L": 0.35, "fist_R": 0.45})
    keys = [(1, I, smooth), (5, jolt, lambda t: ease_out(t, 2.5)), (16, kneel, lambda t: ease_in(t, 1.6)),
            (24, tilt, lambda t: ease_in(t, 1.4)), (28, cae, lambda t: ease_in(t, 1.5)), (31, prone, lambda t: ease_in(t, 1.6)), (35, bounce, ease_out),
            (40, prone, smooth), (48, rest, smooth)]
    bake(R, keys, 1, 48)
    return 1, 48

TOMAS = {"Cascara_Idle": toma_idle, "Cascara_Chase": toma_chase, "Cascara_Walk": toma_walk, "Cascara_Attack": toma_attack,
         "Cascara_Hit": toma_hit, "Cascara_Death": toma_death}

# ---------------------------------------------------------------------------------------------------------------
def main():
    arm = montar_archivo()
    R = Rig(arm)
    arm.animation_data_create()
    act = bpy.data.actions.new(TAKE)
    act.use_fake_user = True
    arm.animation_data.action = act
    fs, fe = TOMAS[TAKE](R)
    # interpolación lineal entre claves de cada fotograma (la curva ya está muestreada)
    for fc in fcurves(act):
        for k in fc.keyframe_points: k.interpolation = 'LINEAR'
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end = fs, fe
    sc.frame_set(fs)
    info = comprobar(R, fs, fe)
    info.update({"take": TAKE, "frames": [fs, fe]})
    if OUT: bpy.ops.wm.save_as_mainfile(filepath=OUT, relative_remap=True)
    print("RESULT" + json.dumps(info))

def fcurves(act):
    try:
        out = []
        for l in act.layers:
            for s in l.strips:
                for cb in s.channelbags: out += list(cb.fcurves)
        return out
    except AttributeError:
        return list(act.fcurves)

def comprobar(R, fs, fe):
    # Estiramiento de las piernas (1 = recta) y punto más bajo de la malla respecto al suelo, en cm de Unity.
    sc = bpy.context.scene
    body = next(o for o in R.arm.children if o.type == 'MESH' and o.modifiers)
    inv = R.arm.matrix_world.inverted()
    ext = 0.0; minz = 9; maxz = -9; slide = 0.0
    prev = {}
    for f in range(fs, fe + 1):
        sc.frame_set(f)
        for s in ("Left", "Right"):
            hip = R.pb[s + "UpperLeg"].head; ank = R.pb[s + "Foot"].head
            tgt = R.pb["CTRL-IK-" + s + "Foot"].head
            ext = max(ext, (ank - hip).length / R.leg_len[s])
            slide = max(slide, (ank - tgt).length)
        dg = bpy.context.evaluated_depsgraph_get()
        ev = body.evaluated_get(dg)
        zs = [(inv @ (body.matrix_world @ v.co)).z for v in ev.data.vertices]
        minz = min(minz, min(zs)); maxz = max(maxz, min(zs))
        if TAKE == "Cascara_Death" and 16 <= f <= 34 and f % 2 == 0: print("SUELO f%d %.1f cm, parte: %s" % (f, (min(zs) - R.floor) * M_PER_U * 100, max(body.vertex_groups[g.group].name for g in ev.data.vertices[zs.index(min(zs))].groups) if ev.data.vertices[zs.index(min(zs))].groups else "?"))
    return {"pierna_max": round(ext, 3), "tobillo_fuera_cm": round(slide * M_PER_U * 100, 1),
            "suelo_min_cm": round((minz - R.floor) * M_PER_U * 100, 1), "suelo_max_cm": round((maxz - R.floor) * M_PER_U * 100, 1)}

main()
