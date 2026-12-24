namespace Lucene.Util;

public class PrintStreamInfoStream : InfoStream
{
    // Used for printing messages
    private static readonly AtomicInt32 MESSAGE_ID = new AtomicInt32();
    protected readonly int messageID;
    protected readonly TextWriter stream;
    public PrintStreamInfoStream(TextWriter stream) : this(stream, MESSAGE_ID.GetAndIncrement())
    {
    }

    public PrintStreamInfoStream(TextWriter stream, int messageID)
    {
        // Java's PrintStream takes messages from several threads, a StreamWriter breaks.
        this.stream = TextWriter.Synchronized(stream);
        this.messageID = messageID;
    }

    public override void Message(string component, string message)
    {
        stream.Println(component + " " + messageID + " [" + GetTimestamp() + "; " + Thread.CurrentThread.GetName() + "]: " + message);
    }

    public override bool IsEnabled(string component)
    {
        return true;
    }

    public override void Dispose()
    {
        if (!IsSystemStream())
        {
            stream.Dispose();
        }
    }

    [SuppressForbidden(reason: "System.out/err detection")]
    public virtual bool IsSystemStream()
    {
        return stream == JavaSystem.@out || stream == JavaSystem.err;
    }

    /// <summary>
    /// Returns the current time as string for insertion into log messages.
    /// </summary>
    protected virtual string GetTimestamp()
    {
        return Instant.Now().ToString();
    }
}
