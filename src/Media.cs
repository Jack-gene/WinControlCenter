using System;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace WinControlCenter
{
    class MediaInfo
    {
        public string Title, Artist;
        public bool Playing, CanToggle, CanPrevious, CanNext;
        public byte[] Cover; // encoded image, or null
    }

    enum MediaCommand { Toggle, Previous, Next }

    /// <summary>The media session Windows itself shows on the lock screen. Call off the UI thread, one call at a time.</summary>
    static class Media
    {
        static GlobalSystemMediaTransportControlsSessionManager manager;
        static string track;
        static byte[] cover;
        static DateTime trackSince;

        static GlobalSystemMediaTransportControlsSession Session()
        {
            if (manager == null) manager = WinRt.Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            return manager.GetCurrentSession();
        }

        /// <returns>null when nothing offers media controls</returns>
        public static MediaInfo Get()
        {
            var session = Session();
            if (session == null) return null;
            var p = WinRt.Wait(session.TryGetMediaPropertiesAsync());
            var playback = session.GetPlaybackInfo();
            if (p == null || playback == null) return null;

            string key = session.SourceAppUserModelId + "\n" + p.Title + "\n" + p.Artist;
            if (key != track) { track = key; cover = null; trackSince = DateTime.UtcNow; }
            // Players often publish the new title first and the matching cover a moment later.
            if ((DateTime.UtcNow - trackSince).TotalSeconds < 4) cover = Read(p.Thumbnail);

            var c = playback.Controls;
            return new MediaInfo
            {
                Title = string.IsNullOrEmpty(p.Title) ? Lang.T("未知曲目", "Unknown title") : p.Title,
                Artist = p.Artist,
                Playing = playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                CanToggle = c.IsPlayPauseToggleEnabled || c.IsPlayEnabled || c.IsPauseEnabled,
                CanPrevious = c.IsPreviousEnabled,
                CanNext = c.IsNextEnabled,
                Cover = cover
            };
        }

        static byte[] Read(IRandomAccessStreamReference source)
        {
            if (source == null) return null;
            try
            {
                var stream = WinRt.Wait(source.OpenReadAsync());
                if (stream.Size == 0 || stream.Size > 20 * 1024 * 1024) return null;
                var reader = new DataReader(stream.GetInputStreamAt(0));
                var bytes = new byte[WinRt.Wait(reader.LoadAsync((uint)stream.Size))];
                reader.ReadBytes(bytes);
                return bytes;
            }
            catch (Exception) { return null; } // a missing cover must not hide the title
        }

        public static void Send(MediaCommand command)
        {
            var s = Session();
            if (s == null) return;
            WinRt.Wait(command == MediaCommand.Toggle ? s.TryTogglePlayPauseAsync()
                : command == MediaCommand.Next ? s.TrySkipNextAsync() : s.TrySkipPreviousAsync());
        }
    }
}
