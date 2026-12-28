using System.Buffers.Binary;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;

namespace AudioLocker;

/// <summary>
/// 表示目標音訊裝置目前正被外部程式（如 ASIO 或 WASAPI Exclusive 獨佔模式）佔用中。
/// Exception indicating that the target audio endpoint is currently owned by an external exclusive/ASIO client.
/// </summary>
public sealed class DeviceBusyException : Exception
{
    public DeviceBusyException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// 持續合成極低音量正弦波的零配置串流提供者（NAudio 3.4 <see cref="Span{T}"/> 零拷貝介面），
/// 並對 32-bit IEEE Float 採用 <see cref="MemoryMarshal.Cast{TFrom, TTo}"/> 高速寫入路徑。
/// Zero-allocation wave provider implementing NAudio 3.4's zero-copy <see cref="IWaveProvider.Read(Span{byte})"/>
/// with a <c>Span&lt;float&gt;</c> fast path for IEEE Float endpoints and lock-free buffer-drain heartbeats.
/// </summary>
internal sealed class KeepAliveWaveProvider : IWaveProvider
{
    /// <summary>
    /// Windows <c>KSDATAFORMAT_SUBTYPE_IEEE_FLOAT</c> GUID，用於識別 <see cref="WaveFormatExtensible"/> 浮點音訊格式。
    /// Official <c>KSDATAFORMAT_SUBTYPE_IEEE_FLOAT</c> GUID used to identify 32-bit float <see cref="WaveFormatExtensible"/> streams.
    /// </summary>
    private static readonly Guid IeeeFloatSubFormat = new("00000003-0000-0010-8000-00aa00389b71");

    private readonly bool _isFloat;
    private readonly float _amplitude;
    private readonly double _phaseIncrement;
    private readonly int _fadeInTotalSamples;
    private readonly Action<long>? _onReadCallback;

    private double _phase;
    private int _fadeInIndex;
    private long _readCallCount;
    private long _lastReadTickMs = Environment.TickCount64;

    public WaveFormat WaveFormat { get; }

    /// <summary>
    /// WASAPI 硬體緩衝區累計呼叫 <see cref="Read(Span{byte})"/> 的次數（無鎖原子讀取）。
    /// Cumulative number of non-empty <see cref="Read(Span{byte})"/> invocations pulled by WASAPI (lock-free atomic read).
    /// </summary>
    public long ReadCallCount => Interlocked.Read(ref _readCallCount);

    /// <summary>
    /// 最近一次被 WASAPI 拉取音訊資料的系統時間戳記（<see cref="Environment.TickCount64"/>）。
    /// Monotonic tick timestamp (<see cref="Environment.TickCount64"/>) of the most recent buffer pull.
    /// </summary>
    public long LastReadTickMs => Interlocked.Read(ref _lastReadTickMs);

    public KeepAliveWaveProvider(
        WaveFormat waveFormat,
        KeepAliveOptions options,
        Action<long>? onReadCallback = null)
    {
        WaveFormat = waveFormat ?? throw new ArgumentNullException(nameof(waveFormat));
        ArgumentNullException.ThrowIfNull(options);

        _onReadCallback = onReadCallback;

        var safe = options.Sanitize();
        _isFloat = waveFormat.Encoding == WaveFormatEncoding.IeeeFloat
            || (waveFormat is WaveFormatExtensible ext && ext.SubFormat == IeeeFloatSubFormat);
        _amplitude = MathF.Pow(10f, (float)(safe.LevelDb / 20.0));
        _phaseIncrement = 2.0 * Math.PI * safe.FrequencyHz / waveFormat.SampleRate;
        _fadeInTotalSamples = safe.FadeInMs <= 0
            ? 0
            : Math.Max(1, waveFormat.SampleRate * safe.FadeInMs / 1000);
    }

