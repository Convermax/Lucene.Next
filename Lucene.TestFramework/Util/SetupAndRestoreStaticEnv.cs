using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Codecs;
using Lucene.Codecs.Lucene104;
using Lucene.Codecs.Simpletext;
using Lucene.Search.Similarities;
using Lucene.Tests.Codecs.Asserting;
using Lucene.Tests.Codecs.Cheapbastard;
using Lucene.Tests.Codecs.Compressing;
using Lucene.Tests.Codecs.Mockrandom;
using Lucene.Tests.Index;
using Lucene.Tests.Search.Similarities;
using static Lucene.Tests.Util.LuceneTestCaseParent;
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
using System.Globalization;
using Lucene.TestFramework.Util;
using System.Reflection;

namespace Lucene.Tests.Util;
public sealed class SetupAndRestoreStaticEnv : BeforeAfterCallback
{
    private readonly Func<Random> randomSupplier;
    private readonly Func<Type> targetClassSupplier;
    private Codec savedCodec;
    private CultureInfo savedLocale;
    private TimeZoneInfo savedTimeZone;
    private InfoStream savedInfoStream;
    private LiveIWCFlushMode flushMode;
    internal CultureInfo locale;
    internal TimeZoneInfo timeZone;
    internal Similarity similarity;
    internal Codec codec;
    /// <summary>
    /// Indicates whether the rule has executed its {@link #before()} method fully.
    /// </summary>
    private bool initialized;
    /// <summary>
    /// </summary>
    /// <remarks>@seeSuppressCodecs</remarks>
    internal HashSet<string> avoidCodecs;
    internal SetupAndRestoreStaticEnv(Func<Random> randomSupplier, Func<Type> targetClassSupplier)
    {
        this.randomSupplier = randomSupplier;
        this.targetClassSupplier = targetClassSupplier;
    }

    internal LuceneTestCaseParent.LiveIWCFlushMode GetLiveIWCFlushMode()
    {
        return flushMode;
    }

    internal class ThreadNameFixingPrintStreamInfoStream : PrintStreamInfoStream
    {
        public ThreadNameFixingPrintStreamInfoStream(System.IO.TextWriter @out) : base(@out)
        {
        }

        public override void Message(string component, string message)
        {
            if ("TP".Equals(component))
            {
                // ignore test points!
                return;
            }

            string name;
            if (Thread.CurrentThread.Name is null)
            {
                name = "<no name>";
            } 
            else if (Thread.CurrentThread.GetName().StartsWith("TEST-", StringComparison.Ordinal))
            {
                // The name of the main thread is way too
                // long when looking at IW verbose output...
                name = "main";
            }
            else
            {
                name = Thread.CurrentThread.GetName();
            }

            stream.Println(component + " " + messageID + " [" + GetTimestamp() + "; " + name + "]: " + message);
        }
    }

    public bool IsInitialized()
    {
        return initialized;
    }

