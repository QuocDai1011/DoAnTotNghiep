"""
Mushroom Hollow – ép model về một bảng màu chung (T11).

Chạy trong Blender (Scripting → Open → Run, hoặc qua Blender MCP: exec(open(path).read())).
Không sửa file gốc: KayKit trong Assets/ThirdParty giữ nguyên; bản đã chuyển ghi vào Assets/_Project/Art/Models/.

Các bước:
 1. Nạp từng model trong JOBS (file .blend tự dựng hoặc FBX của KayKit), gộp thành 1 mesh.
 2. Lấy màu của từng mặt: model có texture → lấy màu texture tại tâm UV của mặt;
    model màu phẳng → màu Base Color của material (đổi linear → sRGB).
 3. Gộp các màu gần nhau (khoảng cách < MERGE) thành các ô màu, thêm các màu chủ đề (THEME) cho Tầng 2–3.
 4. Vẽ bảng màu 256×256 (16 × 16 ô, mỗi ô 16 px), sắp theo sắc độ, lưu PNG.
 5. Đặt UV mọi đỉnh của mỗi mặt vào tâm ô màu gần nhất → cả model chỉ dùng 1 material "MH_Palette".
 6. Xuất FBX (trục giống các model trước: forward -Z, up Y) và lưu palette.json + file .blend kiểm tra.
"""
import bpy, bmesh, os, json, colorsys
import numpy as np

ROOT = r"E:\Coding\Unity\DoAnTotNghiep"
ASSETS = ROOT + r"\DoAnTotNghiep_Source\Assets"
OUT_TEX = ASSETS + r"\_Project\Art\Textures\T_MH_Palette.png"
OUT_ENV = ASSETS + r"\_Project\Art\Models\Environment"
OUT_ENEMY = ASSETS + r"\_Project\Art\Models\Enemies"
OUT_JSON = ROOT + r"\art\Palette\palette.json"
OUT_BLEND = ROOT + r"\art\Palette\MH_Palette_Conversion.blend"
FOREST = ASSETS + r"\ThirdParty\KayKit\KayKit_Forest_Nature_Pack_1.0_FREE\Assets\fbx(unity)"
DUNGEON = ASSETS + r"\ThirdParty\KayKit\KayKit_Dungeon_Pack_1.1_FREE\Assets\fbx(unity)"

GRID = 16          # 16 × 16 ô
CELL = 16          # px mỗi ô → 256 × 256
MERGE = 0.045      # khoảng cách sRGB để gộp 2 màu thành 1 ô

