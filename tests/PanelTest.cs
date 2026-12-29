using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using Dunk;

internal static class PanelTest
{
    static void Check(bool ok,string label)
    {
        if (!ok) throw new Exception(label);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Info { public int icon,x,y; public IntPtr mask,color; }
    [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr h, out Info info);
    [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc,int x,int y,IntPtr cursor,int width,int height,int frame,IntPtr brush,int flags);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr handle);

    static void Snapshot(Window view,string name)
    {
        var tree = (FrameworkElement)view.Content;
        tree.Measure(new Size(view.Width,view.Height));
        tree.Arrange(new Rect(0,0,view.Width,view.Height));
        tree.UpdateLayout();
        var bmp = new RenderTargetBitmap((int)view.Width,(int)view.Height,96,96,PixelFormats.Pbgra32);
        bmp.Render(tree);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using (var stream = File.Create("build/" + name + ".png")) png.Save(stream);
    }

    [STAThread]
    static int Main()
    {
        try
        {
            new Application();
            using (var panel = new Dunk.Panel(true))
            {
                var art = panel.Art;
                Check(art.BuiltIn && art.Duration == 384 && panel.Voices.Enabled && !art.Playing,"default animation");
                Check(panel.Find<TextBlock>("StateText").Text=="未启用","unexpected startup state");
                Snapshot(panel.View,"panel");
                Directory.CreateDirectory("build/preview");
                Directory.CreateDirectory("build/stride");
                Directory.CreateDirectory("build/stride-left");
                var stride = new Stride();
                stride.Track(100,80);
                stride.Track(80,80);
                Check(stride.FacingLeft && stride.Moving,"first move left");
                stride.Track(81,75);
                Check(stride.FacingLeft,"ignore one px of jitter");
                stride.Track(82,75);
                Check(!stride.FacingLeft,"slow reversal");
                stride.Track(72,75);
                stride.Track(72,30);
                Check(stride.FacingLeft,"vertical movement");
                for (int f=0;f<24;f++)
                {
                    panel.Find<Image>("Character").Source = art.Preview(art.RunAt(f));
                    Snapshot(panel.View,"stride/"+f.ToString("D2"));
                    var mirrored = art.RunAt(f,true);
                    var original = art.RunAt(f,false);
                    Check(mirrored != original && mirrored == art.RunAt(f+24,true),"directional frame cache");
                    for (int y=0; y<192; y+=5)
                        for (int x=0; x<192; x+=5)
                            Check(mirrored.GetPixel(191-x,y) == original.GetPixel(x,y),"running frame orientation");
                    panel.Find<Image>("Character").Source = art.Preview(mirrored);
                    Snapshot(panel.View,"stride-left/"+f.ToString("D2"));
                }
                for (int f=0;f<25;f++)
                {
                    panel.Find<Image>("Character").Source = art.Preview(art.At(f*16));
                    Snapshot(panel.View,"preview/"+f.ToString("D2"));
                }
                var left = panel.Find<ComboBox>("LeftSound");
                var right = panel.Find<ComboBox>("RightSound");
                Check(panel.Voices.Left.Id=="cluck" && panel.Voices.Right.Id=="ask","defaults");
                left.SelectedItem = panel.Voices.Resolve("reverse");
                right.SelectedItem = panel.Voices.Resolve("wow");
                panel.Find<Button>("ListenLeft").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(panel.Voices.Playing=="reverse","left preview");
                panel.Find<Button>("ListenRight").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(panel.Voices.Playing=="wow" && panel.Voices.Left.Id=="reverse","right preview");
                panel.Find<RadioButton>("Large").IsChecked = true;
                panel.Find<CheckBox>("Sound").IsChecked = false;
                Check(!panel.Voices.Enabled && panel.Voices.Playing==null && panel.Find<Image>("Character").Width == 252,"switch & size");
                panel.Find<Button>("Try").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(art.Playing,"preview click");
                stride.Track(35,30);
                Check(art.ForMotion(stride) != art.RunAt(stride.Frame,true),"dribble takes precedence");
                Check(art.At(160) != art.At(0) && art.At(384) == art.At(-1),"bounce & return");
                panel.Find<Image>("Character").Source = art.Preview(art.At(160));
                panel.UpdateState(true);
                Snapshot(panel.View,"active");
                panel.Find<RadioButton>("Small").IsChecked = true;
                panel.Change(CustomArt.Load("assets/ball.png"),"一张很长的自定义光标示例图片.png");
                Check(!art.BuiltIn && art.Duration==0,"import");
                stride.Track(15,30);
                Check(art.ForMotion(stride)==art.At(0),"custom artwork stays unchanged");
                Snapshot(panel.View,"custom");
                panel.Find<Button>("Reset").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(art.BuiltIn && panel.Find<Button>("Reset").Visibility==Visibility.Collapsed,"reset");
                var cursor = Dunk.Pointer.MakeTip();
                try
                {
                    Info info;
                    Check(GetIconInfo(cursor,out info),"cursor");
                    DeleteObject(info.mask); DeleteObject(info.color);
                    Check(info.icon==0 && info.x==0 && info.y==0,"cursor hotspot");
                    using (var icon = new System.Drawing.Bitmap(100,100))
                    using (var g = System.Drawing.Graphics.FromImage(icon))
                    {
                        g.Clear(System.Drawing.Color.SkyBlue);
                        IntPtr dc = g.GetHdc();
                        try { Check(DrawIconEx(dc,70,75,cursor,32,32,0,IntPtr.Zero,3),"cursor render"); }
                        finally { g.ReleaseHdc(dc); }
                        Check(icon.GetPixel(74,79).R < 90 && icon.GetPixel(90,95).ToArgb() ==
                            System.Drawing.Color.SkyBlue.ToArgb(),"tip alpha");
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        var origin = Desktop.Anchor(60,true);
                        g.DrawImage(art.At(160),70-origin.X,75-origin.Y,60,60);
                        icon.Save("build/cursor.png",System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                finally { Dunk.Pointer.DestroyCursor(cursor); }
                panel.View.Close();
            }
            var prefs = Path.GetFullPath("build/test-sounds-" + Guid.NewGuid().ToString("N") + ".txt");
            var localFolder = Directory.CreateDirectory(prefs+".d").FullName;
            var sample = Path.Combine(localFolder,"鸡你太美.wav");
            try
            {
                Action<string> fail = delegate(string error) { throw new Exception(error); };
                using (var sounds = new Sounds(true,fail,prefs))
                {
                    sounds.Select(true,sounds.Resolve("off"));
                    sounds.Play(true);
                    Check(sounds.Playing==null,"per-button mute");
                    sounds.Select(false,sounds.Resolve("wow"));
                    sounds.Play(false);
                    Check(sounds.Playing=="wow","left still enabled");
                    sounds.SetEnabled(false);
                }
                using (var sounds = new Sounds(true,fail,prefs))
                {
                    Check(!sounds.Enabled && sounds.Left.Id=="wow" && sounds.Right.Id=="off","saved settings");
                    var local = sounds.Resolve(Path.GetFullPath("assets/ask.wav"));
                    Check(local != null && local.Label=="ask","local audio selection");
                    if (sounds.Resolve("song")==null)
                    {
                        // Filename-discovery fixture only. This test never plays audio.
                        int count = sounds.Options.Count;
                        sounds.DiscoverSong(localFolder);
                        Check(sounds.Options.Count == count,"no nonexistent items");
                        File.Copy("assets/cluck.wav",sample);
                        sounds.DiscoverSong(localFolder);
                        sounds.DiscoverSong(localFolder);
                        Check(sounds.Options.Count == count+1 && sounds.Resolve(sample).Label=="鸡你太美","new local file detection");
                    }
                }
            }
            finally { File.Delete(prefs); File.Delete(sample); Directory.Delete(localFolder); }
            Console.WriteLine("Panel, animation and native pointer OK");
            return 0;
        }
        catch(Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
