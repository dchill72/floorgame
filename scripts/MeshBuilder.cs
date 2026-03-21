using Godot;
using FloorMaps;
using System.Collections.Generic;

public static class MeshBuilder
{
	public const float TileSize   = 2.0f;
	public const float WallHeight = 3.0f;
	public const float EyeHeight  = 1.6f;
	public const float WaterLevel = 0.05f;

	// ── Surface colour constants ────────────────────────────────────────────
	// Edit these to repaint every room/hallway surface in one place.

	public static Color RoomFloorColor      = new Color(0.25f, 0.20f, 0.20f);
	public static Color RoomCeilingColor    = new Color(0.30f, 0.30f, 0.30f);
	public static Color RoomWallColor       = new Color(0.55f, 0.50f, 0.40f);

	public static Color HallwayFloorColor   = new Color(0.25f, 0.20f, 0.20f);
	public static Color HallwayCeilingColor = new Color(0.32f, 0.34f, 0.40f);
	public static Color HallwayWallColor    = new Color(0.45f, 0.47f, 0.52f);

	// ── Light flicker constants ─────────────────────────────────────────────
	public const float LightBaseEnergy    = 0.2f;
	public const float LightFlickerAmount = 2.5f;
	public const float LightFlickerSpeed  = 4.0f;

	public static Node3D BuildWorld(FloorMap map)
	{
		var root = new Node3D { Name = "DungeonWorld" };

		var roomFloorMat      = CreateMaterial(RoomFloorColor);
		var roomCeilingMat    = CreateMaterial(RoomCeilingColor);
		var roomWallMat       = CreateMaterial(RoomWallColor);
		var hallwayFloorMat   = CreateMaterial(HallwayFloorColor);
		var hallwayCeilingMat = CreateMaterial(HallwayCeilingColor);
		var hallwayWallMat    = CreateMaterial(HallwayWallColor);
		var waterMat          = CreateWaterMaterial();

		// One Node3D per room — natural unit for future frustum/occlusion culling
		foreach (var room in map.Rooms)
		{
			float ceilingHeight = room.Height;

			var roomNode = BuildRoomGeometry(map, room, roomFloorMat, roomCeilingMat, roomWallMat, waterMat, ceilingHeight);
			root.AddChild(roomNode);

			// Warm point light at room centre, hung at 75% of the ceiling height
			float cx = (room.Bounds.X + room.Bounds.Width  * 0.5f) * TileSize;
			float cz = (room.Bounds.Y + room.Bounds.Height * 0.5f) * TileSize;
			float radius = Mathf.Max(room.Bounds.Width, room.Bounds.Height) * TileSize * 1.4f;

			var light = new FlickeringLight3D
			{
				Position      = new Vector3(cx, ceilingHeight * 0.75f, cz),
				OmniRange     = radius,
				BaseEnergy    = LightBaseEnergy,
				FlickerAmount = LightFlickerAmount,
				FlickerSpeed  = LightFlickerSpeed,
				LightColor    = new Color(1.0f, 0.88f, 0.65f),
			};
			root.AddChild(light);
		}

		// One Node3D per hallway — keeps culling granularity consistent
		int hi = 0;
		foreach (var hallway in map.Hallways)
		{
			var hallNode = BuildHallwayGeometry(map, hallway, hi++, hallwayFloorMat, hallwayCeilingMat, hallwayWallMat, waterMat);
			root.AddChild(hallNode);
		}

		return root;
	}

	// ── Room geometry ──────────────────────────────────────────────────────────

	private static Node3D BuildRoomGeometry(
		FloorMap map, Room room,
		Material floorMat, Material ceilingMat, Material wallMat, Material waterMat,
		float ceilingHeight)
	{
		var node       = new Node3D { Name = $"Room_{room.Id}" };
		var floorSt    = new SurfaceTool();
		var ceilingSt  = new SurfaceTool();
		var wallSt     = new SurfaceTool();
		var waterSt    = new SurfaceTool();
		floorSt.Begin(Mesh.PrimitiveType.Triangles);
		ceilingSt.Begin(Mesh.PrimitiveType.Triangles);
		wallSt.Begin(Mesh.PrimitiveType.Triangles);
		waterSt.Begin(Mesh.PrimitiveType.Triangles);

		bool hasFloor = false, hasWalls = false, hasWater = false;

		for (int x = room.Bounds.X; x < room.Bounds.X + room.Bounds.Width; x++)
		for (int y = room.Bounds.Y; y < room.Bounds.Y + room.Bounds.Height; y++)
		{
			if (map.GetTile(x, y) != TileType.RoomFloor) continue;

			AddFloor(floorSt, x, y);
			AddCeiling(ceilingSt, x, y, ceilingHeight);
			AddWaterQuad(waterSt, x, y);
			hasFloor = true;
			hasWater = true;

			if (map.GetTile(x, y - 1) == TileType.Empty)        { AddNorthWall(wallSt, x, y, ceilingHeight);            hasWalls = true; }
			else if (map.GetTile(x, y - 1) == TileType.HallwayFloor) { AddNorthWall(wallSt, x, y, ceilingHeight, WallHeight); hasWalls = true; }
			if (map.GetTile(x, y + 1) == TileType.Empty)        { AddSouthWall(wallSt, x, y, ceilingHeight);            hasWalls = true; }
			else if (map.GetTile(x, y + 1) == TileType.HallwayFloor) { AddSouthWall(wallSt, x, y, ceilingHeight, WallHeight); hasWalls = true; }
			if (map.GetTile(x + 1, y) == TileType.Empty)        { AddEastWall(wallSt,  x, y, ceilingHeight);            hasWalls = true; }
			else if (map.GetTile(x + 1, y) == TileType.HallwayFloor) { AddEastWall(wallSt,  x, y, ceilingHeight, WallHeight); hasWalls = true; }
			if (map.GetTile(x - 1, y) == TileType.Empty)        { AddWestWall(wallSt,  x, y, ceilingHeight);            hasWalls = true; }
			else if (map.GetTile(x - 1, y) == TileType.HallwayFloor) { AddWestWall(wallSt,  x, y, ceilingHeight, WallHeight); hasWalls = true; }
		}

		if (hasFloor) AddMeshToNode(node, floorSt,   floorMat);
		if (hasFloor) AddMeshToNode(node, ceilingSt, ceilingMat);
		if (hasWalls) AddMeshToNode(node, wallSt,    wallMat);
		if (hasWater) AddTransparentMeshToNode(node, waterSt, waterMat);

		return node;
	}

