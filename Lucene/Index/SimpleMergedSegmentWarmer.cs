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
        foreach (FieldInfo info in reader.FieldInfos)
        {
            if (info.IndexOptions != IndexOptions.None)
            {
                reader.GetTerms(info.Name);
                indexedCount++;
                if (info.HasNorms)
                {
                    reader.GetNormValues(info.Name);
                    normsCount++;
                }
            }

            if (info.DocValuesType != DocValuesType.None)
            {
                switch (info.DocValuesType)
                {
                    case DocValuesType.Numeric:
                        reader.GetNumericDocValues(info.Name);
                        break;
                    case DocValuesType.Binary:
                        reader.GetBinaryDocValues(info.Name);
                        break;
                    case DocValuesType.Sorted:
                        reader.GetSortedDocValues(info.Name);
                        break;
                    case DocValuesType.SortedNumeric:
                        reader.GetSortedNumericDocValues(info.Name);
                        break;
                    case DocValuesType.SortedSet:
                        reader.GetSortedSetDocValues(info.Name);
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

        reader.GetStoredFields().GetDocument(0);
        var dummy = reader.GetTermVectors()[0];
        if (infoStream.IsEnabled("SMSW"))
        {
            infoStream.Message("SMSW", "Finished warming segment: " + reader + ", indexed=" + indexedCount + ", docValues=" + docValuesCount + ", norms=" + normsCount + ", time=" + (JavaSystem.CurrentTimeMillis() - startTime));
        }
    }
}
