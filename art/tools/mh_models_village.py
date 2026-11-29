"""
Mushroom Hollow – dựng model low-poly cho Làng Giọt Sương (T14): 3 nhà mũ nấm, 4 NPC tộc nấm, tượng Cây Mẹ, cổng hầm ngục, đèn.
Dùng lại hàm dựng hình của mh_models_floor2.py. Chạy trong Blender rồi chạy mh_palette.py để ép về bảng màu và xuất FBX.
"""
import math
from mathutils import Vector

MH_NO_RUN = True
exec(open(r"E:\Coding\Unity\DoAnTotNghiep\art\tools\mh_models_floor2.py", encoding="utf-8").read())

C.update({
    "cap_red": "#E0453A", "cap_brown": "#6B4A35", "cream": "#E1C489", "leaf_dark": "#2E873A", "leaf": "#5CA63C",
    "gold_glow": "#F9DA6C", "orange": "#DE7234", "glow_green": "#9CF26B", "pink": "#E76C89",
})


def spots(key, center, radius, n, z_min=0.25, seed=1, zscale=0.6):
    """Chấm trắng trên mũ nấm (rải đều theo góc, nằm trên bề mặt bán cầu)."""
    out = []
    for i in range(n):
        a = math.radians(i * 360 / n + seed * 23)
        el = math.radians(25 + (i * 37 + seed * 11) % 40)
        d = Vector((math.cos(a) * math.cos(el), math.sin(a) * math.cos(el), math.sin(el) * zscale))  # mũ bị ép dẹt
        out.append(ico(key, tuple(Vector(center) + d * radius), radius * 0.13, (1, 1, 0.5), subdiv=1))
    return out


def house(name, blend, cap_key, stem_key, cap_r, stem_r, stem_h, spot_key=None):
    reset()
    p = [cone(stem_key, Vector((0, 0, 0)), stem_r * 1.1, stem_r, stem_h, 10),                  # thân nhà
         ico(cap_key, (0, 0, stem_h), cap_r, (1, 1, 0.62), subdiv=2),                          # mũ nấm
         cone(stem_key, Vector((0, 0, stem_h - 0.15)), cap_r * 0.95, cap_r * 0.95, 0.12, 14),  # vành dưới mũ
         box("root_dark", (0, -stem_r * 0.98, 0.55), (0.7, 0.12, 1.1)),                        # cửa
         ico("gold_glow", (0, -stem_r * 1.04, 0.62), 0.06, subdiv=1),                          # tay nắm
         box("gold_glow", (stem_r * 0.7, -stem_r * 0.72, stem_h * 0.62), (0.32, 0.1, 0.32), (0, 0, 45)),   # cửa sổ sáng
         box("gold_glow", (-stem_r * 0.7, -stem_r * 0.72, stem_h * 0.62), (0.32, 0.1, 0.32), (0, 0, -45)),
         cone("root", Vector((0, -stem_r - 0.4, 0)), 0.55, 0.5, 0.08, 8)]                      # bậc đá
    if spot_key:
        p += spots(spot_key, (0, 0, stem_h), cap_r * 0.98, 7, zscale=0.62)
    return join_save(name, p, blend)


def mushroom_folk(name, blend, cap_key, body_key, cap_r, height, extras):
    reset()
    p = [cone(body_key, Vector((0, 0, 0)), 0.28, 0.2, height * 0.6, 8),                       # thân
         ico("cream", (0, -0.02, height * 0.66), 0.2),                                          # mặt
         ico("root_dark", (0.07, -0.19, height * 0.68), 0.03, subdiv=1),                        # mắt
         ico("root_dark", (-0.07, -0.19, height * 0.68), 0.03, subdiv=1),
         ico(cap_key, (0, 0, height * 0.78), cap_r, (1, 1, 0.55), subdiv=2),                   # mũ
         ico("cream", (0.26, -0.05, height * 0.38), 0.07),                                      # tay
         ico("cream", (-0.26, -0.05, height * 0.38), 0.07)]
    p += extras(height)
    return join_save(name, p, blend)


