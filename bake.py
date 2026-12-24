"""Render all eight Meshy models into individual transparent atlases. Requires numpy, Pillow, numba."""
import base64
import io
import json
import math
import struct
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from numba import njit


ROOT = Path(__file__).resolve().parent
CELL = 208
SCALE = 2  # Downsample for clean edges.
SIZE = CELL * SCALE
YAW = (-28, -14, 0, 14, 28)
PITCH = (0, -10, 10)
COMPONENT = {5120: np.int8, 5121: np.uint8, 5122: np.int16,
             5123: np.uint16, 5125: np.uint32, 5126: np.float32}
SHAPE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


def read_glb(path):
    data = path.read_bytes()
    if data[:4] != b"glTF" or struct.unpack_from("<I", data, 4)[0] != 2:
        raise ValueError("Expected a binary glTF 2.0 (.glb) file")
    offset = 12
    chunks = {}
    while offset + 8 <= len(data):
        length, kind = struct.unpack_from("<II", data, offset)
        offset += 8
        chunks[kind] = data[offset:offset + length]
        offset += length
    return json.loads(chunks[0x4E4F534A]), chunks[0x004E4942]


def accessor(doc, blob, index):
    a = doc["accessors"][index]
    if "bufferView" not in a:
        raise ValueError("Sparse-only accessors are unsupported")
    view = doc["bufferViews"][a["bufferView"]]
    dtype = np.dtype(COMPONENT[a["componentType"]]).newbyteorder("<")
    count, width = a["count"], SHAPE[a["type"]]
    start = view.get("byteOffset", 0) + a.get("byteOffset", 0)
    stride = view.get("byteStride", dtype.itemsize * width)
    arr = np.ndarray((count, width), dtype=dtype, buffer=blob,
                     offset=start, strides=(stride, dtype.itemsize)).copy()
    if a.get("normalized") and np.issubdtype(dtype, np.integer):
        info = np.iinfo(dtype)
        arr = np.maximum(arr.astype(np.float32) / float(info.max), -1.0)
    return arr


def node_matrix(node):
    if "matrix" in node:
        return np.asarray(node["matrix"], np.float64).reshape(4, 4).T
    t = np.asarray(node.get("translation", (0, 0, 0)), np.float64)
    s = np.asarray(node.get("scale", (1, 1, 1)), np.float64)
    x, y, z, w = node.get("rotation", (0, 0, 0, 1))
    r = np.array([
        [1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)],
        [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)],
        [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]
    ], dtype=np.float64)
    m = np.eye(4)
    m[:3, :3] = r * s[None, :]
    m[:3, 3] = t
    return m


def image_bytes(doc, blob, image):
    if "bufferView" in image:
        view = doc["bufferViews"][image["bufferView"]]
        start = view.get("byteOffset", 0)
        return blob[start:start + view["byteLength"]]
    uri = image.get("uri", "")
    if uri.startswith("data:"):
        return base64.b64decode(uri.split(",", 1)[1])
    return (ROOT / uri).read_bytes()


