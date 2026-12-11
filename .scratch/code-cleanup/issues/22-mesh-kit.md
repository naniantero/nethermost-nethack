# 22 — MeshKit: one set of SurfaceTool primitives

Status: resolved
Category: dup
Risk: medium: winding and normals decide what is visible. `-- mesh` checks counts and bounds, not winding.
Audit: world3d 2.1

## Sites
- `AddTriCols`: S/EnvMesh.cs:1086-1108 ≡ S/WallMesh.cs:258-280; single-colour S/ItemMesh.cs:922-943, S/WallMesh.cs:254-256.
- `AddQuad`: S/EnvMesh.cs:1079-1084, S/WallMesh.cs:247-252, S/ItemMesh.cs:915-920. `AddBevel(Cols)`: S/EnvMesh.cs:1068-1077 ≡ S/WallMesh.cs:236-245. `Hash3`: S/EnvMesh.cs:1110-1115 ≡ S/WallMesh.cs:282-287.
- Boxes: S/EnvMesh.cs:1040-1050, :704-714, S/ItemMesh.cs:863-873, S/WallMesh.cs:81-90. Smooth quad: S/EnvMesh.cs:910-934 vs S/ItemMesh.cs:895-913. Lathe: S/EnvMesh.cs:858-908 vs S/ItemMesh.cs:735-824 (crease rule `RingN` copied verbatim; Item transforms normals by `xf.Basis`, Env by the inverse transpose).

## Canonical
EnvMesh's versions (supersets).

## Change
1. Before touching anything, dump every builder's arrays to a file: for each `EnvMesh.*()`, `WallMesh.Build(...)`, `ItemMesh.Build(kind)`: vertices, normals, colours, indices (a throwaway `SceneTree` script in the scratchpad, not in the repo).
2. New `internal static class MeshKit` in S/MeshKit.cs: `Tri`, `TriCols`, `Quad`, `Bevel`, `BevelCols`, `Box(includeBottom)`, `Hash3`. Wall and Item call it; Env's privates move there.
3. Lathe and smooth quad: merge only if the dump stays byte-identical; otherwise leave both and note why under Comments.
4. Dump again; `diff` must be empty.

## Proof
Empty diff of the two dumps; `-- mesh` 209, `-- level` 160.

## Comments
- Done: `MeshKit` (game/Scripts/MeshKit.cs, internal static): `Tri`, `TriCols`, `Quad`, `Bevel`, `BevelCols`,
  `Box(includeBottom)`, `BoxXf(xf, …, includeBottom)`, `Hash3`. EnvMesh, WallMesh and ItemMesh call it; their private
  copies are gone (Env's AddBoxXf had no bottom: `false`; Item's had one: `true`; Wall's AddCore is `Box(…, false)`).
  Env's one-colour `TriCols(c, c, c)` / `BevelCols(c, c, d, d)` calls are `Tri` / `Bevel`.
- Smooth quad and lathe not merged: Env's AddSmoothQuadCols in place of Item's AddSmoothQuad changed the armor, food and
  weapon dumps (Env drops degenerate triangles, Item keeps them). The lathes turn normals differently (Item by
  `xf.Basis`, Env by the inverse transpose). Both say so in Item's summaries.
- AddPyramid and AddBevelBox stay in EnvMesh: only Env uses them. `Box` doesn't call `BoxXf(Identity)`: not checked
  bit-exact (a -0 coordinate could change).
- Proof: a throwaway suite dumped every builder's arrays bit-exact (all EnvMesh builders, FloorFragment 0-5 both ways,
  Door and Bars at two sizes, WallMesh.Build at two sizes, every ItemMesh kind: 47 meshes), twice before (identical)
  and after each step: no diff. Removed. mesh 204 (the ticket's 209 was a miscount; 204 is the baseline), level 160,
  build 0 errors, core 164.
