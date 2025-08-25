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

namespace Lucene.Queryparser.Flexible.Standard.Parser;
public class TokenMgrError : Exception
{
    /// <summary>
    /// The version identifier for this Serializable class.
    /// Increment only if the <i>serialized</i> form of the
    /// class changes.
    /// </summary>
    private static readonly long serialVersionUID = 1L;
    /*
     * Ordinals for various reasons why an Error of this type can be thrown.
     */
    /// <summary>
    /// Lexical error occurred.
    /// </summary>
    public static readonly int LEXICAL_ERROR = 0;
    /// <summary>
    /// An attempt was made to create a second instance of a static token manager.
    /// </summary>
    public static readonly int STATIC_LEXER_ERROR = 1;
    /// <summary>
    /// Tried to change to an invalid lexical state.
    /// </summary>
    public static readonly int INVALID_LEXICAL_STATE = 2;
    /// <summary>
    /// Detected (and bailed out of) an infinite loop in the token manager.
    /// </summary>
    public static readonly int LOOP_DETECTED = 3;
    /// <summary>
    /// Indicates the reason why the exception is thrown. It will have
    /// one of the above 4 values.
    /// </summary>
    internal int errorCode;
    /// <summary>
    /// Replaces unprintable characters by their escaped (or unicode escaped)
    /// equivalents in the given string
    /// </summary>
    protected static string AddEscapes(string str)
    {
        StringBuilder retval = new StringBuilder();
        char ch;
        for (int i = 0; i < str.Length(); i++)
        {
            switch (str.CharAt(i))
            {
                case '\b':
                    retval.Append("\\b");
                    continue;
                case '\t':
                    retval.Append("\\t");
                    continue;
                case '\n':
                    retval.Append("\\n");
                    continue;
                case '\f':
                    retval.Append("\\f");
                    continue;
                case '\r':
                    retval.Append("\\r");
                    continue;
                case '"':
                    retval.Append("\\\"");
                    continue;
                case '\'':
                    retval.Append("\\'");
                    continue;
                case '\\':
                    retval.Append("\\\\");
                    continue;
                default:
                    if ((ch = str.CharAt(i)) < 0x20 || ch > 0x7e)
                    {
                        string s = "0000" + Convert.ToString(ch, 16);
                        retval.Append("\\u" + s.Substring(s.Length() - 4, s.Length()));
                    }
                    else
                    {
                        retval.Append(ch);
                    }

                    continue;
                    break;
            }
        }

        return retval.ToString();
    }

    /// <summary>
    /// Returns a detailed message for the Error when it is thrown by the
    /// token manager to indicate a lexical error.
    /// Parameters :
    ///    EOFSeen     : indicates if EOF caused the lexical error
    ///    lexState    : lexical state in which this error occurred
    ///    errorLine   : line number when the error occurred
    ///    errorColumn : column number when the error occurred
    ///    errorAfter  : prefix that was seen before this error occurred
    ///    curchar     : the offending character
    /// Note: You can customize the lexical error message by modifying this method.
    /// </summary>
    protected static string LexicalErr(bool EOFSeen, int lexState, int errorLine, int errorColumn, string errorAfter, int curChar)
    {
        return ("Lexical error at line " + errorLine + ", column " + errorColumn + ".  Encountered: " + (EOFSeen ? "<EOF>" : ("'" + AddEscapes(String.ValueOf(curChar)) + "' (" + curChar + "),")) + (errorAfter == null || errorAfter.Length() == 0 ? "" : " after prefix \"" + AddEscapes(errorAfter) + "\"")) + (lexState == 0 ? "" : " (in lexical state " + lexState + ")");
    }

    /// <summary>
    /// You can also modify the body of this method to customize your error messages.
    /// For example, cases like LOOP_DETECTED and INVALID_LEXICAL_STATE are not
    /// of end-users concern, so you can return something like :
    /// 
    ///     "Internal Error : Please file a bug report .... "
    /// 
    /// from this method for such cases in the release version of your parser.
    /// </summary>
    public virtual string GetMessage()
    {
        return base.GetMessage();
    }

    /*
     * Constructors of various flavors follow.
     */
    /// <summary>
    /// No arg constructor.
    /// </summary>
    public TokenMgrError()
    {
    }

    /// <summary>
    /// Constructor with message and reason.
    /// </summary>
    public TokenMgrError(string message, int reason) : base(message)
    {
        errorCode = reason;
    }

    /// <summary>
    /// Full Constructor.
    /// </summary>
    public TokenMgrError(bool EOFSeen, int lexState, int errorLine, int errorColumn, string errorAfter, int curChar, int reason) : this(LexicalErr(EOFSeen, lexState, errorLine, errorColumn, errorAfter, curChar), reason)
    {
    }
}