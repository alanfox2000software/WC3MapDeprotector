using War3Net.CodeAnalysis.Jass.Extensions;

namespace WC3MapDeprotector;

public class FourCC : IEquatable<FourCC>
{
    public string Value { get; init; }

    public FourCC(string fourCC)
    {
        if (fourCC == null)
        {
            DebugSettings.Warn("empty FourCC");
        }

        fourCC = (fourCC ?? "").PadRight(4, '\0');

        if (fourCC.Length == 4)
        {
            Value = fourCC;
        }
        else if (fourCC.Length == 9 && fourCC[4] == ':')
        {
            Value = fourCC.Substring(0, 4);
        }
        else
        {
            Value = fourCC.Substring(0, Math.Min(4, fourCC.Length)).PadRight(4, '\0');
            DebugSettings.Warn("Invalid FourCC syntax");
        }
    }

    public static FourCC FromJassRawCode(int jassRawCode)
    {
        return new FourCC(jassRawCode.ToFourCC());
    }

    public static FourCC FromObjectID(int objectID)
    {
        return new FourCC(objectID.InvertEndianness().ToFourCC());
    }

    public int ToObjectID()
    {
        return ToJassRawCode().InvertEndianness();
    }

    public int ToJassRawCode()
    {
        return Value?.FromFourCCToInt() ?? 0;
    }

    public override string ToString()
    {
        return Value;
    }

    public bool Equals(FourCC other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;
        return string.Equals(Value, other.Value, StringComparison.Ordinal);
    }

    public override bool Equals(object obj)
    {
        return Equals(obj as FourCC);
    }

    public override int GetHashCode()
    {
        return Value != null ? StringComparer.Ordinal.GetHashCode(Value) : 0;
    }

    public static bool operator ==(FourCC left, FourCC right)
    {
        if (left is null) return right is null;
        return left.Equals(right);
    }

    public static bool operator !=(FourCC left, FourCC right)
    {
        return !(left == right);
    }

    public static implicit operator string(FourCC fourCC)
    {
        return fourCC?.Value;
    }

    public static implicit operator FourCC(string value)
    {
        return new FourCC(value);
    }
}