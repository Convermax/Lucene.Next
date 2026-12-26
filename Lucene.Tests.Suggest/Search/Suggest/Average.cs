namespace Lucene.Search.Suggest;

/// <summary>
/// Average with standard deviation.
/// </summary>
/// <param name="avg">Average (in milliseconds).</param>
/// <param name="stddev">Standard deviation (in milliseconds).</param>
internal record Average(double Avg, double Stddev)
{
    public override string ToString()
    {
        return string.Format(Locale.Root, "{0:F0} [+- {1:F2}]", Avg, Stddev);
    }

    internal static Average From(IList<double> values)
    {
        double sum = 0;
        double sumSquares = 0;

        foreach (double l in values)
        {
            sum += l;
            sumSquares += l * l;
        }

        double avg = sum / (double)values.Count;
        return new Average((sum / (double)values.Count), Math.Sqrt(sumSquares / (double)values.Count - avg * avg));
    }
}
