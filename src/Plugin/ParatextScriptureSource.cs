using System.Collections.Generic;
using Paratext.PluginInterfaces;

namespace TamilDivineName.Paratext95
{
    /// <summary>Reads Scripture from a Paratext project. It never writes to the project.</summary>
    internal sealed class ParatextScriptureSource : IScriptureSource
    {
        private readonly IProject _project;
        private readonly List<BookRef> _books = new List<BookRef>();

        public ParatextScriptureSource(IProject project)
        {
            _project = project;
            foreach (var book in project.AvailableBooks)
                _books.Add(new BookRef(book.Number, book.Code));
        }

        public string ProjectName { get { return _project.ShortName; } }

        public IList<BookRef> Books { get { return _books; } }

        public string GetBookUsfm(int bookNumber)
        {
            // Chapter 0 asks Paratext for the whole book, including the \id line
            // and any introduction, so an export is a complete book file.
            return _project.GetUSFM(bookNumber, 0) ?? "";
        }
    }
}
