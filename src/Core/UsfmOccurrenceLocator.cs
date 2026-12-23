using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace TamilDivineName.Paratext95
{
    /// <summary>
    /// One divine-name occurrence with its exact position in the book text.
    /// All offsets are absolute offsets into the book USFM that was located.
    /// </summary>
    public sealed class LocatedOccurrence
    {
        public string Key;
        public string Kind;
        public string BookCode;
        public int Chapter;
        public string Verse;
        public int Ordinal;

        /// <summary>The whole occurrence: the \nd ...\nd* span, or the bare word for a lexical match.</summary>
        public int SpanStart;
        public int SpanLength;

        /// <summary>The name text that a profile replaces (markers and surrounding spaces excluded).</summary>
        public int NameStart;
        public int NameLength;

        public string BaseName;
        public string SourceRightJoin;

        /// <summary>The previous Tamil word as written (-1 when there is none).</summary>
        public int PreviousStart;
        public int PreviousLength;
        public string PreviousWord;
        public string SourceLeftJoin;
        public bool LeftBlocked;

        public string NextWord;
        public bool RightBlocked;

        public int SpanEnd { get { return SpanStart + SpanLength; } }
    }

    /// <summary>
    /// The single place that decides where divine names are. The scanner and
    /// the publication renderer both use it, so they cannot disagree.
    /// </summary>
    public static class UsfmOccurrenceLocator
    {
        /// <summary>Chapter number used for text before the first \c marker.</summary>
        public const int IntroChapter = 0;

        /// <summary>Verse label used for text between \c and the first \v (for example a Psalm title).</summary>
        public const string PreVerse = "0";

        // Footnotes are out of the text flow: running text reads straight across them.
        private const char NoteMask = '\uFFFF';

        // Headings and titles interrupt the text: nothing joins across them.
        private const char HeadingMask = '\uFFFE';

        private static readonly Regex ChapterRegex =
            new Regex(@"\\c[ \t]+(?<n>[0-9]+)", RegexOptions.Compiled);

        private static readonly Regex VerseRegex =
            new Regex(@"\\v\s+(?<v>[0-9]+[a-z]?(?:-[0-9]+[a-z]?)?)(?![0-9A-Za-z])", RegexOptions.Compiled);

        private static readonly Regex NdRegex =
            new Regex(@"\\\+?nd\s+(?<name>.*?)\\\+?nd\*", RegexOptions.Singleline | RegexOptions.Compiled);

        private static readonly Regex NoteRegex =
            new Regex(@"\\(?<m>fe|f|ef|ex|x)\s.*?\\\k<m>\*", RegexOptions.Singleline | RegexOptions.Compiled);

        private static readonly Regex HeadingRegex =
            new Regex(@"\\(?:s[0-9]?|ms[0-9]?|mr|r|sr|sp|d|qa|mt[0-9]?|mte[0-9]?|imt[0-9]?|is[0-9]?|h|toc[0-9]?|toca[0-9]?|cl|cd|rem|id|ide)(?=\s)[^\r\n]*",
                      RegexOptions.Compiled);

        private static readonly Regex LexicalRegex =
            new Regex(@"(?<![\u0B80-\u0BFF])(?:கர்த்த(?:ர்|ரை|ருக்கு|ருடைய|ரின்|ரால்|ரிடம்|ரிடத்தில்|ரே|ராகிய|ருக்குள்)[\u0B80-\u0BFF]*|கர்த்தாவே|யாவே[\u0B80-\u0BFF]*|யெகோவா[\u0B80-\u0BFF]*)",
                      RegexOptions.Compiled);

        private static readonly Regex MarkerAtRegex =
            new Regex(@"\G\\\+?(?<name>[A-Za-z]+)[0-9]*(?<end>\*?)", RegexOptions.Compiled);

        // Paragraph and poetry markers only break the line; Tamil sandhi still
        // applies across them. Any other marker is treated as a hard boundary.
        private static readonly HashSet<string> FlowMarkers = new HashSet<string>(StringComparer.Ordinal)
        {
            "p", "m", "po", "pr", "cls", "pmo", "pm", "pmc", "pmr", "pi", "mi", "nb", "pc", "ph", "b",
            "q", "qr", "qc", "qm", "li", "lim"
        };

        private sealed class Segment
        {
            public int Chapter;
            public string Verse;
            public int Start;
            public int End;
        }

        private sealed class Context
        {
            public string Usfm;
            public List<Span> Notes;
            public List<Span> Headings;
            public string NotesMasked;
            public string FlowMasked;
        }

        private sealed class Span
        {
            public int Start;
            public int End;
        }

        public static List<LocatedOccurrence> LocateBook(string bookCode, string usfm, bool lexicalFallback)
        {
            List<LocatedOccurrence> result = new List<LocatedOccurrence>();
            if (string.IsNullOrEmpty(usfm)) return result;

            Context context = new Context();
            context.Usfm = usfm;
            context.Notes = FindSpans(NoteRegex, usfm);
            context.Headings = FindSpans(HeadingRegex, usfm);
            context.NotesMasked = MaskSpans(usfm, context.Notes, NoteMask);
            context.FlowMasked = MaskSpans(context.NotesMasked, context.Headings, HeadingMask);
            Dictionary<string, int> ordinals = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach (Segment segment in SplitIntoSegments(usfm))
            {
                List<LocatedOccurrence> found = LocateInSegment(usfm, segment, lexicalFallback);

                foreach (LocatedOccurrence o in found)
                {
                    o.BookCode = bookCode;
                    string tag = o.Kind == OccurrenceKind.Lexical ? "LEX" : "YHWH";
                    string prefix = bookCode + "." + o.Chapter + "." + o.Verse + "." + tag + ".";

                    // Ordinals are counted per reference across the whole book, so
                    // a repeated chapter or verse number can never produce the same key twice.
                    int ordinal;
                    ordinals.TryGetValue(prefix, out ordinal);
                    ordinal++;
                    ordinals[prefix] = ordinal;

                    o.Ordinal = ordinal;
                    o.Key = prefix + ordinal;
                }

                foreach (LocatedOccurrence o in found)
                {
                    FillContext(context, segment, found, o);
                    result.Add(o);
                }
            }

            return result;
        }

        private static List<Segment> SplitIntoSegments(string usfm)
        {
            List<Segment> segments = new List<Segment>();

            // Chapter regions: [0, first \c) is the book introduction.
            List<int> chapterStarts = new List<int>();
            List<int> chapterNumbers = new List<int>();
            chapterStarts.Add(0);
            chapterNumbers.Add(IntroChapter);

            foreach (Match c in ChapterRegex.Matches(usfm))
            {
                int number;
                if (!int.TryParse(c.Groups["n"].Value, out number)) continue;
                chapterStarts.Add(c.Index);
                chapterNumbers.Add(number);
            }

            for (int i = 0; i < chapterStarts.Count; i++)
            {
                int start = chapterStarts[i];
                int end = i + 1 < chapterStarts.Count ? chapterStarts[i + 1] : usfm.Length;
                if (end <= start) continue;

                string verse = PreVerse;
                int segmentStart = start;

                Match v = VerseRegex.Match(usfm, start);
                while (v.Success && v.Index < end)
                {
                    AddSegment(segments, chapterNumbers[i], verse, segmentStart, v.Index);
                    verse = v.Groups["v"].Value;
                    segmentStart = v.Index + v.Length;
                    v = v.NextMatch();
                }

                AddSegment(segments, chapterNumbers[i], verse, segmentStart, end);
            }

            return segments;
        }

        private static void AddSegment(List<Segment> segments, int chapter, string verse, int start, int end)
        {
            if (end <= start) return;
            Segment s = new Segment();
            s.Chapter = chapter;
            s.Verse = verse;
            s.Start = start;
            s.End = end;
            segments.Add(s);
        }

        private static List<LocatedOccurrence> LocateInSegment(string usfm, Segment segment, bool lexicalFallback)
        {
            List<LocatedOccurrence> found = new List<LocatedOccurrence>();
            string text = usfm.Substring(segment.Start, segment.End - segment.Start);

            foreach (Match m in NdRegex.Matches(text))
            {
                Group name = m.Groups["name"];
                int nameStart = name.Index;
                int nameEnd = name.Index + name.Length;

                // USFM 3 word attributes (name|strong="...") are not part of the name.
                int bar = text.IndexOf('|', nameStart, nameEnd - nameStart);
                if (bar >= 0) nameEnd = bar;

                while (nameStart < nameEnd && char.IsWhiteSpace(text[nameStart])) nameStart++;
                while (nameEnd > nameStart && char.IsWhiteSpace(text[nameEnd - 1])) nameEnd--;
                if (nameEnd == nameStart) continue;

                found.Add(NewOccurrence(
                    OccurrenceKind.Marked, segment,
                    segment.Start + m.Index, m.Length,
                    segment.Start + nameStart, nameEnd - nameStart,
                    text.Substring(nameStart, nameEnd - nameStart)));
            }

            if (lexicalFallback)
            {
                List<Span> marked = new List<Span>();
                foreach (LocatedOccurrence o in found)
                    marked.Add(new Span { Start = o.SpanStart, End = o.SpanEnd });

                foreach (Match m in LexicalRegex.Matches(text))
                {
                    int start = segment.Start + m.Index;
                    if (Overlaps(marked, start, start + m.Length)) continue;

                    found.Add(NewOccurrence(
                        OccurrenceKind.Lexical, segment,
                        start, m.Length, start, m.Length, m.Value));
                }

                found.Sort(delegate(LocatedOccurrence a, LocatedOccurrence b) { return a.SpanStart.CompareTo(b.SpanStart); });
            }

            return found;
        }

        private static LocatedOccurrence NewOccurrence(
            string kind, Segment segment,
            int spanStart, int spanLength, int nameStart, int nameLength, string rawName)
        {
            LocatedOccurrence o = new LocatedOccurrence();
            o.Kind = kind;
            o.Chapter = segment.Chapter;
            o.Verse = segment.Verse;
            o.SpanStart = spanStart;
            o.SpanLength = spanLength;
            o.NameStart = nameStart;
            o.NameLength = nameLength;

            string normalized = TextUtil.Normalize(rawName);
            string join;
            if (TextUtil.EndsWithJoin(normalized, out join))
                normalized = normalized.Substring(0, normalized.Length - join.Length);

            o.BaseName = normalized;
            o.SourceRightJoin = join;
            o.PreviousStart = -1;
            o.PreviousLength = 0;
            o.PreviousWord = "";
            o.SourceLeftJoin = "";
            o.NextWord = "";
            return o;
        }

        private static void FillContext(
            Context context, Segment segment,
            List<LocatedOccurrence> siblings, LocatedOccurrence o)
        {
            // A name in running text reads straight across footnotes and stops
            // at headings. A name inside a footnote or a heading only has
            // neighbours inside that footnote or heading.
            string usfm = context.Usfm;
            string text = context.FlowMasked;
            int windowStart = segment.Start;
            int windowEnd = segment.End;

            Span island = FindContaining(context.Notes, o.SpanStart);
            if (island != null)
            {
                text = usfm;
            }
            else
            {
                island = FindContaining(context.Headings, o.SpanStart);
                if (island != null) text = context.NotesMasked;
            }

            if (island != null)
            {
                windowStart = Math.Max(windowStart, island.Start);
                windowEnd = Math.Min(windowEnd, island.End);
            }

            // Previous word.
            int i = o.SpanStart - 1;
            while (i >= windowStart && !TextUtil.IsTamil(text[i])) i--;
            if (i >= windowStart)
            {
                int wordEnd = i + 1;
                while (i >= windowStart && TextUtil.IsTamil(text[i])) i--;
                int wordStart = i + 1;

                string raw = usfm.Substring(wordStart, wordEnd - wordStart);
                bool blocked = IsHardGap(text, wordEnd, o.SpanStart) ||
                               OverlapsSibling(siblings, o, wordStart, wordEnd);

                o.PreviousStart = wordStart;
                o.PreviousLength = wordEnd - wordStart;
                o.LeftBlocked = blocked;
                o.PreviousWord = raw;

                if (!blocked)
                {
                    string expected = TextUtil.JoinForInitial(o.BaseName);
                    if (!string.IsNullOrEmpty(expected) && raw.EndsWith(expected, StringComparison.Ordinal))
                    {
                        o.SourceLeftJoin = expected;
                        o.PreviousWord = TextUtil.RemoveJoin(raw, expected);
                    }
                }
            }

            // Next word.
            int j = o.SpanEnd;
            while (j < windowEnd && !TextUtil.IsTamil(text[j])) j++;
            if (j < windowEnd)
            {
                int wordStart = j;
                while (j < windowEnd && TextUtil.IsTamil(text[j])) j++;
                o.NextWord = usfm.Substring(wordStart, j - wordStart);
                o.RightBlocked = IsHardGap(text, o.SpanEnd, wordStart);
            }
        }

        /// <summary>
        /// A gap is soft when it holds only white space, masked footnotes and
        /// paragraph/poetry markers. Punctuation, a heading or any other marker
        /// makes it hard.
        /// </summary>
        private static bool IsHardGap(string text, int start, int end)
        {
            int i = start;
            while (i < end)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c) || c == NoteMask)
                {
                    i++;
                    continue;
                }

                if (c == '\\')
                {
                    Match m = MarkerAtRegex.Match(text, i);
                    if (!m.Success || m.Index + m.Length > end) return true;
                    if (m.Groups["end"].Length > 0) return true;
                    if (!FlowMarkers.Contains(m.Groups["name"].Value)) return true;
                    i = m.Index + m.Length;
                    continue;
                }

                return true;
            }
            return false;
        }

        private static bool OverlapsSibling(List<LocatedOccurrence> siblings, LocatedOccurrence self, int start, int end)
        {
            foreach (LocatedOccurrence other in siblings)
            {
                if (ReferenceEquals(other, self)) continue;
                if (start < other.SpanEnd && other.SpanStart < end) return true;
            }
            return false;
        }

        private static List<Span> FindSpans(Regex regex, string text)
        {
            List<Span> spans = new List<Span>();
            foreach (Match m in regex.Matches(text))
                spans.Add(new Span { Start = m.Index, End = m.Index + m.Length });
            return spans;
        }

        private static string MaskSpans(string text, List<Span> spans, char mask)
        {
            if (spans.Count == 0) return text;
            char[] chars = text.ToCharArray();
            foreach (Span s in spans)
            {
                for (int i = s.Start; i < s.End; i++)
                    chars[i] = mask;
            }
            return new string(chars);
        }

        private static Span FindContaining(List<Span> spans, int position)
        {
            foreach (Span s in spans)
            {
                if (position >= s.Start && position < s.End) return s;
            }
            return null;
        }

        private static bool Overlaps(List<Span> spans, int start, int end)
        {
            foreach (Span s in spans)
            {
                if (start < s.End && s.Start < end) return true;
            }
            return false;
        }
    }
}
