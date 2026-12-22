using System;
using System.IO;
using System.Reflection;

namespace MusicMini
{
    /// <summary>Memuat WebView2 dari dalam exe, jadi tidak perlu file dll terpisah.</summary>
    static class Bundle
    {
        public static void Register() => AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            byte[] bytes = Read(new AssemblyName(e.Name).Name + ".dll");
            return bytes == null ? null : Assembly.Load(bytes);
        };

        static byte[] Read(string name)
        {
            using (Stream stream = typeof(Bundle).Assembly.GetManifestResourceStream(name))
            {
                if (stream == null) return null;
                var memory = new MemoryStream();
                stream.CopyTo(memory);
                return memory.ToArray();
            }
        }

        /// <summary>Loader ini dll native, jadi harus ada di disk sebelum dipakai.</summary>
        public static string ExtractLoader(string dataFolder)
        {
            string folder = Path.Combine(dataFolder, "Loader");
            string file = Path.Combine(folder, "WebView2Loader.dll");
            byte[] bytes = Read("WebView2Loader.dll");
            if (!File.Exists(file) || new FileInfo(file).Length != bytes.Length)
            {
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(file, bytes);
            }
            return folder;
        }
    }
}