    public int Read(Span<byte> buffer)
    {
        int blockAlign = WaveFormat.BlockAlign;
        int channels = WaveFormat.Channels;
        int bytesPerSample = WaveFormat.BitsPerSample / 8;
        int frameCount = buffer.Length / blockAlign;

        if (_isFloat && bytesPerSample == 4)
        {
            WriteFloatFastPath(MemoryMarshal.Cast<byte, float>(buffer[..(frameCount * blockAlign)]), frameCount, channels);
        }
        else
        {
            WritePcmFallback(buffer, frameCount, channels, bytesPerSample);
        }

        if (frameCount > 0)
        {
            Interlocked.Exchange(ref _lastReadTickMs, Environment.TickCount64);
            long callNumber = Interlocked.Increment(ref _readCallCount);
            _onReadCallback?.Invoke(callNumber);
        }

        return frameCount * blockAlign;
    }

    private float NextSample()
    {
        // 啟動初期套用線性淡入包絡線，消除繼電器開啟瞬間的暫態爆音
        // Apply linear fade-in envelope on startup to eliminate click/pop transients
        float fade = _fadeInTotalSamples == 0 || _fadeInIndex >= _fadeInTotalSamples
            ? 1f
            : (float)++_fadeInIndex / _fadeInTotalSamples;

        float sample = MathF.Sin((float)_phase) * _amplitude * fade;
        _phase += _phaseIncrement;
        if (_phase >= 2.0 * Math.PI)
        {
            _phase -= 2.0 * Math.PI;
        }

        return sample;
    }

    private void WriteFloatFastPath(Span<float> samples, int frameCount, int channels)
    {
        if (channels == 2)
        {
            int idx = 0;
            for (int frame = 0; frame < frameCount; frame++)
            {
                float sample = NextSample();
                samples[idx++] = sample;
                samples[idx++] = sample;
            }
        }
        else if (channels == 1)
        {
            for (int frame = 0; frame < frameCount; frame++)
            {
                samples[frame] = NextSample();
            }
        }
        else
        {
            for (int frame = 0; frame < frameCount; frame++)
            {
                samples.Slice(frame * channels, channels).Fill(NextSample());
            }
        }
    }

    private void WritePcmFallback(Span<byte> buffer, int frameCount, int channels, int bytesPerSample)
    {
        int pos = 0;

        for (int frame = 0; frame < frameCount; frame++)
        {
            float sample = NextSample();

            for (int ch = 0; ch < channels; ch++)
            {
                switch (bytesPerSample)
                {
                    case 4:
                        BinaryPrimitives.WriteInt32LittleEndian(buffer.Slice(pos, 4), (int)(sample * int.MaxValue));
                        break;
                    case 3:
                        int s24 = (int)(sample * 8388607f);
                        buffer[pos] = (byte)(s24 & 0xFF);
                        buffer[pos + 1] = (byte)((s24 >> 8) & 0xFF);
                        buffer[pos + 2] = (byte)((s24 >> 16) & 0xFF);
                        break;
                    case 2:
                        BinaryPrimitives.WriteInt16LittleEndian(buffer.Slice(pos, 2), (short)(sample * short.MaxValue));
                        break;
                    default:
                        buffer.Slice(pos, bytesPerSample).Clear();
                        break;
                }

                pos += bytesPerSample;
            }
        }
    }
}

/// <summary>
/// 透過 NAudio 3.4 <see cref="WasapiPlayer"/>（WASAPI 共用模式）管理防休眠訊號播放生命週期，
/// 具備獨佔模式 / ASIO 搶佔偵測與自動接回能力。
/// Manages the WASAPI Shared Mode keep-alive playback lifecycle via NAudio 3.4's <see cref="WasapiPlayer"/>
/// with automatic ASIO / WASAPI Exclusive pre-emption detection, clean handle yielding, and re-acquisition.
/// </summary>
public sealed class AudioEngine : IDisposable
{
    // 常見 WASAPI 獨佔佔用、裝置時脈切換或工作階段失效的 COM HRESULT 代碼
    // Standard Core Audio COM HRESULTs indicating exclusive-mode contention or endpoint format invalidation
    private const int AudclntEDeviceInvalidated = unchecked((int)0x88890004);
    private const int AudclntEUnsupportedFormat = unchecked((int)0x88890008);
    private const int AudclntEDeviceInUse = unchecked((int)0x8889000A);
    private const int AudclntEExclusiveModeNotAllowed = unchecked((int)0x8889000E);
    private const int AudclntECpuUsageExceeded = unchecked((int)0x88890017);
    private const int AudclntEResourcesInvalidated = unchecked((int)0x88890026);

