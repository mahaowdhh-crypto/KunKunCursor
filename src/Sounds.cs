using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Media;
using System.Windows.Media;

namespace Dunk
{
    internal sealed class Voice : IDisposable
    {
        public readonly string Id;
        public string Label { get; private set; }
        readonly Stream data;
        readonly SoundPlayer player;
        readonly Action<string> failed;
        MediaPlayer filePlayer;
        public override string ToString() { return Label; }

        internal Voice(string id, string label, Stream wav)
        {
            Id = id;
            Label = label;
            if (wav == null) return;
            data = wav;
            player = new SoundPlayer(wav);
            player.Load();
        }

        internal Voice(string path, Action<string> failed)
        {
            Id = path;
            Label = Path.GetFileNameWithoutExtension(path);
            this.failed = failed;
        }

        void OpenFile()
        {
            filePlayer = new MediaPlayer { Volume = 0.65 };
            filePlayer.MediaFailed += delegate(object sender, ExceptionEventArgs e) {
                if (sender != filePlayer) return;
                CloseFile();
                failed("无法播放“" + Label + "”，请换一个本地 MP3 或 WAV 文件。");
            };
            filePlayer.Open(new Uri(Id,UriKind.Absolute));
        }

        void CloseFile()
        {
            var previous = filePlayer;
            filePlayer = null;
            if (previous != null) previous.Close();
        }

        internal void Play()
        {
            if (player != null) player.Play();
            else if (failed != null)
            {
                if (filePlayer == null) OpenFile();
                else filePlayer.Position = TimeSpan.Zero;
                filePlayer.Play();
            }
        }
        internal void Stop()
        {
            if (player != null) player.Stop();
            CloseFile();
        }
        public void Dispose()
        {
            if (player != null) player.Dispose();
            if (data != null) data.Dispose();
            CloseFile();
        }
    }

    internal sealed class Sounds : IDisposable
    {
        internal readonly ObservableCollection<Voice> Options = new ObservableCollection<Voice>();
        internal readonly Voice Import = new Voice("import","＋ 选择本地音频…",null);
        static readonly string[] Formats = {".mp3", ".wav", ".m4a", ".aac", ".mp4"};
        readonly string settings;
        readonly Action<string> failed;
        readonly bool silentTest;
        Voice active;
        public Voice Left { get; private set; }
        public Voice Right { get; private set; }
        public bool Enabled { get; private set; }
        internal string Playing { get { return active == null ? null : active.Id; } }

        internal Sounds(bool testing, Action<string> onFailure, string testSettings = null)
        {
            silentTest = testing;
            failed = onFailure;
            settings = testing ? testSettings : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DunkCursor","sounds.txt");
            Options.Add(new Voice("cluck","鸡叫声",Resources.Open("cluck.wav")));
            Options.Add(new Voice("ask","你干嘛",Resources.Open("ask.wav")));
            Options.Add(new Voice("reverse","你干嘛（倒放）",Resources.Open("reverse.wav")));
            Options.Add(new Voice("wow","哇真的是你呀",Resources.Open("wow.wav")));
            var song = typeof(Sounds).Assembly.GetManifestResourceStream("song.wav");
            if (song != null) Options.Add(new Voice("song","鸡你太美",song));
            Options.Add(new Voice("off","静音",null));
            Options.Add(Import);
            Left = Options[0]; Right = Options[1]; Enabled = true;
            if (settings == null || !File.Exists(settings)) return;
            try
            {
                string[] prefs = File.ReadAllLines(settings);
                if (prefs.Length != 3) return;
                Left = Resolve(prefs[0]) ?? Left;
                Right = Resolve(prefs[1]) ?? Right;
                Enabled = prefs[2] != "0";
            }
            catch (IOException) {}
            catch (UnauthorizedAccessException) {}
        }
        // A file supplied beside the executable can be added without recompiling.
        internal void DiscoverSong(string directory)
        {
            foreach (Voice item in Options)
                if (item.Id == "song" || item.Label == "鸡你太美") return;
            foreach (string ext in Formats)
            {
                string path = Path.Combine(directory,"鸡你太美" + ext);
                if (File.Exists(path) && Resolve(path) != null) return;
            }
        }
        internal Voice Resolve(string id)
        {
            foreach (Voice item in Options)
                if (item != Import && string.Equals(item.Id,id,StringComparison.OrdinalIgnoreCase)) return item;
            if (id.Length < 4 || id[1] != ':' || !File.Exists(id)) return null;
            string ext = Path.GetExtension(id).ToLowerInvariant();
            if (Array.IndexOf(Formats,ext)<0) return null;
            var clip = new Voice(Path.GetFullPath(id),failed);
            Options.Insert(Options.Count-1,clip);
            return clip;
        }
        internal void Select(bool right, Voice voice)
        {
            if (voice == null || voice == Import || !Options.Contains(voice)) return;
            Stop();
            if (right) Right = voice;
            else Left = voice;
            Save();
        }
        internal void SetEnabled(bool enabled)
        {
            Enabled = enabled;
            if (!enabled) Stop();
            Save();
        }
        internal void Play(bool right)
        {
            var sound = right ? Right : Left;
            if (!Enabled || sound.Id == "off") return;
            if (active != sound) Stop();
            active = sound;
            if (silentTest) return;
            try { active.Play(); }
            catch (Exception) { active = null; failed("声音播放失败，请检查音频设备或换一段音效。"); }
        }
        internal void Stop()
        {
            if (!silentTest && active != null) active.Stop();
            active = null;
        }
        void Save()
        {
            if (settings == null) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(settings));
                File.WriteAllLines(settings, new string[] {Left.Id,Right.Id,Enabled ? "1":"0"});
            }
            catch (IOException) { failed("声音选择仅本次有效，设置文件无法写入。"); }
            catch (UnauthorizedAccessException) { failed("声音选择仅本次有效，没有写入设置的权限。"); }
        }
        public void Dispose()
        {
            Stop();
            foreach (var voice in Options) voice.Dispose();
        }
    }
}
