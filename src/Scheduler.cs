using System;

namespace GuiShi
{
    /// <summary>
    /// 计划调度核心：每 500ms 由主窗口驱动，判断是否有计划进入提醒窗口
    /// </summary>
    internal sealed class Scheduler
    {
        private readonly AppConfig _config;

        /// <summary>参数：计划、计划执行时刻、提前提醒秒数</summary>
        public event Action<Plan, DateTime, int> Due;

        /// <summary>计划状态发生变化（例如一次性计划已错过而自动结束）</summary>
        public event Action StateChanged;

        /// <summary>提醒窗口打开期间暂停扫描，避免同时弹出多个提醒</summary>
        public bool Hold { get; set; }

        public Scheduler(AppConfig config)
        {
            _config = config;
        }

        public void Tick(DateTime now)
        {
            if (Hold || _config.PauseAll) return;
            int lead = _config.LeadSeconds;
            Plan[] snapshot = _config.Plans.ToArray();

            foreach (Plan p in snapshot)
            {
                if (!p.Enabled || p.Completed) continue;

                DateTime? active = ScheduleMath.FindOccurrence(p, now, true);
                if (!active.HasValue)
                {
                    // 一次性计划已经超出宽限时间仍未触发：视为已结束，避免以后突然执行
                    if (p.Kind == RepeatKind.Once)
                    {
                        DateTime dt;
                        if (ScheduleMath.TryGetOnceDateTime(p, out dt) &&
                            ScheduleMath.MakeKey(dt) != p.LastFiredKey)
                        {
                            p.Completed = true;
                            p.Enabled = false;
                            Action handler = StateChanged;
                            if (handler != null) handler();
                        }
                    }
                    continue;
                }

                if (now >= active.Value.AddSeconds(-lead))
                {
                    p.LastFiredKey = ScheduleMath.MakeKey(active.Value);
                    if (p.Kind == RepeatKind.Once)
                    {
                        p.Completed = true;
                        p.Enabled = false;
                    }
                    Action<Plan, DateTime, int> handler = Due;
                    if (handler != null) handler(p, active.Value, lead);
                    return;
                }
            }
        }
    }
}
