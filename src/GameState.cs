using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;

namespace NeonPulse
{
    public enum GameMode
    {
        Endless = 0,
        DailySeed = 1,
        Blitz60 = 2
    }

    public enum GamePhase
    {
        Title = 0,
        Playing = 1,
        Paused = 2,
        GameOver = 3
    }

    public class NeonTheme
    {
        public string Id;
        public string Name;
        public string UnlockHint;
        public Color BgTop;
        public Color BgBottom;
        public Color GridColor;
        public Color Primary;
        public Color Secondary;
        public Color Gold;
    }

    public class PlayerStats
    {
        public int BestEndless = 0;
        public int BestDaily = 0;
        public string BestDailyDate = "";
        public int BestBlitz = 0;
        public int MaxComboEver = 0;
        public double LongestRunSec = 0;
        public int TotalRuns = 0;
        public int TotalNearMisses = 0;
        public int TotalOrbs = 0;
        public string SelectedTheme = "cyber";
        public bool Muted = false;

        public bool IsThemeUnlocked(string id)
        {
            if (id == "cyber") return true;
            if (id == "solar") return Math.Max(BestEndless, Math.Max(BestDaily, BestBlitz)) >= 1500;
            if (id == "venom") return MaxComboEver >= 8;
            if (id == "ultra") return LongestRunSec >= 60.0;
            return false;
        }
    }

    public static class ThemeCatalog
    {
        public static readonly NeonTheme[] All = new NeonTheme[]
        {
            new NeonTheme {
                Id = "cyber", Name = "Cyber Cyan", UnlockHint = "Starter theme",
                BgTop = Color.FromArgb(10, 12, 24), BgBottom = Color.FromArgb(24, 14, 44),
                GridColor = Color.FromArgb(72, 255, 46, 147), Primary = Color.FromArgb(0, 229, 255),
                Secondary = Color.FromArgb(255, 46, 147), Gold = Color.FromArgb(255, 214, 64)
            },
            new NeonTheme {
                Id = "solar", Name = "Solar Flare", UnlockHint = "Unlock: 1,500+ score",
                BgTop = Color.FromArgb(20, 10, 14), BgBottom = Color.FromArgb(46, 16, 18),
                GridColor = Color.FromArgb(80, 255, 110, 40), Primary = Color.FromArgb(255, 196, 48),
                Secondary = Color.FromArgb(255, 64, 96), Gold = Color.FromArgb(255, 240, 140)
            },
            new NeonTheme {
                Id = "venom", Name = "Toxic Venom", UnlockHint = "Unlock: 8x combo",
                BgTop = Color.FromArgb(8, 18, 16), BgBottom = Color.FromArgb(12, 38, 28),
                GridColor = Color.FromArgb(75, 0, 255, 150), Primary = Color.FromArgb(56, 255, 152),
                Secondary = Color.FromArgb(0, 200, 255), Gold = Color.FromArgb(220, 255, 80)
            },
            new NeonTheme {
                Id = "ultra", Name = "Ultraviolet", UnlockHint = "Unlock: Survive 60s",
                BgTop = Color.FromArgb(12, 10, 28), BgBottom = Color.FromArgb(34, 18, 62),
                GridColor = Color.FromArgb(85, 178, 102, 255), Primary = Color.FromArgb(196, 132, 255),
                Secondary = Color.FromArgb(90, 236, 255), Gold = Color.FromArgb(255, 210, 120)
            }
        };

        public static NeonTheme GetById(string id)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Id == id) return All[i];
            }
            return All[0];
        }
    }

    public static class StatsStore
    {
        public static string GetStatsFilePath()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GrafiGrow", "NeonPulse"
            );
            return Path.Combine(dir, "stats.ini");
        }

        public static PlayerStats Load(string customPath)
        {
            PlayerStats st = new PlayerStats();
            string path = string.IsNullOrEmpty(customPath) ? GetStatsFilePath() : customPath;
            try
            {
                if (!File.Exists(path)) return st;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = raw.Substring(0, eq).Trim();
                    string v = raw.Substring(eq + 1).Trim();
                    if (k == "BestEndless") int.TryParse(v, out st.BestEndless);
                    else if (k == "BestDaily") int.TryParse(v, out st.BestDaily);
                    else if (k == "BestDailyDate") st.BestDailyDate = v;
                    else if (k == "BestBlitz") int.TryParse(v, out st.BestBlitz);
                    else if (k == "MaxComboEver") int.TryParse(v, out st.MaxComboEver);
                    else if (k == "LongestRunSec") double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out st.LongestRunSec);
                    else if (k == "TotalRuns") int.TryParse(v, out st.TotalRuns);
                    else if (k == "TotalNearMisses") int.TryParse(v, out st.TotalNearMisses);
                    else if (k == "TotalOrbs") int.TryParse(v, out st.TotalOrbs);
                    else if (k == "SelectedTheme") st.SelectedTheme = v;
                    else if (k == "Muted") bool.TryParse(v, out st.Muted);
                }

                string today = DateTime.Now.ToString("yyyyMMdd");
                if (st.BestDailyDate != today)
                {
                    st.BestDaily = 0;
                    st.BestDailyDate = today;
                }
            }
            catch { }
            return st;
        }

        public static void Save(PlayerStats st, string customPath)
        {
            string path = string.IsNullOrEmpty(customPath) ? GetStatsFilePath() : customPath;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("BestEndless=" + st.BestEndless);
                sb.AppendLine("BestDaily=" + st.BestDaily);
                sb.AppendLine("BestDailyDate=" + (st.BestDailyDate ?? DateTime.Now.ToString("yyyyMMdd")));
                sb.AppendLine("BestBlitz=" + st.BestBlitz);
                sb.AppendLine("MaxComboEver=" + st.MaxComboEver);
                sb.AppendLine("LongestRunSec=" + st.LongestRunSec.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
                sb.AppendLine("TotalRuns=" + st.TotalRuns);
                sb.AppendLine("TotalNearMisses=" + st.TotalNearMisses);
                sb.AppendLine("TotalOrbs=" + st.TotalOrbs);
                sb.AppendLine("SelectedTheme=" + (st.SelectedTheme ?? "cyber"));
                sb.AppendLine("Muted=" + st.Muted.ToString());
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }
    }
}
