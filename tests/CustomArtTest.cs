using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using Dunk;

internal static class CustomArtTest
{
    private static void Check(bool valid, string label)
    {
        if (!valid) throw new Exception(label);
    }

    private static void Reject(string path, string label)
    {
        try
        {
            using (CustomArt art = CustomArt.Load(path))
                throw new Exception("Unexpected success: " + label);
        }
        catch (InvalidDataException e)
        {
            Check(e.Message.Contains(label), e.Message);
        }
    }

    // Synthetic 1x1 GIF with alternating red and blue frames and per-frame delays.
    private static void MakeGif(string path, params ushort[] delays)
    {
        using (BinaryWriter data = new BinaryWriter(File.Create(path)))
        {
            data.Write(new byte[] {
                71, 73, 70, 56, 57, 97, 1, 0, 1, 0, 0x80, 0, 0, 255, 0, 0, 0, 0, 255
            });
            for (int i = 0; i < delays.Length; i++)
            {
                data.Write(new byte[] { 0x21, 0xF9, 4, 4 });
                data.Write(delays[i]);
                data.Write(new byte[] {
                    0, 0, 0x2C, 0, 0, 0, 0, 1, 0, 1, 0, 0, 2, 2,
                    (byte)(i % 2 == 0 ? 0x44 : 0x4C), 1, 0
                });
            }
            data.Write((byte)0x3B);
        }
    }

    private static void TestStill(string file, ImageFormat format)
    {
        using (Bitmap b = new Bitmap(80, 40))
        {
            using (Graphics g = Graphics.FromImage(b)) g.Clear(Color.Lime);
            if (format == ImageFormat.Png)
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                    g.FillRectangle(Brushes.Transparent, 0, 0, 15, 15);
                }
            b.Save(file, format);
        }
        using (CustomArt art = CustomArt.Load(file))
        {
            File.Delete(file);
            Check(art.Count == 1 && art.DurationMs == 0, "still");
            Bitmap frame = art.FrameAt(-1);
            Check(frame == art.FrameAt(int.MaxValue) && frame.Size == new Size(192, 192), "still cache");
            Check(frame.GetPixel(96, 96).G >= 250, "color");
            Check(frame.GetPixel(96, 47).A == 0 && frame.GetPixel(96, 48).A > 250 &&
                  frame.GetPixel(96, 143).A > 250 && frame.GetPixel(96, 144).A == 0, "aspect ratio");
            if (format == ImageFormat.Png) Check(frame.GetPixel(10, 60).A == 0, "alpha");
        }
    }

    private static void TestClip(string file)
    {
        MakeGif(file, 7, 12);
        CustomArt clip;
        using (clip = CustomArt.Load(file))
        {
            File.Delete(file);
            Check(clip.Count == 2 && clip.DurationMs == 190, "timing");
            Bitmap first = clip.FrameAt(-1), second = clip.FrameAt(70);
            Check(first.GetPixel(96, 96).R == 255 && second.GetPixel(96, 96).B == 255, "GIF pixels");
            Check(clip.FrameAt(0) == first && clip.FrameAt(69) == first &&
                  clip.FrameAt(189) == second && clip.FrameAt(190) == first, "GIF boundaries");
        }
        clip.Dispose();
        try { clip.FrameAt(0); throw new Exception("Use after dispose"); }
        catch (ObjectDisposedException) { }
    }

    private static void Main()
    {
        string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "DunkArt-" + Guid.NewGuid().ToString("N"))).FullName;
        string file = Path.Combine(root, "测试素材");
        try
        {
            TestStill(file, ImageFormat.Png);
            TestStill(file, ImageFormat.Jpeg);
            TestStill(file, ImageFormat.Gif);
            TestClip(file);
            MakeGif(file, 0, 5, 8);
            using (CustomArt clip = CustomArt.Load(file))
                Check(clip.Count == 3 && clip.DurationMs == 230 &&
                      clip.FrameAt(99) != clip.FrameAt(100), "zero delay fallback");
            MakeGif(file, 2000, 1001);
            Reject(file, "30 秒");
            ushort[] many = new ushort[151];
            for (int i = 0; i < many.Length; i++) many[i] = 5;
            MakeGif(file, many);
            Reject(file, "150 帧");
            using (Bitmap b = new Bitmap(4097, 2)) b.Save(file, ImageFormat.Png);
            Reject(file, "4096");
            File.WriteAllText(file, "not an image");
            Reject(file, "PNG");
            using (FileStream f = File.Create(file)) f.SetLength(16 * 1024 * 1024 + 1);
            Reject(file, "16 MB");
            File.Delete(file);
            Reject(file, "无法读取");
            Console.WriteLine("CustomArt OK");
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e.Message);
            Console.Error.WriteLine(e.StackTrace);
            Environment.ExitCode = 1;
        }
        finally
        {
            File.Delete(file);
            Directory.Delete(root);
        }
    }
}
