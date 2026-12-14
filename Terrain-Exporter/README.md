# Terrain Exporter

Exports a Unity Terrain heightmap as an FBX mesh, so you can model terrain-fitting pieces (bunker entrances, cliffs, roads) in Blender.

## Install

Package Manager → Add package from git URL:

```
https://github.com/Mongo-Studios/unity-packages.git?path=/Terrain-Exporter
```

Pulls in `com.unity.formats.fbx` (Unity FBX Exporter) as a dependency.

## Use

- Hierarchy: right-click a Terrain → **Export Terrain to FBX...** (also under the GameObject menu).
- Project window: right-click a TerrainData asset → **Export Terrain to FBX...** (exported at world origin).

Options:
- **Step**: use every Nth heightmap sample. 1 = full resolution. A 4097 heightmap is 16M vertices, so use a region or a step.
- **Region**: area in terrain-local meters (X, Z, width, length). Defaults to the whole terrain. Export only the area around the bunker at step 1.

The mesh has the terrain's exact size and height, UVs over the whole terrain (0–1), terrain normals and terrain holes cut out. The object sits at the terrain's position, with vertices relative to it.

## Blender

Import (File → Import → FBX), default settings:
- Scale 1.0, Apply Unit on, Manual Orientation off (the file carries Y-up; Blender converts it to Z-up).
- Check with N-panel → Dimensions: they should match the terrain width/length in meters. If it's 100× off, set Scale to 0.01 (or 100).

Model your piece as a separate object and don't move or rotate the terrain object.

Export back (File → Export → FBX), only the piece:
- Selected Objects on, Forward -Z, Up Y, Apply Scalings: **FBX All**, Apply Transform on.

In Unity, drag the FBX into the scene and leave its root at the transform it came in with; it lands where it was modeled relative to the terrain.

## Verify

Export a terrain to a path inside `Assets/`, drag the FBX into the scene: it should cover the terrain exactly (z-fighting is the good sign).
