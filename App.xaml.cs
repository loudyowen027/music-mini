using System;
using System.Threading;
using System.Windows;

namespace MusicMini
{
    public partial class App : Application
    {
        Mutex single;

        static App() => Bundle.Register();

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            single = new Mutex(true, "MusicMini.SingleInstance", out bool first);
            if (!first)
            {
                Native.PostMessage(Native.HWND_BROADCAST, Native.ShowMessage, IntPtr.Zero, IntPtr.Zero);
                Shutdown();
                return;
            }
            new MainWindow().Show();
        }
    }
}
