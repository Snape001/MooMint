using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using Calendar = System.Windows.Controls.Calendar;

namespace MooMint
{
    internal sealed class Preferences : Window
    {
        private static readonly Brush Paper = ThemeBrush(249, 249, 242, SystemColors.WindowBrush);
        private static readonly Brush Surface = ThemeBrush(255, 255, 250, SystemColors.WindowBrush);
        private static readonly Brush Ink = ThemeBrush(23, 54, 42, SystemColors.WindowTextBrush);
        private static readonly Brush Muted = ThemeBrush(76, 102, 90, SystemColors.WindowTextBrush);
        private static readonly Brush Outline = ThemeBrush(188, 202, 185, SystemColors.WindowTextBrush);
        private static readonly Brush Rule = ThemeBrush(216, 223, 212, SystemColors.WindowTextBrush);
        private static readonly Brush FocusOutline = ThemeBrush(61, 112, 78, SystemColors.HighlightBrush);
        private static readonly Brush Mint = ThemeBrush(215, 233, 199, SystemColors.WindowBrush);
        private static readonly Brush DarkSurface = ThemeBrush(32, 63, 51, SystemColors.HighlightBrush);
        private static readonly Brush OnDark = ThemeBrush(250, 251, 240, SystemColors.HighlightTextBrush);
        private static readonly Brush DarkHover = ThemeBrush(49, 87, 69, SystemColors.HighlightBrush);
        private static readonly Brush Hover = ThemeBrush(233, 242, 216, SystemColors.WindowBrush);
        private static readonly Brush ErrorInk = ThemeBrush(145, 38, 41, SystemColors.WindowTextBrush);

        private readonly Action<Settings, bool> save;
        private readonly TextBox dateInput;
        private readonly TextBox rateInput;
        private readonly TextBox startInput;
        private readonly TextBox endInput;
        private readonly CheckBox lunchEnabled;
        private readonly CheckBox startupEnabled;
        private readonly TextBox lunchStartInput;
        private readonly TextBox lunchEndInput;
        private readonly TimeSpan savedLunchStart;
        private readonly TimeSpan savedLunchEnd;
        private readonly ToggleButton[] workdayButtons;
        private readonly TextBlock errorText;
        private readonly Button saveButton;
        private readonly Calendar calendar;
        private readonly Popup calendarPopup;
        private NativeRect workArea;

        public Preferences(Window owner, Settings initial, bool? launchAtLogin, Action<Settings, bool> save)
        {
            if (initial == null)
                throw new ArgumentNullException("initial");
            if (save == null)
                throw new ArgumentNullException("save");

            this.save = save;
            if (owner != null)
                Owner = owner;

            Title = "MooMint · 计薪设置";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            WindowStartupLocation = owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Width = 542;
            SizeToContent = SizeToContent.Height;
            Foreground = Ink;
            FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
            FontSize = 14;
            Language = XmlLanguage.GetLanguage("zh-CN");
            UseLayoutRounding = true;

            dateInput = Input(initial.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            rateInput = Input(initial.DailyRate.ToString("0.############################", CultureInfo.CurrentCulture));
            startInput = Input(FormatTime(initial.WorkStart));
            endInput = Input(FormatTime(initial.WorkEnd));
            lunchEnabled = Switch("午休不计薪", initial.LunchEnabled);
            startupEnabled = Switch("开机自启", launchAtLogin == true);
            startupEnabled.IsEnabled = launchAtLogin.HasValue;
            savedLunchStart = initial.LunchStart;
            savedLunchEnd = initial.LunchEnd;
            lunchStartInput = Input(FormatTime(savedLunchStart));
            lunchEndInput = Input(FormatTime(savedLunchEnd));
            workdayButtons = WorkdayButtons(initial.WorkdayMask);

            calendar = new Calendar { Language = Language };
            AutomationProperties.SetName(calendar, "实习开始日期日历");
            calendarPopup = new Popup
            {
                Child = calendar,
                Placement = PlacementMode.Bottom,
                StaysOpen = false
            };
            calendar.AddHandler(MouseLeftButtonUpEvent, new MouseButtonEventHandler(CalendarDayClicked), true);
            calendar.PreviewKeyDown += CalendarKeyDown;
            calendarPopup.Opened += delegate { calendar.Focus(); };
            dateInput.PreviewKeyDown += delegate(object sender, KeyEventArgs args)
            {
                if (args.Key == Key.System && args.SystemKey == Key.Down && Keyboard.Modifiers == ModifierKeys.Alt)
                {
                    OpenCalendar();
                    args.Handled = true;
                }
            };

            errorText = Label(String.Empty, 13, FontWeights.SemiBold, ErrorInk);
            errorText.Margin = new Thickness(0, 0, 0, 10);
            errorText.Visibility = Visibility.Collapsed;
            AutomationProperties.SetLiveSetting(errorText, AutomationLiveSetting.Assertive);

            saveButton = ActionButton("保存设置", true);
            saveButton.IsDefault = true;
            saveButton.Click += SaveClicked;
            Content = BuildLayout();
            FocusManager.SetFocusedElement(this, dateInput);
            SourceInitialized += ConstrainToOwnerScreen;
            ContentRendered += delegate { PositionOnScreen(true); };
            SizeChanged += delegate(object sender, SizeChangedEventArgs e)
            {
                if (IsLoaded && e.NewSize.Height > e.PreviousSize.Height)
                    Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(delegate { PositionOnScreen(false); }));
            };
        }

