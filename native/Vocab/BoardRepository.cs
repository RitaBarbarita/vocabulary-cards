using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Vocab
{
    // boards.json next to vocabulary.json. Book always reflects what is on disk.
    public sealed class BoardRepository
    {
        public readonly string FileName;

        public BoardRepository(string vocabularyRoot)
        {
            FileName = Path.Combine(Path.GetFullPath(vocabularyRoot), "boards.json");
            BoardImages.Folder = Path.Combine(Path.GetFullPath(vocabularyRoot), "board-images");
            Book = File.Exists(FileName) ? Json.Read<BoardBook>(File.ReadAllText(FileName)) : new BoardBook();

            bool readable = Book != null && Book.version >= 1 && Book.version <= BoardBook.CurrentVersion
                && Book.boards != null && Book.boards.All(b => b != null);
            if (!readable)
                throw new InvalidDataException("Unable to read boards. The existing file has been kept.");

            foreach (var board in Book.boards)
                board.Normalize();
            Book.version = BoardBook.CurrentVersion;
            if (Book.boards.Select(b => b.id).Distinct().Count() != Book.boards.Count)
                throw new InvalidDataException("Duplicate board IDs. The existing file has been kept.");
            Book.folders = RepairFolders(Book.folders);
            foreach (var board in Book.boards)
                board.folder = FolderOrTop(Book.folders, board.folder);
        }

        // Folders are a convenience: a damaged folder list is repaired rather than refused.
        // Unknown parents and loops put a folder at the top level.
        private static List<BoardFolder> RepairFolders(List<BoardFolder> folders)
        {
            var result = (folders ?? new List<BoardFolder>())
                .Where(f => f != null && !string.IsNullOrWhiteSpace(f.id))
                .GroupBy(f => f.id)
                .Select(g => g.First())
                .ToList();
            foreach (var folder in result)
            {
                folder.name = string.IsNullOrWhiteSpace(folder.name) ? "Folder" : folder.name.Trim();
                folder.parent = FolderOrTop(result, folder.parent);
            }
            foreach (var folder in result)
            {
                if (InsideItself(result, folder))
                    folder.parent = "";
            }
            return result;
        }

        private static bool InsideItself(List<BoardFolder> folders, BoardFolder folder)
        {
            var seen = new HashSet<string> { folder.id };
            for (string parent = folder.parent; parent != ""; )
            {
                if (!seen.Add(parent))
                    return true;
                var next = folders.FirstOrDefault(f => f.id == parent);
                parent = next == null ? "" : next.parent;
            }
            return false;
        }

        private static string FolderOrTop(List<BoardFolder> folders, string id)
        {
            return !string.IsNullOrEmpty(id) && folders.Any(f => f.id == id) ? id : "";
        }

        // True if folder "id" is "ancestor" or somewhere inside it.
        public bool IsInside(string id, string ancestor)
        {
            for (string current = id; current != ""; )
            {
                if (current == ancestor)
                    return true;
                var folder = Book.folders.FirstOrDefault(f => f.id == current);
                current = folder == null ? "" : folder.parent;
            }
            return false;
        }

        public string AddFolder(string name, string parent)
        {
            var next = CopyOfBook();
            var folder = new BoardFolder { name = CheckedName(name), parent = FolderOrTop(next.folders, parent) };
            next.folders.Add(folder);
            Write(next);
            return folder.id;
        }

        public void RenameFolder(string id, string name)
        {
            var next = CopyOfBook();
            next.folders.First(f => f.id == id).name = CheckedName(name);
            Write(next);
        }

        // The folder's boards and subfolders move up one level; nothing is deleted with it.
        public void DeleteFolder(string id)
        {
            var next = CopyOfBook();
            var folder = next.folders.First(f => f.id == id);
            foreach (var child in next.folders.Where(f => f.parent == id))
                child.parent = folder.parent;
            foreach (var board in next.boards.Where(b => b.folder == id))
                board.folder = folder.parent;
            next.folders.Remove(folder);
            Write(next);
        }

        public void MoveFolder(string id, string parent)
        {
            parent = FolderOrTop(Book.folders, parent);
            if (parent != "" && IsInside(parent, id))
                throw new InvalidOperationException("A folder cannot be moved into itself.");
            var next = CopyOfBook();
            next.folders.First(f => f.id == id).parent = parent;
            Write(next);
        }

        // Moves a saved board; its contents and date stay as they are.
        public void MoveBoard(string id, string folder)
        {
            var next = CopyOfBook();
            var board = next.boards.FirstOrDefault(b => b.id == id);
            if (board == null)
                return;
            board.folder = FolderOrTop(next.folders, folder);
            Write(next);
        }

        private static string CheckedName(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0)
                throw new InvalidDataException("Give the folder a name.");
            return name.Length > 60 ? name.Substring(0, 60) : name;
        }

        public BoardBook Book { get; private set; }

        public void Save(StudyBoard board)
        {
            var copy = board.Copy();
            copy.Normalize();
            if (string.IsNullOrWhiteSpace(copy.title))
                throw new InvalidDataException("Give this board a title before saving.");
            copy.title = copy.title.Trim();
            copy.updatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            var next = CopyOfBook();
            copy.folder = FolderOrTop(next.folders, copy.folder);
            int index = next.boards.FindIndex(b => b.id == copy.id);
            if (index >= 0)
                next.boards[index] = copy;
            else
                next.boards.Add(copy);
            Write(next);
        }

        public void Delete(string id)
        {
            var next = CopyOfBook();
            next.boards.RemoveAll(b => b.id == id);
            Write(next);
        }

        // Changes are made on a copy, so Book stays as it was if writing fails.
        private BoardBook CopyOfBook()
        {
            return Json.Read<BoardBook>(Json.Write(Book));
        }

        private void Write(BoardBook next)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName));
            string temp = FileName + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(temp, Json.Write(next), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                if (File.Exists(FileName))
                    File.Replace(temp, FileName, FileName + ".previous", ignoreMetadataErrors: true);
                else
                    File.Move(temp, FileName);
                Book = next;
            }
            finally
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
        }
    }
}
