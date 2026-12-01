using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace DeskMemoWallpaper
{
    public class RightCalendarPanel : Grid
    {
        private readonly AppData _data;
        private readonly Action _saveCallback;
        private readonly Action _todoRefreshCallback;
        private readonly Action _selectedDateChangedCallback;
        private readonly Action _pulseCallback;
        private ThemePalette _palette;

        private DateTime _displayMonth;
        private DateTime _selectedDate;

        // UI Elements
        private Border _calendarCard;
        private TextBlock _topWeekdayText;
        private TextBlock _topBigDayText;
        private TextBlock _monthTitleText;
        private Button _prevMonthBtn;
        private Button _todayBtn;
        private Button _nextMonthBtn;
        private UniformGrid _weekHeaderGrid;
        private UniformGrid _daysGrid;

        // Agenda card below month grid (inside same sleek container or split)
        private Border _agendaCard;
        private TextBlock _agendaDateTitle;
        private TextBlock _agendaCountText;
        private Border _timeInputBorder;
        private TextBox _timeInputBox;
        private TextBlock _timePlaceholder;
        private Border _eventInputBorder;
        private TextBox _eventInputBox;
        private TextBlock _eventPlaceholder;
        private Button _addEventBtn;
        private StackPanel _colorPickerPanel;
        private StackPanel _agendaListPanel;
        private string _selectedColorKey = "red";

        private static readonly string[] WeekdayNamesZh = { "星期日", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六" };
        private static readonly string[] ShortWeeksSun = { "日", "一", "二", "三", "四", "五", "六" };
        private static readonly string[] ShortWeeksMon = { "一", "二", "三", "四", "五", "六", "日" };
        private static readonly string[] ColorKeys = { "red", "orange", "blue", "green", "purple" };

        public DateTime SelectedDate
        {
            get { return _selectedDate; }
        }

        public RightCalendarPanel(
            AppData data,
            ThemePalette palette,
            Action saveCallback,
            Action todoRefreshCallback,
            Action selectedDateChangedCallback,
            Action pulseCallback)
        {
            _data = data;
            _palette = palette;
            _saveCallback = saveCallback;
            _todoRefreshCallback = todoRefreshCallback;
            _selectedDateChangedCallback = selectedDateChangedCallback;
            _pulseCallback = pulseCallback;

            _selectedDate = DateTime.Today;
            _displayMonth = new DateTime(_selectedDate.Year, _selectedDate.Month, 1);

            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // iPhone Calendar Month Widget
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(14) });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Agenda & Day Notes

            BuildCalendarCard();
            BuildAgendaCard();

            SetRow(_calendarCard, 0);
            SetRow(_agendaCard, 2);
            Children.Add(_calendarCard);
            Children.Add(_agendaCard);

            ApplyTheme(palette);
        }

        private void BuildCalendarCard()
        {
            _calendarCard = new Border
            {
                CornerRadius = new CornerRadius(24),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(18, 16, 18, 14),
                Effect = ThemeManager.CreateCardShadow()
            };

            StackPanel root = new StackPanel();

            // iPhone-style top widget header
            Grid topBar = new Grid { Margin = new Thickness(2, 0, 2, 12) };
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel leftBigDate = new StackPanel();
            _topWeekdayText = new TextBlock
            {
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold
            };
            _topBigDayText = new TextBlock
            {
                FontFamily = ThemeManager.DisplayFont,
                FontSize = 38,
                FontWeight = FontWeights.Bold,
                LineHeight = 40,
                Margin = new Thickness(0, -2, 0, 0)
            };
            leftBigDate.Children.Add(_topWeekdayText);
            leftBigDate.Children.Add(_topBigDayText);
            Grid.SetColumn(leftBigDate, 0);

            StackPanel rightControls = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            _monthTitleText = new TextBlock
            {
                FontFamily = ThemeManager.DisplayFont,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 0, 0, 6)
            };
            StackPanel navRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            _prevMonthBtn = ThemeManager.CreateFlatButton("‹", Brushes.Transparent, Brushes.Gray, 15, new Thickness(9, 2, 9, 3), 9);
            _prevMonthBtn.FontWeight = FontWeights.Bold;
            _prevMonthBtn.Margin = new Thickness(0, 0, 4, 0);
            _prevMonthBtn.Click += delegate
            {
                _displayMonth = _displayMonth.AddMonths(-1);
                RefreshCalendar();
            };

            _todayBtn = ThemeManager.CreateFlatButton("今天", Brushes.Transparent, Brushes.Gray, 11.5, new Thickness(10, 4, 10, 4), 9);
            _todayBtn.FontWeight = FontWeights.SemiBold;
            _todayBtn.Margin = new Thickness(0, 0, 4, 0);
            _todayBtn.Click += delegate
            {
                _selectedDate = DateTime.Today;
                _displayMonth = new DateTime(_selectedDate.Year, _selectedDate.Month, 1);
                RefreshCalendar();
                RefreshAgenda();
                _selectedDateChangedCallback();
            };

            _nextMonthBtn = ThemeManager.CreateFlatButton("›", Brushes.Transparent, Brushes.Gray, 15, new Thickness(9, 2, 9, 3), 9);
            _nextMonthBtn.FontWeight = FontWeights.Bold;
            _nextMonthBtn.Click += delegate
            {
                _displayMonth = _displayMonth.AddMonths(1);
                RefreshCalendar();
            };

            navRow.Children.Add(_prevMonthBtn);
            navRow.Children.Add(_todayBtn);
            navRow.Children.Add(_nextMonthBtn);
            rightControls.Children.Add(_monthTitleText);
            rightControls.Children.Add(navRow);
            Grid.SetColumn(rightControls, 1);

            topBar.Children.Add(leftBigDate);
            topBar.Children.Add(rightControls);
            root.Children.Add(topBar);

            // Weekday header
            _weekHeaderGrid = new UniformGrid { Columns = 7, Margin = new Thickness(0, 0, 0, 6) };
            root.Children.Add(_weekHeaderGrid);

            // Month days grid (6x7)
            _daysGrid = new UniformGrid { Columns = 7, Rows = 6 };
            root.Children.Add(_daysGrid);

            _calendarCard.Child = root;
        }

        private void BuildAgendaCard()
        {
            _agendaCard = new Border
            {
                CornerRadius = new CornerRadius(24),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(18, 15, 18, 14),
                Effect = ThemeManager.CreateCardShadow()
            };

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Add event
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Agenda list

            DockPanel header = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            _agendaDateTitle = new TextBlock
            {
                FontFamily = ThemeManager.DisplayFont,
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(_agendaDateTitle, Dock.Left);

            _agendaCountText = new TextBlock
            {
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 11.5,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(_agendaCountText, Dock.Right);

            header.Children.Add(_agendaDateTitle);
            header.Children.Add(_agendaCountText);
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // Add Event Area
            StackPanel addWrap = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            Grid row1 = new Grid();
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _timeInputBorder = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 6, 8, 6)
            };
            Grid timeGrid = new Grid();
            _timePlaceholder = new TextBlock
            {
                Text = "時間",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            _timeInputBox = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 12,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _timeInputBox.TextChanged += delegate
            {
                _timePlaceholder.Visibility = string.IsNullOrEmpty(_timeInputBox.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            timeGrid.Children.Add(_timePlaceholder);
            timeGrid.Children.Add(_timeInputBox);
            _timeInputBorder.Child = timeGrid;
            Grid.SetColumn(_timeInputBorder, 0);

            _eventInputBorder = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 6, 10, 6)
            };
            Grid evGrid = new Grid();
            _eventPlaceholder = new TextBlock
            {
                Text = "新增當日行程或記事...",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            _eventInputBox = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 12.5,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _eventInputBox.TextChanged += delegate
            {
                _eventPlaceholder.Visibility = string.IsNullOrEmpty(_eventInputBox.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            _eventInputBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    AddEventFromInput();
                    e.Handled = true;
                }
            };
            evGrid.Children.Add(_eventPlaceholder);
            evGrid.Children.Add(_eventInputBox);
            _eventInputBorder.Child = evGrid;
            Grid.SetColumn(_eventInputBorder, 2);

            _addEventBtn = ThemeManager.CreateFlatButton("＋", Brushes.Red, Brushes.White, 13.5, new Thickness(10, 3, 10, 4), 10);
            _addEventBtn.FontWeight = FontWeights.Bold;
            _addEventBtn.Margin = new Thickness(6, 0, 0, 0);
            _addEventBtn.Click += delegate { AddEventFromInput(); };
            Grid.SetColumn(_addEventBtn, 3);

            row1.Children.Add(_timeInputBorder);
            row1.Children.Add(_eventInputBorder);
            row1.Children.Add(_addEventBtn);

            StackPanel colorRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 7, 0, 0) };
            colorRow.Children.Add(new TextBlock
            {
                Text = "標籤：",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = Brushes.Gray
            });
            _colorPickerPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            colorRow.Children.Add(_colorPickerPanel);

            addWrap.Children.Add(row1);
            addWrap.Children.Add(colorRow);
            Grid.SetRow(addWrap, 1);
            root.Children.Add(addWrap);

            ScrollViewer sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            _agendaListPanel = new StackPanel { Margin = new Thickness(0, 0, 4, 0) };
            sv.Content = _agendaListPanel;
            Grid.SetRow(sv, 2);
            root.Children.Add(sv);

            _agendaCard.Child = root;
        }

        public void ApplyTheme(ThemePalette p)
        {
            _palette = p;
            bool bl = p.Borderless;
            bool lg = p.IsLiquidGlass;

            if (!lg)
            {
                ThemeManager.ClearInnerGlassBevel(_calendarCard);
                ThemeManager.ClearInnerGlassBevel(_agendaCard);
            }

            if (lg)
            {
                ThemeManager.ApplyLiquidGlass(_calendarCard, p, 26, new Thickness(18, 15, 18, 14), false);
                ThemeManager.ApplyLiquidGlass(_agendaCard, p, 26, new Thickness(18, 15, 18, 13), false);
                ThemeManager.ApplyLiquidGlass(_timeInputBorder, p, 12, new Thickness(8, 6, 8, 6), true);
                ThemeManager.ApplyLiquidGlass(_eventInputBorder, p, 12, new Thickness(10, 6, 10, 6), true);
            }
            else if (bl)
            {
                _calendarCard.Background = Brushes.Transparent;
                _calendarCard.BorderThickness = new Thickness(0);
                _calendarCard.CornerRadius = new CornerRadius(0);
                _calendarCard.Padding = new Thickness(4, 2, 4, 8);
                _calendarCard.Effect = null;

                _agendaCard.Background = Brushes.Transparent;
                _agendaCard.BorderThickness = new Thickness(0, 1, 0, 0);
                _agendaCard.BorderBrush = p.Hairline;
                _agendaCard.CornerRadius = new CornerRadius(0);
                _agendaCard.Padding = new Thickness(4, 14, 4, 4);
                _agendaCard.Effect = null;

                _timeInputBorder.Background = Brushes.Transparent;
                _timeInputBorder.CornerRadius = new CornerRadius(0);
                _timeInputBorder.BorderThickness = new Thickness(0, 0, 0, 1);
                _timeInputBorder.BorderBrush = p.Hairline;
                _timeInputBorder.Padding = new Thickness(2, 6, 2, 6);

                _eventInputBorder.Background = Brushes.Transparent;
                _eventInputBorder.CornerRadius = new CornerRadius(0);
                _eventInputBorder.BorderThickness = new Thickness(0, 0, 0, 1);
                _eventInputBorder.BorderBrush = p.Hairline;
                _eventInputBorder.Padding = new Thickness(2, 6, 2, 6);
            }
            else
            {
                _calendarCard.Background = p.CardBg;
                _calendarCard.BorderBrush = p.CardBorder;
                _calendarCard.BorderThickness = new Thickness(1);
                _calendarCard.CornerRadius = new CornerRadius(24);
                _calendarCard.Padding = new Thickness(18, 16, 18, 14);
                _calendarCard.Effect = ThemeManager.CreateCardShadow();

                _agendaCard.Background = p.CardBg;
                _agendaCard.BorderBrush = p.CardBorder;
                _agendaCard.BorderThickness = new Thickness(1);
                _agendaCard.CornerRadius = new CornerRadius(24);
                _agendaCard.Padding = new Thickness(18, 15, 18, 14);
                _agendaCard.Effect = ThemeManager.CreateCardShadow();

                _timeInputBorder.Background = p.InputBg;
                _timeInputBorder.BorderBrush = p.InputBorder;
                _timeInputBorder.CornerRadius = new CornerRadius(12);
                _timeInputBorder.BorderThickness = new Thickness(1);
                _timeInputBorder.Padding = new Thickness(8, 6, 8, 6);

                _eventInputBorder.Background = p.InputBg;
                _eventInputBorder.BorderBrush = p.InputBorder;
                _eventInputBorder.CornerRadius = new CornerRadius(12);
                _eventInputBorder.BorderThickness = new Thickness(1);
                _eventInputBorder.Padding = new Thickness(10, 6, 10, 6);
            }

            _topWeekdayText.Foreground = p.IosRed;
            _topBigDayText.Foreground = p.TextPrimary;
            _monthTitleText.Foreground = p.TextPrimary;

            _prevMonthBtn.Background = p.PillBg;
            _prevMonthBtn.Foreground = p.TextPrimary;
            _todayBtn.Background = p.PillBg;
            _todayBtn.Foreground = p.IosRed;
            _nextMonthBtn.Background = p.PillBg;
            _nextMonthBtn.Foreground = p.TextPrimary;

            _agendaDateTitle.Foreground = p.TextPrimary;
            _agendaCountText.Foreground = p.TextMuted;

            _timeInputBox.Foreground = p.TextPrimary;
            _timeInputBox.CaretBrush = p.TextPrimary;
            _timePlaceholder.Foreground = p.TextMuted;

            _eventInputBox.Foreground = p.TextPrimary;
            _eventInputBox.CaretBrush = p.TextPrimary;
            _eventPlaceholder.Foreground = p.TextMuted;

            _addEventBtn.Background = p.IosRed;
            _addEventBtn.Foreground = Brushes.White;

            RefreshColorPicker();
            RefreshCalendar();
            RefreshAgenda();
        }

        private void RefreshColorPicker()
        {
            if (_palette == null) return;
            _colorPickerPanel.Children.Clear();
            foreach (string key in ColorKeys)
            {
                string captured = key;
                bool active = _selectedColorKey == captured;
                SolidColorBrush brush = ThemeManager.GetTagBrush(_palette, captured);
                Border ring = new Border
                {
                    Width = 18,
                    Height = 18,
                    CornerRadius = new CornerRadius(9),
                    Margin = new Thickness(0, 0, 6, 0),
                    BorderThickness = new Thickness(active ? 2 : 0),
                    BorderBrush = _palette.TextPrimary,
                    Padding = new Thickness(2),
                    Cursor = Cursors.Hand
                };
                Border dot = new Border
                {
                    CornerRadius = new CornerRadius(7),
                    Background = brush
                };
                ring.Child = dot;
                ring.MouseLeftButtonUp += delegate
                {
                    _selectedColorKey = captured;
                    RefreshColorPicker();
                };
                _colorPickerPanel.Children.Add(ring);
            }
        }

        public void RefreshCalendar()
        {
            if (_palette == null) return;

            // Update iOS Top Header (always highlights Today or SelectedDate)
            DateTime today = DateTime.Today;
            _topWeekdayText.Text = string.Format("{0} · {1}月", WeekdayNamesZh[(int)today.DayOfWeek], today.Month);
            _topBigDayText.Text = today.Day.ToString();
            _monthTitleText.Text = string.Format("{0}年 {1}月", _displayMonth.Year, _displayMonth.Month);

            // Weekday header
            _weekHeaderGrid.Children.Clear();
            bool monFirst = _data.Settings.FirstDayMonday;
            string[] headers = monFirst ? ShortWeeksMon : ShortWeeksSun;
            for (int i = 0; i < 7; i++)
            {
                bool isWeekend = monFirst ? (i >= 5) : (i == 0 || i == 6);
                _weekHeaderGrid.Children.Add(new TextBlock
                {
                    Text = headers[i],
                    FontFamily = ThemeManager.PrimaryFont,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Foreground = isWeekend ? _palette.IosRed : _palette.TextMuted
                });
            }

            // Build 42 day cells
            _daysGrid.Children.Clear();
            int firstDow = (int)_displayMonth.DayOfWeek;
            int offset = monFirst ? ((firstDow + 6) % 7) : firstDow;
            DateTime gridStart = _displayMonth.AddDays(-offset);

            for (int i = 0; i < 42; i++)
            {
                DateTime cellDate = gridStart.AddDays(i);
                string dateKey = cellDate.ToString("yyyy-MM-dd");
                bool inMonth = cellDate.Month == _displayMonth.Month;
                bool isToday = cellDate.Date == today;
                bool isSelected = cellDate.Date == _selectedDate.Date;

                List<CalendarEvent> dayEvents = _data.Events.Where(delegate(CalendarEvent ev) { return ev.Date == dateKey; }).ToList();
                List<TodoItem> dayTodos = _data.Todos.Where(delegate(TodoItem t) { return t.CoversDate(dateKey) && !t.IsCompleted; }).ToList();

                Border cellOuter = new Border
                {
                    Height = 42,
                    Margin = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand
                };
                if (isSelected && !isToday)
                {
                    cellOuter.Background = _palette.SelectedDayBg;
                }

                StackPanel cellStack = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };

                Border circle = new Border
                {
                    Width = 26,
                    Height = 26,
                    CornerRadius = new CornerRadius(13),
                    Background = isToday ? _palette.IosRed : Brushes.Transparent,
                    HorizontalAlignment = HorizontalAlignment.Center
                };

                TextBlock num = new TextBlock
                {
                    Text = cellDate.Day.ToString(),
                    FontFamily = ThemeManager.PrimaryFont,
                    FontSize = 13,
                    FontWeight = (isToday || isSelected) ? FontWeights.Bold : FontWeights.Medium,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                if (isToday)
                    num.Foreground = Brushes.White;
                else if (!inMonth)
                    num.Foreground = _palette.TextMuted;
                else if (isSelected)
                    num.Foreground = _palette.IosBlue;
                else
                    num.Foreground = _palette.TextPrimary;

                if (!inMonth) num.Opacity = 0.58;
                circle.Child = num;
                cellStack.Children.Add(circle);

                // Row 1: uniform circular event/single-todo dots (max 3, centered)
                StackPanel dots = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Height = 5,
                    Margin = new Thickness(0, 2, 0, 0)
                };
                int dotCount = 0;
                foreach (CalendarEvent ev in dayEvents)
                {
                    if (dotCount >= 3) break;
                    dots.Children.Add(new Border
                    {
                        Width = 4.5,
                        Height = 4.5,
                        CornerRadius = new CornerRadius(2.25),
                        Background = ThemeManager.GetTagBrush(_palette, ev.ColorKey),
                        Margin = new Thickness(1.5, 0, 1.5, 0)
                    });
                    dotCount++;
                }
                bool hasRangeTodo = dayTodos.Any(delegate(TodoItem t) { return t.HasDateRange(); });
                bool hasSingleTodo = dayTodos.Any(delegate(TodoItem t) { return !t.HasDateRange(); });
                if (hasSingleTodo && dotCount < 3)
                {
                    dots.Children.Add(new Border
                    {
                        Width = 4.5,
                        Height = 4.5,
                        CornerRadius = new CornerRadius(2.25),
                        Background = _palette.IosOrange,
                        Margin = new Thickness(1.5, 0, 1.5, 0)
                    });
                }
                cellStack.Children.Add(dots);

                // Row 2: centered thin underline for multi-day date-range todos
                Border rangeBar = new Border
                {
                    Width = 18,
                    Height = 2.5,
                    CornerRadius = new CornerRadius(1.25),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 2, 0, 0),
                    Background = hasRangeTodo ? _palette.IosOrange : Brushes.Transparent,
                    Opacity = 0.85
                };
                cellStack.Children.Add(rangeBar);

                cellOuter.Child = cellStack;

                DateTime capturedDate = cellDate;
                cellOuter.MouseLeftButtonUp += delegate
                {
                    _selectedDate = capturedDate;
                    if (capturedDate.Month != _displayMonth.Month || capturedDate.Year != _displayMonth.Year)
                        _displayMonth = new DateTime(capturedDate.Year, capturedDate.Month, 1);
                    RefreshCalendar();
                    RefreshAgenda();
                    _selectedDateChangedCallback();
                };

                _daysGrid.Children.Add(cellOuter);
            }
        }

        private void AddEventFromInput()
        {
            string title = (_eventInputBox.Text ?? "").Trim();
            if (string.IsNullOrEmpty(title)) return;

            string time = (_timeInputBox.Text ?? "").Trim();
            _data.Events.Add(new CalendarEvent
            {
                Date = _selectedDate.ToString("yyyy-MM-dd"),
                Time = time,
                Title = title,
                ColorKey = _selectedColorKey
            });

            _eventInputBox.Text = "";
            _timeInputBox.Text = "";
            _saveCallback();
            RefreshCalendar();
            RefreshAgenda();
            if (_pulseCallback != null) _pulseCallback();
        }

        public void RefreshAgenda()
        {
            if (_palette == null) return;
            _agendaListPanel.Children.Clear();

            string dateKey = _selectedDate.ToString("yyyy-MM-dd");
            string rel = "";
            if (_selectedDate.Date == DateTime.Today) rel = " (今天)";
            else if (_selectedDate.Date == DateTime.Today.AddDays(1)) rel = " (明天)";
            else if (_selectedDate.Date == DateTime.Today.AddDays(-1)) rel = " (昨天)";

            _agendaDateTitle.Text = string.Format("{0}月{1}日 {2}{3}",
                _selectedDate.Month, _selectedDate.Day, WeekdayNamesZh[(int)_selectedDate.DayOfWeek], rel);

            List<CalendarEvent> events = _data.Events
                .Where(delegate(CalendarEvent ev) { return ev.Date == dateKey; })
                .OrderBy(delegate(CalendarEvent ev) { return string.IsNullOrEmpty(ev.Time) ? "99:99" : ev.Time; })
                .ToList();

            List<TodoItem> todos = _data.Todos
                .Where(delegate(TodoItem t) { return t.CoversDate(dateKey); })
                .OrderBy(delegate(TodoItem t) { return t.IsCompleted ? 1 : 0; })
                .ToList();

            _agendaCountText.Text = string.Format("{0} 行程 · {1} 待辦", events.Count, todos.Count);

            if (events.Count == 0 && todos.Count == 0)
            {
                _agendaListPanel.Children.Add(new TextBlock
                {
                    Text = "這一天尚無行程或待辦，可在上方新增",
                    FontFamily = ThemeManager.PrimaryFont,
                    FontSize = 12.5,
                    Foreground = _palette.TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 26, 0, 26)
                });
                return;
            }

            foreach (CalendarEvent ev in events)
            {
                _agendaListPanel.Children.Add(CreateEventRow(ev));
            }

            if (todos.Count > 0)
            {
                _agendaListPanel.Children.Add(new TextBlock
                {
                    Text = "當日待辦連動",
                    FontFamily = ThemeManager.PrimaryFont,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _palette.TextMuted,
                    Margin = new Thickness(2, 8, 0, 5)
                });
                foreach (TodoItem t in todos)
                {
                    _agendaListPanel.Children.Add(CreateLinkedTodoRow(t));
                }
            }
        }

        private UIElement CreateEventRow(CalendarEvent ev)
        {
            bool bl = _palette.Borderless;
            bool lg = _palette.IsLiquidGlass;
            Border row = new Border
            {
                CornerRadius = new CornerRadius(bl ? 8 : 13),
                Background = bl ? Brushes.Transparent : _palette.CardSubBg,
                BorderThickness = bl ? new Thickness(0, 0, 0, 1) : new Thickness(0),
                BorderBrush = bl ? _palette.Divider : Brushes.Transparent,
                Padding = bl ? new Thickness(4, 8, 4, 8) : new Thickness(10, 8, 8, 8),
                Margin = bl ? new Thickness(0, 0, 0, 2) : new Thickness(0, 0, 0, 6)
            };
            if (lg)
            {
                ThemeManager.ApplyLiquidGlass(row, _palette, 13, new Thickness(10, 8, 8, 8), true);
                row.MouseEnter += delegate { row.Background = _palette.HoverBg; };
                row.MouseLeave += delegate { row.Background = _palette.GlassSubFill; };
            }
            else if (bl)
            {
                row.MouseEnter += delegate { row.Background = _palette.HoverBg; };
                row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
            }

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border bar = new Border
            {
                Width = 4,
                CornerRadius = new CornerRadius(2),
                Background = ThemeManager.GetTagBrush(_palette, ev.ColorKey),
                Margin = new Thickness(0, 2, 10, 2)
            };
            Grid.SetColumn(bar, 0);

            StackPanel content = new StackPanel { Cursor = Cursors.Hand };
            if (!string.IsNullOrEmpty(ev.Time))
            {
                content.Children.Add(new TextBlock
                {
                    Text = ev.Time,
                    FontFamily = ThemeManager.PrimaryFont,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = ThemeManager.GetTagBrush(_palette, ev.ColorKey)
                });
            }
            TextBlock title = new TextBlock
            {
                Text = ev.Title,
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Foreground = ev.IsDone ? _palette.TextMuted : _palette.TextPrimary,
                TextDecorations = ev.IsDone ? TextDecorations.Strikethrough : null
            };
            content.Children.Add(title);
            content.MouseLeftButtonUp += delegate
            {
                ev.IsDone = !ev.IsDone;
                ev.Touch();
                _saveCallback();
                RefreshAgenda();
            };
            Grid.SetColumn(content, 1);

            Button delBtn = ThemeManager.CreateFlatButton("✕", Brushes.Transparent, _palette.TextMuted, 11, new Thickness(6, 2, 6, 2), 6);
            delBtn.VerticalAlignment = VerticalAlignment.Top;
            delBtn.Click += delegate
            {
                DataStore.RecordDeletion(_data, ev.Id);
                _data.Events.Remove(ev);
                _saveCallback();
                RefreshCalendar();
                RefreshAgenda();
            };
            Grid.SetColumn(delBtn, 2);

            g.Children.Add(bar);
            g.Children.Add(content);
            g.Children.Add(delBtn);
            row.Child = g;
            return row;
        }

        private UIElement CreateLinkedTodoRow(TodoItem t)
        {
            bool bl = _palette.Borderless;
            bool lg = _palette.IsLiquidGlass;
            Border row = new Border
            {
                CornerRadius = new CornerRadius(bl ? 8 : 12),
                Background = bl ? Brushes.Transparent : _palette.CardSubBg,
                BorderThickness = bl ? new Thickness(0, 0, 0, 1) : new Thickness(0),
                BorderBrush = bl ? _palette.Divider : Brushes.Transparent,
                Padding = bl ? new Thickness(4, 7, 4, 7) : new Thickness(10, 7, 10, 7),
                Margin = bl ? new Thickness(0, 0, 0, 2) : new Thickness(0, 0, 0, 5),
                Cursor = Cursors.Hand
            };
            if (lg)
            {
                ThemeManager.ApplyLiquidGlass(row, _palette, 12, new Thickness(10, 7, 10, 7), true);
                row.MouseEnter += delegate { row.Background = _palette.HoverBg; };
                row.MouseLeave += delegate { row.Background = _palette.GlassSubFill; };
            }
            else if (bl)
            {
                row.MouseEnter += delegate { row.Background = _palette.HoverBg; };
                row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
            }

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border circle = new Border
            {
                Width = 16,
                Height = 16,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1.6),
                Margin = new Thickness(0, 2, 9, 0),
                VerticalAlignment = VerticalAlignment.Top
            };
            if (t.IsCompleted)
            {
                circle.Background = _palette.IosGreen;
                circle.BorderBrush = _palette.IosGreen;
                circle.Child = new TextBlock
                {
                    Text = "✓",
                    Foreground = Brushes.White,
                    FontSize = 9.5,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            else
            {
                circle.Background = Brushes.Transparent;
                circle.BorderBrush = _palette.IosOrange;
            }
            Grid.SetColumn(circle, 0);

            StackPanel textCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            textCol.Children.Add(new TextBlock
            {
                Text = t.Title,
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Foreground = t.IsCompleted ? _palette.TextMuted : _palette.TextPrimary,
                TextDecorations = t.IsCompleted ? TextDecorations.Strikethrough : null
            });
            if (t.HasDateRange())
            {
                textCol.Children.Add(new TextBlock
                {
                    Text = "📅 " + t.FormatDateBadge(),
                    FontFamily = ThemeManager.PrimaryFont,
                    FontSize = 10.5,
                    Foreground = t.IsCompleted ? _palette.TextMuted : _palette.IosOrange,
                    Margin = new Thickness(0, 2, 0, 0)
                });
            }
            Grid.SetColumn(textCol, 1);

            g.Children.Add(circle);
            g.Children.Add(textCol);
            row.Child = g;

            row.MouseLeftButtonUp += delegate
            {
                t.IsCompleted = !t.IsCompleted;
                t.CompletedAt = t.IsCompleted ? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") : "";
                t.Touch();
                _saveCallback();
                RefreshCalendar();
                RefreshAgenda();
                _todoRefreshCallback();
            };

            return row;
        }
    }
}
