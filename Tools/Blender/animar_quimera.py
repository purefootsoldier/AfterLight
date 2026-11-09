# Tomas de la Quimera sobre el modelo Quimera_Compartir.blend (colección Coloso_CERBERUS).
# Cada toma vive en su propio .blend, que enlaza la colección con Library Override (el modelo no se toca).
# Uso (Blender 5.2), con el .blend de salida junto a Quimera_Compartir.blend:
#   blender -b --factory-startup -P animar_quimera.py -- <toma> <salida.blend>
# Tomas (30 fps, en el sitio, mirando a -Y):
#   Quimera_Idle    Quimera_Idle.blend     96 f en bucle (f97 = f1): respira, mira a los lados y recoloca dos patas.
#   Quimera_Attack  Quimera_Ataque.blend   60 f (f60 = f1 = reposo): preparar 1-25 (0.8 s, se encabrita y levanta la
#                                          pata delantera derecha), golpe 25-31 (0.2 s, la clava delante), recuperarse
#                                          31-60 (~1 s, queda clavada y vuelve). En Unity son tres clips de la misma toma.
#   Quimera_Hit     Quimera_Golpe.blend    16 f (f17 = f1 = reposo): sacudida al recibir un disparo (capa aditiva).
#   Quimera_Death   Quimera_Muerte.blend   54 f: se sacude, las patas se abren y el núcleo cae al suelo; el último
#                                          fotograma se mantiene.
# La caminata (Coloso_Caminar, 41 f a 24 fps) es la del modelo y se exporta desde Quimera_Compartir.blend.
# El rig son cinco armatures bajo Coloso_Root: Coloso_Rig_Cuerpo (Raiz/Cuerpo/Ojo, lleva el núcleo, los cristales y el
# ojo) y cuatro rigs de la Cáscara (Delantera/Trasera Izq/Der) cuyas piernas son las patas. Aquí todo se pone en
# coordenadas de mundo: el cuerpo se mueve y gira alrededor de su centro, la cadera de cada pata lo sigue (para que
# no se despeguen) y los pies IK se colocan respecto a su sitio en reposo. Unidades de Blender (1 u = 0.4292 m en Unity).
import bpy, sys, math
from mathutils import Matrix, Vector, Euler

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
TAKE = argv[0] if argv else "Quimera_Idle"
OUT = argv[1] if len(argv) > 1 else None
MODEL = "Quimera_Compartir.blend"
COLL = "Coloso_CERBERUS"
FPS = 30
PATAS = ("DelanteraIzq", "DelanteraDer", "TraseraIzq", "TraseraDer")
LADOS = ("Left", "Right")


# ---------------------------------------------------------------------------------------------------------------
def montar_archivo():
    sc = bpy.context.scene
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    if OUT: bpy.ops.wm.save_as_mainfile(filepath=OUT)      # para que //Quimera_Compartir.blend sea relativo
    src = bpy.path.abspath("//" + MODEL) if OUT else "C:/Users/herre/Downloads/" + MODEL
    with bpy.data.libraries.load(src, link=True, relative=True) as (fr, to):
        to.collections = [COLL]
    inst = bpy.data.objects.new("inst", None)
    inst.instance_type = 'COLLECTION'; inst.instance_collection = to.collections[0]
    sc.collection.objects.link(inst)
    bpy.context.view_layer.objects.active = inst
    to.collections[0].override_hierarchy_create(sc, bpy.context.view_layer, do_fully_editable=True)
    bpy.data.objects.remove(inst)
    sc.render.fps = FPS
    bpy.context.view_layer.update()


