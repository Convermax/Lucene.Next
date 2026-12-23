using static Lucene.Index.IndexWriter;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Index;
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
        long startTime = DummySystem.CurrentTimeMillis();
        int indexedCount = 0;
        int docValuesCount = 0;
        int normsCount = 0;
        foreach (FieldInfo info in reader.GetFieldInfos())
        {
            if (info.GetIndexOptions() != IndexOptions.NONE)
            {
                reader.Terms(info.name);
                indexedCount++;
                if (info.HasNorms())
                {
                    reader.GetNormValues(info.name);
                    normsCount++;
                }
            }

            if (info.GetDocValuesType() != DocValuesType.NONE)
            {
                switch (info.GetDocValuesType())
                {
                    case DocValuesType.NUMERIC:
                        reader.GetNumericDocValues(info.name);
                        break;
                    case DocValuesType.BINARY:
                        reader.GetBinaryDocValues(info.name);
                        break;
                    case DocValuesType.SORTED:
                        reader.GetSortedDocValues(info.name);
                        break;
                    case DocValuesType.SORTED_NUMERIC:
                        reader.GetSortedNumericDocValues(info.name);
                        break;
                    case DocValuesType.SORTED_SET:
                        reader.GetSortedSetDocValues(info.name);
                        break;
                    case DocValuesType.NONE:
                    default:
                        // unknown dv type
                        if (Asserts.Enabled && !(false))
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
            infoStream.Message("SMSW", "Finished warming segment: " + reader + ", indexed=" + indexedCount + ", docValues=" + docValuesCount + ", norms=" + normsCount + ", time=" + (DummySystem.CurrentTimeMillis() - startTime));
        }
    }
}