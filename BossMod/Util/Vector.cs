global using VBool = System.Numerics.Vector<int>;
global using VFloat = System.Numerics.Vector<float>;
global using VInt = System.Numerics.Vector<uint>;
global using VV = System.Numerics.Vector;
using System.Runtime.CompilerServices;

namespace BossMod;

public readonly record struct DistFn(Func<WVec, VFloat> Call)
{
    public static DistFn Never => new(_ => VV.Create(float.MaxValue));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public DistFn Inverted()
    {
        var call = Call;
        return new(p => -call(p));
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public DistFn Inverted(bool inverted) => inverted ? Inverted() : this;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public DistFn Grow(float g)
    {
        var call = Call;
        return new(p => call(p) - g);
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public DistFn Shrink(float g)
    {
        var call = Call;
        return new(p => call(p) + g);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PointTest Discretize()
    {
        var call = Call;
        return new(p => call(p) < VFloat.Zero);
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float CallOnce(WPos p) => Call(new(p))[0];

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DistFn operator |(DistFn a, DistFn b) => new(p => VV.Min(a.Call(p), b.Call(p)));
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DistFn operator &(DistFn a, DistFn b) => new(p => VV.Max(a.Call(p), b.Call(p)));
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DistFn operator -(DistFn a) => a.Inverted();
}

public readonly record struct GoalFn(Func<WVec, VFloat> Call)
{
    public static GoalFn Empty => new(_ => VFloat.Zero);
}

public readonly record struct PointTest(Func<WVec, VBool> Call)
{
    public static PointTest Never => new(_ => VBool.Zero);
    public static PointTest Always => new(_ => VBool.AllBitsSet);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PointTest operator |(PointTest a, PointTest b) => new(p => a.Call(p) | b.Call(p));
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PointTest operator &(PointTest a, PointTest b) => new(p => a.Call(p) & b.Call(p));
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PointTest operator ^(PointTest a, PointTest b) => new(p => a.Call(p) ^ b.Call(p));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PointTest Inverted()
    {
        var call = Call;
        return new(p => ~call(p));
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PointTest Inverted(bool inverted) => inverted ? Inverted() : this;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public RayTest AtDestination()
    {
        var call = Call;
        return new((_, to) => call(to));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool CallOnce(WPos p) => Call(new(p))[0] != 0;
}

public readonly record struct RayTest(Func<WVec, WVec, VBool> Call)
{
    public static RayTest Never => new((_, _) => VBool.Zero);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static RayTest operator |(RayTest a, RayTest b) => new((from, to) => a.Call(from, to) | b.Call(from, to));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool CallOnce(WPos from, WPos to) => Call(new(from), new(to))[0] != 0;
}

#pragma warning disable CA1708 // bug
public static class VectorExtensions
{
    extension(VFloat source)
    {
        public VFloat Abs() => VV.Abs(source);
        public VFloat Sign() => VV.BitwiseAnd(~VV.IsZero(source), VV.CopySign(VFloat.One, source));
        public VBool Mask() => VV.As<float, int>(source);

        public VBool AlmostEqual(float value, float eps) => (source - value).Abs() < eps;

        public static VFloat operator /(VFloat a, float b) => a / VV.Create(b);
        public static VFloat operator /(float a, VFloat b) => VV.Create(a) / b;
        public static VFloat operator +(VFloat a, float b) => a + VV.Create(b);
        public static VFloat operator -(VFloat a, float b) => a - VV.Create(b);
        public static VFloat operator -(float a, VFloat b) => VV.Create(a) - b;

        public static VBool operator <=(VFloat a, VFloat b) => VV.LessThanOrEqual(a, b);
        public static VBool operator <=(VFloat a, float b) => VV.LessThanOrEqual(a, VV.Create(b));
        public static VBool operator >=(VFloat a, VFloat b) => VV.GreaterThanOrEqual(a, b);
        public static VBool operator >=(VFloat a, float b) => VV.GreaterThanOrEqual(a, VV.Create(b));
        public static VBool operator <(VFloat a, VFloat b) => VV.LessThan(a, b);
        public static VBool operator <(VFloat a, float b) => VV.LessThan(a, VV.Create(b));
        public static VBool operator >(VFloat a, VFloat b) => VV.GreaterThan(a, b);
        public static VBool operator >(VFloat a, float b) => VV.GreaterThan(a, VV.Create(b));
    }

    extension<T>(Vector<T> mask)
    {
        public Vector<U> WithValue<U>(Vector<U> values) => mask.As<T, U>() & values;
    }
}
