using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Vocab
{
    // The whole database as one .zip: cards (vocabulary.json), boards, mistakes and both picture
    // folders. Import checks the archive first, backs up the current data (verified copies), and
    // only then replaces the files.
    public static class DatabaseArchive
    {
        private static readonly string[] Folders = { "images", "board-images" };

        public static int Export(string root, string zipPath)
        {
            string temp = zipPath + ".tmp-" + Guid.NewGuid().ToString("N");
            int files = 0;
            try
            {
                using (var stream = File.Create(temp))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    foreach (string name in DataBackup.DataFiles)
                    {
                        string path = Path.Combine(root, name);
                        if (File.Exists(path))
                        {
                            zip.CreateEntryFromFile(path, name, CompressionLevel.Optimal);
                            files++;
                        }
                    }
                    foreach (string folder in Folders)
                    {
                        string dir = Path.Combine(root, folder);
                        if (!Directory.Exists(dir))
                            continue;
                        foreach (string path in Directory.GetFiles(dir))
                        {
                            zip.CreateEntryFromFile(path, folder + "/" + Path.GetFileName(path), CompressionLevel.NoCompression);
                            files++;
                        }
                    }
                    var info = zip.CreateEntry("database-info.txt");
                    using (var writer = new StreamWriter(info.Open(), new UTF8Encoding(false)))
                        writer.Write(AppInfo.Name + " " + AppInfo.Version + "\r\nExported " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\r\n");
                }
                if (File.Exists(zipPath))
                    File.Delete(zipPath);
                File.Move(temp, zipPath);
            }
            finally
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
            return files;
        }

        // Returns the backup folder of the data that was replaced.
        public static string Import(string zipPath, string root)
        {
            string staging = Path.Combine(Path.GetTempPath(), "VocabularyDatabase-import-" + Guid.NewGuid().ToString("N"));
            try
            {
                Extract(zipPath, staging);
                Check(staging);

                string backup = DataBackup.BeforeUpgrade(root, "before-import-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                foreach (string name in DataBackup.DataFiles)
                {
                    string source = Path.Combine(staging, name);
                    string target = Path.Combine(root, name);
                    if (File.Exists(source))
                        File.Copy(source, target, overwrite: true);
                    else if (name != "vocabulary.json" && File.Exists(target))
                        File.Delete(target); // the imported database has no boards / mistakes
                }
                // Pictures are added next to the existing ones; nothing in the picture folders is deleted.
                foreach (string folder in Folders)
                {
                    string from = Path.Combine(staging, folder);
                    if (!Directory.Exists(from))
                        continue;
                    string to = Path.Combine(root, folder);
                    Directory.CreateDirectory(to);
                    foreach (string path in Directory.GetFiles(from))
                        File.Copy(path, Path.Combine(to, Path.GetFileName(path)), overwrite: true);
                }
                return backup;
            }
            finally
            {
                try
                {
                    if (Directory.Exists(staging))
                        Directory.Delete(staging, recursive: true);
                }
                catch (IOException)
                {
                }
            }
        }

        // Only the known files and the two picture folders are taken; paths cannot leave the folder.
        private static void Extract(string zipPath, string staging)
        {
            Directory.CreateDirectory(staging);
            using (var zip = ZipFile.OpenRead(zipPath))
            {
                foreach (var entry in zip.Entries)
                {
                    string name = entry.FullName.Replace('\\', '/');
                    if (name.EndsWith("/"))
                        continue;
                    var parts = name.Split('/');
                    bool dataFile = parts.Length == 1 && DataBackup.DataFiles.Contains(parts[0]);
                    bool picture = parts.Length == 2 && Folders.Contains(parts[0])
                        && parts[1].Length > 0 && parts[1].IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && parts[1] != ".." && parts[1] != ".";
                    if (!dataFile && !picture)
                        continue;
                    string target = Path.Combine(staging, parts.Length == 1 ? parts[0] : Path.Combine(parts[0], parts[1]));
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    entry.ExtractToFile(target, overwrite: true);
                }
            }
        }

        private static void Check(string staging)
        {
            string vocabulary = Path.Combine(staging, "vocabulary.json");
            if (!File.Exists(vocabulary))
                throw new InvalidDataException("This archive has no vocabulary.json, so it is not a database export. Nothing was changed.");
            // The same checks as when the app starts: if these load, the app will open the data.
            new Store(staging);
            string boardImages = BoardImages.Folder; // set by BoardRepository; the open boards keep theirs
            try
            {
                if (File.Exists(Path.Combine(staging, "boards.json")))
                    new BoardRepository(staging);
            }
            finally
            {
                BoardImages.Folder = boardImages;
            }
            if (File.Exists(Path.Combine(staging, "mistakes.json")))
                new MistakeRepository(staging);
        }
    }
}
