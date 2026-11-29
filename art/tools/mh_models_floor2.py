"""
Mushroom Hollow – dựng model low-poly cho Tầng 2 (Hang Pha Lê), T12.

Chạy trong Blender (Scripting → Run, hoặc Blender MCP: exec(open(path, encoding="utf-8").read())).
Mỗi model: một object duy nhất (đã gộp), gốc tọa độ ở mặt đất, mặt trước hướng -Y, màu phẳng theo bảng màu chung
(docs/Bảng màu chung.md). Lưu file .blend vào art/. Sau đó chạy art/tools/mh_palette.py để ép về palette và xuất FBX.
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

ART = r"E:\Coding\Unity\DoAnTotNghiep\art"

C = {
    "crystal_light": "#C9E8FF", "crystal": "#8FC6F2", "crystal_deep": "#5A79D6", "crystal_violet": "#9B6BE0",
    "glow_core": "#E8FF9C", "root_dark": "#3B2A22", "root": "#6B4A35", "mold_white": "#EDEBD6",
    "mold_purple": "#7A4E8C", "danger_red": "#E0453A", "pink": "#E76C89", "gold": "#F2C14E",
    "stone_dark": "#3F3F45", "stone": "#636B70", "stone_light": "#828C91",
    "bat_fur": "#4A3556", "spider_body": "#3B2F4A",
}


def srgb_to_lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def mat(key):
    name = "M_" + key
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        h = C[key].lstrip("#")
        rgb = [srgb_to_lin(int(h[i:i + 2], 16) / 255.0) for i in (0, 2, 4)]
        bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.7
        m.diffuse_color = (*rgb, 1.0)
    return m


def _finish(obj, key):
    obj.data.materials.append(mat(key))
    for p in obj.data.polygons:
        p.use_smooth = False
    return obj


def _new_obj(name, bm):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def ico(key, center, radius, scale=(1, 1, 1), subdiv=1, rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius)
    m = Matrix.Translation(center) @ Matrix.LocRotScale(None, _euler(rot), Vector(scale))
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
    return _finish(_new_obj("part", bm), key)


def box(key, center, size, rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    m = Matrix.Translation(center) @ Matrix.LocRotScale(None, _euler(rot), Vector(size))
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
    return _finish(_new_obj("part", bm), key)


def cone(key, base, r1, r2, depth, verts=8, rot=(0, 0, 0)):
    """Hình nón / trụ cụt, đáy tại `base`, trục +Z (sau khi xoay `rot`)."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=verts, radius1=r1, radius2=r2, depth=depth)
    bmesh.ops.translate(bm, vec=Vector((0, 0, depth / 2)), verts=bm.verts)
    m = Matrix.Translation(base) @ _euler(rot).to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
    return _finish(_new_obj("part", bm), key)


