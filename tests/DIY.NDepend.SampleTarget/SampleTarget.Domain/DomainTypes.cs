using System.Diagnostics.CodeAnalysis;

namespace SampleTarget.Domain;

// Intentional naming violation (missing 'I' prefix) -> ND6001
public interface BadNamedRepository
{
    string GetItem(int id);
}

public interface IEmptyMarker { } // ND3002

// Deep inheritance hierarchy (DIT > 4) -> ND3003
public class Layer1Base { public virtual int Depth => 1; }
public class Layer2Base : Layer1Base { public override int Depth => 2; }
public class Layer3Base : Layer2Base { public override int Depth => 3; }
public class Layer4Base : Layer3Base { public override int Depth => 4; }
public class Layer5Leaf : Layer4Base { public override int Depth => 5; }

// Mutable struct -> ND3004
public struct MutablePoint
{
    public int X;
    public int Y;
}

// Clean immutable struct
public readonly struct ImmutablePoint
{
    public readonly int X;
    public readonly int Y;
    public ImmutablePoint(int x, int y) { X = x; Y = y; }
}

[Obsolete("Use ModernService instead.")]
public class LegacyService
{
    public string Execute() => "legacy";
}

// Dead code candidates (internal unused) -> ND4001, ND4002, ND4003
internal sealed class DeadHelperType
{
    private int _deadField;

    private int DeadMethod()
    {
        _deadField = 42;
        return _deadField;
    }
}

public class DomainItem
{
    public int Id { get; }
    public string Name { get; }

    public DomainItem(int id, string name)
    {
        Id = id;
        Name = name;
    }

    [SuppressMessage("Performance", "ND7005", Justification = "Kept as instance method for API shape")]
    public string FormatLabel(string prefix) => $"{prefix}:item";
}