    private readonly Lock _syncLock = new();
    private volatile PlaybackSession? _session;
    private bool _disposed;

    /// <summary>
    /// 當目前建立成功的播放工作階段被外部獨佔模式、ASIO 或格式變更中斷時觸發。
    /// Raised when an active, established playback session is interrupted or invalidated externally.
    /// </summary>
    public event Action? PlaybackStopped;

    /// <summary>
    /// 無鎖檢查目前播放工作階段是否真正健康運作中（純記憶體讀取，不觸發任何跨執行緒 COM 呼叫）。
    /// Lock-free check verifying whether the active session is genuinely healthy and draining audio frames
    /// (pure managed memory reads; safe to call on the UI thread without COM overhead).
    /// </summary>
    public bool IsHealthyPlaying => _session?.IsHealthy() == true;

    /// <summary>
    /// 啟動或確認目標裝置正以指定參數穩定輸出防休眠訊號；若舊工作階段已停滯或失效則自動重建。
    /// Starts or verifies keep-alive playback on the target device, tearing down and recreating the WASAPI
    /// session if the previous session was invalidated or stalled by ASIO / Exclusive mode.
    /// </summary>
    public void StartOrEnsure(AudioDevice device, KeepAliveOptions options)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(options);

        var safeOptions = options.Sanitize();

        lock (_syncLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_session is not null
                && _session.Device == device
                && _session.Options == safeOptions
                && _session.IsHealthy())
            {
                return;
            }

            StopInternal();

            int settleDelayMs = AudioLockConstants.StreamReopenSettleDelayMs;
            if (settleDelayMs > 0)
            {
                Thread.Sleep(settleDelayMs);
            }

            var mmDevice = DeviceMonitor.TryGetActiveMmDevice(device.Id)
                ?? throw new InvalidOperationException($"找不到啟用中的音訊裝置：{device.FriendlyName}");

