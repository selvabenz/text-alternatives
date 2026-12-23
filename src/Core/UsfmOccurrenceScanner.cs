using System;
using System.Collections.Generic;

namespace TamilDivineName.Paratext95
{
    /// <summary>Turns located occurrences into registry records.</summary>
    public static class UsfmOccurrenceScanner
    {
        public static List<OccurrenceRecord> ScanBook(
            string projectShortName,
            string bookCode,
            string usfm,
            bool lexicalFallback)
        {
            List<OccurrenceRecord> result = new List<OccurrenceRecord>();
            foreach (LocatedOccurrence located in UsfmOccurrenceLocator.LocateBook(bookCode, usfm, lexicalFallback))
                result.Add(ToRecord(projectShortName, located));
            return result;
        }

        public static OccurrenceRecord ToRecord(string projectShortName, LocatedOccurrence located)
        {
            OccurrenceRecord o = new OccurrenceRecord();
            o.Key = located.Key;
            o.Kind = located.Kind;
            o.BookCode = located.BookCode;
            o.Chapter = located.Chapter;
            o.Verse = located.Verse;
            o.Ordinal = located.Ordinal;
            o.PreviousWord = located.PreviousWord;
            o.SourceName = located.BaseName;
            o.NextWord = located.NextWord;
            o.SourceLeftJoin = located.SourceLeftJoin;
            o.SourceRightJoin = located.SourceRightJoin;
            o.LeftBlocked = located.LeftBlocked;
            o.RightBlocked = located.RightBlocked;

            SeedSourceProfile(o);

            o.ContextHash = BuildContextHash(projectShortName, o);
            return o;
        }

        /// <summary>
        /// Fingerprint of everything an approval depends on. The formula is
        /// unchanged from schema 0.1.0 so existing approvals stay valid.
        /// </summary>
        public static string BuildContextHash(string projectShortName, OccurrenceRecord o)
        {
            return TextUtil.Sha256(
                projectShortName + "|" + o.BookCode + "|" + o.Chapter + "|" +
                o.Verse + "|" + o.Ordinal + "|" + o.PreviousWord + "|" +
                o.SourceName + "|" + o.NextWord);
        }

        public static string BuildContextHash(string projectShortName, LocatedOccurrence located)
        {
            return TextUtil.Sha256(
                projectShortName + "|" + located.BookCode + "|" + located.Chapter + "|" +
                located.Verse + "|" + located.Ordinal + "|" + located.PreviousWord + "|" +
                located.BaseName + "|" + located.NextWord);
        }

        /// <summary>The profile the source text is already written in gets its current form as a draft.</summary>
        private static void SeedSourceProfile(OccurrenceRecord o)
        {
            ProfileRendering p = null;
            if (o.SourceName.StartsWith("கர்த்த", StringComparison.Ordinal))
                p = o.Karthar;
            else if (o.SourceName.StartsWith("யாவே", StringComparison.Ordinal))
                p = o.Yahweh;
            else if (o.SourceName.StartsWith("யெகோவா", StringComparison.Ordinal))
                p = o.Jehovah;

            if (p != null)
            {
                p.Surface = o.SourceName;
                p.LeftJoin = o.SourceLeftJoin;
                p.RightJoin = o.SourceRightJoin;
                // Detection is not editorial approval.
                p.Approved = false;
            }
        }
    }
}
