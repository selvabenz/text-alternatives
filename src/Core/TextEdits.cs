using System;
using System.Collections.Generic;
using System.Text;

namespace TamilDivineName.Paratext95
{
    /// <summary>Replace <see cref="Length"/> characters at <see cref="Start"/> with <see cref="Replacement"/>.</summary>
    public sealed class TextEdit
    {
        public int Start;
        public int Length;
        public string Replacement;
        public string Key;

        public int End { get { return Start + Length; } }
    }

    public static class TextEdits
    {
        /// <summary>Apply non-overlapping edits. Throws if two edits touch the same text.</summary>
        public static string Apply(string source, List<TextEdit> edits)
        {
            List<TextEdit> ordered = Ordered(edits);
            StringBuilder sb = new StringBuilder(source.Length + 64);
            int position = 0;

            foreach (TextEdit edit in ordered)
            {
                if (edit.Start < position || edit.End > source.Length)
                    throw new InvalidOperationException(edit.Key + ": overlapping or out-of-range edit.");

                sb.Append(source, position, edit.Start - position);
                sb.Append(edit.Replacement);
                position = edit.End;
            }

            sb.Append(source, position, source.Length - position);
            return sb.ToString();
        }

        /// <summary>
        /// The integrity rule: outside the registered zones the rendered text
        /// must be identical to the source. Returns null when it holds,
        /// otherwise a description of the first difference.
        /// </summary>
        public static string VerifyOnlyZonesDiffer(string source, string rendered, List<TextEdit> edits)
        {
            int s = 0;
            int r = 0;

            foreach (TextEdit edit in Ordered(edits))
            {
                int unchanged = edit.Start - s;
                if (unchanged < 0) return edit.Key + ": edits overlap.";
                if (r + unchanged > rendered.Length ||
                    string.CompareOrdinal(source, s, rendered, r, unchanged) != 0)
                    return edit.Key + ": text before this occurrence differs from the source.";

                r += unchanged;
                if (r + edit.Replacement.Length > rendered.Length ||
                    string.CompareOrdinal(rendered, r, edit.Replacement, 0, edit.Replacement.Length) != 0)
                    return edit.Key + ": rendered text does not contain the approved form.";

                r += edit.Replacement.Length;
                s = edit.End;
            }

            int tail = source.Length - s;
            if (rendered.Length - r != tail || string.CompareOrdinal(source, s, rendered, r, tail) != 0)
                return "Text after the last occurrence differs from the source.";

            return null;
        }

        private static List<TextEdit> Ordered(List<TextEdit> edits)
        {
            List<TextEdit> ordered = new List<TextEdit>(edits);
            ordered.Sort(delegate(TextEdit a, TextEdit b) { return a.Start.CompareTo(b.Start); });
            return ordered;
        }
    }
}
