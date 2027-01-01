using System;
using System.Collections.Generic;

namespace Game.Autoplay
{
    /// <summary>One measured target. <c>tools/devlib/playtest.py</c> reads these field names.</summary>
    [Serializable]
    public sealed class AutoplayCheck
    {
        public string route;
        public string name;
        public float value;
        public float min;
        public float max;
        public string unit;
        public bool passed;
    }

    [Serializable]
    public sealed class AutoplayReport
    {
        public List<string> routes = new();
        public List<AutoplayCheck> checks = new();
        public List<string> errors = new();
        public List<string> screenshots = new();
    }
}
