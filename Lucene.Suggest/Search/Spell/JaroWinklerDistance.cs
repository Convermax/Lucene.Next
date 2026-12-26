namespace Lucene.Search.Spell;

/// <summary>
/// Similarity measure for short strings such as person names.
/// </summary>
/// <seealso href="http://en.wikipedia.org/wiki/Jaro%E2%80%93Winkler_distance">http://en.wikipedia.org/wiki/Jaro%E2%80%93Winkler_distance</seealso>
public class JaroWinklerDistance : IStringDistance
{
    private float threshold = 0.7F;

    /// <summary>
    /// Creates a new distance metric with the default threshold for the Jaro Winkler bonus (0.7)
    /// </summary>
    /// <seealso cref="Threshold"/>
    public JaroWinklerDistance()
    {
    }

    private int[] Matches(string s1, string s2)
    {
        string max, min;
        if (s1.Length > s2.Length)
        {
            max = s1;
            min = s2;
        }
        else
        {
            max = s2;
            min = s1;
        }

        int range = Math.Max(max.Length / 2 - 1, 0);
        int[] matchIndexes = new int[min.Length];
        Arrays.Fill(matchIndexes, -1);
        bool[] matchFlags = new bool[max.Length];
        int matches = 0;
        for (int mi = 0; mi < min.Length; mi++)
        {
            char c1 = min.CharAt(mi);
            for (int xi = Math.Max(mi - range, 0), xn = Math.Min(mi + range + 1, max.Length); xi < xn; xi++)
            {
                if (!matchFlags[xi] && c1 == max.CharAt(xi))
                {
                    matchIndexes[mi] = xi;
                    matchFlags[xi] = true;
                    matches++;
                    break;
                }
            }
        }

        char[] ms1 = new char[matches];
        char[] ms2 = new char[matches];
        for (int i = 0, si = 0; i < min.Length; i++)
        {
            if (matchIndexes[i] != -1)
            {
                ms1[si] = min.CharAt(i);
                si++;
            }
        }

        for (int i = 0, si = 0; i < max.Length; i++)
        {
            if (matchFlags[i])
            {
                ms2[si] = max.CharAt(i);
                si++;
            }
        }

        int transpositions = 0;
        for (int mi = 0; mi < ms1.Length; mi++)
        {
            if (ms1[mi] != ms2[mi])
            {
                transpositions++;
            }
        }

        int prefix = 0;
        for (int mi = 0; mi < min.Length; mi++)
        {
            if (s1.CharAt(mi) == s2.CharAt(mi))
            {
                prefix++;
            }
            else
            {
                break;
            }
        }

        return new int[] { matches, transpositions / 2, prefix, max.Length };
    }

    public virtual float GetDistance(string s1, string s2)
    {
        int[] mtp = Matches(s1, s2);
        float m = mtp[0];
        if (m == 0)
        {
            return 0F;
        }

        float j = ((m / s1.Length + m / s2.Length + (m - mtp[1]) / m)) / 3;
        float jw = j < Threshold ? j : j + Math.Min(0.1F, 1F / mtp[3]) * mtp[2] * (1 - j);
        return jw;
    }

    /// <summary>
    /// Returns the current value of the threshold used for adding the Winkler bonus. The default value
    /// is 0.7.
    /// </summary>
    /// <returns>the current value of the threshold</returns>
    public virtual float Threshold
    {
        get => threshold;
        set => this.threshold = value;
    }

    public override int GetHashCode()
    {
        return 113 * FloatUtils.FloatToIntBits(threshold) * GetType().GetHashCode();
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (null == obj || GetType() != obj.GetType())
            return false;

        JaroWinklerDistance o = (JaroWinklerDistance)obj;
        return (FloatUtils.FloatToIntBits(o.threshold) == FloatUtils.FloatToIntBits(this.threshold));
    }

    public override string ToString()
    {
        return "jarowinkler(" + JavaText.Format(threshold) + ")";
    }
}
