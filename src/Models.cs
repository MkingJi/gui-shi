using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Win32;
using System.Windows.Forms;

namespace GuiShi
{
    public enum PlanAction
    {
        Shutdown = 0,
        Restart = 1
    }

    public enum RepeatKind
    {
        Once = 0,
        Weekly = 1
    }

    /// <summary>一条关机计划</summary>
    public class Plan
    {
        public string Id { get; set; }
        public int Hour { get; set; }
        public int Minute { get; set; }
        public RepeatKind Kind { get; set; }
        /// <summary>每周重复的星期位掩码，bit0=周一 ... bit6=周日</summary>
        public int DaysMask { get; set; }
        /// <summary>仅一次计划的日期，格式 yyyy-MM-dd</summary>
        public string Date { get; set; }
        public string Name { get; set; }
        public PlanAction Action { get; set; }
        public bool Enabled { get; set; }
        /// <summary>仅一次计划是否已经执行或错过</summary>
        public bool Completed { get; set; }
        /// <summary>最近一次已触发（含取消）的执行时刻键，防止同一时刻重复触发</summary>
        public string LastFiredKey { get; set; }

        public Plan()
        {
            Id = Guid.NewGuid().ToString("N");
            Date = "";
            Name = "";
            LastFiredKey = "";
            Enabled = true;
            Kind = RepeatKind.Weekly;
            DaysMask = 127;
        }

        public Plan Clone()
        {
            return new Plan
            {
                Id = this.Id,
                Hour = this.Hour,
                Minute = this.Minute,
                Kind = this.Kind,
                DaysMask = this.DaysMask,
                Date = this.Date,
                Name = this.Name,
                Action = this.Action,
                Enabled = this.Enabled,
                Completed = this.Completed,
                LastFiredKey = this.LastFiredKey
            };
        }
    }

    public class AppConfig
    {
        public List<Plan> Plans { get; set; }
        /// <summary>执行前提醒秒数：60 / 30 / 10 / 0</summary>
        public int LeadSeconds { get; set; }
        /// <summary>是否临时暂停全部计划</summary>
        public bool PauseAll { get; set; }

        public AppConfig()
        {
            Plans = new List<Plan>();
            LeadSeconds = 60;
            PauseAll = false;
        }
    }

