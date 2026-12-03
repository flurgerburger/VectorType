namespace VectorType.Services;

using System.Diagnostics;
using VectorType.Models;

public enum GameState
{
    Ready,
    Playing,
    Paused,
    BossFight,
    Victory,
    GameOver
}

public class GameEngine : IAsyncDisposable
{
    private readonly IWordBankService _wordBank;
    private readonly ISoundService _sound;
    private readonly Random _rnd = new();

    private CancellationTokenSource? _gameCts;
    private Task? _gameLoopTask;
    private readonly Stopwatch _frameStopwatch = new();

    public GameState State { get; private set; } = GameState.Ready;
    public GameMode Mode { get; private set; } = GameMode.Normal;
    public Difficulty Difficulty { get; private set; } = Difficulty.Medium;
    public BackspaceMode BackspaceBehavior { get; private set; } = BackspaceMode.DeselectTarget;
    public DifficultyConfig Config { get; private set; } = DifficultyConfig.GetConfig(Difficulty.Medium);

    // Player Stats & 5-Heart Fractional Health
    public double MaxHearts { get; } = 5.0;
    public double CurrentHearts { get; private set; } = 5.0;
    public int PlayerHealth { get; private set; } = 100;
    public int PlayerMaxHealth { get; private set; } = 100;
    public int PlayerShield { get; private set; } = 50;
    public int PlayerMaxShield { get; private set; } = 50;
    public double ShieldRegenTimer { get; private set; } = 0.0;
    private const double ShieldRegenDelay = 4.0; // Seconds without damage before regen
    public double BossPenaltyFlashTimer { get; private set; } = 0.0;

    public GameStats Stats { get; } = new();

    // Wave Management
    public int CurrentWave { get; private set; } = 1;
    public int TotalNormalWaves { get; private set; } = 3;
    public int EnemiesSpawnedInWave { get; private set; } = 0;
    public int TotalEnemiesInWave { get; private set; } = 8;
    public double SpawnTimer { get; private set; } = 0.0;
    public double WaveBannerTimer { get; private set; } = 0.0;
    private const double WaveBannerDuration = 1.8;

    // Entities
    private readonly List<Enemy> _enemies = [];
    public IReadOnlyList<Enemy> Enemies => _enemies;

    private readonly List<BossEnemy> _bosses = [];
    public IReadOnlyList<BossEnemy> Bosses => _bosses;
    public BossEnemy? CurrentBoss => TargetEnemy as BossEnemy ?? _bosses.FirstOrDefault();
    public Enemy? TargetEnemy { get; private set; }
    public bool LastKeyWasError { get; private set; }
    public double HealFlashTimer { get; private set; } = 0.0;

    // Visual FX
    private readonly List<Particle> _particles = [];
    public IReadOnlyList<Particle> Particles => _particles;

    private readonly List<LaserBeam> _lasers = [];
    public IReadOnlyList<LaserBeam> Lasers => _lasers;

    private readonly List<ShockwaveRing> _shockwaves = [];
    public IReadOnlyList<ShockwaveRing> Shockwaves => _shockwaves;

    public bool IsScreenShaking => ScreenShakeTimer > 0;
    public double ScreenShakeTimer { get; private set; } = 0.0;
    public double DangerWarningIntensity { get; private set; } = 0.0; // 0 to 1

    // Viewport dimensions (px) for responsive full-unit collision & bounds math
    private const double DefaultViewportWidthPx = 1280.0;
    private const double DefaultViewportHeightPx = 720.0;
    public double ViewportWidthPx { get; private set; } = DefaultViewportWidthPx;
    public double ViewportHeightPx { get; private set; } = DefaultViewportHeightPx;

    private readonly record struct EnemyBounds(
        double Left,
        double Right,
        double Top,
        double Bottom,
        double Width,
        double Height);

    public void SetViewportSize(double widthPx, double heightPx)
    {
        if (widthPx > 100.0 && heightPx > 100.0)
        {
            ViewportWidthPx = widthPx;
            ViewportHeightPx = heightPx;

            foreach (var enemy in _enemies)
            {
                ClampEnemyAnchorAndPosition(enemy);
            }
        }
    }

    // Events for reactive Blazor rendering
    public event Action? StateChanged;
    public event Action? ScreenShaken;

    public GameEngine(IWordBankService wordBank, ISoundService sound)
    {
        _wordBank = wordBank;
        _sound = sound;
    }

    public async Task StartGameAsync(GameMode mode, Difficulty difficulty, BackspaceMode backspaceMode = BackspaceMode.DeselectTarget)
    {
        await StopGameLoopAsync();

        Mode = mode;
        Difficulty = difficulty;
        BackspaceBehavior = backspaceMode;
        Config = DifficultyConfig.GetConfig(difficulty);

        CurrentHearts = MaxHearts;
        PlayerMaxHealth = Config.PlayerBaseHealth;
        PlayerHealth = PlayerMaxHealth;
        PlayerMaxShield = Config.PlayerBaseShield;
        PlayerShield = PlayerMaxShield;
        ShieldRegenTimer = 0;
        BossPenaltyFlashTimer = 0;

        CurrentWave = 1;
        TotalNormalWaves = difficulty switch
        {
            Difficulty.Easy => 5,
            Difficulty.Medium => 7,
            Difficulty.Hard => 10,
            _ => 7
        };
        EnemiesSpawnedInWave = 0;
        TotalEnemiesInWave = CalculateEnemiesForWave(CurrentWave);
        SpawnTimer = 0.5; // Quick initial spawn
        TriggerWaveBanner();

        Stats.Reset();
        _enemies.Clear();
        _bosses.Clear();
        _particles.Clear();
        _lasers.Clear();
        _shockwaves.Clear();
        TargetEnemy = null;
        LastKeyWasError = false;
        HealFlashTimer = 0;
        ScreenShakeTimer = 0;

        State = GameState.Playing;
        await _sound.InitializeAsync();

        _gameCts = new CancellationTokenSource();
        _frameStopwatch.Restart();
        _gameLoopTask = RunGameLoopAsync(_gameCts.Token);

        NotifyStateChanged();
    }

