// Hang reporter for the screenshot tour (Client/ShotsMode.cs, L045). Main build 229 sat silent for 25 minutes after its
// first rendered frame: no exception, no log line, no screenshot, and the CI step only said "no DONE line". This
// watches two clocks from a background thread and says which one stopped and what happened last:
//   - frames: the main thread's frame counter (a native or managed stall stops every coroutine at once),
//   - steps:  the tour's own progress lines (frames still run but the tour waits on something that never comes).
// Plain C# (no Unity types) so Tests~ can drive it with a fake clock; the caller passes the time in seconds.
using System;

namespace Sigilbound.Core
{
    public sealed class StallWatch
    {
        public readonly double FrameStallSec, StepStallSec, RepeatSec;
        readonly object _lock = new object();
        int _frame = -1; double _frameAt, _stepAt, _reportedFrameAt = double.NaN, _reportedStepAt = double.NaN, _lastReport = double.NegativeInfinity;
        string _step = "(none)", _lastLog = "(none)";

        public StallWatch(double now, double frameStallSec = 60, double stepStallSec = 300, double repeatSec = 60)
        {
            FrameStallSec = frameStallSec; StepStallSec = stepStallSec; RepeatSec = repeatSec;
            _frameAt = _stepAt = now;
        }

        // Main thread, once per frame.
        public void Frame(int frame, double now) { lock (_lock) { if (frame != _frame) { _frame = frame; _frameAt = now; } } }
        // A tour progress line (ShotLog).
        public void Step(string line, double now) { lock (_lock) { _step = line ?? ""; _stepAt = now; } }
        // Any player log line (any thread): the last one is the best hint of where a stall began.
        public void Log(string line) { if (line == null) return; lock (_lock) _lastLog = line.Length > 200 ? line.Substring(0, 200) : line; }

        public int LastFrame { get { lock (_lock) return _frame; } }

        // Background thread, every few seconds: a "SBSTALL ..." line to log, or null. A stall is reported once when it
        // passes its threshold, then again every RepeatSec while it lasts (so the log shows how long it went on).
        public string Check(double now)
        {
            lock (_lock)
            {
                double frameGap = now - _frameAt, stepGap = now - _stepAt;
                bool frameStall = frameGap >= FrameStallSec, stepStall = !frameStall && stepGap >= StepStallSec;
                if (!frameStall && !stepStall) return null;
                bool fresh = frameStall ? !_reportedFrameAt.Equals(_frameAt) : !_reportedStepAt.Equals(_stepAt);
                if (!fresh && now - _lastReport < RepeatSec) return null;
                _lastReport = now;
                if (frameStall) _reportedFrameAt = _frameAt; else _reportedStepAt = _stepAt;
                return frameStall
                    ? $"SBSTALL frames: no new frame for {frameGap:0} s (main thread stuck after frame {_frame}); last tour line: {_step}; last log line: {_lastLog}"
                    : $"SBSTALL tour: no tour progress for {stepGap:0} s while frames run (frame {_frame}); last tour line: {_step}; last log line: {_lastLog}";
            }
        }
    }
}
