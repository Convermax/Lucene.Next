namespace Lucene.Util;

/// <summary>
/// Math functions that trade off accuracy for speed.
/// </summary>
public class SloppyMath
{
    /// <summary>
    /// <para>
    /// Returns the Haversine distance in meters between two points specified in decimal degrees
    /// (latitude/longitude). This works correctly even if the dateline is between the two points.
    /// </para>
    /// <para>
    /// Error is at most 4E-1 (40cm) from the actual haversine distance, but is typically much
    /// smaller for reasonable distances: around 1E-5 (0.01mm) for distances less than 1000km.
    /// </para>
    /// </summary>
    /// <param name="lat1">Latitude of the first point.</param>
    /// <param name="lon1">Longitude of the first point.</param>
    /// <param name="lat2">Latitude of the second point.</param>
    /// <param name="lon2">Longitude of the second point.</param>
    /// <returns>distance in meters.</returns>
    public static double HaversinMeters(double lat1, double lon1, double lat2, double lon2)
    {
        return HaversinMeters(HaversinSortKey(lat1, lon1, lat2, lon2));
    }

    /// <summary>
    /// Returns the Haversine distance in meters between two points given the previous result from
    /// <see cref="HaversinSortKey(double, double, double, double)"/>
    /// </summary>
    /// <returns>distance in meters.</returns>
    public static double HaversinMeters(double sortKey)
    {
        return ToMeters * 2 * Asin(Math.Min(1, Math.Sqrt(sortKey * 0.5)));
    }

    /// <summary>
    /// Returns a sort key for distance. This is less expensive to compute than <see cref="HaversinMeters(double, double, double, double)"/>, but it always compares the same. This can be
    /// converted into an actual distance with <see cref="HaversinMeters(double)"/>, which effectively does
    /// the second half of the computation.
    /// </summary>
    public static double HaversinSortKey(double lat1, double lon1, double lat2, double lon2)
    {
        double x1 = MathUtils.ToRadians(lat1);
        double x2 = MathUtils.ToRadians(lat2);
        double h1 = 1d - Cos(x1 - x2);
        double h2 = 1d - Cos(MathUtils.ToRadians(lon1 - lon2));
        double h = h1 + Cos(x1) * Cos(x2) * h2;
        // clobber crazy precision so subsequent rounding does not create ties.
        return BitConverter.Int64BitsToDouble(DoubleUtils.DoubleToRawInt64Bits(h) & unchecked((long)0xFFFFFFFFFFFFFFF8L));
    }

    /// <summary>
    /// <para>
    /// Returns the trigonometric cosine of an angle.
    /// </para>
    /// <para>
    /// Error is around 1E-15.
    /// </para>
    /// <para>
    /// Special cases:
    /// </para>
    /// <list type="bullet">
    /// <item><description>If the argument is <c>NaN</c> or an infinity, then the result is <c>NaN</c>.</description></item>
    /// </list>
    /// </summary>
    /// <param name="a">an angle, in radians.</param>
    /// <returns>the cosine of the argument.</returns>
    /// <remarks>See <c>Math.Cos(double)</c></remarks>
    public static double Cos(double a)
    {
        if (a < 0.0)
        {
            a = -a;
        }

        if (a > SinCosMaxValueForIntModulo)
        {
            return Math.Cos(a);
        }

        // index: possibly outside tables range.
        int index = (int)(a * SinCosIndexer + 0.5);
        double delta = (a - index * SinCosDeltaHi) - index * SinCosDeltaLo;
        // Making sure index is within tables range.
        // Last value of each table is the same than first, so we ignore it (tabs size minus one) for
        // modulo.
        // index % (SinCosTabsSize-1)
        index &= (SinCosTabsSize - 2);
        double indexCos = cosTab[index];
        double indexSin = sinTab[index];
        return indexCos + delta * (-indexSin + delta * (-indexCos * OneDivF2 + delta * (indexSin * OneDivF3 + delta * indexCos * OneDivF4)));
    }

