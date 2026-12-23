using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TamilDivineName.Paratext95
{
    public sealed class BookRef
    {
        public int Number;
        public string Code;

        public BookRef(int number, string code)
        {
            Number = number;
            Code = code;
        }
    }

    /// <summary>Where Scripture comes from. Paratext in the plugin, memory in tests.</summary>
    public interface IScriptureSource
    {
        string ProjectName { get; }
        IList<BookRef> Books { get; }

        /// <summary>The complete USFM of one book, or an empty string.</summary>
        string GetBookUsfm(int bookNumber);
    }

    /// <summary>Scans Scripture into the registry.</summary>
    public static class ProjectScanner
    {
        public static ScanSummary ScanChapter(IScriptureSource source, DivineNameRegistry registry, BookRef book, int chapter)
        {
            return Merge(source, registry, book, chapter, source.GetBookUsfm(book.Number));
        }

        public static ScanSummary ScanAll(IScriptureSource source, DivineNameRegistry registry, Action<BookRef> progress)
        {
            return ScanAll(source, registry, progress, null);
        }

        internal static ScanSummary ScanAll(
            IScriptureSource source,
            DivineNameRegistry registry,
            Action<BookRef> progress,
            Dictionary<int, string> textByBook)
        {
            ScanSummary total = new ScanSummary();
            HashSet<string> codes = new HashSet<string>(StringComparer.Ordinal);

            foreach (BookRef book in source.Books)
            {
                if (progress != null) progress(book);

                string usfm = source.GetBookUsfm(book.Number) ?? "";
                if (textByBook != null) textByBook[book.Number] = usfm;

                codes.Add(book.Code);
                total.Add(Merge(source, registry, book, -1, usfm));
            }

            total.Orphaned += RegistryUpdater.OrphanBooksNotIn(registry, codes);
            return total;
        }

        private static ScanSummary Merge(IScriptureSource source, DivineNameRegistry registry, BookRef book, int chapter, string usfm)
        {
            List<OccurrenceRecord> scanned = UsfmOccurrenceScanner.ScanBook(
                source.ProjectName, book.Code, usfm ?? "", registry.LexicalFallback);
            return RegistryUpdater.MergeBookScan(registry, book.Code, chapter, scanned);
        }
    }

    public sealed class ExportResult
    {
        public bool Success;
        public string OutputDirectory;
        public ScanSummary Scan = new ScanSummary();
        public List<string> Issues = new List<string>();
        public List<string> Files = new List<string>();
        public int Rendered;
        public int Skipped;
    }

    /// <summary>
    /// Whole-project publication export. The project is always scanned again
    /// first, and nothing is written unless every book renders cleanly.
    /// </summary>
    public static class PublicationExporter
    {
        public static ExportResult Export(
            IScriptureSource source,
            DivineNameRegistry registry,
            string profile,
            string outputDirectory,
            Action<BookRef> progress)
        {
            ExportResult result = new ExportResult();
            result.OutputDirectory = outputDirectory;

            // 1. Bring the registry up to date with Scripture as it is now. The
            //    same text is used for scanning and rendering.
            Dictionary<int, string> textByBook = new Dictionary<int, string>();
            result.Scan = ProjectScanner.ScanAll(source, registry, progress, textByBook);

            // 2. Render every book in memory.
            List<KeyValuePair<BookRef, string>> rendered = new List<KeyValuePair<BookRef, string>>();
            foreach (BookRef book in source.Books)
            {
                string usfm = textByBook[book.Number];
                if (usfm.Length == 0) continue;

                RenderResult r = PublicationRenderer.RenderBook(source.ProjectName, book.Code, usfm, registry, profile);
                result.Issues.AddRange(r.Issues);
                result.Rendered += r.Rendered;
                result.Skipped += r.Skipped;
                if (r.Success)
                    rendered.Add(new KeyValuePair<BookRef, string>(book, r.Text));
            }

            if (result.Issues.Count > 0)
                return result;

            // 3. Only now touch the disk.
            Directory.CreateDirectory(outputDirectory);
            UTF8Encoding utf8 = new UTF8Encoding(false);
            foreach (KeyValuePair<BookRef, string> item in rendered)
            {
                string file = Path.Combine(outputDirectory, item.Key.Number.ToString("00") + item.Key.Code + ".SFM");
                File.WriteAllText(file, item.Value, utf8);
                result.Files.Add(file);
            }

            result.Success = true;
            return result;
        }
    }
}
