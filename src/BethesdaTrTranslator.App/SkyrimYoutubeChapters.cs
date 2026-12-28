using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace BethesdaTrTranslator.App
{
    internal sealed record YoutubeMusicTrack(string Title, int StartSeconds, int? EndSeconds, string? Artist = null, string? VideoId = null)
    {
        public string DisplayName => string.IsNullOrWhiteSpace(Artist) ? Title : $"{Title} — {Artist}";
        public int DurationSeconds => EndSeconds.HasValue ? Math.Max(0, EndSeconds.Value - StartSeconds) : 0;
    }

    internal sealed class YoutubeMusicPlaylist
    {
        public string VideoId { get; }
        public IReadOnlyList<YoutubeMusicTrack> Tracks { get; }
        public int StartupTrackIndex { get; }

        public YoutubeMusicPlaylist(string videoId, IReadOnlyList<YoutubeMusicTrack> tracks, int startupTrackIndex = 0)
        {
            VideoId = videoId;
            Tracks = tracks;
            StartupTrackIndex = tracks.Count == 0 ? 0 : Math.Clamp(startupTrackIndex, 0, tracks.Count - 1);
        }
    }

    internal static class GameYoutubePlaylists
    {
        public static YoutubeMusicPlaylist Skyrim { get; } = new("nRe3xFeyhVY", BuildSkyrim());
        public static YoutubeMusicPlaylist Fallout4 { get; } = new("Yy9La6YXNqI", BuildFallout4Favorites());
        public static YoutubeMusicPlaylist Fallout3 { get; } = new("LxM7soNJC1A", BuildFallout3Favorites());
        public static YoutubeMusicPlaylist FalloutNV { get; } = new("JcXMM6aY4SQ", BuildFalloutNVFavorites());
        public static YoutubeMusicPlaylist OblivionClassic { get; } = new("Dil9i9gOeB0", BuildOblivionClassicFavorites());
        public static YoutubeMusicPlaylist Fallout76 { get; } = new("3eZZUHrUbGg", BuildFallout76Favorites());

        private static IReadOnlyList<YoutubeMusicTrack> BuildFallout76Favorites() => new[]
        {
            new YoutubeMusicTrack("Burning Springs · Main Menu Theme", 0, null, "Fallout 76", "3eZZUHrUbGg"),
            new YoutubeMusicTrack("Fallout 76 Main Theme", 0, null, "Inon Zur · Bethesda Softworks", "i_7po_3Whl0"),
            new YoutubeMusicTrack("Take Me Home, Country Roads", 0, null, "Spank / Copilot Music + Sound", "fBJVaJyTMx8"),
            new YoutubeMusicTrack("Sixteen Tons", 0, null, "Tennessee Ernie Ford", "WCwLzr2Dv94"),
            new YoutubeMusicTrack("Ring of Fire", 0, null, "Spank", "-r9N8fYyMLQ"),
            new YoutubeMusicTrack("Wouldn't It Be Nice", 0, null, "The Beach Boys", "LWDNsZtq2T8"),
            new YoutubeMusicTrack("Mr. Sandman", 0, null, "The Chordettes", "VNUgsbKisp8"),
            new YoutubeMusicTrack("Ghost Riders in the Sky", 0, null, "Sons of the Pioneers", "zhSSJRuGw4c"),
            new YoutubeMusicTrack("Praise the Lord and Pass the Ammunition", 0, null, "Kay Kyser and His Orchestra", "Y0zjgu8SEgw"),
            new YoutubeMusicTrack("Dark as a Dungeon", 0, null, "Tennessee Ernie Ford", "Mxb-7XqU2kk"),
            new YoutubeMusicTrack("Ol' Man Mose", 0, null, "Eddy Duchin & Patricia Norman", "ULzovY3HUmc"),
            new YoutubeMusicTrack("Ain't Misbehavin'", 0, null, "Fats Waller", "1ATUK3YZ6o4")
        };

        private static IReadOnlyList<YoutubeMusicTrack> BuildOblivionClassicFavorites() => new[]
        {
            new YoutubeMusicTrack("Reign of the Septims", 0, 113, "Jeremy Soule"),
            new YoutubeMusicTrack("Through the Valleys", 113, 374, "Jeremy Soule"),
            new YoutubeMusicTrack("Harvest Dawn", 445, 619, "Jeremy Soule"),
            new YoutubeMusicTrack("Wings of Kynareth", 1048, 1260, "Jeremy Soule"),
            new YoutubeMusicTrack("Glory of Cyrodiil", 1819, 1970, "Jeremy Soule"),
            new YoutubeMusicTrack("Auriel's Ascension", 2480, 2667, "Jeremy Soule"),
            new YoutubeMusicTrack("Peace of Akatosh", 3319, 3571, "Jeremy Soule")
        };

        private static IReadOnlyList<YoutubeMusicTrack> BuildFalloutNVFavorites() => new[]
        {
            new YoutubeMusicTrack("Main Title", 0, 124, "Inon Zur"),
            new YoutubeMusicTrack("Wasteland Justice", 393, 530, "Inon Zur"),
            new YoutubeMusicTrack("The Courier Walks Softly", 3478, 3723, "Inon Zur"),
            new YoutubeMusicTrack("The Two-Headed Bear", 5561, 5799, "Inon Zur"),
            new YoutubeMusicTrack("Battle for the City", 5801, 5940, "Inon Zur"),
            new YoutubeMusicTrack("Blood and the Bull", 6439, 6701, "Inon Zur"),
            new YoutubeMusicTrack("Hail Caesar", 6703, 6965, "Inon Zur"),
            new YoutubeMusicTrack("Righteous Republic", 6967, 7212, "Inon Zur"),
            new YoutubeMusicTrack("Dam Nation", 7620, 7866, "Inon Zur"),
            new YoutubeMusicTrack("Begin Again", 7868, 7999, "Stephanie Dowling"),
            new YoutubeMusicTrack("Home on the Wastes", 8000, 8152, "Joshua Sawyer & Nathaniel Chapman"),
            new YoutubeMusicTrack("New Vegas Valley", 8154, 8273, "Joshua Sawyer & James Melilli")
        };

        private static IReadOnlyList<YoutubeMusicTrack> BuildFallout3Favorites() => new[]
        {
            new YoutubeMusicTrack("Main Title", 0, null, "Inon Zur", "Hl5xbFXrFU4"),
            new YoutubeMusicTrack("I Don't Want to Set the World on Fire", 0, null, "The Ink Spots", "GkHd1d_UVOE"),
            new YoutubeMusicTrack("Maybe", 0, null, "The Ink Spots", "vcFoZd1mV7U"),
            new YoutubeMusicTrack("Civilization (Bongo, Bongo, Bongo)", 0, null, "Danny Kaye & The Andrews Sisters", "6p2z5CGCrJM"),
            new YoutubeMusicTrack("Anything Goes", 0, null, "Cole Porter", "XKJaKvEPx58"),
            new YoutubeMusicTrack("Way Back Home", 0, null, "Bob Crosby & The Bob Cats", "8wDCnmpIbFM"),
            new YoutubeMusicTrack("Into Each Life Some Rain Must Fall", 0, null, "Ella Fitzgerald & The Ink Spots", "7JtTP2zcIx4"),
            new YoutubeMusicTrack("Butcher Pete (Part 1)", 0, null, "Roy Brown", "UcmrkdmP81I"),
            new YoutubeMusicTrack("Crazy He Calls Me", 0, null, "Billie Holiday", "1-qY58CB00U"),
            new YoutubeMusicTrack("Easy Living", 0, null, "Billie Holiday", "fAsa8SfTTDo")
        };

        private static IReadOnlyList<YoutubeMusicTrack> BuildSkyrim()
        {
            (string Title, string At)[] marks =
            {
                ("From Past to Present", "0:00"), ("Unbroken Road", "5:02"),
                ("Ancient Stones", "11:26"), ("The City Gates", "16:09"),
                ("Silent Footsteps", "19:56"), ("Dragonsreach", "22:47"),
                ("Under an Ancient Sun", "25:06"), ("Masser", "28:41"),
                ("Distant Horizon", "34:46"), ("Dawn", "38:39"),
                ("The Jerall Mountains", "42:37"), ("İsimsiz Mağara Müziği", "45:55"),
                ("Secunda", "48:30"), ("Imperial Throne", "50:35"),
                ("Frostfall", "52:51"), ("Into Darkness", "56:15"),
                ("Kyne's Peace", "59:07"), ("Unbound (video parçası)", "1:02:56"),
                ("Far Horizon", "1:04:27"), ("A Winter's Tale", "1:09:53"),
                ("The Bannered Mare", "1:13:13"), ("The Streets of Whiterun", "1:15:45"),
                ("The White River", "1:19:50"), ("Silence Unbroken", "1:23:17"),
                ("Standing Stones", "1:25:39"), ("Beneath the Ice", "1:32:16"),
                ("Tundra", "1:36:25"), ("Journey's End", "1:40:14"),
                ("A Chance Meeting", "1:44:20"), ("Out of the Cold", "1:47:32"),
                ("Around the Fire", "1:50:34"), ("Shadows and Echoes", "1:53:48"),
                ("Aurora", "1:56:06"), ("Towers and Shadows", "2:03:26"),
                ("Solitude", "2:05:49"), ("The Gathering Storm", "2:08:00"),
                ("Sky Above, Voice Within", "2:10:53"), ("Death in the Darkness", "2:14:48"),
                ("Shattered Shields", "2:17:21"), ("Wind Guide You", "2:20:01")
            };

            var starts = new int[marks.Length];
            for (int i = 0; i < marks.Length; i++) starts[i] = ParseTime(marks[i].At);
            var chapters = new List<YoutubeMusicTrack>(marks.Length + 1)
            {
                new YoutubeMusicTrack("Dragonborn (Cover)", 0, null, "Nathan Mills", "UsnRQJxanVM")
            };
            for (int i = 0; i < marks.Length; i++)
                chapters.Add(new YoutubeMusicTrack(marks[i].Title, starts[i], i + 1 < marks.Length ? starts[i + 1] : null));
            return chapters;
        }

        private static IReadOnlyList<YoutubeMusicTrack> BuildFallout4Favorites()
        {
            // Timestamps follow the matching 37-track compilation order. End each favorite
            // at the next song boundary so the player never drifts into non-favorite songs.
            (string Title, string At)[] all =
            {
                ("A Wonderful Guy", "0:00"), ("Accentuate the Positive", "1:54"),
                ("Anything Goes", "4:38"), ("Atom Bomb Baby", "7:34"),
                ("Butcher Pete (Part 1)", "9:59"), ("Butcher Pete (Part 2)", "12:27"),
                ("Civilization", "15:08"), ("Crawl Out Through the Fallout", "18:11"),
                ("Crazy He Calls Me", "20:37"), ("Dear Hearts and Gentle People", "23:42"),
                ("Easy Living", "25:56"), ("Good Rocking Tonight", "28:58"),
                ("Grandma Plays the Numbers", "32:35"), ("Happy Times", "35:16"),
                ("He's a Demon, He's a Devil, He's a Doll", "38:02"),
                ("I Don't Want to Set the World on Fire", "41:18"),
                ("Into Each Life Some Rain Must Fall", "44:18"), ("It's a Man", "47:29"),
                ("It's All Over but the Crying", "49:53"), ("Keep A-Knockin'", "52:43"),
                ("Maybe", "55:15"), ("Mighty, Mighty Man", "58:18"),
                ("One More Tomorrow", "1:00:55"), ("Orange Colored Sky", "1:04:16"),
                ("Personality", "1:06:50"), ("Pistol Packin' Mama", "1:09:40"),
                ("Right Behind You, Baby", "1:12:42"), ("Rocket 69", "1:15:08"),
                ("Sixty Minute Man", "1:17:43"), ("The End of the World", "1:20:14"),
                ("The Wanderer", "1:22:52"), ("Undecided", "1:25:35"),
                ("Uranium Fever", "1:28:55"), ("Uranium Rock", "1:31:14"),
                ("Way Back Home", "1:33:15"), ("Whole Lotta Shakin' Goin' On", "1:36:10"),
                ("Worry, Worry, Worry", "1:39:07")
            };
            var allTracks = new List<YoutubeMusicTrack>(all.Length + 1)
            {
                new YoutubeMusicTrack("Fallout 4 Main Theme · War Never Changes", 0, null, "Inon Zur · Bethesda Softworks", "xn8fQMRsaqU")
            };
            for (int i = 0; i < all.Length; i++)
                allTracks.Add(new YoutubeMusicTrack(all[i].Title, ParseTime(all[i].At), i + 1 < all.Length ? ParseTime(all[i + 1].At) : null));

            var artists = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Atom Bomb Baby"] = "The Five Stars",
                ["Butcher Pete (Part 1)"] = "Roy Brown",
                ["Civilization"] = "Danny Kaye & The Andrews Sisters",
                ["Crawl Out Through the Fallout"] = "Sheldon Allman",
                ["Crazy He Calls Me"] = "Billie Holiday",
                ["Easy Living"] = "Billie Holiday",
                ["I Don't Want to Set the World on Fire"] = "The Ink Spots",
                ["Maybe"] = "The Ink Spots",
                ["Mighty, Mighty Man"] = "Roy Brown",
                ["Pistol Packin' Mama"] = "Bing Crosby & The Andrews Sisters",
                ["The End of the World"] = "Skeeter Davis",
                ["The Wanderer"] = "Dion",
                ["Uranium Fever"] = "Elton Britt"
            };
            var favorites = new List<YoutubeMusicTrack>(artists.Count + 1) { allTracks[0] };
            foreach (var track in allTracks)
                if (artists.TryGetValue(track.Title, out string? artist))
                    favorites.Add(track with { Artist = artist });
            return favorites;
        }

        private static int ParseTime(string time)
        {
            string[] parts = time.Split(':');
            if (parts.Length == 2)
                return int.Parse(parts[0], CultureInfo.InvariantCulture) * 60 + int.Parse(parts[1], CultureInfo.InvariantCulture);
            return int.Parse(parts[0], CultureInfo.InvariantCulture) * 3600
                + int.Parse(parts[1], CultureInfo.InvariantCulture) * 60
                + int.Parse(parts[2], CultureInfo.InvariantCulture);
        }
    }

    [SupportedOSPlatform("windows10.0.17763")]
    internal sealed class YoutubeMusicPlayer : IDisposable
    {
        private string VirtualHost = "localhost";
        private System.Net.HttpListener? _httpListener;
        private readonly WebView2 _view;
        private readonly string _userDataRoot;
        private readonly YoutubeMusicPlaylist _playlist;
        private bool _initialized;
        private bool _ready;
        private bool _pendingPlay;
        private double? _pendingSeekSeconds;
        private bool _disposed;
        private int _chapterIndex;
        private int _volumePercent = 35;

        public event Action? StateChanged;
        public event Action<string>? Error;
        private static void Log(string m) { try { if (Environment.GetEnvironmentVariable("AETHER_MUSIC_TRACE") == "1") File.AppendAllText(Path.Combine(Path.GetTempPath(), "aether_music.log"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + m + "\r\n"); } catch { } }

        public int ChapterIndex => _chapterIndex;
        public YoutubeMusicTrack CurrentTrack => _playlist.Tracks[_chapterIndex];
        public bool IsPlaying { get; private set; }
        public bool IsReady => _ready;
        public bool ShuffleEnabled { get; set; }
        public int TrackCount => _playlist.Tracks.Count;

        public void SelectChapter(int index)
        {
            if (_disposed || _playlist.Tracks.Count == 0) return;
            _chapterIndex = (index % _playlist.Tracks.Count + _playlist.Tracks.Count) % _playlist.Tracks.Count;
            _pendingPlay = false;
            IsPlaying = false;
            StateChanged?.Invoke();
        }

        public YoutubeMusicPlayer(WebView2 view, string appDataRoot, string profileKey, YoutubeMusicPlaylist playlist)
        {
            _view = view;
            _userDataRoot = Path.Combine(appDataRoot, "Music", "WebView2", profileKey);
            _playlist = playlist;
        }

        public async Task InitializeAsync()
        {
            if (_disposed || _initialized) return;
            _initialized = true;
            Log("init " + _playlist.VideoId);
            try
            {
                Directory.CreateDirectory(_userDataRoot);
                // Without this flag Chromium blocks unmuted playback that is not started by a click, so selecting a game
                // (portal card / theme combo) could not auto-start its music.
                var envOptions = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
                var environment = await CoreWebView2Environment.CreateAsync(null, _userDataRoot, envOptions);
                // WebView2 yalnızca ilk çalmada oluşturulur (açılışı ve menüyü yavaşlatmasın).
                _view.Visibility = System.Windows.Visibility.Visible;
                await _view.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Loaded);
                await _view.EnsureCoreWebView2Async(environment);
                _view.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                _view.CoreWebView2.Settings.AreDevToolsEnabled = false;
                _view.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
                _view.CoreWebView2.NavigationCompleted += (_, args) =>
                {
                    Log("nav success=" + args.IsSuccess + " " + args.WebErrorStatus);
                    if (!args.IsSuccess) Error?.Invoke("Müzik oynatıcısı sayfası açılamadı.");
                };
                // YouTube rejects embeds from a fake virtual host (error 153); serve the page from a real http://localhost origin.
                int port;
                var probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
                { probe.Start(); port = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port; probe.Stop(); }
                VirtualHost = $"localhost:{port}";
                string html = CreatePlayerHtml(_playlist.VideoId);
                _httpListener = new System.Net.HttpListener();
                _httpListener.Prefixes.Add($"http://localhost:{port}/");
                _httpListener.Start();
                var listener = _httpListener;
                _ = Task.Run(async () =>
                {
                    byte[] body = System.Text.Encoding.UTF8.GetBytes(html);
                    while (listener.IsListening)
                    {
                        try
                        {
                            var ctx = await listener.GetContextAsync();
                            ctx.Response.ContentType = "text/html; charset=utf-8";
                            ctx.Response.ContentLength64 = body.Length;
                            await ctx.Response.OutputStream.WriteAsync(body);
                            ctx.Response.Close();
                        }
                        catch { if (!listener.IsListening) break; }
                    }
                });
                _view.CoreWebView2.Navigate($"http://{VirtualHost}/player.html");
            }
            catch (Exception ex)
            {
                _initialized = false;
                Log("init-fail " + ex);
                Error?.Invoke($"WebView2 başlatılamadı: {ex.Message}");
            }
        }

        public async Task PlayChapterAsync(int index)
        {
            if (_disposed) return;
            var chapters = _playlist.Tracks;
            _chapterIndex = (index % chapters.Count + chapters.Count) % chapters.Count;
            _pendingPlay = true;
            StateChanged?.Invoke();
            if (_ready) await SendCurrentChapterAsync();
        }

        public async Task TogglePlayPauseAsync()
        {
            if (_disposed) return;
            if (!_ready)
            {
                _pendingPlay = true;
                await InitializeAsync();
                StateChanged?.Invoke();
                return;
            }
            if (_pendingPlay && !IsPlaying)
            {
                await SendCurrentChapterAsync();
                return;
            }
            await ExecuteAsync("window.togglePlayback();");
        }

        public Task NextAsync()
        {
            int next = _chapterIndex + 1;
            if (ShuffleEnabled && _playlist.Tracks.Count > 1)
                do { next = Random.Shared.Next(_playlist.Tracks.Count); } while (next == _chapterIndex);
            return PlayChapterAsync(next);
        }
        public Task PreviousAsync() => PlayChapterAsync(_chapterIndex - 1);

        public Task SetVolumeAsync(double value)
        {
            _volumePercent = Math.Clamp((int)Math.Round(value * 100), 0, 100);
            return ExecuteAsync($"window.setPlayerVolume({_volumePercent});");
        }

        public async Task SeekWithinChapterAsync(double seconds)
        {
            if (_disposed) return;
            var chapter = CurrentTrack;
            double relative = Math.Max(0, double.IsFinite(seconds) ? seconds : 0);
            if (chapter.DurationSeconds > 0)
                relative = Math.Min(relative, chapter.DurationSeconds);
            double absolute = chapter.StartSeconds + relative;
            _pendingSeekSeconds = absolute;
            if (!_ready)
            {
                if (!_initialized) await InitializeAsync();
                return;
            }
            _pendingSeekSeconds = null;
            int? end = chapter.EndSeconds;
            string endArg = end.HasValue ? end.Value.ToString(CultureInfo.InvariantCulture) : "null";
            await ExecuteAsync($"window.seekChapter({absolute.ToString(CultureInfo.InvariantCulture)},{endArg});");
        }

        public async Task<double?> GetVideoTimeAsync()
        {
            if (!_ready || _disposed) return null;
            try
            {
                string result = await _view.CoreWebView2.ExecuteScriptAsync("window.getVideoTime();");
                return JsonSerializer.Deserialize<double?>(result);
            }
            catch { return null; }
        }

        public async Task<double?> GetVideoDurationAsync()
        {
            if (!_ready || _disposed) return null;
            try
            {
                string result = await _view.CoreWebView2.ExecuteScriptAsync("window.getVideoDuration();");
                return JsonSerializer.Deserialize<double?>(result);
            }
            catch { return null; }
        }

        public async Task PauseAsync()
        {
            _pendingPlay = false; // oynatıcı hazır olmadan da bekleyen çalma iptal olur
            if (!_ready || _disposed) return;
            await ExecuteAsync("window.pausePlayback();");
        }

        public async Task StopAsync()
        {
            _pendingPlay = false;
            IsPlaying = false;
            try
            {
                if (_ready && !_disposed)
                    await ExecuteAsync("window.pausePlayback();");
                _view.CoreWebView2?.Stop();
            }
            catch { }
            StateChanged?.Invoke();
        }

        private async Task SendCurrentChapterAsync()
        {
            var chapter = CurrentTrack;
            string endArg = chapter.EndSeconds.HasValue
                ? chapter.EndSeconds.Value.ToString(CultureInfo.InvariantCulture)
                : "null";
            await ExecuteAsync($"window.setPlayerVolume({_volumePercent});");
            string videoId = JsonSerializer.Serialize(chapter.VideoId ?? _playlist.VideoId);
            await ExecuteAsync($"window.playChapter({videoId},{chapter.StartSeconds},{endArg});");
            _pendingPlay = false;
        }

        private async Task ExecuteAsync(string script)
        {
            if (!_ready || _disposed) return;
            try { await _view.CoreWebView2.ExecuteScriptAsync(script); }
            catch (Exception ex) { Error?.Invoke($"Müzik oynatıcısı komutu başarısız: {ex.Message}"); }
        }

        private void CoreWebView2_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (!e.Source.StartsWith($"http://{VirtualHost}/", StringComparison.OrdinalIgnoreCase)) return;
            string message = e.TryGetWebMessageAsString();
            Log("msg " + message);
            switch (message)
            {
                case "ready":
                    _ready = true;
                    _ = HandlePlayerReadyAsync();
                    break;
                case "playing": IsPlaying = true; break;
                case "paused": IsPlaying = false; break;
                case "ended": IsPlaying = false; _ = NextAsync(); break;
                default:
                    if (message.StartsWith("error:", StringComparison.Ordinal)) Error?.Invoke("Müzik oynatıcı hatası: " + message[6..]);
                    break;
            }
            StateChanged?.Invoke();
        }

        private async Task HandlePlayerReadyAsync()
        {
            if (_pendingPlay)
                await SendCurrentChapterAsync();
            if (_pendingSeekSeconds is double target)
            {
                _pendingSeekSeconds = null;
                int? end = CurrentTrack.EndSeconds;
                string endArg = end.HasValue ? end.Value.ToString(CultureInfo.InvariantCulture) : "null";
                await ExecuteAsync($"window.seekChapter({target.ToString(CultureInfo.InvariantCulture)},{endArg});");
            }
            StateChanged?.Invoke();
        }

        private string CreatePlayerHtml(string videoId)
        {
            const string html = @"<!doctype html><html><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'>
<style>html,body,#player{margin:0;width:100%;height:100%;background:#05070b;overflow:hidden}</style></head>
<body><div id='player'></div><script>
const videoId='__VIDEO_ID__'; const origin='http://__HOST__'; let player; let activeChapterStart=0; let activeChapterEnd=null;
const send=(m)=>window.chrome.webview.postMessage(m);
window.onYouTubeIframeAPIReady=()=>{player=new YT.Player('player',{height:'100%',width:'100%',videoId,
 playerVars:{enablejsapi:1,origin,playsinline:1,rel:0,controls:1,autoplay:0},
 events:{onReady:()=>send('ready'),onStateChange:(e)=>{if(e.data===0)send('ended');else if(e.data===1)send('playing');else if(e.data===2)send('paused')},onError:(e)=>send('error:'+e.data)}})};
window.playChapter=(videoId,start,end)=>{if(!player)return;activeChapterStart=Math.max(0,Number(start)||0);activeChapterEnd=end===null?null:Number(end);const args={videoId,startSeconds:activeChapterStart};if(activeChapterEnd!==null)args.endSeconds=activeChapterEnd;player.loadVideoById(args)};
window.seekChapter=(absolute,end)=>{if(!player)return;const duration=Number(player.getDuration())||0;const chapterEnd=end===null?(activeChapterEnd??duration):Number(end);const upper=chapterEnd>activeChapterStart?chapterEnd-0.25:duration;const target=Math.max(activeChapterStart,Math.min(Number(absolute)||activeChapterStart,upper||Number(absolute)||activeChapterStart));player.seekTo(target,true)};
window.togglePlayback=()=>{if(!player)return;if(player.getPlayerState()===1)player.pauseVideo();else player.playVideo()};
window.pausePlayback=()=>{if(player)player.pauseVideo()}; window.getVideoTime=()=>player?player.getCurrentTime():0; window.getVideoDuration=()=>player?player.getDuration():0;
window.setPlayerVolume=(value)=>{if(player)player.setVolume(value)};
</script><script src='https://www.youtube.com/iframe_api'></script></body></html>";
            return html.Replace("__VIDEO_ID__", videoId, StringComparison.Ordinal)
                .Replace("__HOST__", VirtualHost, StringComparison.Ordinal);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _httpListener?.Close(); } catch { }
            try
            {
                if (_view.CoreWebView2 != null)
                    _view.CoreWebView2.WebMessageReceived -= CoreWebView2_WebMessageReceived;
            }
            catch { }
        }
    }
}
