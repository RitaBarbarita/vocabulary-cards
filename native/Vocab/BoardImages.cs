using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media.Imaging;

namespace Vocab
{
    // Pictures used on boards. They are copies of card images, so deleting a card does not
    // leave a hole in a board. Blocks store only the file name.
    public static class BoardImages
    {
        // Set by BoardRepository: <data folder>\board-images
        public static string Folder;

        private static readonly Dictionary<string, BitmapSource> cache = new Dictionary<string, BitmapSource>();

        public static string PathOf(string name)
        {
            bool unsafeName = string.IsNullOrWhiteSpace(name)
                || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Contains("..");
            if (unsafeName || Folder == null)
                throw new InvalidDataException("Invalid picture name.");
            return Path.Combine(Folder, name);
        }

        // Copies a picture into the folder under a new unique name and returns that name.
        public static string Import(string sourceFile)
        {
            Directory.CreateDirectory(Folder);
            string name = Guid.NewGuid().ToString("N") + Path.GetExtension(sourceFile).ToLowerInvariant();
            File.Copy(sourceFile, PathOf(name));
            return name;
        }

        // Null if the file is missing or cannot be decoded. Names never change, so decoded pictures are cached.
        public static BitmapSource Load(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            BitmapSource bitmap;
            if (cache.TryGetValue(name, out bitmap))
                return bitmap;
            try
            {
                string path = PathOf(name);
                if (!File.Exists(path))
                    return null;
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.UriSource = new Uri(path);
                image.EndInit();
                image.Freeze();
                cache[name] = image;
                return image;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static BitmapImage Thumbnail(string path, int width)
        {
            try
            {
                if (!File.Exists(path))
                    return null;
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.UriSource = new Uri(path);
                image.DecodePixelWidth = width;
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
