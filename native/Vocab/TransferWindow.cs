using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace Vocab
{
    // Shown once on first start when cards from the old browser version need to be moved over.
    public sealed class TransferWindow : RetroWindow
    {
        public bool Success;

        private readonly string profile;
        private readonly string html;
        private readonly Store store;
        private bool running;

        public TransferWindow(string profileFolder, string originalHtml, Store data)
            : base(AppInfo.Name + " Setup", 460, 170)
        {
            profile = profileFolder;
            html = originalHtml;
            store = data;

            var meter = new SquareMeter { Margin = new Thickness(0, 15, 0, 0) };
            meter.Set(0, active: true);
            var layout = new StackPanel { Margin = new Thickness(18) };
            layout.Children.Add(Retro.Text("Transferring cards…"));
            layout.Children.Add(meter);
            Body = layout;

            Loaded += delegate { Run(); };
            Closing += (s, e) =>
            {
                if (running)
                    e.Cancel = true;
            };
        }

        private async void Run()
        {
            running = true;
            try
            {
                using (var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(10)))
                    await Migration.Import(profile, html, store, timeout.Token);
                Success = true;
            }
            catch (Exception ex)
            {
                Retro.Message("Data transfer could not finish.\n\n" + ex.Message + "\n\nYour previous data was kept.");
            }
            finally
            {
                running = false;
                Close();
            }
        }
    }
}