        private UIElement BuildLayout()
        {
            Grid layout;
            using (var stream = typeof(Preferences).Assembly.GetManifestResourceStream("MooMint.PreferencesFrame.xaml"))
                layout = (Grid)XamlReader.Load(stream);
            layout.Resources["Paper"] = Paper;
            layout.Resources["Footer"] = Surface;
            layout.Resources["Rule"] = Rule;
            layout.Resources["Edge"] = Outline;
            layout.Resources["DarkSurface"] = DarkSurface;
            layout.Resources["OnDark"] = OnDark;
            layout.Resources["Mint"] = SystemParameters.HighContrast ? OnDark : Mint;
            layout.Resources["HeaderButton"] = DarkHover;
            layout.Resources["HeaderHover"] = ThemeBrush(65, 105, 83, SystemColors.HighlightBrush);
            ((Button)layout.FindName("CloseSettings")).Click += delegate { Close(); };
            ((Border)layout.FindName("DragArea")).MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs args)
            {
                if (args.LeftButton == MouseButtonState.Pressed) DragMove();
            };
            lunchEnabled.Template = startupEnabled.Template = (ControlTemplate)layout.Resources["SettingsSwitch"];

            var form = new StackPanel { Margin = new Thickness(25, 19, 25, 16) };
            var date = Field("实习开始日期", dateInput, DateFieldAccessory(), "日期格式 YYYY-MM-DD，按 Alt+向下打开日历");
            var rate = Field("日薪", rateInput, Unit("元／天"), "输入一个完整工作日的薪资，单位为元");
            form.Children.Add(Pair(date, rate));

            var start = Field("上班时间", startInput, TimeFieldAccessory(startInput, "上班时间", false),
                "24 小时制，例如 09:30，按 Alt+向下选择时间");
            var end = Field("下班时间", endInput, TimeFieldAccessory(endInput, "下班时间", true),
                "24 小时制，例如 18:30，结束于午夜可填 24:00，按 Alt+向下选择时间");
            var times = Pair(start, end);
            times.Margin = new Thickness(0, 15, 0, 0);
            form.Children.Add(times);

            var timeHint = Label("直接输入时分或从列表选择。午夜下班填 24:00。", 12, FontWeights.Normal, Muted);
            timeHint.Margin = new Thickness(0, 6, 0, 0);
            form.Children.Add(timeHint);
            form.Children.Add(BuildLunchSection());

            var workdaysTitle = Label("计薪日", 14, FontWeights.SemiBold, Ink);
            workdaysTitle.Margin = new Thickness(0, 15, 0, 3);
            form.Children.Add(workdaysTitle);

            var hint = Label("点选每周上班的日子。留空表示全周休息。", 12, FontWeights.Normal, Muted);
            hint.Margin = new Thickness(0, 0, 0, 8);
            form.Children.Add(hint);

            var week = new WrapPanel();
            foreach (ToggleButton button in workdayButtons)
                week.Children.Add(button);
            form.Children.Add(week);

