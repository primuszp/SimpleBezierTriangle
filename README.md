# PN Triangle Tessellation Demo

An interactive real-time demo of **Point-Normal (PN) Triangle** tessellation, implemented in C# using OpenTK and OpenGL. Supports dynamic level-of-detail, wireframe overlay, smooth normal visualization, and loading arbitrary OBJ meshes.

![License](https://img.shields.io/badge/license-MIT-green)
![.NET](https://img.shields.io/badge/.NET-10.0-blue)
![OpenTK](https://img.shields.io/badge/OpenTK-4.9.4-orange)

---

## Theory

### What are PN Triangles?

PN Triangles (*Point-Normal Triangles*) were introduced by Vlachos et al. in 2001 as a hardware-friendly method to generate smooth curved surfaces from coarse triangle meshes — without requiring a subdivision hierarchy or special mesh topology.

The key idea: given a flat triangle with per-vertex normals (as typically output by a 3D modeller), each triangle is independently replaced by a **curved cubic Bézier patch** for geometry and a **quadratic normal patch** for shading. The input mesh needs no special structure — any triangle soup with vertex normals works.

---

### Position Patch — Cubic Bézier Triangle

A standard flat triangle has 3 corner points. The PN triangle lifts it to a **cubic Bézier triangle** with **10 control points**:

```
         b300
        /    \
     b210    b201
    /    \  /    \
 b120   b111   b102
    \    /  \    /
     b030    b003
        \    /
         b012 ... b021
```

Using barycentric coordinates *(u, v, w)* with *u + v + w = 1*, the surface position is:

```
P(u,v,w) = b300·w³ + b030·u³ + b003·v³
         + 3·b210·w²u + 3·b120·w·u² + 3·b201·w²v
         + 3·b021·u²v + 3·b102·w·v² + 3·b012·u·v²
         + 6·b111·w·u·v
```

**Corner points** are the original mesh vertices:

```
b300 = P1,  b030 = P2,  b003 = P3
```

**Edge control points** are projected onto the tangent plane of each corner normal. For the edge between *P1* and *P2*:

```
b210 = (2·P1 + P2 − w12·N1) / 3
b120 = (2·P2 + P1 − w21·N2) / 3

where  w12 = (P2 − P1) · N1
       w21 = (P1 − P2) · N2
```

This ensures the patch is *tangent* to each vertex normal at the corners.

**Interior control point** — the center is computed so the patch bulges naturally:

```
E    = (b210 + b120 + b021 + b012 + b102 + b201) / 4
V    = (P1 + P2 + P3) / 6
b111 = E − V
```

Omitting *b111* causes the patch interior to sink; this correction term prevents it.

---

### Normal Patch — Quadratic Field

Rather than interpolating normals linearly (which degrades shading quality), PN Triangles use a **quadratic Bézier normal field** with **6 control points**: three corner normals and three edge normals.

Corner normals are the original vertex normals:

```
n200 = N1,  n020 = N2,  n002 = N3
```

Edge normals are computed using the **Vlachos reflection formula**. For the edge between *Pi* and *Pj*:

```
d    = Pj − Pi
v    = 2 · (d · (Ni + Nj)) / (d · d)
n_ij = normalize(Ni + Nj − v · d)
```

This reflects the average normal so it is perpendicular to the edge direction, removing shearing artifacts.

The interpolated shading normal at *(u, v, w)* is:

```
N(u,v,w) = normalize(
    n200·w² + n020·u² + n002·v²
  + n110·w·u + n011·u·v + n101·w·v
)
```

---

### Continuity

PN triangles provide **C0 positional continuity** across shared edges: the edge control points depend only on the two endpoint vertices and their normals, so adjacent triangles that share an edge with the same vertices produce identical edge positions. The interior control point does not affect the edges.

Tangential (**C1**) continuity is *not* guaranteed — the cubic patches from adjacent triangles generally meet without matching tangent planes. For C1/G1 continuity, **Gregory patches** (20 control points per triangle) are required.

---

### Vertex Welding and Smooth Normals

OBJ files often contain per-face normals (a vertex appears multiple times with different normals). Before building the PN patch, this demo:

1. **Welds vertices** — positions within a tolerance of `1e-5` are merged into a single representative.
2. **Averages normals** — all face normals at a welded vertex are summed and renormalized.

This guarantees that adjacent triangles share truly identical vertex data, eliminating seam artifacts from mismatched control points.

---

## Controls

| Key / Action | Function |
|---|---|
| `1` | Load cube |
| `2` | Load Suzanne (Blender monkey) |
| `3` | Load Stanford Bunny |
| `+` / `-` | Increase / decrease tessellation LOD (0 – 7) |
| `N` | Toggle normal vectors |
| Left mouse drag | Rotate |
| Right mouse drag | Pan |
| Scroll wheel | Zoom |

---

## Getting Started

### Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Windows (WinForms + OpenGL compatibility profile)

### Build and Run

```bash
git clone https://github.com/Primusz/SimpleBezierTriangle.git
cd SimpleBezierTriangle/Camera
dotnet run -c Release
```

Or open `Camera.sln` in Visual Studio 2022 and press **F5**.

---

## Project Structure

```
Camera/
├── Form1.cs              # Main window, rendering, input handling
├── ObjLoader.cs          # OBJ parser with vertex welding and normal averaging
├── Vector.cs             # 3D vector math (dot, cross, normalize)
├── Geometry/
│   └── Node.cs           # Mesh vertex with position and normal
└── Models/
    ├── Suzanne.obj
    └── bunny.obj
```

---

## Dependencies

| Package | Version |
|---|---|
| [OpenTK](https://github.com/opentk/opentk) | 4.9.4 |
| [OpenTK.Windowing.Common](https://github.com/opentk/opentk) | 4.9.4 |
| [OpenTK.GLControl](https://github.com/opentk/GLControl) | 4.0.2 |

---

## References

- Vlachos, A., Peters, J., Boyd, C., Mitchell, J. L. — [*Curved PN Triangles*](https://alex.vlachos.com/graphics/CurvedPNTriangles.pdf), I3D 2001
- [ychding11/PNTriangle](https://github.com/ychding11/PNTriangle) — GLSL tessellation shader reference implementation

---

## License

[MIT](LICENSE) — free to use, modify, and distribute.
