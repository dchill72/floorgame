using System.Threading.Tasks.Dataflow;
using Godot;

public partial class Player : CharacterBody3D
{
	private const float MoveSpeed        = 6.0f;
	private const float MouseSensitivity = 0.002f;
	private const float PitchMin         = -1.4f; // ~-80°
	private const float PitchMax         =  1.4f; // ~+80°

	public  Camera3D Camera  { get; private set; } = null!;
	private float    _pitch  = 0f;

	public override void _Ready()
	{
		// Floating mode — no gravity, no floor snapping
		MotionMode = MotionModeEnum.Floating;

		// Collision capsule: total height ~1.8 m (cylinder 1.0 + caps 2×0.4)
		// Centred at y=0.9 so the base sits at y=0 (floor level)
		var capsule = new CapsuleShape3D { Radius = 0.4f, Height = 1.0f };
		var shape   = new CollisionShape3D { Shape = capsule };
		shape.Position = new Vector3(0f, 0.9f, 0f);
		AddChild(shape);

		// Camera at eye height
		Camera          = new Camera3D();
		Camera.Position = new Vector3(0f, MeshBuilder.EyeHeight, 0f);
		AddChild(Camera);

		// Overwatch marker — flat unshaded cyan disc, large enough to see at map scale
		var mat = new StandardMaterial3D
		{
			AlbedoColor = new Color(0f, 1f, 1f),
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
		};
		var disc = new CylinderMesh { TopRadius = 1.5f, BottomRadius = 1.5f, Height = 0.1f };
		AddChild(new MeshInstance3D { Mesh = disc, MaterialOverride = mat,
			Position = new Vector3(0f, MeshBuilder.WallHeight + 0.5f, 0f) });

		Input.MouseMode = Input.MouseModeEnum.Captured;
	}

	public override void _PhysicsProcess(double delta)
	{
		var basis = GlobalTransform.Basis; // only Y-rotated; forward = -Z
		var dir   = Vector3.Zero;

		if (Input.IsKeyPressed(Key.W)) dir -= basis.Z;
		if (Input.IsKeyPressed(Key.S)) dir += basis.Z;
		if (Input.IsKeyPressed(Key.A)) dir -= basis.X;
		if (Input.IsKeyPressed(Key.D)) dir += basis.X;

		// Keep movement flat (no vertical drift)
		dir.Y = 0f;
		if (dir.LengthSquared() > 0f)
			dir = dir.Normalized();

		Velocity = dir * MoveSpeed;
		GD.Print($"[FloorGame] Player Position: ({this.GlobalPosition})");
		MoveAndSlide();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured)
		{
			// Horizontal — rotate the whole body so movement stays aligned
			RotateY(-mm.Relative.X * MouseSensitivity);

			// Vertical — tilt camera only, clamped to avoid flipping
			_pitch = Mathf.Clamp(_pitch - mm.Relative.Y * MouseSensitivity, PitchMin, PitchMax);
			Camera.Rotation = new Vector3(_pitch, 0f, 0f);
		}

		if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
			Input.MouseMode = Input.MouseModeEnum.Visible;

		if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }
			&& Input.MouseMode == Input.MouseModeEnum.Visible)
			Input.MouseMode = Input.MouseModeEnum.Captured;
	}
}
