using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;

namespace Lucene.Tests.Analysis;

public class TokenStreamToDot
{
    private readonly TokenStream @in;
    private readonly ICharTermAttribute termAtt;
    private readonly IPositionIncrementAttribute posIncAtt;
    private readonly IPositionLengthAttribute posLengthAtt;
    private readonly IOffsetAttribute offsetAtt;
    private readonly string inputText;
    protected readonly TextWriter @out;
    /// <summary>
    /// If inputText is non-null, and the TokenStream has offsets, we include the surface form in each
    /// arc's label.
    /// </summary>
    public TokenStreamToDot(string inputText, TokenStream @in, TextWriter @out)
    {
        this.@in = @in;
        this.@out = @out;
        this.inputText = inputText;
        termAtt = @in.AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        posIncAtt = @in.AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        posLengthAtt = @in.AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute));
        if (@in.HasAttribute(typeof(IOffsetAttribute)))
        {
            offsetAtt = @in.AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        }
        else
        {
            offsetAtt = null;
        }
    }

    public virtual void ToDot()
    {
        @in.Reset();
        WriteHeader();
        int pos = -1;
        int lastEndPos = -1;
        while (@in.IncrementToken())
        {
            bool isFirst = pos == -1;
            int posInc = posIncAtt.GetPositionIncrement();
            if (isFirst && posInc == 0)
            {
                // TODO: hmm are TS's still allowed to do this...?
                JavaSystem.Err.Println("WARNING: first posInc was 0; correcting to 1");
                posInc = 1;
            }

            if (posInc > 0)
            {
                // New node:
                pos += posInc;
                WriteNode(pos, Convert.ToString(pos));
            }

            if (posInc > 1)
            {
                // Gap!
                WriteArc(lastEndPos, pos, null, "dotted");
            }

            if (isFirst)
            {
                WriteNode(-1, null);
                WriteArc(-1, pos, null, null);
            }

            string arcLabel = termAtt.ToString();
            if (offsetAtt != null)
            {
                int startOffset = offsetAtt.StartOffset();
                int endOffset = offsetAtt.EndOffset();
                // System.out.println("start=" + startOffset + " end=" + endOffset + " len=" +
                // inputText.length());
                if (inputText != null)
                {
                    string fragment = inputText.SubstringFromTo(startOffset, endOffset);
                    if (fragment.Equals(termAtt.ToString()) == false)
                    {
                        arcLabel += " / " + fragment;
                    }
                }
                else
                {
                    arcLabel += " / " + startOffset + "-" + endOffset;
                }
            }

            WriteArc(pos, pos + posLengthAtt.GetPositionLength(), arcLabel, null);
            lastEndPos = pos + posLengthAtt.GetPositionLength();
        }

        @in.End();
        if (lastEndPos != -1)
        {
            // TODO: should we output any final text (from end
            // offsets) on this arc...?
            WriteNode(-2, null);
            WriteArc(lastEndPos, -2, null, null);
        }

        WriteTrailer();
    }

    protected virtual void WriteArc(int fromNode, int toNode, string label, string style)
    {
        @out.Print("  " + fromNode + " -> " + toNode + " [");
        if (label != null)
        {
            @out.Print(" label=\"" + label + "\"");
        }

        if (style != null)
        {
            @out.Print(" style=\"" + style + "\"");
        }

        @out.Println("]");
    }

    protected virtual void WriteNode(int name, string label)
    {
        @out.Print("  " + name);
        if (label != null)
        {
            @out.Print(" [label=\"" + label + "\"]");
        }
        else
        {
            @out.Print(" [shape=point color=white]");
        }

        @out.Println();
    }

    private static readonly string FONT_NAME = "Helvetica";
    /// <summary>
    /// Override to customize.
    /// </summary>
    protected virtual void WriteHeader()
    {
        @out.Println("digraph tokens {");
        @out.Println("  graph [ fontsize=30 labelloc=\"t\" label=\"\" splines=true overlap=false rankdir = \"LR\" ];");
        @out.Println("  // A2 paper size");
        @out.Println("  size = \"34.4,16.5\";");
        // out.println("  // try to fill paper");
        // out.println("  ratio = fill;");
        @out.Println("  edge [ fontname=\"" + FONT_NAME + "\" fontcolor=\"red\" color=\"#606060\" ]");
        @out.Println("  node [ style=\"filled\" fillcolor=\"#e8e8f0\" shape=\"Mrecord\" fontname=\"" + FONT_NAME + "\" ]");
        @out.Println();
    }

    /// <summary>
    /// Override to customize.
    /// </summary>
    protected virtual void WriteTrailer()
    {
        @out.Println("}");
    }
}
