namespace Lucene.Util;

/// <summary>
/// <para>
/// Debugging API for Lucene classes such as <see cref="Lucene.Index.IndexWriter"/> and <see cref="Lucene.Index.SegmentInfos"/>.
/// </para>
/// <para>
/// NOTE: Enabling infostreams may cause performance degradation in some components.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class InfoStream : IDisposable
{
    /// <summary>
    /// Instance of InfoStream that does no logging at all.
    /// </summary>
    public static readonly InfoStream NO_OUTPUT = new SilentInfoStream();
    private sealed class SilentInfoStream : InfoStream
    {
        public override void Message(string component, string message)
        {
            if (Asserts.Enabled && !false)
                throw new InvalidOperationException("message() should not be called when isEnabled returns false");
        }

        public override bool IsEnabled(string component)
        {
            return false;
        }

        public override void Dispose()
        {
        }
    }

    /// <summary>
    /// prints a message
    /// </summary>
    public abstract void Message(string component, string message);
    /// <summary>
    /// returns true if messages are enabled and should be posted to <see cref="Message"/>.
    /// </summary>
    public abstract bool IsEnabled(string component);
    private static InfoStream defaultInfoStream = NO_OUTPUT;
    /// <summary>
    /// The default <c>InfoStream</c> used by a newly instantiated classes.
    /// </summary>
    /// <seealso cref="SetDefault"/>
    public static InfoStream GetDefault()
    {
        lock (typeof(InfoStream))
        {
            return defaultInfoStream;
        }
    }

    /// <summary>
    /// Sets the default <c>InfoStream</c> used by a newly instantiated classes. It cannot be <c>null</c>, to disable logging use <see cref="NO_OUTPUT"/>.
    /// </summary>
    /// <seealso cref="GetDefault"/>
    public static void SetDefault(InfoStream infoStream)
    {
        lock (typeof(InfoStream))
        {
            if (infoStream == null)
            {
                throw new ArgumentException("Cannot set InfoStream default implementation to null. " + "To disable logging use InfoStream.NO_OUTPUT");
            }

            defaultInfoStream = infoStream;
        }
    }

    public abstract void Dispose();
}
