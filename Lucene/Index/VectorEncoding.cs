namespace Lucene.Index;

// The numbers are Java's ordinals, the index files hold them. Java's field byteSize is a method, see below.
/// <summary>
/// The numeric datatype of the vector values.
/// </summary>
public enum VectorEncoding
{
    /// <summary>
    /// Encodes vector using 8 bits of precision per sample. Values provided with higher precision (eg:
    /// queries provided as float) *must* be in the range [-128, 127]. NOTE: this can enable
    /// significant storage savings and faster searches, at the cost of some possible loss of
    /// precision.
    /// </summary>
    Byte,

    /// <summary>
    /// Encodes vector using 32 bits of precision per sample in IEEE floating point format.
    /// </summary>
    Float32,

    /// <summary>
    /// Encodes vector using 16 bits of precision per sample in IEEE half-precision floating-point
    /// format.
    /// </summary>
    Float16
}

public static class VectorEncodingUtils
{
    /// <summary>
    /// The number of bytes required to encode a scalar in this format. A vector will nominally require
    /// dimension * byteSize bytes of storage.
    /// </summary>
    public static int ByteSize(this VectorEncoding encoding)
    {
        return encoding switch
        {
            VectorEncoding.Byte => 1,
            VectorEncoding.Float32 => 4,
            VectorEncoding.Float16 => 2,
        };
    }

    /// <summary>
    /// Returns true if this is a floating-point encoding (<c>FLOAT32</c> or <c>FLOAT16</c>).
    /// </summary>
    public static bool IsFloatingPoint(this VectorEncoding encoding)
    {
        return encoding == VectorEncoding.Float32 || encoding == VectorEncoding.Float16;
    }
}
