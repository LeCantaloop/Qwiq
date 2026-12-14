using System;
using System.Diagnostics;

namespace Qwiq.Tests.Common
{
    public static class Clock
    {
        public static long GetTimestamp() => Stopwatch.GetTimestamp();

        public static TimeSpan GetTimeSpan(long start, long stop)
        {
            return GetTimeSpan(start, stop, Stopwatch.Frequency);
        }

        private static TimeSpan GetTimeSpan(long start, long stop, long frequency)
        {
            var seconds = 1.0d * Math.Max(0L, stop - start) / frequency;
            var ticks = (long)Math.Round(seconds * 10000000d);
            return TimeSpan.FromTicks(ticks);
        }
    }
}