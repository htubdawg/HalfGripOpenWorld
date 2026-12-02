#!/usr/bin/env python3
"""Convert the reviewed static GLB to the mod's indexed sleigh mesh."""
import json
import math
from pathlib import Path
import struct
from shutil import copyfile

HERE = Path(__file__).resolve().parent
DEST = HERE.parents[1] / "OpenWorld" / "santa"
GLB = (HERE / "sleigh.glb").read_bytes()
json_size = struct.unpack_from("<I", GLB, 12)[0]
model = json.loads(GLB[20:20 + json_size])
buffer = memoryview(GLB)[28 + json_size:]
identity = tuple(float(i % 5 == 0) for i in range(16))


def multiply(a, b):
    return tuple(sum(a[row + k * 4] * b[k + col * 4] for k in range(4))
                 for col in range(4) for row in range(4))


def transform(matrix, vector, w):
    return tuple(sum(matrix[row + col * 4] * value
                     for col, value in enumerate((*vector, w))) for row in range(3))


def view_bytes(index):
    view = model["bufferViews"][index]
    offset = view.get("byteOffset", 0)
    return buffer[offset:offset + view["byteLength"]]


def accessor(index, fmt):
    spec = model["accessors"][index]
    view = model["bufferViews"][spec["bufferView"]]
    size = struct.calcsize(fmt)
    stride = view.get("byteStride", size)
    offset = spec.get("byteOffset", 0)
    return [struct.unpack_from(fmt, view_bytes(spec["bufferView"]), offset + i * stride)
            for i in range(spec["count"])]


def unity(point, scale=1.0):
    x, y, z = point
    return -x * scale, y * scale, z * scale


vertices = []
triangles = [[] for _ in model["materials"]]
hooks = []


def visit(index, parent):
    node = model["nodes"][index]
    # The reviewed file uses matrices with rigid transforms.
    assert all(name not in node for name in ("translation", "rotation", "scale"))
    matrix = multiply(parent, node.get("matrix", identity))
    if node["name"] == "Rein hook eye":
        hooks.append(unity(transform(matrix, (0, 0, 0), 1), 3.3))
    if "mesh" in node:
        for part in model["meshes"][node["mesh"]]["primitives"]:
            assert part.get("mode", 4) == 4
            attrs = part["attributes"]
            positions = accessor(attrs["POSITION"], "<3f")
            normals = accessor(attrs["NORMAL"], "<3f")
            uvs = accessor(attrs["TEXCOORD_0"], "<2f")
            assert len(positions) == len(normals) == len(uvs)
            first = len(vertices)
            for pos, normal, (u, v) in zip(positions, normals, uvs):
                normal = transform(matrix, normal, 0)
                normal = tuple(n / math.sqrt(sum(x * x for x in normal)) for n in normal)
                vertices.append((*unity(transform(matrix, pos, 1), 3.3), *unity(normal), u, 1 - v))
            indices = ([first + i for (i,) in accessor(part["indices"], "<H")]
                       if "indices" in part else list(range(first, len(vertices))))
            for i in range(0, len(indices), 3):
                a, b, c = indices[i:i + 3]
                triangles[part["material"]].extend((a, c, b))
    for child in node.get("children", []):
        visit(child, matrix)


for root in model["scenes"][model.get("scene", 0)]["nodes"]:
    visit(root, identity)

DEST.mkdir(parents=True, exist_ok=True)
with (DEST / "sleigh.mesh").open("wb") as file:
    def write(fmt, *values):
        file.write(struct.pack("<" + fmt, *values))

    assert len(hooks) == 2 and len(vertices) <= 65535
    file.write(b"SLG1")
    for point in sorted(hooks):
        write("3f", *point)
    write("i", len(model["textures"]))
    for texture in model["textures"]:
        sampler = model["samplers"][texture["sampler"]]
        assert sampler == {"magFilter": 9728, "minFilter": 9984, "wrapS": 33071, "wrapT": 33071}
        png = view_bytes(model["images"][texture["source"]]["bufferView"])
        write("i", len(png))
        file.write(png)
    write("i", len(vertices))
    for vertex in vertices:
        write("8f", *vertex)
    write("i", len(triangles))
    for material, indices in zip(model["materials"], triangles):
        pbr = material["pbrMetallicRoughness"]
        name = material["name"].encode("utf-8")
        assert len(name) < 128
        write("B", len(name))
        file.write(name)
        write("4f3f2fi?", *pbr.get("baseColorFactor", (1, 1, 1, 1)),
              *material.get("emissiveFactor", (0, 0, 0)), pbr["metallicFactor"],
              1 - pbr["roughnessFactor"], pbr.get("baseColorTexture", {}).get("index", -1),
              material.get("doubleSided", False))
        write("i", len(indices))
        write(f"{len(indices)}H", *indices)

for filename in ("nose-halo.png", "runner-spark.png", "sleigh-bells.wav"):
    copyfile(HERE / filename, DEST / filename)
