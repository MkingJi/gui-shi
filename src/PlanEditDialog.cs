using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GuiShi
{
    /// <summary>新建 / 编辑计划弹窗：时间、重复规律、名称与执行动作</summary>
    internal sealed class PlanEditDialog : Form
    {
        private const float W = 520f;
        private const float H = 606f;
        private const float Radius = 18f;
        private const float PadX = 28f;
        private const float ContentW = 464f;

        // 时间选择器几何
        private const float HourCx = 206f;
        private const float MinuteCx = 314f;
        private const float ColonCx = 260f;
        private const float PillW = 86.4f;

        // 固定控件区域
        private static readonly RectangleF CloseRect = new RectangleF(W - 24f - 32f, 14f, 32f, 32f);
        private static readonly RectangleF TimeCard = new RectangleF(28f, 102f, 464f, 134f);
        private static readonly RectangleF DateRect = new RectangleF(28f, 322f, 464f, 46f);
        private static readonly RectangleF NameBoxRect = new RectangleF(28f, 404f, 464f, 42f);
        private static readonly RectangleF ActionGroup = new RectangleF(328f, 462f, 164f, 36f);
        private static readonly RectangleF DeleteRect = new RectangleF(28f, 538f, 108f, 40f);
        private static readonly RectangleF CancelRect = new RectangleF(260f, 538f, 88f, 40f);
        private static readonly RectangleF SaveRect = new RectangleF(360f, 538f, 132f, 40f);
        private static readonly RectangleF CalRect = new RectangleF(156f, 64f, 336f, 304f);

        private readonly Plan _source;
        private readonly bool _isNew;

        private int _hour;
        private int _minute;
        private int _repeatIndex; // 0 仅一次, 1 每天, 2 工作日, 3 周末, 4 自定义
        private int _customMask = 127;
        private DateTime _date;
        private PlanAction _action = PlanAction.Shutdown;
        private int _focusSeg = 0;

        private bool _calendarOpen;
        private DateTime _calMonth;
        private DateTime? _hoverCalDate;

        private bool _confirmDelete;
        private bool _editingName;
        private string _nameText = "";

        // 悬浮状态
        private bool _hoverClose;
        private bool _hoverHourUp, _hoverHourDown, _hoverMinUp, _hoverMinDown;
        private bool _hoverHourCol, _hoverMinCol;
        private int _hoverPill = -1;
        private int _hoverWeekday = -1;
        private bool _hoverDate;
        private int _hoverAction = -1;
        private bool _hoverSave, _hoverCancel, _hoverDelete;
        private bool _hoverCalPrev, _hoverCalNext;

        private readonly TextBox _txtName;
        private readonly FocusSink _focusSink;

        /// <summary>不可见的焦点承载控件：弹窗打开时让键盘焦点落在表单上而不是名称输入框</summary>
        private sealed class FocusSink : Control
        {
            public FocusSink()
            {
                SetStyle(ControlStyles.Selectable, true);
                TabStop = false;
            }
        }

        public Plan Result { get; private set; }
        public bool Deleted { get; private set; }

        public PlanEditDialog(Plan existing, DateTime now, Rectangle ownerBounds)
        {
            _source = existing;
            _isNew = existing == null;

            if (existing == null)
            {
                _hour = 23;
                _minute = 0;
                _repeatIndex = 1;
                _customMask = 127;
                _action = PlanAction.Shutdown;
                _date = NextFutureDate(_hour, _minute);
            }
            else
            {
                _hour = existing.Hour;
                _minute = existing.Minute;
                _action = existing.Action;
                if (existing.Kind == RepeatKind.Once)
                {
                    _repeatIndex = 0;
                    DateTime d;
                    if (DateTime.TryParseExact(existing.Date ?? "", "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                            System.Globalization.DateTimeStyles.None, out d))
                        _date = d.Date;
                    else
                        _date = DateTime.Today;
                }
                else
                {
                    _customMask = existing.DaysMask == 0 ? 127 : existing.DaysMask;
                    if (existing.DaysMask == 127) _repeatIndex = 1;
                    else if (existing.DaysMask == 31) _repeatIndex = 2;
                    else if (existing.DaysMask == 96) _repeatIndex = 3;
                    else _repeatIndex = 4;
                    _date = NextFutureDate(_hour, _minute);
                }
            }
            if (_repeatIndex == 0) NormalizeOnceDate();
            _calMonth = new DateTime(_date.Year, _date.Month, 1);

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = Theme.Bg;
            Font = Theme.Ui(13f);
            Text = _isNew ? "归时 · 新建计划" : "归时 · 编辑计划";

            ClientSize = new Size(Theme.Px(W), Theme.Px(H));
            Region = new Region(Theme.RoundRect(new RectangleF(0f, 0f, ClientSize.Width, ClientSize.Height), Radius * Theme.Scale));

            Rectangle wa = Screen.FromRectangle(ownerBounds).WorkingArea;
            int x = ownerBounds.Left + (ownerBounds.Width - Width) / 2;
            int y = ownerBounds.Top + (ownerBounds.Height - Height) / 2;
            if (x < wa.Left) x = wa.Left;
            if (y < wa.Top) y = wa.Top;
            if (x + Width > wa.Right) x = wa.Right - Width;
            if (y + Height > wa.Bottom) y = wa.Bottom - Height;
            Location = new Point(x, y);

            _txtName = new TextBox();
            _txtName.BorderStyle = BorderStyle.None;
            _txtName.BackColor = Theme.Surface2;
            _txtName.ForeColor = Theme.Text;
            _txtName.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Regular, GraphicsUnit.Point);
            _txtName.MaxLength = 24;
            _txtName.TabStop = false;
            _nameText = existing == null ? "" : (existing.Name ?? "");
            _txtName.Text = _nameText;
            _txtName.Visible = false;
            _txtName.Enter += delegate
            {
                if (_calendarOpen) { _calendarOpen = false; }
                _hoverCalDate = null;
                Invalidate();
            };
            _txtName.TextChanged += delegate
            {
                _nameText = _txtName.Text;
                if (_confirmDelete) { _confirmDelete = false; }
            };
            _txtName.Leave += delegate
            {
                if (_editingName) CommitNameEdit();
            };
            Controls.Add(_txtName);

            _focusSink = new FocusSink();
            _focusSink.BackColor = Theme.Bg;
            _focusSink.SetBounds(0, 0, 1, 1);
            Controls.Add(_focusSink);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= NativeMethods.CS_DROPSHADOW;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            PlaceTextBox();
            NativeMethods.SetCueBanner(_txtName.Handle, "例如：夜间自动关机");
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ActiveControl = _focusSink;
            _focusSink.Focus();
        }

        /// <summary>进入名称编辑：此时才显示原生输入框并聚焦</summary>
        private void BeginNameEdit()
        {
            if (_editingName) return;
            _confirmDelete = false;
            _editingName = true;
            _txtName.Text = _nameText;
            _txtName.Visible = true;
            _txtName.BringToFront();
            PlaceTextBox();
            _txtName.Focus();
            _txtName.SelectionStart = _txtName.TextLength;
            Invalidate();
        }

        /// <summary>结束名称编辑：把输入内容写回草稿并隐藏原生输入框</summary>
        private void CommitNameEdit()
        {
            if (!_editingName) return;
            _nameText = _txtName.Text;
            _editingName = false;
            if (_txtName.Visible) _txtName.Visible = false;
            Invalidate();
        }

        private void PlaceTextBox()
        {
            int boxTop = Theme.Px(404f);
            int boxH = Theme.Px(42f);
            int h = _txtName.Height;
            _txtName.SetBounds(Theme.Px(PadX + 14f), boxTop + (boxH - h) / 2 - Theme.Px(1f), Theme.Px(ContentW - 28f), h);
        }

        private static DateTime NextFutureDate(int hour, int minute)
        {
            DateTime today = DateTime.Today;
            DateTime cand = today.AddHours(hour).AddMinutes(minute);
            return cand > DateTime.Now ? today : today.AddDays(1);
        }

        /// <summary>仅一次计划必须位于未来：时间或日期变化后自动把今天调整到明天</summary>
        private void NormalizeOnceDate()
        {
            if (_repeatIndex != 0) return;
            DateTime today = DateTime.Today;
            if (_date < today) _date = today;
            if (_date == today && today.AddHours(_hour).AddMinutes(_minute) <= DateTime.Now)
                _date = today.AddDays(1);
        }

        private int MaskForIndex(int idx)
        {
            if (idx == 1) return 127;
            if (idx == 2) return 31;
            if (idx == 3) return 96;
            if (idx == 4) return _customMask;
            return 0;
        }

        private DateTime? TryGetOnceDate()
        {
            return _repeatIndex == 0 ? (DateTime?)_date.Date : null;
        }

        private static bool In(RectangleF r, PointF p)
        {
            return p.X >= r.X && p.X <= r.Right && p.Y >= r.Y && p.Y <= r.Bottom;
        }

        private PointF ToLogical(MouseEventArgs e)
        {
            return new PointF(e.X / Theme.Scale, e.Y / Theme.Scale);
        }

        // 几何辅助
        private static RectangleF PillRect(int i)
        {
            return new RectangleF(PadX + i * (PillW + 8f), 274f, PillW, 34f);
        }

        private static RectangleF WeekdayRect(int i)
        {
            float total = 7 * 40f + 6 * 10f;
            float startX = PadX + (ContentW - total) / 2f;
            return new RectangleF(startX + i * 50f, 325f, 40f, 40f);
        }

        private static RectangleF ActionHitRect(int i)
        {
            return new RectangleF(328f + i * 82f, 462f, 82f, 36f);
        }

        private static RectangleF ActionInnerRect(int i)
        {
            return new RectangleF(331f + i * 81f, 465f, 77f, 30f);
        }

        private RectangleF HourUpRect() { return new RectangleF(HourCx - 40f, 104f, 80f, 32f); }
        private RectangleF HourDownRect() { return new RectangleF(HourCx - 40f, 197f, 80f, 36f); }
        private RectangleF MinUpRect() { return new RectangleF(MinuteCx - 40f, 104f, 80f, 32f); }
        private RectangleF MinDownRect() { return new RectangleF(MinuteCx - 40f, 197f, 80f, 36f); }
        private RectangleF HourColRect() { return new RectangleF(HourCx - 48f, 106f, 96f, 126f); }
        private RectangleF MinColRect() { return new RectangleF(MinuteCx - 48f, 106f, 96f, 126f); }

        private static RectangleF CalPrevRect() { return new RectangleF(CalRect.Right - 84f, CalRect.Y + 10f, 32f, 32f); }
        private static RectangleF CalNextRect() { return new RectangleF(CalRect.Right - 44f, CalRect.Y + 10f, 32f, 32f); }
        private static float CalColW() { return (CalRect.Width - 24f) / 7f; }

        private static RectangleF CalDayCellRect(int row, int col)
        {
            float cw = CalColW();
            return new RectangleF(CalRect.X + 12f + col * cw, CalRect.Y + 80f + row * 35f, cw, 35f);
        }

        private DateTime? CalDateAt(PointF p)
        {
            if (p.X < CalRect.X + 12f || p.X > CalRect.Right - 12f) return null;
            if (p.Y < CalRect.Y + 80f || p.Y > CalRect.Y + 80f + 6 * 35f) return null;
            float cw = CalColW();
            int col = (int)((p.X - (CalRect.X + 12f)) / cw);
            int row = (int)((p.Y - (CalRect.Y + 80f)) / 35f);
            if (col < 0 || col > 6 || row < 0 || row > 5) return null;
            DateTime first = new DateTime(_calMonth.Year, _calMonth.Month, 1);
            int offset = ((int)first.DayOfWeek + 6) % 7;
            int day = row * 7 + col - offset + 1;
            int dim = DateTime.DaysInMonth(_calMonth.Year, _calMonth.Month);
            if (day < 1 || day > dim) return null;
            return new DateTime(_calMonth.Year, _calMonth.Month, day);
        }

        private bool CellSelectable(DateTime date)
        {
            return date.Date.AddHours(_hour).AddMinutes(_minute) > DateTime.Now;
        }

        private bool CanCalPrev()
        {
            DateTime minMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            return _calMonth > minMonth;
        }

        private void ReleaseTextFocus()
        {
            if (_editingName) CommitNameEdit();
            if (ActiveControl != _focusSink)
            {
                ActiveControl = _focusSink;
                if (Visible) _focusSink.Focus();
            }
        }

        private void AdjustHour(int delta)
        {
            _hour = ((_hour + delta) % 24 + 24) % 24;
            OnTimeChanged();
        }

        private void AdjustMinute(int delta)
        {
            _minute = ((_minute + delta) % 60 + 60) % 60;
            OnTimeChanged();
        }

        private void OnTimeChanged()
        {
            NormalizeOnceDate();
            _confirmDelete = false;
            Invalidate();
        }

        private void SetRepeat(int idx)
        {
            if (_repeatIndex == idx)
            {
                _confirmDelete = false;
                return;
            }
            _repeatIndex = idx;
            _calendarOpen = false;
            _hoverCalDate = null;
            _confirmDelete = false;
            if (idx == 0) NormalizeOnceDate();
            Invalidate();
        }

        private void ToggleWeekday(int bit)
        {
            int mask = _customMask ^ (1 << bit);
            if (mask == 0) return; // 至少保留一天
            _customMask = mask;
            _confirmDelete = false;
            Invalidate();
        }

        private void OpenCalendar()
        {
            _calendarOpen = true;
            _calMonth = new DateTime(_date.Year, _date.Month, 1);
            _hoverCalDate = null;
            _hoverCalPrev = false;
            _hoverCalNext = false;
            ReleaseTextFocus();
            Invalidate();
        }

        private void CloseCalendar()
        {
            _calendarOpen = false;
            _hoverCalDate = null;
            Invalidate();
        }

        private void SaveAndClose()
        {
            if (_calendarOpen)
            {
                CloseCalendar();
                return;
            }
            Plan result = _source != null ? _source.Clone() : new Plan();
            result.Hour = _hour;
            result.Minute = _minute;
            result.Name = (_editingName ? _txtName.Text : _nameText).Trim();
            result.Action = _action;

            RepeatKind newKind;
            int newMask;
            string newDate;
            if (_repeatIndex == 0)
            {
                NormalizeOnceDate();
                newKind = RepeatKind.Once;
                newMask = 0;
                newDate = _date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            }
            else
            {
                newKind = RepeatKind.Weekly;
                newMask = MaskForIndex(_repeatIndex);
                newDate = "";
            }

            bool scheduleChanged = _source == null ||
                                   _source.Hour != _hour || _source.Minute != _minute ||
                                   _source.Kind != newKind || _source.DaysMask != newMask ||
                                   !string.Equals(_source.Date ?? "", newDate, StringComparison.Ordinal);

            result.Kind = newKind;
            result.DaysMask = newMask;
            result.Date = newDate;
            result.Completed = false;
            if (scheduleChanged || _source == null) result.LastFiredKey = "";
            if (_source == null) result.Enabled = true;
            else if (_source.Completed) result.Enabled = true;
            else result.Enabled = _source.Enabled;

            Result = result;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void DoDelete()
        {
            Deleted = true;
            Result = _source;
            DialogResult = DialogResult.OK;
            Close();
        }

        // 键盘与滚轮
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Escape)
            {
                if (_calendarOpen) CloseCalendar();
                else { DialogResult = DialogResult.Cancel; Close(); }
                return true;
            }
            if (key == Keys.Enter)
            {
                SaveAndClose();
                return true;
            }
            if (key == Keys.Tab && !_calendarOpen)
            {
                if (_editingName) ReleaseTextFocus();
                else BeginNameEdit();
                return true;
            }
            if (!_editingName && !_calendarOpen)
            {
                if (key == Keys.Up)
                {
                    if (_focusSeg == 0) AdjustHour(1); else AdjustMinute(1);
                    return true;
                }
                if (key == Keys.Down)
                {
                    if (_focusSeg == 0) AdjustHour(-1); else AdjustMinute(-1);
                    return true;
                }
                if (key == Keys.Left || key == Keys.Right)
                {
                    _focusSeg = _focusSeg == 0 ? 1 : 0;
                    Invalidate();
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_calendarOpen) return;
            PointF p = ToLogical(e);
            if (p.X < 28f || p.X > 492f || p.Y < 102f || p.Y > 236f) return;
            bool hour = p.X < ColonCx;
            int delta = e.Delta > 0 ? 1 : -1;
            _focusSeg = hour ? 0 : 1;
            ReleaseTextFocus();
            if (hour) AdjustHour(delta); else AdjustMinute(delta);
        }

        // 鼠标处理
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            PointF p = ToLogical(e);
            if (_calendarOpen)
            {
                UpdateCalendarHover(p);
                return;
            }

            bool oldClose = _hoverClose, oldHU = _hoverHourUp, oldHD = _hoverHourDown, oldMU = _hoverMinUp, oldMD = _hoverMinDown;
            bool oldHC = _hoverHourCol, oldMC = _hoverMinCol, oldDate = _hoverDate, oldSave = _hoverSave, oldCancel = _hoverCancel, oldDelete = _hoverDelete;
            int oldPill = _hoverPill, oldWeekday = _hoverWeekday, oldAction = _hoverAction;

            _hoverClose = In(CloseRect, p);
            _hoverHourCol = In(HourColRect(), p);
            _hoverMinCol = In(MinColRect(), p);
            _hoverHourUp = In(HourUpRect(), p);
            _hoverHourDown = In(HourDownRect(), p);
            _hoverMinUp = In(MinUpRect(), p);
            _hoverMinDown = In(MinDownRect(), p);
            _hoverPill = -1;
            for (int i = 0; i < 5; i++) if (In(PillRect(i), p)) { _hoverPill = i; break; }
            _hoverWeekday = -1;
            if (_repeatIndex == 4)
            {
                for (int i = 0; i < 7; i++) if (In(WeekdayRect(i), p)) { _hoverWeekday = i; break; }
            }
            _hoverDate = _repeatIndex == 0 && In(DateRect, p);
            _hoverAction = -1;
            for (int i = 0; i < 2; i++) if (In(ActionHitRect(i), p)) { _hoverAction = i; break; }
            _hoverSave = In(SaveRect, p);
            _hoverCancel = In(CancelRect, p);
            _hoverDelete = _source != null && In(DeleteRect, p);

            bool changed = oldClose != _hoverClose || oldHU != _hoverHourUp || oldHD != _hoverHourDown || oldMU != _hoverMinUp || oldMD != _hoverMinDown ||
                           oldHC != _hoverHourCol || oldMC != _hoverMinCol || oldDate != _hoverDate || oldSave != _hoverSave || oldCancel != _hoverCancel || oldDelete != _hoverDelete ||
                           oldPill != _hoverPill || oldWeekday != _hoverWeekday || oldAction != _hoverAction;
            if (changed)
            {
                UpdateCursor(p);
                Invalidate();
            }
        }

        private void UpdateCalendarHover(PointF p)
        {
            bool inside = In(CalRect, p);
            bool oldPrev = _hoverCalPrev, oldNext = _hoverCalNext;
            DateTime? oldDate = _hoverCalDate;
            _hoverCalPrev = inside && In(CalPrevRect(), p) && CanCalPrev();
            _hoverCalNext = inside && In(CalNextRect(), p);
            _hoverCalDate = null;
            if (inside)
            {
                DateTime? d = CalDateAt(p);
                if (d.HasValue && CellSelectable(d.Value)) _hoverCalDate = d;
            }
            if (oldPrev != _hoverCalPrev || oldNext != _hoverCalNext || oldDate != _hoverCalDate)
            {
                Cursor = (_hoverCalPrev || _hoverCalNext || _hoverCalDate.HasValue) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        private void UpdateCursor(PointF p)
        {
            bool hand = _hoverClose || _hoverHourCol || _hoverMinCol || _hoverPill >= 0 || _hoverWeekday >= 0 || _hoverDate ||
                        _hoverAction >= 0 || _hoverSave || _hoverCancel || _hoverDelete;
            Cursor = hand ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverClose = false;
            _hoverHourUp = _hoverHourDown = _hoverMinUp = _hoverMinDown = false;
            _hoverHourCol = _hoverMinCol = false;
            _hoverPill = -1;
            _hoverWeekday = -1;
            _hoverDate = false;
            _hoverAction = -1;
            _hoverSave = _hoverCancel = _hoverDelete = false;
            _hoverCalPrev = _hoverCalNext = false;
            _hoverCalDate = null;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            PointF p = ToLogical(e);

            if (_calendarOpen)
            {
                HandleCalendarClick(p);
                return;
            }
            if (In(NameBoxRect, p))
            {
                BeginNameEdit();
                return;
            }

            ReleaseTextFocus();

            if (In(CloseRect, p)) { DialogResult = DialogResult.Cancel; Close(); return; }

            if (In(HourUpRect(), p)) { _focusSeg = 0; AdjustHour(1); return; }
            if (In(HourDownRect(), p)) { _focusSeg = 0; AdjustHour(-1); return; }
            if (In(MinUpRect(), p)) { _focusSeg = 1; AdjustMinute(1); return; }
            if (In(MinDownRect(), p)) { _focusSeg = 1; AdjustMinute(-1); return; }
            if (In(HourColRect(), p)) { _focusSeg = 0; Invalidate(); return; }
            if (In(MinColRect(), p)) { _focusSeg = 1; Invalidate(); return; }

            for (int i = 0; i < 5; i++)
            {
                if (In(PillRect(i), p)) { SetRepeat(i); return; }
            }

            if (_repeatIndex == 0 && In(DateRect, p))
            {
                OpenCalendar();
                return;
            }
            if (_repeatIndex == 4)
            {
                for (int i = 0; i < 7; i++)
                {
                    if (In(WeekdayRect(i), p)) { ToggleWeekday(i); return; }
                }
            }

            if (In(ActionHitRect(0), p)) { _action = PlanAction.Shutdown; _confirmDelete = false; Invalidate(); return; }
            if (In(ActionHitRect(1), p)) { _action = PlanAction.Restart; _confirmDelete = false; Invalidate(); return; }

            if (_source != null && In(DeleteRect, p))
            {
                if (_confirmDelete) DoDelete();
                else { _confirmDelete = true; Invalidate(); }
                return;
            }
            if (In(CancelRect, p)) { DialogResult = DialogResult.Cancel; Close(); return; }
            if (In(SaveRect, p)) { SaveAndClose(); return; }

            if (_confirmDelete)
            {
                _confirmDelete = false;
                Invalidate();
            }
        }

        private void HandleCalendarClick(PointF p)
        {
            if (!In(CalRect, p))
            {
                CloseCalendar();
                return;
            }
            if (In(CalPrevRect(), p))
            {
                if (CanCalPrev())
                {
                    _calMonth = _calMonth.AddMonths(-1);
                    UpdateCalendarHover(p);
                    Invalidate();
                }
                return;
            }
            if (In(CalNextRect(), p))
            {
                _calMonth = _calMonth.AddMonths(1);
                UpdateCalendarHover(p);
                Invalidate();
                return;
            }
            DateTime? d = CalDateAt(p);
            if (d.HasValue && CellSelectable(d.Value))
            {
                _date = d.Value.Date;
                NormalizeOnceDate();
                _calMonth = new DateTime(_date.Year, _date.Month, 1);
                _calendarOpen = false;
                _hoverCalDate = null;
                _hoverCalPrev = _hoverCalNext = false;
                _confirmDelete = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        // 绘制
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            Theme.Prepare(g);

            DrawHeader(g);
            DrawTimeSection(g);
            DrawRepeatSection(g);
            DrawDynamicSection(g);
            DrawNameSection(g);
            DrawActionSection(g);
            DrawFooter(g);

            if (_calendarOpen) DrawCalendar(g);

            Theme.StrokeRounded(g, Theme.Border, 1f, new RectangleF(0.5f, 0.5f, W - 1f, H - 1f), Radius);
        }

        private void DrawHeader(Graphics g)
        {
            using (Font titleFont = Theme.Ui(20f, FontStyle.Bold))
            {
                Theme.DrawText(g, _isNew ? "新建计划" : "编辑计划", titleFont, Theme.Text, new RectangleF(28f, 15f, 300f, 34f), Theme.SfLeft);
            }
            using (Font subFont = Theme.Ui(12f))
            {
                Theme.DrawText(g, "设置时间、重复规律与执行动作", subFont, Theme.TextMuted, new RectangleF(28f, 46f, 380f, 20f), Theme.SfLeft);
            }
            if (_hoverClose) Theme.FillRounded(g, Theme.Surface2, CloseRect, 8f);
            Theme.DrawClose(g, CloseRect.X + 16f, CloseRect.Y + 16f, 5.2f, _hoverClose ? Theme.Text : Theme.TextSecondary, 1.8f);
        }

        private void DrawTimeSection(Graphics g)
        {
            using (Font labelFont = Theme.Ui(12f))
            {
                Theme.DrawText(g, "执行时间", labelFont, Theme.TextSecondary, new RectangleF(28f, 80f, 200f, 20f), Theme.SfLeft);
            }

            RectangleF card = TimeCard;
            Theme.FillRounded(g, Theme.Surface, card, 16f);
            bool cardHover = _hoverHourCol || _hoverMinCol || _hoverHourUp || _hoverHourDown || _hoverMinUp || _hoverMinDown;
            Theme.StrokeRounded(g, cardHover ? Theme.BorderStrong : Theme.Border, 1f, card, 16f);

            // 当前聚焦/悬浮的时间列高亮
            if (_focusSeg == 0 || _hoverHourCol)
                Theme.FillRounded(g, Color.FromArgb(_hoverHourCol ? 26 : 15, Theme.Accent), new RectangleF(HourCx - 48f, 112f, 96f, 114f), 16f);
            if (_focusSeg == 1 || _hoverMinCol)
                Theme.FillRounded(g, Color.FromArgb(_hoverMinCol ? 26 : 15, Theme.Accent), new RectangleF(MinuteCx - 48f, 112f, 96f, 114f), 16f);

            using (Font digitFont = Theme.Num(56f, FontStyle.Bold))
            using (Font colonFont = Theme.Num(46f, FontStyle.Bold))
            {
                Theme.DrawText(g, _hour.ToString("00"), digitFont, Theme.Text, new RectangleF(HourCx - 55f, 132f, 110f, 70f), Theme.SfCenter);
                Theme.DrawText(g, ":", colonFont, Theme.TextMuted, new RectangleF(ColonCx - 16f, 130f, 32f, 72f), Theme.SfCenter);
                Theme.DrawText(g, _minute.ToString("00"), digitFont, Theme.Text, new RectangleF(MinuteCx - 55f, 132f, 110f, 70f), Theme.SfCenter);
            }

            // 上下箭头
            Color hu = _hoverHourUp ? Theme.Accent : Theme.TextSecondary;
            Color hd = _hoverHourDown ? Theme.Accent : Theme.TextSecondary;
            Color mu = _hoverMinUp ? Theme.Accent : Theme.TextSecondary;
            Color md = _hoverMinDown ? Theme.Accent : Theme.TextSecondary;
            if (_focusSeg == 0) { if (!_hoverHourDown) hd = Theme.Alpha(Theme.TextSecondary, 200); }
            if (_hoverHourUp) Theme.FillRounded(g, Theme.Alpha(Theme.Accent, 26), HourUpRect(), 10f);
            if (_hoverHourDown) Theme.FillRounded(g, Theme.Alpha(Theme.Accent, 26), HourDownRect(), 10f);
            if (_hoverMinUp) Theme.FillRounded(g, Theme.Alpha(Theme.Accent, 26), MinUpRect(), 10f);
            if (_hoverMinDown) Theme.FillRounded(g, Theme.Alpha(Theme.Accent, 26), MinDownRect(), 10f);
            Theme.DrawChevron(g, HourCx, 121f, 8f, 4.6f, hu, 2.2f, 0);
            Theme.DrawChevron(g, HourCx, 215f, 8f, 4.6f, hd, 2.2f, 2);
            Theme.DrawChevron(g, MinuteCx, 121f, 8f, 4.6f, mu, 2.2f, 0);
            Theme.DrawChevron(g, MinuteCx, 215f, 8f, 4.6f, md, 2.2f, 2);
        }

        private void DrawRepeatSection(Graphics g)
        {
            using (Font labelFont = Theme.Ui(12f))
            {
                Theme.DrawText(g, "重复规律", labelFont, Theme.TextSecondary, new RectangleF(28f, 250f, 200f, 20f), Theme.SfLeft);
            }
            string[] labels = { "仅一次", "每天", "工作日", "周末", "自定义" };
            using (Font pillFont = Theme.Ui(13f, FontStyle.Bold))
            using (Font pillFontNormal = Theme.Ui(13f))
            {
                for (int i = 0; i < 5; i++)
                {
                    RectangleF r = PillRect(i);
                    bool active = _repeatIndex == i;
                    if (active)
                    {
                        Theme.FillRounded(g, Theme.Accent, r, 10f);
                        Theme.DrawText(g, labels[i], pillFont, Theme.AccentInk, r, Theme.SfCenter);
                    }
                    else
                    {
                        bool hover = _hoverPill == i;
                        Theme.FillRounded(g, hover ? Theme.SurfaceHover : Theme.Surface2, r, 10f);
                        Theme.StrokeRounded(g, hover ? Theme.BorderStrong : Theme.Border, 1f, r, 10f);
                        Theme.DrawText(g, labels[i], pillFontNormal, hover ? Theme.Text : Theme.TextSecondary, r, Theme.SfCenter);
                    }
                }
            }
        }

        private void DrawDynamicSection(Graphics g)
        {
            if (_repeatIndex == 0)
            {
                RectangleF r = DateRect;
                bool hot = _hoverDate || _calendarOpen;
                Theme.FillRounded(g, hot ? Theme.SurfaceHover : Theme.Surface2, r, 12f);
                Theme.StrokeRounded(g, hot ? Theme.Alpha(Theme.Accent, 160) : Theme.Border, 1f, r, 12f);
                Theme.DrawCalendar(g, 48f, 345f, 17f, hot ? Theme.Accent : Theme.TextSecondary);
                using (Font dateFont = Theme.Ui(14f, FontStyle.Bold))
                {
                    Theme.DrawText(g, Texts.OnceDateText(_date, DateTime.Now), dateFont, Theme.Text,
                        new RectangleF(68f, 322f, 330f, 46f), Theme.SfLeft);
                }
                using (Font hintFont = Theme.Ui(12f))
                {
                    Theme.DrawText(g, "更换日期", hintFont, hot ? Theme.Accent : Theme.TextMuted,
                        new RectangleF(392f, 322f, 72f, 46f), Theme.SfRight);
                }
                Theme.DrawChevron(g, 476f, 345f, 4.2f, 4.2f, hot ? Theme.Accent : Theme.TextMuted, 1.8f, 2);
            }
            else if (_repeatIndex == 4)
            {
                for (int i = 0; i < 7; i++)
                {
                    RectangleF r = WeekdayRect(i);
                    bool active = (_customMask & (1 << i)) != 0;
                    bool hover = _hoverWeekday == i;
                    if (active)
                    {
                        Theme.FillRounded(g, hover ? Theme.AccentHover : Theme.Accent, r, 20f);
                    }
                    else
                    {
                        Theme.FillRounded(g, hover ? Theme.SurfaceHover : Theme.Surface2, r, 20f);
                        Theme.StrokeRounded(g, hover ? Theme.BorderStrong : Theme.Border, 1f, r, 20f);
                    }
                    using (Font dayFont = Theme.Ui(13f, FontStyle.Bold))
                    {
                        Theme.DrawText(g, Texts.WeekdayChars[i], dayFont, active ? Theme.AccentInk : (hover ? Theme.Text : Theme.TextSecondary), r, Theme.SfCenter);
                    }
                }
            }
            else
            {
                RectangleF strip = new RectangleF(28f, 324f, 464f, 38f);
                Theme.FillRounded(g, Theme.Surface, strip, 10f);
                Theme.StrokeRounded(g, Theme.BorderSoft, 1f, strip, 10f);
                using (Font stripFont = Theme.Ui(12.5f))
                {
                    Theme.DrawText(g, Texts.RepeatLong(MaskForIndex(_repeatIndex)), stripFont, Theme.TextSecondary, strip, Theme.SfCenter);
                }
            }
        }

        private void DrawNameSection(Graphics g)
        {
            using (Font labelFont = Theme.Ui(12f))
            {
                Theme.DrawText(g, "计划名称（可选）", labelFont, Theme.TextSecondary, new RectangleF(28f, 382f, 300f, 20f), Theme.SfLeft);
            }
            RectangleF box = NameBoxRect;
            Theme.FillRounded(g, Theme.Surface2, box, 10f);
            Theme.StrokeRounded(g, _editingName ? Theme.Alpha(Theme.Accent, 180) : Theme.Border, 1f, box, 10f);
            if (!_editingName)
            {
                using (Font nameFont = Theme.Ui(14f))
                {
                    if (_nameText.Length > 0)
                        Theme.DrawText(g, _nameText, nameFont, Theme.Text, new RectangleF(42f, 404f, 434f, 42f), Theme.SfLeft);
                    else
                        Theme.DrawText(g, "例如：夜间自动关机", nameFont, Theme.TextMuted, new RectangleF(42f, 404f, 434f, 42f), Theme.SfLeft);
                }
            }
        }

        private void DrawActionSection(Graphics g)
        {
            using (Font labelFont = Theme.Ui(13f))
            {
                Theme.DrawText(g, "到点后执行", labelFont, Theme.TextSecondary, new RectangleF(28f, 468f, 200f, 24f), Theme.SfLeft);
            }
            Theme.FillRounded(g, Theme.Surface2, ActionGroup, 10f);
            Theme.StrokeRounded(g, Theme.Border, 1f, ActionGroup, 10f);

            using (Font segFont = Theme.Ui(13f, FontStyle.Bold))
            {
                for (int i = 0; i < 2; i++)
                {
                    PlanAction a = (PlanAction)i;
                    bool active = _action == a;
                    RectangleF inner = ActionInnerRect(i);
                    if (active)
                    {
                        Theme.FillRounded(g, Theme.Accent, inner, 8f);
                        Theme.DrawText(g, Texts.ActionVerb(a), segFont, Theme.AccentInk, inner, Theme.SfCenter);
                    }
                    else
                    {
                        if (_hoverAction == i) Theme.FillRounded(g, Theme.SurfaceHover, inner, 8f);
                        Theme.DrawText(g, Texts.ActionVerb(a), segFont, _hoverAction == i ? Theme.Text : Theme.TextSecondary, inner, Theme.SfCenter);
                    }
                }
            }
        }

        private void DrawFooter(Graphics g)
        {
            using (Pen line = new Pen(Theme.BorderSoft, 1f))
            {
                g.DrawLine(line, 28f, 522f, W - 28f, 522f);
            }

            if (_source != null)
            {
                if (_hoverDelete || _confirmDelete)
                    Theme.FillRounded(g, _confirmDelete ? Theme.DangerSoft : Color.FromArgb(38, Theme.Danger), DeleteRect, 11f);
                using (Font delFont = Theme.Ui(13f, FontStyle.Bold))
                {
                    Theme.DrawText(g, _confirmDelete ? "确认删除？" : "删除计划", delFont, Theme.Danger, DeleteRect, Theme.SfCenter);
                }
            }
            else
            {
                using (Font hint = Theme.Ui(12f))
                {
                    Theme.DrawText(g, "计划保存在本机，可随时调整", hint, Theme.TextMuted, new RectangleF(28f, 538f, 220f, 40f), Theme.SfLeft);
                }
            }

            using (Font btnFont = Theme.Ui(13.5f, FontStyle.Bold))
            {
                Theme.FillRounded(g, _hoverCancel ? Theme.SurfaceHover : Theme.Surface2, CancelRect, 11f);
                Theme.StrokeRounded(g, _hoverCancel ? Theme.BorderStrong : Theme.Border, 1f, CancelRect, 11f);
                Theme.DrawText(g, "取消", btnFont, Theme.Text, CancelRect, Theme.SfCenter);

                Theme.FillRounded(g, _hoverSave ? Theme.AccentHover : Theme.Accent, SaveRect, 11f);
                Theme.DrawText(g, _isNew ? "创建计划" : "保存修改", btnFont, Theme.AccentInk, SaveRect, Theme.SfCenter);
            }
        }

        private void DrawCalendar(Graphics g)
        {
            RectangleF cal = CalRect;
            // 多层柔和阴影
            for (int i = 5; i >= 1; i--)
            {
                RectangleF sh = RectangleF.Inflate(cal, i * 1.2f, i * 1.2f);
                sh.Offset(0f, 2.2f);
                Theme.FillRounded(g, Color.FromArgb(16, 0, 0, 0), sh, 16f + i);
            }
            Theme.FillRounded(g, Color.FromArgb(25, 41, 36), cal, 14f);
            Theme.StrokeRounded(g, Theme.BorderStrong, 1f, cal, 14f);

            using (Font monthFont = Theme.Ui(14f, FontStyle.Bold))
            {
                Theme.DrawText(g, _calMonth.Year + "年" + _calMonth.Month + "月", monthFont, Theme.Text,
                    new RectangleF(cal.X + 18f, cal.Y + 10f, 190f, 32f), Theme.SfLeft);
            }
            if (_hoverCalPrev) Theme.FillRounded(g, Theme.SurfaceActive, CalPrevRect(), 8f);
            if (_hoverCalNext) Theme.FillRounded(g, Theme.SurfaceActive, CalNextRect(), 8f);
            Theme.DrawChevron(g, CalPrevRect().X + 16f, CalPrevRect().Y + 16f, 4.2f, 8.2f,
                CanCalPrev() ? (_hoverCalPrev ? Theme.Text : Theme.TextSecondary) : Color.FromArgb(72, 92, 84), 2f, 3);
            Theme.DrawChevron(g, CalNextRect().X + 16f, CalNextRect().Y + 16f, 4.2f, 8.2f,
                _hoverCalNext ? Theme.Text : Theme.TextSecondary, 2f, 1);

            using (Font wdFont = Theme.Ui(12f))
            {
                float cw = CalColW();
                for (int c = 0; c < 7; c++)
                {
                    RectangleF r = new RectangleF(cal.X + 12f + c * cw, cal.Y + 47f, cw, 24f);
                    Theme.DrawText(g, Texts.WeekdayChars[c], wdFont, Theme.TextMuted, r, Theme.SfCenter);
                }
            }

            DateTime first = new DateTime(_calMonth.Year, _calMonth.Month, 1);
            int offset = ((int)first.DayOfWeek + 6) % 7;
            int dim = DateTime.DaysInMonth(_calMonth.Year, _calMonth.Month);
            for (int day = 1; day <= dim; day++)
            {
                int index = offset + day - 1;
                int row = index / 7;
                int col = index % 7;
                DateTime d = new DateTime(_calMonth.Year, _calMonth.Month, day);
                RectangleF cell = CalDayCellRect(row, col);
                float ccx = cell.X + cell.Width / 2f;
                float ccy = cell.Y + cell.Height / 2f;
                bool selected = d.Date == _date.Date;
                bool selectable = CellSelectable(d);
                bool isToday = d.Date == DateTime.Today;
                bool hover = selectable && _hoverCalDate.HasValue && _hoverCalDate.Value.Date == d.Date;

                if (selected)
                {
                    using (SolidBrush b = new SolidBrush(Theme.Accent))
                    {
                        g.FillEllipse(b, ccx - 15f, ccy - 15f, 30f, 30f);
                    }
                }
                else if (hover)
                {
                    using (SolidBrush b = new SolidBrush(Theme.SurfaceActive))
                    {
                        g.FillEllipse(b, ccx - 15f, ccy - 15f, 30f, 30f);
                    }
                }
                else if (isToday)
                {
                    using (Pen p = new Pen(Theme.Alpha(Theme.Accent, 150), 1.2f))
                    {
                        g.DrawEllipse(p, ccx - 15f, ccy - 15f, 30f, 30f);
                    }
                }

                Color textColor;
                if (selected) textColor = Theme.AccentInk;
                else if (!selectable) textColor = Color.FromArgb(66, 84, 77);
                else if (isToday) textColor = Theme.Accent;
                else textColor = hover ? Theme.Text : Theme.TextSecondary;

                using (Font dayFont = Theme.Ui(12.5f, (selected || isToday || hover) ? FontStyle.Bold : FontStyle.Regular))
                {
                    Theme.DrawText(g, day.ToString(), dayFont, textColor, cell, Theme.SfCenter);
                }
            }
        }
    }
}