    public void Before()
    {
        // if verbose: print some debugging stuff about which codecs are loaded.
        if (VERBOSE)
        {
            DummySystem.@out.Println("Loaded codecs: " + string.Join(", ", Codec.AvailableCodecs()));
            DummySystem.@out.Println("Loaded postingsFormats: " + string.Join(", ", PostingsFormat.AvailablePostingsFormats()));
        }

        savedInfoStream = InfoStream.GetDefault();
        Random random = randomSupplier.Get();
        bool v = random.NextBoolean();
        if (INFOSTREAM)
        {
            InfoStream.SetDefault(new ThreadNameFixingPrintStreamInfoStream(DummySystem.@out));
        }
        else if (v)
        {
            InfoStream.SetDefault(new NullInfoStream());
        }

        Type targetClass = targetClassSupplier.Get();
        avoidCodecs = new HashSet<string>();
        if (targetClass.IsAnnotationPresent(typeof(SuppressCodecsAttribute)))
        {
            SuppressCodecsAttribute a = targetClass.GetAnnotation<SuppressCodecsAttribute>(typeof(SuppressCodecsAttribute));
            avoidCodecs.AddAll(DummyArrays.AsList(a.value));
        }

        savedCodec = Codec.GetDefault();
        int randomVal = random.NextInt(11);
        if ("default".Equals(TEST_CODEC))
        {
            // just use the default, don't randomize
            codec = savedCodec;
        }
        else if (("random".Equals(TEST_POSTINGSFORMAT) == false) || ("random".Equals(TEST_DOCVALUESFORMAT) == false))
        {
            PostingsFormat format;
            if ("random".Equals(TEST_POSTINGSFORMAT))
            {
                format = new AssertingPostingsFormat();
            }
            else if ("MockRandom".Equals(TEST_POSTINGSFORMAT))
            {
                format = new MockRandomPostingsFormat(new Random(random.NextInt()));
            }
            else
            {
                format = PostingsFormat.ForName(TEST_POSTINGSFORMAT);
            }

            DocValuesFormat dvFormat;
            if ("random".Equals(TEST_DOCVALUESFORMAT))
            {
                dvFormat = new AssertingDocValuesFormat();
            }
            else
            {
                dvFormat = DocValuesFormat.ForName(TEST_DOCVALUESFORMAT);
            }

            codec = new AnonymousAssertingCodec(format, dvFormat);
        }
        else if ("SimpleText".Equals(TEST_CODEC) || ("random".Equals(TEST_CODEC) && randomVal == 9 && LuceneTestCase.Rarely(random) && !ShouldAvoidCodec("SimpleText")))
        {
            codec = new SimpleTextCodec();
        }
        else if ("CheapBastard".Equals(TEST_CODEC) || ("random".Equals(TEST_CODEC) && randomVal == 8 && !ShouldAvoidCodec("CheapBastard") && !ShouldAvoidCodec("Lucene41")))
        {
            // we also avoid this codec if Lucene41 is avoided, since thats the postings format it uses.
            codec = new CheapBastardCodec();
        }
        else if ("Asserting".Equals(TEST_CODEC) || ("random".Equals(TEST_CODEC) && randomVal == 7 && !ShouldAvoidCodec("Asserting")))
        {
            codec = new AssertingCodec();
        }
        else if ("Compressing".Equals(TEST_CODEC) || ("random".Equals(TEST_CODEC) && randomVal == 6 && !ShouldAvoidCodec("Compressing")))
        {
            codec = CompressingCodec.RandomInstance(random);
        }
        else if ("Lucene104".Equals(TEST_CODEC) || ("random".Equals(TEST_CODEC) && randomVal == 5 && !ShouldAvoidCodec("Lucene104")))
        {
            codec = new Lucene104Codec(RandomPicks.RandomFrom(random, Enum.GetValues<Lucene104Codec.Mode>()));
        }
        else if (!"random".Equals(TEST_CODEC))
        {
            codec = Codec.ForName(TEST_CODEC);
        }
        else if ("random".Equals(TEST_POSTINGSFORMAT))
        {
            codec = new RandomCodec(random, avoidCodecs);
        }
        else
        {
            if (Asserts.Enabled && !(false))
                throw new InvalidOperationException("false");
        }

        Codec.SetDefault(codec);
        // Initialize locale/ timezone.
        string testLocale = DummySystem.GetProperty("tests.locale", "random");
        string testTimeZone = DummySystem.GetProperty("tests.timezone", "random");
        // Always pick a random one for consistency (whether tests.locale was specified or not).
        savedLocale = CultureInfo.CurrentCulture;
        CultureInfo randomLocale = LuceneTestCase.RandomLocale(random);
        locale = testLocale.Equals("random") ? randomLocale : LocaleForLanguageTag(testLocale);
        Locale.SetDefault(locale);
        savedTimeZone = TimeZoneInfo.Local;
        TimeZoneInfo randomTimeZone = RandomTimeZone(random);
        timeZone = testTimeZone.Equals("random", StringComparison.Ordinal) ? randomTimeZone : TimeZoneInfo.FindSystemTimeZoneById(testTimeZone);
        //TimeZone.SetDefault(timeZone);
        similarity = new AssertingSimilarity(new RandomSimilarity(random));
        // Check codec restrictions once at class level.
        try
        {
            CheckCodecRestrictions(codec);
        }
        catch (Exception e) when (e is AssumptionViolatedException || e is Xunit.Sdk.SkipException)
        {
            DummySystem.err.Println("NOTE: " + e.GetMessage() + " Suppressed codecs: " + DummyArrays.ToString(avoidCodecs.ToArray()));
            throw;
        }

        // We have "stickiness" so that sometimes all we do is vary the RAM buffer size, other times
        // just the doc count to flush by, else both.
        // This way the assertMemory in DocumentsWriterFlushControl sometimes runs (when we always flush
        // by RAM).
        this.flushMode = random.NextInt(3) switch
        {
            0 => LiveIWCFlushMode.BY_RAM,
            1 => LiveIWCFlushMode.BY_DOCS,
            2 => LiveIWCFlushMode.EITHER,
            _ => throw new InvalidOperationException()};
        initialized = true;
    }

