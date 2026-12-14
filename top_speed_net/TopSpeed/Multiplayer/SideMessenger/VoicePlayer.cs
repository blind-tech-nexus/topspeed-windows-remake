using System;
using System.IO;
using TopSpeed.Audio;
using TopSpeed.Input;
using TS.Audio;

namespace TopSpeed.Core.Multiplayer
{
    // Plays one received or own voice message at a time and exposes a
    // Play/Pause toggle for the conversation list.
    internal sealed class SideMessengerVoicePlayer : IDisposable
    {
        private readonly AudioManager _audio;
        private readonly DriveSettings _settings;
        private Source? _source;
        private SoundAsset? _asset;
        private uint _messageId;
        private string _path = string.Empty;

        public SideMessengerVoicePlayer(AudioManager audio, DriveSettings settings)
        {
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public bool IsPlaying(uint messageId)
        {
            return _source != null && _messageId == messageId && _source.IsPlaying;
        }

        public bool IsPaused(uint messageId)
        {
            return _source != null && _messageId == messageId && _source.IsPaused;
        }

        public bool Toggle(uint messageId, string path)
        {
            if (_source != null
                && _messageId == messageId
                && string.Equals(_path, path, StringComparison.OrdinalIgnoreCase))
            {
                if (_source.IsPlaying)
                {
                    _source.Pause();
                    return true;
                }

                if (_source.IsPaused)
                {
                    _source.Resume();
                    return true;
                }
            }

            Stop();
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return false;

            try
            {
                _asset = _audio.LoadAsset(path, streamFromDisk: true);
                _source = _audio.CreateSource(_asset, AudioEngineOptions.UiBusName, useHrtf: false);
                _source.SetVolumePercent(_settings, AudioVolumeCategory.OnlineServerEvents, 100);
                _source.Play(loop: false);
                _messageId = messageId;
                _path = path;
                return true;
            }
            catch
            {
                Stop();
                return false;
            }
        }

        // Returns true when the current message finished playing on its own so
        // the caller can refresh the Play label.
        public bool UpdateCompleted()
        {
            if (_source == null)
                return false;
            if (_source.IsPlaying || _source.IsPaused)
                return false;

            Stop();
            return true;
        }

        public void Stop()
        {
            try
            {
                _source?.Stop();
            }
            catch
            {
            }

            try
            {
                _source?.Dispose();
            }
            catch
            {
            }

            _source = null;
            _asset = null;
            _messageId = 0;
            _path = string.Empty;
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