def load_scene(doc, blob):
    textures = []
    for image in doc.get("images", []):
        with Image.open(io.BytesIO(image_bytes(doc, blob, image))) as im:
            textures.append(np.asarray(im.convert("RGBA"), dtype=np.uint8).copy())
    materials = doc.get("materials", [])
    primitives = []
    nodes = doc.get("nodes", [])
    roots = doc["scenes"][doc.get("scene", 0)]["nodes"] if doc.get("scenes") else list(range(len(nodes)))

    def visit(index, parent):
        node = nodes[index]
        matrix = parent @ node_matrix(node)
        if "mesh" in node:
            for primitive in doc["meshes"][node["mesh"]]["primitives"]:
                if primitive.get("mode", 4) != 4 or "POSITION" not in primitive["attributes"]:
                    continue
                attr = primitive["attributes"]
                pos = accessor(doc, blob, attr["POSITION"]).astype(np.float64)
                pos = (np.c_[pos, np.ones(len(pos))] @ matrix.T)[:, :3]
                uv = (accessor(doc, blob, attr["TEXCOORD_0"]).astype(np.float32)
                      if "TEXCOORD_0" in attr else np.zeros((len(pos), 2), np.float32))
                if "indices" in primitive:
                    indices = accessor(doc, blob, primitive["indices"]).reshape(-1).astype(np.int32)
                else:
                    indices = np.arange(len(pos), dtype=np.int32)
                if len(indices) % 3:
                    indices = indices[:len(indices) // 3 * 3]
                material = materials[primitive.get("material", 0)] if materials else {}
                pbr = material.get("pbrMetallicRoughness", {})
                factor = np.asarray(pbr.get("baseColorFactor", (1, 1, 1, 1)), np.float32)
                texref = pbr.get("baseColorTexture")
                tex = None
                if texref is not None:
                    texidx = doc["textures"][texref["index"]]["source"]
                    tex = textures[texidx]
                if tex is None:
                    tex = np.full((1, 1, 4), 255, np.uint8)
                # Weld UV seams for smooth studio lighting.
                faces = indices.reshape(-1, 3)
                _, weld = np.unique(pos.round(6),axis=0,return_inverse=True)
                weld = weld.ravel()
                normals = np.zeros_like(pos)
                a,b,c = pos[faces].transpose(1,0,2)
                cross = np.cross(b-a,c-a)
                for side in faces.T:
                    np.add.at(normals,weld[side],cross)
                normals = normals[weld]
                normals /= np.maximum(1e-12,np.linalg.norm(normals,axis=1,keepdims=True))
                primitives.append((pos, uv, faces, tex, factor, normals))
        for child in node.get("children", []):
            visit(child, matrix)

    for root in roots:
        visit(root, np.eye(4))
    if not primitives:
        raise ValueError("GLB contains no triangle meshes")
    return primitives


@njit(cache=True)
def raster(canvas, depth, verts, uv, tris, texture, factor, normals):
    height, width = canvas.shape[:2]
    th, tw = texture.shape[:2]
    for tri in tris:
        i0, i1, i2 = tri[0], tri[1], tri[2]
        x0, y0, z0 = verts[i0]
        x1, y1, z1 = verts[i1]
        x2, y2, z2 = verts[i2]
        area = (x1-x0)*(y2-y0) - (y1-y0)*(x2-x0)
        if abs(area) < 0.00001:
            continue
        xmin = max(0, int(math.floor(min(x0, x1, x2))))
        xmax = min(width-1, int(math.ceil(max(x0, x1, x2))))
        ymin = max(0, int(math.floor(min(y0, y1, y2))))
        ymax = min(height-1, int(math.ceil(max(y0, y1, y2))))
        for py in range(ymin, ymax+1):
            for px in range(xmin, xmax+1):
                sx, sy = px+0.5, py+0.5
                a = ((x1-sx)*(y2-sy) - (y1-sy)*(x2-sx)) / area
                b = ((x2-sx)*(y0-sy) - (y2-sy)*(x0-sx)) / area
                c = 1.0-a-b
                if a < -0.0001 or b < -0.0001 or c < -0.0001:
                    continue
                z = a*z0 + b*z1 + c*z2
                if z <= depth[py, px]:
                    continue
                u = a*uv[i0, 0] + b*uv[i1, 0] + c*uv[i2, 0]
                v = a*uv[i0, 1] + b*uv[i1, 1] + c*uv[i2, 1]
                tx = int((u % 1.0) * (tw-1) + 0.5)
                ty = int((v % 1.0) * (th-1) + 0.5)
                alpha = int(texture[ty, tx, 3] * factor[3])
                if alpha < 128:
                    continue
                nx = a*normals[i0,0]+b*normals[i1,0]+c*normals[i2,0]
                ny = a*normals[i0,1]+b*normals[i1,1]+c*normals[i2,1]
                nz = a*normals[i0,2]+b*normals[i1,2]+c*normals[i2,2]
                if nz < 0:
                    nx,ny,nz = -nx,-ny,-nz
                light = max(0.,-.35*nx+.58*ny+.73*nz)
                shade = .71+.37*light
                gloss = 13*max(0.,-.22*nx+.36*ny+.905*nz)**24
                depth[py, px] = z
                for channel in range(3):
                    value = texture[ty, tx, channel] * factor[channel] * shade + gloss
                    canvas[py, px, channel] = min(255, int(value))
                canvas[py, px, 3] = 255


def add_eye_catchlights(image):
    """Find the two dark eye islands in the rendered face and paint tiny glints."""
    pixels = np.asarray(image)
    alpha = pixels[:, :, 3]
    occupied = np.argwhere(alpha > 200)
    if len(occupied) == 0:
        return image
    top, left = occupied.min(axis=0)
    bottom, right = occupied.max(axis=0)
    face_top = int(top + (bottom-top)*0.39)
    face_bottom = int(top + (bottom-top)*0.59)
    dark = ((pixels[:, :, 0] < 120) & (pixels[:, :, 1] < 100) &
            (pixels[:, :, 2] < 95) & (alpha > 220))
    dark[:face_top] = False
    dark[face_bottom+1:] = False
    visited = np.zeros(dark.shape, dtype=bool)
    candidates = []
    for yy, xx in np.argwhere(dark):
        if visited[yy, xx]:
            continue
        stack = [(int(yy), int(xx))]
        visited[yy, xx] = True
        points = []
        while stack:
            y, x = stack.pop()
            points.append((y, x))
            for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                ny, nx = y+dy, x+dx
                if 0 <= ny < CELL and 0 <= nx < CELL and dark[ny, nx] and not visited[ny, nx]:
                    visited[ny, nx] = True
                    stack.append((ny, nx))
        if 20 <= len(points) <= 400:
            ys, xs = zip(*points)
            x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
            if x1-x0 >= 4 and y1-y0 >= 5:
                candidates.append((len(points), x0, x1, y0, y1))
    candidates.sort(reverse=True)
    eyes = []
    for item in candidates:
        cx = (item[1]+item[2])/2
        if all(abs(cx-(eye[1]+eye[2])/2) > 15 for eye in eyes):
            eyes.append(item)
        if len(eyes) == 2:
            break
    if not eyes:
        return image
    draw = ImageDraw.Draw(image)
    for _, x0, x1, y0, y1 in eyes:
        ew, eh = x1-x0+1, y1-y0+1
        cx = x0 + ew*0.38
        cy = y0 + eh*0.31
        r = max(1.5, min(2.8, ew*0.18))
        draw.ellipse((cx-r, cy-r, cx+r, cy+r), fill=(255, 255, 247, 245))
        draw.ellipse((cx+r*1.7, cy+r*1.8, cx+r*2.2, cy+r*2.3), fill=(247, 219, 199, 190))
    return image


def render(primitives, yaw, pitch, center, scale, pet):
    y, p = math.radians(yaw), math.radians(pitch)
    ry = np.array([[math.cos(y), 0, math.sin(y)], [0, 1, 0],
                   [-math.sin(y), 0, math.cos(y)]])
    rx = np.array([[1, 0, 0], [0, math.cos(p), -math.sin(p)],
                   [0, math.sin(p), math.cos(p)]])
    rotation = rx @ ry
    frame = np.zeros((SIZE, SIZE, 4), np.uint8)
    depth = np.full((SIZE, SIZE), -np.inf, np.float32)
    for pos, uv, triangles, tex, factor, normals in primitives:
        points = (pos - center) @ rotation.T
        screen = np.empty((len(points), 3), np.float32)
        screen[:, 0] = SIZE/2 + points[:, 0]*scale
        screen[:, 1] = SIZE/2 - points[:, 1]*scale
        screen[:, 2] = points[:, 2]*scale
        raster(frame, depth, screen, uv, triangles, tex, factor, normals @ rotation.T)
    image = Image.fromarray(frame, "RGBA").resize((CELL, CELL), Image.Resampling.LANCZOS)
    return add_eye_catchlights(image) if pet == 3 else image


def bake(pet):
    path = ROOT / ("Pippin.glb" if pet == 3 else f"models/pet{pet}.glb")
    doc, blob = read_glb(path)
    primitives = load_scene(doc, blob)
    vertices = np.concatenate([p[0] for p in primitives])
    center = (vertices.min(axis=0)+vertices.max(axis=0))/2
    x,y,z = (vertices-center).T
    radius = 0
    for angle in np.radians(YAW):
        radius = max(radius, np.max(abs(x*np.cos(angle) + z*np.sin(angle))))
        depth = -x*np.sin(angle) + z*np.cos(angle)
        for tilt in np.radians(PITCH):
            radius = max(radius, np.max(abs(y*np.cos(tilt)-depth*np.sin(tilt))))
    scale = SIZE*.467/radius
    atlas = Image.new("RGBA", (CELL*5,CELL*3))
    for row, pitch in enumerate(PITCH):
        for col, yaw in enumerate(YAW):
            frame = render(primitives,yaw,pitch,center,scale,pet)
            assert frame.getbbox(), (pet,yaw,pitch)
            atlas.paste(frame,(col*CELL,row*CELL))
    atlas.save(ROOT / f"frames/pet{pet}.png")
    print("Rendered",pet,flush=True)


if __name__ == "__main__":
    import sys
    (ROOT/"frames").mkdir(exist_ok=True)
    for i in (map(int,sys.argv[1:]) if sys.argv[1:] else range(8)):
        bake(i)
    icons = Image.new("RGBA",(1280,160))
    for i in range(8):
        with Image.open(ROOT/f"frames/pet{i}.png") as atlas:
            icon = atlas.crop((2*CELL,0,3*CELL,CELL))
            icons.paste(icon.resize((160,160),Image.Resampling.LANCZOS),(160*i,0))
    icons.save(ROOT/"frames/icons.png")