# (loại, đường dẫn, tên object trong .blend, thư mục xuất, tên FBX xuất)
JOBS = [
    # Quái tự dựng (Tầng 1) – ghi đè FBX cũ, giữ GUID trong Unity.
    ("blend", ROOT + r"\art\Enemy_SlimeMold.blend", "SM_SlimeMold", OUT_ENEMY, "SM_SlimeMold"),
    ("blend", ROOT + r"\art\Enemy_SporeShooter.blend", "SM_SporeShooter", OUT_ENEMY, "SM_SporeShooter"),
    ("blend", ROOT + r"\art\Enemy_Beetle.blend", "SM_Beetle", OUT_ENEMY, "SM_Beetle"),
    ("blend", ROOT + r"\art\Boss_SlimeKing.blend", "SM_SlimeKing", OUT_ENEMY, "SM_SlimeKing"),
    # Quái + boss Tầng 2 tự dựng (T12, art/tools/mh_models_floor2.py).
    ("blend", ROOT + r"\art\Enemy_Bat.blend", "SM_Bat", OUT_ENEMY, "SM_Bat"),
    ("blend", ROOT + r"\art\Enemy_CrystalMage.blend", "SM_CrystalMage", OUT_ENEMY, "SM_CrystalMage"),
    ("blend", ROOT + r"\art\Enemy_Golem.blend", "SM_Golem", OUT_ENEMY, "SM_Golem"),
    ("blend", ROOT + r"\art\Boss_CrystalSpider.blend", "SM_CrystalSpider", OUT_ENEMY, "SM_CrystalSpider"),
    # Quái + boss + rễ Tầng 3 tự dựng (T13, art/tools/mh_models_floor3.py).
    ("blend", ROOT + r"\art\Enemy_RootArcher.blend", "SM_RootArcher", OUT_ENEMY, "SM_RootArcher"),
    ("blend", ROOT + r"\art\Enemy_MotherMold.blend", "SM_MotherMold", OUT_ENEMY, "SM_MotherMold"),
    ("blend", ROOT + r"\art\Boss_HeartOfMold.blend", "SM_HeartOfMold", OUT_ENEMY, "SM_HeartOfMold"),
    ("blend", ROOT + r"\art\Prop_RootSpike.blend", "SM_RootSpike", OUT_ENV, "SM_F3_RootSpike"),
    # Làng Giọt Sương (T14, art/tools/mh_models_village.py).
    ("blend", ROOT + r"\art\Village_House_Red.blend", "SM_House_Red", OUT_ENV, "SM_V_House_Red"),
    ("blend", ROOT + r"\art\Village_House_Brown.blend", "SM_House_Brown", OUT_ENV, "SM_V_House_Brown"),
    ("blend", ROOT + r"\art\Village_House_Purple.blend", "SM_House_Purple", OUT_ENV, "SM_V_House_Purple"),
    ("blend", ROOT + r"\art\Npc_Elder.blend", "SM_Npc_Elder", OUT_ENV, "SM_V_Npc_Elder"),
    ("blend", ROOT + r"\art\Npc_Blacksmith.blend", "SM_Npc_Blacksmith", OUT_ENV, "SM_V_Npc_Blacksmith"),
    ("blend", ROOT + r"\art\Npc_Apothecary.blend", "SM_Npc_Apothecary", OUT_ENV, "SM_V_Npc_Apothecary"),
    ("blend", ROOT + r"\art\Npc_Snail.blend", "SM_Npc_Snail", OUT_ENV, "SM_V_Npc_Snail"),
    ("blend", ROOT + r"\art\Village_MotherTreeStatue.blend", "SM_MotherTreeStatue", OUT_ENV, "SM_V_MotherTreeStatue"),
    ("blend", ROOT + r"\art\Village_DungeonGate.blend", "SM_DungeonGate", OUT_ENV, "SM_V_DungeonGate"),
    ("blend", ROOT + r"\art\Village_Lantern.blend", "SM_Lantern", OUT_ENV, "SM_V_Lantern"),
    ("blend", ROOT + r"\art\Village_CommStone.blend", "SM_CommStone", OUT_ENV, "SM_V_CommStone"),
    # Pha lê Tầng 2 tự dựng: pha lê nổ (tím/hồng), pha lê trang trí (xanh), mảnh pha lê rơi.
    ("blend", ROOT + r"\art\Prop_CrystalExplosive.blend", "SM_Crystal_Explosive", OUT_ENV, "SM_F2_Crystal_Explosive"),
    ("blend", ROOT + r"\art\Prop_CrystalDecor.blend", "SM_Crystal_Decor", OUT_ENV, "SM_F2_Crystal_Decor"),
    ("blend", ROOT + r"\art\Prop_CrystalShard.blend", "SM_Crystal_Shard", OUT_ENV, "SM_F2_Crystal_Shard"),
    # Tầng 2 – Hang Pha Lê: đá, cột, đổ nát.
    ("fbx", FOREST + r"\Rock_1_A_Color1.fbx", None, OUT_ENV, "SM_F2_Rock_Small_A"),
    ("fbx", FOREST + r"\Rock_1_J_Color1.fbx", None, OUT_ENV, "SM_F2_Rock_Small_B"),
    ("fbx", FOREST + r"\Rock_2_A_Color1.fbx", None, OUT_ENV, "SM_F2_Rock_Pebble"),
    ("fbx", FOREST + r"\Rock_3_A_Color1.fbx", None, OUT_ENV, "SM_F2_Rock_Large_A"),
    ("fbx", FOREST + r"\Rock_3_K_Color1.fbx", None, OUT_ENV, "SM_F2_Rock_Large_B"),
    ("fbx", DUNGEON + r"\pillar.fbx", None, OUT_ENV, "SM_F2_Pillar"),
    ("fbx", DUNGEON + r"\rubble_large.fbx", None, OUT_ENV, "SM_F2_Rubble_Large"),
    ("fbx", DUNGEON + r"\rubble_half.fbx", None, OUT_ENV, "SM_F2_Rubble_Half"),
    # Tầng 3 – Lõi Cây Mẹ: cây trơ cành, cây lớn, bụi, cỏ.
    ("fbx", FOREST + r"\Tree_Bare_1_A_Color1.fbx", None, OUT_ENV, "SM_F3_Tree_Bare_A"),
    ("fbx", FOREST + r"\Tree_Bare_2_A_Color1.fbx", None, OUT_ENV, "SM_F3_Tree_Bare_B"),
    ("fbx", FOREST + r"\Tree_4_A_Color1.fbx", None, OUT_ENV, "SM_F3_Tree_Tall"),
    ("fbx", FOREST + r"\Bush_1_A_Color1.fbx", None, OUT_ENV, "SM_F3_Bush_A"),
    ("fbx", FOREST + r"\Bush_3_A_Color1.fbx", None, OUT_ENV, "SM_F3_Bush_B"),
    ("fbx", FOREST + r"\Grass_2_A_Color1.fbx", None, OUT_ENV, "SM_F3_Grass"),
]

