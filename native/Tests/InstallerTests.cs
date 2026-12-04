using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Vocab
{
    // Test switches of the installer (test build only).
    internal static class InstallerTests
    {
        public static int? RunBeforeUi(string[] args)
        {
            if (args.Length == 0)
                return null;
            if (args[0].StartsWith("--extract-test="))
            {
                Install.Extract(Path.GetFullPath(args[0].Substring("--extract-test=".Length)));
                return 0;
            }
            if (args[0].StartsWith("--upgrade-test="))
                return UpgradeTest(Path.GetFullPath(args[0].Substring("--upgrade-test=".Length)));
            return null;
        }

        public static int? RunWithUi(string[] args)
        {
            if (args.Length == 0 || !args[0].StartsWith("--render-test="))
                return null;
            string folder = Path.GetFullPath(args[0].Substring("--render-test=".Length));
            Directory.CreateDirectory(folder);
            var window = new InstallWindow(folder)
            {
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -32000,
                Top = -32000
            };
            window.Meter.Set(46, active: true);
            window.Show();
            window.UpdateLayout();
            var bitmap = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render((Visual)window.Content);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(Path.Combine(folder, "Native-installer.png")))
                encoder.Save(stream);
            window.Close();
            return 0;
        }

        private static int UpgradeTest(string root)
        {
            Directory.CreateDirectory(root);
            string folder = Path.Combine(root, "upgrade-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var checks = new List<string>();
            Action<bool, string> check = (ok, name) =>
            {
                if (!ok)
                    throw new IOException(name);
                checks.Add(name);
            };
            try
            {
                // An installation of the first edition without AI (1.2 / 1.3) or of "English Vocab DB".
                File.WriteAllText(Path.Combine(folder, "VocabularyDatabase.exe"), "version 1.3 app");
                File.WriteAllText(Path.Combine(folder, "VocabularyDatabase.exe.config"), "version 1.3 config");
                File.WriteAllText(Path.Combine(folder, "EnglishVocabDB.exe"), "previous app");
                File.WriteAllText(Path.Combine(folder, "EnglishVocabDB.exe.config"), "previous config");
                File.WriteAllText(Path.Combine(folder, "english-vocab-db.html"), "previous HTML");
                string data = Path.Combine(folder, "NativeData");
                Directory.CreateDirectory(Path.Combine(data, "images"));
                File.WriteAllText(Path.Combine(data, "vocabulary.json"), "existing vocabulary");
                File.WriteAllBytes(Path.Combine(data, "images", "existing-image"), new byte[] { 1, 2, 3, 4 });

                Install.StopPrevious(folder);
                Install.Backup(folder);
                Install.Extract(folder);
                Install.RemoveLegacyExecutable(folder);

                string backup = Directory.GetDirectories(Path.Combine(folder, "Backups")).Single();
                check(File.ReadAllText(Path.Combine(backup, "VocabularyDatabase.exe")) == "version 1.3 app", "Version 1.3 application is backed up before replacement");
                check(File.ReadAllText(Path.Combine(backup, "VocabularyDatabase.exe.config")) == "version 1.3 config", "Version 1.3 configuration is backed up before replacement");
                check(File.ReadAllBytes(Path.Combine(data, "images", "existing-image")).SequenceEqual(new byte[] { 1, 2, 3, 4 }), "Existing attachment bytes are retained on upgrade");
                check(File.ReadAllText(Path.Combine(backup, "EnglishVocabDB.exe")) == "previous app", "Previous app is backed up");
                check(File.ReadAllText(Path.Combine(backup, "english-vocab-db.html")) == "previous HTML", "Previous HTML is backed up");
                check(File.ReadAllText(Path.Combine(data, "vocabulary.json")) == "existing vocabulary", "Existing vocabulary is retained");
                check(File.ReadAllText(Path.Combine(folder, "english-vocab-db.html")) == "previous HTML", "Browser storage origin is retained");
                check(Install.PackageMatches(Path.Combine(folder, "VocabularyDatabase.exe")), "Application matches the embedded package");
                check(File.Exists(Path.Combine(folder, "VocabularyDatabase.exe.config")), "Application configuration is installed");
                check(!File.Exists(Path.Combine(folder, "EnglishVocabDB.exe")) && !File.Exists(Path.Combine(folder, "ai-preferences.json")) && !File.Exists(Path.Combine(folder, "local-ai-seed.txt")), "Superseded executable is removed; nothing of the AI edition is written");
                string programs = Path.Combine(root, "Programs");
                check(AppInfo.InstallDirectory(programs) == Path.Combine(programs, "Vocabulary Database"), "New installations use the Vocabulary Database folder");
                Directory.CreateDirectory(Path.Combine(programs, "English Vocab DB"));
                check(AppInfo.InstallDirectory(programs) == Path.Combine(programs, "English Vocab DB"), "Upgrades reuse an existing English Vocab DB folder");
                check(AssemblyName.GetAssemblyName(Path.Combine(folder, "VocabularyDatabase.exe")).Version.ToString() == AppInfo.AssemblyVersion, "Packaged application has the current version");

                File.WriteAllText(Path.Combine(root, "native-upgrade-results.json"),
                    new JavaScriptSerializer().Serialize(new { passed = checks.Count, checks }));
                return 0;
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(root, "native-upgrade-error.txt"), ex.ToString());
                return 1;
            }
        }
    }
}
