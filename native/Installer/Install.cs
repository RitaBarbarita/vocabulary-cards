using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Vocab
{
    // Setup program. The application files are embedded as "Package.*" resources and copied to
    // %LOCALAPPDATA%\Programs\<product name> (the edition without AI keeps an existing "English Vocab DB"
    // folder). No administrator rights are needed.
    public static class Install
    {
        private const string ShortcutName = AppInfo.Name + ".lnk";
        private const string IconFile = "app-icon.ico";

        // Embedded resource suffix -> installed file name.
        private static readonly string[][] Package =
        {
            new[] { "App", AppInfo.ExecutableName },
            new[] { "Config", AppInfo.ExecutableName + ".config" },
            new[] { "Icon", "app-icon.png" },
            new[] { "IconIco", IconFile },
            new[] { "Uninstall", "uninstall.cmd" }
        };

        // Files that an update replaces; copies go to Backups\<date> first.
        private static readonly string[] BackedUpFiles =
        {
            AppInfo.ExecutableName, AppInfo.ExecutableName + ".config",
            AppInfo.LegacyExecutableName, AppInfo.LegacyExecutableName + ".config",
            "english-vocab-db.html", "app-icon.png", IconFile, "app-icon-native-1.0.ico",
            "uninstall.cmd"
        };

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
#if SELF_TESTS
                int? testResult = InstallerTests.RunBeforeUi(args);
                if (testResult.HasValue)
                    return testResult.Value;
#endif
                var application = new Application();
                Retro.Init();
#if SELF_TESTS
                testResult = InstallerTests.RunWithUi(args);
                if (testResult.HasValue)
                    return testResult.Value;
#endif
                application.Run(new InstallWindow());
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, AppInfo.Name + " Setup");
                return 1;
            }
        }

        public static string DefaultFolder()
        {
            return AppInfo.InstallDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"));
        }

        // The steps that run in the background while the progress bar moves.
        internal static void InstallFiles(string folder, Action<string, int> report)
        {
            report("Preparing…", 0);
            StopPrevious(folder);
            Backup(folder);
            report("Installing…", 30);
            Extract(folder);
            RemoveLegacyExecutable(folder);
            report("Finishing…", 80);
        }

        public static void Extract(string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (var item in Package)
            {
                using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("Package." + item[0]))
                {
                    if (resource == null)
                        throw new InvalidOperationException("Missing installer resource.");
                    using (var file = File.Create(Path.Combine(folder, item[1])))
                        resource.CopyTo(file);
                }
            }
        }

        internal static bool PackageMatches(string file)
        {
            using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("Package.App"))
            using (var copy = new MemoryStream())
            {
                resource.CopyTo(copy);
                return File.ReadAllBytes(file).SequenceEqual(copy.ToArray());
            }
        }

        internal static void Backup(string folder)
        {
            if (!Directory.Exists(folder))
                return;
            string backup = Path.Combine(folder, "Backups", DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            foreach (string name in BackedUpFiles)
            {
                string file = Path.Combine(folder, name);
                if (!File.Exists(file))
                    continue;
                Directory.CreateDirectory(backup);
                File.Copy(file, Path.Combine(backup, name));
            }
        }

        // The app was called EnglishVocabDB.exe before; the backup keeps the old copy.
        internal static void RemoveLegacyExecutable(string folder)
        {
            foreach (string name in new[] { AppInfo.LegacyExecutableName, AppInfo.LegacyExecutableName + ".config" })
            {
                string file = Path.Combine(folder, name);
                if (File.Exists(file))
                    File.Delete(file);
            }
        }

        // Gives a running copy of the app (from this folder) a few seconds to close.
        internal static void StopPrevious(string folder)
        {

            foreach (string name in new[] { "VocabularyDatabaseAI", "VocabularyDatabase", "EnglishVocabDB" })
            {
                foreach (var process in Process.GetProcessesByName(name))
                {
                    using (process)
                    {
                        try
                        {
                            bool ours = string.Equals(Path.GetDirectoryName(process.MainModule.FileName), folder, StringComparison.OrdinalIgnoreCase);
                            if (ours && !process.WaitForExit(5000))
                                throw new IOException("Close " + AppInfo.Name + " and try again.");
                        }
                        catch (Win32Exception)
                        {
                            // Access denied: not a process of this user.
                        }
                        catch (InvalidOperationException)
                        {
                            // Exited meanwhile.
                        }
                    }
                }
            }
        }

        // Desktop and Start menu shortcuts plus the entry in "Installed apps".
        internal static void Register(string folder)
        {
            WriteShortcuts(folder, new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.Programs)
            });
            using (var key = Registry.CurrentUser.CreateSubKey(AppInfo.RegistryPath))
            {
                key.SetValue("DisplayName", AppInfo.Name);
                key.SetValue("DisplayVersion", AppInfo.Version);
                key.SetValue("Publisher", "Local application");
                key.SetValue("InstallLocation", folder);
                key.SetValue("DisplayIcon", Path.Combine(folder, IconFile));
                key.SetValue("UninstallString", "\"" + Path.Combine(folder, "uninstall.cmd") + "\"");
                key.SetValue("NoModify", 1);
                key.SetValue("NoRepair", 1);
            }
        }

        private const uint SHCNE_CREATE = 0x00002000;
        private const uint SHCNF_PATHW_FLUSH = 0x00001005;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern void SHChangeNotify(uint eventId, uint flags, string item, IntPtr unused);

        private static void WriteShortcuts(string folder, string[] directories)
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null)
                throw new InvalidOperationException("Windows shortcuts are unavailable.");
            dynamic shell = Activator.CreateInstance(shellType);
            try
            {
                foreach (string directory in directories)
                {
                    string path = Path.Combine(directory, ShortcutName);
                    dynamic shortcut = shell.CreateShortcut(path);
                    try
                    {
                        shortcut.TargetPath = Path.Combine(folder, AppInfo.ExecutableName);
                        shortcut.WorkingDirectory = folder;
                        shortcut.IconLocation = Path.Combine(folder, IconFile) + ",0";
                        shortcut.Description = AppInfo.Name;
                        shortcut.Save();
                    }
                    finally
                    {
                        Marshal.FinalReleaseComObject(shortcut);
                    }
                    // Lets Explorer show the new icon right away.
                    SHChangeNotify(SHCNE_CREATE, SHCNF_PATHW_FLUSH, path, IntPtr.Zero);
                    RemoveLegacyShortcut(shell, directory, folder);
                }
            }
            finally
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }

        private const uint SHCNE_DELETE = 0x00000004;

        // An "English Vocab DB" shortcut from the first versions is removed, but only if it points to this folder.
        private static void RemoveLegacyShortcut(dynamic shell, string directory, string folder)
        {
            string path = Path.Combine(directory, AppInfo.LegacyName + ".lnk");
            if (!File.Exists(path))
                return;
            string target;
            dynamic shortcut = shell.CreateShortcut(path);
            try
            {
                target = shortcut.TargetPath;
            }
            finally
            {
                Marshal.FinalReleaseComObject(shortcut);
            }
            bool ours = string.Equals(target, Path.Combine(folder, AppInfo.LegacyExecutableName), StringComparison.OrdinalIgnoreCase)
                || string.Equals(target, Path.Combine(folder, AppInfo.ExecutableName), StringComparison.OrdinalIgnoreCase);
            if (!ours)
                return;
            File.Delete(path);
            SHChangeNotify(SHCNE_DELETE, SHCNF_PATHW_FLUSH, path, IntPtr.Zero);
        }
    }

    internal sealed class InstallWindow : RetroWindow
    {
        private const double WindowHeight = 260;
        private readonly TextBlock status = Retro.Text("Close the app before installing.");
        internal readonly SquareMeter Meter = new SquareMeter { Margin = new Thickness(0, 18, 0, 20) };
        private readonly Button install;
        private readonly Button cancel;
        private readonly string folder;
        private bool running;
        private bool finished;

        public InstallWindow()
            : this(Install.DefaultFolder())
        {
        }

        public InstallWindow(string directory)
            : base(AppInfo.Name + " Setup", 520, WindowHeight)
        {
            folder = directory;
            var layout = new StackPanel { Margin = new Thickness(18) };
            layout.Children.Add(Retro.Row(Retro.Icon("book", 32), Retro.Text(AppInfo.Name, bold: true, size: 16)));
            layout.Children.Add(Retro.Text("Version " + AppInfo.Version, size: 11));

            status.Margin = new Thickness(0, 14, 0, 0);
            layout.Children.Add(status);
            layout.Children.Add(Meter);

            install = Retro.Button("Install", null, Run);
            cancel = Retro.Button("Cancel", null, Close);
            var buttons = Retro.Row(cancel, install);
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            layout.Children.Add(buttons);
            Body = layout;

            Closing += (s, e) =>
            {
                if (running)
                    e.Cancel = true;
            };
        }


        private async void Run()
        {
            if (finished)
            {
                Process.Start(new ProcessStartInfo(Path.Combine(folder, AppInfo.ExecutableName)) { UseShellExecute = false });
                Close();
                return;
            }
            if (running)
                return;
            running = true;
            install.IsEnabled = false;
            cancel.IsEnabled = false;
            Meter.Set(0, active: true);
            IProgress<Tuple<string, int>> progress = new Progress<Tuple<string, int>>(update =>
            {
                status.Text = update.Item1;
                Meter.Set(update.Item2, active: true);
            });
            try
            {
                Action<string, int> report = (text, percent) => progress.Report(Tuple.Create(text, percent));
                await Task.Run(() => Install.InstallFiles(folder, report));
                Install.Register(folder);
                finished = true;
                status.Text = "Ready.";
                Meter.Set(100, active: false);
                SetText(install, "Open app");
                SetText(cancel, "Close");
            }
            catch (Exception ex)
            {
                status.Text = "Installation failed.";
                Retro.Message(ex.Message);
                Meter.Set(0, active: false);
            }
            finally
            {
                running = false;
                install.IsEnabled = true;
                cancel.IsEnabled = true;
            }
        }

        private static void SetText(Button button, string text)
        {
            var content = (StackPanel)button.Content;
            content.Children.Clear();
            content.Children.Add(Retro.Text(text));
        }
    }
}
