using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// A very simple merged segment warmer that just ensures data structures are initialized.
/// </summary>
public class SimpleMergedSegmentWarmer /*: Lucene.Index.IndexWriter.IndexReaderWarmer*/
{
    private readonly InfoStream infoStream;
    /// <summary>
    /// Creates a new SimpleMergedSegmentWarmer
    /// </summary>
    /// <param name = "infoStream">InfoStream to log statistics about warming.</param>
    public SimpleMergedSegmentWarmer(InfoStream infoStream)
    {
        this.infoStream = infoStream;
    }

    public virtual void Warm(LeafReader reader)
    {
        long startTime = JavaSystem.CurrentTimeMillis();
        int indexedCount = 0;
        int docValuesCount = 0;
        int normsCount = 0;
        foreach (FieldInfo info in reader.GetFieldInfos())
        {
            if (info.GetIndexOptions() != IndexOptions.None)
            {
                reader.Terms(info.name);
                indexedCount++;
                if (info.HasNorms())
                {
                    reader.GetNormValues(info.name);
                    normsCount++;
                }
            }

            if (info.GetDocValuesType() != DocValuesType.None)
            {
                switch (info.GetDocValuesType())
                {
                    case DocValuesType.Numeric:
                        reader.GetNumericDocValues(info.name);
                        break;
                    case DocValuesType.Binary:
                        reader.GetBinaryDocValues(info.name);
                        break;
                    case DocValuesType.Sorted:
                        reader.GetSortedDocValues(info.name);
                        break;
                    case DocValuesType.SortedNumeric:
                        reader.GetSortedNumericDocValues(info.name);
                        break;
                    case DocValuesType.SortedSet:
                        reader.GetSortedSetDocValues(info.name);
                        break;
                    case DocValuesType.None:
                    default:
                        // unknown dv type
                        if (Asserts.Enabled && !false)
                            throw new InvalidOperationException("false");
                        break;
                }

                docValuesCount++;
            }
        }

        reader.StoredFields().Document(0);
        var dummy = reader.TermVectors()[0];
        if (infoStream.IsEnabled("SMSW"))
        {
            infoStream.Message("SMSW", "Finished warming segment: " + reader + ", indexed=" + indexedCount + ", docValues=" + docValuesCount + ", norms=" + normsCount + ", time=" + (JavaSystem.CurrentTimeMillis() - startTime));
        }
    }
}