def build_all():
    names = [
        house("SM_House_Red", "Village_House_Red.blend", "cap_red", "mold_white", 2.2, 1.3, 2.4, spot_key="mold_white"),
        house("SM_House_Brown", "Village_House_Brown.blend", "cap_brown", "cream", 1.9, 1.15, 2.1, spot_key="cream"),
        house("SM_House_Purple", "Village_House_Purple.blend", "mold_purple", "mold_white", 2.0, 1.2, 2.7, spot_key="pink"),
        mushroom_folk("SM_Npc_Elder", "Npc_Elder.blend", "leaf_dark", "leaf", 0.48, 1.35, lambda h: [
            ico("leaf", (0, 0.05, h * 0.5), 0.33, (1.1, 1.0, 0.45), subdiv=1),                # khăn rêu
            segment("root", (0.34, -0.12, 0.0), (0.34, -0.12, h * 0.85), 0.03),                # gậy
            ico("glow_green", (0.34, -0.12, h * 0.88), 0.07, subdiv=1),
            ico("mold_white", (0, -0.2, h * 0.58), 0.12, (1, 0.6, 1.2), subdiv=1)] + spots("leaf", (0, 0, h * 0.78), 0.47, 5, seed=3, zscale=0.55)),
        mushroom_folk("SM_Npc_Blacksmith", "Npc_Blacksmith.blend", "cap_brown", "cream", 0.55, 1.45, lambda h: [
            box("root_dark", (0, -0.17, h * 0.33), (0.38, 0.06, 0.5)),                         # tạp dề
            segment("root", (0.3, -0.1, h * 0.35), (0.45, -0.15, h * 0.75), 0.03),             # cán búa
            box("stone_dark", (0.47, -0.16, h * 0.8), (0.22, 0.14, 0.14)),                     # đầu búa
            box("stone", (-0.55, 0.1, 0.3), (0.5, 0.35, 0.6))]                                 # đe
            + spots("cream", (0, 0, h * 0.78), 0.54, 4, seed=5, zscale=0.55)),
        mushroom_folk("SM_Npc_Apothecary", "Npc_Apothecary.blend", "pink", "mold_purple", 0.5, 1.4, lambda h: [
            segment("root", (-0.28, -0.1, h * 0.4), (-0.32, -0.25, h * 0.62), 0.02),
            ico("gold_glow", (-0.32, -0.28, h * 0.55), 0.09, subdiv=1),                        # đèn đom đóm
            box("root", (0.42, 0.05, 0.25), (0.35, 0.3, 0.5)),                                 # tủ thuốc nhỏ
            ico("glow_green", (0.42, -0.12, 0.55), 0.06, subdiv=1),
            ico("pink", (0.32, -0.12, 0.55), 0.06, subdiv=1)] + spots("gold_glow", (0, 0, h * 0.78), 0.49, 6, seed=7, zscale=0.55)),
    ]
    # Chú Ốc Sên Ghi Chép
    reset()
    snail = [cone("cream", Vector((0, 0.1, 0)), 0.28, 0.22, 0.2, 8, (90, 0, 0)),             # thân trườn dài theo Y
             cone("cream", Vector((0, -0.1, 0.12)), 0.2, 0.17, 0.55, 8),                        # cổ
             ico("cream", (0, -0.1, 0.72), 0.19),                                               # đầu
             segment("cream", (0.07, -0.12, 0.85), (0.12, -0.18, 1.12), 0.025),                 # râu mắt
             segment("cream", (-0.07, -0.12, 0.85), (-0.12, -0.18, 1.12), 0.025),
             ico("root_dark", (0.12, -0.19, 1.14), 0.045, subdiv=1),
             ico("root_dark", (-0.12, -0.19, 1.14), 0.045, subdiv=1),
             ico("orange", (0, 0.25, 0.55), 0.42, (0.75, 1, 1), subdiv=2),                      # vỏ
             ico("cap_brown", (0, 0.25, 0.55), 0.3, (0.8, 1.05, 1.05), subdiv=1),
             ico("gold", (0, 0.25, 0.55), 0.15, (0.85, 1.1, 1.1), subdiv=1),
             box("mold_white", (0.2, -0.3, 0.45), (0.22, 0.04, 0.28), (10, 0, 20)),             # sổ ghi chép
             box("cap_red", (0.2, -0.28, 0.45), (0.23, 0.02, 0.29), (10, 0, 20))]
    names.append(join_save("SM_Npc_Snail", snail, "Npc_Snail.blend"))
    # Tượng Cây Mẹ
    reset()
    statue = [cone("stone", Vector((0, 0, 0)), 1.3, 1.1, 0.5, 8), cone("stone_light", Vector((0, 0, 0.5)), 1.0, 0.9, 0.3, 8),
              cone("stone_light", Vector((0, 0, 0.8)), 0.35, 0.28, 2.0, 8),
              ico("stone_light", (0, 0, 2.9), 1.15, (1, 1, 0.55), subdiv=2),
              ico("glow_green", (0, -0.36, 1.6), 0.16, subdiv=1)]
    for a in range(6):
        ang = math.radians(a * 60)
        d = Vector((math.cos(ang), math.sin(ang), 0))
        statue.append(segment("stone", d * 0.3 + Vector((0, 0, 1.0)), d * 1.0 + Vector((0, 0, 0.8)), 0.1, 0.05, 5))
    statue += spots("glow_green", (0, 0, 2.9), 1.12, 6, seed=2, zscale=0.55)
    names.append(join_save("SM_MotherTreeStatue", statue, "Village_MotherTreeStatue.blend"))
    # Cổng hầm ngục: vòm rễ + mặt cổng phát sáng
    reset()
    gate = [segment("root_dark", (1.3, 0, 0), (1.1, 0, 2.6), 0.32, 0.25, 7), segment("root_dark", (-1.3, 0, 0), (-1.1, 0, 2.6), 0.32, 0.25, 7),
            segment("root", (1.15, 0, 2.5), (0, 0, 3.2), 0.26, 0.22, 7), segment("root", (-1.15, 0, 2.5), (0, 0, 3.2), 0.26, 0.22, 7),
            box("mold_purple", (0, 0.05, 1.45), (2.0, 0.08, 2.7)),
            ico("glow_green", (0, -0.05, 3.15), 0.22, subdiv=1),
            cone("stone", Vector((0, 0, 0)), 1.9, 1.8, 0.15, 10)]
    for s in (1, -1):
        gate.append(segment("root_dark", (s * 1.3, 0, 0.3), (s * 1.9, 0.3, 0), 0.15, 0.05, 5))
    names.append(join_save("SM_DungeonGate", gate, "Village_DungeonGate.blend"))
    # Đèn đom đóm
    reset()
    lamp = [segment("root", (0, 0, 0), (0, 0, 1.7), 0.06, 0.05, 6), segment("root", (0, 0, 1.65), (0.35, 0, 1.75), 0.04),
            ico("gold_glow", (0.38, 0, 1.55), 0.13, (1, 1, 1.3), subdiv=1), cone("cap_brown", Vector((0.38, 0, 1.68)), 0.16, 0.02, 0.12, 6)]
    names.append(join_save("SM_Lantern", lamp, "Village_Lantern.blend"))
    names.append(build_comm_stone())
    print("Đã dựng:", ", ".join(names))


