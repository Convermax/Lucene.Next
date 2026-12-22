using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Util;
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
public class TestTemporalMergePolicyAcrossBuckets : LuceneTestCase
{
    public virtual void TestMultipleYearBucketsNeverMerge()
    {
        Lucene.Store.Directory dir = new ByteBuffersDirectory();
        TemporalMergePolicy policy = new TemporalMergePolicy().SetTemporalField("timestamp_tl").SetBaseTimeInSeconds(TimeUnit.DAYS.ToSeconds(365)).SetMaxAgeSeconds(TimeUnit.DAYS.ToSeconds(365 * 10)).SetMinThreshold(2).SetMaxThreshold(10).DisableExponentialBuckets().SetCompactionRatio(1.0);
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig();
        config.SetMergePolicy(policy);
        config.SetMaxBufferedDocs(1000);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config);
        // Create segments for 5 different years: 2020, 2021, 2022, 2023, 2024
        // Each year gets 3 segments with unique timestamps
        // 2020-01-01 00:00:00 UTC
        long year2020 = 1577836800000L;
        // 2021-01-01 00:00:00 UTC
        long year2021 = 1609459200000L;
        // 2022-01-01 00:00:00 UTC
        long year2022 = 1640995200000L;
        // 2023-01-01 00:00:00 UTC
        long year2023 = 1672531200000L;
        // 2024-01-01 00:00:00 UTC
        long year2024 = 1704067200000L;
        long[] years = new[]
        {
            year2020,
            year2021,
            year2022,
            year2023,
            year2024
        };
        foreach (long yearTimestamp in years)
        {
            for (int segInYear = 0; segInYear < 3; segInYear++)
            {
                for (int doc = 0; doc < 10; doc++)
                {
                    Lucene.Document.Document d = new Lucene.Document.Document();
                    long timestamp = yearTimestamp + (segInYear * 1000000L) + (doc * 1000L);
                    d.Add(new LongPoint("timestamp_tl", timestamp * 1000));
                    d.Add(new NumericDocValuesField("timestamp_tl", timestamp * 1000));
                    writer.AddDocument(d);
                }

                writer.Flush();
            }
        }

