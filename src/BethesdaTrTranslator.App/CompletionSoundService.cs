using System;
using System.IO;
using System.Windows.Media;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Plays a per-game "quest complete" sound when a patch/mod translation finishes.
    /// Uses its own MediaPlayer (independent of the music player). Copyrighted game audio is NOT
    /// bundled: the user drops MP3 files into the Sounds folder (e.g. Skyrim.mp3). Missing files are skipped silently.
    /// </summary>
    internal sealed class CompletionSoundService : IDisposable
    {
        private readonly string _userRoot;
        private readonly string _baseRoot;
        private MediaPlayer? _player;
        private bool _disposed;

        public bool Enabled { get; set; } = true;
        public string SoundsFolder => _userRoot;

        public CompletionSoundService(string appDataRoot, string baseDirectory)
        {
            _userRoot = Path.Combine(appDataRoot, "Sounds");
            _baseRoot = Path.Combine(baseDirectory, "Sounds");
            try { Directory.CreateDirectory(_userRoot); } catch { }
        }

        public static string FileKey(AppVisualMode mode) => mode switch
        {
            AppVisualMode.Skyrim => "Skyrim",
            AppVisualMode.OblivionClassic => "OblivionClassic",
            AppVisualMode.OblivionRemastered => "OblivionRemastered",
            AppVisualMode.Fallout4 => "Fallout4",
            AppVisualMode.Fallout3 => "Fallout3",
            AppVisualMode.FalloutNV => "FalloutNV",
            AppVisualMode.Fallout76 => "Fallout76",
            _ => "Bethesda"
        };

        public bool HasSound(AppVisualMode mode) => File.Exists(Path.Combine(_userRoot, FileKey(mode) + ".mp3"));

        public void Import(AppVisualMode mode, string sourcePath)
        {
            Directory.CreateDirectory(_userRoot);
            File.Copy(sourcePath, Path.Combine(_userRoot, FileKey(mode) + ".mp3"), overwrite: true);
        }

        public void Play(AppVisualMode mode)
        {
            if (_disposed || !Enabled) return;
            try
            {
                string name = FileKey(mode) + ".mp3";
                string path = Path.Combine(_userRoot, name);
                if (!File.Exists(path)) path = Path.Combine(_baseRoot, name);
                if (!File.Exists(path)) return;
                _player ??= new MediaPlayer();
                _player.Stop();
                _player.Open(new Uri(path, UriKind.Absolute));
                _player.Volume = 0.8;
                _player.Play();
            }
            catch { }
        }

        public void Dispose()
        {
            _disposed = true;
            try { _player?.Close(); } catch { }
            _player = null;
        }
    }
}