    // because asin(-x) = -asin(x), asin(x) only needs to be computed on [0,1].
    // ---> we only have to compute asin(x) on [0,1].
    // For values not close to +-1, we use look-up tables;
    // for values near +-1, we use code derived from fdlibm.
    /// <summary>
    /// <para>
    /// Returns the arc sine of a value.
    /// </para>
    /// <para>
    /// The returned angle is in the range <i>-pi</i>/2 through <i>pi</i>/2. Error is around 1E-7.
    /// </para>
    /// <para>
    /// Special cases:
    /// </para>
    /// <list type="bullet">
    /// <item><description>If the argument is <c>NaN</c> or its absolute value is greater than 1, then the result
    ///       is <c>NaN</c>.</description></item>
    /// </list>
    /// </summary>
    /// <param name="a">the value whose arc sine is to be returned.</param>
    /// <returns>arc sine of the argument</returns>
    /// <remarks>See <c>Math.Asin(double)</c></remarks>
    public static double Asin(double a)
    {
        bool negateResult;
        if (a < 0.0)
        {
            a = -a;
            negateResult = true;
        }
        else
        {
            negateResult = false;
        }

        if (a <= AsinMaxValueForTabs)
        {
            int index = (int)(a * AsinIndexer + 0.5);
            double delta = a - index * AsinDelta;
            double result = asinTab[index] + delta * (asinDer1DivF1Tab[index] + delta * (asinDer2DivF2Tab[index] + delta * (asinDer3DivF3Tab[index] + delta * asinDer4DivF4Tab[index])));
            return negateResult ? -result : result;
        }
        else
        {
            // value > AsinMaxValueForTabs, or value is NaN
            // This part is derived from fdlibm.
            if (a < 1.0)
            {
                double t = (1.0 - a) * 0.5;
                double p = t * (AsinPs0 + t * (AsinPs1 + t * (AsinPs2 + t * (AsinPs3 + t * (AsinPs4 + t * AsinPs5)))));
                double q = 1.0 + t * (AsinQs1 + t * (AsinQs2 + t * (AsinQs3 + t * AsinQs4)));
                double s = Math.Sqrt(t);
                double z = s + s * (p / q);
                double result = AsinPio2Hi - ((z + z) - AsinPio2Lo);
                return negateResult ? -result : result;
            }
            else
            {
                // value >= 1.0, or value is NaN
                if (a == 1.0)
                {
                    return negateResult ? -Math.PI / 2 : Math.PI / 2;
                }
                else
                {
                    return double.NaN;
                }
            }
        }
    }

    // some sloppyish stuff, do we really need this to be done in a sloppy way?
    // unless it is performance sensitive, we should try to remove.
    // This is performance sensitive, check SloppySinBenchmark and RectangleBenchmark
    private static readonly double Pio2 = Math.PI / 2D;
    /// <summary>
    /// <para>
    /// Returns the trigonometric sine of an angle converted as a cos operation.
    /// </para>
    /// <para>
    /// Error is around 1E-12.
    /// </para>
    /// <para>
    /// Note that this is not quite right... e.g. sin(0) != 0
    /// </para>
    /// <para>
    /// Special cases:
    /// </para>
    /// <list type="bullet">
    /// <item><description>If the argument is <c>NaN</c> or an infinity, then the result is <c>NaN</c>.</description></item>
    /// </list>
    /// </summary>
    /// <param name="a">an angle, in radians.</param>
    /// <returns>the sine of the argument.</returns>
    /// <remarks>See <c>Math.Sin(double)</c></remarks>
    public static double Sin(double a)
    {
        return Cos(a - Pio2);
    }

