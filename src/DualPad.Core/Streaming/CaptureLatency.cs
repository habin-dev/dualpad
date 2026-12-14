using System.Globalization;

namespace DualPad.Core.Streaming;

/// <summary>
/// Measures how long frames take from capture (their ffmpeg timestamp) to the host, for latency diagnostics.
/// The two clocks have an unknown offset, so the fastest frame of a stream counts as 0 and every other frame
/// reports how much longer it took. Frames that end an idle stretch (nothing for <see cref="IdleGapMs"/>, e.g.
/// a static screen with dup_frames=0) are counted separately: that is when a delay is most visible.
/// </summary>
public sealed class CaptureLatency
{
    public const double IdleGapMs = 250;

    private uint _generation = uint.MaxValue;
    private double _offset;
    private double _lastFrameMs;
    private int _n, _idleN;
    private double _sum, _max, _idleSum, _idleMax;

    /// <summary>Records one frame; returns its lag in ms (0 when the capture time is unknown).</summary>
    public ushort Add(uint generation, double nowMs, uint? captureMs)
    {
        var idle = _lastFrameMs > 0 && nowMs - _lastFrameMs >= IdleGapMs;
        _lastFrameMs = nowMs;
        if (captureMs is not { } c) return 0;
        var d = nowMs - c;
        if (generation != _generation)
        {
            _generation = generation;
            _offset = d;
        }
        if (d < _offset) _offset = d;
        var lag = Math.Clamp(d - _offset, 0, ushort.MaxValue);
        _n++; _sum += lag; if (lag > _max) _max = lag;
        if (idle) { _idleN++; _idleSum += lag; if (lag > _idleMax) _idleMax = lag; }
        return (ushort)Math.Round(lag);
    }

    /// <summary>"capture→host +2/9 ms (avg/max), after idle 3: +4/7 ms"; resets the window.</summary>
    public string TakeSummary()
    {
        static string F(double v) => v.ToString("0", CultureInfo.InvariantCulture);
        var s = _n == 0
            ? "capture→host -"
            : $"capture→host +{F(_sum / _n)}/{F(_max)} ms (avg/max)" +
              (_idleN == 0 ? "" : $", after idle {_idleN}: +{F(_idleSum / _idleN)}/{F(_idleMax)} ms");
        _n = _idleN = 0;
        _sum = _max = _idleSum = _idleMax = 0;
        return s;
    }
}
