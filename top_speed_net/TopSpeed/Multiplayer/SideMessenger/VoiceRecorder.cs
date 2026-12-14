using System;
using System.Collections.Generic;
using System.IO;
using SoundFlow.Abstracts.Devices;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Enums;
using SoundFlow.Structs;
using TopSpeed.Core;
using TopSpeed.Localization;

namespace TopSpeed.Core.Multiplayer
{
    // Records a one-shot voice message through the default capture device and
    // writes a 16 kHz mono wave file the messenger can send as an attachment.
    internal sealed class SideMessengerVoiceRecorder : IDisposable
    {
        private const int TargetSampleRate = 16000;

        private readonly object _lock = new object();
        private readonly List<short> _samples = new List<short>();
        private MiniAudioEngine? _engine;
        private AudioCaptureDevice? _device;
        private int _inputSampleRate = TargetSampleRate;
        private int _channels = 1;
        private bool _hasPrevious;
        private float _previousSample;
        private double _nextOutputSourceFrame;
        private long _sourceFrameIndex;

        public bool IsRecording => _device != null;

        public bool Start(out string error)
        {
            error = string.Empty;
            if (_device != null)
                return true;

            try
            {
                _engine = new MiniAudioEngine();
                _engine.UpdateAudioDevicesInfo();

                DeviceInfo? chosen = null;
                for (var i = 0; i < _engine.CaptureDevices.Length; i++)
                {
                    if (_engine.CaptureDevices[i].IsDefault)
                    {
                        chosen = _engine.CaptureDevices[i];
                        break;
                    }
                }

                var format = ResolveFormat(chosen);
                var device = _engine.InitializeCaptureDevice(chosen, format);
                _channels = Math.Max(1, device.Format.Channels);
                _inputSampleRate = Math.Max(1, device.Format.SampleRate);
                ResetResampler();
                lock (_lock)
                    _samples.Clear();

                device.OnAudioProcessed += OnAudioProcessed;
                device.Start();
                _device = device;
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                Dispose();
                return false;
            }
        }

        public void Cancel()
        {
            Dispose();
            lock (_lock)
                _samples.Clear();
        }

        private static AudioFormat ResolveFormat(DeviceInfo? device)
        {
            var sampleRate = TargetSampleRate;
            var channels = 1;
            if (device.HasValue)
            {
                var supported = device.Value.SupportedDataFormats;
                if (supported != null && supported.Length > 0)
                {
                    for (var i = 0; i < supported.Length; i++)
                    {
                        var candidate = supported[i];
                        if (candidate.SampleRate == 0 || candidate.Channels == 0)
                            continue;
                        sampleRate = (int)candidate.SampleRate;
                        channels = Math.Clamp((int)candidate.Channels, 1, 2);
                        break;
                    }
                }
            }

            return new AudioFormat
            {
                SampleRate = sampleRate,
                Channels = channels,
                Format = SampleFormat.F32,
                Layout = AudioFormat.GetLayoutFromChannels(channels)
            };
        }

        public bool Stop(out string? wavPath, out string error)
        {
            wavPath = null;
            error = string.Empty;

            if (_device == null)
            {
                error = LocalizationService.Mark("No recording is in progress.");
                return false;
            }

            try
            {
                Dispose();
                short[] samples;
                lock (_lock)
                {
                    samples = _samples.ToArray();
                    _samples.Clear();
                }

                if (samples.Length < TargetSampleRate / 4)
                {
                    error = LocalizationService.Mark("The recording is too short to send.");
                    return false;
                }

                var folder = Path.Combine(AppData.Root(), "Messenger", "Voice");
                Directory.CreateDirectory(folder);
                var fileName = $"voice-{DateTime.Now:yyyyMMdd-HHmmss}.wav";
                var path = Path.Combine(folder, fileName);
                WriteWaveFile(path, samples, TargetSampleRate);
                wavPath = path;
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        private void OnAudioProcessed(Span<float> samples, Capability _)
        {
            if (samples.Length == 0)
                return;

            var channels = _channels <= 0 ? 1 : _channels;
            var frames = samples.Length / channels;
            if (frames <= 0)
                return;

            lock (_lock)
            {
                for (var frame = 0; frame < frames; frame++)
                {
                    var sample = samples[frame * channels];
                    AppendResampled(sample);
                }
            }
        }

        private void AppendResampled(float sample)
        {
            var sourceRate = _inputSampleRate <= 0 ? TargetSampleRate : _inputSampleRate;
            if (sourceRate == TargetSampleRate)
            {
                _samples.Add(ToPcm16(sample));
                return;
            }

            var sourceFramesPerOutputSample = (double)sourceRate / TargetSampleRate;
            var currentFrameIndex = _sourceFrameIndex;
            _sourceFrameIndex++;

            if (!_hasPrevious)
            {
                _previousSample = sample;
                _hasPrevious = true;
                return;
            }

            var previousFrameIndex = currentFrameIndex - 1;
            while (_nextOutputSourceFrame <= currentFrameIndex)
            {
                var alpha = _nextOutputSourceFrame - previousFrameIndex;
                if (alpha < 0d)
                    alpha = 0d;
                else if (alpha > 1d)
                    alpha = 1d;

                var interpolated = _previousSample + (sample - _previousSample) * (float)alpha;
                _samples.Add(ToPcm16(interpolated));
                _nextOutputSourceFrame += sourceFramesPerOutputSample;
            }

            _previousSample = sample;
        }

        private static short ToPcm16(float sample)
        {
            if (sample < -1f)
                sample = -1f;
            else if (sample > 1f)
                sample = 1f;
            return (short)Math.Round(sample * short.MaxValue);
        }

        private void ResetResampler()
        {
            _hasPrevious = false;
            _previousSample = 0f;
            _nextOutputSourceFrame = 0d;
            _sourceFrameIndex = 0;
        }

        private static void WriteWaveFile(string path, short[] samples, int sampleRate)
        {
            using var stream = File.Create(path);
            using var writer = new BinaryWriter(stream);
            var dataBytes = samples.Length * 2;
            writer.Write(new[] { 'R', 'I', 'F', 'F' });
            writer.Write(36 + dataBytes);
            writer.Write(new[] { 'W', 'A', 'V', 'E' });
            writer.Write(new[] { 'f', 'm', 't', ' ' });
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(new[] { 'd', 'a', 't', 'a' });
            writer.Write(dataBytes);
            for (var i = 0; i < samples.Length; i++)
                writer.Write(samples[i]);
        }

        public void Dispose()
        {
            try
            {
                if (_device != null)
                    _device.OnAudioProcessed -= OnAudioProcessed;
            }
            catch
            {
            }

            try
            {
                _device?.Stop();
            }
            catch
            {
            }

            try
            {
                _device?.Dispose();
            }
            catch
            {
            }

            _device = null;

            try
            {
                _engine?.Dispose();
            }
            catch
            {
            }

            _engine = null;
            _channels = 1;
            _inputSampleRate = TargetSampleRate;
            ResetResampler();
        }
    }
}
