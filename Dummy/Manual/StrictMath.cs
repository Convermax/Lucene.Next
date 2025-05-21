using J2N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class StrictMath
{
    public static float Abs(float v)
    {
        if (float.IsNaN(v))
            return float.NaN;
        if (float.IsInfinity(v))
            return float.PositiveInfinity;
        return float.Abs(v);
    }
    public static double Abs(double v)
    {
        if (double.IsNaN(v))
            return double.NaN;
        if (double.IsInfinity(v))
            return double.PositiveInfinity;
        return double.Abs(v);
    }

    public static double Asin(double x)
    {
        return Math.Asin(x);
    }

    public static double Cos(double angle)
    {
        return Math.Cos(angle);
    }

    public static int Max(int aY, int bY)
    {
        return Math.Max(aY, bY);
    }

    public static float Max(float aY, float bY)
    {
        if (float.IsNaN(aY) || float.IsNaN(bY))
            return float.NaN;
        if (float.NegativeZero == aY && bY == 0)
            return 0;
        if (float.NegativeZero == bY && aY == 0)
            return 0;
        return Math.Max(aY, bY);
    }
    public static double Max(double aY, double bY)
    {
        if (double.IsNaN(aY) || double.IsNaN(bY))
            return double.NaN;
        if (double.NegativeZero == aY && bY == 0)
            return 0;
        if (double.NegativeZero == bY && aY == 0)
            return 0;
        return Math.Max(aY, bY);
    }

    public static int Min(int aY, int bY)
    {
        return Math.Min(aY, bY);
    }
    public static float Min(float aY, float bY)
    {
        if (float.IsNaN(aY) || float.IsNaN(bY))
            return float.NaN;
        if (float.NegativeZero == aY && bY == 0)
            return float.NegativeZero;
        if (float.NegativeZero == bY && aY == 0)
            return float.NegativeZero;
        return Math.Min(aY, bY);
    }


    public static double Min(double aY, double bY)
    {
        if (double.IsNaN(aY) || double.IsNaN(bY))
            return double.NaN;
        if (double.NegativeZero == aY && bY == 0)
            return double.NegativeZero;
        if (double.NegativeZero == bY && aY == 0)
            return double.NegativeZero;
        return Math.Min(aY, bY);
    }

    public static double Sin(double angle)
    {
        return Math.Sin(angle);
    }

    public static double Sqrt(double oneMinusXSqInv)
    {
        return Math.Sqrt(oneMinusXSqInv);
    }

    public static double ToRadians(double angle)
    {
        return (Math.PI / 180d) * angle;
    }
}
