# 22 — MeshKit: one set of SurfaceTool primitives

Status: ready-for-agent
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
