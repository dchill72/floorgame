# FloorGame

A first-person dungeon exploration demo built with **Godot 4.6** (C#) using the [FloorMaps](../floormaps) procedural map generation library.

## What it does

Each run generates a new random dungeon — a grid of rooms connected by hallways — and drops the player into the centre of a randomly chosen room. The dungeon is fully enclosed: every room and hallway is a box with a floor, ceiling, and walls facing inward, lit by warm point lights at each room centre.

## Controls

| Key | Action |
|-----|--------|
| W / A / S / D | Move |
| Mouse | Look |
| Tab | Toggle overwatch camera |
| Escape | Release mouse cursor |
| Left click | Recapture mouse cursor |

### Overwatch camera

Pressing **Tab** switches to a top-down orthographic view of the full dungeon. The player is marked by a bright cyan disc. Press **Tab** again to return to first-person.

## Architecture

| File | Purpose |
|------|---------|
| `scripts/MapGenerator.cs` | Scene root — generates the map, builds the 3D world, spawns the player, manages the overwatch camera |
| `scripts/MeshBuilder.cs` | Converts `FloorMap` tile data into Godot meshes and collision shapes |
| `scripts/Player.cs` | First-person `CharacterBody3D` — floating movement, mouse look, overwatch marker |
| `shaders/dungeon.gdshader` | Simple Lambert shader used for all dungeon surfaces |
| `scenes/Main.tscn` | Entry-point scene |

## Map generation

Rooms and hallways are provided by the **FloorMaps** library. The generator uses BSP splitting to partition the map grid, places one room in each leaf, then connects them with an MST + optional loop edges routed as L-shaped hallway segments. The result is a `FloorMap` with a 2D tile grid (`RoomFloor` / `HallwayFloor` / `Empty`) and structured room/hallway objects.

## Key constants (`MeshBuilder.cs`)

| Constant | Value | Meaning |
|----------|-------|---------|
| `TileSize` | 2.0 m | World-space size of one map tile |
| `WallHeight` | 3.0 m | Floor-to-ceiling height |
| `EyeHeight` | 1.6 m | Camera height above the floor |

## Dependencies

- Godot 4.6 (.NET / C#)
- [FloorMaps](../floormaps) — referenced as a local project DLL

## Demo

![demo 1](./img/demo1.gif)