	// ── Hallway geometry ───────────────────────────────────────────────────────

	private static Node3D BuildHallwayGeometry(
		FloorMap map, Hallway hallway, int index,
		Material floorMat, Material ceilingMat, Material wallMat, Material waterMat)
	{
		var node      = new Node3D { Name = $"Hallway_{index}" };
		var floorSt   = new SurfaceTool();
		var ceilingSt = new SurfaceTool();
		var wallSt    = new SurfaceTool();
		var waterSt   = new SurfaceTool();
		floorSt.Begin(Mesh.PrimitiveType.Triangles);
		ceilingSt.Begin(Mesh.PrimitiveType.Triangles);
		wallSt.Begin(Mesh.PrimitiveType.Triangles);
		waterSt.Begin(Mesh.PrimitiveType.Triangles);

		// Deduplicate tiles shared by overlapping segments (e.g. L-shape corners)
		var visited = new HashSet<(int, int)>();
		bool hasFloor = false, hasWalls = false, hasWater = false;

		foreach (var seg in hallway.Segments)
		for (int x = seg.X; x < seg.X + seg.Width; x++)
		for (int y = seg.Y; y < seg.Y + seg.Height; y++)
		{
			if (!visited.Add((x, y))) continue;
			if (map.GetTile(x, y) != TileType.HallwayFloor) continue;

			AddFloor(floorSt, x, y);
			AddCeiling(ceilingSt, x, y, WallHeight);
			AddWaterQuad(waterSt, x, y);
			hasFloor = true;
			hasWater = true;

			if (map.GetTile(x, y - 1) == TileType.Empty) { AddNorthWall(wallSt, x, y, WallHeight); hasWalls = true; }
			if (map.GetTile(x, y + 1) == TileType.Empty) { AddSouthWall(wallSt, x, y, WallHeight); hasWalls = true; }
			if (map.GetTile(x + 1, y) == TileType.Empty) { AddEastWall(wallSt,  x, y, WallHeight); hasWalls = true; }
			if (map.GetTile(x - 1, y) == TileType.Empty) { AddWestWall(wallSt,  x, y, WallHeight); hasWalls = true; }
		}

		if (hasFloor) AddMeshToNode(node, floorSt,   floorMat);
		if (hasFloor) AddMeshToNode(node, ceilingSt, ceilingMat);
		if (hasWalls) AddMeshToNode(node, wallSt,    wallMat);
		if (hasWater) AddTransparentMeshToNode(node, waterSt, waterMat);

		return node;
	}

	// ── Helpers ────────────────────────────────────────────────────────────────

	private static void AddMeshToNode(Node3D parent, SurfaceTool st, Material mat)
	{
		st.GenerateNormals();
		var mesh = st.Commit();
		var mi = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat };
		parent.AddChild(mi);