    /// <summary>配置持久化：%APPDATA%\GuiShi\config.ini（轻量文本格式，避免引入 XML 序列化开销）</summary>
    internal static class Store
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public static string DirPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GuiShi"); }
        }

        public static string FilePath
        {
            get { return Path.Combine(DirPath, "config.ini"); }
        }

        public static AppConfig Load()
        {
            AppConfig cfg = new AppConfig();
            try
            {
                if (!File.Exists(FilePath)) return cfg;
                string[] lines = File.ReadAllLines(FilePath, Encoding.UTF8);
                Plan cur = null;
                bool inPlan = false;
                foreach (string raw in lines)
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                    if (line.StartsWith("[") && line.EndsWith("]"))
                    {
                        string sec = line.Substring(1, line.Length - 2).Trim().ToLowerInvariant();
                        if (sec == "plan")
                        {
                            if (cur != null) cfg.Plans.Add(cur);
                            cur = new Plan();
                            inPlan = true;
                        }
                        else
                        {
                            if (cur != null) { cfg.Plans.Add(cur); cur = null; }
                            inPlan = false;
                        }
                        continue;
                    }
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim();
                    if (inPlan && cur != null)
                    {
                        if (key == "id") cur.Id = val;
                        else if (key == "hour") cur.Hour = ParseInt(val, 0);
                        else if (key == "minute") cur.Minute = ParseInt(val, 0);
                        else if (key == "kind") cur.Kind = val.Equals("Once", StringComparison.OrdinalIgnoreCase) ? RepeatKind.Once : RepeatKind.Weekly;
                        else if (key == "days") cur.DaysMask = ParseInt(val, 127);
                        else if (key == "date") cur.Date = val;
                        else if (key == "name") cur.Name = Unescape(val);
                        else if (key == "action") cur.Action = val.Equals("Restart", StringComparison.OrdinalIgnoreCase) ? PlanAction.Restart : PlanAction.Shutdown;
                        else if (key == "enabled") cur.Enabled = val == "1";
                        else if (key == "completed") cur.Completed = val == "1";
                        else if (key == "lastfired") cur.LastFiredKey = val;
                    }
                    else
                    {
                        if (key == "lead") cfg.LeadSeconds = ParseInt(val, 60);
                        else if (key == "pauseall") cfg.PauseAll = val == "1";
                    }
                }
                if (cur != null) cfg.Plans.Add(cur);
            }
            catch
            {
                return new AppConfig();
            }

            if (cfg.LeadSeconds != 0 && cfg.LeadSeconds != 10 && cfg.LeadSeconds != 30 && cfg.LeadSeconds != 60)
                cfg.LeadSeconds = 60;
            for (int i = 0; i < cfg.Plans.Count; i++)
            {
                Plan p = cfg.Plans[i];
                if (p == null) { cfg.Plans.RemoveAt(i--); continue; }
                if (string.IsNullOrEmpty(p.Id)) p.Id = Guid.NewGuid().ToString("N");
                if (p.Name == null) p.Name = "";
                if (p.Date == null) p.Date = "";
                if (p.LastFiredKey == null) p.LastFiredKey = "";
                p.Hour = ((p.Hour % 24) + 24) % 24;
                p.Minute = ((p.Minute % 60) + 60) % 60;
                p.DaysMask &= 127;
            }
            return cfg;
        }

        public static void Save(AppConfig cfg)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# GuiShi config");
            sb.AppendLine("[settings]");
            sb.AppendLine("lead=" + cfg.LeadSeconds.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("pauseAll=" + (cfg.PauseAll ? "1" : "0"));
            foreach (Plan p in cfg.Plans)
            {
                sb.AppendLine();
                sb.AppendLine("[plan]");
                sb.AppendLine("id=" + (p.Id ?? ""));
                sb.AppendLine("hour=" + p.Hour.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("minute=" + p.Minute.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("kind=" + p.Kind);
                sb.AppendLine("days=" + p.DaysMask.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("date=" + (p.Date ?? ""));
                sb.AppendLine("name=" + Escape(p.Name ?? ""));
                sb.AppendLine("action=" + p.Action);
                sb.AppendLine("enabled=" + (p.Enabled ? "1" : "0"));
                sb.AppendLine("completed=" + (p.Completed ? "1" : "0"));
                sb.AppendLine("lastFired=" + (p.LastFiredKey ?? ""));
            }
            Directory.CreateDirectory(DirPath);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), Utf8NoBom);
            if (File.Exists(FilePath))
                File.Replace(tmp, FilePath, null);
            else
                File.Move(tmp, FilePath);
        }

        private static int ParseInt(string s, int fallback)
        {
            int v;
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
            return fallback;
        }

        private static string Escape(string s)
        {
            return s.Replace("\\", "\\\\").Replace("\r", "\\r").Replace("\n", "\\n");
        }

        private static string Unescape(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    if (n == 'n') sb.Append('\n');
                    else if (n == 'r') sb.Append('\r');
                    else if (n == '\\') sb.Append('\\');
                    else { sb.Append('\\'); sb.Append(n); }
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }

    /// <summary>开机自启动：当前用户 Run 注册表项，无需管理员权限</summary>
    internal static class AutoStartManager
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "GuiShiAutoShutdown";

        public static string ExpectedCommand
        {
            get { return "\"" + Application.ExecutablePath + "\" --minimized"; }
        }

        public static bool IsEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
            {
                if (key == null) return false;
                return key.GetValue(ValueName) as string != null;
            }
        }

        /// <summary>程序被移动位置后，如果已启用自启动则同步新的可执行文件路径</summary>
        public static void SyncPathIfEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
            {
                if (key == null) return;
                string current = key.GetValue(ValueName) as string;
                if (current == null) return;
                string expected = ExpectedCommand;
                if (!string.Equals(current, expected, StringComparison.Ordinal))
                    key.SetValue(ValueName, expected, RegistryValueKind.String);
            }
        }

        public static void SetEnabled(bool enabled)
        {
            if (enabled)
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    key.SetValue(ValueName, ExpectedCommand, RegistryValueKind.String);
                }
            }
            else
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key != null)
                        key.DeleteValue(ValueName, false);
                }
            }
        }
    }

    /// <summary>计划时间计算与文案</summary>
    internal static class ScheduleMath
    {
        /// <summary>允许的迟到宽限秒数（系统休眠唤醒或计时器抖动时仍能触发）</summary>
        public const int GraceSeconds = 20;

        public static string MakeKey(DateTime dt)
        {
            return dt.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture);
        }

        public static bool TryGetOnceDateTime(Plan p, out DateTime dt)
        {
            dt = DateTime.MinValue;
            DateTime d;
            if (!DateTime.TryParseExact(p.Date ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                return false;
            dt = d.AddHours(p.Hour).AddMinutes(p.Minute);
            return true;
        }

        public static DayOfWeek DayOfWeekForBit(int bit)
        {
            // bit0=周一 ... bit5=周六, bit6=周日
            return bit == 6 ? DayOfWeek.Sunday : (DayOfWeek)(bit + 1);
        }

        public static bool DayEnabled(int mask, DayOfWeek day)
        {
            int bit = day == DayOfWeek.Sunday ? 6 : ((int)day - 1);
            return (mask & (1 << bit)) != 0;
        }

        public static int BitForDay(DayOfWeek day)
        {
            return day == DayOfWeek.Sunday ? 6 : ((int)day - 1);
        }

        public static DateTime? FindOccurrence(Plan p, DateTime now, bool forScheduling)
        {
            if (p == null || !p.Enabled || p.Completed) return null;

            if (p.Kind == RepeatKind.Once)
            {
                DateTime dt;
                if (!TryGetOnceDateTime(p, out dt)) return null;
                if (MakeKey(dt) == p.LastFiredKey) return null;
                if (forScheduling)
                {
                    if (dt.AddSeconds(GraceSeconds) >= now) return dt;
                    return null;
                }
                return dt > now ? (DateTime?)dt : null;
            }

            for (int i = 0; i <= 7; i++)
            {
                DateTime day = now.Date.AddDays(i);
                if (!DayEnabled(p.DaysMask, day.DayOfWeek)) continue;
                DateTime dt = day.AddHours(p.Hour).AddMinutes(p.Minute);
                if (MakeKey(dt) == p.LastFiredKey) continue;
                if (forScheduling)
                {
                    if (dt.AddSeconds(GraceSeconds) >= now) return dt;
                }
                else
                {
                    if (dt > now) return dt;
                }
            }
            return null;
        }

        /// <summary>找出所有启用计划中最早的下一次执行</summary>
        public static bool TryFindNext(AppConfig cfg, DateTime now, out Plan plan, out DateTime occurrence)
        {
            plan = null;
            occurrence = DateTime.MaxValue;
            if (cfg == null || cfg.Plans == null) return false;
            foreach (Plan p in cfg.Plans)
            {
                if (!p.Enabled || p.Completed) continue;
                DateTime? occ = FindOccurrence(p, now, false);
                if (occ.HasValue && occ.Value < occurrence)
                {
                    occurrence = occ.Value;
                    plan = p;
                }
            }
            return plan != null;
        }

        public static int DaysCount(int mask)
        {
            int n = 0;
            for (int i = 0; i < 7; i++) if ((mask & (1 << i)) != 0) n++;
            return n;
        }
    }

    /// <summary>与界面相关的中文文案格式化</summary>
    internal static class Texts
    {
        public static readonly string[] WeekdayChars = { "一", "二", "三", "四", "五", "六", "日" };

        public static string ActionVerb(PlanAction action)
        {
            return action == PlanAction.Restart ? "重启" : "关机";
        }

        public static string PlanDefaultTitle(PlanAction action)
        {
            return action == PlanAction.Restart ? "自动重启" : "自动关机";
        }

        public static string AlertTitle(PlanAction action)
        {
            return action == PlanAction.Restart ? "即将自动重启" : "即将自动关机";
        }

        public static string ExecuteNowText(PlanAction action)
        {
            return action == PlanAction.Restart ? "立即重启" : "立即关机";
        }

        public static string WeekdayFull(DayOfWeek d)
        {
            switch (d)
            {
                case DayOfWeek.Monday: return "周一";
                case DayOfWeek.Tuesday: return "周二";
                case DayOfWeek.Wednesday: return "周三";
                case DayOfWeek.Thursday: return "周四";
                case DayOfWeek.Friday: return "周五";
                case DayOfWeek.Saturday: return "周六";
                default: return "周日";
            }
        }

        public static string DateFull(DateTime d, bool withWeekday)
        {
            string s = d.Month + "月" + d.Day + "日";
            if (d.Year != DateTime.Now.Year) s = d.Year + "年" + s;
            if (withWeekday) s += " " + WeekdayFull(d.DayOfWeek);
            return s;
        }

        public static string DateFullWithYear(DateTime d)
        {
            return d.Year + "年" + d.Month + "月" + d.Day + "日 " + WeekdayFull(d.DayOfWeek);
        }

        public static string CompactDate(DateTime d)
        {
            string s = d.Month + "月" + d.Day + "日 " + WeekdayFull(d.DayOfWeek);
            if (d.Year != DateTime.Now.Year) s = d.Year + "年" + s;
            return s;
        }

        public static string RelativeDay(DateTime date, DateTime now)
        {
            int diff = (date.Date - now.Date).Days;
            if (diff == 0) return "今天";
            if (diff == 1) return "明天";
            if (diff == 2) return "后天";
            return CompactDate(date);
        }

        public static string RepeatShort(Plan p)
        {
            if (p.Kind == RepeatKind.Once)
            {
                DateTime dt;
                if (ScheduleMath.TryGetOnceDateTime(p, out dt))
                    return "仅一次 · " + CompactDate(dt);
                return "仅一次";
            }
            if (p.DaysMask == 127) return "每天";
            if (p.DaysMask == 31) return "工作日";
            if (p.DaysMask == 96) return "周末";
            if (p.DaysMask == 0) return "未设置重复日";
            string s = "每周";
            bool first = true;
            for (int i = 0; i < 7; i++)
            {
                if ((p.DaysMask & (1 << i)) == 0) continue;
                if (!first) s += "、";
                s += WeekdayChars[i];
                first = false;
            }
            return s;
        }

        public static string RepeatLong(int mask)
        {
            if (mask == 127) return "每天到点执行一次";
            if (mask == 31) return "周一至周五到点执行";
            if (mask == 96) return "周六、周日到点执行";
            string s = "";
            for (int i = 0; i < 7; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                if (s.Length > 0) s += "、";
                s += "周" + WeekdayChars[i];
            }
            return s + " 到点执行";
        }

        public static string OnceDateText(DateTime d, DateTime now)
        {
            string s = DateFullWithYear(d);
            int diff = (d.Date - now.Date).Days;
            if (diff == 0) s += " · 今天";
            else if (diff == 1) s += " · 明天";
            return s;
        }
    }
}