    public void PauseGame()
    {
        if (State is GameState.Playing or GameState.BossFight)
        {
            State = GameState.Paused;
            NotifyStateChanged();
        }
    }

    public void ResumeGame()
    {
        if (State is GameState.Paused)
        {
            State = _bosses.Count > 0 ? GameState.BossFight : GameState.Playing;
            _frameStopwatch.Restart();
            NotifyStateChanged();
        }
    }

    public async Task ReturnToMainMenuAsync()
    {
        await StopGameLoopAsync();
        _enemies.Clear();
        _bosses.Clear();
        _particles.Clear();
        _lasers.Clear();
        _shockwaves.Clear();
        TargetEnemy = null;
        LastKeyWasError = false;
        HealFlashTimer = 0;
        ScreenShakeTimer = 0;
        State = GameState.Ready;
        NotifyStateChanged();
    }

    private int CalculateEnemiesForWave(int wave) => Mode switch
    {
        GameMode.Normal => wave switch
        {
            1 => 8,
            2 => 14,
            _ => 20
        },
        GameMode.Endless => 8 + (wave * 4),
        _ => 10
    };

    private int GetMaxConcurrentEnemies()
    {
        return Config.MaxConcurrentEnemies + Math.Min(4, CurrentWave - 1);
    }

    private double GetCurrentSpawnInterval()
    {
        double reduction = (CurrentWave - 1) * 0.12;
        return Math.Max(Config.MinSpawnIntervalSeconds, Config.SpawnIntervalSeconds - reduction);
    }

    private double GetCurrentSpeed()
    {
        double speed = Config.BaseSpeed + ((CurrentWave - 1) * Config.SpeedScalingPerWave);
        return Math.Min(Config.MaxSpeed, speed);
    }

    private async Task RunGameLoopAsync(CancellationToken ct)
    {
        // 60 FPS target loop (~16.6ms)
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(16));

        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (!await timer.WaitForNextTickAsync(ct))
                    break;

                double dt = _frameStopwatch.Elapsed.TotalSeconds;
                _frameStopwatch.Restart();

                // Clamp delta time to avoid large jumps if browser tab paused or tabbed away
                if (dt > 0.1) dt = 0.05;

