using Godot;

/// <summary>
/// An OmniLight3D that flickers its energy using noise-based animation.
/// Drop-in replacement for OmniLight3D — just set BaseEnergy and tune the parameters.
/// </summary>
public partial class FlickeringLight3D : OmniLight3D
{
	/// <summary>The average energy level the light flickers around.</summary>
	[Export] public float BaseEnergy { get; set; } = 2.0f;

	/// <summary>How much the energy can deviate from BaseEnergy (0 = no flicker).</summary>
	[Export] public float FlickerAmount { get; set; } = 0.5f;

	/// <summary>Speed of the noise scroll — higher = faster, more erratic flicker.</summary>
	[Export] public float FlickerSpeed { get; set; } = 3.0f;

	private FastNoiseLite _noise;
	private float _timeOffset;

	public override void _Ready()
	{
		_noise = new FastNoiseLite
		{
			NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin,
			Frequency = 0.8f,
		};

		// Randomise start position in noise space so all lights flicker differently.
		_timeOffset = (float)GD.RandRange(0.0, 100.0);

		LightEnergy = BaseEnergy;
	}

	public override void _Process(double delta)
	{
		float t = (float)Time.GetTicksMsec() / 1000f * FlickerSpeed + _timeOffset;

		// Sample two octaves of noise for a more organic feel.
		float n = _noise.GetNoise1D(t) * 0.7f
		        + _noise.GetNoise1D(t * 2.3f) * 0.3f;

		// n is in [-1, 1]; map to [BaseEnergy - FlickerAmount, BaseEnergy + FlickerAmount]
		LightEnergy = Mathf.Max(0f, BaseEnergy + n * FlickerAmount);
	}
}
