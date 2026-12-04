using System;
using System.IO;

namespace Vocab
{
    internal static class AppInfo
    {
        internal const string Name = "Vocabulary Database";
        internal const string ExecutableName = "VocabularyDatabase.exe";
        internal const string RegistryPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\EnglishVocabDB";
        internal const string Version = "1.4.0";
        internal const string AssemblyVersion = "1.4.0.0";
        internal const string Contact = "systemfolder.dev@gmail.com";

        // The first versions were called "English Vocab DB"; the data folder kept that name.
        internal const string LegacyName = "English Vocab DB";
        internal const string LegacyExecutableName = "EnglishVocabDB.exe";

        internal static string DataDirectory
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), LegacyName); }
        }

        internal static string InstallDirectory(string programsDirectory)
        {
            // Installations from the "English Vocab DB" days are updated where they are.
            string old = Path.Combine(programsDirectory, LegacyName);
            if (Directory.Exists(old))
                return old;
            return Path.Combine(programsDirectory, Name);
        }
    }
}
