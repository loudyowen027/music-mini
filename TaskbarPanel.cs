using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MusicMini
{
    /// <summary>Panel kecil di taskbar, di sebelah kiri ikon jam dan wifi: cover dan tombol. Judul muncul saat cover disorot.</summary>
    class TaskbarPanel : Window
    {
        const double PanelWidth = 138;

        readonly Image cover = new Image { Stretch = Stretch.UniformToFill };
        readonly Border picture;
        readonly TextBlock toggle;
        readonly TextBlock[] icons = new TextBlock[3];
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        readonly WinEventCallback onForeground; // disimpan supaya tidak dibuang garbage collector
        IntPtr hwnd, hook;
        bool hasSong, dismissed, playing, minimized;
        DateTime pausedAt;

        /// <summary>Panel cuma dipakai saat jendela utama di-minimize.</summary>
        public bool Minimized { set { minimized = value; Place(); } }

        // Setelah dijeda, panel bertahan sebentar supaya tombol putar masih bisa dipakai
        bool Wanted => hasSong && !dismissed && minimized && (playing || DateTime.UtcNow - pausedAt < TimeSpan.FromSeconds(30));

        public event Action Previous, Toggle, Next, Open;

        public TaskbarPanel()
        {
            Title = "Music Mini taskbar";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Width = PanelWidth;
            Height = 40;
            Left = Top = -10000;

            picture = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(4), ClipToBounds = true, Background = new SolidColorBrush(Color.FromArgb(60, 128, 128, 128)), Child = cover };
            picture.Cursor = Cursors.Hand;
            picture.HorizontalAlignment = HorizontalAlignment.Left;
            picture.MouseLeftButtonUp += (s, e) => Open?.Invoke();

            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            buttons.Children.Add(MakeButton("\uE892", "Sebelumnya", () => Previous?.Invoke(), out icons[0]));
            buttons.Children.Add(MakeButton("\uE768", "Putar / jeda", () => Toggle?.Invoke(), out icons[1]));
            buttons.Children.Add(MakeButton("\uE893", "Berikutnya", () => Next?.Invoke(), out icons[2]));
            toggle = icons[1];
            DockPanel.SetDock(buttons, Dock.Right);

            var hide = new MenuItem { Header = "Sembunyikan sampai Music Mini dibuka lagi" };
            hide.Click += (s, e) => { dismissed = true; Place(); };
            Content = new DockPanel { Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)), Children = { buttons, picture }, ContextMenu = new ContextMenu { Items = { hide } } };

            onForeground = (a, b, c, d, e, f, g) => Place();
            SourceInitialized += (s, e) =>
            {
                hwnd = new WindowInteropHelper(this).Handle;
                SetWindowLong(hwnd, -20, GetWindowLong(hwnd, -20) | 0x08000000 | 0x80); // tidak merebut fokus, tidak ada di Alt+Tab
                hook = SetWinEventHook(3, 3, IntPtr.Zero, onForeground, 0, 0, 0);
            };
            Closed += (s, e) => { timer.Stop(); UnhookWinEvent(hook); };
            timer.Tick += (s, e) => Place();
            timer.Start();
        }

        // Tanpa template bawaan: cuma ikon dengan latar tipis saat disorot
        static Button MakeButton(string glyph, string name, Action action, out TextBlock icon)
        {
            icon = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var frame = new FrameworkElementFactory(typeof(Border));
            frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            frame.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            frame.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            var button = new Button { Width = 32, Height = 32, Background = Brushes.Transparent, Content = icon, ToolTip = name, Focusable = false, Template = new ControlTemplate(typeof(Button)) { VisualTree = frame } };
            System.Windows.Automation.AutomationProperties.SetName(button, name);
            var hover = new SolidColorBrush(Color.FromArgb(50, 128, 128, 128));
            button.MouseEnter += (s, e) => button.Background = hover;
            button.MouseLeave += (s, e) => button.Background = Brushes.Transparent;
            button.Click += (s, e) => action();
            return button;
        }

        public void ShowSong(string songTitle, string songArtist, ImageSource image, bool nowPlaying)
        {
            if (playing && !nowPlaying) pausedAt = DateTime.UtcNow;
            playing = nowPlaying;
            object light = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0);
            Brush ink = Foreground = light is int value && value == 1 ? Brushes.Black : Brushes.White;
            hasSong = songTitle.Length > 0;
            picture.ToolTip = songArtist.Length > 0 ? songTitle + " - " + songArtist : songTitle;
            cover.Source = image;
            foreach (var icon in icons) icon.Foreground = ink;
            toggle.Text = playing ? "\uE769" : "\uE768";
            Place();
        }

        // Taskbar bisa pindah, sembunyi, atau naik ke atas panel ini, jadi posisinya dicek berkala
        void Place()
        {
            if (hwnd == IntPtr.Zero) return;
            IntPtr bar = FindWindow("Shell_TrayWnd", null);
            IntPtr tray = FindWindowEx(bar, IntPtr.Zero, "TrayNotifyWnd", null);
            bool ok = Wanted && bar != IntPtr.Zero && IsWindowVisible(bar) && GetWindowRect(bar, out Box b)
                & GetWindowRect(tray, out Box t) && b.Right - b.Left > b.Bottom - b.Top && !Fullscreen(bar, b, out bool hidden) && !hidden;
            if (!ok) { ShowWindow(hwnd, 0); return; }
            double scale = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1;
            GetWindowRect(bar, out b);
            GetWindowRect(tray, out t);
            int width = (int)(PanelWidth * scale), height = (int)(40 * scale);
            // 0x50 = tampilkan tanpa mengambil fokus
            SetWindowPos(hwnd, new IntPtr(-1), t.Left - width - (int)(6 * scale), b.Top + (b.Bottom - b.Top - height) / 2, width, height, 0x50);
        }

        // Video atau game layar penuh tidak boleh tertutup; taskbar auto-hide ikut diperiksa
        static bool Fullscreen(IntPtr bar, Box b, out bool hidden)
        {
            var screen = new Monitor { Size = Marshal.SizeOf(typeof(Monitor)) };
            IntPtr handle = MonitorFromWindow(bar, 2);
            GetMonitorInfo(handle, ref screen);
            hidden = b.Top >= screen.Full.Bottom - 8 || b.Bottom <= screen.Full.Top + 8;
            IntPtr front = GetForegroundWindow();
            if (front == IntPtr.Zero || front == bar || MonitorFromWindow(front, 2) != handle) return false;
            var name = new System.Text.StringBuilder(64);
            GetClassName(front, name, name.Capacity);
            string kind = name.ToString();
            if (kind == "Progman" || kind == "WorkerW" || kind == "XamlExplorerHostIslandWindow" || kind == "Windows.UI.Core.CoreWindow") return false;
            GetWindowRect(front, out Box f);
            Box m = screen.Full;
            // Jendela maximize biasa punya judul dan melewati tepi layar, itu bukan layar penuh
            return f.Left <= m.Left && f.Top <= m.Top && f.Right >= m.Right && f.Bottom >= m.Bottom && (GetWindowLong(front, -16) & 0x00C00000) != 0x00C00000;
        }

        struct Box { public int Left, Top, Right, Bottom; }
        struct Monitor { public int Size; public Box Full, Work; public int Flags; }
        delegate void WinEventCallback(IntPtr hook, uint e, IntPtr hwnd, int id, int child, uint thread, uint time);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string kind, string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string kind, string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder text, int max);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out Box box);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int command);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor, ref Monitor info);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEventCallback callback, uint process, uint thread, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    }
}
