"""
Mushroom Hollow – dựng model low-poly cho Tầng 3 (Lõi Cây Mẹ), T13.

Dùng lại các hàm dựng hình của mh_models_floor2.py (ico, box, cone, segment, crystal, join_save...).
Chạy trong Blender: exec(open(r"...\\art\\tools\\mh_models_floor3.py", encoding="utf-8").read())
Sau đó chạy art/tools/mh_palette.py để ép về bảng màu chung và xuất FBX.
"""
import math
from mathutils import Vector

MH_NO_RUN = True
exec(open(r"E:\Coding\Unity\DoAnTotNghiep\art\tools\mh_models_floor2.py", encoding="utf-8").read())

C.update({
    "orange": "#DE7234", "heart": "#A04A2A", "heart_dark": "#6E2A22", "mold_dark": "#3A2234",
    "glow_green": "#9CF26B", "leaf_dark": "#2E873A",
})


def build_root_archer():
    reset()
    p = [cone("root_dark", Vector((0, 0, 0)), 0.32, 0.18, 0.35, 7),               # gốc rễ
         cone("root", Vector((0, 0, 0.35)), 0.2, 0.16, 0.7, 7),                    # thân
         ico("root", (0, -0.02, 1.18), 0.18, (1, 1, 1.15)),                       # đầu (u gỗ)
         ico("glow_green", (0.07, -0.16, 1.2), 0.035, subdiv=1),
         ico("glow_green", (-0.07, -0.16, 1.2), 0.035, subdiv=1),
         cone("mold_purple", Vector((0, 0.02, 1.3)), 0.24, 0.05, 0.22, 6),         # mũ mốc
         ico("mold_purple", (0.18, 0.05, 1.02), 0.08, subdiv=1),
         segment("root", (0.16, 0, 0.95), (0.42, -0.18, 0.85), 0.05),              # tay cầm cung
         segment("root", (-0.16, 0, 0.95), (-0.3, -0.2, 0.95), 0.05),
         # cung: 3 đoạn cong
         segment("root_dark", (0.45, -0.22, 0.85), (0.5, -0.3, 1.25), 0.03),
         segment("root_dark", (0.45, -0.22, 0.85), (0.5, -0.3, 0.45), 0.03),
         segment("mold_white", (0.5, -0.3, 1.25), (0.5, -0.3, 0.45), 0.008, verts=4)]
    for a in range(5):                                                               # rễ bám đất
        ang = math.radians(a * 72 + 20)
        d = Vector((math.cos(ang), math.sin(ang), 0))
        p.append(segment("root_dark", d * 0.2 + Vector((0, 0, 0.18)), d * 0.55, 0.06, 0.02, 5))
    return join_save("SM_RootArcher", p, "Enemy_RootArcher.blend")


def build_mother_mold():
    reset()
    p = [cone("root_dark", Vector((0, 0, 0)), 0.75, 0.55, 0.3, 8),
         ico("mold_purple", (0, 0, 0.95), 0.75, (1.05, 1.0, 1.05), subdiv=2),     # túi bào tử
         cone("mold_dark", Vector((0, 0, 1.6)), 0.3, 0.18, 0.2, 8),                # miệng trên đỉnh
         ico("glow_green", (0, 0, 1.78), 0.12, subdiv=1)]
    for i, (a, z, r, key) in enumerate([(0, 0.8, 0.14, "pink"), (60, 1.15, 0.11, "glow_green"), (130, 0.7, 0.16, "pink"),
                                         (200, 1.1, 0.12, "glow_green"), (260, 0.85, 0.13, "pink"), (320, 1.25, 0.1, "glow_green")]):
        ang = math.radians(a)
        p.append(ico(key, (math.cos(ang) * 0.72, math.sin(ang) * 0.72, z), r, subdiv=1))
    for a in range(6):
        ang = math.radians(a * 60)
        d = Vector((math.cos(ang), math.sin(ang), 0))
        p.append(segment("root_dark", d * 0.6 + Vector((0, 0, 0.25)), d * 1.05, 0.09, 0.03, 5))
    return join_save("SM_MotherMold", p, "Enemy_MotherMold.blend")


def build_heart():
    reset()
    p = [ico("heart", (0.42, 0, 2.0), 0.85, (1, 0.9, 1), subdiv=2),             # hai thùy trên
         ico("heart", (-0.42, 0, 2.0), 0.85, (1, 0.9, 1), subdiv=2),
         cone("heart", Vector((0, 0, 0.5)), 0.12, 1.15, 1.45, 10),                 # mũi tim dưới
         cone("heart_dark", Vector((0, 0, 0)), 0.9, 0.3, 0.55, 10),                # gốc
         # động mạch trên đỉnh
         segment("heart_dark", (0.3, 0.1, 2.6), (0.45, 0.2, 3.25), 0.16, 0.12, 8),
         segment("heart_dark", (-0.25, 0.15, 2.6), (-0.5, 0.1, 3.1), 0.14, 0.1, 8),
         ico("orange", (0.0, -0.62, 1.9), 0.22, subdiv=1),                         # nhân phát sáng
         ico("orange", (0.55, -0.55, 1.6), 0.12, subdiv=1),
         ico("orange", (-0.5, -0.6, 2.2), 0.1, subdiv=1)]
    for (x, y, z, r) in [(0.8, -0.3, 2.3, 0.3), (-0.75, -0.2, 1.6, 0.35), (0.2, 0.7, 1.4, 0.4), (-0.3, -0.45, 1.1, 0.25), (0.5, 0.5, 2.5, 0.25)]:
        p.append(ico("mold_purple", (x, y, z), r, subdiv=1))                       # mảng mốc
    for (x, y, z) in [(0.1, -0.7, 2.4), (-0.2, -0.68, 1.5), (0.6, -0.4, 1.2)]:
        p.append(ico("glow_green", (x, y, z), 0.06, subdiv=1))
    for a in range(8):                                                              # rễ lớn tỏa xuống đất
        ang = math.radians(a * 45 + 10)
        d = Vector((math.cos(ang), math.sin(ang), 0))
        knee = d * 1.35 + Vector((0, 0, 0.9))
        p.append(segment("root_dark", d * 0.6 + Vector((0, 0, 1.0)), knee, 0.2, 0.14, 6))
        p.append(segment("root", knee, d * 2.1, 0.14, 0.04, 6))
    return join_save("SM_HeartOfMold", p, "Boss_HeartOfMold.blend")


def build_root_spike():
    reset()
    p = []
    for (x, y, h, r, tilt) in [(0, 0, 1.2, 0.2, (0, 0, 0)), (0.5, 0.2, 0.9, 0.16, (-12, 22, 0)), (-0.45, 0.3, 0.95, 0.16, (-15, -20, 0)),
                               (0.15, -0.5, 0.8, 0.14, (25, 8, 0)), (-0.3, -0.35, 0.7, 0.13, (20, -18, 0)), (0.6, -0.35, 0.6, 0.12, (18, 25, 0))]:
        p.append(cone("root", Vector((x, y, -0.05)), r, 0.0, h, 6, tilt))
    p.append(cone("root_dark", Vector((0, 0, -0.02)), 0.85, 0.6, 0.12, 8))
    return join_save("SM_RootSpike", p, "Prop_RootSpike.blend")


def run3():
    built = [build_root_archer(), build_mother_mold(), build_heart(), build_root_spike()]
    print("Đã dựng:", ", ".join(built))


run3()