		// Collision — Mesh.CreateTrimeshShape() doesn't require scene-tree membership
		var body  = new StaticBody3D();
		var shape = new CollisionShape3D { Shape = mesh.CreateTrimeshShape() };
		body.AddChild(shape);
		parent.AddChild(body);
	}

	private static ShaderMaterial CreateMaterial(Color color)
	{
		var mat    = new ShaderMaterial();
		mat.Shader = GD.Load<Shader>("res://shaders/dungeon.gdshader");
		mat.SetShaderParameter("albedo", color);
		return mat;
	}

	private static ShaderMaterial CreateWaterMaterial()
	{
		var mat    = new ShaderMaterial();
		mat.Shader = GD.Load<Shader>("res://shaders/water.gdshader");
		return mat;
	}

	// Transparent mesh — no collision body (water is visual only)
	private static void AddTransparentMeshToNode(Node3D parent, SurfaceTool st, Material mat)
	{
		st.GenerateNormals();
		st.GenerateTangents(); // required for NORMAL_MAP in water shader
		var mesh = st.Commit();
		var mi   = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat };
		parent.AddChild(mi);
	}

	// ── Quad helpers (all normals verified by cross-product winding) ───────────

	// Floor — normal -Y (faces down, visible from inside looking at floor)
	private static void AddFloor(SurfaceTool st, int tx, int ty)
	{
		float x = tx * TileSize, z = ty * TileSize, s = TileSize;
		st.AddVertex(new Vector3(x,     0, z    ));
		st.AddVertex(new Vector3(x + s, 0, z + s));
		st.AddVertex(new Vector3(x,     0, z + s));
		st.AddVertex(new Vector3(x,     0, z    ));
		st.AddVertex(new Vector3(x + s, 0, z    ));
		st.AddVertex(new Vector3(x + s, 0, z + s));
	}

	// Ceiling — normal +Y (faces up, visible from inside looking at ceiling)
	private static void AddCeiling(SurfaceTool st, int tx, int ty, float height)
	{
		float x = tx * TileSize, z = ty * TileSize, s = TileSize, h = height;
		st.AddVertex(new Vector3(x,     h, z    ));
		st.AddVertex(new Vector3(x,     h, z + s));
		st.AddVertex(new Vector3(x + s, h, z + s));
		st.AddVertex(new Vector3(x,     h, z    ));
		st.AddVertex(new Vector3(x + s, h, z + s));
		st.AddVertex(new Vector3(x + s, h, z    ));
	}

	// North wall (z = ty*s) — faces +Z (into room)
	private static void AddNorthWall(SurfaceTool st, int tx, int ty, float height, float yMin = 0f)
	{
		float x = tx * TileSize, z = ty * TileSize, s = TileSize, h = height;
		st.AddVertex(new Vector3(x,     yMin, z));
		st.AddVertex(new Vector3(x + s, h,    z));
		st.AddVertex(new Vector3(x + s, yMin, z));
		st.AddVertex(new Vector3(x,     yMin, z));
		st.AddVertex(new Vector3(x,     h,    z));
		st.AddVertex(new Vector3(x + s, h,    z));
	}

	// South wall (z = (ty+1)*s) — faces -Z (into room)
	private static void AddSouthWall(SurfaceTool st, int tx, int ty, float height, float yMin = 0f)
	{
		float x = tx * TileSize, z = (ty + 1) * TileSize, s = TileSize, h = height;
		st.AddVertex(new Vector3(x + s, yMin, z));
		st.AddVertex(new Vector3(x,     h,    z));
		st.AddVertex(new Vector3(x,     yMin, z));
		st.AddVertex(new Vector3(x + s, yMin, z));
		st.AddVertex(new Vector3(x + s, h,    z));
		st.AddVertex(new Vector3(x,     h,    z));
	}

	// East wall (x = (tx+1)*s) — faces -X (into room)
	private static void AddEastWall(SurfaceTool st, int tx, int ty, float height, float yMin = 0f)
	{
		float x = (tx + 1) * TileSize, z = ty * TileSize, s = TileSize, h = height;
		st.AddVertex(new Vector3(x, yMin, z    ));
		st.AddVertex(new Vector3(x, h,    z + s));
		st.AddVertex(new Vector3(x, yMin, z + s));
		st.AddVertex(new Vector3(x, yMin, z    ));
		st.AddVertex(new Vector3(x, h,    z    ));
		st.AddVertex(new Vector3(x, h,    z + s));
	}

	// West wall (x = tx*s) — faces +X (into room)
	private static void AddWestWall(SurfaceTool st, int tx, int ty, float height, float yMin = 0f)
	{
		float x = tx * TileSize, z = ty * TileSize, s = TileSize, h = height;
		st.AddVertex(new Vector3(x, yMin, z + s));
		st.AddVertex(new Vector3(x, h,    z    ));
		st.AddVertex(new Vector3(x, yMin, z    ));
		st.AddVertex(new Vector3(x, yMin, z + s));
		st.AddVertex(new Vector3(x, h,    z + s));
		st.AddVertex(new Vector3(x, h,    z    ));
	}

	// Water surface — upward-facing quad at WaterLevel, same winding as floor
	private static void AddWaterQuad(SurfaceTool st, int tx, int ty)
	{
		float x = tx * TileSize, z = ty * TileSize, s = TileSize, w = WaterLevel;
		st.SetUV(new Vector2(0, 0)); st.AddVertex(new Vector3(x,     w, z    ));
		st.SetUV(new Vector2(1, 1)); st.AddVertex(new Vector3(x + s, w, z + s));
		st.SetUV(new Vector2(0, 1)); st.AddVertex(new Vector3(x,     w, z + s));
		st.SetUV(new Vector2(0, 0)); st.AddVertex(new Vector3(x,     w, z    ));
		st.SetUV(new Vector2(1, 0)); st.AddVertex(new Vector3(x + s, w, z    ));
		st.SetUV(new Vector2(1, 1)); st.AddVertex(new Vector3(x + s, w, z + s));
	}
}