    // Earth's mean radius, in meters and kilometers; see
    // http://earth-info.nga.mil/GandG/publications/tr8350.2/wgs84fin.pdf
    // equatorial radius
    private static readonly double ToMeters = 6371008.7714D;
    // cos/asin
    private static readonly double OneDivF2 = 1d / 2;
    private static readonly double OneDivF3 = 1d / 6;
    private static readonly double OneDivF4 = 1d / 24;
    // 1.57079632673412561417e+00 first 33 bits of pi/2
    private static readonly double Pio2Hi = BitConverter.Int64BitsToDouble(0x3FF921FB54400000L);
    // 6.07710050650619224932e-11 pi/2 - Pio2Hi
    private static readonly double Pio2Lo = BitConverter.Int64BitsToDouble(0x3DD0B4611A626331);
    private static readonly double TwopiHi = 4d * Pio2Hi;
    private static readonly double TwopiLo = 4d * Pio2Lo;
    private static readonly int SinCosTabsSize = (1 << 11) + 1;
    private static readonly double SinCosDeltaHi = TwopiHi / (SinCosTabsSize - 1);
    private static readonly double SinCosDeltaLo = TwopiLo / (SinCosTabsSize - 1);
    private static readonly double SinCosIndexer = 1d / (SinCosDeltaHi + SinCosDeltaLo);
    private static readonly double[] sinTab = new double[SinCosTabsSize];
    private static readonly double[] cosTab = new double[SinCosTabsSize];
    // Max abs value for fast modulo, above which we use regular angle normalization.
    // This value must be < (int.MaxValue / SinCosIndexer), to stay in range of int type.
    // The higher it is, the higher the error, but also the faster it is for lower values.
    // If you set it to ((int.MaxValue / SinCosIndexer) * 0.99), worse accuracy on double range
    // is about 1e-10.
    internal static readonly double SinCosMaxValueForIntModulo = ((int.MaxValue >> 9) / SinCosIndexer) * 0.99;
    // Supposed to be >= sin(77.2deg), as fdlibm code is supposed to work with values > 0.975,
    // but seems to work well enough as long as value >= sin(25deg).
    private static readonly double AsinMaxValueForTabs = StrictMath.Sin(MathUtils.ToRadians(73.0));
    private static readonly int AsinTabsSize = (1 << 13) + 1;
    private static readonly double AsinDelta = AsinMaxValueForTabs / (AsinTabsSize - 1);
    private static readonly double AsinIndexer = 1d / AsinDelta;
    private static readonly double[] asinTab = new double[AsinTabsSize];
    private static readonly double[] asinDer1DivF1Tab = new double[AsinTabsSize];
    private static readonly double[] asinDer2DivF2Tab = new double[AsinTabsSize];
    private static readonly double[] asinDer3DivF3Tab = new double[AsinTabsSize];
    private static readonly double[] asinDer4DivF4Tab = new double[AsinTabsSize];
    // 1.57079632679489655800e+00
    private static readonly double AsinPio2Hi = BitConverter.Int64BitsToDouble(0x3FF921FB54442D18L);
    // 6.12323399573676603587e-17
    private static readonly double AsinPio2Lo = BitConverter.Int64BitsToDouble(0x3C91A62633145C07L);
    //  1.66666666666666657415e-01
    private static readonly double AsinPs0 = BitConverter.Int64BitsToDouble(0x3fc5555555555555L);
    // -3.25565818622400915405e-01
    private static readonly double AsinPs1 = BitConverter.Int64BitsToDouble(unchecked((long)0xbfd4d61203eb6f7dL));
    //  2.01212532134862925881e-01
    private static readonly double AsinPs2 = BitConverter.Int64BitsToDouble(0x3fc9c1550e884455L);
    // -4.00555345006794114027e-02
    private static readonly double AsinPs3 = BitConverter.Int64BitsToDouble(unchecked((long)0xbfa48228b5688f3bL));
    //  7.91534994289814532176e-04
    private static readonly double AsinPs4 = BitConverter.Int64BitsToDouble(0x3f49efe07501b288L);
    //  3.47933107596021167570e-05
    private static readonly double AsinPs5 = BitConverter.Int64BitsToDouble(0x3f023de10dfdf709L);
    // -2.40339491173441421878e+00
    private static readonly double AsinQs1 = BitConverter.Int64BitsToDouble(unchecked((long)0xc0033a271c8a2d4bL));
    //  2.02094576023350569471e+00
    private static readonly double AsinQs2 = BitConverter.Int64BitsToDouble(0x40002ae59c598ac8L);
    // -6.88283971605453293030e-01
    private static readonly double AsinQs3 = BitConverter.Int64BitsToDouble(unchecked((long)0xbfe6066c1b8d0159L));
    //  7.70381505559019352791e-02
    private static readonly double AsinQs4 = BitConverter.Int64BitsToDouble(0x3fb3b8c5b12e9282L);
    /* Initializes look-up tables. */
    static SloppyMath()
    {
        // sin and cos
        int SIN_COS_PI_INDEX = (SinCosTabsSize - 1) / 2;
        int SIN_COS_PI_MUL_2_INDEX = 2 * SIN_COS_PI_INDEX;
        int SIN_COS_PI_MUL_0_5_INDEX = SIN_COS_PI_INDEX / 2;
        int SIN_COS_PI_MUL_1_5_INDEX = 3 * SIN_COS_PI_INDEX / 2;
        for (int i = 0; i < SinCosTabsSize; i++)
        {
            // angle: in [0,2*PI].
            double angle = i * SinCosDeltaHi + i * SinCosDeltaLo;
            double sinAngle = StrictMath.Sin(angle);
            double cosAngle = StrictMath.Cos(angle);
            // For indexes corresponding to null cosine or sine, we make sure the value is zero
            // and not an epsilon. This allows for a much better accuracy for results close to zero.
            if (i == SIN_COS_PI_INDEX)
            {
                sinAngle = 0.0;
            }
            else if (i == SIN_COS_PI_MUL_2_INDEX)
            {
                sinAngle = 0.0;
            }
            else if (i == SIN_COS_PI_MUL_0_5_INDEX)
            {
                cosAngle = 0.0;
            }
            else if (i == SIN_COS_PI_MUL_1_5_INDEX)
            {
                cosAngle = 0.0;
            }

            sinTab[i] = sinAngle;
            cosTab[i] = cosAngle;
        }

        // asin
        for (int i = 0; i < AsinTabsSize; i++)
        {
            // x: in [0,AsinMaxValueForTabs].
            double x = i * AsinDelta;
            asinTab[i] = StrictMath.Asin(x);
            double oneMinusXSqInv = 1.0 / (1 - x * x);
            double oneMinusXSqInv0_5 = StrictMath.Sqrt(oneMinusXSqInv);
            double oneMinusXSqInv1_5 = oneMinusXSqInv0_5 * oneMinusXSqInv;
            double oneMinusXSqInv2_5 = oneMinusXSqInv1_5 * oneMinusXSqInv;
            double oneMinusXSqInv3_5 = oneMinusXSqInv2_5 * oneMinusXSqInv;
            asinDer1DivF1Tab[i] = oneMinusXSqInv0_5;
            asinDer2DivF2Tab[i] = (x * oneMinusXSqInv1_5) * OneDivF2;
            asinDer3DivF3Tab[i] = ((1d + 2d * x * x) * oneMinusXSqInv2_5) * OneDivF3;
            asinDer4DivF4Tab[i] = ((5d + 2d * x * (2d + x * (5d - 2d * x))) * oneMinusXSqInv3_5) * OneDivF4;
        }
    }
}
