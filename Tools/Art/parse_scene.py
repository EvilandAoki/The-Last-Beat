"""Read-only parser: list GameObjects in a Unity scene with world-ish position/scale (parent chain applied, no rotation)."""
import re, sys, json

path = sys.argv[1]
text = open(path, encoding="utf-8").read()
docs = re.split(r"^--- !u!(\d+) &(\d+).*$", text, flags=re.M)
objs = {}  # fileID -> (classid, body)
for i in range(1, len(docs), 3):
    objs[docs[i+1]] = (docs[i], docs[i+2])

def vec(body, key):
    m = re.search(key + r": \{x: ([-\d.e]+), y: ([-\d.e]+), z: ([-\d.e]+)", body)
    return tuple(float(v) for v in m.groups()) if m else None

go_name, tr = {}, {}
for fid, (cid, body) in objs.items():
    if cid == "1":
        m = re.search(r"m_Name: (.*)", body); go_name[fid] = m.group(1).strip() if m else "?"
    elif cid in ("4", "224"):
        g = re.search(r"m_GameObject: \{fileID: (\d+)\}", body)
        f = re.search(r"m_Father: \{fileID: (\d+)\}", body)
        tr[fid] = dict(go=g.group(1) if g else None, father=f.group(1) if f else "0",
                       pos=vec(body, "m_LocalPosition") or (0, 0, 0), scl=vec(body, "m_LocalScale") or (1, 1, 1))

def world(fid):
    p, s = list(tr[fid]["pos"]), list(tr[fid]["scl"])
    f = tr[fid]["father"]
    path_names = [go_name.get(tr[fid]["go"], "?")]
    while f != "0" and f in tr:
        fp, fs = tr[f]["pos"], tr[f]["scl"]
        p = [fp[k] + p[k]*fs[k] for k in range(3)]
        s = [s[k]*fs[k] for k in range(3)]
        path_names.append(go_name.get(tr[f]["go"], "?"))
        f = tr[f]["father"]
    return p, s, "/".join(reversed(path_names))

# mesh filter -> which primitive
mesh_of = {}
for fid, (cid, body) in objs.items():
    if cid == "33":
        g = re.search(r"m_GameObject: \{fileID: (\d+)\}", body)
        m = re.search(r"m_Mesh: \{fileID: (\d+)", body)
        if g and m: mesh_of[g.group(1)] = {"10202": "Cube", "10209": "Plane", "10206": "Cylinder", "10207": "Sphere", "10208": "Capsule"}.get(m.group(1), m.group(1))

out = []
for fid, t in tr.items():
    p, s, name = world(fid)
    out.append(dict(path=name, pos=[round(v, 2) for v in p], scale=[round(v, 2) for v in s], mesh=mesh_of.get(t["go"], "")))
out.sort(key=lambda o: o["path"])
for o in out:
    print(f'{o["path"]:<60} pos={o["pos"]} scale={o["scale"]} {o["mesh"]}')
