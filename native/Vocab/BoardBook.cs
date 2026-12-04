using System;
using System.Collections.Generic;

namespace Vocab
{
    public sealed class BoardBook
    {
        public int version { get; set; }
        public List<BoardFolder> folders { get; set; }
        public List<StudyBoard> boards { get; set; }

        // 4 (1.4): highlights and card links in text, tables, mind maps, icons, arrow styles.
        public const int CurrentVersion = 4;

        public BoardBook()
        {
            version = CurrentVersion;
            folders = new List<BoardFolder>();
            boards = new List<StudyBoard>();
        }
    }

    // A folder in the board list. Folders can be nested (parent = another folder's id, "" = top level).
    public sealed class BoardFolder
    {
        public string id { get; set; }
        public string name { get; set; }
        public string parent { get; set; }

        public BoardFolder()
        {
            id = Guid.NewGuid().ToString("N");
            name = "New folder";
            parent = "";
        }
    }
}
