namespace VectorType.Models;

public enum ParticleShape
{
    Square,
    Shard
}

public class Particle
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public double X { get; set; }
    public double Y { get; set; }
    public double Vx { get; set; }
    public double Vy { get; set; }
    public string Color { get; set; } = "#F4F4F5";
    public double Life { get; set; } = 0.35;
    public double MaxLife { get; set; } = 0.35;
    public double Size { get; set; } = 0.45;
    public ParticleShape Shape { get; set; } = ParticleShape.Square;
    public double AngleRad { get; set; }

    public double Opacity => MaxLife > 0 ? Math.Clamp(Life / MaxLife, 0.0, 1.0) : 0;
}

public class ShockwaveRing
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public double X { get; set; }
    public double Y { get; set; }
    public double Radius { get; set; } = 0.8;
    public double MaxRadius { get; set; } = 7.5;
    public string Color { get; set; } = "#38BDF8";
    public double Life { get; set; } = 0.28;
    public double MaxLife { get; set; } = 0.28;

    public double Opacity => MaxLife > 0 ? Math.Clamp(Life / MaxLife, 0.0, 1.0) : 0;
}

public class LaserBeam
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public double StartX { get; set; } = 50.0;
    public double StartY { get; set; } = 92.0;
    public double TargetX { get; set; }
    public double TargetY { get; set; }
    public string Color { get; set; } = "#38BDF8";
    public double Life { get; set; } = 0.12;
    public double MaxLife { get; set; } = 0.12;

    public double Opacity => MaxLife > 0 ? Math.Clamp(Life / MaxLife, 0.0, 1.0) : 0;
}