            var startupRow = new DockPanel { Margin = new Thickness(0, 9, 0, 0) };
            startupRow.Children.Add(startupEnabled);
            var startupHint = Label(startupEnabled.IsEnabled ? "登录 Windows 后自动打开 MooMint" : "无法读取 Windows 启动设置",
                12, FontWeights.Normal, Muted);
            startupHint.HorizontalAlignment = HorizontalAlignment.Right;
            startupHint.VerticalAlignment = VerticalAlignment.Center;
            startupRow.Children.Add(startupHint);
            form.Children.Add(startupRow);

            ((ScrollViewer)layout.FindName("FormScroll")).Content = form;

            var footer = new StackPanel { Margin = new Thickness(25, 12, 25, 12) };
            footer.Children.Add(errorText);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = ActionButton("取消", false);
            cancel.IsCancel = true;
            cancel.Margin = new Thickness(0, 0, 9, 0);
            actions.Children.Add(cancel);
            actions.Children.Add(saveButton);
            var bottom = new Grid();
            bottom.ColumnDefinitions.Add(new ColumnDefinition());
            bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var saveHint = Label("保存后会重新计算薪资。", 12, FontWeights.Normal, Muted);
            saveHint.Margin = new Thickness(0, 0, 10, 0);
            saveHint.VerticalAlignment = VerticalAlignment.Center;
            bottom.Children.Add(saveHint);
            Grid.SetColumn(actions, 1);
            bottom.Children.Add(actions);
            footer.Children.Add(bottom);
            ((ContentControl)layout.FindName("FooterContent")).Content = footer;
            return layout;
        }

        private static CheckBox Switch(string label, bool enabled)
        {
            return new CheckBox
            {
                Content = label,
                IsChecked = enabled,
                Foreground = Ink,
                FontWeight = FontWeights.SemiBold,
                MinHeight = 26,
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };
        }

        private FrameworkElement BuildLunchSection()
        {
            var section = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            section.Children.Add(lunchEnabled);

            var start = Field("午休开始", lunchStartInput, TimeFieldAccessory(lunchStartInput, "午休开始时间", false),
                "24 小时制，例如 12:00，按 Alt+向下选择时间");
            var end = Field("午休结束", lunchEndInput, TimeFieldAccessory(lunchEndInput, "午休结束时间", true),
                "24 小时制，例如 13:00，午夜可填 24:00，按 Alt+向下选择时间");
            var times = Pair(start, end);
            times.Margin = new Thickness(0, 6, 0, 0);
            times.Visibility = lunchEnabled.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            lunchEnabled.Checked += delegate { times.Visibility = Visibility.Visible; };
            lunchEnabled.Unchecked += delegate { times.Visibility = Visibility.Collapsed; };
            section.Children.Add(times);
            return section;
        }

