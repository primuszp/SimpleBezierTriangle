# PN Triangle Demo

Interaktív PN Bezier háromszög (Point-Normal Triangle) tesszelláció demo C# + OpenTK segítségével.

## Leírás

A [Vlachos et al. 2001](https://alex.vlachos.com/graphics/CurvedPNTriangles.pdf) cikk alapján implementált PN triangle algoritmus:

- **Kubikus pozíció-patch** (10 kontrol-pont) — a háromszög görbített felületre emeli az egyenes lapot
- **Kvadratikus normál-patch** (6 kontrol-pont) — simított normálinterpoláció a shading-hez
- **Vertex welding + normál-átlagolás** — a szomszédos lapok között C0 folytonosság
- **Dinamikus LOD** — `+` / `-` billentyűkkel 0–7 szinten állítható a tesszeláció sűrűsége

## Funkciók

| Billentyű | Funkció |
|-----------|---------|
| `1` | Kocka modell |
| `2` | Suzanne (Blender majom) |
| `3` | Stanford Bunny |
| `+` / `-` | LOD növelés / csökkentés |
| `N` | Normálvektorok ki/be |
| Bal egér + húzás | Forgatás |
| Jobb egér + húzás | Eltolás |
| Egér görgő | Zoom |

## Technológiák

- **.NET 8** (Windows Forms)
- **OpenTK 4.8.2** — OpenGL compatibility profile (fixed-function pipeline)
- **OpenTK.WinForms 4.0.0-pre.8**

## Fordítás és futtatás

```bash
cd Camera
dotnet build -c Release
dotnet run -c Release
```

Vagy Visual Studio 2022-ben nyisd meg a `Camera.sln`-t és futtasd.

## Modellek

A `Camera/Models/` mappában:
- `Suzanne.obj` — Blender alapmodell
- `bunny.obj` — Stanford Bunny (alacsony poly verzió)

Forrás: [ychding11/PNTriangle](https://github.com/ychding11/PNTriangle/tree/master/Model)

## Referenciák

- Vlachos, A. et al. — *Curved PN Triangles* (2001)
- [ychding11/PNTriangle](https://github.com/ychding11/PNTriangle) — GLSL referencia implementáció
