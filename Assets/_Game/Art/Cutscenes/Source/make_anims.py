# blender --background --python make_anims.py -- <rig.fbx> <outDir> <Lince|Riot> <log.txt> [clip,clip]
# Cria clips de atuação para os rigs humanoides (Mixamo-style "smartrig:") por direção de osso.
# Poses em direções no espaço do personagem (out / up / fwd), independentes da orientação dos ossos.
# As mãos são orientadas por (direção dos dedos, normal da palma), calculadas da anatomia do rig.
import bpy, sys, math, os
from math import sin, cos, pi, radians
from mathutils import Vector, Quaternion, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT, WHO, LOG = argv[0], argv[1], argv[2], argv[3]
ONLY = argv[4].split(",") if len(argv) > 4 and argv[4] else None
FPS = 30
logf = open(LOG, "w")
def log(*a):
    logf.write(" ".join(str(x) for x in a) + "\n"); logf.flush()

try:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SRC)
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    bpy.context.view_layer.objects.active = arm
    if arm.animation_data: arm.animation_data_clear()
    bones = {}
    for b in arm.data.bones:
        bones[b.name.split(":")[-1]] = b.name
    def B(s): return bones[s]
    PB = arm.pose.bones
    DB = arm.data.bones
    rest = {b.name: b.matrix_local.to_3x3().normalized().to_quaternion() for b in DB}

    def reset():
        for pb in PB:
            pb.rotation_mode = 'QUATERNION'
            pb.rotation_quaternion = Quaternion((1, 0, 0, 0))
            pb.location = Vector((0, 0, 0))
            pb.scale = Vector((1, 1, 1))
        bpy.context.view_layer.update()
    reset()

    hipsN, headN = B("Hips"), B("Head")
    U = (PB[headN].head - PB[hipsN].head).normalized()
    Lv = (PB[B("LeftArm")].head - PB[B("RightArm")].head)
    Lv = (Lv - U * Lv.dot(U)).normalized()
    Fv = Lv.cross(U).normalized()
    Rv = -Lv
    HGT = (PB[headN].head - PB[hipsN].head).length
    log("U", U, "L", Lv, "F", Fv, "H", HGT)

    # referencial da mão no rest: dedos (pulso -> médio) e normal da palma (anatómica, sinal por lado)
    hand_rest = {}
    for s in ("Left", "Right"):
        h = DB[B(s + "Hand")].head_local
        fing = (DB[B(s + "HandMiddle1")].head_local - h).normalized()
        across = (DB[B(s + "HandIndex1")].head_local - DB[B(s + "HandPinky1")].head_local).normalized()
        palm = across.cross(fing) * (-1.0 if s == "Left" else 1.0)
        palm = (palm - fing * palm.dot(fing)).normalized()
        hand_rest[s] = (fing, palm)
        log(s, "fingers", fing, "palm", palm, "palm.U", round(palm.dot(U), 3))

    curl_axis = {}
    for s in ("Left", "Right"):
        palm = hand_rest[s][1]
        for f in ("Thumb", "Index", "Middle", "Ring", "Pinky"):
            for i in (1, 2, 3):
                b = DB[B(s + "Hand" + f + str(i))]
                nb = DB[B(s + "Hand" + f + str(i + 1))]
                d = (nb.head_local - b.head_local).normalized()
                p = palm
                if f == "Thumb":  # o polegar dobra para o centro da palma (em direção ao dedo mínimo)
                    p = (palm + (DB[B(s + "HandPinky1")].head_local - DB[B(s + "HandIndex1")].head_local).normalized() * 0.8).normalized()
                ax = d.cross(p)
                curl_axis[b.name] = ax.normalized() if ax.length > 1e-6 else Lv

    def pq(n): return PB[n].matrix.to_3x3().normalized().to_quaternion()
    def D(n): return pq(n) @ rest[n].inverted()
    def upd(): bpy.context.view_layer.update()

    def apply(n, dq):
        pb = PB[n]
        Wn = dq @ pq(n)
        if pb.parent:
            Wp = pq(pb.parent.name); RP = rest[pb.parent.name]
        else:
            Wp = Quaternion((1, 0, 0, 0)); RP = Quaternion((1, 0, 0, 0))
        base = Wp @ RP.inverted() @ rest[n]
        pb.rotation_quaternion = base.inverted() @ Wn
        upd()

    def aim(n, child, target):
        d = (PB[child].head - PB[n].head).normalized()
        apply(n, d.rotation_difference(target.normalized()))

    def rot(n, axis, ang):
        apply(n, Quaternion(axis.normalized(), ang))

    def vec(o, u, f, side=None):
        out = Lv if side == "Left" else Rv
        return (out * o + U * u + Fv * f)

    def frame_mat(f, p):
        f = f.normalized(); p = (p - f * p.dot(f)).normalized()
        return Matrix((f, p, f.cross(p))).transposed()

    # ---------------------------------------------------------------- blocos de pose
    def pelvis(side=0, up=0, fwd=0, yaw=0, roll=0, pitch=0):
        n = hipsN
        loc = (Rv * side + U * up + Fv * fwd) * HGT
        PB[n].location = rest[n].inverted() @ loc
        upd()
        if yaw: rot(n, U, yaw)
        if roll: rot(n, Fv, roll)
        if pitch: rot(n, Rv, pitch)

    def legs(spread=0.07, knee=0.02):
        for s in ("Left", "Right"):
            aim(B(s + "UpLeg"), B(s + "Leg"), vec(spread, -1, knee, s))
            aim(B(s + "Leg"), B(s + "Foot"), vec(spread * 0.3, -1, -knee * 0.6, s))
            aim(B(s + "Foot"), B(s + "ToeBase"), vec(0, -0.25, 1, s))

    def torso(lean=0, bend=0, twist=0):
        Dh = D(hipsN)
        for nm, w in (("Spine", 0.3), ("Spine1", 0.35), ("Spine2", 0.35)):
            n = B(nm)
            if lean: rot(n, Dh @ Rv, -lean * w)   # + = inclinar para a frente
            if bend: rot(n, Dh @ Fv, bend * w)    # + = inclinar para a direita do personagem
            if twist: rot(n, Dh @ U, twist * w)   # + = rodar para a esquerda

    def look(yaw=0, pitch=0, roll=0):
        for nm, w in (("Neck", 0.4), ("Head", 0.6)):
            Dc = D(B("Spine2"))
            n = B(nm)
            if yaw: rot(n, Dc @ U, yaw * w)       # + = esquerda
            if pitch: rot(n, Dc @ Rv, pitch * w)  # + = olhar para cima
            if roll: rot(n, Dc @ Fv, roll * w)    # + = inclinar para a direita

    def arm_pose(s, upper, fore):
        Dc = D(B("Spine2"))
        aim(B(s + "Arm"), B(s + "ForeArm"), Dc @ vec(*upper, s))
        aim(B(s + "ForeArm"), B(s + "Hand"), Dc @ vec(*fore, s))

    def hand(s, fingers, palm, wrist_follow=True):
        """Orienta a mão: direção dos dedos e para onde a palma está virada (espaço do peito)."""
        Dc = D(B("Spine2"))
        ft = Dc @ vec(*fingers, s); pt = Dc @ vec(*palm, s)
        f0, p0 = hand_rest[s]
        Rd = (frame_mat(ft, pt) @ frame_mat(f0, p0).transposed()).to_quaternion()
        n = B(s + "Hand")
        desired = Rd @ rest[n]
        apply(n, desired @ pq(n).inverted())

    def fingers(s, curl=0.4, thumb=0.3, spread=1.0):
        for f, extra in (("Index", -0.08), ("Middle", 0.0), ("Ring", 0.05), ("Pinky", 0.12)):
            k = max(0.0, curl + extra * spread)
            for i, w in ((1, 0.85), (2, 1.0), (3, 0.7)):
                n = B(s + "Hand" + f + str(i))
                rot(n, D(PB[n].parent.name) @ curl_axis[n], k * w)
        for i, w in ((1, 0.35), (2, 0.8), (3, 0.6)):
            n = B(s + "HandThumb" + str(i))
            rot(n, D(PB[n].parent.name) @ curl_axis[n], thumb * w)

    d2r = radians

    # braço pendurado, palma para a coxa
    def hang(s, w, ph=0.0, curl=0.35, thumb=0.25):
        arm_pose(s, (0.17, -0.98, 0.04), (0.10 + 0.02 * sin(w + ph), -0.92, 0.30 + 0.03 * sin(2 * w + ph)))
        hand(s, (0.04, -1.0, 0.22), (-1.0, 0.0, 0.12))
        fingers(s, curl, thumb)

    # mão na anca
    def on_hip(s, w, ph=0.0):
        arm_pose(s, (0.55, -0.74, -0.22 + 0.02 * sin(w + ph)), (-0.68, -0.58, 0.18))
        hand(s, (-0.15, -0.55, 0.82), (-1.0, 0.1, 0.0))
        fingers(s, 0.25, 0.2)

    # gesto a falar: antebraço à frente, palma para cima (g = 0..1 intensidade)
    def gesture(s, g, w):
        arm_pose(s, (0.40, -0.80, 0.30 + 0.1 * g), (-0.08 + 0.08 * sin(w), 0.08 + 0.42 * g, 1.0))
        hand(s, (0.12, 0.05 + 0.25 * g, 1.0), (0.25, 1.0, -0.15))
        fingers(s, 0.10 + 0.20 * (1 - g), 0.12)

    # ---------------------------------------------------------------- Lince (rádio na mão esquerda)
    def radio_hang(w):
        arm_pose("Left", (0.16, -0.98, 0.06), (0.08 + 0.02 * sin(w), -0.86, 0.42))
        hand("Left", (0.0, -0.85, 0.52), (-1.0, 0.0, 0.05))
        fingers("Left", 1.15, 0.6, spread=0.4)

    def clip_idle(t, T):
        w = 2 * pi * t / T
        pelvis(side=0.006 * sin(w), up=0.003 * sin(2 * w), roll=d2r(1.2) * sin(w))
        legs()
        torso(lean=d2r(1.5) + d2r(0.8) * sin(2 * w), bend=d2r(1) * sin(w), twist=d2r(2) * sin(w))
        look(yaw=d2r(5) * sin(w), pitch=d2r(2) * sin(2 * w + 1))
        radio_hang(w)
        hang("Right", w, 1.0)

    def clip_talk(t, T):
        w = 2 * pi * t / T
        pelvis(side=0.006 * sin(w), up=0.003 * sin(2 * w), roll=d2r(1.5) * sin(w))
        legs()
        torso(lean=d2r(2) + d2r(0.8) * sin(2 * w), bend=d2r(1.5) * sin(w), twist=d2r(4) * sin(w))
        look(yaw=d2r(8) + d2r(5) * sin(w), pitch=d2r(3) * sin(3 * w))
        radio_hang(w)
        gesture("Right", 0.5 + 0.5 * sin(2 * w - 1), w)

    def clip_radio(t, T):
        w = 2 * pi * t / T
        pelvis(side=0.004 * sin(w), up=0.003 * sin(2 * w), roll=d2r(1) * sin(w))
        legs()
        torso(lean=d2r(3) + d2r(0.6) * sin(2 * w), bend=d2r(-1.5), twist=d2r(-3))
        look(yaw=d2r(-8) + d2r(2) * sin(w), pitch=d2r(-10) + d2r(1.5) * sin(2 * w), roll=d2r(-4))
        # rádio levantado à frente do queixo, ecrã virado para a cara (palma para a cara)
        arm_pose("Left", (0.14, -0.82, 0.56), (-0.32, 0.60 + 0.03 * sin(2 * w), 0.73))
        hand("Left", (-1.0, 0.18, 0.10), (-0.10, 0.35, -1.0))
        fingers("Left", 1.15, 0.6, spread=0.4)
        hang("Right", w, 1.0)

    # ---------------------------------------------------------------- Riot (mãos livres)
    def riot_body(w, lean=-2, twist=3):
        pelvis(side=0.008 * sin(w), up=0.004 * sin(2 * w), roll=d2r(1.5) * sin(w))
        legs(spread=0.10, knee=0.02)
        torso(lean=d2r(lean) + d2r(0.8) * sin(2 * w), bend=d2r(1.5) * sin(w), twist=d2r(twist) * sin(w))

    def clip_riot_idle(t, T):
        w = 2 * pi * t / T
        riot_body(w)
        look(yaw=d2r(4) * sin(w), pitch=d2r(3) + d2r(2) * sin(2 * w + 1))
        on_hip("Left", w); on_hip("Right", w, 1.3)

    def clip_riot_laugh(t, T):
        w = 2 * pi * t / T
        k = 0.5 - 0.5 * cos(w)
        pelvis(up=0.006 * sin(6 * w) * k, roll=d2r(2) * sin(w))
        legs(spread=0.10, knee=0.03)
        torso(lean=d2r(-9) * k + d2r(2.5) * sin(6 * w) * k, twist=d2r(4) * sin(w))
        look(yaw=d2r(5) * sin(w), pitch=d2r(18) * k + d2r(4) * sin(6 * w) * k, roll=d2r(6) * sin(w))
        # mão direita na barriga, esquerda na anca
        arm_pose("Right", (0.28, -0.86, 0.28), (-0.72, -0.22, 0.75))
        hand("Right", (-1.0, -0.15, 0.1), (0.0, 0.0, -1.0))
        fingers("Right", 0.3, 0.2)
        on_hip("Left", w)

    def clip_riot_talk(t, T):
        w = 2 * pi * t / T
        riot_body(w, lean=1, twist=4)
        look(yaw=d2r(-3) + d2r(5) * sin(w), pitch=d2r(2) + d2r(4) * sin(3 * w))
        on_hip("Right", w)
        gesture("Left", 0.5 + 0.5 * sin(2 * w - 1), w)

    def clip_riot_beckon(t, T):
        w = 2 * pi * t / T
        riot_body(w, lean=2, twist=8)
        look(yaw=d2r(35), pitch=d2r(4) + d2r(3) * sin(2 * w))
        hang("Right", w)
        c = 0.5 + 0.5 * sin(2 * w)
        arm_pose("Left", (0.55, -0.45, 0.70), (0.15, 0.10 + 0.25 * c, 1.0))
        hand("Left", (0.1, 0.25, 1.0), (0.2, 1.0, 0.0))
        fingers("Left", 0.1 + 1.0 * c, 0.2)

    # braços a balançar ao caminhar (usado só nos braços, por cima do walk do jogo)
    def clip_walkarms(t, T):
        w = 2 * pi * t / T; sw = sin(w)
        pelvis(); legs(); torso(lean=d2r(2))
        for side, sg in (("Left", 1.0), ("Right", -1.0)):
            k = sw * sg
            arm_pose(side, (0.15, -0.97, 0.04 + 0.24 * k), (0.09, -0.90, 0.36 + 0.30 * k + 0.10 * max(k, 0.0)))
            if WHO == "Lince" and side == "Left":
                hand(side, (0.0, -0.85, 0.52), (-1.0, 0.0, 0.05)); fingers(side, 1.15, 0.6, spread=0.4)
            else:
                hand(side, (0.04, -1.0, 0.25 + 0.2 * k), (-1.0, 0.0, 0.12)); fingers(side, 0.45, 0.3)

    CLIPS_L = {"Idle": (clip_idle, 4.0), "Talk": (clip_talk, 6.0), "Radio": (clip_radio, 6.0), "WalkArms": (clip_walkarms, 1.0)}
    CLIPS_R = {"Idle": (clip_riot_idle, 4.0), "Laugh": (clip_riot_laugh, 3.0), "Talk": (clip_riot_talk, 6.0), "Beckon": (clip_riot_beckon, 2.0), "WalkArms": (clip_walkarms, 1.0)}
    CLIPS = CLIPS_R if WHO == "Riot" else CLIPS_L

    def build(name, fn, T):
        act = bpy.data.actions.new(WHO + "_" + name)
        if not arm.animation_data: arm.animation_data_create()
        arm.animation_data.action = act
        n = int(round(T * FPS))
        for fr in range(0, n + 1):
            reset()
            fn(fr / FPS if fr < n else 0.0, T)   # último frame = primeiro (loop perfeito)
            for pb in PB:
                pb.keyframe_insert("rotation_quaternion", frame=fr + 1)
            PB[hipsN].keyframe_insert("location", frame=fr + 1)
        sc = bpy.context.scene
        sc.render.fps = FPS; sc.frame_start = 1; sc.frame_end = n + 1
        log("built", name, n + 1, "frames")
        return act

    os.makedirs(OUT, exist_ok=True)
    # um segundo objeto na raiz evita que o Unity funda o nó da armadura na raiz do ficheiro (o avatar copiado exige "SmartRigArmature")
    aux = bpy.data.objects.new("Aux", None); bpy.context.scene.collection.objects.link(aux)
    log("armature object", arm.name)
    for name, (fn, T) in CLIPS.items():
        if ONLY and name not in ONLY: continue
        act = build(name, fn, T)
        bpy.ops.object.select_all(action='DESELECT')
        arm.select_set(True); aux.select_set(True)
        path = os.path.join(OUT, WHO + "@C1_" + name + ".fbx")
        try:
            bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'EMPTY'},
                                     add_leaf_bones=False, bake_anim=True, bake_anim_use_all_bones=True,
                                     bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
                                     bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
                                     axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
                                     use_armature_deform_only=False)
            log("exported", path)
        except Exception as e:
            log("EXPORT FAIL", name, e)
    log("DONE")
except Exception:
    import traceback
    log("ERROR", traceback.format_exc())
