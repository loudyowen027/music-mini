using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace MusicMini
{
    static class Native
    {
        public const int WM_ENTERSIZEMOVE = 0x0231, WM_EXITSIZEMOVE = 0x0232;
        public const int WM_DWMSENDICONICTHUMBNAIL = 0x0323;
        public static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);
        public static readonly int ShowMessage = RegisterWindowMessage("MusicMini.Show");

        const int DISALLOW_PEEK = 11, FORCE_ICONIC = 7, HAS_ICONIC = 10, DARK_TITLE = 20;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        [DllImport("dwmapi.dll")] static extern int DwmSetIconicThumbnail(IntPtr hwnd, IntPtr bitmap, int flags);
        [DllImport("dwmapi.dll")] public static extern int DwmInvalidateIconicBitmaps(IntPtr hwnd);

        /// <summary>Preview di taskbar digambar sendiri (cover dan judul), bukan isi jendela.</summary>
        public static void Prepare(IntPtr hwnd)
        {
            foreach (int attribute in new[] { DARK_TITLE, FORCE_ICONIC, HAS_ICONIC, DISALLOW_PEEK })
            {
                int on = 1;
                DwmSetWindowAttribute(hwnd, attribute, ref on, sizeof(int));
            }
        }

        public static void SendThumbnail(IntPtr hwnd, IntPtr lParam, Image cover, string title, string artist)
        {
            int size = lParam.ToInt32();
            using (Bitmap bitmap = DrawThumbnail((size >> 16) & 0xffff, size & 0xffff, cover, title, artist))
            {
                IntPtr handle = bitmap.GetHbitmap(Color.FromArgb(0));
                DwmSetIconicThumbnail(hwnd, handle, 0);
                DeleteObject(handle);
            }
        }

        public static Bitmap DrawThumbnail(int width, int height, Image cover, string title, string artist)
        {
            var bitmap = new Bitmap(Math.Max(width, 1), Math.Max(height, 1), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.FromArgb(24, 24, 24));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                int side = Math.Min(height, width / 2);
                int top = (height - side) / 2;
                if (cover != null)
                {
                    int crop = Math.Min(cover.Width, cover.Height);
                    g.DrawImage(cover, new Rectangle(0, top, side, side),
                        new Rectangle((cover.Width - crop) / 2, (cover.Height - crop) / 2, crop, crop), GraphicsUnit.Pixel);
                }
                float em = Math.Max(9f, height / 8.5f);
                int left = cover == null ? 10 : side + 10;
                var area = new RectangleF(left, 0, Math.Max(1, width - left - 6), height);
                using (var bold = new Font("Segoe UI", em, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var normal = new Font("Segoe UI", em * 0.88f, GraphicsUnit.Pixel))
                using (var muted = new SolidBrush(Color.FromArgb(185, 185, 185)))
                using (var format = new StringFormat { Trimming = StringTrimming.EllipsisWord })
                {
                    float titleHeight = Math.Min(g.MeasureString(title, bold, new SizeF(area.Width, 1000), format).Height, bold.GetHeight(g) * 3.1f);
                    float artistHeight = Math.Min(g.MeasureString(artist, normal, new SizeF(area.Width, 1000), format).Height, normal.GetHeight(g) * 2.1f);
                    float y = Math.Max(0, (height - titleHeight - artistHeight) / 2);
                    g.DrawString(title, bold, Brushes.White, new RectangleF(area.X, y, area.Width, titleHeight), format);
                    g.DrawString(artist, normal, muted, new RectangleF(area.X, y + titleHeight, area.Width, artistHeight), format);
                }
            }
            return bitmap;
        }
    }
}
