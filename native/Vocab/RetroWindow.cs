using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace Vocab
{
    // Borderless window with a Windows 95 style title bar. All windows of the app derive from it.
    public class RetroWindow : Window
    {
        private const int WM_GETMINMAXINFO = 0x0024;
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_DONOTROUND = 1;

        private readonly TextBlock caption;
        private readonly ContentControl body = new ContentControl();

        public RetroWindow(string title, double width = 600, double height = 700, bool resize = false)
        {
            Title = title;
            Width = width;
            Height = height;
            MinWidth = 360;
            MinHeight = 130;
            WindowStyle = WindowStyle.None;
            ResizeMode = resize ? ResizeMode.CanResize : ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            Icon = Retro.Bitmap("app");

            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 28,
                ResizeBorderThickness = new Thickness(resize ? 4 : 0),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false,
                NonClientFrameEdges = NonClientFrameEdges.None
            });

            SourceInitialized += delegate
            {
                IntPtr handle = new WindowInteropHelper(this).Handle;
                HwndSource.FromHwnd(handle).AddHook(KeepMaximizedInWorkArea);
                // Windows 11 rounds window corners; square ones suit the style.
                int square = DWMWCP_DONOTROUND;
                DwmSetWindowAttribute(handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref square, sizeof(int));
            };

            var titleBar = new Grid { Background = Retro.Navy, Height = 24 };
            titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            caption = Retro.Text(title, bold: true, color: Brushes.White);
            var titleText = Retro.Row(Retro.Icon("app"), caption);
            titleText.Margin = new Thickness(4, 0, 0, 0);
            titleBar.Children.Add(titleText);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            if (resize)
            {
                buttons.Children.Add(Retro.Caption("minimize", "Minimize", () => SystemCommands.MinimizeWindow(this)));
                buttons.Children.Add(Retro.Caption("maximize", "Maximize", () =>
                {
                    if (WindowState == WindowState.Maximized)
                        SystemCommands.RestoreWindow(this);
                    else
                        SystemCommands.MaximizeWindow(this);
                }));
            }
            buttons.Children.Add(Retro.Caption("close", "Close", Close));
            Grid.SetColumn(buttons, 1);
            titleBar.Children.Add(buttons);

            var layout = new DockPanel { Margin = new Thickness(3) };
            DockPanel.SetDock(titleBar, Dock.Top);
            layout.Children.Add(titleBar);
            layout.Children.Add(body);
            Content = Retro.Frame(layout);

            // Small fixed-size dialogs close on Escape.
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape && !resize)
                    Close();
            };
        }

        public UIElement Body
        {
            get { return body.Content as UIElement; }
            set { body.Content = value; }
        }

        public void SetCaption(string title)
        {
            Title = title;
            caption.Text = title;
        }

        // Without a standard frame a maximized window would cover the taskbar; limit it to the work area.
        private IntPtr KeepMaximizedInWorkArea(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message != WM_GETMINMAXINFO)
                return IntPtr.Zero;

            var monitorInfo = new MonitorInfo { size = Marshal.SizeOf(typeof(MonitorInfo)) };
            if (!GetMonitorInfo(MonitorFromWindow(window, MONITOR_DEFAULTTONEAREST), ref monitorInfo))
                return IntPtr.Zero;

            var info = (MinMaxInfo)Marshal.PtrToStructure(lParam, typeof(MinMaxInfo));
            info.maxPosition.x = monitorInfo.work.left - monitorInfo.monitor.left;
            info.maxPosition.y = monitorInfo.work.top - monitorInfo.monitor.top;
            info.maxSize.x = monitorInfo.work.right - monitorInfo.work.left;
            info.maxSize.y = monitorInfo.work.bottom - monitorInfo.work.top;

            var target = HwndSource.FromHwnd(window).CompositionTarget;
            Matrix toDevice = target != null ? target.TransformToDevice : Matrix.Identity;
            info.minTrack.x = Math.Max(info.minTrack.x, (int)Math.Ceiling(MinWidth * toDevice.M11));
            info.minTrack.y = Math.Max(info.minTrack.y, (int)Math.Ceiling(MinHeight * toDevice.M22));
            info.maxTrack.x = Math.Max(info.maxTrack.x, info.maxSize.x);
            info.maxTrack.y = Math.Max(info.maxTrack.y, info.maxSize.y);

            Marshal.StructureToPtr(info, lParam, false);
            handled = true;
            return IntPtr.Zero;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

#pragma warning disable 649 // filled in by Windows
        private struct NativePoint
        {
            public int x;
            public int y;
        }

        private struct NativeRect
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }

        private struct MonitorInfo
        {
            public int size;
            public NativeRect monitor;
            public NativeRect work;
            public uint flags;
        }

        private struct MinMaxInfo
        {
            public NativePoint reserved;
            public NativePoint maxSize;
            public NativePoint maxPosition;
            public NativePoint minTrack;
            public NativePoint maxTrack;
        }
#pragma warning restore 649
    }
}
