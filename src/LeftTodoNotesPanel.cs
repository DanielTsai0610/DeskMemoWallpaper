using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DeskMemoWallpaper
{
    public class LeftTodoNotesPanel : Grid
    {
        private readonly AppData _data;
        private readonly Action _saveCallback;
        private readonly Action _calendarRefreshCallback;
        private readonly Action _pulseCallback;
        private Func<DateTime> _getSelectedDate;
        private ThemePalette _palette;

        // Editorial Clock Header
        private Border _clockHeaderBorder;
        private TextBlock _clockTagLabel;
        private TextBlock _editorialClockText;
        private TextBlock _editorialDateText;

        // Todo UI
        private Border _todoCard;
        private TextBlock _todoHeaderTitle;
        private Border _todoCountBadge;
        private TextBlock _todoCountText;
        private Button _clearCompletedBtn;
        private StackPanel _filterBar;
        private Border _todoInputBorder;
        private TextBox _todoInputBox;
        private TextBlock _todoPlaceholder;
        private Button _priorityBtn;
        private Button _linkDateBtn;
        private Button _rangeToggleBtn;
        private Border _rangeRow;
        private Button _rangeStartPrevBtn;
        private TextBox _rangeStartBox;
        private Button _rangeStartNextBtn;
        private TextBlock _rangeSepLabel;
        private Button _rangeEndPrevBtn;
        private TextBox _rangeEndBox;
        private Button _rangeEndNextBtn;
        private TextBlock _rangeDurationLabel;
        private List<Button> _rangePresetBtns = new List<Button>();
        private Button _addTodoBtn;
        private StackPanel _todoListPanel;
        private string _currentFilter = "all"; // all, active, today, done
        private bool _newTodoImportant = false;
        private bool _newTodoLinkDate = true;
        private bool _newTodoUseRange = false;
        private bool _rangeCustomEdited = false;
        private DateTime _newRangeStart = DateTime.Today;
        private DateTime _newRangeEnd = DateTime.Today.AddDays(5);

        // Notes UI
        private Border _notesCard;
        private TextBlock _notesHeaderTitle;
        private TextBlock _noteSavedLabel;
        private StackPanel _noteTabsPanel;
        private Border _noteEditorBorder;
        private TextBox _noteEditorBox;
        private ScrollViewer _notePreviewScroll;
        private StackPanel _notePreviewPanel;
        private ScrollViewer _noteGuideScroll;
        private Border _noteGuideHost;
        private TextBlock _notePlaceholder;
        private TextBlock _noteMetaText;
        private Button _addNoteBtn;
        private Button _noteHelpBtn;
        private Button _renameNoteBtn;
        private Button _deleteNoteBtn;
        private Button _noteZoomBadge;
        private Button _noteModeBtn;
        private bool _noteEditMode = false;
        private bool _noteGuideOpen = false;
        private bool _suppressNoteTextChanged = false;
        private DispatcherTimer _noteSaveTimer;
        private DispatcherTimer _noteZoomSaveTimer;
        private bool _isPanningNote = false;
        private bool _panMoved = false;
        private Point _panStartPoint;
        private double _panStartH;
        private double _panStartV;
        private ScrollViewer _panTargetScroll;
        private Cursor _panPrevCursor;

        private const double MinNoteZoom = 0.70;
        private const double MaxNoteZoom = 2.50;
        private const double NoteZoomStep = 0.10;

        private static readonly string[] WeekdayNamesZh = { "星期日", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六" };

        public LeftTodoNotesPanel(
            AppData data,
            ThemePalette palette,
            Func<DateTime> getSelectedDate,
            Action saveCallback,
            Action calendarRefreshCallback,
            Action pulseCallback)
        {
            _data = data;
            _palette = palette;
            _getSelectedDate = getSelectedDate;
            _saveCallback = saveCallback;
            _calendarRefreshCallback = calendarRefreshCallback;
            _pulseCallback = pulseCallback;

            _noteSaveTimer = new DispatcherTimer();
            _noteSaveTimer.Interval = TimeSpan.FromMilliseconds(350);
            _noteSaveTimer.Tick += delegate
            {
                _noteSaveTimer.Stop();
                PersistActiveNote();
                _noteSavedLabel.Text = "已自動儲存";
            };

            _noteZoomSaveTimer = new DispatcherTimer();
            _noteZoomSaveTimer.Interval = TimeSpan.FromMilliseconds(400);
            _noteZoomSaveTimer.Tick += delegate
            {
                _noteZoomSaveTimer.Stop();
                _saveCallback();
                if (_noteSavedLabel != null && _noteSavedLabel.Text != "輸入中...")
                    _noteSavedLabel.Text = "已自動儲存";
            };

            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Editorial Clock
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.15, GridUnitType.Star) }); // Todos
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(0.95, GridUnitType.Star) }); // Notes

            BuildClockHeader();
            BuildTodoCard();
            BuildNotesCard();

            SetRow(_clockHeaderBorder, 0);
            SetRow(_todoCard, 1);
            SetRow(_notesCard, 3);
            Children.Add(_clockHeaderBorder);
            Children.Add(_todoCard);
            Children.Add(_notesCard);

            UpdateEditorialClock();
            ApplyTheme(palette);
            RefreshAll();
        }

        public void UpdateEditorialClock()
        {
            if (_editorialClockText == null || _editorialDateText == null) return;
            DateTime now = DateTime.Now;
            _editorialClockText.Text = now.ToString("HH:mm");
            _editorialDateText.Text = string.Format("{0:yyyy.MM.dd}  |  {1}", now, WeekdayNamesZh[(int)now.DayOfWeek]);
        }

        private void BuildClockHeader()
        {
            _clockHeaderBorder = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(4, 0, 4, 10),
                Margin = new Thickness(0, 0, 0, 10)
            };

            StackPanel sp = new StackPanel();
            _clockTagLabel = new TextBlock
            {
                Text = "01 / WORKSPACE TERMINAL",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Opacity = 0.65,
                Margin = new Thickness(1, 0, 0, 2)
            };
            sp.Children.Add(_clockTagLabel);

            DockPanel row = new DockPanel();
            _editorialClockText = new TextBlock
            {
                FontFamily = ThemeManager.DisplayFont,
                FontSize = 38,
                FontWeight = FontWeights.Light,
                LineHeight = 40,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            DockPanel.SetDock(_editorialClockText, Dock.Left);

            _editorialDateText = new TextBlock
            {
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(12, 0, 0, 6)
            };
            DockPanel.SetDock(_editorialDateText, Dock.Right);

            row.Children.Add(_editorialClockText);
            row.Children.Add(_editorialDateText);
            sp.Children.Add(row);
            _clockHeaderBorder.Child = sp;
        }

        public void UpdateLinkedDateLabel()
        {
            if (_linkDateBtn == null) return;
            DateTime sel = _getSelectedDate().Date;
            if (_newTodoUseRange)
            {
                if (_rangeStartBox != null && _rangeStartBox.IsKeyboardFocused)
                {
                    _newRangeStart = sel;
                    if (_newRangeEnd < _newRangeStart) _newRangeEnd = _newRangeStart;
                    _rangeCustomEdited = true;
                    SyncRangeInputsFromState();
                }
                else if (_rangeEndBox != null && _rangeEndBox.IsKeyboardFocused)
                {
                    _newRangeEnd = sel;
                    if (_newRangeEnd < _newRangeStart)
                    {
                        DateTime tmp = _newRangeStart;
                        _newRangeStart = _newRangeEnd;
                        _newRangeEnd = tmp;
                    }
                    _rangeCustomEdited = true;
                    SyncRangeInputsFromState();
                }
                else if (!_rangeCustomEdited)
                {
                    int span = Math.Max(1, (_newRangeEnd - _newRangeStart).Days);
                    _newRangeStart = sel;
                    _newRangeEnd = sel.AddDays(span);
                    SyncRangeInputsFromState();
                }

                _linkDateBtn.Content = string.Format("📅 {0}/{1}", sel.Month, sel.Day);
                if (_palette != null)
                {
                    _linkDateBtn.Background = _palette.PillBg;
                    _linkDateBtn.Foreground = _palette.TextSecondary;
                }
                return;
            }

            _linkDateBtn.Content = _newTodoLinkDate
                ? string.Format("📅 {0}/{1}", sel.Month, sel.Day)
                : "📅 不限期";
            if (_palette != null)
            {
                _linkDateBtn.Background = _newTodoLinkDate ? _palette.IosBlue : _palette.PillBg;
                _linkDateBtn.Foreground = _newTodoLinkDate ? Brushes.White : _palette.TextSecondary;
            }
        }

        private void BuildTodoCard()
        {
            _todoCard = new Border
            {
                CornerRadius = new CornerRadius(24),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(18, 16, 18, 14),
                Effect = ThemeManager.CreateCardShadow()
            };

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Filters
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Quick add
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // List

            // Header
            DockPanel header = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            StackPanel leftHeader = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _todoHeaderTitle = new TextBlock
            {
                Text = "待辦項目",
                FontFamily = ThemeManager.DisplayFont,
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            _todoCountBadge = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _todoCountText = new TextBlock
            {
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            _todoCountBadge.Child = _todoCountText;
            leftHeader.Children.Add(_todoHeaderTitle);
            leftHeader.Children.Add(_todoCountBadge);
            DockPanel.SetDock(leftHeader, Dock.Left);

            _clearCompletedBtn = ThemeManager.CreateFlatButton(
                "清除已完成", Brushes.Transparent, Brushes.Gray, 11.5, new Thickness(8, 4, 8, 4), 10);
            _clearCompletedBtn.HorizontalAlignment = HorizontalAlignment.Right;
            _clearCompletedBtn.Click += delegate
            {
                foreach (TodoItem t in _data.Todos)
                {
                    if (t.IsCompleted) DataStore.RecordDeletion(_data, t.Id);
                }
                _data.Todos.RemoveAll(delegate(TodoItem t) { return t.IsCompleted; });
                _saveCallback();
                RefreshTodoList();
                _calendarRefreshCallback();
            };
            DockPanel.SetDock(_clearCompletedBtn, Dock.Right);

            header.Children.Add(leftHeader);
            header.Children.Add(_clearCompletedBtn);
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // Filter Pills
            _filterBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            Grid.SetRow(_filterBar, 1);
            root.Children.Add(_filterBar);

            // Quick Add Area
            StackPanel addContainer = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            _todoInputBorder = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 7, 8, 7)
            };
            Grid inputGrid = new Grid();
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Grid textWrap = new Grid();
            _todoPlaceholder = new TextBlock
            {
                Text = "新增待辦事項，按 Enter 加入...",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Margin = new Thickness(2, 0, 0, 0)
            };
            _todoInputBox = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 13,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _todoInputBox.TextChanged += delegate
            {
                _todoPlaceholder.Visibility = string.IsNullOrEmpty(_todoInputBox.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            _todoInputBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    AddTodoFromInput();
                    e.Handled = true;
                }
            };
            textWrap.Children.Add(_todoPlaceholder);
            textWrap.Children.Add(_todoInputBox);
            Grid.SetColumn(textWrap, 0);

            _addTodoBtn = ThemeManager.CreateFlatButton("＋", Brushes.DodgerBlue, Brushes.White, 14, new Thickness(10, 3, 10, 4), 10);
            _addTodoBtn.FontWeight = FontWeights.Bold;
            _addTodoBtn.Margin = new Thickness(6, 0, 0, 0);
            _addTodoBtn.Click += delegate { AddTodoFromInput(); };
            Grid.SetColumn(_addTodoBtn, 1);

            inputGrid.Children.Add(textWrap);
            inputGrid.Children.Add(_addTodoBtn);
            _todoInputBorder.Child = inputGrid;

            // Options below input
            WrapPanel optRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 6, 0, 0) };
            _priorityBtn = ThemeManager.CreateFlatButton("! 重要", Brushes.Transparent, Brushes.Gray, 11, new Thickness(8, 3, 8, 3), 9);
            _priorityBtn.Margin = new Thickness(0, 0, 6, 0);
            _priorityBtn.Click += delegate
            {
                _newTodoImportant = !_newTodoImportant;
                RefreshQuickAddToggles();
            };

            _linkDateBtn = ThemeManager.CreateFlatButton("📅 今天", Brushes.Transparent, Brushes.Gray, 11, new Thickness(8, 3, 8, 3), 9);
            _linkDateBtn.Margin = new Thickness(0, 0, 6, 0);
            _linkDateBtn.Click += delegate
            {
                if (_newTodoUseRange)
                {
                    _newTodoUseRange = false;
                    _newTodoLinkDate = true;
                }
                else
                {
                    _newTodoLinkDate = !_newTodoLinkDate;
                }
                UpdateLinkedDateLabel();
                RefreshQuickAddToggles();
            };

            _rangeToggleBtn = ThemeManager.CreateFlatButton("📆 日期區間", Brushes.Transparent, Brushes.Gray, 11, new Thickness(8, 3, 8, 3), 9);
            _rangeToggleBtn.ToolTip = "設定跨日期間（例如 12-1 至 12-6）";
            _rangeToggleBtn.Click += delegate
            {
                _newTodoUseRange = !_newTodoUseRange;
                if (_newTodoUseRange)
                {
                    _newTodoLinkDate = true;
                    _rangeCustomEdited = false;
                    _newRangeStart = _getSelectedDate().Date;
                    _newRangeEnd = _newRangeStart.AddDays(5);
                    SyncRangeInputsFromState();
                }
                UpdateLinkedDateLabel();
                RefreshQuickAddToggles();
            };

            optRow.Children.Add(_priorityBtn);
            optRow.Children.Add(_linkDateBtn);
            optRow.Children.Add(_rangeToggleBtn);

            // Collapsible date-range picker row
            _rangeRow = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 6, 0, 0),
                Visibility = Visibility.Collapsed
            };
            StackPanel rangeStack = new StackPanel();
            Grid rangeTopGrid = new Grid();
            rangeTopGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rangeTopGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rangeTopGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Grid startCtrl = CreateDateStepperControl(
                "輸入開始日期，例如 12-1 或 2026-12-01",
                out _rangeStartPrevBtn,
                out _rangeStartBox,
                out _rangeStartNextBtn,
                delegate(int delta)
                {
                    CommitRangeTextInputs();
                    _newRangeStart = _newRangeStart.AddDays(delta);
                    if (_newRangeStart > _newRangeEnd) _newRangeEnd = _newRangeStart;
                    _rangeCustomEdited = true;
                    SyncRangeInputsFromState();
                },
                delegate
                {
                    CommitRangeTextInputs();
                });
            Grid.SetColumn(startCtrl, 0);

            _rangeSepLabel = new TextBlock
            {
                Text = "至",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(6, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_rangeSepLabel, 1);

            Grid endCtrl = CreateDateStepperControl(
                "輸入結束日期，例如 12-6 或 2026-12-06",
                out _rangeEndPrevBtn,
                out _rangeEndBox,
                out _rangeEndNextBtn,
                delegate(int delta)
                {
                    CommitRangeTextInputs();
                    _newRangeEnd = _newRangeEnd.AddDays(delta);
                    if (_newRangeEnd < _newRangeStart) _newRangeStart = _newRangeEnd;
                    _rangeCustomEdited = true;
                    SyncRangeInputsFromState();
                },
                delegate
                {
                    CommitRangeTextInputs();
                });
            Grid.SetColumn(endCtrl, 2);

            rangeTopGrid.Children.Add(startCtrl);
            rangeTopGrid.Children.Add(_rangeSepLabel);
            rangeTopGrid.Children.Add(endCtrl);

            DockPanel rangeBottomBar = new DockPanel { Margin = new Thickness(0, 5, 0, 0) };
            StackPanel presetsPanel = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(presetsPanel, Dock.Left);

            _rangePresetBtns.Clear();
            int[] presetOffsets = new int[] { 3, 5, 7 };
            foreach (int dOff in presetOffsets)
            {
                int days = dOff;
                Button pBtn = ThemeManager.CreateFlatButton(
                    "+" + days + "天", Brushes.Transparent, Brushes.Gray, 10.5, new Thickness(7, 2, 7, 2), 8);
                pBtn.Margin = new Thickness(0, 0, 5, 0);
                pBtn.Click += delegate
                {
                    DateTime parsedStart;
                    if (_rangeStartBox != null && TodoItem.TryParseFlexibleDate(_rangeStartBox.Text, _newRangeStart, out parsedStart))
                        _newRangeStart = parsedStart.Date;
                    _newRangeEnd = _newRangeStart.AddDays(days);
                    _rangeCustomEdited = true;
                    SyncRangeInputsFromState();
                };
                _rangePresetBtns.Add(pBtn);
                presetsPanel.Children.Add(pBtn);
            }

            _rangeDurationLabel = new TextBlock
            {
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            DockPanel.SetDock(_rangeDurationLabel, Dock.Right);

            rangeBottomBar.Children.Add(presetsPanel);
            rangeBottomBar.Children.Add(_rangeDurationLabel);

            rangeStack.Children.Add(rangeTopGrid);
            rangeStack.Children.Add(rangeBottomBar);
            _rangeRow.Child = rangeStack;
            SyncRangeInputsFromState();

            addContainer.Children.Add(_todoInputBorder);
            addContainer.Children.Add(optRow);
            addContainer.Children.Add(_rangeRow);
            Grid.SetRow(addContainer, 2);
            root.Children.Add(addContainer);

            // Todo list scroll
            ScrollViewer sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            _todoListPanel = new StackPanel { Margin = new Thickness(0, 0, 4, 0) };
            sv.Content = _todoListPanel;
            Grid.SetRow(sv, 3);
            root.Children.Add(sv);

            _todoCard.Child = root;
        }

        private void BuildNotesCard()
        {
            _notesCard = new Border
            {
                CornerRadius = new CornerRadius(24),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(18, 15, 18, 14),
                Effect = ThemeManager.CreateCardShadow()
            };

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Tabs
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Editor
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

            DockPanel header = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            _notesHeaderTitle = new TextBlock
            {
                Text = "隨手記事",
                FontFamily = ThemeManager.DisplayFont,
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(_notesHeaderTitle, Dock.Left);

            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            _addNoteBtn = ThemeManager.CreateFlatButton("＋ 新頁", Brushes.Transparent, Brushes.Gray, 11, new Thickness(8, 4, 8, 4), 9);
            _addNoteBtn.Margin = new Thickness(0, 0, 4, 0);
            _addNoteBtn.Click += delegate { CreateNewNote(); };

            _noteHelpBtn = ThemeManager.CreateFlatButton("?", Brushes.Transparent, Brushes.Gray, 12, new Thickness(8, 3, 8, 3), 9);
            _noteHelpBtn.FontWeight = FontWeights.Bold;
            _noteHelpBtn.Focusable = false;
            _noteHelpBtn.ToolTip = "特殊文字語法教學（點開查看並一鍵插入）";
            _noteHelpBtn.Margin = new Thickness(0, 0, 4, 0);
            _noteHelpBtn.Click += delegate { ToggleNoteGuide(); };

            _renameNoteBtn = ThemeManager.CreateFlatButton("✎", Brushes.Transparent, Brushes.Gray, 12, new Thickness(7, 3, 7, 3), 9);
            _renameNoteBtn.ToolTip = "重新命名目前記事";
            _renameNoteBtn.Margin = new Thickness(0, 0, 4, 0);
            _renameNoteBtn.Click += delegate { RenameActiveNote(); };

            _deleteNoteBtn = ThemeManager.CreateFlatButton("✕", Brushes.Transparent, Brushes.Gray, 11.5, new Thickness(7, 3, 7, 3), 9);
            _deleteNoteBtn.ToolTip = "刪除目前記事";
            _deleteNoteBtn.Click += delegate { DeleteActiveNote(); };

            actions.Children.Add(_addNoteBtn);
            actions.Children.Add(_noteHelpBtn);
            actions.Children.Add(_renameNoteBtn);
            actions.Children.Add(_deleteNoteBtn);
            DockPanel.SetDock(actions, Dock.Right);

            header.Children.Add(_notesHeaderTitle);
            header.Children.Add(actions);
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            ScrollViewer tabScroll = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Margin = new Thickness(0, 0, 0, 8)
            };
            _noteTabsPanel = new StackPanel { Orientation = Orientation.Horizontal };
            tabScroll.Content = _noteTabsPanel;
            Grid.SetRow(tabScroll, 1);
            root.Children.Add(tabScroll);

            _noteEditorBorder = new Border
            {
                CornerRadius = new CornerRadius(16),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10)
            };
            Grid editorWrap = new Grid();
            _notePlaceholder = new TextBlock
            {
                Text = "點擊這裡寫下記事（支援 # 標題、**粗體**、==螢光==、- [ ] 勾選）...",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                IsHitTestVisible = false,
                Margin = new Thickness(4, 2, 0, 0)
            };

            _notePreviewPanel = new StackPanel
            {
                Background = Brushes.Transparent,
                Margin = new Thickness(0, 0, 4, 0)
            };
            _notePreviewScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Background = Brushes.Transparent,
                Cursor = Cursors.IBeam,
                Content = _notePreviewPanel
            };
            _notePreviewScroll.SizeChanged += delegate
            {
                if (_notePreviewPanel == null) return;
                double z = GetNoteZoom();
                if (z > 1.005 && _notePreviewScroll.ActualWidth > 40)
                {
                    double targetW = Math.Max(180.0, _notePreviewScroll.ActualWidth - 14.0);
                    if (double.IsNaN(_notePreviewPanel.Width) || Math.Abs(_notePreviewPanel.Width - targetW) > 1.5)
                        _notePreviewPanel.Width = targetW;
                }
            };
            _notePreviewScroll.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (!e.Handled) EnterNoteEditMode(true);
            };

            _noteEditorBox = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 13.5,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Visibility = Visibility.Collapsed
            };
            _noteEditorBox.TextChanged += delegate
            {
                if (_noteEditMode && !_noteGuideOpen)
                    _notePlaceholder.Visibility = string.IsNullOrEmpty(_noteEditorBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                UpdateNoteMeta();
                if (_suppressNoteTextChanged) return;
                _noteSavedLabel.Text = "輸入中...";
                _noteSaveTimer.Stop();
                _noteSaveTimer.Start();
            };
            _noteEditorBox.LostKeyboardFocus += delegate
            {
                if (_noteGuideOpen || !_noteEditMode) return;
                if ((_noteModeBtn != null && _noteModeBtn.IsMouseOver)
                    || (_noteHelpBtn != null && _noteHelpBtn.IsMouseOver)
                    || (_noteZoomBadge != null && _noteZoomBadge.IsMouseOver))
                    return;
                ExitNoteEditMode();
            };
            _noteEditorBox.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
                if (e.Key == Key.Escape || (e.Key == Key.Enter && ctrl))
                {
                    ExitNoteEditMode();
                    e.Handled = true;
                }
                else if (ctrl && (e.Key == Key.D0 || e.Key == Key.NumPad0))
                {
                    ResetNoteZoom();
                    e.Handled = true;
                }
                else if (ctrl && (e.Key == Key.OemPlus || e.Key == Key.Add))
                {
                    StepNoteZoom(NoteZoomStep, null);
                    e.Handled = true;
                }
                else if (ctrl && (e.Key == Key.OemMinus || e.Key == Key.Subtract))
                {
                    StepNoteZoom(-NoteZoomStep, null);
                    e.Handled = true;
                }
            };

            _noteGuideHost = new Border();
            _noteGuideScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Background = Brushes.Transparent,
                Visibility = Visibility.Collapsed,
                Content = _noteGuideHost
            };

            editorWrap.Children.Add(_notePlaceholder);
            editorWrap.Children.Add(_notePreviewScroll);
            editorWrap.Children.Add(_noteEditorBox);
            editorWrap.Children.Add(_noteGuideScroll);
            _noteEditorBorder.Child = editorWrap;

            _noteEditorBorder.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && !_noteGuideOpen)
                {
                    e.Handled = true;
                    double delta = e.Delta > 0 ? NoteZoomStep : -NoteZoomStep;
                    Point? anchor = (!_noteEditMode && _notePreviewScroll != null)
                        ? (Point?)e.GetPosition(_notePreviewScroll)
                        : null;
                    StepNoteZoom(delta, anchor);
                }
            };
            _noteEditorBorder.PreviewMouseDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ChangedButton == MouseButton.Middle && !_noteGuideOpen)
                {
                    ScrollViewer target = !_noteEditMode
                        ? _notePreviewScroll
                        : FindDescendantScrollViewer(_noteEditorBox);
                    if (target != null)
                    {
                        _panTargetScroll = target;
                        _panStartPoint = e.GetPosition(_noteEditorBorder);
                        _panStartH = target.HorizontalOffset;
                        _panStartV = target.VerticalOffset;
                        _panPrevCursor = _noteEditorBorder.Cursor;
                        _panMoved = false;
                        _isPanningNote = true;
                        _noteEditorBorder.Cursor = Cursors.ScrollAll;
                        _noteEditorBorder.CaptureMouse();
                        e.Handled = true;
                    }
                }
            };
            _noteEditorBorder.PreviewMouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!_isPanningNote || _panTargetScroll == null) return;
                if (e.MiddleButton != MouseButtonState.Pressed)
                {
                    EndNotePan(false);
                    return;
                }
                Point cur = e.GetPosition(_noteEditorBorder);
                double dx = cur.X - _panStartPoint.X;
                double dy = cur.Y - _panStartPoint.Y;
                if (Math.Abs(dx) > 2.5 || Math.Abs(dy) > 2.5)
                    _panMoved = true;
                if (_panTargetScroll.ScrollableWidth > 0)
                {
                    double nextH = Math.Max(0.0, Math.Min(_panTargetScroll.ScrollableWidth, _panStartH - dx));
                    _panTargetScroll.ScrollToHorizontalOffset(nextH);
                }
                if (_panTargetScroll.ScrollableHeight > 0)
                {
                    double nextV = Math.Max(0.0, Math.Min(_panTargetScroll.ScrollableHeight, _panStartV - dy));
                    _panTargetScroll.ScrollToVerticalOffset(nextV);
                }
                e.Handled = true;
            };
            _noteEditorBorder.PreviewMouseUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (_isPanningNote && e.ChangedButton == MouseButton.Middle)
                {
                    if (!_panMoved && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                        ResetNoteZoom();
                    EndNotePan(true);
                    e.Handled = true;
                }
            };
            _noteEditorBorder.LostMouseCapture += delegate
            {
                if (_isPanningNote)
                    EndNotePan(false);
            };

            Grid.SetRow(_noteEditorBorder, 2);
            root.Children.Add(_noteEditorBorder);

            DockPanel footer = new DockPanel { Margin = new Thickness(2, 6, 2, 0) };
            _noteMetaText = new TextBlock
            {
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(_noteMetaText, Dock.Left);

            StackPanel footerRight = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            _noteSavedLabel = new TextBlock
            {
                Text = "已自動儲存",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 11,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _noteZoomBadge = ThemeManager.CreateFlatButton("100%", Brushes.Transparent, Brushes.Gray, 10.5, new Thickness(6, 2, 6, 2), 7);
            _noteZoomBadge.Focusable = false;
            _noteZoomBadge.Margin = new Thickness(0, 0, 6, 0);
            _noteZoomBadge.Visibility = Visibility.Collapsed;
            _noteZoomBadge.ToolTip = "點擊重設為 100% 縮放（Ctrl+滾輪縮放 · 按住中鍵拖曳平移）";
            _noteZoomBadge.Click += delegate { ResetNoteZoom(); };

            _noteModeBtn = ThemeManager.CreateFlatButton("✎ 編輯", Brushes.Transparent, Brushes.Gray, 10.5, new Thickness(7, 2, 7, 2), 7);
            _noteModeBtn.Focusable = false;
            _noteModeBtn.ToolTip = "切換編輯 / 樣式預覽模式 (Esc 可完成編輯)";
            _noteModeBtn.Click += delegate
            {
                if (_noteGuideOpen)
                {
                    _noteGuideOpen = false;
                    RenderActiveNotePreview();
                    UpdateNoteSurfaceState();
                }
                else if (_noteEditMode)
                {
                    ExitNoteEditMode();
                }
                else
                {
                    EnterNoteEditMode(true);
                }
            };
            footerRight.Children.Add(_noteSavedLabel);
            footerRight.Children.Add(_noteZoomBadge);
            footerRight.Children.Add(_noteModeBtn);
            DockPanel.SetDock(footerRight, Dock.Right);

            footer.Children.Add(_noteMetaText);
            footer.Children.Add(footerRight);
            Grid.SetRow(footer, 3);
            root.Children.Add(footer);

            _notesCard.Child = root;
        }

        public void ApplyTheme(ThemePalette p)
        {
            _palette = p;
            bool bl = p.Borderless;
            bool lg = p.IsLiquidGlass;

            _editorialClockText.Foreground = p.TextPrimary;
            _editorialDateText.Foreground = p.TextSecondary;
            if (_clockTagLabel != null)
                _clockTagLabel.Foreground = p.TextMuted;

            if (!lg)
            {
                ThemeManager.ClearInnerGlassBevel(_clockHeaderBorder);
                ThemeManager.ClearInnerGlassBevel(_todoCard);
                ThemeManager.ClearInnerGlassBevel(_notesCard);
            }

            if (lg)
            {
                ThemeManager.ApplyLiquidGlass(_clockHeaderBorder, p, 22, new Thickness(16, 10, 16, 10), false);
                ThemeManager.ApplyLiquidGlass(_todoCard, p, 26, new Thickness(18, 15, 18, 13), false);
                ThemeManager.ApplyLiquidGlass(_todoInputBorder, p, 14, new Thickness(12, 7, 8, 7), true);
                ThemeManager.ApplyLiquidGlass(_rangeRow, p, 12, new Thickness(8, 6, 8, 6), true);
                ThemeManager.ApplyLiquidGlass(_notesCard, p, 26, new Thickness(18, 15, 18, 13), false);
                ThemeManager.ApplyLiquidGlass(_noteEditorBorder, p, 16, new Thickness(12, 10, 12, 10), true);
            }
            else if (bl)
            {
                _clockHeaderBorder.Background = Brushes.Transparent;
                _clockHeaderBorder.BorderThickness = new Thickness(0, 0, 0, 1);
                _clockHeaderBorder.BorderBrush = p.Hairline;
                _clockHeaderBorder.CornerRadius = new CornerRadius(0);
                _clockHeaderBorder.Padding = new Thickness(4, 0, 4, 10);
                _clockHeaderBorder.Effect = null;

                _todoCard.Background = Brushes.Transparent;
                _todoCard.BorderThickness = new Thickness(0);
                _todoCard.CornerRadius = new CornerRadius(0);
                _todoCard.Padding = new Thickness(4, 6, 4, 8);
                _todoCard.Effect = null;

                _todoInputBorder.Background = Brushes.Transparent;
                _todoInputBorder.CornerRadius = new CornerRadius(0);
                _todoInputBorder.BorderThickness = new Thickness(0, 0, 0, 1);
                _todoInputBorder.BorderBrush = p.Hairline;
                _todoInputBorder.Padding = new Thickness(2, 6, 2, 6);

                _rangeRow.Background = Brushes.Transparent;
                _rangeRow.CornerRadius = new CornerRadius(8);
                _rangeRow.BorderThickness = new Thickness(1);
                _rangeRow.BorderBrush = p.Divider;
                _rangeRow.Padding = new Thickness(8, 6, 8, 6);

                _notesCard.Background = Brushes.Transparent;
                _notesCard.BorderThickness = new Thickness(0, 1, 0, 0);
                _notesCard.BorderBrush = p.Hairline;
                _notesCard.CornerRadius = new CornerRadius(0);
                _notesCard.Padding = new Thickness(4, 14, 4, 4);
                _notesCard.Effect = null;

                _noteEditorBorder.Background = Brushes.Transparent;
                _noteEditorBorder.CornerRadius = new CornerRadius(0);
                _noteEditorBorder.BorderThickness = new Thickness(0, 1, 0, 1);
                _noteEditorBorder.BorderBrush = p.Divider;
                _noteEditorBorder.Padding = new Thickness(2, 10, 2, 10);
            }
            else
            {
                _clockHeaderBorder.Background = p.CardBg;
                _clockHeaderBorder.BorderBrush = p.CardBorder;
                _clockHeaderBorder.BorderThickness = new Thickness(1);
                _clockHeaderBorder.CornerRadius = new CornerRadius(22);
                _clockHeaderBorder.Padding = new Thickness(16, 10, 16, 10);
                _clockHeaderBorder.Effect = ThemeManager.CreateCardShadow();

                _todoCard.Background = p.CardBg;
                _todoCard.BorderBrush = p.CardBorder;
                _todoCard.BorderThickness = new Thickness(1);
                _todoCard.CornerRadius = new CornerRadius(24);
                _todoCard.Padding = new Thickness(18, 16, 18, 14);
                _todoCard.Effect = ThemeManager.CreateCardShadow();

                _todoInputBorder.Background = p.InputBg;
                _todoInputBorder.CornerRadius = new CornerRadius(14);
                _todoInputBorder.BorderThickness = new Thickness(1);
                _todoInputBorder.BorderBrush = p.InputBorder;
                _todoInputBorder.Padding = new Thickness(12, 7, 8, 7);

                _rangeRow.Background = p.InputBg;
                _rangeRow.CornerRadius = new CornerRadius(12);
                _rangeRow.BorderThickness = new Thickness(1);
                _rangeRow.BorderBrush = p.InputBorder;
                _rangeRow.Padding = new Thickness(8, 6, 8, 6);

                _notesCard.Background = p.CardBg;
                _notesCard.BorderBrush = p.CardBorder;
                _notesCard.BorderThickness = new Thickness(1);
                _notesCard.CornerRadius = new CornerRadius(24);
                _notesCard.Padding = new Thickness(18, 15, 18, 14);
                _notesCard.Effect = ThemeManager.CreateCardShadow();

                _noteEditorBorder.Background = p.InputBg;
                _noteEditorBorder.CornerRadius = new CornerRadius(16);
                _noteEditorBorder.BorderThickness = new Thickness(1);
                _noteEditorBorder.BorderBrush = p.InputBorder;
                _noteEditorBorder.Padding = new Thickness(12, 10, 12, 10);
            }

            _todoHeaderTitle.Foreground = p.TextPrimary;
            _todoCountBadge.Background = bl ? p.PillBg : p.CardSubBg;
            _todoCountText.Foreground = bl ? p.TextSecondary : p.IosBlue;
            _clearCompletedBtn.Foreground = p.TextMuted;

            _todoInputBox.Foreground = p.TextPrimary;
            _todoInputBox.CaretBrush = p.TextPrimary;
            _todoPlaceholder.Foreground = p.TextMuted;
            _addTodoBtn.Background = bl ? p.PillActiveBg : p.IosBlue;
            _addTodoBtn.Foreground = p.PillActiveText;

            ApplyStepperTheme(p, _rangeStartPrevBtn, _rangeStartBox, _rangeStartNextBtn);
            ApplyStepperTheme(p, _rangeEndPrevBtn, _rangeEndBox, _rangeEndNextBtn);
            if (_rangeSepLabel != null) _rangeSepLabel.Foreground = p.TextMuted;
            if (_rangeDurationLabel != null) _rangeDurationLabel.Foreground = p.TextMuted;
            foreach (Button pb in _rangePresetBtns)
            {
                pb.Background = p.PillBg;
                pb.Foreground = p.TextSecondary;
            }

            _notesHeaderTitle.Foreground = p.TextPrimary;
            _addNoteBtn.Background = p.PillBg;
            _addNoteBtn.Foreground = p.TextPrimary;
            _noteHelpBtn.Background = _noteGuideOpen ? p.IosBlue : p.PillBg;
            _noteHelpBtn.Foreground = _noteGuideOpen ? Brushes.White : p.TextSecondary;
            _renameNoteBtn.Background = p.PillBg;
            _renameNoteBtn.Foreground = p.TextSecondary;
            _deleteNoteBtn.Background = p.PillBg;
            _deleteNoteBtn.Foreground = p.TextSecondary;

            _noteEditorBox.Foreground = p.TextPrimary;
            _noteEditorBox.CaretBrush = p.TextPrimary;
            _notePlaceholder.Foreground = p.TextMuted;
            _noteMetaText.Foreground = p.TextMuted;
            _noteSavedLabel.Foreground = p.TextMuted;
            if (_noteZoomBadge != null)
            {
                _noteZoomBadge.Background = p.PillBg;
                _noteZoomBadge.Foreground = p.IosBlue;
            }
            if (_noteModeBtn != null)
            {
                _noteModeBtn.Background = p.PillBg;
                _noteModeBtn.Foreground = p.TextSecondary;
            }
            if (_noteGuideOpen && _noteGuideHost != null)
            {
                _noteGuideHost.Child = NoteMarkdownRenderer.BuildGuidePanel(
                    p,
                    InsertGuideTemplate,
                    delegate
                    {
                        _noteGuideOpen = false;
                        RenderActiveNotePreview();
                        UpdateNoteSurfaceState();
                    });
            }

            SyncRangeInputsFromState();
            RefreshQuickAddToggles();
            UpdateLinkedDateLabel();
            RefreshAll();
            ApplyNoteZoom();
        }

        public void RefreshAll()
        {
            RefreshFilterPills();
            RefreshTodoList();
            RefreshNoteTabs();
            LoadActiveNote();
        }

        private void RefreshQuickAddToggles()
        {
            if (_palette == null) return;
            _priorityBtn.Background = _newTodoImportant ? _palette.IosOrange : _palette.PillBg;
            _priorityBtn.Foreground = _newTodoImportant ? Brushes.White : _palette.TextSecondary;
            if (_rangeToggleBtn != null)
            {
                _rangeToggleBtn.Background = _newTodoUseRange ? _palette.IosBlue : _palette.PillBg;
                _rangeToggleBtn.Foreground = _newTodoUseRange ? Brushes.White : _palette.TextSecondary;
                _rangeToggleBtn.Content = _newTodoUseRange
                    ? string.Format("📆 {0}/{1}–{2}/{3}", _newRangeStart.Month, _newRangeStart.Day, _newRangeEnd.Month, _newRangeEnd.Day)
                    : "📆 日期區間";
            }
            if (_rangeRow != null)
                _rangeRow.Visibility = _newTodoUseRange ? Visibility.Visible : Visibility.Collapsed;
        }

        private void AddTodoFromInput()
        {
            string text = (_todoInputBox.Text ?? "").Trim();
            if (string.IsNullOrEmpty(text)) return;

            TodoItem item = new TodoItem
            {
                Title = text,
                IsImportant = _newTodoImportant
            };
            if (_newTodoUseRange)
            {
                CommitRangeTextInputs();
                item.StartDate = _newRangeStart.ToString("yyyy-MM-dd");
                item.DueDate = _newRangeEnd.ToString("yyyy-MM-dd");
                item.NormalizeDateRange();
            }
            else
            {
                item.StartDate = "";
                item.DueDate = _newTodoLinkDate ? _getSelectedDate().ToString("yyyy-MM-dd") : "";
            }
            _data.Todos.Insert(0, item);

            _todoInputBox.Text = "";
            _newTodoImportant = false;
            _newTodoUseRange = false;
            _rangeCustomEdited = false;
            RefreshQuickAddToggles();
            UpdateLinkedDateLabel();
            _saveCallback();
            RefreshTodoList();
            _calendarRefreshCallback();
            if (_pulseCallback != null) _pulseCallback();
        }

        private void RefreshFilterPills()
        {
            if (_palette == null) return;
            _filterBar.Children.Clear();

            string[][] filters = new string[][]
            {
                new string[] { "all", "全部" },
                new string[] { "active", "未完成" },
                new string[] { "today", "今日" },
                new string[] { "done", "已完成" }
            };

            foreach (string[] f in filters)
            {
                string key = f[0];
                string label = f[1];
                bool active = _currentFilter == key;
                Button btn = ThemeManager.CreateFlatButton(
                    label,
                    active ? _palette.PillActiveBg : _palette.PillBg,
                    active ? _palette.PillActiveText : _palette.TextSecondary,
                    11.5,
                    new Thickness(10, 4, 10, 4),
                    11);
                btn.Margin = new Thickness(0, 0, 6, 0);
                btn.Click += delegate
                {
                    _currentFilter = key;
                    RefreshFilterPills();
                    RefreshTodoList();
                };
                _filterBar.Children.Add(btn);
            }
        }

        public void RefreshTodoList()
        {
            if (_palette == null) return;
            _todoListPanel.Children.Clear();

            int activeCount = _data.Todos.Count(delegate(TodoItem t) { return !t.IsCompleted; });
            int doneCount = _data.Todos.Count - activeCount;
            _todoCountText.Text = string.Format("{0} 待辦", activeCount);
            _clearCompletedBtn.Visibility = doneCount > 0 ? Visibility.Visible : Visibility.Collapsed;

            string todayStr = DateTime.Today.ToString("yyyy-MM-dd");
            IEnumerable<TodoItem> query = _data.Todos;
            if (_currentFilter == "active")
                query = query.Where(delegate(TodoItem t) { return !t.IsCompleted; });
            else if (_currentFilter == "done")
                query = query.Where(delegate(TodoItem t) { return t.IsCompleted; });
            else if (_currentFilter == "today")
                query = query.Where(delegate(TodoItem t) { return t.CoversDate(todayStr); });

            List<TodoItem> items = query
                .OrderBy(delegate(TodoItem t) { return t.IsCompleted ? 1 : 0; })
                .ThenByDescending(delegate(TodoItem t) { return t.IsImportant ? 1 : 0; })
                .ToList();

            if (items.Count == 0)
            {
                TextBlock empty = new TextBlock
                {
                    Text = "目前沒有符合條件的待辦項目",
                    FontFamily = ThemeManager.PrimaryFont,
                    FontSize = 12.5,
                    Foreground = _palette.TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 24, 0, 24)
                };
                _todoListPanel.Children.Add(empty);
                return;
            }

            foreach (TodoItem item in items)
            {
                _todoListPanel.Children.Add(CreateTodoRow(item));
            }
        }

        private UIElement CreateTodoRow(TodoItem item)
        {
            bool bl = _palette.Borderless;
            bool lg = _palette.IsLiquidGlass;
            Border row = new Border
            {
                CornerRadius = new CornerRadius(bl ? 8 : 14),
                Background = bl ? Brushes.Transparent : _palette.CardSubBg,
                BorderThickness = bl ? new Thickness(0, 0, 0, 1) : new Thickness(0),
                BorderBrush = bl ? _palette.Divider : Brushes.Transparent,
                Padding = bl ? new Thickness(4, 9, 4, 9) : new Thickness(10, 8, 8, 8),
                Margin = bl ? new Thickness(0, 0, 0, 2) : new Thickness(0, 0, 0, 7)
            };
            if (lg)
            {
                ThemeManager.ApplyLiquidGlass(row, _palette, 14, new Thickness(10, 8, 8, 8), true);
                row.MouseEnter += delegate { row.Background = _palette.HoverBg; };
                row.MouseLeave += delegate { row.Background = _palette.GlassSubFill; };
            }
            else if (bl)
            {
                row.MouseEnter += delegate { row.Background = _palette.HoverBg; };
                row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
            }

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Check circle
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Content
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Delete

            // Circular iOS checkbox
            Border checkCircle = new Border
            {
                Width = 20,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(2),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 1, 10, 0),
                Cursor = Cursors.Hand
            };
            if (item.IsCompleted)
            {
                checkCircle.Background = _palette.IosBlue;
                checkCircle.BorderBrush = _palette.IosBlue;
                checkCircle.Child = new TextBlock
                {
                    Text = "✓",
                    Foreground = Brushes.White,
                    FontSize = 11.5,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            else
            {
                checkCircle.Background = Brushes.Transparent;
                checkCircle.BorderBrush = item.IsImportant ? _palette.IosOrange : _palette.TextMuted;
            }

            checkCircle.MouseLeftButtonUp += delegate
            {
                item.IsCompleted = !item.IsCompleted;
                item.CompletedAt = item.IsCompleted ? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") : "";
                item.Touch();
                _saveCallback();
                RefreshTodoList();
                _calendarRefreshCallback();
                if (_pulseCallback != null) _pulseCallback();
            };
            Grid.SetColumn(checkCircle, 0);

            // Center title + metadata
            StackPanel center = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock titleBlock = new TextBlock
            {
                Text = (item.IsImportant && !item.IsCompleted ? "! " : "") + item.Title,
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 13.5,
                TextWrapping = TextWrapping.Wrap,
                Foreground = item.IsCompleted ? _palette.TextMuted : _palette.TextPrimary,
                TextDecorations = item.IsCompleted ? TextDecorations.Strikethrough : null
            };
            if (item.IsImportant && !item.IsCompleted)
                titleBlock.FontWeight = FontWeights.SemiBold;

            // Double-click to edit inline
            titleBlock.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2)
                {
                    TextBox editBox = new TextBox
                    {
                        Text = item.Title,
                        FontFamily = ThemeManager.PrimaryFont,
                        FontSize = 13.5,
                        Background = _palette.InputBg,
                        Foreground = _palette.TextPrimary,
                        CaretBrush = _palette.TextPrimary,
                        BorderBrush = _palette.IosBlue,
                        BorderThickness = new Thickness(1),
                        Padding = new Thickness(4, 2, 4, 2)
                    };

                    center.Children.RemoveAt(0);
                    center.Children.Insert(0, editBox);

                    bool finished = false;
                    Action commitEdit = delegate
                    {
                        if (finished) return;
                        finished = true;
                        string val = (editBox.Text ?? "").Trim();
                        if (!string.IsNullOrEmpty(val))
                        {
                            item.Title = val;
                            item.Touch();
                        }
                        _saveCallback();
                        RefreshTodoList();
                        _calendarRefreshCallback();
                    };
                    Action cancelEdit = delegate
                    {
                        if (finished) return;
                        finished = true;
                        RefreshTodoList();
                    };

                    editBox.KeyDown += delegate(object ks, KeyEventArgs ke)
                    {
                        if (ke.Key == Key.Enter) { commitEdit(); ke.Handled = true; }
                        else if (ke.Key == Key.Escape) { cancelEdit(); ke.Handled = true; }
                    };
                    editBox.LostKeyboardFocus += delegate { commitEdit(); };

                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        editBox.Focus();
                        editBox.SelectAll();
                    }), DispatcherPriority.Input);
                    e.Handled = true;
                }
            };
            center.Children.Add(titleBlock);

            string dateBadge = item.FormatDateBadge();
            if (!string.IsNullOrEmpty(dateBadge))
            {
                TodoItem capturedDateItem = item;
                TextBlock meta = new TextBlock
                {
                    Text = "📅 " + dateBadge,
                    FontFamily = ThemeManager.PrimaryFont,
                    FontSize = 11,
                    Foreground = item.IsCompleted
                        ? _palette.TextMuted
                        : (item.HasDateRange() ? _palette.IosOrange : _palette.IosBlue),
                    Cursor = Cursors.Hand,
                    ToolTip = "點擊修改單日或日期區間",
                    Margin = new Thickness(0, 3, 0, 0)
                };
                meta.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    EditTodoDateRange(capturedDateItem);
                    e.Handled = true;
                };
                center.Children.Add(meta);
            }
            Grid.SetColumn(center, 1);

            // Right buttons: date edit + importance toggle + delete
            StackPanel rightBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            TodoItem capturedActionItem = item;
            Button dateBtn = ThemeManager.CreateFlatButton(
                "📅",
                Brushes.Transparent,
                item.HasDateRange() ? _palette.IosOrange : _palette.TextMuted,
                10.5,
                new Thickness(4, 1, 4, 1),
                6);
            dateBtn.ToolTip = "設定單日 / 日期區間";
            dateBtn.Click += delegate
            {
                EditTodoDateRange(capturedActionItem);
            };

            Button flagBtn = ThemeManager.CreateFlatButton(
                "!",
                Brushes.Transparent,
                item.IsImportant ? _palette.IosOrange : _palette.TextMuted,
                12,
                new Thickness(5, 1, 5, 1),
                6);
            flagBtn.FontWeight = FontWeights.Bold;
            flagBtn.ToolTip = "切換重要標記";
            flagBtn.Click += delegate
            {
                item.IsImportant = !item.IsImportant;
                item.Touch();
                _saveCallback();
                RefreshTodoList();
            };

            Button delBtn = ThemeManager.CreateFlatButton("✕", Brushes.Transparent, _palette.TextMuted, 11, new Thickness(5, 1, 5, 1), 6);
            delBtn.ToolTip = "刪除";
            delBtn.Click += delegate
            {
                DataStore.RecordDeletion(_data, item.Id);
                _data.Todos.Remove(item);
                _saveCallback();
                RefreshTodoList();
                _calendarRefreshCallback();
            };

            rightBtns.Children.Add(dateBtn);
            rightBtns.Children.Add(flagBtn);
            rightBtns.Children.Add(delBtn);
            Grid.SetColumn(rightBtns, 2);

            g.Children.Add(checkCircle);
            g.Children.Add(center);
            g.Children.Add(rightBtns);
            row.Child = g;
            return row;
        }

        private NoteItem GetActiveNote()
        {
            if (_data.Notes.Count == 0)
            {
                NoteItem fallback = new NoteItem { Title = "📌 隨手記事", Content = "" };
                _data.Notes.Add(fallback);
                _data.ActiveNoteId = fallback.Id;
            }
            NoteItem found = _data.Notes.FirstOrDefault(delegate(NoteItem n) { return n.Id == _data.ActiveNoteId; });
            if (found == null)
            {
                found = _data.Notes[0];
                _data.ActiveNoteId = found.Id;
            }
            return found;
        }

        private void RefreshNoteTabs()
        {
            if (_palette == null) return;
            _noteTabsPanel.Children.Clear();
            NoteItem active = GetActiveNote();

            foreach (NoteItem note in _data.Notes)
            {
                NoteItem captured = note;
                bool isSel = captured.Id == active.Id;
                Button tab = ThemeManager.CreateFlatButton(
                    captured.Title,
                    isSel ? _palette.PillActiveBg : _palette.PillBg,
                    isSel ? _palette.PillActiveText : _palette.TextSecondary,
                    11.5,
                    new Thickness(10, 4, 10, 4),
                    10);
                tab.Margin = new Thickness(0, 0, 6, 0);
                tab.Click += delegate
                {
                    PersistActiveNote();
                    _noteGuideOpen = false;
                    _noteEditMode = false;
                    _data.ActiveNoteId = captured.Id;
                    _saveCallback();
                    RefreshNoteTabs();
                    LoadActiveNote();
                };
                _noteTabsPanel.Children.Add(tab);
            }
        }

        private void LoadActiveNote()
        {
            NoteItem active = GetActiveNote();
            _suppressNoteTextChanged = true;
            _noteEditorBox.Text = active.Content ?? "";
            _suppressNoteTextChanged = false;
            if (!_noteEditorBox.IsKeyboardFocused)
                _noteEditMode = false;
            RenderActiveNotePreview();
            UpdateNoteSurfaceState();
            UpdateNoteMeta();
            ApplyNoteZoom();
        }

        public double GetNoteZoom()
        {
            if (_data == null || _data.Settings == null) return 1.0;
            double z = _data.Settings.NoteZoom;
            if (double.IsNaN(z) || z < MinNoteZoom || z > MaxNoteZoom)
                return 1.0;
            return z;
        }

        public void ApplyNoteZoom()
        {
            double z = GetNoteZoom();
            if (_noteEditorBox != null)
                _noteEditorBox.FontSize = Math.Round(13.5 * z, 1);
            if (_notePlaceholder != null)
                _notePlaceholder.FontSize = Math.Round(13.0 * z, 1);

            if (_notePreviewPanel != null && _notePreviewScroll != null)
            {
                if (Math.Abs(z - 1.0) < 0.005)
                {
                    _notePreviewPanel.LayoutTransform = Transform.Identity;
                    _notePreviewPanel.Width = double.NaN;
                    _notePreviewScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
                }
                else if (z > 1.0)
                {
                    double panelW = (_data != null && _data.Settings != null) ? _data.Settings.PanelWidth : 375.0;
                    double baseW = _notePreviewScroll.ActualWidth > 40
                        ? (_notePreviewScroll.ActualWidth - 14.0)
                        : Math.Max(220.0, panelW - 78.0);
                    _notePreviewPanel.Width = Math.Max(180.0, baseW);
                    ScaleTransform st = new ScaleTransform(z, z);
                    st.Freeze();
                    _notePreviewPanel.LayoutTransform = st;
                    _notePreviewScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
                }
                else
                {
                    _notePreviewPanel.Width = double.NaN;
                    ScaleTransform st = new ScaleTransform(z, z);
                    st.Freeze();
                    _notePreviewPanel.LayoutTransform = st;
                    _notePreviewScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
                }
            }

            int pct = (int)Math.Round(z * 100.0);
            if (_noteZoomBadge != null)
            {
                _noteZoomBadge.Content = pct + "%";
                _noteZoomBadge.Visibility = pct == 100 ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        public void StepNoteZoom(double delta, Point? viewportAnchor)
        {
            double target = Math.Round(GetNoteZoom() + delta, 2);
            SetNoteZoom(target, viewportAnchor, true);
        }

        public void ResetNoteZoom()
        {
            SetNoteZoom(1.0, null, true);
            if (_notePreviewScroll != null)
                _notePreviewScroll.ScrollToHorizontalOffset(0);
        }

        public void SetNoteZoom(double targetZoom, Point? viewportAnchor, bool scheduleSave)
        {
            if (_data == null || _data.Settings == null) return;
            double oldZ = GetNoteZoom();
            double newZ = Math.Round(Math.Max(MinNoteZoom, Math.Min(MaxNoteZoom, targetZoom)), 2);
            if (Math.Abs(newZ - 1.0) < 0.015)
                newZ = 1.0;

            bool anchorActive = viewportAnchor.HasValue && !_noteEditMode && _notePreviewScroll != null;
            double contentX = 0.0;
            double contentY = 0.0;
            Point anchorPt = new Point(0, 0);
            if (anchorActive)
            {
                anchorPt = viewportAnchor.Value;
                contentX = (_notePreviewScroll.HorizontalOffset + anchorPt.X) / oldZ;
                contentY = (_notePreviewScroll.VerticalOffset + anchorPt.Y) / oldZ;
            }

            _data.Settings.NoteZoom = newZ;
            ApplyNoteZoom();

            if (anchorActive && Math.Abs(newZ - oldZ) > 0.001)
            {
                _notePreviewScroll.UpdateLayout();
                double nextH = Math.Max(0.0, Math.Min(_notePreviewScroll.ScrollableWidth, contentX * newZ - anchorPt.X));
                double nextV = Math.Max(0.0, Math.Min(_notePreviewScroll.ScrollableHeight, contentY * newZ - anchorPt.Y));
                _notePreviewScroll.ScrollToHorizontalOffset(nextH);
                _notePreviewScroll.ScrollToVerticalOffset(nextV);
            }

            if (scheduleSave)
            {
                if (_noteSavedLabel != null)
                    _noteSavedLabel.Text = string.Format("縮放 {0}%", (int)Math.Round(newZ * 100.0));
                if (_noteZoomSaveTimer != null)
                {
                    _noteZoomSaveTimer.Stop();
                    _noteZoomSaveTimer.Start();
                }
            }
        }

        private static ScrollViewer FindDescendantScrollViewer(DependencyObject root)
        {
            if (root == null) return null;
            if (root is ScrollViewer) return (ScrollViewer)root;
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                ScrollViewer found = FindDescendantScrollViewer(VisualTreeHelper.GetChild(root, i));
                if (found != null) return found;
            }
            return null;
        }

        private void EndNotePan(bool releaseCapture)
        {
            _isPanningNote = false;
            _panMoved = false;
            _panTargetScroll = null;
            if (_noteEditorBorder != null)
            {
                _noteEditorBorder.Cursor = _panPrevCursor;
                if (releaseCapture && _noteEditorBorder.IsMouseCaptured)
                    _noteEditorBorder.ReleaseMouseCapture();
            }
        }

        private void PersistActiveNote()
        {
            NoteItem active = GetActiveNote();
            string nextContent = _noteEditorBox.Text ?? "";
            if (active.Content != nextContent)
            {
                active.Content = nextContent;
                active.Touch();
                _saveCallback();
                UpdateNoteMeta();
            }
        }

        private void UpdateNoteMeta()
        {
            if (_noteMetaText == null) return;
            NoteItem active = GetActiveNote();
            int len = (_noteEditorBox.Text ?? "").Length;
            _noteMetaText.Text = string.Format("{0} 字 · 更新 {1}", len, active.UpdatedAt ?? "");
        }

        private void RenderActiveNotePreview()
        {
            if (_palette == null || _notePreviewPanel == null || _noteEditorBox == null) return;
            NoteMarkdownRenderer.RenderInto(
                _notePreviewPanel,
                _noteEditorBox.Text ?? "",
                _palette,
                HandlePreviewCheckboxToggle);
        }

        private void HandlePreviewCheckboxToggle(int lineIdx)
        {
            if (_noteEditorBox == null) return;
            string current = _noteEditorBox.Text ?? "";
            string updated = NoteMarkdownRenderer.ToggleCheckboxAtLine(current, lineIdx);
            if (!string.Equals(current, updated, StringComparison.Ordinal))
            {
                _suppressNoteTextChanged = true;
                _noteEditorBox.Text = updated;
                _suppressNoteTextChanged = false;
                PersistActiveNote();
                if (_noteSavedLabel != null) _noteSavedLabel.Text = "已自動儲存";
                RenderActiveNotePreview();
                UpdateNoteSurfaceState();
                UpdateNoteMeta();
                if (_pulseCallback != null) _pulseCallback();
            }
        }

        private void UpdateNoteSurfaceState()
        {
            if (_noteEditorBox == null || _notePreviewScroll == null || _noteGuideScroll == null || _notePlaceholder == null)
                return;

            string text = _noteEditorBox.Text ?? "";
            if (_noteGuideOpen)
            {
                _noteGuideScroll.Visibility = Visibility.Visible;
                _noteEditorBox.Visibility = Visibility.Collapsed;
                _notePreviewScroll.Visibility = Visibility.Collapsed;
                _notePlaceholder.Visibility = Visibility.Collapsed;
                if (_noteModeBtn != null) _noteModeBtn.Content = "返回記事";
            }
            else if (_noteEditMode)
            {
                _noteGuideScroll.Visibility = Visibility.Collapsed;
                _noteEditorBox.Visibility = Visibility.Visible;
                _notePreviewScroll.Visibility = Visibility.Collapsed;
                _notePlaceholder.Visibility = string.IsNullOrEmpty(text) ? Visibility.Visible : Visibility.Collapsed;
                if (_noteModeBtn != null) _noteModeBtn.Content = "✓ 預覽";
            }
            else
            {
                _noteGuideScroll.Visibility = Visibility.Collapsed;
                _noteEditorBox.Visibility = Visibility.Collapsed;
                _notePreviewScroll.Visibility = Visibility.Visible;
                _notePlaceholder.Visibility = string.IsNullOrWhiteSpace(text) ? Visibility.Visible : Visibility.Collapsed;
                if (_noteModeBtn != null) _noteModeBtn.Content = "✎ 編輯";
            }

            if (_palette != null && _noteHelpBtn != null)
            {
                _noteHelpBtn.Background = _noteGuideOpen ? _palette.IosBlue : _palette.PillBg;
                _noteHelpBtn.Foreground = _noteGuideOpen ? Brushes.White : _palette.TextSecondary;
            }
        }

        private void EnterNoteEditMode(bool focusEnd)
        {
            _noteGuideOpen = false;
            _noteEditMode = true;
            UpdateNoteSurfaceState();
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (_noteEditorBox != null && _noteEditorBox.Visibility == Visibility.Visible)
                {
                    _noteEditorBox.Focus();
                    if (focusEnd)
                        _noteEditorBox.CaretIndex = (_noteEditorBox.Text ?? "").Length;
                }
            }), DispatcherPriority.Input);
        }

        private void ExitNoteEditMode()
        {
            if (_noteSaveTimer != null) _noteSaveTimer.Stop();
            PersistActiveNote();
            if (_noteSavedLabel != null) _noteSavedLabel.Text = "已自動儲存";
            _noteEditMode = false;
            RenderActiveNotePreview();
            UpdateNoteSurfaceState();
        }

        private void ToggleNoteGuide()
        {
            if (_noteEditMode)
            {
                if (_noteSaveTimer != null) _noteSaveTimer.Stop();
                PersistActiveNote();
                if (_noteSavedLabel != null) _noteSavedLabel.Text = "已自動儲存";
                _noteEditMode = false;
            }
            _noteGuideOpen = !_noteGuideOpen;
            if (_noteGuideOpen && _palette != null && _noteGuideHost != null)
            {
                _noteGuideHost.Child = NoteMarkdownRenderer.BuildGuidePanel(
                    _palette,
                    InsertGuideTemplate,
                    delegate
                    {
                        _noteGuideOpen = false;
                        RenderActiveNotePreview();
                        UpdateNoteSurfaceState();
                    });
            }
            else if (!_noteGuideOpen)
            {
                RenderActiveNotePreview();
            }
            UpdateNoteSurfaceState();
        }

        private void InsertGuideTemplate(string template)
        {
            _noteGuideOpen = false;
            string current = _noteEditorBox.Text ?? "";
            string next;
            if (string.IsNullOrEmpty(current))
                next = template;
            else if (current.EndsWith("\n", StringComparison.Ordinal) || current.EndsWith("\r", StringComparison.Ordinal))
                next = current + template;
            else
                next = current + Environment.NewLine + template;

            _suppressNoteTextChanged = true;
            _noteEditorBox.Text = next;
            _suppressNoteTextChanged = false;
            PersistActiveNote();
            if (_noteSavedLabel != null) _noteSavedLabel.Text = "已自動儲存";
            RenderActiveNotePreview();
            EnterNoteEditMode(true);
        }

        private void CreateNewNote()
        {
            PersistActiveNote();
            NoteItem created = new NoteItem
            {
                Title = string.Format("📝 記事 {0}", _data.Notes.Count + 1),
                Content = ""
            };
            _data.Notes.Add(created);
            _data.ActiveNoteId = created.Id;
            _noteGuideOpen = false;
            _saveCallback();
            RefreshNoteTabs();
            LoadActiveNote();
            EnterNoteEditMode(true);
        }

        private void RenameActiveNote()
        {
            NoteItem active = GetActiveNote();
            string input = ShowInlinePrompt("重新命名記事分頁", "請輸入新的標題：", active.Title);
            if (!string.IsNullOrWhiteSpace(input))
            {
                active.Title = input.Trim();
                active.Touch();
                _saveCallback();
                RefreshNoteTabs();
            }
        }

        private void DeleteActiveNote()
        {
            _noteGuideOpen = false;
            _noteEditMode = false;
            if (_data.Notes.Count <= 1)
            {
                NoteItem only = GetActiveNote();
                only.Content = "";
                only.Touch();
                _saveCallback();
                LoadActiveNote();
                return;
            }
            NoteItem active = GetActiveNote();
            DataStore.RecordDeletion(_data, active.Id);
            _data.Notes.Remove(active);
            _data.ActiveNoteId = _data.Notes[0].Id;
            _saveCallback();
            RefreshNoteTabs();
            LoadActiveNote();
        }

        private string ShowInlinePrompt(string title, string label, string defaultVal)
        {
            Window dlg = new Window
            {
                Title = title,
                Width = 340,
                Height = 165,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                WindowStyle = WindowStyle.ToolWindow,
                ResizeMode = ResizeMode.NoResize,
                Topmost = true,
                Background = _palette.IsDark ? ThemeManager.Freeze(Color.FromRgb(32, 34, 42)) : ThemeManager.Freeze(Color.FromRgb(245, 247, 250))
            };
            StackPanel sp = new StackPanel { Margin = new Thickness(16) };
            sp.Children.Add(new TextBlock
            {
                Text = label,
                Foreground = _palette.TextPrimary,
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 13,
                Margin = new Thickness(0, 0, 0, 8)
            });
            TextBox tb = new TextBox
            {
                Text = defaultVal,
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 13,
                Padding = new Thickness(6, 5, 6, 5)
            };
            sp.Children.Add(tb);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            Button ok = ThemeManager.CreateFlatButton("確定", _palette.IosBlue, Brushes.White, 12, new Thickness(14, 5, 14, 5), 8);
            Button cancel = ThemeManager.CreateFlatButton("取消", _palette.PillBg, _palette.TextPrimary, 12, new Thickness(14, 5, 14, 5), 8);
            cancel.Margin = new Thickness(8, 0, 0, 0);
            string result = null;
            ok.Click += delegate { result = tb.Text; dlg.Close(); };
            cancel.Click += delegate { dlg.Close(); };
            tb.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { result = tb.Text; dlg.Close(); }
                else if (e.Key == Key.Escape) { dlg.Close(); }
            };
            btns.Children.Add(ok);
            btns.Children.Add(cancel);
            sp.Children.Add(btns);
            dlg.Content = sp;
            tb.Focus();
            tb.SelectAll();
            dlg.ShowDialog();
            return result;
        }

        private static string FormatEditableDate(DateTime dt)
        {
            return dt.Year == DateTime.Today.Year
                ? string.Format("{0}-{1}", dt.Month, dt.Day)
                : dt.ToString("yyyy-MM-dd");
        }

        private static bool ContainsExplicitYear(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            string cleaned = text.Trim().Replace('/', '-').Replace('.', '-');
            string[] parts = cleaned.Split(new char[] { '-' }, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length >= 3;
        }

        private Grid CreateDateStepperControl(
            string toolTip,
            out Button prevBtn,
            out TextBox box,
            out Button nextBtn,
            Action<int> stepAction,
            Action commitAction)
        {
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            prevBtn = ThemeManager.CreateFlatButton("◀", Brushes.Transparent, Brushes.Gray, 9.5, new Thickness(5, 3, 5, 3), 7);
            box = new TextBox
            {
                TextAlignment = TextAlignment.Center,
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 12,
                VerticalContentAlignment = VerticalAlignment.Center,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(4, 2, 4, 2),
                Margin = new Thickness(3, 0, 3, 0),
                MinWidth = 48,
                ToolTip = toolTip
            };
            nextBtn = ThemeManager.CreateFlatButton("▶", Brushes.Transparent, Brushes.Gray, 9.5, new Thickness(5, 3, 5, 3), 7);

            prevBtn.Click += delegate
            {
                if (stepAction != null) stepAction(-1);
            };
            nextBtn.Click += delegate
            {
                if (stepAction != null) stepAction(1);
            };
            box.KeyDown += delegate(object s, KeyEventArgs ke)
            {
                if (ke.Key == Key.Enter)
                {
                    if (commitAction != null) commitAction();
                    ke.Handled = true;
                }
            };
            box.LostKeyboardFocus += delegate
            {
                if (commitAction != null) commitAction();
            };

            Grid.SetColumn(prevBtn, 0);
            Grid.SetColumn(box, 1);
            Grid.SetColumn(nextBtn, 2);
            g.Children.Add(prevBtn);
            g.Children.Add(box);
            g.Children.Add(nextBtn);
            return g;
        }

        private static void ApplyStepperTheme(ThemePalette p, Button prevBtn, TextBox box, Button nextBtn)
        {
            if (p == null) return;
            if (prevBtn != null)
            {
                prevBtn.Background = p.PillBg;
                prevBtn.Foreground = p.TextSecondary;
            }
            if (nextBtn != null)
            {
                nextBtn.Background = p.PillBg;
                nextBtn.Foreground = p.TextSecondary;
            }
            if (box != null)
            {
                box.Background = p.InputBg;
                box.Foreground = p.TextPrimary;
                box.CaretBrush = p.TextPrimary;
                box.BorderBrush = p.Divider;
            }
        }

        private static bool ParseRangeFromBoxes(TextBox startBox, TextBox endBox, ref DateTime startDt, ref DateTime endDt)
        {
            bool changed = false;
            DateTime prevStart = startDt.Date;
            DateTime prevEnd = endDt.Date;

            if (startBox != null)
            {
                DateTime parsedStart;
                if (TodoItem.TryParseFlexibleDate(startBox.Text, prevStart, out parsedStart))
                {
                    if (parsedStart.Date != prevStart)
                    {
                        startDt = parsedStart.Date;
                        changed = true;
                    }
                }
            }

            if (endBox != null)
            {
                DateTime parsedEnd;
                if (TodoItem.TryParseFlexibleDate(endBox.Text, startDt, out parsedEnd))
                {
                    parsedEnd = parsedEnd.Date;
                    if (!ContainsExplicitYear(endBox.Text) && startDt.Month >= 10 && parsedEnd.Month <= 3 && parsedEnd < startDt)
                    {
                        parsedEnd = parsedEnd.AddYears(1);
                    }
                    if (parsedEnd != prevEnd)
                    {
                        endDt = parsedEnd;
                        changed = true;
                    }
                }
            }

            if (endDt < startDt)
            {
                DateTime tmp = startDt;
                startDt = endDt;
                endDt = tmp;
                changed = true;
            }
            return changed;
        }

        private void SyncRangeInputsFromState()
        {
            if (_newRangeEnd < _newRangeStart)
                _newRangeEnd = _newRangeStart;

            if (_rangeStartBox != null)
                _rangeStartBox.Text = FormatEditableDate(_newRangeStart);
            if (_rangeEndBox != null)
                _rangeEndBox.Text = FormatEditableDate(_newRangeEnd);
            if (_rangeDurationLabel != null)
            {
                int days = (_newRangeEnd.Date - _newRangeStart.Date).Days + 1;
                _rangeDurationLabel.Text = string.Format("共 {0} 天", Math.Max(1, days));
            }
            if (_rangeToggleBtn != null && _newTodoUseRange)
            {
                _rangeToggleBtn.Content = string.Format("📆 {0}/{1}–{2}/{3}",
                    _newRangeStart.Month, _newRangeStart.Day, _newRangeEnd.Month, _newRangeEnd.Day);
            }
        }

        private void CommitRangeTextInputs()
        {
            if (ParseRangeFromBoxes(_rangeStartBox, _rangeEndBox, ref _newRangeStart, ref _newRangeEnd))
                _rangeCustomEdited = true;
            SyncRangeInputsFromState();
        }

        private void EditTodoDateRange(TodoItem item)
        {
            if (item == null || _palette == null) return;

            string effS = item.GetEffectiveStartDate();
            string effE = item.GetEffectiveEndDate();
            int mode = 0; // 0 = 不限期, 1 = 單日, 2 = 日期區間
            if (item.HasDateRange()) mode = 2;
            else if (!string.IsNullOrEmpty(effE)) mode = 1;

            DateTime dlgStart = _getSelectedDate().Date;
            DateTime dlgEnd = dlgStart.AddDays(5);
            DateTime parsed;
            if (TodoItem.TryParseIsoDate(effS, out parsed))
                dlgStart = parsed.Date;
            if (TodoItem.TryParseIsoDate(effE, out parsed))
                dlgEnd = parsed.Date;
            else
                dlgEnd = dlgStart.AddDays(5);
            if (dlgEnd < dlgStart) dlgEnd = dlgStart;

            Window dlg = new Window
            {
                Title = "設定待辦日期 / 區間",
                Width = 370,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                WindowStyle = WindowStyle.ToolWindow,
                ResizeMode = ResizeMode.NoResize,
                Topmost = true,
                Background = _palette.IsDark ? ThemeManager.Freeze(Color.FromRgb(32, 34, 42)) : ThemeManager.Freeze(Color.FromRgb(245, 247, 250))
            };

            StackPanel sp = new StackPanel { Margin = new Thickness(16) };
            sp.Children.Add(new TextBlock
            {
                Text = item.Title,
                Foreground = _palette.TextPrimary,
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            });

            StackPanel modeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            Button modeNoneBtn = ThemeManager.CreateFlatButton("不限期", _palette.PillBg, _palette.TextSecondary, 11.5, new Thickness(11, 5, 11, 5), 9);
            Button modeSingleBtn = ThemeManager.CreateFlatButton("單日", _palette.PillBg, _palette.TextSecondary, 11.5, new Thickness(11, 5, 11, 5), 9);
            Button modeRangeBtn = ThemeManager.CreateFlatButton("日期區間", _palette.PillBg, _palette.TextSecondary, 11.5, new Thickness(11, 5, 11, 5), 9);
            modeNoneBtn.Margin = new Thickness(0, 0, 6, 0);
            modeSingleBtn.Margin = new Thickness(0, 0, 6, 0);
            modeRow.Children.Add(modeNoneBtn);
            modeRow.Children.Add(modeSingleBtn);
            modeRow.Children.Add(modeRangeBtn);
            sp.Children.Add(modeRow);

            StackPanel fieldsPanel = new StackPanel();
            TextBlock startLbl = new TextBlock
            {
                Text = "開始日期（例如 12-1 或 2026-12-01）：",
                Foreground = _palette.TextSecondary,
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 4)
            };
            Button sPrev;
            TextBox sBox = null;
            Button sNext;
            Button ePrev;
            TextBox eBox = null;
            Button eNext;

            TextBlock durationText = new TextBlock
            {
                Foreground = _palette.IosOrange,
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            Action syncDlgFields = delegate
            {
                if (mode == 2 && dlgEnd < dlgStart) dlgEnd = dlgStart;
                if (sBox != null) sBox.Text = FormatEditableDate(dlgStart);
                if (eBox != null) eBox.Text = FormatEditableDate(dlgEnd);
                int days = (dlgEnd.Date - dlgStart.Date).Days + 1;
                durationText.Text = string.Format("共 {0} 天", Math.Max(1, days));
            };

            Action commitDlgFields = delegate
            {
                if (mode == 1)
                {
                    DateTime pSingle;
                    if (sBox != null && TodoItem.TryParseFlexibleDate(sBox.Text, dlgStart, out pSingle))
                        dlgStart = pSingle.Date;
                }
                else if (mode == 2)
                {
                    ParseRangeFromBoxes(sBox, eBox, ref dlgStart, ref dlgEnd);
                }
                syncDlgFields();
            };

            Grid startStepper = CreateDateStepperControl(
                "輸入日期，例如 12-1 或 2026-12-01",
                out sPrev, out sBox, out sNext,
                delegate(int delta)
                {
                    commitDlgFields();
                    dlgStart = dlgStart.AddDays(delta);
                    if (mode == 2 && dlgStart > dlgEnd) dlgEnd = dlgStart;
                    syncDlgFields();
                },
                delegate { commitDlgFields(); });

            StackPanel endGroup = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            TextBlock endLbl = new TextBlock
            {
                Text = "結束日期（例如 12-6 或 2026-12-06）：",
                Foreground = _palette.TextSecondary,
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 4)
            };
            Grid endStepper = CreateDateStepperControl(
                "輸入結束日期，例如 12-6 或 2026-12-06",
                out ePrev, out eBox, out eNext,
                delegate(int delta)
                {
                    commitDlgFields();
                    dlgEnd = dlgEnd.AddDays(delta);
                    if (dlgEnd < dlgStart) dlgStart = dlgEnd;
                    syncDlgFields();
                },
                delegate { commitDlgFields(); });

            DockPanel dlgPresetsBar = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            StackPanel dlgPresets = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(dlgPresets, Dock.Left);
            int[] offsets = new int[] { 3, 5, 7 };
            foreach (int off in offsets)
            {
                int days = off;
                Button pb = ThemeManager.CreateFlatButton("+" + days + "天", _palette.PillBg, _palette.TextSecondary, 11, new Thickness(8, 3, 8, 3), 8);
                pb.Margin = new Thickness(0, 0, 6, 0);
                pb.Click += delegate
                {
                    DateTime ps;
                    if (sBox != null && TodoItem.TryParseFlexibleDate(sBox.Text, dlgStart, out ps))
                        dlgStart = ps.Date;
                    dlgEnd = dlgStart.AddDays(days);
                    syncDlgFields();
                };
                dlgPresets.Children.Add(pb);
            }
            DockPanel.SetDock(durationText, Dock.Right);
            dlgPresetsBar.Children.Add(dlgPresets);
            dlgPresetsBar.Children.Add(durationText);

            endGroup.Children.Add(endLbl);
            endGroup.Children.Add(endStepper);
            endGroup.Children.Add(dlgPresetsBar);

            fieldsPanel.Children.Add(startLbl);
            fieldsPanel.Children.Add(startStepper);
            fieldsPanel.Children.Add(endGroup);
            sp.Children.Add(fieldsPanel);

            ApplyStepperTheme(_palette, sPrev, sBox, sNext);
            ApplyStepperTheme(_palette, ePrev, eBox, eNext);
            Brush modalBoxBg = ThemeManager.Freeze(_palette.IsDark ? Color.FromRgb(48, 52, 66) : Colors.White);
            Brush modalBoxBorder = _palette.IsDark ? _palette.InputBorder : _palette.Divider;
            sBox.Background = modalBoxBg;
            sBox.BorderBrush = modalBoxBorder;
            eBox.Background = modalBoxBg;
            eBox.BorderBrush = modalBoxBorder;

            Action updateModeUi = delegate
            {
                modeNoneBtn.Background = mode == 0 ? _palette.IosBlue : _palette.PillBg;
                modeNoneBtn.Foreground = mode == 0 ? Brushes.White : _palette.TextSecondary;
                modeSingleBtn.Background = mode == 1 ? _palette.IosBlue : _palette.PillBg;
                modeSingleBtn.Foreground = mode == 1 ? Brushes.White : _palette.TextSecondary;
                modeRangeBtn.Background = mode == 2 ? _palette.IosBlue : _palette.PillBg;
                modeRangeBtn.Foreground = mode == 2 ? Brushes.White : _palette.TextSecondary;

                fieldsPanel.Visibility = mode == 0 ? Visibility.Collapsed : Visibility.Visible;
                endGroup.Visibility = mode == 2 ? Visibility.Visible : Visibility.Collapsed;
                startLbl.Text = mode == 1 ? "指定日期（例如 12-1 或 2026-12-01）：" : "開始日期（例如 12-1 或 2026-12-01）：";
            };

            modeNoneBtn.Click += delegate { mode = 0; updateModeUi(); };
            modeSingleBtn.Click += delegate { mode = 1; updateModeUi(); };
            modeRangeBtn.Click += delegate
            {
                mode = 2;
                if (dlgEnd <= dlgStart) dlgEnd = dlgStart.AddDays(5);
                syncDlgFields();
                updateModeUi();
            };

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            Button ok = ThemeManager.CreateFlatButton("確定", _palette.IosBlue, Brushes.White, 12, new Thickness(14, 5, 14, 5), 8);
            Button cancel = ThemeManager.CreateFlatButton("取消", _palette.PillBg, _palette.TextPrimary, 12, new Thickness(14, 5, 14, 5), 8);
            cancel.Margin = new Thickness(8, 0, 0, 0);

            bool accepted = false;
            ok.Click += delegate
            {
                commitDlgFields();
                accepted = true;
                dlg.Close();
            };
            cancel.Click += delegate { dlg.Close(); };

            btns.Children.Add(ok);
            btns.Children.Add(cancel);
            sp.Children.Add(btns);
            dlg.Content = sp;

            syncDlgFields();
            updateModeUi();
            dlg.ShowDialog();

            if (!accepted) return;

            if (mode == 0)
            {
                item.StartDate = "";
                item.DueDate = "";
            }
            else if (mode == 1)
            {
                item.StartDate = "";
                item.DueDate = dlgStart.ToString("yyyy-MM-dd");
            }
            else
            {
                item.StartDate = dlgStart.ToString("yyyy-MM-dd");
                item.DueDate = dlgEnd.ToString("yyyy-MM-dd");
            }
            item.NormalizeDateRange();
            item.Touch();
            _saveCallback();
            RefreshTodoList();
            _calendarRefreshCallback();
            if (_pulseCallback != null) _pulseCallback();
        }
    }
}