# Màu chủ đề luôn có trong bảng (sRGB), cho đồ tự dựng ở Tầng 2–3: pha lê, rễ phát sáng, mốc.
THEME = {
    "crystal_light": "#C9E8FF", "crystal": "#8FC6F2", "crystal_deep": "#5A79D6", "crystal_violet": "#9B6BE0",
    "glow_green": "#9CF26B", "glow_core": "#E8FF9C", "root_dark": "#3B2A22", "root": "#6B4A35",
    "mold_white": "#EDEBD6", "mold_purple": "#7A4E8C", "danger_red": "#E0453A", "gold": "#F2C14E",
}


def lin_to_srgb(c):
    return [12.92 * x if x <= 0.0031308 else 1.055 * (x ** (1 / 2.4)) - 0.055 for x in c]


def hex_rgb(h):
    h = h.lstrip("#")
    return [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]


_image_cache = {}


def image_pixels(img):
    key = img.name
    if key not in _image_cache:
        w, h = img.size
        buf = np.empty(w * h * 4, dtype=np.float32)
        img.pixels.foreach_get(buf)
        _image_cache[key] = (buf.reshape(h, w, 4), w, h)
    return _image_cache[key]


def material_info(mat):
    """(ảnh texture hoặc None, màu sRGB của material)."""
    if mat is None or not mat.use_nodes:
        c = list(mat.diffuse_color[:3]) if mat else [0.8, 0.8, 0.8]
        return None, lin_to_srgb(c)
    img = None
    base = [0.8, 0.8, 0.8]
    for n in mat.node_tree.nodes:
        if n.type == "TEX_IMAGE" and n.image is not None and n.image.size[0] > 0:
            img = n.image
        if n.type == "BSDF_PRINCIPLED":
            base = list(n.inputs["Base Color"].default_value[:3])
    return img, lin_to_srgb(base)


def load_job(kind, path, obj_name):
    before = set(bpy.data.objects)
    if kind == "fbx":
        bpy.ops.import_scene.fbx(filepath=path)
    else:
        with bpy.data.libraries.load(path, link=False) as (src, dst):
            # lấy mọi object (mắt, gai... là object riêng) rồi gộp lại như lúc xuất FBX
            dst.objects = list(src.objects)
        for o in dst.objects:
            bpy.context.scene.collection.objects.link(o)
    new = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    for o in list(bpy.data.objects):
        if o not in before and o.type != "MESH":
            bpy.data.objects.remove(o)
    if not new:
        raise RuntimeError("Không nạp được " + path)
    main = new[0]
    if len(new) > 1:
        with bpy.context.temp_override(active_object=main, selected_editable_objects=new, selected_objects=new, object=main):
            bpy.ops.object.join()
    with bpy.context.temp_override(active_object=main, selected_editable_objects=[main], selected_objects=[main], object=main):
        bpy.ops.object.convert(target="MESH")  # áp modifier để màu tính trên đúng các mặt được xuất
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return main


def face_colors(obj):
    me = obj.data
    uv = me.uv_layers.active.data if me.uv_layers.active else None
    infos = [material_info(m) for m in me.materials] or [(None, [0.8, 0.8, 0.8])]
    colors = []
    for p in me.polygons:
        img, base = infos[min(p.material_index, len(infos) - 1)]
        if img is not None and uv is not None:
            u = sum(uv[i].uv[0] for i in p.loop_indices) / p.loop_total
            v = sum(uv[i].uv[1] for i in p.loop_indices) / p.loop_total
            px, w, h = image_pixels(img)
            x = min(w - 1, max(0, int((u % 1.0) * w)))
            y = min(h - 1, max(0, int((v % 1.0) * h)))
            colors.append([float(c) for c in px[y, x, :3]])
        else:
            colors.append(base)
    return colors


