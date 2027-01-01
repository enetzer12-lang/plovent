using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;

namespace Game.Sandbox.LagSpike
{
    /// <summary>What one process measured, written as JSON when it ends.</summary>
    public static class SpikeStats
    {
        public static readonly List<float> Corrections = new();
        public static readonly List<float> Rtt = new();
        public static long MotorTicks;
        public static long MotorSteps;
        public static long Replays;
        public static long RemoteFrames;
        public static long RemoteJumps;
        public static double RemoteDistance;
        public static int Frames;
        public static int MaxPlayers;
        public static double LocalDistance;
        public static float TopSpeed;
        public static int LineFrames;
        public static int ConnectAttempts;
        public static string MapHash;
        public static int MapVertices;

        [Serializable]
        private sealed class Report
        {
            public string role;
            public int frames;
            public float seconds;
            public int maxPlayers;
            public float meanRtt;
            public double motorMicrosecondsPerStep;
            public double motorStepsPerFrame;
            public double replaysPerFrame;
            public int reconciles;
            public int over1mm;
            public int over1cm;
            public int over10cm;
            public int over1m;
            public float p99Correction;
            public float maxCorrection;
            public long remoteFrames;
            public long remoteJumps;
            public double remoteDistance;
            public double localDistance;
            public float topSpeed;
            public int lineFrames;
            public int connectAttempts;
            public string mapHash;
        }

        public static void Write(string path, string role, float seconds)
        {
            Corrections.Sort();
            float total = 0f;
            Rtt.ForEach(value => total += value);
            int frames = Math.Max(1, Frames);
            var report = new Report
            {
                role = role,
                frames = Frames,
                seconds = seconds,
                maxPlayers = MaxPlayers,
                meanRtt = Rtt.Count > 0 ? total / Rtt.Count : 0f,
                motorMicrosecondsPerStep = MotorTicks * 1e6 / Stopwatch.Frequency / Math.Max(1, MotorSteps),
                motorStepsPerFrame = (double)MotorSteps / frames,
                replaysPerFrame = (double)Replays / frames,
                reconciles = Corrections.Count,
                over1mm = Over(0.001f),
                over1cm = Over(0.01f),
                over10cm = Over(0.1f),
                over1m = Over(1f),
                p99Correction = Corrections.Count > 0 ? Corrections[(int)((Corrections.Count - 1) * 0.99f)] : 0f,
                maxCorrection = Corrections.Count > 0 ? Corrections[^1] : 0f,
                remoteFrames = RemoteFrames,
                remoteJumps = RemoteJumps,
                remoteDistance = RemoteDistance,
                localDistance = LocalDistance,
                topSpeed = TopSpeed,
                lineFrames = LineFrames,
                connectAttempts = ConnectAttempts,
                mapHash = MapHash,
            };
            File.WriteAllText(path, JsonUtility.ToJson(report, true));
        }

        private static int Over(float limit)
        {
            return Corrections.FindAll(value => value > limit).Count;
        }
    }
}
