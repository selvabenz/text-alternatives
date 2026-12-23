using System;
using System.Collections.Generic;

namespace TamilDivineName.Paratext95
{
    public sealed class RenderResult
    {
        /// <summary>The rendered book; null when <see cref="Issues"/> is not empty.</summary>
        public string Text;
        public List<TextEdit> Edits = new List<TextEdit>();
        public List<string> Issues = new List<string>();
        public int Rendered;
        public int Skipped;

        public bool Success { get { return Issues.Count == 0; } }
    }

    /// <summary>
    /// Renders one book for one profile. It refuses to produce text unless
    /// every divine name it can find in the book has an approved, current
    /// registry record, so a publication can never contain a mixture of names.
    /// </summary>
    public static class PublicationRenderer
    {
        public static RenderResult RenderBook(
            string projectShortName,
            string bookCode,
            string usfm,
            DivineNameRegistry registry,
            string profile)
        {
            RenderResult result = new RenderResult();
            usfm = usfm ?? "";

            List<LocatedOccurrence> located =
                UsfmOccurrenceLocator.LocateBook(bookCode, usfm, registry.LexicalFallback);

            foreach (LocatedOccurrence occurrence in located)
            {
                OccurrenceRecord record = registry.Find(occurrence.Key);
                if (record == null)
                {
                    result.Issues.Add(occurrence.Key + ": divine name is not in the registry; scan the project.");
                    continue;
                }

                if (!string.Equals(
                        record.ContextHash,
                        UsfmOccurrenceScanner.BuildContextHash(projectShortName, occurrence),
                        StringComparison.Ordinal))
                {
                    result.Issues.Add(occurrence.Key + ": Scripture changed since the last scan; scan the project.");
                    continue;
                }

                if (record.Skip)
                {
                    result.Skipped++;
                    continue;
                }

                int before = result.Issues.Count;
                foreach (QaFinding finding in TamilSandhiEngine.Check(record, profile))
                {
                    if (TamilSandhiEngine.IsBlocking(finding))
                        result.Issues.Add(finding.Key + ": " + finding.Message);
                }
                if (result.Issues.Count > before) continue;

                ProfileRendering target = record.GetProfile(profile);

                // Checked against the text itself, not the stored flags: an approved
                // instruction must never be dropped silently.
                if (!string.IsNullOrEmpty(target.LeftJoin) && (occurrence.PreviousStart < 0 || occurrence.LeftBlocked))
                {
                    result.Issues.Add(occurrence.Key + ": left join '" + target.LeftJoin +
                        "' cannot be applied; no previous word directly precedes the name.");
                    continue;
                }

                AddEdits(result, usfm, occurrence, target);
                result.Rendered++;
            }

            if (!result.Success) return result;

            string rendered = TextEdits.Apply(usfm, result.Edits);
            string problem = TextEdits.VerifyOnlyZonesDiffer(usfm, rendered, result.Edits);
            if (problem == null)
                problem = VerifyRenderedNames(bookCode, rendered, located, registry, profile);

            if (problem != null)
            {
                result.Issues.Add(bookCode + ": integrity check failed. " + problem);
                return result;
            }

            result.Text = rendered;
            return result;
        }

        private static void AddEdits(RenderResult result, string usfm, LocatedOccurrence occurrence, ProfileRendering target)
        {
            string newName = (target.Surface ?? "").Trim() + (target.RightJoin ?? "").Trim();
            string oldName = usfm.Substring(occurrence.NameStart, occurrence.NameLength);

            if (!string.Equals(oldName, newName, StringComparison.Ordinal))
                result.Edits.Add(NewEdit(occurrence.Key, occurrence.NameStart, occurrence.NameLength, newName));

            // The word before the name carries the sandhi consonant that the
            // name's first letter calls for, so it changes with the profile.
            if (occurrence.PreviousStart < 0 || occurrence.LeftBlocked) return;

            string oldPrevious = usfm.Substring(occurrence.PreviousStart, occurrence.PreviousLength);
            string newPrevious =
                TextUtil.RemoveJoin(oldPrevious, occurrence.SourceLeftJoin) + (target.LeftJoin ?? "").Trim();

            if (!string.Equals(oldPrevious, newPrevious, StringComparison.Ordinal))
                result.Edits.Add(NewEdit(occurrence.Key, occurrence.PreviousStart, occurrence.PreviousLength, newPrevious));
        }

        /// <summary>
        /// Independent check on the finished text: find the marked divine names
        /// again and confirm each one now reads exactly as approved.
        /// </summary>
        private static string VerifyRenderedNames(
            string bookCode,
            string rendered,
            List<LocatedOccurrence> source,
            DivineNameRegistry registry,
            string profile)
        {
            List<LocatedOccurrence> expected = Marked(source);
            List<LocatedOccurrence> actual = Marked(UsfmOccurrenceLocator.LocateBook(bookCode, rendered, false));

            if (expected.Count != actual.Count)
                return "The number of \\nd spans changed from " + expected.Count + " to " + actual.Count + ".";

            for (int i = 0; i < expected.Count; i++)
            {
                if (!string.Equals(expected[i].Key, actual[i].Key, StringComparison.Ordinal))
                    return expected[i].Key + ": occurrence moved to " + actual[i].Key + ".";

                OccurrenceRecord record = registry.Find(expected[i].Key);
                if (record == null || record.Skip) continue;

                ProfileRendering target = record.GetProfile(profile);
                string want = (target.Surface ?? "").Trim() + (target.RightJoin ?? "").Trim();
                string got = rendered.Substring(actual[i].NameStart, actual[i].NameLength);
                if (!string.Equals(want, got, StringComparison.Ordinal))
                    return expected[i].Key + ": expected '" + want + "' but the output has '" + got + "'.";
            }

            return null;
        }

        private static List<LocatedOccurrence> Marked(List<LocatedOccurrence> all)
        {
            List<LocatedOccurrence> marked = new List<LocatedOccurrence>();
            foreach (LocatedOccurrence o in all)
                if (o.Kind == OccurrenceKind.Marked) marked.Add(o);
            return marked;
        }

        private static TextEdit NewEdit(string key, int start, int length, string replacement)
        {
            TextEdit edit = new TextEdit();
            edit.Key = key;
            edit.Start = start;
            edit.Length = length;
            edit.Replacement = replacement;
            return edit;
        }
    }
}