def build_palette(all_colors, merge):
    clusters = [hex_rgb(h) for h in THEME.values()]
    counts = [10 ** 6] * len(clusters)
    for c in all_colors:
        best, bd = -1, 9.0
        for i, k in enumerate(clusters):
            d = sum((a - b) ** 2 for a, b in zip(c, k)) ** 0.5
            if d < bd:
                best, bd = i, d
        if bd < merge:
            counts[best] += 1
        else:
            clusters.append(list(c))
            counts.append(1)
    if len(clusters) > GRID * GRID:
        return build_palette(all_colors, merge * 1.25)
    # sắp theo sắc độ rồi độ sáng để bảng màu dễ nhìn
    def key(c):
        h, l, s = colorsys.rgb_to_hls(*c)
        return (0 if s < 0.12 else 1, round(h * 12) if s >= 0.12 else 0, l)
    clusters.sort(key=key)
    return clusters, merge


def nearest(c, palette):
    best, bd = 0, 9.0
    for i, k in enumerate(palette):
        d = (c[0] - k[0]) ** 2 + (c[1] - k[1]) ** 2 + (c[2] - k[2]) ** 2
        if d < bd:
            best, bd = i, d
    return best


def cell_uv(i):
    cx, cy = i % GRID, i // GRID
    return ((cx + 0.5) / GRID, 1.0 - (cy + 0.5) / GRID)


def write_palette_image(palette):
    size = GRID * CELL
    img = bpy.data.images.get("MH_Palette") or bpy.data.images.new("MH_Palette", size, size, alpha=False)
    px = np.zeros((size, size, 4), dtype=np.float32)
    px[:, :, 3] = 1.0
    for i, c in enumerate(palette):
        cx, cy = i % GRID, i // GRID
        y0 = size - (cy + 1) * CELL  # hàng 0 ở trên cùng ảnh
        px[y0:y0 + CELL, cx * CELL:(cx + 1) * CELL, :3] = c
    img.colorspace_settings.name = "sRGB"  # đặt TRƯỚC khi ghi điểm ảnh: đổi colorspace sau sẽ làm ảnh bị tạo lại (đen)
    img.pixels.foreach_set(px.ravel())
    img.update()
    os.makedirs(os.path.dirname(OUT_TEX), exist_ok=True)
    img.filepath_raw = OUT_TEX
    img.file_format = "PNG"
    img.save()
    return img


def palette_material(img):
    mat = bpy.data.materials.get("MH_Palette") or bpy.data.materials.new("MH_Palette")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = next((n for n in nt.nodes if n.type == "TEX_IMAGE"), None) or nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    tex.interpolation = "Closest"
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.8
    return mat


def remap(obj, colors, palette, mat):
    me = obj.data
    uv = me.uv_layers.active or me.uv_layers.new(name="UVMap")
    for p, c in zip(me.polygons, colors):
        u, v = cell_uv(nearest(c, palette))
        for li in p.loop_indices:
            uv.data[li].uv = (u, v)
        p.material_index = 0
    me.materials.clear()
    me.materials.append(mat)


def export(obj, folder, name):
    os.makedirs(folder, exist_ok=True)
    obj.name = name
    path = os.path.join(folder, name + ".fbx")
    with bpy.context.temp_override(selected_objects=[obj], active_object=obj):
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                                 axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                                 mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False,
                                 path_mode="STRIP")
    return path


def run():
    bpy.ops.wm.read_homefile(use_empty=True)
    _image_cache.clear()
    loaded = []
    for kind, path, obj_name, folder, out_name in JOBS:
        o = load_job(kind, path, obj_name)
        loaded.append((o, face_colors(o), folder, out_name))
    all_colors = [c for _, cols, _, _ in loaded for c in cols]
    palette, used_merge = build_palette(all_colors, MERGE)
    img = write_palette_image(palette)
    mat = palette_material(img)
    spacing = 0.0
    report = []
    for o, cols, folder, name in loaded:
        remap(o, cols, palette, mat)
        export(o, folder, name)
        o.location.x = spacing
        spacing += max(o.dimensions.x, 1.0) + 0.5
        report.append(name)
    os.makedirs(os.path.dirname(OUT_JSON), exist_ok=True)
    with open(OUT_JSON, "w", encoding="utf-8") as f:
        json.dump({
            "grid": GRID, "cell_px": CELL, "merge_distance": used_merge,
            "colors": ["#%02X%02X%02X" % tuple(int(round(x * 255)) for x in c) for c in palette],
            "theme": THEME, "models": report,
        }, f, ensure_ascii=False, indent=2)
    img.pack()
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    print(f"Bảng màu: {len(palette)} ô (gộp {used_merge:.3f}) · {len(report)} model · {OUT_TEX}")


run()