            PlaybackSession? candidate = null;
            try
            {
                candidate = new PlaybackSession(device, safeOptions, mmDevice, OnSessionInvalidated);
                candidate.StartAndVerify();
                _session = candidate;
            }
            catch (Exception ex) when (ex is not DeviceBusyException && IsBusyComException(ex))
            {
                candidate?.Dispose();
                throw new DeviceBusyException("音訊裝置目前正由外部程式獨佔使用中。", ex);
            }
            catch
            {
                if (candidate is not null)
                {
                    candidate.Dispose();
                }
                else
                {
                    mmDevice.Dispose();
                }

                throw;
            }
        }
    }

    /// <summary>
    /// 若目前工作階段已失效或緩衝區停滯，立即釋放底層 WASAPI 控制代碼，讓外部 ASIO / Exclusive 播放器完全接管硬體。
    /// Immediately disposes the active session if it has become unhealthy, freeing all WASAPI handles for external players.
    /// </summary>
    public void ReleaseIfUnhealthy()
    {
        lock (_syncLock)
        {
            if (_session is not null && !_session.IsHealthy())
            {
                StopInternal();
            }
        }
    }

    public void Stop()
    {
        lock (_syncLock)
        {
            StopInternal();
        }
    }

    public void Dispose()
    {
        lock (_syncLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            StopInternal();
        }
    }

    private void OnSessionInvalidated(PlaybackSession invalidatedSession)
    {
        // 僅當失效的是目前已正式上線的工作階段時才發出通知；切勿於音訊執行緒內同步呼叫 Stop() 以免死結
        // Only notify if the invalidated session is the active established session; never dispose synchronously
        // on the render thread to avoid self-join deadlocks.
        if (ReferenceEquals(_session, invalidatedSession))
        {
            PlaybackStopped?.Invoke();
        }
    }

    private void StopInternal()
    {
        var existing = _session;
        _session = null;
        existing?.Dispose();
    }

    private static bool IsBusyComException(Exception? ex)
    {
        if (ex is COMException comEx)
        {
            return comEx.HResult is AudclntEDeviceInUse
                or AudclntEDeviceInvalidated
                or AudclntEUnsupportedFormat
                or AudclntEExclusiveModeNotAllowed
                or AudclntECpuUsageExceeded
                or AudclntEResourcesInvalidated;
        }

        return ex?.InnerException is not null && IsBusyComException(ex.InnerException);
    }

    /// <summary>
    /// 封裝單次 NAudio 3.4 <see cref="WasapiPlayer"/> 播放工作階段的資源與三重健康度檢查：
    /// (1) <c>PlaybackStopped</c> 執行個體級失效追蹤
    /// (2) <see cref="IAudioSessionEventsHandler"/> Windows 音訊工作階段斷線／獨佔搶佔即時通知
    /// (3) <see cref="KeepAliveWaveProvider"/> 硬體緩衝區實際讀取心跳檢查
    /// Encapsulates a single NAudio 3.4 <see cref="WasapiPlayer"/> session with 3-layer health verification:
    /// (1) instance-scoped <c>PlaybackStopped</c> tracking,
    /// (2) <see cref="IAudioSessionEventsHandler"/> Windows session disconnect notifications, and
    /// (3) <see cref="KeepAliveWaveProvider"/> real-time hardware buffer-drain heartbeats.
    /// </summary>
    private sealed class PlaybackSession : IAudioSessionEventsHandler, IDisposable
    {
        private readonly Action<PlaybackSession> _onInvalidated;
        private readonly ManualResetEventSlim _startupSignal = new(false);
        private readonly KeepAliveWaveProvider _provider;
        private readonly WasapiPlayer _output;
        private AudioSessionControl? _sessionControl;

        private long _startedTickMs;
        private volatile bool _invalidated;
        private volatile bool _disposed;
        private Exception? _stopException;

        public AudioDevice Device { get; }
        public KeepAliveOptions Options { get; }
        public MMDevice MmDevice { get; }

        public PlaybackSession(
            AudioDevice device,
            KeepAliveOptions options,
            MMDevice mmDevice,
            Action<PlaybackSession> onInvalidated)
        {
            Device = device;
            Options = options;
            MmDevice = mmDevice;
            _onInvalidated = onInvalidated;

            WaveFormat mixFormat;
            using (var audioClient = mmDevice.CreateAudioClient())
            {
                mixFormat = audioClient.MixFormat;
            }

            _provider = new KeepAliveWaveProvider(
                mixFormat,
                options,
                callCount =>
                {
                    // 第 1 次 Read 為 Start() 前預先填滿；達到 StartupMinReadCalls 代表硬體已實際開始拉取音訊
                    // Call #1 is pre-fill prior to Start(); reaching StartupMinReadCalls proves live hardware drain
                    if (callCount >= AudioLockConstants.StartupMinReadCalls)
                    {
                        SignalStartupSafe();
                    }
                });

            var builder = new WasapiPlayerBuilder()
                .WithDevice(mmDevice)
                .WithSharedMode()
                .WithLatency(options.LatencyMs);

            bool useEventSync = AudioLockConstants.UseWasapiEventSync;
            if (useEventSync)
            {
                builder.WithEventSync();
            }
            else
            {
                builder.WithPollingSync();
            }

            _output = builder.Build();
            _output.PlaybackStopped += OnOutputPlaybackStopped;
        }

        public void StartAndVerify()
        {
            _output.Init(_provider);

            try
            {
                _sessionControl = MmDevice.AudioSessionManager.AudioSessionControl;
                // 停用 Windows 通訊自動降音（Ducking），避免語音通話期間 -100 dBFS 訊號被進一步衰減
                // Opt out of Windows Communication Ducking so calls never attenuate the keep-alive tone
                _sessionControl.SetDuckingPreference(true);
                _sessionControl.RegisterEventClient(this);
            }
            catch
            {
                // 若部分驅動不支援工作階段事件通知則安全略過，仍由緩衝區心跳機制把關
                // Safely ignore if a driver lacks session event support; buffer-drain heartbeats remain active
                _sessionControl = null;
            }

            _startedTickMs = Environment.TickCount64;
            _output.Play();

            int startupTimeoutMs = Math.Max(
                AudioLockConstants.StartupVerifyMinTimeoutMs,
                Options.LatencyMs * AudioLockConstants.StartupVerifyLatencyMultiplier);
            _startupSignal.Wait(startupTimeoutMs);

            if (_invalidated)
            {
                if (_stopException is not null && IsBusyComException(_stopException))
                {
                    throw new DeviceBusyException("音訊裝置目前正由外部程式獨佔使用中。", _stopException);
                }

                throw new DeviceBusyException(
                    _stopException?.Message ?? "音訊工作階段已被外部獨佔程式中斷。",
                    _stopException);
            }

            if (_provider.ReadCallCount < AudioLockConstants.StartupMinReadCalls)
            {
                // AudioClient.Initialize(Shared) 雖成功，但硬體時脈已被 ASIO / Exclusive 接管導致緩衝區未消耗
                // Shared session initialized, but hardware DMA is owned by ASIO/Exclusive so buffer never drained
                _invalidated = true;
                throw new DeviceBusyException("音訊硬體正由 ASIO 或獨佔模式接管中，緩衝區未消耗。");
            }
        }

        public bool IsHealthy()
        {
            if (_invalidated || _disposed)
            {
                return false;
            }

            if (_output.PlaybackState != PlaybackState.Playing)
            {
                return false;
            }

            long now = Environment.TickCount64;
            long uptimeMs = now - _startedTickMs;
            int maxSilenceGapMs = Math.Max(
                AudioLockConstants.MaxStreamStallMinMs,
                Options.LatencyMs * AudioLockConstants.MaxStreamStallLatencyMultiplier);

            if (uptimeMs >= AudioLockConstants.HealthCheckWarmupMs
                && _provider.ReadCallCount < AudioLockConstants.SteadyStateMinReadCalls)
            {
                return false;
            }

            if (now - _provider.LastReadTickMs > maxSilenceGapMs)
            {
                return false;
            }

            return true;
        }

        private void OnOutputPlaybackStopped(object? sender, StoppedEventArgs e)
        {
            _stopException = e.Exception;
            MarkInvalidated();
        }

        private void MarkInvalidated()
        {
            if (_disposed)
            {
                return;
            }

            bool wasValid = !_invalidated;
            _invalidated = true;
            SignalStartupSafe();

            if (wasValid)
            {
                _onInvalidated(this);
            }
        }

        private void SignalStartupSafe()
        {
            try
            {
                if (!_disposed)
                {
                    _startupSignal.Set();
                }
            }
            catch (ObjectDisposedException)
            {
            }
        }

        // IAudioSessionEventsHandler implementation
        public void OnSessionDisconnected(AudioSessionDisconnectReason disconnectReason) => MarkInvalidated();

        public void OnStateChanged(AudioSessionState state)
        {
            if (state == AudioSessionState.AudioSessionStateExpired)
            {
                MarkInvalidated();
            }
        }

        public void OnVolumeChanged(float volume, bool isMuted) { }
        public void OnDisplayNameChanged(string displayName) { }
        public void OnIconPathChanged(string iconPath) { }
        public void OnChannelVolumeChanged(uint channelCount, IntPtr newVolumes, uint channelIndex) { }
        public void OnGroupingParamChanged(ref Guid groupingId) { }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _invalidated = true;
            SignalStartupSafe();

            if (_sessionControl is not null)
            {
                try
                {
                    _sessionControl.UnRegisterEventClient(this);
                }
                catch
                {
                }

                _sessionControl = null;
            }

            _output.PlaybackStopped -= OnOutputPlaybackStopped;
            try
            {
                // WasapiPlayer.Dispose() 會自動停止並等候播放執行緒結束
                _output.Dispose();
            }
            catch
            {
                // 裝置已拔除或失效時安全忽略 COM 例外 / Safely ignore COM errors when endpoint was unplugged
            }

            MmDevice.Dispose();
            _startupSignal.Dispose();
        }
    }
}
