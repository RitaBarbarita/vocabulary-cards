using System;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Vocab
{
    // Pictures the user brings in (file, clipboard, drag and drop) for Picture blocks and cards.
    // The picture is reduced to 512 px on its longer side and stored as a new PNG next to the data;
    // the original file is only read, never changed or removed.
    public static class ImageIntake
    {
        public const int MaxSide = 512;
        public const string FileFilter = "Images|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.tif;*.tiff;*.ico|All files|*.*";
        private static readonly string[] Extensions = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".tif", ".tiff", ".ico", ".webp" };

        public static bool IsPictureFile(string path)
        {
            return path != null && Extensions.Contains(Path.GetExtension(path).ToLowerInvariant()) && File.Exists(path);
        }

        public static bool HasPicture(IDataObject data)
        {
            if (data == null)
                return false;
            if (data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = data.GetData(DataFormats.FileDrop) as string[];
                return files != null && files.Any(IsPictureFile);
            }
            return data.GetDataPresent("PNG") || data.GetDataPresent(DataFormats.Bitmap);
        }

        public static bool ClipboardHasPicture()
        {
            try
            {
                if (Clipboard.ContainsImage())
                    return true;
                if (!Clipboard.ContainsFileDropList())
                    return false;
                StringCollection files = Clipboard.GetFileDropList();
                return files.Cast<string>().Any(IsPictureFile);
            }
            catch (Exception)
            {
                // The clipboard can be busy (another program holds it).
                return false;
            }
        }

        // The first picture in the data, or null.
        public static BitmapSource Read(IDataObject data)
        {
            if (data == null)
                return null;
            if (data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = data.GetData(DataFormats.FileDrop) as string[];
                string file = files == null ? null : files.FirstOrDefault(IsPictureFile);
                return file == null ? null : ReadFile(file);
            }
            // Browsers and most editors put a PNG stream on the clipboard; it keeps transparency.
            if (data.GetDataPresent("PNG"))
            {
                var stream = data.GetData("PNG") as Stream;
                if (stream != null)
                    return Decode(stream);
            }
            return data.GetData(DataFormats.Bitmap) as BitmapSource;
        }

        public static BitmapSource ReadFile(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                return Decode(stream);
        }

        private static BitmapSource Decode(Stream stream)
        {
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames[0];
            frame.Freeze();
            return frame;
        }

        // Reduced so that the longer side is at most MaxSide pixels; smaller pictures stay as they are.
        public static BitmapSource Shrink(BitmapSource source)
        {
            int width = source.PixelWidth, height = source.PixelHeight;
            int longer = Math.Max(width, height);
            if (longer <= MaxSide)
                return source;
            double scale = (double)MaxSide / longer;
            int w = Math.Max(1, (int)Math.Round(width * scale));
            int h = Math.Max(1, (int)Math.Round(height * scale));
            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
            using (var drawing = visual.RenderOpen())
                drawing.DrawImage(source, new Rect(0, 0, w, h));
            var result = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            result.Render(visual);
            result.Freeze();
            return result;
        }

        public static void SavePng(BitmapSource bitmap, string path)
        {
            // Without the source's metadata: photo details (camera, GPS) are not copied into the app's files.
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap, null, null, null));
            string temp = path + ".tmp";
            using (var stream = File.Create(temp))
                encoder.Save(stream);
            if (File.Exists(path))
                File.Delete(path);
            File.Move(temp, path);
        }

        // ---- boards ----

        // Stores the picture in the board images folder; returns its file name (kept in the block), or null.
        public static string SaveToBoard(IDataObject data)
        {
            var picture = Read(data);
            return picture == null ? null : SaveToBoard(picture);
        }

        public static string SaveFileToBoard(string path)
        {
            return SaveToBoard(ReadFile(path));
        }

        public static string SaveToBoard(BitmapSource picture)
        {
            Directory.CreateDirectory(BoardImages.Folder);
            string name = Guid.NewGuid().ToString("N") + ".png";
            SavePng(Shrink(picture), BoardImages.PathOf(name));
            return name;
        }

        // ---- cards ----

        // A reduced copy in a temporary folder, waiting for the card to be saved.
        public static string PrepareForCard(BitmapSource picture)
        {
            string folder = Path.Combine(Path.GetTempPath(), "VocabularyDatabase-images");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".png");
            SavePng(Shrink(picture), path);
            return path;
        }
    }
}