def smooth(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def tramo(f, a, b):
    return smooth((f - a) / (b - a)) if b > a else float(f >= b)


def lerp(a, b, t):
    return a + (b - a) * t


def curva(f, claves):
    """Interpola suave entre claves [(frame, valor)], valor float o tupla."""
    if f <= claves[0][0]: return claves[0][1]
    for (fa, va), (fb, vb) in zip(claves, claves[1:]):
        if f <= fb:
            t = smooth((f - fa) / (fb - fa))
            if isinstance(va, tuple): return tuple(lerp(x, y, t) for x, y in zip(va, vb))
            return lerp(va, vb, t)
    return claves[-1][1]


# ---------------------------------------------------------------------------------------------------------------
class Quimera:
    def __init__(self):
        objs = bpy.context.scene.objects
        self.cuerpo = next(o for o in objs if o.type == 'ARMATURE' and o.name.startswith("Coloso_Rig_Cuerpo") and not o.library)
        self.rigs = {p: next(o for o in objs if o.type == 'ARMATURE' and o.name.startswith("Coloso_Rig_" + p) and not o.library)
                     for p in PATAS}
        bpy.context.view_layer.update()
        mw = lambda arm, n: arm.matrix_world @ arm.pose.bones[n].matrix
        self.rest_cuerpo = mw(self.cuerpo, "Cuerpo").copy()
        self.rest_ojo = mw(self.cuerpo, "Ojo").copy()
        self.centro = self.rest_cuerpo.translation.copy()
        self.rest = {}
        for p, arm in self.rigs.items():
            self.rest[p, "Hips"] = mw(arm, "CTRL-Hips").copy()
            for s in LADOS:
                self.rest[p, s + "Foot"] = mw(arm, "CTRL-IK-" + s + "Foot").copy()
                self.rest[p, s + "Pole"] = mw(arm, "CTRL-Pole-" + s + "Knee").copy()
        # Hacia fuera de cada pie (en el plano), para abrir las patas.
        self.fuera = {}
        for p in PATAS:
            for s in LADOS:
                d = self.rest[p, s + "Foot"].translation - self.centro
                d.z = 0
                self.fuera[p, s] = d.normalized()
        self.acciones = {}
        for arm in [self.cuerpo] + list(self.rigs.values()):
            if arm.animation_data is None: arm.animation_data_create()
            arm.animation_data.action = None
            for t in list(arm.animation_data.nla_tracks): arm.animation_data.nla_tracks.remove(t)

    @staticmethod
    def girar_en(punto, deg):
        R = Euler([math.radians(d) for d in deg], 'XYZ').to_matrix().to_4x4()
        return Matrix.Translation(punto) @ R @ Matrix.Translation(-punto)

    def poner(self, arm, nombre, M_mundo):
        pb = arm.pose.bones[nombre]
        pb.matrix = arm.matrix_world.inverted() @ M_mundo
        bpy.context.view_layer.update()

    def clave(self, arm, nombre, frame):
        pb = arm.pose.bones[nombre]
        pb.keyframe_insert("location", frame=frame, group=nombre)
        pb.keyframe_insert("rotation_quaternion", frame=frame, group=nombre)

    def aplicar(self, P, frame):
        """P: cuerpo (desplazamiento, grados), ojo (grados), pies {(pata, lado): (desplazamiento, grados)}.
        Desplazamientos en u de Blender (mundo: -Y delante, +Z arriba, -X derecha); grados XYZ (X-: levanta el frente)."""
        d, rot = P.get("cuerpo", ((0, 0, 0), (0, 0, 0)))
        G = Matrix.Translation(Vector(d)) @ self.girar_en(self.centro, rot)
        self.poner(self.cuerpo, "Cuerpo", G @ self.rest_cuerpo)
        ojo = self.girar_en(self.rest_ojo.translation, P.get("ojo", (0, 0, 0)))
        self.poner(self.cuerpo, "Ojo", G @ ojo @ self.rest_ojo)
        self.clave(self.cuerpo, "Cuerpo", frame); self.clave(self.cuerpo, "Ojo", frame)
        pies = P.get("pies", {})
        for p, arm in self.rigs.items():
            H = G @ self.rest[p, "Hips"]
            self.poner(arm, "CTRL-Hips", H)
            self.clave(arm, "CTRL-Hips", frame)
            dh = H.translation - self.rest[p, "Hips"].translation
            for s in LADOS:
                off, deg = pies.get((p, s), ((0, 0, 0), (0, 0, 0)))
                Mf = self.rest[p, s + "Foot"]
                F = Matrix.Translation(Vector(off)) @ self.girar_en(Mf.translation, deg) @ Mf
                self.poner(arm, "CTRL-IK-" + s + "Foot", F)
                # Polo de la rodilla: sigue a medias a la cadera y al pie.
                self.poner(arm, "CTRL-Pole-" + s + "Knee",
                           Matrix.Translation((dh + Vector(off)) * 0.5) @ self.rest[p, s + "Pole"])
                self.clave(arm, "CTRL-IK-" + s + "Foot", frame)
                self.clave(arm, "CTRL-Pole-" + s + "Knee", frame)

    def nombrar_acciones(self):
        for arm in [self.cuerpo] + list(self.rigs.values()):
            suf = "Cuerpo" if arm == self.cuerpo else next(p for p, a in self.rigs.items() if a == arm)
            act = arm.animation_data.action
            act.name = TAKE + "_" + suf
            act.use_fake_user = True


# ---------------------------------------------------------------------------------------------------------------
# Tomas: cada una devuelve la pose del fotograma f.
def pose_idle(f, Q):
    L = 96
    t = (f - 1) / L
    w = 2 * math.pi * t
    cuerpo = ((0.012 * math.sin(w), 0.0, 0.045 * math.sin(w) - 0.01),
              (1.5 * math.sin(w + 0.6), 2.0 * math.sin(w), 1.5 * math.sin(2 * w)))
    ojo = (curva(f, [(1, 0), (20, 0), (30, 4), (44, 4), (52, 0), (97, 0)]),
           0,
           curva(f, [(1, 0), (14, 0), (24, 16), (40, 16), (48, -14), (66, -14), (78, 0), (97, 0)]))
    pies = {}
    # La pata delantera derecha se recoloca (sube y apoya en el mismo sitio) y luego la trasera izquierda.
    for (p, s), (a, b) in {("DelanteraDer", "Right"): (36, 50), ("TraseraIzq", "Left"): (68, 80)}.items():
        k = math.sin(math.pi * min(1, max(0, (f - a) / (b - a))))
        pies[p, s] = ((0, -0.05 * k, 0.16 * k), (-12 * k, 0, 0))
    return {"cuerpo": cuerpo, "ojo": ojo, "pies": pies}


def pose_attack(f, Q):
    # Preparar 1-25 | golpe 25-31 | recuperarse 31-60.
    temblor = 0.012 * math.sin(f * 2.6) * tramo(f, 14, 20) * (1 - tramo(f, 24, 25))
    cuerpo_d = curva(f, [(1, (0, 0, 0)), (22, (0, 0.38, 0.42)), (25, (0, 0.42, 0.46)),
                         (29, (0, -0.32, -0.14)), (31, (0, -0.28, -0.12)), (42, (0, -0.24, -0.1)), (60, (0, 0, 0))])
    cuerpo_r = curva(f, [(1, (0, 0, 0)), (22, (-17, -5, -6)), (25, (-19, -6, -7)),
                         (29, (9, 2, 3)), (31, (8, 2, 3)), (42, (6, 1, 2)), (60, (0, 0, 0))])
    cuerpo = ((cuerpo_d[0] + temblor, cuerpo_d[1], cuerpo_d[2] + temblor), cuerpo_r)
    ojo = (curva(f, [(1, 0), (22, 14), (27, -10), (42, -6), (60, 0)]), 0, 0)
    pies = {}
    # La pata delantera derecha (sus dos pies) se levanta por encima del núcleo y se clava delante.
    for s, lado in (("Right", -0.05), ("Left", 0.05)):
        off = curva(f, [(1, (0, 0, 0)), (8, (0, 0.05, 0.35)), (22, (lado, 0.30, 1.55)), (25, (lado, 0.34, 1.62)),
                        (28, (lado, -0.75, 0.25)), (29, (lado, -0.92, 0.0)), (42, (lado, -0.92, 0.0)),
                        (50, (0, -0.45, 0.22)), (56, (0, -0.05, 0.08)), (60, (0, 0, 0))])
        rot = curva(f, [(1, (0, 0, 0)), (22, (-55, 0, 0)), (25, (-60, 0, 0)), (28, (25, 0, 0)), (29, (10, 0, 0)),
                        (42, (10, 0, 0)), (52, (0, 0, 0)), (60, (0, 0, 0))])
        pies["DelanteraDer", s] = (off, rot)
    # La delantera izquierda acompaña: se abre un poco al encabritarse y aguanta el golpe.
    for s in LADOS:
        pies["DelanteraIzq", s] = (curva(f, [(1, (0, 0, 0)), (12, (0, 0, 0)), (18, (0.06, 0.12, 0.18)),
                                             (24, (0.08, 0.16, 0.0)), (42, (0.08, 0.16, 0.0)), (52, (0.04, 0.08, 0.12)),
                                             (58, (0, 0, 0)), (60, (0, 0, 0))]), (0, 0, 0))
    return {"cuerpo": cuerpo, "ojo": ojo, "pies": pies}


def pose_hit(f, Q):
    k = curva(f, [(1, 0.0), (3, 1.0), (7, -0.35), (11, 0.12), (17, 0.0)])
    return {"cuerpo": ((0.03 * k, 0.12 * k, -0.04 * k), (-5 * k, 4 * k, -3 * k)), "ojo": (-6 * k, 0, 8 * k)}


def pose_death(f, Q):
    # 1-9 sacudida, 9-30 las patas ceden y se abren, el núcleo cae; 30-40 rebote; luego quieto.
    caida = curva(f, [(1, 0.0), (9, -0.12), (30, 1.0), (34, 0.93), (40, 1.0), (54, 1.0)])
    cuerpo = ((0.08 * caida, 0.10 * caida, 0.12 * (1 - tramo(f, 1, 9)) * tramo(f, 1, 5) - 1.05 * max(0.0, caida)),
              (8 * caida, -9 * caida, 6 * caida))
    ojo = (curva(f, [(1, 0), (6, -12), (30, 18), (54, 22)]), 0, curva(f, [(1, 0), (30, 10), (54, 12)]))
    pies = {}
    for i, p in enumerate(PATAS):
        for j, s in enumerate(LADOS):
            a = 8 + 3 * ((i * 2 + j) % 4)           # cada pie cede un poco desplazado
            k = tramo(f, a, a + 16)
            fuera = Q.fuera[p, s] * (0.75 + 0.12 * ((i + j) % 3))
            sube = 0.25 * math.sin(math.pi * min(1, max(0, (f - a) / 16)))
            pies[p, s] = ((fuera.x * k, fuera.y * k, sube), (0, 0, 0))
    return {"cuerpo": cuerpo, "ojo": ojo, "pies": pies}


TOMAS = {"Quimera_Idle": (pose_idle, 1, 97), "Quimera_Attack": (pose_attack, 1, 60),
         "Quimera_Hit": (pose_hit, 1, 17), "Quimera_Death": (pose_death, 1, 54)}


def main():
    montar_archivo()
    fn, fs, fe = TOMAS[TAKE]
    Q = Quimera()
    for f in range(fs, fe + 1):
        bpy.context.scene.frame_set(f)
        Q.aplicar(fn(f, Q), f)
    Q.nombrar_acciones()
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end = fs, fe
    sc.frame_set(fs)
    if OUT: bpy.ops.wm.save_as_mainfile(filepath=OUT, relative_remap=True)
    print("RESULT", TAKE, fs, fe, OUT)


main()