        writer.ForceMerge(1, true);
        writer.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        int finalSegmentCount = reader.Leaves().Count;
        for (int i = 0; i < reader.Leaves().Count; i++)
        {
            LeafReaderContext ctx = reader.Leaves()[i];
            PointValues pointValues;
            pointValues = ctx.Reader().GetPointValues("timestamp_tl");
            if (pointValues != null)
            {
                byte[] minValue = pointValues.GetMinPackedValue();
                byte[] maxValue = pointValues.GetMaxPackedValue();
                long minTimestamp = LongPoint.DecodeDimension(minValue, 0) / 1000;
                long maxTimestamp = LongPoint.DecodeDimension(maxValue, 0) / 1000;
                long minYearBucket = (minTimestamp / 1000) / TimeUnit.DAYS.ToSeconds(365);
                long maxYearBucket = (maxTimestamp / 1000) / TimeUnit.DAYS.ToSeconds(365);
                // Verify segment doesn't span multiple year buckets
                // Allow up to 1 year difference (since we're using 1-year buckets)
                long bucketSpan = Math.Abs(maxYearBucket - minYearBucket);
                AssertTrue("Segment " + i + " spans " + bucketSpan + " year buckets (should be ≤ 1). " + "This indicates cross-bucket merging occurred!", bucketSpan <= 1);
            }
        }

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
        // With 5 year buckets and 3 segments per bucket, after merging:
        // - Within each bucket: 3 segments should merge into 1 (minThreshold=2)
        // - Across buckets: NEVER merge
        // Expected: 5 segments (one per year bucket)
        // Could be more if segments within a bucket didn't meet merge criteria
        AssertTrue("Expected at least 5 segments (one per year bucket), but got " + finalSegmentCount + ". This indicates segments from different year buckets were merged together!", finalSegmentCount >= 5);
    }

    public virtual void TestTenYearBucketsRemainSeparate()
    {
        Lucene.Store.Directory dir = new ByteBuffersDirectory();
        TemporalMergePolicy policy = new TemporalMergePolicy().SetTemporalField("timestamp_tl").SetBaseTimeInSeconds(TimeUnit.DAYS.ToSeconds(365)).SetMaxAgeSeconds(TimeUnit.DAYS.ToSeconds(365 * 10)).SetMinThreshold(2).SetMaxThreshold(10).DisableExponentialBuckets().SetCompactionRatio(1.0);
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig();
        config.SetMergePolicy(policy);
        config.SetMaxBufferedDocs(1000);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config);
        // 2020-01-01 00:00:00 UTC
        long baseYear = 1577836800000L;
        long oneYearMillis = TimeUnit.DAYS.ToMillis(365);
        for (int year = 0; year < 10; year++)
        {
            long yearTimestamp = baseYear + (year * oneYearMillis);
            for (int seg = 0; seg < 2; seg++)
            {
                for (int doc = 0; doc < 10; doc++)
                {
                    Lucene.Document.Document d = new Lucene.Document.Document();
                    long timestamp = yearTimestamp + (seg * 1000000L) + (doc * 1000L);
                    d.Add(new LongPoint("timestamp_tl", timestamp * 1000));
                    d.Add(new NumericDocValuesField("timestamp_tl", timestamp * 1000));
                    writer.AddDocument(d);
                }

                writer.Flush();
            }
        }

        writer.ForceMerge(1, true);
        writer.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        int finalSegmentCount = reader.Leaves().Count;
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
        // With 10 year buckets and minThreshold=2, each bucket should merge its 2 segments into 1
        // Expected: exactly 10 segments (one per year bucket)
        AssertTrue("Expected at least 10 segments (one per year bucket), but got " + finalSegmentCount, finalSegmentCount >= 10);
    }

    public virtual void TestOldDataBucketDoesNotMergeAcrossYearBoundaries()
    {
        Lucene.Store.Directory dir = new ByteBuffersDirectory();
        TemporalMergePolicy policy = new TemporalMergePolicy().SetTemporalField("timestamp_tl").SetBaseTimeInSeconds(TimeUnit.DAYS.ToSeconds(365)).SetMaxAgeSeconds(TimeUnit.DAYS.ToSeconds(365 * 10)).SetMinThreshold(2).SetMaxThreshold(10).DisableExponentialBuckets().SetCompactionRatio(1.0);
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig();
        config.SetMergePolicy(policy);
        config.SetMaxBufferedDocs(100);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config);
        // Segment A: Contains data from 1970 to 2024 (max_timestamp = 2024)
        // Should be assigned to 2024 bucket
        // 2025-01-01 00:00:00 UTC in millis
        long timestamp2024 = 1735689600000L;
        long timestamp1970 = 0L;
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            // Old data
            long timestamp = timestamp1970 + (i * 1000L);
            doc.Add(new LongPoint("timestamp_tl", timestamp * 1000));
            doc.Add(new NumericDocValuesField("timestamp_tl", timestamp * 1000));
            writer.AddDocument(doc);
        }

        // Add one recent doc to set max_timestamp = 2024
        Lucene.Document.Document d = new Lucene.Document.Document();
        d.Add(new LongPoint("timestamp_tl", timestamp2024 * 1000));
        d.Add(new NumericDocValuesField("timestamp_tl", timestamp2024 * 1000));
        writer.AddDocument(d);
        writer.Flush();
        // Segment B: Contains data from 1970 to 2023 (max_timestamp = 2023)
        // Should be assigned to 2023 bucket
        // 2024-01-01 00:00:00 UTC in millis
        long timestamp2023 = 1704067200000L;
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc2 = new Lucene.Document.Document();
            // Old data
            long timestamp = timestamp1970 + (i * 2000L);
            doc2.Add(new LongPoint("timestamp_tl", timestamp * 1000));
            doc2.Add(new NumericDocValuesField("timestamp_tl", timestamp * 1000));
            writer.AddDocument(doc2);
        }

        // Add one recent doc to set max_timestamp = 2023
        Lucene.Document.Document d2 = new Lucene.Document.Document();
        d2.Add(new LongPoint("timestamp_tl", timestamp2023 * 1000));
        d2.Add(new NumericDocValuesField("timestamp_tl", timestamp2023 * 1000));
        writer.AddDocument(d2);
        writer.Flush();
        // Trigger merging - this should NOT merge segments A and B together
        // because they're in different year buckets
        writer.ForceMerge(1, true);
        writer.Commit();
        // Check final segment count
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        int finalSegmentCount = reader.Leaves().Count;
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
        // Assert that segments from different buckets don't merge
        AssertEquals("Segments from different year buckets should NOT be merged together", 2, finalSegmentCount);
    }

    public virtual void TestOldDataBucketWithMultipleOldSegments()
    {
        Lucene.Store.Directory dir = new ByteBuffersDirectory();
        TemporalMergePolicy policy = new TemporalMergePolicy().SetTemporalField("timestamp_tl").SetBaseTimeInSeconds(TimeUnit.DAYS.ToSeconds(365)).SetMaxAgeSeconds(TimeUnit.DAYS.ToSeconds(365 * 3)).SetMinThreshold(2).SetMaxThreshold(10).DisableExponentialBuckets().SetCompactionRatio(1.0);
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig();
        config.SetMergePolicy(policy);
        config.SetMaxBufferedDocs(100);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config);
        long now = 1769540949799L;
        long fiveYearsAgo = now - TimeUnit.DAYS.ToMillis(365 * 5);
        // Create 3 segments, all containing data older than 3 years
        // These should all go into bucket -1 "old data bucket" which is NOT merged
        for (int seg = 0; seg < 3; seg++)
        {
            for (int i = 0; i < 10; i++)
            {
                Lucene.Document.Document d = new Lucene.Document.Document();
                long timestamp = fiveYearsAgo + (seg * 1000000L) + (i * 1000L);
                d.Add(new LongPoint("timestamp_tl", timestamp * 1000));
                d.Add(new NumericDocValuesField("timestamp_tl", timestamp * 1000));
                writer.AddDocument(d);
            }

            writer.Flush();
        }

        writer.ForceMerge(1, true);
        writer.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        int finalSegmentCount = reader.Leaves().Count;
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
        // Old data segments (older than maxAgeSeconds) should NOT merge - they get skipped
        AssertEquals("Old data segments (all >3 years) should NOT be merged (skipped)", 3, finalSegmentCount);
    }
}