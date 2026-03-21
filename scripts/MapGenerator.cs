using Godot;
using FloorMaps;

public partial class MapGenerator : Node3D
{
	private Player   _player     = null!;
	private Camera3D _isoCamera  = null!;
	private bool     _isoActive  = false;

	public override void _Ready()
	{
		// Generate floor map with a random seed
		var config = new FloorMapConfig
		{
			Width  = 80,
			Height = 80,
			Seed   = null, // random each launch
		};
		var map = new FloorMapGenerator().Generate(config);
		GD.Print($"[FloorGame] Generated map — seed={map.Seed}, rooms={map.Rooms.Count}, hallways={map.Hallways.Count}");

		// Build 3D world and add to scene
		var world = MeshBuilder.BuildWorld(map);
		AddChild(world);

		// Dark environment — rooms lit only by point lights
		SetupEnvironment();

		// Spawn player at the centre of a random room
		var rng  = new RandomNumberGenerator();
		rng.Randomize();
		var room = map.Rooms[rng.RandiRange(0, map.Rooms.Count - 1)];

		// (tile_index + 0.5) * TileSize = world-space centre of that tile
		float cx = (room.Bounds.X + room.Bounds.Width  * 0.5f + 0.5f) * MeshBuilder.TileSize;
		float cz = (room.Bounds.Y + room.Bounds.Height * 0.5f + 0.5f) * MeshBuilder.TileSize;

		int spawnTileX = room.Bounds.X + room.Bounds.Width  / 2;
		int spawnTileZ = room.Bounds.Y + room.Bounds.Height / 2;
		GD.Print($"[FloorGame] Spawning in Room {room.Id}: bounds=({room.Bounds.X},{room.Bounds.Y}) size={room.Bounds.Width}x{room.Bounds.Height}");
		GD.Print($"[FloorGame] Spawn tile=({spawnTileX},{spawnTileZ}) world=({cx},{cz}) tile type={map.GetTile(spawnTileX, spawnTileZ)}");

		_player = new Player { Position = new Vector3(cx, 0f, cz) };
		AddChild(_player);
		_player.Camera.MakeCurrent();
		Input.MouseMode = Input.MouseModeEnum.Captured;

		// Overwatch camera — orthographic top-down, covers the full map
		// Toggle with Tab
		_isoCamera = BuildIsoCamera(map);
		AddChild(_isoCamera);
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventKey { Pressed: true, Keycode: Key.F11 })
		{
			var mode = DisplayServer.WindowGetMode();
			DisplayServer.WindowSetMode(mode == DisplayServer.WindowMode.Fullscreen
				? DisplayServer.WindowMode.Windowed
				: DisplayServer.WindowMode.Fullscreen);
			return;
		}

		if (@event is not InputEventKey { Pressed: true, Keycode: Key.Tab }) return;

		_isoActive = !_isoActive;
		if (_isoActive)
		{
			_isoCamera.MakeCurrent();
			Input.MouseMode = Input.MouseModeEnum.Visible;
		}
		else
		{
			_player.Camera.MakeCurrent();
			Input.MouseMode = Input.MouseModeEnum.Captured;
		}
		GD.Print($"[FloorGame] Camera: {(_isoActive ? "overwatch" : "player")}");
	}

	// ── Helpers ───────────────────────────────────────────────────────────────

	private static Camera3D BuildIsoCamera(FloorMap map)
	{
		float mapW = map.Bounds.Width  * MeshBuilder.TileSize;
		float mapH = map.Bounds.Height * MeshBuilder.TileSize;
		float cx   = mapW * 0.5f;
		float cz   = mapH * 0.5f;
		float span = Mathf.Max(mapW, mapH);

		// Position directly above the map centre; look straight down
		return new Camera3D
		{
			Name       = "IsoCamera",
			Position   = new Vector3(cx, span, cz),
			Rotation   = new Vector3(-Mathf.Pi / 2f, 0f, 0f),
			Projection = Camera3D.ProjectionType.Orthogonal,
			Size       = span * 1.1f, // 10 % margin around the full map
			Current    = false,
		};
	}

	private void SetupEnvironment()
	{
		var env = new Godot.Environment();
		env.BackgroundMode       = Godot.Environment.BGMode.Color;
		env.BackgroundColor      = Colors.Black;
		env.AmbientLightSource   = Godot.Environment.AmbientSource.Color;
		env.AmbientLightColor    = new Color(0.5f, 0.45f, 0.40f); // warm dim fill
		env.AmbientLightEnergy   = 0.4f;
		env.FogEnabled           = false;

		var worldEnv = new WorldEnvironment { Environment = env };
		AddChild(worldEnv);
	}
}
