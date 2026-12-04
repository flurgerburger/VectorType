namespace VectorType.Models;

/// <summary>
/// Centralized per-archetype balancing constants and guide metadata for enemies and bosses.
/// </summary>
public sealed class EnemyConfig
{
    public EnemyType Type { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public double SpeedMultiplier { get; init; } = 1.0;
    public double MistakePenaltyY { get; init; } = 2.0;
    public double MistakeTimerPenaltySeconds { get; init; } = 0.0;
    public int BasePoints { get; init; } = 100;
    public double BreachHeartDamage { get; init; } = 0.25;
    public double SineAmplitude { get; init; } = 1.8;
    public double SineFrequencyBase { get; init; } = 1.4;
    public double SineFrequencyJitter { get; init; } = 0.4;

    private static readonly IReadOnlyDictionary<EnemyType, EnemyConfig> Definitions =
        new Dictionary<EnemyType, EnemyConfig>
        {
            [EnemyType.Scout] = new EnemyConfig
            {
                Type = EnemyType.Scout,
                Name = "Scout",
                Description = "fast interceptor with short words. surges forward sharply on mistypes.",
                SpeedMultiplier = 1.22,
                MistakePenaltyY = 2.8,
                BasePoints = 150,
                BreachHeartDamage = 0.25,
                SineAmplitude = 4.2,
                SineFrequencyBase = 2.0,
                SineFrequencyJitter = 0.4
            },
            [EnemyType.Drone] = new EnemyConfig
            {
                Type = EnemyType.Drone,
                Name = "Drone",
                Description = "balanced standard unit with medium words and steady descent.",
                SpeedMultiplier = 1.00,
                MistakePenaltyY = 2.0,
                BasePoints = 100,
                BreachHeartDamage = 0.25,
                SineAmplitude = 1.8,
                SineFrequencyBase = 1.4,
                SineFrequencyJitter = 0.4
            },
            [EnemyType.Cruiser] = new EnemyConfig
            {
                Type = EnemyType.Cruiser,
                Name = "Cruiser",
                Description = "heavy hull with long words. descends slowly, resists mistypes, deals double breach damage.",
                SpeedMultiplier = 0.78,
                MistakePenaltyY = 1.2,
                BasePoints = 250,
                BreachHeartDamage = 0.5,
                SineAmplitude = 0.35,
                SineFrequencyBase = 0.9,
                SineFrequencyJitter = 0.0
            },
            [EnemyType.Glitch] = new EnemyConfig
            {
                Type = EnemyType.Glitch,
                Name = "Glitch",
                Description = "erratic zig-zag trajectory with heightened mistype surge.",
                SpeedMultiplier = 1.08,
                MistakePenaltyY = 2.4,
                BasePoints = 200,
                BreachHeartDamage = 0.25,
                SineAmplitude = 4.0,
                SineFrequencyBase = 2.1,
                SineFrequencyJitter = 0.5
            },
            [EnemyType.Healer] = new EnemyConfig
            {
                Type = EnemyType.Healer,
                Name = "Healer",
                Description = "support unit. restores a quarter heart when destroyed; mild mistype advance.",
                SpeedMultiplier = 0.90,
                MistakePenaltyY = 1.5,
                BasePoints = 150,
                BreachHeartDamage = 0.25,
                SineAmplitude = 1.8,
                SineFrequencyBase = 1.4,
                SineFrequencyJitter = 0.4
            },
            [EnemyType.Boss] = new EnemyConfig
            {
                Type = EnemyType.Boss,
                Name = "Boss",
                Description = "stationary flagship. type the full sentence before the timer expires; mistypes cost 1.0s.",
                SpeedMultiplier = 0.0,
                MistakePenaltyY = 0.0,
                MistakeTimerPenaltySeconds = 1.0,
                BasePoints = 2500,
                BreachHeartDamage = 1.0
            }
        };

    public static IReadOnlyList<EnemyConfig> All { get; } =
    [
        Definitions[EnemyType.Scout],
        Definitions[EnemyType.Drone],
        Definitions[EnemyType.Cruiser],
        Definitions[EnemyType.Glitch],
        Definitions[EnemyType.Healer],
        Definitions[EnemyType.Boss]
    ];

    public static EnemyConfig Get(EnemyType type) =>
        Definitions.TryGetValue(type, out var config) ? config : Definitions[EnemyType.Drone];

    /// <summary>
    /// Computes descent speed multiplier combining archetype speed and word-length scaling
    /// (longer words descend slower; shorter words descend faster).
    /// </summary>
    public static double GetWordLengthSpeedFactor(int wordLength, DifficultyConfig difficultyConfig)
    {
        double referenceLength = (difficultyConfig.MinWordLength + difficultyConfig.MaxWordLength) * 0.5;
        double lengthDelta = wordLength - referenceLength;
        return Math.Clamp(1.0 - (lengthDelta * 0.045), 0.72, 1.22);
    }
}
