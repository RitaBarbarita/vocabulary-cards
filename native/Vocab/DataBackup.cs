using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Vocab
{
    // Copies of the data files made before a version that changes their format starts using them.
    // A copy counts only if it reads back byte for byte and parses; otherwise the app does not start
    // on that data, so nothing can be lost.
    public static class DataBackup
    {
        public const string BeforeVersion14 = "before-1.4";
        private const string Marker = "verified.txt";
        public static readonly string[] DataFiles = { "vocabulary.json", "boards.json", "mistakes.json" };

        // <data>\Backups\before-1.4. Made once; later starts find the marker and do nothing.
        public static string BeforeUpgrade(string root, string label = BeforeVersion14)
        {
            string folder = Path.Combine(root, "Backups", label);
            if (File.Exists(Path.Combine(folder, Marker)))
                return folder;
            var present = DataFiles.Where(f => File.Exists(Path.Combine(root, f))).ToList();
            if (present.Count == 0)
                return null; // new installation: nothing to protect yet

            Directory.CreateDirectory(folder);
            var report = new StringBuilder();
            report.AppendLine(AppInfo.Name + " " + AppInfo.Version + ", " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            foreach (string name in present)
            {
                string source = Path.Combine(root, name);
                string copy = Path.Combine(folder, name);
                File.Copy(source, copy, overwrite: true);
                string hash = Verify(source, copy);
                report.AppendLine(name + " " + new FileInfo(copy).Length + " bytes, SHA-256 " + hash);
            }
            report.AppendLine("To go back: close the app and copy these files over the ones in " + root + ".");
            File.WriteAllText(Path.Combine(folder, Marker), report.ToString());
            return folder;
        }

        // Same bytes as the original and readable as data; returns the SHA-256.
        public static string Verify(string original, string copy)
        {
            string a = Hash(original), b = Hash(copy);
            if (a != b)
                throw new IOException("The backup of " + Path.GetFileName(original) + " differs from the original. Nothing was changed.");
            if (!Readable(copy))
                throw new InvalidDataException("The backup of " + Path.GetFileName(original) + " cannot be read back. Nothing was changed.");
            return a;
        }

        private static bool Readable(string file)
        {
            string text = File.ReadAllText(file);
            switch (Path.GetFileName(file))
            {
                case "vocabulary.json":
                    var data = Json.Read<Database>(text);
                    return data != null && data.cards != null;
                case "boards.json":
                    var book = Json.Read<BoardBook>(text);
                    return book != null && book.boards != null;
                default:
                    return Json.Read<Dictionary<string, object>>(text) != null;
            }
        }

        // Puts the files of a backup folder back into the data folder.
        public static void Restore(string folder, string root)
        {
            foreach (string name in DataFiles)
            {
                string copy = Path.Combine(folder, name);
                if (File.Exists(copy))
                    File.Copy(copy, Path.Combine(root, name), overwrite: true);
            }
        }

        private static string Hash(string file)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(file))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
        }
    }
}
