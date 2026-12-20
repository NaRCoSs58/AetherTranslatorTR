using System;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Başka bir uygulama (YouTube, video oynatıcı, oyun…) şu an ses çıkarıyor mu? Bu programın kendi sesi sayılmaz.
    /// Eşik üstü ses tepe değeri olan etkin oturum varsa true. Hata olursa false (müzik engellenmez).
    /// </summary>
    internal static class AudioActivityProbe
    {
        private static volatile bool _lastResult;
        private static int _probeRunning;

        /// <summary>
        /// UI iş parçacığını bloklamaz: WASAPI taraması arka planda yapılır, son bilinen sonuç döner.
        /// </summary>
        public static bool OtherAppPlaying()
        {
            if (System.Threading.Interlocked.Exchange(ref _probeRunning, 1) == 0)
            {
                System.Threading.Tasks.Task.Run(() =>
                {
                    try { _lastResult = ProbeNow(); }
                    finally { System.Threading.Interlocked.Exchange(ref _probeRunning, 0); }
                });
            }
            return _lastResult;
        }

        private static bool ProbeNow()
        {
            try
            {
                int self = Environment.ProcessId;
                using var enumerator = new MMDeviceEnumerator();
                using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                var sessions = device.AudioSessionManager.Sessions;
                for (int i = 0; i < sessions.Count; i++)
                {
                    var s = sessions[i];
                    if (s.State != AudioSessionState.AudioSessionStateActive) continue;
                    uint pid = s.GetProcessID;
                    if (pid == 0 || pid == (uint)self) continue;
                    if (s.SimpleAudioVolume.Mute) continue;
                    if (s.AudioMeterInformation.MasterPeakValue > 0.01f) return true;
                }
            }
            catch (Exception) { }
            return false;
        }
    }
}
