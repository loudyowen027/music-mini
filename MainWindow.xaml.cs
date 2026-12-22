using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace MusicMini
{
    [DataContract]
    public class Song
    {
        [DataMember(Name = "title")] public string Title = "";
        [DataMember(Name = "artist")] public string Artist = "";
        [DataMember(Name = "cover")] public string Cover = "";
        [DataMember(Name = "playing")] public bool Playing;
        [DataMember(Name = "position")] public double Position;
        [DataMember(Name = "duration")] public double Duration;
        /// <summary>Terisi kalau pesannya dari tombol jendela di halaman, bukan info lagu.</summary>
        [DataMember(Name = "window")] public string Window;
    }

    public partial class MainWindow : Window
    {
        const string Home = "https://music.youtube.com/";
        const string PlayGlyph = "\uE768", PauseGlyph = "\uE769";
        const double MiniWidth = 500, MiniHeight = 380;

        static readonly string DataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MusicMini");
        static readonly string SettingsFile = Path.Combine(DataFolder, "window.txt");
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 5000000 };

        readonly ImageSource appIcon;
        Song song = new Song();
        System.Drawing.Image coverBitmap;
        IntPtr hwnd;
        bool ready, mini;
        readonly TaskbarPanel panel = new TaskbarPanel();
        Rect fullBounds, miniBounds, beforeDrag;

        public MainWindow()
        {
            InitializeComponent();
            appIcon = Icon;
            LoadSettings();
            SourceInitialized += OnSourceInitialized;
            SizeChanged += (s, e) => UpdateMode();
            StateChanged += (s, e) => { UpdateMode(); UpdateMemory(); panel.Minimized = WindowState == WindowState.Minimized; FitMaximized(); SendMaximized(); };
            PreviewKeyDown += OnKey;
            Closing += (s, e) => SaveSettings();
            Loaded += async (s, e) => await StartWeb();
            Seek.SizeChanged += (s, e) => DrawProgress();
            DrawButtons();
            panel.Previous += () => Send("previous");
            panel.Toggle += () => Send("toggle");
            panel.Next += () => Send("next");
            panel.Open += BringToFront;
            panel.Show();
            Closed += (s, e) => panel.Close();
        }

        void BringToFront()
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        async Task StartWeb()
        {
            try
            {
                CoreWebView2Environment.SetLoaderDllFolderPath(Bundle.ExtractLoader(DataFolder));
                var options = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
                var environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(DataFolder, "Profile"), options);
                await Web.EnsureCoreWebView2Async(environment);
            }
            catch (Exception error)
            {
                MessageBox.Show(this, "WebView2 tidak bisa dijalankan.\n\n" + error.Message, "Music Mini", MessageBoxButton.OK, MessageBoxImage.Error);
                Close();
                return;
            }
            CoreWebView2 core = Web.CoreWebView2;
            core.Settings.IsStatusBarEnabled = false;
            core.WebMessageReceived += OnMessage;
            core.ContentLoading += (s, e) => Strip.Visibility = Visibility.Visible; // halaman baru belum tentu punya tombol
            core.NewWindowRequested += OnNewWindow;
            core.Settings.AreDefaultScriptDialogsEnabled = false;
            core.ScriptDialogOpening += OnDialog;
            using (var reader = new StreamReader(typeof(MainWindow).Assembly.GetManifestResourceStream("bridge.js")))
                await core.AddScriptToExecuteOnDocumentCreatedAsync(reader.ReadToEnd());
            core.Navigate(Home);
            ready = true;
            UpdateMode();
        }

        // "Leave site?" saat lagu diputar langsung disetujui, dialog lain tetap ditampilkan
        void OnDialog(object sender, CoreWebView2ScriptDialogOpeningEventArgs e)
        {
            if (e.Kind == CoreWebView2ScriptDialogKind.Beforeunload) { e.Accept(); return; }
            if (e.Kind == CoreWebView2ScriptDialogKind.Prompt) return;
            CoreWebView2Deferral wait = e.GetDeferral();
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var buttons = e.Kind == CoreWebView2ScriptDialogKind.Confirm ? MessageBoxButton.OKCancel : MessageBoxButton.OK;
                if (MessageBox.Show(this, e.Message, "Music Mini", buttons) == MessageBoxResult.OK) e.Accept();
                wait.Complete();
            }));
        }

        // Link luar dibuka di browser biasa, login Google tetap di jendela ini
        void OnNewWindow(object sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            e.Handled = true;
            if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out Uri uri) || (uri.Scheme != "https" && uri.Scheme != "http")) return;
            if (uri.Host == "music.youtube.com" || uri.Host == "accounts.google.com") Web.CoreWebView2.Navigate(uri.AbsoluteUri);
            else Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }

        async void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (!e.Source.StartsWith(Home, StringComparison.Ordinal)) return;
            Song next;
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(e.WebMessageAsJson)))
                next = (Song)new DataContractJsonSerializer(typeof(Song)).ReadObject(stream);
            if (next.Window != null) { WindowCommand(next.Window); return; }
            Song old = song;
            song = next;

            if (old.Title != next.Title || old.Artist != next.Artist)
            {
                bool any = next.Title.Length > 0;
                SongTitle.Text = any ? next.Title : "Belum ada lagu";
                SongArtist.Text = next.Artist;
                Title = !any ? "Music Mini" : next.Artist.Length > 0 ? next.Title + " - " + next.Artist : next.Title;
                Native.DwmInvalidateIconicBitmaps(hwnd);
            }
            if (old.Playing != next.Playing) DrawButtons();
            if (old.Title != next.Title || old.Artist != next.Artist || old.Playing != next.Playing) UpdatePanel();
            DrawProgress();
            if (old.Cover != next.Cover) await LoadCover(next.Cover);
        }

        async Task LoadCover(string url)
        {
            byte[] bytes = null;
            if (Uri.TryCreate(url, UriKind.Absolute, out Uri uri) && uri.Scheme == "https"
                && new[] { ".googleusercontent.com", ".ytimg.com", ".ggpht.com" }.Any(h => uri.Host.EndsWith(h, StringComparison.Ordinal)))
            {
                try { bytes = await Http.GetByteArrayAsync(uri); }
                catch (HttpRequestException) { }
                catch (TaskCanceledException) { }
            }
            if (song.Cover != url) return; // lagu sudah ganti selama cover diunduh

            BitmapSource picture = null;
            System.Drawing.Image bitmap = null;
            if (bytes != null)
            {
                try
                {
                    BitmapSource full = BitmapFrame.Create(new MemoryStream(bytes), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    int side = Math.Min(full.PixelWidth, full.PixelHeight);
                    picture = new CroppedBitmap(full, new Int32Rect((full.PixelWidth - side) / 2, (full.PixelHeight - side) / 2, side, side));
                    picture.Freeze();
                    bitmap = System.Drawing.Image.FromStream(new MemoryStream(bytes));
                }
                catch (Exception error) when (error is NotSupportedException || error is FileFormatException || error is ArgumentException) { picture = null; }
            }
            coverBitmap?.Dispose();
            coverBitmap = bitmap;
            Cover.Source = picture;
            Icon = picture ?? appIcon; // ikon taskbar ikut jadi cover
            Native.DwmInvalidateIconicBitmaps(hwnd);
            UpdatePanel();
        }

        void UpdatePanel() => panel.ShowSong(song.Title, song.Artist, Cover.Source, song.Playing);

        void Send(string command, double value = 0)
        {
            if (ready) Web.CoreWebView2.PostWebMessageAsJson(
                "{\"command\":\"" + command + "\",\"value\":" + value.ToString(CultureInfo.InvariantCulture) + "}");
        }

        void Previous_Click(object sender, EventArgs e) => Send("previous");
        void Toggle_Click(object sender, EventArgs e) => Send("toggle");
        void Next_Click(object sender, EventArgs e) => Send("next");

        void Seek_Click(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true; // jangan ikut menggeser jendela
            if (song.Duration > 0) Send("seek", Math.Floor(song.Duration * e.GetPosition(Seek).X / Seek.ActualWidth));
        }

        void DrawProgress() =>
            Progress.Width = song.Duration > 0 ? Seek.ActualWidth * Math.Min(1, song.Position / song.Duration) : 0;

        void DrawButtons()
        {
            string name = song.Playing ? "Jeda" : "Putar";
            ToggleButton.Content = CoverGlyph.Text = song.Playing ? PauseGlyph : PlayGlyph;
            ToggleButton.ToolTip = name;
            System.Windows.Automation.AutomationProperties.SetName(ToggleButton, name);
            ThumbToggle.Description = name;
            // Tombol taskbar harus kontras dengan tema Windows
            object light = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0);
            Brush brush = light is int value && value == 1 ? Brushes.Black : Brushes.White;
            ThumbPrevious.ImageSource = Glyph("\uE892", brush);
            ThumbToggle.ImageSource = Glyph(song.Playing ? PauseGlyph : PlayGlyph, brush);
            ThumbNext.ImageSource = Glyph("\uE893", brush);
        }

        static ImageSource Glyph(string text, Brush brush)
        {
            var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe MDL2 Assets"), 32, brush, 1.0);
            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 32, 32))));
            group.Children.Add(new GeometryDrawing(brush, null, formatted.BuildGeometry(new Point(0, 0))));
            var image = new DrawingImage(group);
            image.Freeze();
            return image;
        }

        /* Mode mini: otomatis saat jendela dikecilkan */
        void UpdateMode()
        {
            if (!ready || WindowState == WindowState.Minimized) return;
            bool small = WindowState == WindowState.Normal && (ActualWidth < MiniWidth || ActualHeight < MiniHeight);
            if (small != mini)
            {
                mini = small;
                Mini.Visibility = mini ? Visibility.Visible : Visibility.Collapsed;
                Full.Visibility = mini ? Visibility.Collapsed : Visibility.Visible;
                ApplyPin();
                UpdateMemory();
            }
            if (mini) ArrangeMini();
        }

        // Jendela pendek: cover di kiri. Jendela tinggi: cover di atas.
        void ArrangeMini()
        {
            var content = (FrameworkElement)Content;
            double width = content.ActualWidth, height = content.ActualHeight;
            bool tall = height > 230 && height > width * 0.75;
            Grid.SetColumnSpan(CoverBox, tall ? 2 : 1);
            Grid.SetRowSpan(CoverBox, tall ? 1 : 2);
            Grid.SetColumn(Info, tall ? 0 : 1);
            Grid.SetColumnSpan(Info, tall ? 2 : 1);
            Grid.SetRow(Info, tall ? 1 : 0);
            Grid.SetRowSpan(Info, tall ? 1 : 2);
            CoverBox.Width = tall ? double.NaN : Math.Min(height, width * 0.4);
        }

        void UpdateMemory()
        {
            if (ready) Web.CoreWebView2.MemoryUsageTargetLevel = mini || WindowState == WindowState.Minimized
                ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal;
        }

        bool pinned;
        void Pin_Click(object sender, RoutedEventArgs e) { pinned = !pinned; ApplyPin(); }
        void ApplyPin()
        {
            Topmost = mini && pinned;
            PinButton.Content = pinned ? "\uE77A" : "\uE718";
            PinButton.ToolTip = pinned ? "Lepas dari atas" : "Selalu di atas jendela lain";
        }

        void Expand_Click(object sender, RoutedEventArgs e) => SwitchSize();
        void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        void Maximize_Click(object sender, RoutedEventArgs e) => ToggleMaximize();
        void Close_Click(object sender, RoutedEventArgs e) => Close();
        void ToggleMaximize() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

        void Drag_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2 && !mini) ToggleMaximize();
            else Native.Drag(hwnd);
        }

        void WindowCommand(string command)
        {
            if (command == "ready") { Strip.Visibility = Visibility.Collapsed; SendMaximized(); }
            else if (command == "minimize") WindowState = WindowState.Minimized;
            else if (command == "maximize") ToggleMaximize();
            else if (command == "mini") ShrinkToCorner();
            else if (command == "close") Dispatcher.BeginInvoke(new Action(Close));
            else if (command == "drag") Native.Drag(hwnd);
        }

        void SendMaximized() => Send("maximized", WindowState == WindowState.Maximized ? 1 : 0);

        // Windows menaruh tepi jendela maximize di luar layar, jadi isinya digeser ke dalam
        void FitMaximized()
        {
            Root.Margin = new Thickness(0);
            if (WindowState != WindowState.Maximized) return;
            Thickness edge = Native.Overflow(hwnd);
            double scale = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
            Root.Margin = new Thickness(edge.Left / scale, edge.Top / scale, edge.Right / scale, edge.Bottom / scale);
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.M || Keyboard.Modifiers != ModifierKeys.Control) return;
            e.Handled = true;
            SwitchSize();
        }

        bool backToMaximized;

        /// <summary>Jadi player kecil di pojok kanan bawah layar.</summary>
        void ShrinkToCorner()
        {
            if (mini) return;
            Rect area = SystemParameters.WorkArea;
            miniBounds = new Rect(area.Right - miniBounds.Width, area.Bottom - miniBounds.Height, miniBounds.Width, miniBounds.Height);
            SwitchSize();
        }

        void SwitchSize()
        {
            bool maximize = mini && backToMaximized;
            backToMaximized = WindowState == WindowState.Maximized;
            if (WindowState != WindowState.Normal) WindowState = WindowState.Normal;
            Rect now = new Rect(Left, Top, ActualWidth, ActualHeight);
            beforeDrag = Rect.Empty;
            if (mini)
            {
                miniBounds = now;
                Place(fullBounds);
                if (maximize) WindowState = WindowState.Maximized;
            }
            else { fullBounds = now; Place(miniBounds); }
        }

        void Place(Rect r) { Left = r.Left; Top = r.Top; Width = r.Width; Height = r.Height; }

        /* Posisi jendela */
        void LoadSettings()
        {
            Rect area = SystemParameters.WorkArea;
            double width = Math.Min(1100, area.Width * 0.9), height = Math.Min(740, area.Height * 0.9);
            fullBounds = new Rect(area.Left + (area.Width - width) / 2, area.Top + (area.Height - height) / 2, width, height);
            miniBounds = new Rect(area.Right - 360, area.Bottom - 112, 360, 112);
            try
            {
                double[] v = File.ReadAllText(SettingsFile).Split(' ').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                Rect full = new Rect(v[0], v[1], v[2], v[3]), small = new Rect(v[4], v[5], v[6], v[7]);
                if (OnScreen(full) && full.Width >= MiniWidth && full.Height >= MiniHeight) fullBounds = full;
                if (OnScreen(small) && (small.Width < MiniWidth || small.Height < MiniHeight)) miniBounds = small;
                pinned = v[8] == 1;
            }
            catch (Exception e) when (e is IOException || e is FormatException || e is IndexOutOfRangeException || e is ArgumentException || e is UnauthorizedAccessException) { }
            WindowStartupLocation = WindowStartupLocation.Manual;
            Place(fullBounds);
        }

        static bool OnScreen(Rect r)
        {
            var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            return screen.Contains(new Point(r.Left + r.Width / 2, r.Top + 10));
        }

        void SaveSettings()
        {
            if (WindowState == WindowState.Normal)
            {
                var now = new Rect(Left, Top, ActualWidth, ActualHeight);
                if (mini) miniBounds = now; else fullBounds = now;
            }
            double[] v = { fullBounds.Left, fullBounds.Top, fullBounds.Width, fullBounds.Height, miniBounds.Left, miniBounds.Top, miniBounds.Width, miniBounds.Height, pinned ? 1 : 0 };
            try
            {
                Directory.CreateDirectory(DataFolder);
                File.WriteAllText(SettingsFile, string.Join(" ", v.Select(x => x.ToString(CultureInfo.InvariantCulture))));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        void OnSourceInitialized(object sender, EventArgs e)
        {
            hwnd = new WindowInteropHelper(this).Handle;
            Native.Prepare(hwnd);
            HwndSource.FromHwnd(hwnd).AddHook(Hook);
        }

        IntPtr Hook(IntPtr window, int message, IntPtr w, IntPtr l, ref bool handled)
        {
            if (message == Native.WM_DWMSENDICONICTHUMBNAIL)
            {
                Native.SendThumbnail(window, l, coverBitmap, SongTitle.Text, song.Artist);
                handled = true;
            }
            else if (message == Native.WM_ENTERSIZEMOVE && !mini) beforeDrag = new Rect(Left, Top, ActualWidth, ActualHeight);
            else if (message == Native.WM_EXITSIZEMOVE && mini && !beforeDrag.IsEmpty && beforeDrag.Width > 0)
            {
                fullBounds = beforeDrag; // ukuran sebelum dikecilkan, dipakai tombol tampilan penuh
                beforeDrag = Rect.Empty;
            }
            else if (message == Native.ShowMessage)
            {
                BringToFront();
            }
            return IntPtr.Zero;
        }
    }
}
