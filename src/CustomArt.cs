using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace Dunk
{
    // Owns every cached frame. Consumers borrow bitmaps, including the idle frame.
    internal sealed class CustomArt : IDisposable
    {
        private const int Side = 192;
        private const int FrameLimit = 150;
        private readonly Bitmap[] frames;
        private readonly int[] ends;
        private bool disposed;

        private CustomArt(int count)
        {
            frames = new Bitmap[count];
            ends = new int[count];
        }

        public int Count { get { return frames.Length; } }
        public int DurationMs { get { return ends[Count - 1]; } }

        public Bitmap FrameAt(int elapsedMs)
        {
            if (disposed) throw new ObjectDisposedException("CustomArt");
            if (elapsedMs < 0 || elapsedMs >= DurationMs) return frames[0];
            int i = Array.BinarySearch(ends, elapsedMs + 1);
            return frames[i >= 0 ? i : ~i];
        }

        public static CustomArt Load(string path)
        {
            try
            {
                using (FileStream stream = File.OpenRead(path))
                {
                    if (stream.Length > 16 * 1024 * 1024)
                        throw new InvalidDataException("请选择不超过 16 MB 的图片。");
                    // Do not pass unrelated formats such as metafiles to GDI+.
                    byte[] header = new byte[8];
                    if (stream.Read(header, 0, header.Length) != header.Length ||
                        !(header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF ||
                          header[0] == 0x89 && header[1] == 'P' && header[2] == 'N' && header[3] == 'G' ||
                          header[0] == 'G' && header[1] == 'I' && header[2] == 'F' && header[3] == '8'))
                        throw new InvalidDataException("请选择 PNG、JPEG 或 GIF 图片。");
                    stream.Position = 0;
                    // Defer rasterization until dimensions and frame count have been checked.
                    using (Image source = Image.FromStream(stream, false, false))
                        return Decode(source);
                }
            }
            catch (InvalidDataException) { throw; }
            catch (IOException e) { throw new InvalidDataException("无法读取图片，请检查文件是否存在或被占用。", e); }
            catch (UnauthorizedAccessException e) { throw new InvalidDataException("没有读取这张图片的权限。", e); }
            catch (ArgumentException e) { throw new InvalidDataException("图片格式无效或文件已损坏。", e); }
            catch (ExternalException e) { throw new InvalidDataException("无法解码图片，请尝试重新导出。", e); }
            catch (OutOfMemoryException e) { throw new InvalidDataException("图片过大或文件已损坏。", e); }
        }

        private static CustomArt Decode(Image source)
        {
            int width = source.Width, height = source.Height;
            if (width <= 0 || height <= 0 || width > 4096 || height > 4096)
                throw new InvalidDataException("图片宽高均需在 1 至 4096 像素之间。");
            int count = source.RawFormat.Guid == ImageFormat.Gif.Guid
                ? source.GetFrameCount(FrameDimension.Time) : 1;
            if (count < 1 || count > FrameLimit)
                throw new InvalidDataException("请选择不超过 150 帧的动图。");
            if ((long)width * height * count > 48L * 1024 * 1024)
                throw new InvalidDataException("动图总像素过多，请降低分辨率或减少帧数。");

            CustomArt art = new CustomArt(count);
            try
            {
                if (count > 1) art.ReadTiming(source);
                double scale = (double)Side / Math.Max(width, height);
                int w = Math.Max(1, (int)Math.Round(width * scale));
                int h = Math.Max(1, (int)Math.Round(height * scale));
                Rectangle target = new Rectangle((Side - w) / 2, (Side - h) / 2, w, h);
                using (ImageAttributes attributes = new ImageAttributes())
                {
                    attributes.SetWrapMode(WrapMode.TileFlipXY);
                    for (int i = 0; i < count; i++)
                    {
                        if (count > 1) source.SelectActiveFrame(FrameDimension.Time, i);
                        art.frames[i] = new Bitmap(Side, Side, PixelFormat.Format32bppPArgb);
                        using (Graphics g = Graphics.FromImage(art.frames[i]))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.DrawImage(source, target, 0, 0, width, height, GraphicsUnit.Pixel, attributes);
                        }
                    }
                }
                return art;
            }
            catch
            {
                art.Dispose();
                throw;
            }
        }

        private void ReadTiming(Image source)
        {
            const int frameDelay = 0x5100;
            byte[] data = Array.IndexOf(source.PropertyIdList, frameDelay) >= 0
                ? source.GetPropertyItem(frameDelay).Value : new byte[0];
            long total = 0;
            for (int i = 0; i < Count; i++)
            {
                uint ticks = data.Length >= 4 * (i + 1) ? BitConverter.ToUInt32(data, i * 4) : 0;
                total += ticks == 0 ? 100L : 10L * ticks;
                if (total > 30000) throw new InvalidDataException("请选择时长不超过 30 秒的动图。");
                ends[i] = (int)total;
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (Bitmap frame in frames)
                if (frame != null) frame.Dispose();
        }
    }
}
