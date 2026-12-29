using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Dunk
{
    internal sealed class Panel : IDisposable
    {
        internal readonly Window View;
        internal readonly Animation Art = new Animation();
        internal readonly Sounds Voices;
        readonly Stride previewStride = new Stride();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render);
        readonly Forms.NotifyIcon tray;
        readonly Forms.ContextMenuStrip menu;
        readonly Forms.ToolStripMenuItem toggle, audio;
        readonly Image picture;
        readonly CheckBox sound;
        readonly RadioButton small, large;
        Desktop desktop;
        bool disposed, changing, preview;

        internal T Find<T>(string name) where T : class { return (T)View.FindName(name); }

        internal Panel(bool testing)
        {
            using (var data = Resources.Open("Main.xaml"))
                View = (Window)XamlReader.Load(data);
            View.Icon = Find<Image>("Logo").Source = Resources.Image("ball.png");
            picture = Find<Image>("Character");
            sound = Find<CheckBox>("Sound");
            Voices = new Sounds(testing, ShowSoundError);
            sound.IsChecked = Voices.Enabled;
            ConnectSound(false);
            ConnectSound(true);
            small = Find<RadioButton>("Small");
            large = Find<RadioButton>("Large");
            menu = new Forms.ContextMenuStrip();
            menu.Items.Add("打开坤坤鼠标", null, delegate { Restore(); });
            toggle = new Forms.ToolStripMenuItem("启用桌面光标", null, delegate { Toggle(); });
            audio = new Forms.ToolStripMenuItem("点击音效", null, delegate { sound.IsChecked = sound.IsChecked != true; });
            audio.Checked = Voices.Enabled;
            menu.Items.Add(toggle);
            menu.Items.Add(audio);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("退出并恢复指针", null, delegate { View.Close(); });
            if (!testing)
            {
                tray = new Forms.NotifyIcon();
                tray.ContextMenuStrip = menu;
                tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath);
                tray.Text = "坤坤鼠标 · 未启用";
                tray.MouseClick += delegate(object sender, Forms.MouseEventArgs e) {
                    if (e.Button == Forms.MouseButtons.Left) Restore();
                };
                tray.Visible = true;
                FitScreen();
            }
            Find<Grid>("DragArea").MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) {
                if (e.LeftButton == MouseButtonState.Pressed) View.DragMove();
            };
            Find<Button>("Exit").Click += delegate { View.Close(); };
            Find<Button>("Minimize").Click += delegate { View.Hide(); };
            View.StateChanged += delegate { if (View.WindowState == WindowState.Minimized) View.Hide(); };
            View.Closing += delegate { Stop(); };
            View.Closed += delegate { Dispose(); };
            var court = Find<Button>("Try");
            court.ClickMode = ClickMode.Press;
            court.Click += delegate { Press(false,true); };
            court.PreviewMouseRightButtonDown += delegate { Press(true,true); };
            court.MouseLeave += delegate { previewStride.Reset(); };
            court.MouseMove += delegate(object sender, MouseEventArgs e) {
                if (!Art.BuiltIn) return;
                Point p = e.GetPosition(court);
                previewStride.Track((int)Math.Round(p.X),(int)Math.Round(p.Y));
                if (!timer.IsEnabled || timer.Interval.TotalMilliseconds > 15) Refresh();
            };
            Find<Button>("Reset").Click += delegate { Change(null,null); };
            Find<Button>("Import").Click += delegate { Import(); };
            Find<Button>("Switch").Click += delegate { Toggle(); };
            sound.Checked += SetSound;
            sound.Unchecked += SetSound;
            small.Checked += SetSize;
            Find<RadioButton>("Medium").Checked += SetSize;
            large.Checked += SetSize;
            timer.Tick += delegate { Refresh(); };
            Change(null,null);
        }

        void ShowSoundError(string message)
        {
            if (disposed) return;
            Find<TextBlock>("Hint").Text = message;
        }

        void ConnectSound(bool right)
        {
            var box = Find<ComboBox>(right ? "RightSound" : "LeftSound");
            var trial = Find<Button>(right ? "ListenRight" : "ListenLeft");
            box.ItemsSource = Voices.Options;
            box.SelectedItem = right ? Voices.Right : Voices.Left;
            box.DropDownOpened += delegate { Voices.DiscoverSong(AppDomain.CurrentDomain.BaseDirectory); };
            bool selecting = false;
            box.SelectionChanged += delegate {
                if (selecting) return;
                var voice = box.SelectedItem as Voice;
                if (voice == null) return;
                selecting = true;
                try
                {
                    if (voice == Voices.Import)
                    {
                        box.IsDropDownOpen = false;
                        var picker = new Microsoft.Win32.OpenFileDialog {
                            Title = right ? "选择右键音效" : "选择左键音效",
                            Filter = "本地音频或视频声音|*.wav;*.mp3;*.m4a;*.aac;*.mp4",CheckFileExists=true
                        };
                        voice = picker.ShowDialog(View)==true ? Voices.Resolve(picker.FileName) : null;
                    }
                    if (voice != null)
                    {
                        Find<TextBlock>("Hint").Text = "最小化到托盘后继续运行，关闭窗口即可恢复原指针";
                        Voices.Select(right,voice);
                    }
                }
                catch (Exception) { ShowSoundError("无法读取音频，请选择可播放的本地文件。"); }
                finally
                {
                    box.SelectedItem = right ? Voices.Right : Voices.Left;
                    selecting = false;
                }
            };
            trial.Click += delegate {
                if (!Voices.Enabled) { ShowSoundError("点击音效已关闭，打开开关即可试听"); return; }
                if ((right ? Voices.Right : Voices.Left).Id == "off")
                {
                    ShowSoundError(right ? "右键已设为静音" : "左键已设为静音");
                    return;
                }
                Press(right,true);
            };
        }

        void FitScreen()
        {
            var work = SystemParameters.WorkArea;
            double factor = Math.Min(1,Math.Min((work.Width-12)/View.Width,(work.Height-12)/View.Height));
            if (factor > 0 && factor < 1)
            {
                ((FrameworkElement)View.Content).LayoutTransform = new ScaleTransform(factor,factor);
                View.Width *= factor;
                View.Height *= factor;
            }
        }

        internal void Restore()
        {
            if (disposed) return;
            View.Show();
            View.WindowState = WindowState.Normal;
            View.Activate();
        }

        int Side { get { return small.IsChecked == true ? 42 : large.IsChecked == true ? 82 : 60; } }

        void SetSize(object sender, RoutedEventArgs e)
        {
            if (desktop != null) desktop.Size = Side;
            int w = Side == 42 ? 152 : Side == 60 ? 216 : 252;
            picture.Width = picture.Height = w;
            Canvas.SetLeft(picture, (350-w)*.5);
            Canvas.SetTop(picture, 311 - w*.95);
            PositionTip();
            Find<System.Windows.Shapes.Ellipse>("Shadow").Width = w*1.03;
            Canvas.SetLeft(Find<UIElement>("Shadow"),(350-w*1.03)*.5);
            Refresh();
        }

        void PositionTip()
        {
            var tip = Find<UIElement>("PreviewTip");
            var at = Desktop.Anchor((int)picture.Width,Art.BuiltIn);
            Canvas.SetLeft(tip, Canvas.GetLeft(picture)+at.X);
            Canvas.SetTop(tip, Canvas.GetTop(picture)+at.Y);
        }

        void SetSound(object sender, RoutedEventArgs e)
        {
            bool on = sound.IsChecked == true;
            audio.Checked = on;
            Voices.SetEnabled(on);
            Find<TextBlock>("Hint").Text = "最小化到托盘后继续运行，关闭窗口即可恢复原指针";
            if (!Art.BuiltIn && Art.Duration == 0)
                Find<TextBlock>("TryLabel").Text = on ? "点击试听" : "静态预览";
        }

        void Import()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog {
                Title="选择光标图片或动画", Filter="图片或动图|*.png;*.gif;*.jpg;*.jpeg", CheckFileExists=true
            };
            if (dialog.ShowDialog(View) != true) return;
            try { Change(CustomArt.Load(dialog.FileName),Path.GetFileName(dialog.FileName)); }
            catch (InvalidDataException e) { MessageBox.Show(View,e.Message,"无法换图",MessageBoxButton.OK,MessageBoxImage.Information); }
        }

        internal void Change(CustomArt art, string name)
        {
            Art.Change(art);
            PositionTip();
            previewStride.Reset();
            Find<TextBlock>("ArtName").Text = name ?? "中分小坤";
            Find<TextBlock>("ArtNote").Text = art == null ? "跑步和拍球动画" : art.Count == 1 ? "静态图片" : "点击播放一次";
            Find<TextBlock>("TryLabel").Text = art == null ? "移动试跑 · 左键拍球 · 右键试听" : art.Count == 1 ? (Voices.Enabled ? "点击试听" : "静态预览") : "点击预览";
            Find<Button>("Reset").Visibility = art == null ? Visibility.Collapsed : Visibility.Visible;
            picture.Source = Find<Image>("Thumb").Source = Art.Preview(Art.At(-1));
            preview = false;
            Refresh();
        }

        internal void Press(bool right, bool inPanel)
        {
            Voices.Play(right);
            if (right) return;
            preview = inPanel;
            Art.Start();
            Refresh();
        }

        void Refresh()
        {
            if (disposed) return;
            if (desktop != null) desktop.Refresh();
            if (preview && Art.Playing)
                picture.Source = Art.Preview(Art.Frame);
            else if (previewStride.Moving && Art.BuiltIn)
                picture.Source = Art.Preview(Art.RunAt(previewStride.Frame,previewStride.FacingLeft));
            else if (preview || picture.Source != Find<Image>("Thumb").Source)
            {
                picture.Source = Find<Image>("Thumb").Source;
                preview = false;
            }
            bool busy = Art.Playing || previewStride.Moving || (desktop != null && desktop.Running);
            if (busy || desktop != null)
            {
                var interval = TimeSpan.FromMilliseconds(busy ? 15 : 90);
                if (timer.Interval != interval) timer.Interval = interval;
                if (!timer.IsEnabled) timer.Start();
            }
            else timer.Stop();
        }

        internal void Toggle()
        {
            if (disposed || changing) return;
            changing = true;
            try
            {
                if (desktop != null) Stop();
                else
                {
                    var source = HwndSource.FromHwnd(new WindowInteropHelper(View).Handle);
                    desktop = new Desktop(source, Art, delegate(bool right) { Press(right,false); }, HandleFailure) { Size = Side };
                    desktop.Enable();
                }
            }
            catch (Exception e) { HandleFailure(e); }
            finally { changing = false; }
            UpdateState(desktop != null);
            Refresh();
        }

        internal void UpdateState(bool on)
        {
            Find<Border>("StateBg").Background = Brush(on ? "#DEF4E6" : "#F1EFEB");
            Find<System.Windows.Shapes.Ellipse>("StateDot").Fill = Brush(on ? "#288354" : "#968E88");
            Find<TextBlock>("StateText").Foreground = Brush(on ? "#19613F" : "#706C67");
            string state = on ? "已启用" : "未启用";
            Find<TextBlock>("StateText").Text = state;
            toggle.Text = Find<TextBlock>("SwitchText").Text = on ? "停用并恢复指针" : "启用桌面光标";
            Find<Button>("Switch").Background = Brush(on ? "#FDE7D9" : "#252023");
            Find<Button>("Switch").Foreground = Brush(on ? "#9C3B18" : "#FFFFFF");
            Find<System.Windows.Shapes.Path>("Power").Stroke = Brush(on ? "#BA4B1B" : "#FFAA50");
            if (tray != null) tray.Text = "坤坤鼠标 · " + state;
        }

        static Brush Brush(string hex) { return (Brush)new BrushConverter().ConvertFromString(hex); }

        void HandleFailure(Exception e)
        {
            Stop();
            if (disposed) return;
            UpdateState(false);
            Restore();
            MessageBox.Show(View,e.Message,"桌面光标已停用",MessageBoxButton.OK,MessageBoxImage.Warning);
        }

        void Stop()
        {
            timer.Stop();
            Voices.Stop();
            var previous = desktop;
            desktop = null;
            if (previous != null)
            {
                try { previous.Dispose(); }
                catch (Exception e) { MessageBox.Show(e.Message,"恢复指针",MessageBoxButton.OK,MessageBoxImage.Warning); }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Stop();
            if (tray != null)
            {
                tray.Visible = false;
                var icon = tray.Icon;
                tray.Dispose();
                if (icon != null) icon.Dispose();
            }
            menu.Dispose();
            Voices.Dispose();
            Art.Dispose();
        }
    }

    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length == 3 && args[0] == "--pointer")
            {
                int pid; Guid key;
                if (!int.TryParse(args[1],out pid) || !Guid.TryParseExact(args[2],"N",out key)) return 7;
                try { return Pointer.Guard(pid,key); }
                catch { return 8; }
            }

            bool first;
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\DunkPanel.v1", out first))
            {
                if (!first) { signal.Set(); return 0; }
                try
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                    using (var panel = new Panel(false))
                    {
                        var receiver = ThreadPool.RegisterWaitForSingleObject(signal,delegate {
                            app.Dispatcher.BeginInvoke(new Action(panel.Restore));
                        },null,Timeout.Infinite,false);
                        app.SessionEnding += delegate { panel.Dispose(); };
                        try { return app.Run(panel.View); }
                        finally { receiver.Unregister(null); }
                    }
                }
                catch (Exception e)
                {
                    MessageBox.Show(e.GetBaseException().Message,"坤坤鼠标",MessageBoxButton.OK,MessageBoxImage.Error);
                    return 1;
                }
            }
        }
    }
}
