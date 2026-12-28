using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.App
{
    internal sealed class GameMusicTrack
    {
        public string DisplayName { get; init; } = string.Empty;
        public string FilePath { get; init; } = string.Empty;
    }

    /// <summary>
    /// Per-game soundtrack launcher for licensed official streaming sources, with optional
    /// user-supplied local tracks. Copyrighted game audio is never copied into the app.
    /// </summary>
    internal sealed class GameMusicService : IDisposable
    {
        private static readonly string[] SupportedExtensions = { ".mp3", ".wav", ".wma", ".m4a" };

        private string _userMusicRoot;
        private readonly string _appBaseMusicRoot;
        private readonly MediaPlayer? _player;
        private readonly List<GameMusicTrack> _playlist = new();

        private AppVisualMode _currentMode = AppVisualMode.Bethesda;
        private int _trackIndex;
        private bool _isEnabled = true;
        private bool _isPlaying;
        private bool _shuffleEnabled;
        private double _volume = 0.35;
        private bool _disposed;

        public event Action? StateChanged;

        public bool IsEnabled => _isEnabled;
        public bool IsPlaying => _isPlaying;
        public bool HasLocalTracks => _playlist.Count > 0;
        public IReadOnlyList<GameMusicTrack> Tracks => _playlist;
        public int TrackIndex => _trackIndex;
        public double Volume => _volume;
        public bool ShuffleEnabled { get => _shuffleEnabled; set => _shuffleEnabled = value; }
        public string CurrentFolderPath => Path.Combine(_userMusicRoot, GetFolderKey(_currentMode));
        public string UserMusicRoot => _userMusicRoot;
        public AppVisualMode CurrentMode => _currentMode;
        public string CurrentTrackIndexLabel => _playlist.Count == 0 ? "Yerel parça yok" : $"{Math.Clamp(_trackIndex, 0, _playlist.Count - 1) + 1} / {_playlist.Count}";
        public TimeSpan CurrentPosition
        {
            get
            {
                try { return _player?.Position ?? TimeSpan.Zero; }
                catch { return TimeSpan.Zero; }
            }
        }
        public TimeSpan CurrentDuration
        {
            get
            {
                try
                {
                    if (_player != null && _player.NaturalDuration.HasTimeSpan)
                        return _player.NaturalDuration.TimeSpan;
                }
                catch { }
                return TimeSpan.Zero;
            }
        }
        public string CurrentTrackLabel =>
            _playlist.Count == 0
                ? $"{GetGameShortName(_currentMode)} • Bu oyun için bağlantı bekleniyor"
                : _playlist[Math.Clamp(_trackIndex, 0, _playlist.Count - 1)].DisplayName;

        public GameMusicService(string appDataRoot, string baseDirectory, bool audioDisabled = false)
        {
            _userMusicRoot = Path.Combine(appDataRoot, "Music");
            _appBaseMusicRoot = Path.Combine(baseDirectory, "Music");

            if (!audioDisabled)
            {
                try
                {
                    _player = new MediaPlayer();
                    _player.MediaEnded += (_, _) =>
                    {
                        if (!_disposed && _isEnabled && _playlist.Count > 0)
                            PlayAtIndex(GetNextTrackIndex());
                    };
                    _player.MediaFailed += (_, _) =>
                    {
                        if (_disposed) return;
                        _isPlaying = false;
                        StateChanged?.Invoke();
                    };
                }
                catch
                {
                    _player = null;
                }
            }
        }

        public void Configure(bool enabled, double volume)
        {
            _isEnabled = enabled;
            SetVolume(volume);
            if (!_isEnabled)
                Pause();
        }

        public void SetUserMusicRoot(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            string fullPath = Path.GetFullPath(path.Trim());
            if (string.Equals(_userMusicRoot, fullPath, StringComparison.OrdinalIgnoreCase)) return;
            _userMusicRoot = fullPath;
            if (_currentMode != AppVisualMode.Bethesda)
            {
                ReloadPlaylistForMode(_currentMode);
                Stop();
            }
        }

        public void SetVolume(double volume)
        {
            _volume = Math.Clamp(volume, 0.0, 1.0);
            try
            {
                if (_player != null)
                    _player.Volume = _volume;
            }
            catch { }
            StateChanged?.Invoke();
        }

        public void SetGameMode(AppVisualMode mode, bool autoPlay)
        {
            if (_disposed) return;
            if (mode == _currentMode && mode != AppVisualMode.Bethesda && _isPlaying)
                return;
            _currentMode = mode;
            if (mode == AppVisualMode.Bethesda)
            {
                _pendingAutoPlay = false; _autoStarted = false;
                Stop();
                _playlist.Clear();
                StateChanged?.Invoke();
                return;
            }

            ReloadPlaylistForMode(mode);
            _pendingAutoPlay = false; _autoStarted = false;
            if (autoPlay && _isEnabled && _volume > 0.001 && _playlist.Count > 0)
            {
                if (ExternalAudioProbe?.Invoke() == true)
                {
                    // Başka bir uygulama (ör. YouTube) ses çıkarıyor: müzik kapalı kalır, ses kesilince kendiliğinden başlar.
                    _pendingAutoPlay = true;
                    Stop();
                    StateChanged?.Invoke();
                }
                else { PlayAtIndex(0); _autoStarted = true; }
            }
            else
            {
                Stop();
                StateChanged?.Invoke();
            }
        }

        /// <summary>Başka bir uygulamanın ses çıkarıp çıkarmadığını söyler (null = denetleme yok).</summary>
        public Func<bool>? ExternalAudioProbe { get; set; }
        private bool _pendingAutoPlay;
        private bool _autoStarted;
        private int _quietTicks;
        private DateTime _lastProbeUtc = DateTime.MinValue;

        /// <summary>Saniyede bir çağrılır. Kendiliğinden başlayan müzik, dışarıdan ses gelince durur; ses kesilince devam eder.</summary>
        public void PollExternalAudio()
        {
            if (_disposed || ExternalAudioProbe == null || !(_pendingAutoPlay || (_autoStarted && _isPlaying))) return;
            if ((DateTime.UtcNow - _lastProbeUtc).TotalSeconds < 1.5) return;
            _lastProbeUtc = DateTime.UtcNow;
            bool other = ExternalAudioProbe();
            if (_autoStarted && _isPlaying && other)
            {
                Pause();
                _pendingAutoPlay = true; _autoStarted = false; _quietTicks = 0;
                return;
            }
            if (_pendingAutoPlay)
            {
                _quietTicks = other ? 0 : _quietTicks + 1;
                if (_quietTicks >= 3 && _isEnabled && _playlist.Count > 0)
                {
                    _pendingAutoPlay = false; _quietTicks = 0;
                    PlayAtIndex(_trackIndex); _autoStarted = true;
                }
            }
        }

        private void ManualControl() { _pendingAutoPlay = false; _autoStarted = false; }

        public void TogglePlayPause()
        {
            ManualControl();
            if (_disposed || _currentMode == AppVisualMode.Bethesda) return;
            if (_isPlaying)
            {
                _isEnabled = false;
                Pause();
                return;
            }

            _isEnabled = true;
            if (_playlist.Count == 0)
                ReloadPlaylistForMode(_currentMode);
            if (_playlist.Count == 0)
            {
                StateChanged?.Invoke();
                return;
            }

            try
            {
                if (_player != null && _player.Source != null)
                {
                    _player.Volume = _volume;
                    _player.Play();
                    _isPlaying = true;
                    StateChanged?.Invoke();
                    return;
                }
            }
            catch { }

            PlayAtIndex(_trackIndex);
        }

        public void NextTrack()
        {
            ManualControl();
            if (_disposed || _playlist.Count == 0) return;
            _isEnabled = true;
            PlayAtIndex(GetNextTrackIndex());
        }

        public void PreviousTrack()
        {
            ManualControl();
            if (_disposed || _playlist.Count == 0) return;
            _isEnabled = true;
            int prev = (_trackIndex - 1 + _playlist.Count) % _playlist.Count;
            PlayAtIndex(prev);
        }

        public void SelectTrack(int index)
        {
            ManualControl();
            if (_disposed || _playlist.Count == 0 || index < 0 || index >= _playlist.Count) return;
            _isEnabled = true;
            PlayAtIndex(index);
        }

        private int GetNextTrackIndex()
        {
            if (!_shuffleEnabled || _playlist.Count < 2) return (_trackIndex + 1) % _playlist.Count;
            int next;
            do { next = Random.Shared.Next(_playlist.Count); } while (next == _trackIndex);
            return next;
        }

        public void Pause()
        {
            try { _player?.Pause(); } catch { }
            _isPlaying = false;
            StateChanged?.Invoke();
        }

        public void Seek(TimeSpan position)
        {
            if (_disposed || _player == null) return;
            try
            {
                var max = CurrentDuration;
                if (position < TimeSpan.Zero) position = TimeSpan.Zero;
                if (max > TimeSpan.Zero && position > max) position = max;
                _player.Position = position;
                StateChanged?.Invoke();
            }
            catch { }
        }

        public void SkipSeconds(double deltaSeconds)
        {
            Seek(CurrentPosition + TimeSpan.FromSeconds(deltaSeconds));
        }

        public void Stop()
        {
            try { _player?.Stop(); } catch { }
            _isPlaying = false;
            StateChanged?.Invoke();
        }

        public int ImportTracks(IEnumerable<string> sourceFiles)
        {
            string targetDir = CurrentFolderPath;
            Directory.CreateDirectory(targetDir);
            int copied = 0;
            foreach (string src in sourceFiles)
            {
                if (string.IsNullOrWhiteSpace(src) || !File.Exists(src)) continue;
                string ext = Path.GetExtension(src);
                if (!SupportedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase)) continue;
                string dest = Path.Combine(targetDir, Path.GetFileName(src));
                File.Copy(src, dest, overwrite: true);
                copied++;
            }
            if (copied > 0 && _currentMode != AppVisualMode.Bethesda)
            {
                ReloadPlaylistForMode(_currentMode);
                Stop();
            }
            return copied;
        }

        private void ReloadPlaylistForMode(AppVisualMode mode)
        {
            _playlist.Clear();
            _trackIndex = 0;
            string key = GetFolderKey(mode);

            foreach (string root in new[] { Path.Combine(_userMusicRoot, key), Path.Combine(_appBaseMusicRoot, key) })
            {
                if (!Directory.Exists(root)) continue;
                foreach (string file in Directory.GetFiles(root).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    string ext = Path.GetExtension(file);
                    if (!SupportedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase)) continue;
                    _playlist.Add(new GameMusicTrack
                    {
                        DisplayName = $"{GetGameShortName(mode)} • {Path.GetFileNameWithoutExtension(file)}",
                        FilePath = file,
                    });
                }
            }

        }

        private void PlayAtIndex(int index)
        {
            if (_disposed || _player == null || _playlist.Count == 0) return;
            _trackIndex = ((index % _playlist.Count) + _playlist.Count) % _playlist.Count;
            var track = _playlist[_trackIndex];
            try
            {
                _player.Open(new Uri(track.FilePath, UriKind.Absolute));
                _player.Volume = _volume;
                _player.Play();
                _isPlaying = true;
            }
            catch
            {
                _isPlaying = false;
            }
            StateChanged?.Invoke();
        }

        private static string GetFolderKey(AppVisualMode mode) => mode switch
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

        private static string GetGameShortName(AppVisualMode mode) => mode switch
        {
            AppVisualMode.Skyrim => "Skyrim",
            AppVisualMode.OblivionClassic => "Oblivion 2006",
            AppVisualMode.OblivionRemastered => "Oblivion Remastered",
            AppVisualMode.Fallout4 => "Fallout 4",
            AppVisualMode.Fallout3 => "Fallout 3",
            AppVisualMode.FalloutNV => "New Vegas",
            AppVisualMode.Fallout76 => "Fallout 76",
            _ => "Bethesda"
        };

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                _player?.Stop();
                _player?.Close();
            }
            catch { }
        }
    }
}