        private FrameworkElement DateFieldAccessory()
        {
            var icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 2,4 L 16,4 16,16 2,16 Z M 5,2 L 5,6 M 13,2 L 13,6 M 2,8 L 16,8"),
                Stroke = Ink,
                StrokeThickness = 1.35,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                IsHitTestVisible = false
            };
            var button = PickerButton(icon, "选择实习开始日期");
            button.Click += delegate { OpenCalendar(); };
            calendarPopup.PlacementTarget = dateInput;
            return button;
        }

        private static FrameworkElement TimeFieldAccessory(TextBox input, string field, bool allowMidnightEnd)
        {
            var icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 2,5 L 7,10 12,5"),
                Stroke = Ink,
                StrokeThickness = 1.5,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                IsHitTestVisible = false
            };
            var button = PickerButton(icon, "选择" + field);
            var list = new ListBox { MaxHeight = 224, Background = Surface, Foreground = Ink, BorderBrush = Outline };
            AutomationProperties.SetName(list, field + "预设列表");
            var lastPreset = allowMidnightEnd ? 1440 : 1410;
            for (int minute = 0; minute <= lastPreset; minute += 30)
                list.Items.Add(FormatTime(TimeSpan.FromMinutes(minute)));

            var popup = new Popup { Child = list, Placement = PlacementMode.Bottom, PlacementTarget = input, StaysOpen = false };
            Action open = delegate
            {
                TimeSpan time;
                list.MinWidth = input.ActualWidth + button.ActualWidth;
                list.SelectedIndex = TryReadTime(input.Text, allowMidnightEnd, out time) ? (int)time.TotalMinutes / 30 : 18;
                popup.IsOpen = true;
            };
            Action commit = delegate
            {
                if (list.SelectedItem != null)
                    input.Text = (string)list.SelectedItem;
                popup.IsOpen = false;
                input.Focus();
            };
            popup.Opened += delegate
            {
                list.ScrollIntoView(list.SelectedItem);
                list.UpdateLayout();
                var selected = list.ItemContainerGenerator.ContainerFromIndex(list.SelectedIndex) as ListBoxItem;
                Keyboard.Focus(selected == null ? (IInputElement)list : selected);
            };
            list.PreviewKeyDown += delegate(object sender, KeyEventArgs args)
            {
                if (args.Key == Key.Enter || args.Key == Key.Space)
                {
                    commit();
                    args.Handled = true;
                }
                if (args.Key == Key.Escape)
                {
                    popup.IsOpen = false;
                    input.Focus();
                    args.Handled = true;
                }
            };
            list.PreviewMouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs args)
            {
                var item = ItemsControl.ContainerFromElement(list, args.OriginalSource as DependencyObject) as ListBoxItem;
                if (item != null)
                {
                    list.SelectedItem = item.Content;
                    commit();
                    args.Handled = true;
                }
            };
            input.PreviewKeyDown += delegate(object sender, KeyEventArgs args)
            {
                if (args.Key == Key.System && args.SystemKey == Key.Down && Keyboard.Modifiers == ModifierKeys.Alt)
                {
                    open();
                    args.Handled = true;
                }
            };
            button.Click += delegate { open(); };
            return button;
        }

        private static Button PickerButton(FrameworkElement icon, string name)
        {
            var button = new Button
            {
                Content = icon,
                Width = 32,
                Margin = new Thickness(0, 3, 3, 3),
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                Template = ButtonTemplate(),
                ToolTip = name
            };
            AutomationProperties.SetName(button, name);
            return button;
        }

        private void OpenCalendar()
        {
            DateTime date;
            if (!TryReadDate(dateInput.Text, out date))
                date = DateTime.Today;
            calendar.DisplayMode = CalendarMode.Month;
            calendar.DisplayDate = date;
            calendar.SelectedDate = date;
            calendarPopup.IsOpen = true;
        }

        private void CalendarDayClicked(object sender, MouseButtonEventArgs args)
        {
            var hit = args.OriginalSource as Visual;
            while (hit != null && hit != calendar)
            {
                var day = hit as CalendarDayButton;
                if (day != null && day.IsEnabled && day.DataContext is DateTime)
                {
                    CommitDate((DateTime)day.DataContext);
                    return;
                }
                hit = VisualTreeHelper.GetParent(hit) as Visual;
            }
        }

        private void CommitDate(DateTime date)
        {
            dateInput.Text = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            calendarPopup.IsOpen = false;
            dateInput.Focus();
        }

        private void CalendarKeyDown(object sender, KeyEventArgs args)
        {
            if ((args.Key == Key.Enter || args.Key == Key.Space) && calendar.DisplayMode == CalendarMode.Month && calendar.SelectedDate.HasValue)
            {
                CommitDate(calendar.SelectedDate.Value);
                args.Handled = true;
                return;
            }
            if (args.Key != Key.Escape)
                return;

            calendarPopup.IsOpen = false;
            dateInput.Focus();
            args.Handled = true;
        }

        private void SaveClicked(object sender, RoutedEventArgs args)
        {
            DateTime date;
            decimal rate;
            TimeSpan start;
            TimeSpan end;
            if (!TryReadDate(dateInput.Text, out date))
            {
                ShowError("请输入有效的实习开始日期，例如 2026-08-03。", dateInput);
                return;
            }
            if (!TryReadRate(rateInput.Text, out rate))
            {
                ShowError("请输入有效的日薪金额，例如 150 或 150.50。", rateInput);
                return;
            }
            if (!TryReadTime(startInput.Text, false, out start))
            {
                ShowError("请输入 24 小时制的上班时间，例如 09:30。", startInput);
                return;
            }
            if (!TryReadTime(endInput.Text, true, out end))
            {
                ShowError("请输入 24 小时制的下班时间，例如 18:30。", endInput);
                return;
            }

            var settings = new Settings
            {
                StartDate = date,
                DailyRate = rate,
                WorkStart = start,
                WorkEnd = end,
                LunchStart = savedLunchStart,
                LunchEnd = savedLunchEnd,
                WorkdayMask = SelectedWorkdays()
            };

            string error;
            if (!settings.TryValidate(out error))
            {
                ShowError(error, end <= start ? endInput : rateInput);
                return;
            }
            if (lunchEnabled.IsChecked == true && !TryApplyLunch(settings))
                return;

            saveButton.IsEnabled = false;
            try
            {
                save(settings, startupEnabled.IsChecked == true);
            }
            catch (Exception exception)
            {
                saveButton.IsEnabled = true;
                ShowError("保存失败。" + exception.Message, null);
                return;
            }

            DialogResult = true;
        }

        private bool TryApplyLunch(Settings settings)
        {
            TimeSpan start;
            TimeSpan end;
            if (!TryReadTime(lunchStartInput.Text, false, out start))
            {
                ShowError("请输入 24 小时制的午休开始时间，例如 12:00。", lunchStartInput);
                return false;
            }
            if (!TryReadTime(lunchEndInput.Text, true, out end))
            {
                ShowError("请输入 24 小时制的午休结束时间，例如 13:00。", lunchEndInput);
                return false;
            }

            settings.LunchEnabled = true;
            settings.LunchStart = start;
            settings.LunchEnd = end;
            string error;
            if (settings.TryValidate(out error))
                return true;

            ShowError(error, start < settings.WorkStart || start >= settings.WorkEnd ? lunchStartInput : lunchEndInput);
            return false;
        }

        private void ShowError(string message, TextBox input)
        {
            errorText.Text = message;
            errorText.Visibility = Visibility.Visible;
            AutomationPeer peer = UIElementAutomationPeer.CreatePeerForElement(errorText);
            if (peer != null)
                peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);

            if (input != null)
                SelectSetting(input);
        }

        private static string Normalize(string value)
        {
            return value.Trim().Normalize(NormalizationForm.FormKC);
        }

        private static bool TryReadDate(string value, out DateTime date)
        {
            return DateTime.TryParseExact(Normalize(value), new[] { "yyyy-M-d", "yyyy/M/d", "yyyy年M月d日" },
                CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }

        private static bool TryReadRate(string value, out decimal rate)
        {
            string text = Normalize(value);
            const NumberStyles style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
            return decimal.TryParse(text, style, CultureInfo.CurrentCulture, out rate)
                || decimal.TryParse(text, style, CultureInfo.InvariantCulture, out rate);
        }

        private static bool TryReadTime(string value, bool allowMidnightEnd, out TimeSpan time)
        {
            string text = Normalize(value);
            if (allowMidnightEnd && (text == "24:00" || text == "24时00分"))
            {
                time = TimeSpan.FromDays(1);
                return true;
            }

            DateTime parsed;
            bool valid = DateTime.TryParseExact(text, new[] { "H:mm", "H时mm分", "H:mm:ss", "H:mm:ss.FFFFFFF" },
                CultureInfo.InvariantCulture, DateTimeStyles.NoCurrentDateDefault, out parsed);
            time = parsed.TimeOfDay;
            return valid;
        }

        private static string FormatTime(TimeSpan value)
        {
            if (value == TimeSpan.FromDays(1))
                return "24:00";
            if (value < TimeSpan.Zero || value > TimeSpan.FromDays(1) || value.Ticks % TimeSpan.TicksPerMinute != 0)
                return value.ToString("c", CultureInfo.InvariantCulture);
            return value.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        }

        private static TextBox Input(string value)
        {
            return new TextBox
            {
                Text = value,
                Background = Brushes.Transparent,
                Foreground = Ink,
                CaretBrush = Ink,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(10, 0, 4, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                FontSize = 15,
                MaxLength = 40
            };
        }

        private static TextBlock Label(string text, double size, FontWeight weight, Brush color)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = size,
                FontWeight = weight,
                Foreground = color,
                TextWrapping = TextWrapping.Wrap
            };
        }

        private static TextBlock Unit(string text)
        {
            var label = Label(text, 12, FontWeights.Normal, Muted);
            label.VerticalAlignment = VerticalAlignment.Center;
            label.Margin = new Thickness(3, 0, 10, 0);
            return label;
        }

        private static FrameworkElement Field(string title, TextBox input, FrameworkElement accessory, string hint)
        {
            var label = Label(title, 14, FontWeights.SemiBold, Ink);
            label.Margin = new Thickness(0, 0, 0, 6);
            AutomationProperties.SetLabeledBy(input, label);
            AutomationProperties.SetHelpText(input, hint);

            var interior = new Grid();
            interior.ColumnDefinitions.Add(new ColumnDefinition());
            interior.Children.Add(input);
            if (accessory != null)
            {
                interior.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(accessory, 1);
                interior.Children.Add(accessory);
            }

            var outline = new Style(typeof(Border));
            outline.Setters.Add(new Setter(Border.BorderBrushProperty, Outline));
            var focused = new Trigger { Property = IsKeyboardFocusWithinProperty, Value = true };
            focused.Setters.Add(new Setter(Border.BorderBrushProperty, FocusOutline));
            outline.Triggers.Add(focused);
            var field = new Border
            {
                Child = interior,
                Style = outline,
                Background = Surface,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Height = 41
            };
            var stack = new StackPanel();
            stack.Children.Add(label);
            stack.Children.Add(field);
            return stack;
        }

        private static Grid Pair(FrameworkElement left, FrameworkElement right)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.Children.Add(left);
            Grid.SetColumn(right, 2);
            grid.Children.Add(right);
            return grid;
        }

        private int SelectedWorkdays()
        {
            int mask = 0;
            for (int day = 0; day < workdayButtons.Length; day++)
            {
                if (workdayButtons[day].IsChecked == true)
                    mask |= 1 << day;
            }
            return mask;
        }

        private static ToggleButton[] WorkdayButtons(int mask)
        {
            var names = new[] { "周一", "周二", "周三", "周四", "周五", "周六", "周日" };
            var buttons = new ToggleButton[names.Length];
            var template = WorkdayTemplate();
            for (int day = 0; day < names.Length; day++)
            {
                var button = new ToggleButton
                {
                    Content = names[day],
                    IsChecked = (mask & (1 << day)) != 0,
                    Foreground = Ink,
                    FontWeight = FontWeights.SemiBold,
                    FontSize = 13,
                    Width = 54,
                    Height = 54,
                    Margin = new Thickness(0, 0, day == names.Length - 1 ? 0 : 8, 6),
                    Template = template
                };
                AutomationProperties.SetName(button, names[day] + "计薪");
                buttons[day] = button;
            }
            return buttons;
        }

        private static ControlTemplate WorkdayTemplate()
        {
            var border = new FrameworkElementFactory(typeof(Border), "Card");
            border.SetValue(Border.BackgroundProperty, Surface);
            border.SetValue(Border.BorderBrushProperty, Outline);
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            var stack = new FrameworkElementFactory(typeof(StackPanel));
            stack.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(stack);

            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            stack.AppendChild(presenter);

            var check = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path), "Check");
            check.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M 1,4 L 4,7 10,1"));
            check.SetValue(System.Windows.Shapes.Path.StrokeProperty, Ink);
            check.SetValue(System.Windows.Shapes.Path.StrokeThicknessProperty, 1.5);
            check.SetValue(System.Windows.Shapes.Path.StrokeLineJoinProperty, PenLineJoin.Round);
            check.SetValue(System.Windows.Shapes.Path.StrokeStartLineCapProperty, PenLineCap.Round);
            check.SetValue(System.Windows.Shapes.Path.StrokeEndLineCapProperty, PenLineCap.Round);
            check.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            check.SetValue(MarginProperty, new Thickness(0, 4, 0, 0));
            check.SetValue(VisibilityProperty, Visibility.Hidden);
            stack.AppendChild(check);

            var template = new ControlTemplate(typeof(ToggleButton)) { VisualTree = border };
            var hovering = new Trigger { Property = IsMouseOverProperty, Value = true };
            hovering.Setters.Add(new Setter(Border.BackgroundProperty, Hover, "Card"));
            template.Triggers.Add(hovering);
            var selected = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            selected.Setters.Add(new Setter(Border.BackgroundProperty, Mint, "Card"));
            selected.Setters.Add(new Setter(Border.BorderBrushProperty, FocusOutline, "Card"));
            selected.Setters.Add(new Setter(VisibilityProperty, Visibility.Visible, "Check"));
            template.Triggers.Add(selected);
            var focused = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
            focused.Setters.Add(new Setter(Border.BorderBrushProperty, Ink, "Card"));
            focused.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "Card"));
            template.Triggers.Add(focused);
            return template;
        }

        private static Button ActionButton(string text, bool primary)
        {
            return new Button
            {
                Content = text,
                Foreground = primary ? OnDark : Ink,
                Background = primary ? DarkSurface : Surface,
                BorderBrush = primary ? DarkSurface : Outline,
                MinWidth = primary ? 98 : 66,
                Height = 38,
                FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal,
                Template = ButtonTemplate(primary),
                Cursor = Cursors.Hand
            };
        }

        private static ControlTemplate ButtonTemplate(bool primary = false)
        {
            var border = new FrameworkElementFactory(typeof(Border), "ButtonBorder");
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(presenter);
            var template = new ControlTemplate(typeof(Button)) { VisualTree = border };

            var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, primary ? DarkHover : Hover, "ButtonBorder"));
            template.Triggers.Add(hover);
            var focus = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, primary ? OnDark : Ink, "ButtonBorder"));
            template.Triggers.Add(focus);
            var disabled = new Trigger { Property = IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(OpacityProperty, 0.55, "ButtonBorder"));
            template.Triggers.Add(disabled);
            return template;
        }

        private static Brush ThemeBrush(byte r, byte g, byte b, Brush highContrast)
        {
            if (SystemParameters.HighContrast)
                return highContrast;

            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private void ConstrainToOwnerScreen(object sender, EventArgs args)
        {
            var dialog = (HwndSource)PresentationSource.FromVisual(this);
            var ownerSource = Owner == null ? dialog : PresentationSource.FromVisual(Owner) as HwndSource;
            if (ownerSource == null)
                ownerSource = dialog;

            const uint MonitorDefaultToNearest = 2;
            var monitor = MonitorFromWindow(ownerSource.Handle, MonitorDefaultToNearest);
            var monitorInfo = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            if (!GetMonitorInfo(monitor, ref monitorInfo))
                return;

            workArea = monitorInfo.Work;
            Matrix toDevice = ownerSource.CompositionTarget.TransformToDevice;
            MaxWidth = (workArea.Right - workArea.Left) / toDevice.M11;
            MaxHeight = (workArea.Bottom - workArea.Top) / toDevice.M22;
            Width = Math.Min(Width, MaxWidth);
        }

        private static void SelectSetting(Control control)
        {
            control.BringIntoView();
            control.Focus();
            var input = control as TextBox;
            if (input != null)
                input.SelectAll();
        }

        private void PositionOnScreen(bool center)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            NativeRect bounds;
            if (hwnd == IntPtr.Zero || workArea.Right <= workArea.Left || !GetWindowRect(hwnd, out bounds))
                return;

            var area = workArea;
            if (!center)
            {
                var monitorInfo = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
                if (GetMonitorInfo(MonitorFromWindow(hwnd, 2), ref monitorInfo)) area = monitorInfo.Work;
            }
            int roomX = Math.Max(0, area.Right - area.Left - (bounds.Right - bounds.Left));
            int roomY = Math.Max(0, area.Bottom - area.Top - (bounds.Bottom - bounds.Top));
            int x = area.Left + (center ? roomX / 2 : Math.Max(0, Math.Min(bounds.Left - area.Left, roomX)));
            int y = area.Top + (center ? roomY / 2 : Math.Max(0, Math.Min(bounds.Top - area.Top, roomY)));
            if (x == bounds.Left && y == bounds.Top) return;
            const uint NoSize = 0x0001, NoZOrder = 0x0004, NoActivate = 0x0010;
            SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, NoSize | NoZOrder | NoActivate);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int Size;
            public NativeRect Monitor;
            public NativeRect Work;
            public uint Flags;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
    }
}
