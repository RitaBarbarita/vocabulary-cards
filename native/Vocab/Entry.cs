using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;

namespace Vocab
{
    public static class Entry
    {
        public static string DataRoot;

        [STAThread]
        public static int Main(string[] args)
        {
            DataRoot = Path.Combine(AppInfo.DataDirectory, "NativeData");
            foreach (string arg in args)
            {
                if (arg.StartsWith("--data-root="))
                    DataRoot = Path.GetFullPath(arg.Substring("--data-root=".Length));
            }

            var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Retro.Init();

#if SELF_TESTS
            int? testResult = SelfTests.Run(args);
            if (testResult.HasValue)
                return testResult.Value;
#endif

            // One instance per data folder.
            bool createdNew;
            using (var mutex = new Mutex(true, "Local\\EnglishVocabDB.Native." + FolderKey(DataRoot), out createdNew))
            {
                if (!createdNew)
                {
                    Retro.Message(AppInfo.Name + " is already open.");
                    return 0;
                }
                try
                {
                    // 1.4 changes the board format: the data as it was is copied (and checked) first.
                    DataBackup.BeforeUpgrade(DataRoot);
                    var store = new Store(DataRoot);
                    if (!TransferFromBrowserVersion(store))
                    {
                        application.Shutdown();
                        return 1;
                    }

                    var window = new MainWindow(store, null);
                    application.MainWindow = window;
                    application.ShutdownMode = ShutdownMode.OnMainWindowClose;
                    application.Run(window);
                    return 0;
                }
                catch (Exception ex)
                {
                    Retro.Message(ex.Message);
                    return 1;
                }
                finally
                {
                    mutex.ReleaseMutex();
                }
            }
        }

        private static string FolderKey(string folder)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(folder))).Replace("-", "").Substring(0, 16);
        }

        // On the very first start after updating from the browser version, move its cards over.
        private static bool TransferFromBrowserVersion(Store store)
        {
            string browserProfile = Path.Combine(AppInfo.DataDirectory, "BrowserData");
            if (File.Exists(store.FileName) || !Directory.Exists(browserProfile))
                return true;

            // The old storage belongs to the origin of this file, so it has to exist (even if empty).
            string oldPage = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "english-vocab-db.html");
            if (!File.Exists(oldPage))
                File.WriteAllText(oldPage, "<!doctype html><meta charset=\"utf-8\"><title>Vocabulary data transfer</title>");

            var transfer = new TransferWindow(browserProfile, oldPage, store);
            transfer.ShowDialog();
            return transfer.Success;
        }
    }
}