    private sealed class AnonymousAssertingCodec : AssertingCodec
    {
        public override PostingsFormat GetPostingsFormatForField(string field)
        {
            return format;
        }

        public override DocValuesFormat GetDocValuesFormatForField(string field)
        {
            return dvFormat;
        }

        public override string ToString()
        {
            return base.ToString() + ": " + format + ", " + dvFormat;
        }

        private readonly PostingsFormat format;
        private readonly DocValuesFormat dvFormat;
        public AnonymousAssertingCodec(PostingsFormat format, DocValuesFormat dvFormat)
        {
            this.format = format;
            this.dvFormat = dvFormat;
        }
    }

    /// <summary>
    /// Check codec restrictions.
    /// </summary>
    /// <exception cref = "AssumptionViolatedException">if the class does not work with a given codec.</exception>
    private void CheckCodecRestrictions(Codec codec)
    {
        AssumeFalse("Class not allowed to use codec: " + codec.GetName() + ".", ShouldAvoidCodec(codec.GetName()));
        if (codec is RandomCodec && !avoidCodecs.IsEmpty())
        {
            foreach (string name in ((RandomCodec)(codec)).formatNames)
            {
                AssumeFalse("Class not allowed to use postings format: " + name + ".", ShouldAvoidCodec(name));
            }
        }

        PostingsFormat pf = codec.PostingsFormat();
        AssumeFalse("Class not allowed to use postings format: " + pf.GetName() + ".", ShouldAvoidCodec(pf.GetName()));
        AssumeFalse("Class not allowed to use postings format: " + LuceneTestCase.TEST_POSTINGSFORMAT + ".", ShouldAvoidCodec(LuceneTestCase.TEST_POSTINGSFORMAT));
    }

    /// <summary>
    /// After suite cleanup (always invoked).
    /// </summary>
    public void After()
    {
        if (savedCodec != null)
            Codec.SetDefault(savedCodec);
        if (savedInfoStream != null)
            InfoStream.SetDefault(savedInfoStream);
        if (savedLocale != null)
        {
            locale = savedLocale;
#if FEATURE_CULTUREINFO_CURRENTCULTURE_SETTER
                CultureInfo.CurrentCulture = savedLocale;
#else
            Thread.CurrentThread.CurrentCulture = savedLocale;
#endif
        }
        if (savedTimeZone != null)
        {
            timeZone = savedTimeZone;
        }
    }

    /// <summary>
    /// Should a given codec be avoided for the currently executing suite?
    /// </summary>
    private bool ShouldAvoidCodec(string codec)
    {
        return !avoidCodecs.IsEmpty() && avoidCodecs.Contains(codec);
    }
}