def build_comm_stone():
    """Đá Liên Lạc (T16): phiến đá dựng đứng khắc rune phát sáng, pha lê trên đỉnh – tạo/vào phòng co-op."""
    reset()
    p = [cone("stone_dark", Vector((0, 0, 0)), 1.0, 0.9, 0.18, 8),                              # bệ
         cone("stone", Vector((0, 0, 0.18)), 0.75, 0.68, 0.14, 8),
         box("stone", (0, 0, 1.15), (0.85, 0.4, 1.9), (0, 4, 0)),                                # phiến đá
         box("stone_light", (0, 0, 2.15), (0.7, 0.34, 0.22), (0, 4, 0)),                         # mũ phiến
         crystal("crystal", Vector((0.03, 0, 2.24)), 0.16, 0.38, 0.22, tip_key="crystal_light"),
         crystal("crystal_light", Vector((0.2, 0.05, 2.24)), 0.07, 0.16, 0.1, (0, 25, 0)),
         crystal("crystal_light", Vector((-0.16, -0.04, 2.24)), 0.07, 0.14, 0.1, (0, -25, 0))]
    for i, z in enumerate((0.7, 1.05, 1.4, 1.75)):                                               # rune phát sáng mặt trước
        w = 0.42 if i % 2 == 0 else 0.26
        p.append(box("crystal_light", (0.02 * i - 0.03, -0.205, z), (w, 0.02, 0.07)))
    p.append(ico("crystal_light", (0, -0.205, 1.22), 0.06, (1, 0.3, 1), subdiv=1))
    p += [ico("leaf", (0.38, -0.1, 0.42), 0.16, (1, 0.6, 0.7), subdiv=1),                       # rêu
          ico("leaf_dark", (-0.4, 0.12, 0.38), 0.18, (0.6, 1, 0.6), subdiv=1),
          ico("leaf", (-0.3, 0.16, 2.08), 0.12, (1, 0.8, 0.5), subdiv=1)]
    return join_save("SM_CommStone", p, "Village_CommStone.blend")


build_all()
