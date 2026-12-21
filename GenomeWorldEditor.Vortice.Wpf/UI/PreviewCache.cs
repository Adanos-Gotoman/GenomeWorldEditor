using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Geometry;
using GenomeWorldEditor.Dx11.Rendering;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

// Window-local cache for standalone files. No material or archive indexes on workers.
internal sealed class PreviewCache
{
    private const int Capacity = 256;
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<string> _order = new();
    private sealed record Entry(long Size, DateTime Modified, BitmapSource Image, LinkedListNode<string> Node);

    internal Task<BitmapSource?> LoadAsync(string path, string extension, CancellationToken token) =>
        Task.Run(() => Load(path, extension, token), token);

    private BitmapSource? Load(string path, string extension, CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            var file = new FileInfo(path);
            if (!file.Exists) return null;
            long size = file.Length;
            DateTime stamp = file.LastWriteTimeUtc;
            string key = file.FullName;
            lock (_entries)
            {
                if (_entries.TryGetValue(key, out var cached) && cached.Size == size && cached.Modified == stamp)
                {
                    _order.Remove(cached.Node);
                    _order.AddFirst(cached.Node);
                    return cached.Image;
                }
            }

            var bytes = File.ReadAllBytes(key);
            token.ThrowIfCancellationRequested();
            BitmapSource? image;
            if (extension is ".ximg" or "._ximg" or ".dds")
            {
                var dds = extension == ".dds" ? bytes : XimgParser.Parse(bytes).Payload;
                image = DdsPreview.TryDecodeDdsThumb(dds) as BitmapSource;
            }
            else
            {
                using var stream = new MemoryStream(bytes, writable: false);
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.DecodePixelWidth = 96;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
                image = bitmap;
            }
            if (image == null) return null;
            token.ThrowIfCancellationRequested();

            // Copy only the final pixels. A TransformedBitmap would retain the full DDS.
            if (image.PixelWidth > 96 || image.PixelHeight > 96)
            {
                double scale = 96d / Math.Max(image.PixelWidth, image.PixelHeight);
                image = new TransformedBitmap(image, new ScaleTransform(scale, scale));
            }
            if (image.Format != PixelFormats.Pbgra32)
                image = new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0);
            int stride = image.PixelWidth * 4;
            var pixels = new byte[stride * image.PixelHeight];
            image.CopyPixels(pixels, stride, 0);
            var result = BitmapSource.Create(image.PixelWidth, image.PixelHeight, 96, 96,
                PixelFormats.Pbgra32, null, pixels, stride);
            result.Freeze();

            lock (_entries)
            {
                token.ThrowIfCancellationRequested();
                if (_entries.Remove(key, out var old)) _order.Remove(old.Node);
                _entries[key] = new Entry(size, stamp, result, _order.AddFirst(key));
                if (_entries.Count > Capacity)
                {
                    _entries.Remove(_order.Last!.Value);
                    _order.RemoveLast();
                }
            }
            return result;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return null; } // Let the browser use its normal fallback.
    }
}