def segment(key, p0, p1, r0, r1=None, verts=6):
    """Trụ nối hai điểm (chân nhện, tay)."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    rot = d.to_track_quat("Z", "Y").to_euler()
    return cone(key, p0, r0, r1 if r1 is not None else r0, d.length, verts, (math.degrees(rot.x), math.degrees(rot.y), math.degrees(rot.z)))


def crystal(key, base, radius, height, tip, tilt=(0, 0, 0), tip_key=None):
    """Tinh thể lục giác: thân trụ 6 cạnh + chóp nhọn."""
    body = cone(key, Vector((0, 0, 0)), radius, radius * 0.92, height, 6)
    top = cone(tip_key or key, Vector((0, 0, height)), radius * 0.92, 0.0, tip, 6)
    m = Matrix.Translation(base) @ _euler(tilt).to_matrix().to_4x4()
    for o in (body, top):
        o.data.transform(m)
    return [body, top]


def wing(key, side):
    s = 1 if side > 0 else -1
    pts = [(0.14 * s, 0.02, 0.06), (0.42 * s, -0.02, 0.22), (0.78 * s, 0.06, 0.16),
           (0.66 * s, 0.16, -0.04), (0.46 * s, 0.12, 0.02), (0.30 * s, 0.16, -0.08)]
    bm = bmesh.new()
    front = [bm.verts.new(p) for p in pts]
    back = [bm.verts.new((x, y, z - 0.012)) for (x, y, z) in pts]  # mặt sau tách riêng (cánh mỏng nhìn được cả hai phía)
    for a, b, c in [(0, 1, 5), (1, 4, 5), (1, 2, 4), (2, 3, 4)]:
        bm.faces.new((front[a], front[b], front[c]))
        bm.faces.new((back[c], back[b], back[a]))
    return _finish(_new_obj("part", bm), key)


def _euler(deg):
    from mathutils import Euler
    return Euler(tuple(math.radians(a) for a in deg), "XYZ")


def flat(parts):
    out = []
    for p in parts:
        out.extend(p if isinstance(p, list) else [p])
    return out


def join_save(name, parts, blend):
    parts = flat(parts)
    main = parts[0]
    with bpy.context.temp_override(active_object=main, selected_editable_objects=parts, selected_objects=parts, object=main):
        bpy.ops.object.join()
    main.name = name
    main.data.name = name
    # Lệnh join đã tự gộp các vật liệu trùng (mat() dùng lại vật liệu theo tên); không xóa slot vì
    # materials.clear() đưa mọi mặt về vật liệu số 0.
    bm = bmesh.new()
    bm.from_mesh(main.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
    bm.to_mesh(main.data)
    bm.free()
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ART, blend))
    return main.name


def reset():
    bpy.ops.wm.read_homefile(use_empty=True)


# =============================== Model ===============================

def build_bat():
    reset()
    p = [ico("bat_fur", (0, 0, 0), 0.22, (1.0, 1.1, 0.95)),
         ico("bat_fur", (0, -0.22, 0.08), 0.15),
         cone("bat_fur", Vector((0.08, -0.24, 0.17)), 0.06, 0.0, 0.17, 5, (8, 18, 0)),
         cone("bat_fur", Vector((-0.08, -0.24, 0.17)), 0.06, 0.0, 0.17, 5, (8, -18, 0)),
         ico("danger_red", (0.06, -0.35, 0.11), 0.035, subdiv=1),
         ico("danger_red", (-0.06, -0.35, 0.11), 0.035, subdiv=1),
         cone("mold_white", Vector((0.035, -0.34, 0.0)), 0.018, 0.0, 0.06, 4, (180, 0, 0)),
         cone("mold_white", Vector((-0.035, -0.34, 0.0)), 0.018, 0.0, 0.06, 4, (180, 0, 0)),
         wing("mold_purple", 1), wing("mold_purple", -1),
         segment("bat_fur", (0.08, 0.1, -0.15), (0.1, 0.14, -0.3), 0.025),
         segment("bat_fur", (-0.08, 0.1, -0.15), (-0.1, 0.14, -0.3), 0.025)]
    return join_save("SM_Bat", p, "Enemy_Bat.blend")


def build_crystal_mage():
    reset()
    p = [cone("crystal_deep", Vector((0, 0, 0)), 0.42, 0.2, 0.85, 8),          # áo choàng
         cone("crystal_deep", Vector((0, 0, 0.85)), 0.2, 0.15, 0.12, 8),
         ico("mold_white", (0, -0.02, 1.07), 0.17),                              # mặt
         ico("crystal_light", (0.06, -0.17, 1.09), 0.028, subdiv=1),
         ico("crystal_light", (-0.06, -0.17, 1.09), 0.028, subdiv=1),
         cone("crystal", Vector((0, 0, 1.15)), 0.32, 0.12, 0.16, 8),             # mũ nấm pha lê
         crystal("crystal_violet", Vector((0, 0, 1.28)), 0.08, 0.18, 0.16),
         crystal("crystal_light", Vector((0.14, 0.05, 1.24)), 0.05, 0.1, 0.1, (0, 25, 0)),
         crystal("crystal_light", Vector((-0.14, 0.05, 1.24)), 0.05, 0.1, 0.1, (0, -25, 0)),
         ico("mold_white", (0.3, -0.12, 0.62), 0.07),                            # tay
         ico("mold_white", (-0.28, -0.1, 0.6), 0.07),
         segment("root", (0.36, -0.14, 0.05), (0.36, -0.14, 1.32), 0.03),        # gậy
         ico("crystal", (0.36, -0.14, 1.42), 0.12, (1, 1, 1.4), subdiv=0),
         crystal("crystal_light", Vector((-0.45, 0.1, 0.9)), 0.05, 0.12, 0.08, (15, -20, 0)),  # mảnh bay quanh
         crystal("crystal_violet", Vector((0.45, 0.2, 1.0)), 0.04, 0.1, 0.07, (-10, 20, 0))]
    return join_save("SM_CrystalMage", p, "Enemy_CrystalMage.blend")


def build_golem():
    reset()
    p = [box("stone", (0.27, 0.02, 0.27), (0.34, 0.36, 0.54)),                   # chân
         box("stone", (-0.27, 0.02, 0.27), (0.34, 0.36, 0.54)),
         box("stone_light", (0, 0.05, 0.9), (1.0, 0.72, 0.78), (0, 0, 0)),       # thân
         box("stone", (0, 0.02, 1.33), (0.7, 0.55, 0.18)),
         box("stone_light", (0, -0.18, 1.5), (0.42, 0.4, 0.36)),                 # đầu
         box("crystal_light", (0.1, -0.385, 1.53), (0.09, 0.03, 0.07)),
         box("crystal_light", (-0.1, -0.385, 1.53), (0.09, 0.03, 0.07)),
         box("stone", (0.72, -0.04, 0.88), (0.36, 0.38, 0.62), (0, 8, 0)),       # tay
         box("stone", (-0.72, -0.04, 0.88), (0.36, 0.38, 0.62), (0, -8, 0)),
         box("stone_dark", (0.76, -0.1, 0.38), (0.46, 0.48, 0.42)),              # nắm đấm
         box("stone_dark", (-0.76, -0.1, 0.38), (0.46, 0.48, 0.42)),
         crystal("crystal", Vector((0.3, 0.3, 1.25)), 0.12, 0.3, 0.2, (-25, 15, 0)),
         crystal("crystal_violet", Vector((-0.25, 0.32, 1.25)), 0.1, 0.24, 0.16, (-30, -20, 0)),
         crystal("crystal_light", Vector((0.0, 0.38, 1.1)), 0.09, 0.2, 0.14, (-45, 0, 0)),
         crystal("crystal", Vector((0.72, 0.05, 1.18)), 0.07, 0.16, 0.12, (0, 30, 0)),
         crystal("crystal_violet", Vector((-0.72, 0.05, 1.18)), 0.07, 0.16, 0.12, (0, -30, 0))]
    return join_save("SM_Golem", p, "Enemy_Golem.blend")


def build_spider():
    reset()
    p = [ico("spider_body", (0, -0.4, 0.8), 0.55, (1.0, 1.1, 0.7)),             # đầu ngực
         ico("crystal_deep", (0, 0.75, 1.0), 0.8, (1.0, 1.15, 0.82)),            # bụng
         ico("spider_body", (0, 0.15, 0.85), 0.32)]
    for (x, y, z, r) in [(0.13, -0.95, 0.95, 0.07), (-0.13, -0.95, 0.95, 0.07), (0.26, -0.88, 0.98, 0.05),
                         (-0.26, -0.88, 0.98, 0.05), (0.07, -0.92, 1.08, 0.045), (-0.07, -0.92, 1.08, 0.045)]:
        p.append(ico("danger_red", (x, y, z), r, subdiv=1))
    p.append(cone("crystal_light", Vector((0.12, -0.92, 0.72)), 0.06, 0.0, 0.28, 5, (200, 0, 0)))  # răng nanh
    p.append(cone("crystal_light", Vector((-0.12, -0.92, 0.72)), 0.06, 0.0, 0.28, 5, (200, 0, 0)))
    crystals = [((0, 0.7, 1.6), 0.2, 0.55, 0.35, (0, 0, 0), "crystal_light"),
                ((0.35, 0.55, 1.45), 0.14, 0.4, 0.25, (0, 28, 0), "crystal"),
                ((-0.35, 0.55, 1.45), 0.14, 0.4, 0.25, (0, -28, 0), "crystal"),
                ((0.2, 1.1, 1.4), 0.12, 0.35, 0.2, (-30, 20, 0), "crystal_violet"),
                ((-0.2, 1.1, 1.4), 0.12, 0.35, 0.2, (-30, -20, 0), "crystal_violet"),
                ((0, 1.35, 1.1), 0.1, 0.28, 0.18, (-60, 0, 0), "crystal")]
    for base, r, h, t, tilt, key in crystals:
        p.append(crystal(key, Vector(base), r, h, t, tilt))
    # 8 chân: mỗi chân 2 đoạn (hông → gối cao → bàn chân)
    for s in (1, -1):
        for i, yy in enumerate((-0.75, -0.4, -0.05, 0.3)):
            spread = (-0.55, -0.2, 0.2, 0.55)[i]
            hip = Vector((0.38 * s, yy, 0.8))
            knee = Vector((1.25 * s, yy + spread * 1.1, 1.45))
            foot = Vector((1.9 * s, yy + spread * 2.0, 0.0))
            p.append(segment("spider_body", hip, knee, 0.09, 0.07))
            p.append(segment("crystal_deep", knee, foot, 0.07, 0.02))
            p.append(ico("crystal", tuple(knee), 0.09, subdiv=0))
    return join_save("SM_CrystalSpider", p, "Boss_CrystalSpider.blend")


def build_crystal_explosive():
    reset()
    p = [ico("stone_dark", (0, 0, 0.08), 0.42, (1.0, 1.0, 0.35), subdiv=1),
         crystal("crystal_violet", Vector((0, 0, 0.05)), 0.2, 0.65, 0.3),
         crystal("pink", Vector((0.2, 0.08, 0.05)), 0.13, 0.4, 0.2, (0, 28, 10)),
         crystal("crystal_violet", Vector((-0.18, 0.1, 0.05)), 0.12, 0.38, 0.18, (10, -30, 0)),
         crystal("pink", Vector((0.02, -0.2, 0.05)), 0.11, 0.32, 0.16, (-30, 0, 0)),
         crystal("crystal_light", Vector((-0.05, 0.22, 0.05)), 0.08, 0.25, 0.12, (30, 0, 0)),
         ico("danger_red", (0, -0.12, 0.35), 0.07, subdiv=1)]                    # lõi đỏ dễ thấy: "đánh vào sẽ nổ"
    return join_save("SM_Crystal_Explosive", p, "Prop_CrystalExplosive.blend")


def build_crystal_decor():
    reset()
    p = [ico("stone", (0, 0, 0.1), 0.6, (1.2, 1.0, 0.35), subdiv=1),
         crystal("crystal", Vector((0, 0, 0.05)), 0.24, 1.0, 0.4),
         crystal("crystal_light", Vector((0.32, 0.1, 0.05)), 0.16, 0.6, 0.25, (0, 30, 15)),
         crystal("crystal_deep", Vector((-0.3, 0.12, 0.05)), 0.18, 0.7, 0.28, (8, -25, 0)),
         crystal("crystal", Vector((0.05, -0.32, 0.05)), 0.13, 0.45, 0.2, (-32, 0, 0)),
         crystal("crystal_light", Vector((-0.1, 0.35, 0.05)), 0.12, 0.4, 0.18, (35, -10, 0))]
    return join_save("SM_Crystal_Decor", p, "Prop_CrystalDecor.blend")


def build_crystal_shard():
    reset()
    # Mũi nhọn hướng xuống, đỉnh mũi ở gốc tọa độ (rơi từ trần cắm xuống đất).
    p = [cone("crystal_light", Vector((0, 0, 0)), 0.0, 0.26, 0.35, 6),
         cone("crystal", Vector((0, 0, 0.35)), 0.26, 0.24, 0.9, 6),
         cone("crystal_light", Vector((0, 0, 1.25)), 0.24, 0.0, 0.25, 6)]
    return join_save("SM_Crystal_Shard", p, "Prop_CrystalShard.blend")


def run():
    built = [build_bat(), build_crystal_mage(), build_golem(), build_spider(),
             build_crystal_explosive(), build_crystal_decor(), build_crystal_shard()]
    print("Đã dựng:", ", ".join(built))


if not globals().get("MH_NO_RUN"):  # mh_models_floor3.py nạp file này để dùng lại các hàm dựng hình
    run()