                if (State is GameState.Playing or GameState.BossFight)
                {
                    await UpdateAsync(dt);
                    NotifyStateChanged();
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[GameEngine Loop Error]: {ex.Message}");
            }
        }
    }

    private async Task UpdateAsync(double dt)
    {
        Stats.ElapsedSeconds += dt;

        // Screen Shake decay
        if (ScreenShakeTimer > 0)
        {
            ScreenShakeTimer = Math.Max(0, ScreenShakeTimer - dt);
        }

        // Boss penalty flash decay
        if (BossPenaltyFlashTimer > 0)
        {
            BossPenaltyFlashTimer = Math.Max(0, BossPenaltyFlashTimer - dt);
        }

        // Heal flash decay
        if (HealFlashTimer > 0)
        {
            HealFlashTimer = Math.Max(0, HealFlashTimer - dt);
        }

        // Wave banner decay
        if (WaveBannerTimer > 0)
        {
            WaveBannerTimer = Math.Max(0, WaveBannerTimer - dt);
        }

        // Shield regeneration logic
        ShieldRegenTimer += dt;
        if (ShieldRegenTimer >= ShieldRegenDelay && PlayerShield < PlayerMaxShield)
        {
            PlayerShield = Math.Min(PlayerMaxShield, PlayerShield + (int)Math.Ceiling(10 * dt));
        }

        // Update visual FX (Lasers and Particles)
        UpdateFx(dt);

        // Danger distance warning calculation
        UpdateDangerIntensity();

        if (State == GameState.Playing)
        {
            await UpdatePlayingStateAsync(dt);
        }
        else if (State == GameState.BossFight)
        {
            await UpdateBossFightStateAsync(dt);
        }
    }

    private async Task UpdatePlayingStateAsync(double dt)
    {
        // 1. Enemy Spawning Logic
        SpawnTimer += dt;
        double interval = GetCurrentSpawnInterval();

        if (SpawnTimer >= interval && 
            _enemies.Count < GetMaxConcurrentEnemies() && 
            EnemiesSpawnedInWave < TotalEnemiesInWave)
        {
            SpawnTimer = 0;
            SpawnEnemy();
        }

        // 2. Enemy Movement, Vertical Speed Capping & Anchor-Based Repulsion
        if (_enemies.Count > 0)
        {
            UpdateEnemyPositionsAndCollisions(dt);
        }

        // Check if any enemy crossed the player's defense line (Y >= 88.0%)
        for (int i = _enemies.Count - 1; i >= 0; i--)
        {
            var enemy = _enemies[i];
            if (enemy.Y >= 88.0)
            {
                await HandleEnemyBreachedAsync(enemy);
                _enemies.RemoveAt(i);
                if (TargetEnemy == enemy)
                {
                    TargetEnemy = null;
                }
            }
        }

        // 3. Wave completion check
        if (Mode == GameMode.Normal)
        {
            if (EnemiesSpawnedInWave >= TotalEnemiesInWave && _enemies.Count == 0)
            {
                if (Difficulty == Difficulty.Hard && CurrentWave % 5 == 0)
                {
                    // On Hard, every 5th wave triggers a Double Boss Fight!
                    await TriggerBossFightAsync(bossCount: 2);
                }
                else if (CurrentWave < TotalNormalWaves)
                {
                    CurrentWave++;
                    EnemiesSpawnedInWave = 0;
                    TotalEnemiesInWave = CalculateEnemiesForWave(CurrentWave);
                    SpawnTimer = 0;
                    TriggerWaveBanner();
                }
                else
                {
                    // Final wave cleared -> Trigger Boss Fight!
                    await TriggerBossFightAsync(bossCount: 1);
                }
            }
        }
        else if (Mode == GameMode.Endless)
        {
            // In endless mode, trigger a boss every 5 waves (double boss on Hard, single boss otherwise)
            if (EnemiesSpawnedInWave >= TotalEnemiesInWave && _enemies.Count == 0)
            {
                if (CurrentWave % 5 == 0)
                {
                    await TriggerBossFightAsync(bossCount: Difficulty == Difficulty.Hard ? 2 : 1);
                }
                else
                {
                    CurrentWave++;
                    EnemiesSpawnedInWave = 0;
                    TotalEnemiesInWave = CalculateEnemiesForWave(CurrentWave);
                    SpawnTimer = 0;
                    TriggerWaveBanner();
                }
            }
        }
    }

    private async Task UpdateBossFightStateAsync(double dt)
    {
        if (_bosses.Count == 0) return;

        foreach (var boss in _bosses)
        {
            boss.AdvanceTime(dt);

            if (boss.IsTimeExpired)
            {
                // Boss unleashes core blast: 1 or 2 hearts of damage to create real urgency
                double bossHeartDamage = _bosses.Count == 1
                    ? (Difficulty == Difficulty.Hard || boss.TimeoutCount > 0 ? 2.0 : 1.0)
                    : 1.0;

                boss.TimeoutCount++;
                await TriggerHeartDamageAsync(bossHeartDamage);
                if (CurrentHearts <= 0)
                {
                    await TriggerGameOverAsync();
                    return;
                }
                // Reset boss timer with penalty
                boss.TimeRemainingSeconds = Config.BossTimeLimitSeconds * 0.5;
                BossPenaltyFlashTimer = 0.4;
                TriggerScreenShake(0.2);
                await _sound.PlayBossAlarmAsync();
            }
        }
    }

    private void UpdateDangerIntensity()
    {
        if (_enemies.Count == 0)
        {
            DangerWarningIntensity = 0.0;
            return;
        }

        double maxY = _enemies.Max(e => e.Y);
        // If an enemy is past 70% of the screen, ramp warning intensity from 0 to 1
        if (maxY > 70.0)
        {
            DangerWarningIntensity = Math.Clamp((maxY - 70.0) / 18.0, 0.0, 1.0);
        }
        else
        {
            DangerWarningIntensity = 0.0;
        }
    }

    private void UpdateFx(double dt)
    {
        // Lasers
        for (int i = _lasers.Count - 1; i >= 0; i--)
        {
            var laser = _lasers[i];
            laser.Life -= dt;
            if (laser.Life <= 0)
            {
                _lasers.RemoveAt(i);
            }
        }

        // Particles
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Life -= dt;
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;

            if (p.Life <= 0 || p.X < 0 || p.X > 100 || p.Y < 0 || p.Y > 100)
            {
                _particles.RemoveAt(i);
            }
        }

        // Shockwave rings
        for (int i = _shockwaves.Count - 1; i >= 0; i--)
        {
            var ring = _shockwaves[i];
            ring.Life -= dt;
            double progress = 1.0 - ring.Opacity;
            ring.Radius = 0.8 + ((ring.MaxRadius - 0.8) * progress);

            if (ring.Life <= 0)
            {
                _shockwaves.RemoveAt(i);
            }
        }
    }

    private void SpawnEnemy()
    {
        EnemiesSpawnedInWave++;

        // Determine enemy type based on wave, difficulty & player health (comeback healer mechanic)
        EnemyType type = EnemyType.Drone;
        double healerChance = CurrentHearts <= 2.5 ? 0.22 : (CurrentHearts < MaxHearts ? 0.10 : 0.04);
        if (_rnd.NextDouble() < healerChance)
        {
            type = EnemyType.Healer;
        }
        else
        {
            int roll = _rnd.Next(100);
            if (roll < 30)
                type = EnemyType.Scout;
            else if (roll < 70)
                type = EnemyType.Drone;
            else if (roll < 90)
                type = EnemyType.Glitch;
            else
                type = EnemyType.Cruiser;
        }

        var activeWords = _enemies.Select(e => e.Word).ToList();
        string word = _wordBank.GetWord(Difficulty, type, activeWords);

        double speed = GetCurrentSpeed();
        int basePoints = 100;

        if (type == EnemyType.Scout)
        {
            speed *= 1.18;
            basePoints = 150;
        }
        else if (type == EnemyType.Cruiser)
        {
            speed *= 0.88;
            basePoints = 250;
        }
        else if (type == EnemyType.Glitch)
        {
            speed *= 1.05;
            basePoints = 200;
        }
        else if (type == EnemyType.Healer)
        {
            speed *= 0.92;
            basePoints = 150;
        }

        bool isTankWord = type == EnemyType.Cruiser || word.Length >= 10;
        double sineAmplitude = isTankWord
            ? 0.35
            : type switch
            {
                EnemyType.Scout => 4.2,
                EnemyType.Glitch => 4.0,
                _ => 1.8
            };

        double sineFrequency = isTankWord
            ? 0.9
            : type switch
            {
                EnemyType.Scout => 2.0 + (_rnd.NextDouble() * 0.4),
                EnemyType.Glitch => 2.1 + (_rnd.NextDouble() * 0.5),
                _ => 1.4 + (_rnd.NextDouble() * 0.4)
            };

        double spawnY = 4.0 + (_rnd.NextDouble() * 3.0);
        double sinePhase = _rnd.NextDouble() * Math.PI * 2.0;

        var enemy = new Enemy
        {
            Word = word,
            Y = spawnY,
            Speed = speed,
            Type = type,
            PointsValue = basePoints,
            SinePhase = sinePhase,
            SineOffset = sinePhase,
            SineTime = 0.0,
            SineAmplitude = sineAmplitude,
            SineFrequency = sineFrequency
        };

        enemy.BaseX = ChooseSpawnAnchorX(enemy);
        ClampEnemyAnchorAndPosition(enemy);

        _enemies.Add(enemy);
    }

    private double GetUnitWidthPx(Enemy enemy)
    {
        bool isSmallScreen = ViewportWidthPx < 640.0;
        double charWidthPx = isSmallScreen ? 10.6 : 12.0;
        double wordWidthPx = enemy.Word.Length * charWidthPx;
        const double shapeWidthPx = 40.0;
        const double paddingXPx = 20.0;
        return Math.Max(wordWidthPx, shapeWidthPx) + paddingXPx;
    }

    private EnemyBounds GetEnemyBounds(Enemy enemy)
    {
        return GetEnemyBoundsAt(enemy, enemy.X, enemy.Y);
    }

    private EnemyBounds GetEnemyBoundsAt(Enemy enemy, double xPct, double yPct)
    {
        bool isSmallScreen = ViewportWidthPx < 640.0;
        double unitWidthPx = GetUnitWidthPx(enemy);
        double wordHeightPx = isSmallScreen ? 24.0 : 28.0;
        const double gapPx = 8.0;
        const double shapeHeightPx = 36.0;
        double totalUnitHeightPx = wordHeightPx + gapPx + shapeHeightPx;
        const double paddingYPx = 10.0;

        double centerXPx = (xPct / 100.0) * ViewportWidthPx;
        double centerYPx = (yPct / 100.0) * ViewportHeightPx;

        double wordTopPx = centerYPx - (totalUnitHeightPx * 0.5);
        double shapeBottomPx = centerYPx + (totalUnitHeightPx * 0.5);

        double leftPx = centerXPx - (unitWidthPx * 0.5);
        double rightPx = centerXPx + (unitWidthPx * 0.5);
        double topPx = wordTopPx - paddingYPx;
        double bottomPx = shapeBottomPx + paddingYPx;

        return new EnemyBounds(leftPx, rightPx, topPx, bottomPx, unitWidthPx, bottomPx - topPx);
    }

    private (double MinAnchorPct, double MaxAnchorPct, double MinCenterPct, double MaxCenterPct, double EffectiveAmplitude) GetAnchorBoundsPct(Enemy enemy)
    {
        double marginPx = Math.Max(16.0, ViewportWidthPx * 0.025);
        double halfUnitWidthPx = GetUnitWidthPx(enemy) * 0.5;

        double minCenterPct = ((marginPx + halfUnitWidthPx) / ViewportWidthPx) * 100.0;
        double maxCenterPct = ((ViewportWidthPx - marginPx - halfUnitWidthPx) / ViewportWidthPx) * 100.0;

        if (minCenterPct >= maxCenterPct)
        {
            return (50.0, 50.0, 50.0, 50.0, 0.0);
        }

        double maxAllowedAmplitude = Math.Max(0.0, (maxCenterPct - minCenterPct) * 0.5);
        double effectiveAmplitude = Math.Min(enemy.SineAmplitude, maxAllowedAmplitude);

        double minAnchorPct = minCenterPct + effectiveAmplitude;
        double maxAnchorPct = maxCenterPct - effectiveAmplitude;
        return (minAnchorPct, maxAnchorPct, minCenterPct, maxCenterPct, effectiveAmplitude);
    }

    private void ClampEnemyAnchorAndPosition(Enemy enemy)
    {
        var (minAnchor, maxAnchor, minCenter, maxCenter, effectiveAmp) = GetAnchorBoundsPct(enemy);
        enemy.BaseX = Math.Clamp(enemy.BaseX, minAnchor, maxAnchor);

        double rawX = enemy.BaseX + Math.Sin(enemy.SineTime * enemy.SineFrequency + enemy.SinePhase) * effectiveAmp;
        enemy.X = Math.Clamp(rawX, minCenter, maxCenter);
    }

    private double ChooseSpawnAnchorX(Enemy newEnemy)
    {
        var (minAnchor, maxAnchor, _, _, effectiveAmp) = GetAnchorBoundsPct(newEnemy);
        if (maxAnchor - minAnchor < 0.5)
        {
            return (minAnchor + maxAnchor) * 0.5;
        }

        const int candidateCount = 21;
        double step = (maxAnchor - minAnchor) / (candidateCount - 1);
        double unitWidthPx = GetUnitWidthPx(newEnemy);
        double clearanceBufferPx = newEnemy.IsTank ? 44.0 : 18.0;
        double swayPx = (effectiveAmp / 100.0) * ViewportWidthPx;

        double bestAnchor = (minAnchor + maxAnchor) * 0.5;
        double bestScore = double.NegativeInfinity;

        for (int c = 0; c < candidateCount; c++)
        {
            double baseCand = minAnchor + (step * c);
            double jitter = (_rnd.NextDouble() - 0.5) * step * 0.35;
            double candAnchor = Math.Clamp(baseCand + jitter, minAnchor, maxAnchor);

            double candCenterPx = (candAnchor / 100.0) * ViewportWidthPx;
            double candLeft = candCenterPx - (unitWidthPx * 0.5) - clearanceBufferPx - swayPx;
            double candRight = candCenterPx + (unitWidthPx * 0.5) + clearanceBufferPx + swayPx;

            double minHorizGapPx = double.MaxValue;
            double overlapPenalty = 0.0;

            foreach (var other in _enemies)
            {
                var otherBounds = GetEnemyBounds(other);
                double otherCenterPx = (other.X / 100.0) * ViewportWidthPx;
                double otherAnchorPx = (other.BaseX / 100.0) * ViewportWidthPx;
                double otherHalfW = otherBounds.Width * 0.5;
                double otherTankBuf = other.IsTank ? 20.0 : 0.0;

                double otherLeft = Math.Min(otherCenterPx, otherAnchorPx) - otherHalfW - otherTankBuf;
                double otherRight = Math.Max(otherCenterPx, otherAnchorPx) + otherHalfW + otherTankBuf;

                double gapPx = Math.Max(candLeft - otherRight, otherLeft - candRight);

                if (gapPx < 0)
                {
                    double spawnZoneWeight = other.Y < 24.0 ? 4.0 : (other.Y < 45.0 ? 2.0 : 0.6);
                    overlapPenalty += (-gapPx) * spawnZoneWeight;
                    minHorizGapPx = Math.Min(minHorizGapPx, gapPx);
                }
                else
                {
                    double weightedGap = other.Y < 45.0 ? gapPx : (gapPx * 1.5) + 30.0;
                    minHorizGapPx = Math.Min(minHorizGapPx, weightedGap);
                }
            }

            double gapReward = minHorizGapPx == double.MaxValue ? 200.0 : Math.Min(minHorizGapPx, 240.0);
            double score = gapReward - overlapPenalty + (_rnd.NextDouble() * 6.0);

            if (score > bestScore)
            {
                bestScore = score;
                bestAnchor = candAnchor;
            }
        }

        return bestAnchor;
    }

    private void UpdateEnemyPositionsAndCollisions(double dt)
    {
        int count = _enemies.Count;
        var effectiveSpeeds = new double[count];

        // Process from bottom-most enemy upward so trailing faster enemies cap speed to slower units ahead
        var order = Enumerable.Range(0, count)
            .OrderByDescending(i => _enemies[i].Y)
            .ToArray();

        for (int k = 0; k < order.Length; k++)
        {
            int idx = order[k];
            var enemy = _enemies[idx];
            double effSpeed = enemy.Speed;
            var boundsE = GetEnemyBounds(enemy);
            double lookaheadPx = Math.Max(4.0, (effSpeed * dt / 100.0) * ViewportHeightPx);

            for (int m = 0; m < k; m++)
            {
                int aheadIdx = order[m];
                var ahead = _enemies[aheadIdx];
                if (ahead.Y <= enemy.Y) continue;

                var boundsAhead = GetEnemyBounds(ahead);
                bool horizBlocked = boundsE.Right > boundsAhead.Left && boundsE.Left < boundsAhead.Right;
                bool vertCatchingUp = boundsE.Bottom + lookaheadPx >= boundsAhead.Top && boundsE.Top < boundsAhead.Bottom;

                if (horizBlocked && vertCatchingUp)
                {
                    effSpeed = Math.Min(effSpeed, effectiveSpeeds[aheadIdx]);
                }
            }

            effectiveSpeeds[idx] = effSpeed;
            enemy.Y += effSpeed * dt;
            enemy.SineTime += dt;
            enemy.SineOffset = enemy.SineTime * enemy.SineFrequency + enemy.SinePhase;
            ClampEnemyAnchorAndPosition(enemy);
        }

        // Smooth anchor-based horizontal repulsion for overlapping full-unit bounding boxes
        const double deadzonePx = 2.0;
        double separationFactor = Math.Clamp(0.32 * (dt / 0.016), 0.18, 0.42);
        double marginPx = Math.Max(16.0, ViewportWidthPx * 0.025);

        for (int i = 0; i < count; i++)
        {
            for (int j = i + 1; j < count; j++)
            {
                var a = _enemies[i];
                var b = _enemies[j];

                var boundsA = GetEnemyBounds(a);
                var boundsB = GetEnemyBounds(b);

                // Check full vertical span overlap
                if (boundsA.Bottom <= boundsB.Top || boundsB.Bottom <= boundsA.Top)
                    continue;

                double overlapPx = Math.Min(boundsA.Right, boundsB.Right) - Math.Max(boundsA.Left, boundsB.Left);
                if (overlapPx <= deadzonePx)
                    continue;

                bool aTank = a.IsTank;
                bool bTank = b.IsTank;

                double weightA;
                double weightB;
                int dirA;
                int dirB;

                if (aTank != bTank)
                {
                    // Heavy tank acts as anchor; steer the agile weaver toward the freer side
                    weightA = aTank ? 0.05 : 0.95;
                    weightB = bTank ? 0.05 : 0.95;

                    var tank = aTank ? a : b;
                    var weaver = aTank ? b : a;
                    var tankBounds = aTank ? boundsA : boundsB;
                    var weaverBounds = aTank ? boundsB : boundsA;

                    double leftSpace = tankBounds.Left - marginPx;
                    double rightSpace = (ViewportWidthPx - marginPx) - tankBounds.Right;

                    int weaverDir;
                    if (Math.Abs(weaver.X - tank.X) < 2.5)
                    {
                        weaverDir = rightSpace >= leftSpace ? 1 : -1;
                    }
                    else
                    {
                        int naturalDir = weaver.X >= tank.X ? 1 : -1;
                        double sideSpace = naturalDir > 0 ? rightSpace : leftSpace;
                        double otherSpace = naturalDir > 0 ? leftSpace : rightSpace;
                        if (sideSpace < weaverBounds.Width * 0.7 && otherSpace > weaverBounds.Width * 1.1)
                        {
                            naturalDir = -naturalDir;
                        }
                        weaverDir = naturalDir;
                    }

                    if (aTank)
                    {
                        dirA = -weaverDir;
                        dirB = weaverDir;
                    }
                    else
                    {
                        dirA = weaverDir;
                        dirB = -weaverDir;
                    }
                }
                else
                {
                    weightA = 0.5;
                    weightB = 0.5;
                    dirA = (a.X < b.X || (Math.Abs(a.X - b.X) < 0.01 && string.CompareOrdinal(a.Id, b.Id) < 0)) ? -1 : 1;
                    dirB = -dirA;
                }

                double pushPct = (((overlapPx - deadzonePx) * separationFactor) / ViewportWidthPx) * 100.0;
                a.BaseX += dirA * pushPct * weightA;
                b.BaseX += dirB * pushPct * weightB;

                ClampEnemyAnchorAndPosition(a);
                ClampEnemyAnchorAndPosition(b);
            }
        }
    }

    private double CalculateBossTimeLimit(int totalChars)
    {
        double targetWpm = Difficulty switch
        {
            Difficulty.Easy => 38.0,
            Difficulty.Medium => 54.0,
            Difficulty.Hard => 66.0,
            _ => 50.0
        };
        double charsPerSecond = (targetWpm * 5.0) / 60.0;
        return Math.Round((totalChars / charsPerSecond) + 4.0, 1);
    }

    private async Task TriggerBossFightAsync(int bossCount = 1)
    {
        State = GameState.BossFight;
        TargetEnemy = null;
        _enemies.Clear();
        _bosses.Clear();

        if (bossCount <= 1)
        {
            string sentence = _wordBank.GetBossSentence(Difficulty, CurrentWave);
            var boss = new BossEnemy { X = 50.0, Y = 24.0, IsTargeted = true };
            boss.InitializeSentence(sentence, CalculateBossTimeLimit(sentence.Length));
            _bosses.Add(boss);
            TargetEnemy = boss;
        }
        else
        {
            string s1 = _wordBank.GetBossSentence(Difficulty, CurrentWave);
            string s2 = _wordBank.GetBossSentence(Difficulty, CurrentWave + 1);

            // Ensure the 2 bosses start with distinct first letters for unambiguous auto-lock
            for (int attempt = 0; attempt < 8 && (s2 == s1 || s2[0] == s1[0]); attempt++)
            {
                s2 = _wordBank.GetBossSentence(Difficulty, CurrentWave + attempt + 2);
            }

            double combinedTime = CalculateBossTimeLimit(s1.Length + s2.Length) + 4.0;

            var boss1 = new BossEnemy { X = 28.0, Y = 22.0, BossName = "CORE ALPHA" };
            boss1.InitializeSentence(s1, combinedTime);

            var boss2 = new BossEnemy { X = 72.0, Y = 22.0, BossName = "CORE OMEGA" };
            boss2.InitializeSentence(s2, combinedTime);

            _bosses.Add(boss1);
            _bosses.Add(boss2);
        }

        TriggerScreenShake(0.05);
        await _sound.PlayBossAlarmAsync();
    }

    // Input Keystroke Dispatcher
    public async Task HandleKeystrokeAsync(char inputChar)
    {
        if (State is not (GameState.Playing or GameState.BossFight))
            return;

        if (char.IsControl(inputChar))
            return;

        // If in Boss Fight, route to locked boss or auto-lock matching boss
        if (State == GameState.BossFight && _bosses.Count > 0)
        {
            await ProcessBossKeystrokeAsync(inputChar);
            return;
        }

        // 3. Process alphanumeric and space keystrokes
        if (char.IsWhiteSpace(inputChar))
        {
            await HandleEnterOrSpaceAsync(isEnter: false);
            return;
        }
        // 1. If we already have a locked target enemy:
        if (TargetEnemy != null && _enemies.Contains(TargetEnemy))
        {
            if (TargetEnemy.MatchesNextChar(inputChar))
            {
                await RegisterSuccessfulKeystrokeAsync(TargetEnemy, inputChar);
            }
            else
            {
                // Mistype penalty: nudge targeted enemy closer to the danger line
                TargetEnemy.Y = Math.Min(87.5, TargetEnemy.Y + 2.0);
                await RegisterFailedKeystrokeAsync();
            }
            return;
        }

        // 2. No target locked: find candidate enemies that start with this letter
        var candidates = _enemies
            .Where(e => e.TypedProgress == 0 && e.MatchesNextChar(inputChar))
            .OrderByDescending(e => e.Y) // Prioritize the one nearest to defense line!
            .ToList();

        if (candidates.Count > 0)
        {
            TargetEnemy = candidates[0];
            TargetEnemy.IsTargeted = true;
            await RegisterSuccessfulKeystrokeAsync(TargetEnemy, inputChar);
        }
        else
        {
            await RegisterFailedKeystrokeAsync();
        }
    }

    public async Task HandleEnterOrSpaceAsync(bool isEnter)
    {
        if (State is not (GameState.Playing or GameState.BossFight))
            return;

        if (State == GameState.BossFight && _bosses.Count > 0)
        {
            await ProcessBossKeystrokeAsync(' ');
            return;
        }

        if (TargetEnemy != null && _enemies.Contains(TargetEnemy))
        {
            if (TargetEnemy.IsFullyTyped)
            {
                await HandleEnemyDestroyedAsync(TargetEnemy);
            }
        }
    }

    private async Task ProcessBossKeystrokeAsync(char inputChar)
    {
        if (_bosses.Count == 0) return;

        BossEnemy? boss = TargetEnemy as BossEnemy;
        if (boss == null || !_bosses.Contains(boss))
        {
            if (_bosses.Count == 1)
            {
                boss = _bosses[0];
                TargetEnemy = boss;
                boss.IsTargeted = true;
            }
            else
            {
                // Auto-lock onto the boss whose next expected char matches inputChar
                boss = _bosses.FirstOrDefault(b =>
                    b.TypedProgress < b.Sentence.Length &&
                    char.ToUpperInvariant(b.Sentence[b.TypedProgress]) == char.ToUpperInvariant(inputChar));

                if (boss != null)
                {
                    TargetEnemy = boss;
                    boss.IsTargeted = true;
                }
                else
                {
                    // Neither boss matched: apply -1.0s penalty to active bosses
                    foreach (var b in _bosses)
                    {
                        b.TimeRemainingSeconds = Math.Max(0.0, b.TimeRemainingSeconds - 1.0);
                    }
                    BossPenaltyFlashTimer = 0.25;
                    await RegisterFailedKeystrokeAsync();
                    return;
                }
            }
        }

        int prevWordIndex = boss.CurrentWordIndex;
        bool matched = boss.RegisterKeystroke(inputChar);
        if (matched)
        {
            LastKeyWasError = false;
            Stats.RegisterKeypress(correct: true);
            SpawnLaserBeam(boss.X, boss.Y, "#38BDF8");
            SpawnImpactSparks(boss.X, boss.Y, 3);
            await _sound.PlayKeystrokeAsync();

            if (boss.CurrentWordIndex > prevWordIndex || boss.IsDestroyed)
            {
                SpawnShatter(boss.X, boss.Y, 14);
                SpawnShockwave(boss.X, boss.Y, "#38BDF8", 9.0);
                TriggerScreenShake(0.05);
            }

            if (boss.IsDestroyed)
            {
                await HandleSingleBossDefeatedAsync(boss);
            }
        }
        else
        {
            // Boss mistype penalty: deduct 1.0s from boss timer and flash subtle feedback
            boss.TimeRemainingSeconds = Math.Max(0.0, boss.TimeRemainingSeconds - 1.0);
            BossPenaltyFlashTimer = 0.25;
            await RegisterFailedKeystrokeAsync();
        }
    }

    private async Task RegisterSuccessfulKeystrokeAsync(Enemy enemy, char inputChar)
    {
        bool hit = enemy.RegisterKeystroke(inputChar);
        if (!hit) return;

        LastKeyWasError = false;
        Stats.RegisterKeypress(correct: true);

        // Micro-knockback (2px-4px equivalent)
        enemy.Y = Math.Max(4.0, enemy.Y - 0.5);

        SpawnLaserBeam(enemy.X, enemy.Y, "#38BDF8");
        SpawnImpactSparks(enemy.X, enemy.Y, 3);
        await _sound.PlayKeystrokeAsync();

        if (enemy.IsFullyTyped)
        {
            await HandleEnemyDestroyedAsync(enemy);
        }
    }

    private async Task RegisterFailedKeystrokeAsync()
    {
        LastKeyWasError = true;
        Stats.RegisterKeypress(correct: false);
        Stats.BreakCombo();
        await _sound.PlayKeyErrorAsync();
    }

    private async Task HandleEnemyDestroyedAsync(Enemy enemy)
    {
        _enemies.Remove(enemy);
        if (TargetEnemy == enemy)
        {
            TargetEnemy = null;
        }

        Stats.RegisterWordDefeated(enemy.PointsValue);

        if (enemy.Type == EnemyType.Healer && CurrentHearts < MaxHearts)
        {
            CurrentHearts = Math.Min(MaxHearts, Math.Round((CurrentHearts + 0.25) * 4.0) / 4.0);
            PlayerHealth = (int)Math.Ceiling((CurrentHearts / MaxHearts) * PlayerMaxHealth);
            HealFlashTimer = 0.6;
        }

        SpawnShatter(enemy.X, enemy.Y, 12);
        SpawnShockwave(enemy.X, enemy.Y, "#38BDF8", 7.5);
        await _sound.PlayEnemyDestroyedAsync(enemy.Type);

        if (Stats.Combo >= 5 && Stats.Combo % 5 == 0)
        {
            await _sound.PlayComboUpAsync(Stats.Combo);
        }
    }

    private async Task HandleSingleBossDefeatedAsync(BossEnemy boss)
    {
        Stats.BossesDefeated++;
        Stats.RegisterWordDefeated(boss.PointsValue);
        TriggerScreenShake(0.05);
        SpawnShatter(boss.X, boss.Y, 15);
        SpawnShockwave(boss.X, boss.Y, "#38BDF8", 12.0);
        await _sound.PlayBossDefeatedAsync();

        _bosses.Remove(boss);
        if (TargetEnemy == boss)
        {
            TargetEnemy = null;
        }

        // Only advance wave / trigger victory once ALL bosses on this wave are defeated
        if (_bosses.Count > 0)
        {
            return;
        }

        if (Mode == GameMode.Normal && CurrentWave >= TotalNormalWaves)
        {
            State = GameState.Victory;
            await _sound.PlayVictoryAsync();
        }
        else
        {
            // Advance to next wave (e.g., Wave 5 -> Wave 6 on Hard, or next Endless wave)
            TargetEnemy = null;
            CurrentWave++;
            EnemiesSpawnedInWave = 0;
            TotalEnemiesInWave = CalculateEnemiesForWave(CurrentWave);
            SpawnTimer = 0;
            State = GameState.Playing;
            TriggerWaveBanner();
        }
    }

    private async Task HandleEnemyBreachedAsync(Enemy enemy)
    {
        Stats.EnemiesBreached++;
        Stats.BreakCombo();

        double heartDamage = enemy.Type switch
        {
            EnemyType.Cruiser => 0.5,
            _ => 0.25
        };

        TriggerScreenShake(0.05);
        SpawnShatter(enemy.X, 88.0, 10);
        SpawnShockwave(enemy.X, 88.0, "#EF4444", 6.0);
        await TriggerHeartDamageAsync(heartDamage);

        if (CurrentHearts <= 0)
        {
            await TriggerGameOverAsync();
        }
    }

    private async Task TriggerHeartDamageAsync(double heartDamage)
    {
        CurrentHearts = Math.Max(0.0, Math.Round((CurrentHearts - heartDamage) * 4.0) / 4.0);
        PlayerHealth = (int)Math.Ceiling((CurrentHearts / MaxHearts) * PlayerMaxHealth);
        Stats.DamageTaken += (int)(heartDamage * 20);
        await _sound.PlayBaseDamageAsync();
    }

    private async Task TriggerBaseDamageAsync(int damage)
    {
        ShieldRegenTimer = 0.0; // Reset regen timer on hit
        Stats.DamageTaken += damage;

        if (PlayerShield > 0)
        {
            if (PlayerShield >= damage)
            {
                PlayerShield -= damage;
                await _sound.PlayShieldHitAsync();
                return;
            }
            else
            {
                int remaining = damage - PlayerShield;
                PlayerShield = 0;
                PlayerHealth = Math.Max(0, PlayerHealth - remaining);
                await _sound.PlayBaseDamageAsync();
            }
        }
        else
        {
            PlayerHealth = Math.Max(0, PlayerHealth - damage);
            await _sound.PlayBaseDamageAsync();
        }
    }

    private async Task TriggerGameOverAsync()
    {
        State = GameState.GameOver;
        TriggerScreenShake(1.2);
        await _sound.PlayGameOverAsync();
        NotifyStateChanged();
    }

    private void TriggerWaveBanner()
    {
        WaveBannerTimer = WaveBannerDuration;
    }

    public void TriggerScreenShake(double duration)
    {
        ScreenShakeTimer = Math.Max(ScreenShakeTimer, duration);
        ScreenShaken?.Invoke();
    }

    private void SpawnLaserBeam(double targetX, double targetY, string color)
    {
        _lasers.Add(new LaserBeam
        {
            StartX = 50.0,
            StartY = 92.0,
            TargetX = targetX,
            TargetY = targetY,
            Color = color
        });
    }

    private void SpawnImpactSparks(double x, double y, int count)
    {
        string[] palette = ["#F4F4F5", "#38BDF8", "#71717A"];
        for (int i = 0; i < count; i++)
        {
            double angle = _rnd.NextDouble() * Math.PI * 2;
            double speed = 10.0 + (_rnd.NextDouble() * 14.0);
            _particles.Add(new Particle
            {
                X = x,
                Y = y,
                Vx = Math.Cos(angle) * speed,
                Vy = Math.Sin(angle) * speed,
                Color = palette[_rnd.Next(palette.Length)],
                Life = 0.18,
                MaxLife = 0.18,
                Size = 0.35 + (_rnd.NextDouble() * 0.2),
                Shape = i % 2 == 0 ? ParticleShape.Square : ParticleShape.Shard,
                AngleRad = angle
            });
        }
    }

    private void SpawnShatter(double x, double y, int count)
    {
        string[] palette = ["#F4F4F5", "#71717A", "#38BDF8"];
        for (int i = 0; i < count; i++)
        {
            double angle = _rnd.NextDouble() * Math.PI * 2;
            double speed = 16.0 + (_rnd.NextDouble() * 24.0);
            _particles.Add(new Particle
            {
                X = x,
                Y = y,
                Vx = Math.Cos(angle) * speed,
                Vy = Math.Sin(angle) * speed,
                Color = palette[_rnd.Next(palette.Length)],
                Life = 0.32 + (_rnd.NextDouble() * 0.18),
                MaxLife = 0.50,
                Size = 0.4 + (_rnd.NextDouble() * 0.35),
                Shape = i % 3 == 0 ? ParticleShape.Square : ParticleShape.Shard,
                AngleRad = angle
            });
        }
    }

    private void SpawnShockwave(double x, double y, string color, double maxRadius)
    {
        _shockwaves.Add(new ShockwaveRing
        {
            X = x,
            Y = y,
            Radius = 0.8,
            MaxRadius = maxRadius,
            Color = color,
            Life = 0.28,
            MaxLife = 0.28
        });
    }

    public void HandleBackspace()
    {
        if (State is not (GameState.Playing or GameState.BossFight))
            return;

        if (BackspaceBehavior == BackspaceMode.DeselectTarget)
        {
            UntargetCurrentEnemy();
            return;
        }

        if (LastKeyWasError)
        {
            LastKeyWasError = false;
            NotifyStateChanged();
            return;
        }

        if (TargetEnemy == null)
            return;

        if (TargetEnemy is BossEnemy boss && _bosses.Contains(boss))
        {
            if (boss.StepBack())
            {
                NotifyStateChanged();
            }
            return;
        }

        if (_enemies.Contains(TargetEnemy) && TargetEnemy.TypedProgress > 0)
        {
            TargetEnemy.TypedProgress--;
            if (TargetEnemy.TypedProgress == 0)
            {
                TargetEnemy.IsTargeted = false;
                TargetEnemy = null;
            }
            NotifyStateChanged();
        }
    }

    public void UntargetCurrentEnemy()
    {
        if (TargetEnemy != null)
        {
            if (State == GameState.BossFight && _bosses.Count > 1 && TargetEnemy is BossEnemy)
            {
                // Allow switching between bosses when double-bossing without resetting sentence progress
                TargetEnemy.IsTargeted = false;
                TargetEnemy = null;
                NotifyStateChanged();
                return;
            }

            if (State != GameState.BossFight)
            {
                TargetEnemy.ResetProgress();
                TargetEnemy = null;
                NotifyStateChanged();
            }
        }
    }

    private void NotifyStateChanged()
    {
        StateChanged?.Invoke();
    }

    private async Task StopGameLoopAsync()
    {
        if (_gameCts != null)
        {
            _gameCts.Cancel();
            if (_gameLoopTask != null)
            {
                try
                {
                    await _gameLoopTask;
                }
                catch (OperationCanceledException) { }
            }
            _gameCts.Dispose();
            _gameCts = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopGameLoopAsync();
        GC.SuppressFinalize(this);
    }
}
