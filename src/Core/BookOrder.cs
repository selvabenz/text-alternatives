using System;
using System.Collections.Generic;

namespace TamilDivineName.Paratext95
{
    /// <summary>Canonical ordering for occurrence records (book, chapter, verse, position).</summary>
    public static class BookOrder
    {
        private static readonly string[] Codes =
        {
            "GEN", "EXO", "LEV", "NUM", "DEU", "JOS", "JDG", "RUT", "1SA", "2SA",
            "1KI", "2KI", "1CH", "2CH", "EZR", "NEH", "EST", "JOB", "PSA", "PRO",
            "ECC", "SNG", "ISA", "JER", "LAM", "EZK", "DAN", "HOS", "JOL", "AMO",
            "OBA", "JON", "MIC", "NAM", "HAB", "ZEP", "HAG", "ZEC", "MAL",
            "MAT", "MRK", "LUK", "JHN", "ACT", "ROM", "1CO", "2CO", "GAL", "EPH",
            "PHP", "COL", "1TH", "2TH", "1TI", "2TI", "TIT", "PHM", "HEB", "JAS",
            "1PE", "2PE", "1JN", "2JN", "3JN", "JUD", "REV",
            "TOB", "JDT", "ESG", "WIS", "SIR", "BAR", "LJE", "S3Y", "SUS", "BEL",
            "1MA", "2MA", "3MA", "4MA", "1ES", "2ES", "MAN", "PS2", "ODA", "PSS",
            "FRT", "BAK", "OTH", "INT", "CNC", "GLO", "TDX", "NDX"
        };

        private static readonly Dictionary<string, int> Index = BuildIndex();

        private static Dictionary<string, int> BuildIndex()
        {
            Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Codes.Length; i++)
                map[Codes[i]] = i;
            return map;
        }

        /// <summary>Position of a book in canonical order; unknown codes sort last.</summary>
        public static int IndexOf(string bookCode)
        {
            int index;
            if (bookCode != null && Index.TryGetValue(bookCode, out index)) return index;
            return int.MaxValue;
        }

        /// <summary>Numeric start of a verse label: "12", "12a" and "12-14" all give 12.</summary>
        public static int VerseNumber(string verse)
        {
            if (string.IsNullOrEmpty(verse)) return 0;
            int n = 0;
            int i = 0;
            while (i < verse.Length && verse[i] >= '0' && verse[i] <= '9' && n < 100000)
            {
                n = n * 10 + (verse[i] - '0');
                i++;
            }
            return n;
        }

        public static int Compare(OccurrenceRecord a, OccurrenceRecord b)
        {
            int c = IndexOf(a.BookCode).CompareTo(IndexOf(b.BookCode));
            if (c != 0) return c;
            c = string.CompareOrdinal(a.BookCode, b.BookCode);
            if (c != 0) return c;
            c = a.Chapter.CompareTo(b.Chapter);
            if (c != 0) return c;
            c = VerseNumber(a.Verse).CompareTo(VerseNumber(b.Verse));
            if (c != 0) return c;
            c = string.CompareOrdinal(a.Verse, b.Verse);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.Kind, b.Kind);
            if (c != 0) return c;
            return a.Ordinal.CompareTo(b.Ordinal);
        }
    }
}
