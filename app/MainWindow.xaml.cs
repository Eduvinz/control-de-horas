using System;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace ControlDeHoras;

public partial class MainWindow : Window
{
    Store S;
    readonly string dir, file, photoDir;
    readonly DispatcherTimer tick = new() { Interval = TimeSpan.FromMilliseconds(250) };
    bool ready, saveWarned, reportStarted;
    readonly Dictionary<Guid, DetailWindow> details = new();
    InvoiceWindow invoiceWindow;
    string lastState;
    List<Entry> lastRep = new();
    DateTime? repFrom, repTo;

    // dark cut / copy / paste menu for every text box (the built-in one is white)
    static MainWindow()
    {
        EventManager.RegisterClassHandler(typeof(TextBox), PreviewMouseRightButtonDownEvent, new MouseButtonEventHandler((s, e) =>
        {
            var box = (TextBox)s;
            var menu = new ContextMenu { MinWidth = 140 };
            foreach (var (name, command) in new[] { ("Cut", ApplicationCommands.Cut), ("Copy", ApplicationCommands.Copy), ("Paste", ApplicationCommands.Paste), ("Select all", ApplicationCommands.SelectAll) })
                menu.Items.Add(new MenuItem { Header = Lang.T(name), Command = command, CommandTarget = box });
            box.ContextMenu = menu;
        }));
    }

    public MainWindow()
    {
        InitializeComponent();
        dir = Environment.GetEnvironmentVariable("CONTROL_DE_HORAS_DATA") is { Length: > 0 } custom ? custom : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ControlDeHoras");
        file = Path.Combine(dir, "data.json");
        photoDir = Path.Combine(dir, "photos");
        var legacyFile = Path.Combine(dir, "datos.json");   // file name used by older versions
        if (!File.Exists(file) && File.Exists(legacyFile)) { try { File.Copy(legacyFile, file); } catch { } }
        S = LoadStore();
        if (S.Lang != "es" && S.Lang != "en") S.Lang = Lang.Detect();
        Lang.Set(S.Lang);
        foreach (var t in S.Todos) if (!string.IsNullOrWhiteSpace(t.Link)) { if (!t.Links.Contains(t.Link)) t.Links.Insert(0, t.Link); t.Link = ""; }

        CurBox.Text = S.Currency;
        RateBox.Text = S.Rate.ToString("0.##");
        TaskBox.Text = S.CurrentTask ?? "";
        TimerText.FontSize = S.TimerFont;
        Root.LayoutTransform = new ScaleTransform(S.Zoom, S.Zoom);
        Topmost = S.Pinned;
        PaintPin();
        MDate.Text = DateTime.Today.ToString("yyyy-MM-dd");
        if (S.Expanded) { PanelBox.Visibility = Visibility.Visible; ShowTab("Log"); }
        ready = true;

        tick.Tick += (s, e) => UpdateUi();
        tick.Start();
        InitTray();
        ApplyLang();
        Closing += (s, e) =>
        {
            foreach (var w in Application.Current.Windows.OfType<Window>().Where(w => w != this).ToList()) w.Close();
            S.CurrentTask = TaskBox.Text; Save();
        };
        TaskBox.LostFocus += (s, e) => { S.CurrentTask = TaskBox.Text; Save(); };
    }

    // ---------- persistence ----------
    // the window position is "NaN" until the bar is dragged; without this option nothing could be saved
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };
    Store LoadStore()
    {
        try { if (File.Exists(file)) return JsonSerializer.Deserialize<Store>(File.ReadAllText(file), Json) ?? new Store(); }
        catch (Exception ex)
        {
            var copy = file + ".corrupto-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            try { File.Copy(file, copy); }
            catch
            {
                // without a copy, continuing would overwrite the only data file
                MessageBox.Show(Lang.T("Your data file could not be read, so the app will close without touching it:\n{0}", ex.Message));
                Environment.Exit(1);
            }
            MessageBox.Show(Lang.T("Your data file could not be read. A copy was kept here:\n{0}", copy));
        }
        return new Store();
    }

    void Save()
    {
        try
        {
            Directory.CreateDirectory(dir);
            var tmp = file + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(S, Json));
            File.Move(tmp, file, true);
            saveWarned = false;
        }
        catch (Exception ex)
        {
            if (saveWarned) return;
            saveWarned = true;
            MessageBox.Show(Lang.T("Your data could not be saved:\n{0}", ex.Message));
        }
    }

    // ---------- position and window ----------
    void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var wa = SystemParameters.WorkArea;
        if (S.Dock == "None" && !double.IsNaN(S.Left) && !double.IsNaN(S.Top)) { Left = S.Left; Top = S.Top; }
        else { if (S.Dock == "None") S.Dock = "Top"; }
        Reposition();
    }

    void Window_SizeChanged(object sender, SizeChangedEventArgs e) => Reposition();

    void Reposition()
    {
        if (!IsLoaded) return;
        var wa = SystemParameters.WorkArea;
        if (S.Dock == "Top" || S.Dock == "Bottom")
        {
            Left = wa.Left + (wa.Width - ActualWidth) / 2;
            Top = S.Dock == "Top" ? wa.Top : wa.Bottom - ActualHeight;
        }
        else
        {
            // on the main screen respect the taskbar; on another screen only keep it inside the desktop
            double cx = Left + ActualWidth / 2, cy = Top + ActualHeight / 2;
            if (cx < 0 || cy < 0 || cx > SystemParameters.PrimaryScreenWidth || cy > SystemParameters.PrimaryScreenHeight)
                wa = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            if (Left + ActualWidth > wa.Right) Left = wa.Right - ActualWidth;
            if (Top + ActualHeight > wa.Bottom) Top = wa.Bottom - ActualHeight;
            if (Left < wa.Left) Left = wa.Left;
            if (Top < wa.Top) Top = wa.Top;
        }
    }

    void Strip_Down(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed) return;
        DependencyObject d = e.OriginalSource as DependencyObject;
        while (d != null && d != Strip)
        {
            if (d is TextBoxBase || d is ButtonBase) return;
            d = (d is Visual || d is System.Windows.Media.Media3D.Visual3D) ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        DragMove();
        S.Dock = "None"; S.Left = Left; S.Top = Top; Save();
    }

    void DockTop_Click(object s, RoutedEventArgs e) { S.Dock = "Top"; Reposition(); Save(); }
    void DockBottom_Click(object s, RoutedEventArgs e) { S.Dock = "Bottom"; Reposition(); Save(); }

    void Pin_Click(object s, RoutedEventArgs e)
    {
        S.Pinned = !S.Pinned; Topmost = S.Pinned;
        PaintPin();
        Save();
    }

    void PaintPin()
    {
        BtnPin.Content = S.Pinned ? "" : "";
        BtnPin.Foreground = S.Pinned ? new SolidColorBrush(Color.FromRgb(0x5B, 0x8C, 0xFF)) : new SolidColorBrush(Color.FromRgb(0x8E, 0x8E, 0x9A));
    }

    void TaskBox_KeyDown(object s, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { AddTaskFromBar_Click(s, e); e.Handled = true; }
    }

    void AddTaskFromBar_Click(object s, RoutedEventArgs e)
    {
        var t = TaskBox.Text.Trim();
        if (t.Length == 0) { Toast(Lang.T("Type a task first"), false); TaskBox.Focus(); return; }
        if (S.Todos.Any(x => string.Equals(x.Text, t, StringComparison.OrdinalIgnoreCase))) { Toast(Lang.T("Already in Tasks"), false); return; }
        S.Todos.Add(new Todo { Text = t });
        S.CurrentTask = t; Save(); RefreshTodos();
        Toast(Lang.T("✓ Added to Tasks"), true);
    }

    void Toast(string msg, bool ok)
    {
        ToastText.Text = msg;
        ToastText.Foreground = ok ? new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80)) : new SolidColorBrush(Color.FromRgb(0xF5, 0xB5, 0x44));
        var anim = new DoubleAnimationUsingKeyFrames();
        anim.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(120)));
        anim.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(1800)));
        anim.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.FromMilliseconds(2300)));
        ToastText.BeginAnimation(OpacityProperty, anim);
    }

    void TaskBox_Changed(object s, TextChangedEventArgs e) => TaskHint.Visibility = TaskBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    void FontMinus_Click(object s, RoutedEventArgs e) { S.TimerFont = Math.Max(14, S.TimerFont * 0.87); TimerText.FontSize = S.TimerFont; Save(); }
    void FontPlus_Click(object s, RoutedEventArgs e) { S.TimerFont = Math.Min(180, S.TimerFont * 1.15); TimerText.FontSize = S.TimerFont; Save(); }

    void Window_Wheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control) return;
        S.Zoom = Math.Clamp(S.Zoom * (e.Delta > 0 ? 1.08 : 1 / 1.08), 0.6, 2.5);
        Root.LayoutTransform = new ScaleTransform(S.Zoom, S.Zoom);
        e.Handled = true; Save();
    }

    // ---------- tray icon ----------
    System.Windows.Forms.NotifyIcon tray;
    string lastTip = "";
    bool trayHintShown;

    void InitTray()
    {
        tray = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath),
            Text = "Control de Horas",
            Visible = true
        };
        tray.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) ToggleVisible(); };
        BuildTrayMenu();
        Closed += (s, e) => { tray.Visible = false; tray.Dispose(); };
    }

    void BuildTrayMenu()
    {
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add(Lang.T("Show / hide"), null, (s, e) => ToggleVisible());
        menu.Items.Add(Lang.T("Start / Pause"), null, (s, e) => Start_Click(this, new RoutedEventArgs()));
        menu.Items.Add(Lang.T("Stop and save"), null, (s, e) => Stop_Click(this, new RoutedEventArgs()));
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add(Lang.T("Exit"), null, (s, e) => Close());
        menu.Renderer = new System.Windows.Forms.ToolStripProfessionalRenderer(new DarkMenu());
        menu.ShowImageMargin = false;
        foreach (System.Windows.Forms.ToolStripItem item in menu.Items) item.ForeColor = System.Drawing.Color.FromArgb(0xF2, 0xF2, 0xF7);
        tray.ContextMenuStrip?.Dispose();
        tray.ContextMenuStrip = menu;
    }

    void Lang_Click(object s, RoutedEventArgs e)
    {
        S.Lang = Lang.Es ? "en" : "es";
        Lang.Set(S.Lang);
        ApplyLang(); Save();
    }

    void ApplyLang()
    {
        BtnLang.Content = Lang.Es ? "ES" : "EN";
        lastState = null; lastTip = "";
        if (tray != null) BuildTrayMenu();
        UpdateUi(); RefreshAll();
    }

    public void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Reposition();
        Activate();
    }

    void ToggleVisible()
    {
        if (IsVisible && WindowState != WindowState.Minimized) Hide(); else ShowFromTray();
    }

    void Min_Click(object s, RoutedEventArgs e)
    {
        Hide();   // goes to the tray icon; the task notes windows stay open
        if (!trayHintShown) { trayHintShown = true; tray.ShowBalloonTip(2500, "Control de Horas", Lang.T("It keeps running down here. Click the icon to show it."), System.Windows.Forms.ToolTipIcon.Info); }
    }
    void Close_Click(object s, RoutedEventArgs e) => Close();

    void Expand_Click(object s, RoutedEventArgs e)
    {
        S.Expanded = PanelBox.Visibility != Visibility.Visible;
        PanelBox.Visibility = S.Expanded ? Visibility.Visible : Visibility.Collapsed;
        if (S.Expanded) ShowTab("Log");
        Save();
    }

    // ---------- timer ----------
    double Elapsed()
    {
        double e = S.Acc;
        if (S.State == "Running" && S.ResumedAt != null) e += (DateTime.Now - S.ResumedAt.Value).TotalSeconds;
        return Math.Max(0, e);
    }

    void Start_Click(object s, RoutedEventArgs e)
    {
        if (S.State == "Running") { Pause_Click(s, e); return; }
        var now = DateTime.Now;
        if (S.State == "Stopped") { S.SessionStart = now; S.Acc = 0; }
        S.CurrentTask = TaskBox.Text.Trim();
        S.ResumedAt = now; S.State = "Running";
        Save(); UpdateUi();
    }

    void Pause_Click(object s, RoutedEventArgs e)
    {
        if (S.State != "Running") return;
        S.Acc = Elapsed(); S.ResumedAt = null; S.State = "Paused";
        Save(); UpdateUi();
    }

    void Stop_Click(object s, RoutedEventArgs e)
    {
        if (S.State == "Stopped") return;
        double sec = Elapsed();
        if (sec >= 1)
        {
            var name = TaskBox.Text.Trim();
            S.Entries.Add(new Entry
            {
                Task = name.Length == 0 ? Lang.T("(no task)") : name,
                Start = S.SessionStart ?? DateTime.Now.AddSeconds(-sec),
                Seconds = sec, Rate = S.Rate, Currency = S.Currency
            });
        }
        S.State = "Stopped"; S.Acc = 0; S.ResumedAt = null; S.SessionStart = null;
        Save(); UpdateUi(); RefreshAll();
    }

    void Rate_Changed(object s, TextChangedEventArgs e)
    {
        if (!ready) return;
        S.Currency = CurBox.Text.Trim();
        if (Fmt.Num(RateBox.Text, out double r) && r >= 0) S.Rate = r;
        UpdateUi();
    }
    void Rate_Lost(object s, RoutedEventArgs e) { if (ready) Save(); }

    void UpdateUi()
    {
        if (!ready) return;
        double el = Elapsed();
        TimerText.Text = Fmt.Clock(el);
        string cur = string.IsNullOrWhiteSpace(S.Currency) ? "$" : S.Currency;
        EarnedText.Text = Fmt.Money(el / 3600 * S.Rate, cur);
        string st = S.State;
        if (st != lastState)
        {
            lastState = st;
            var green = Color.FromRgb(0x22, 0xC5, 0x5E); var amber = Color.FromRgb(0xF5, 0xB5, 0x44); var gray = Color.FromRgb(0x5C, 0x5C, 0x68);
            StatusDot.Fill = new SolidColorBrush(st == "Running" ? green : st == "Paused" ? amber : gray);
            StatusText.Text = Lang.T(st == "Running" ? "WORKING" : st == "Paused" ? "PAUSED" : "STOPPED");
            StatusText.Foreground = new SolidColorBrush(st == "Stopped" ? Color.FromRgb(0x8E, 0x8E, 0x9A) : (st == "Running" ? green : amber));
            StatusDot.BeginAnimation(OpacityProperty, st == "Running"
                ? new DoubleAnimation(1, 0.25, TimeSpan.FromSeconds(0.9)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever }
                : null);
            TimerText.Foreground = new SolidColorBrush(st == "Running" ? Colors.White : st == "Paused" ? amber : Color.FromRgb(0x8E, 0x8E, 0x9A));
            BtnStart.Content = st == "Running" ? "" : "";
            BtnStart.Background = new SolidColorBrush(st == "Running" ? amber : green);
            BtnStart.ToolTip = Lang.T(st == "Running" ? "Pause" : st == "Paused" ? "Resume" : "Start");
            BtnStop.IsEnabled = st != "Stopped";
        }

        var today = DateTime.Today;
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        double secDay = el, secWeek = el, secAll = el;
        double monDay = el / 3600 * S.Rate, monWeek = monDay, monAll = monDay;
        foreach (var x in S.Entries)
        {
            secAll += x.Seconds; monAll += x.Seconds / 3600 * x.Rate;
            if (x.Start.Date >= weekStart) { secWeek += x.Seconds; monWeek += x.Seconds / 3600 * x.Rate; }
            if (x.Start.Date == today) { secDay += x.Seconds; monDay += x.Seconds / 3600 * x.Rate; }
        }
        string tip = $"{Fmt.Clock(el)} · " + Lang.T(S.State == "Running" ? "working" : S.State == "Paused" ? "paused" : "stopped");
        if (tray != null && tip != lastTip) { lastTip = tip; tray.Text = tip; }
        StatToday.Text = Fmt.Hm(secDay); StatTodayM.Text = Fmt.Money(monDay, cur);
        StatWeek.Text = Fmt.Hm(secWeek); StatWeekM.Text = Fmt.Money(monWeek, cur);
        StatTotal.Text = Fmt.Hm(secAll); StatTotalalM.Text = Fmt.Money(monAll, cur);
    }

    void MTaskPick_Click(object s, RoutedEventArgs e) => ShowTaskMenu((FrameworkElement)s, n => MTask.Text = n);

    void Recent_Click(object s, RoutedEventArgs e) => ShowTaskMenu(BtnRecent, n => TaskBox.Text = n);

    void ShowTaskMenu(FrameworkElement target, Action<string> pick)
    {
        var same = StringComparer.OrdinalIgnoreCase;
        var time = S.Entries.GroupBy(x => x.Task.Trim(), same).ToDictionary(g => g.Key, g => g.Sum(x => x.Seconds), same);
        // every task that is not ticked as done: the ones without hours first, newest first
        var pending = S.Todos.Where(t => !t.Done && !string.IsNullOrWhiteSpace(t.Text))
            .OrderBy(t => time.ContainsKey(t.Text.Trim())).ThenByDescending(t => t.Created)
            .Select(t => t.Text.Trim()).Distinct(same).ToList();
        var skip = new[] { "(no task)", "(sin tarea)" };
        var history = S.Entries.OrderByDescending(x => x.Start).Select(x => x.Task.Trim())
            .Where(n => n.Length > 0 && !skip.Contains(n) && !pending.Contains(n, same)).Distinct(same).ToList();

        var menu = new ContextMenu { PlacementTarget = target, Placement = PlacementMode.Bottom, MaxWidth = 620, MinWidth = 320 };
        void Section(string title, List<string> names)
        {
            if (names.Count == 0) return;
            menu.Items.Add(new MenuItem { Header = new TextBlock { Text = Lang.T(title), FontSize = 10, FontWeight = FontWeights.Bold }, IsEnabled = false });
            foreach (var name in names)
            {
                var label = time.TryGetValue(name, out var used) && used > 0 ? "✓ " + name + "   · " + Fmt.Hm(used) : name;
                // a TextBlock header keeps "_" in task names (a plain string would treat it as a shortcut key)
                var mi = new MenuItem { Header = new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis }, ToolTip = name };
                mi.Click += (a, b) => pick(name);
                menu.Items.Add(mi);
            }
        }
        Section("PENDING TASKS", pending);
        Section("ALREADY IN THE LOG", history);
        if (menu.Items.Count == 0) menu.Items.Add(new MenuItem { Header = Lang.T("(no tasks yet)"), IsEnabled = false });
        menu.IsOpen = true;
    }

    // ---------- tabs ----------
    void Tab_Click(object s, RoutedEventArgs e) => ShowTab((string)((Button)s).Tag);

    void ShowTab(string t)
    {
        ViewLog.Visibility = t == "Log" ? Visibility.Visible : Visibility.Collapsed;
        ViewTodo.Visibility = t == "Todo" ? Visibility.Visible : Visibility.Collapsed;
        ViewRep.Visibility = t == "Rep" ? Visibility.Visible : Visibility.Collapsed;
        var on = new SolidColorBrush(Color.FromRgb(0x2F, 0x4F, 0x9E)); Brush off = Brushes.Transparent;
        TabLog.Background = t == "Log" ? on : off; TabTodo.Background = t == "Todo" ? on : off; TabRep.Background = t == "Rep" ? on : off;
        if (t == "Rep" && !reportStarted) { reportStarted = true; SetPreset("Week"); }
        RefreshAll();
    }

    void RefreshAll() { RefreshLog(); RefreshTodos(); if (ViewRep.Visibility == Visibility.Visible) GenReport(); }

    // ---------- time log ----------
    void RefreshLog() => LogGrid.ItemsSource = S.Entries.OrderByDescending(x => x.Start).ToList();

    void LogGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e) =>
        Dispatcher.BeginInvoke(new Action(() => { Save(); UpdateUi(); RefreshAll(); }), DispatcherPriority.Background);

    void AddManual_Click(object s, RoutedEventArgs e)
    {
        if (!DateTime.TryParseExact(MDate.Text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
        { MessageBox.Show(Lang.T("Invalid date. Use YYYY-MM-DD, for example 2026-12-05.")); return; }
        if (!Fmt.Duration(MDur.Text, out double sec))
        { MessageBox.Show(Lang.T("Invalid duration. Use 1:30, 1.5 or 90m.")); return; }
        var name = MTask.Text.Trim();
        if (name.Length > 0 && !S.Todos.Any(x => string.Equals(x.Text, name, StringComparison.OrdinalIgnoreCase))) S.Todos.Add(new Todo { Text = name });
        S.Entries.Add(new Entry { Task = name.Length == 0 ? Lang.T("(no task)") : name, Start = d.AddHours(12), Seconds = sec, Rate = S.Rate, Currency = S.Currency, Manual = true });
        MDur.Text = ""; Save(); UpdateUi(); RefreshAll();
    }

    void DelEntry_Click(object s, RoutedEventArgs e)
    {
        if (LogGrid.SelectedItem is not Entry en) { MessageBox.Show(Lang.T("Select a row in the log.")); return; }
        if (MessageBox.Show(Lang.T("Delete {0} · {1} · {2}?", en.Date, en.Task, en.Dur), Lang.T("Delete"), MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        S.Entries.Remove(en); Save(); UpdateUi(); RefreshAll();
    }

    // ---------- tasks ----------
    void RefreshTodos()
    {
        foreach (var t in S.Todos)
        {
            double sec = S.Entries.Where(x => string.Equals(x.Task, t.Text, StringComparison.OrdinalIgnoreCase)).Sum(x => x.Seconds);
            t.Tracked = sec > 0 ? "✓ " + Fmt.Hm(sec) : "";
        }
        TodoItems.ItemsSource = null;
        TodoItems.ItemsSource = S.Todos.OrderBy(t => t.Done).ThenBy(t => t.Created).ToList();
    }

    void AddTodo_Click(object s, RoutedEventArgs e)
    {
        var t = TodoBox.Text.Trim(); if (t.Length == 0) return;
        S.Todos.Add(new Todo { Text = t }); TodoBox.Text = ""; Save(); RefreshTodos();
    }
    void TodoBox_KeyDown(object s, KeyEventArgs e) { if (e.Key == Key.Enter) AddTodo_Click(s, e); }

    static Todo TodoOf(object sender) => (Todo)((FrameworkElement)sender).DataContext;

    void TodoChk_Click(object s, RoutedEventArgs e) { Save(); Dispatcher.BeginInvoke(new Action(RefreshTodos), DispatcherPriority.Background); }
    void TodoUse_Click(object s, RoutedEventArgs e) { TaskBox.Text = TodoOf(s).Text; S.CurrentTask = TaskBox.Text; Save(); }
    void TodoDel_Click(object s, RoutedEventArgs e)
    {
        var t = TodoOf(s);
        if (MessageBox.Show(Lang.T("Delete the task \"{0}\" (and its photos)?", t.Text), Lang.T("Delete task"), MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        if (details.TryGetValue(t.Id, out var open)) open.Close();
        foreach (var p in t.Photos) { try { File.Delete(p); } catch { } }
        S.Todos.Remove(t); Save(); RefreshTodos();
    }
    void TodoDetail_Click(object s, RoutedEventArgs e)
    {
        var t = TodoOf(s);
        if (details.TryGetValue(t.Id, out var existing)) { existing.WindowState = WindowState.Normal; existing.Activate(); return; }
        var w = new DetailWindow(t, photoDir, Save) { Topmost = S.Pinned };   // no Owner: it is not hidden or minimized with the bar
        details[t.Id] = w;
        w.Closed += (a, b) => { details.Remove(t.Id); RefreshTodos(); };
        w.Show();
    }

    // ---------- report ----------
    void SetPreset(string p)
    {
        var today = DateTime.Today; DateTime? f = null, t = null;
        switch (p)
        {
            case "Today": f = t = today; break;
            case "Week": f = today.AddDays(-(((int)today.DayOfWeek + 6) % 7)); t = today; break;
            case "Month": f = new DateTime(today.Year, today.Month, 1); t = today; break;
        }
        FromBox.Text = f?.ToString("yyyy-MM-dd") ?? ""; ToBox.Text = t?.ToString("yyyy-MM-dd") ?? "";
    }

    void Preset_Click(object s, RoutedEventArgs e) { SetPreset((string)((Button)s).Tag); GenReport(); }
    void Gen_Click(object s, RoutedEventArgs e) => GenReport();

    bool ParseDay(string txt, out DateTime? d)
    {
        d = null; txt = txt.Trim(); if (txt.Length == 0) return true;
        if (DateTime.TryParseExact(txt, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var x)) { d = x; return true; }
        return false;
    }

    bool GenReport()
    {
        if (!ParseDay(FromBox.Text, out repFrom) || !ParseDay(ToBox.Text, out repTo))
        {
            RepSummary.Text = Lang.T("Invalid date. Use YYYY-MM-DD.");
            lastRep = new(); RepTasks.ItemsSource = null; RepDays.ItemsSource = null;
            return false;
        }
        lastRep = S.Entries.Where(x => (repFrom == null || x.Start.Date >= repFrom) && (repTo == null || x.Start.Date <= repTo)).ToList();
        string cur = string.IsNullOrWhiteSpace(S.Currency) ? "$" : S.Currency;

        var byTask = lastRep.GroupBy(x => x.Task.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var todo = S.Todos.FirstOrDefault(t => string.Equals(t.Text, g.Key, StringComparison.OrdinalIgnoreCase));
                return new { g.Key, Sec = g.Sum(x => x.Seconds), Mon = g.Sum(x => x.Seconds / 3600 * x.Rate), N = g.Count(), todo };
            }).OrderByDescending(x => x.Sec).ToList();
        RepTasks.ItemsSource = byTask.Select(x => new Row
        {
            Name = x.Key, Hours = Fmt.Hm(x.Sec), Money = Fmt.Money(x.Mon, cur), Count = x.N, Notes = Flat(x.todo?.Notes),
            Link = x.todo != null && x.todo.Links.Count > 0 ? x.todo.Links.Count.ToString() : (string.IsNullOrWhiteSpace(x.todo?.Link) ? "" : "1"),
            Photos = x.todo != null && x.todo.Photos.Count > 0 ? x.todo.Photos.Count.ToString() : ""
        }).ToList();

        var byDay = lastRep.GroupBy(x => x.Start.Date).OrderByDescending(g => g.Key).ToList();
        RepDays.ItemsSource = byDay.Select(g => new Row
        {
            Name = g.Key.ToString("yyyy-MM-dd ddd", Lang.Culture), Hours = Fmt.Hm(g.Sum(x => x.Seconds)),
            Money = Fmt.Money(g.Sum(x => x.Seconds / 3600 * x.Rate), cur), Count = g.Count()
        }).ToList();

        double secAll = lastRep.Sum(x => x.Seconds), mon = lastRep.Sum(x => x.Seconds / 3600 * x.Rate);
        int days = byDay.Count;
        RepSummary.Text = Lang.T("Total {0}  ·  Earned {1}  ·  {2} tasks  ·  {3} days", Fmt.Hm(secAll), Fmt.Money(mon, cur), byTask.Count, days) +
            (days > 0 ? Lang.T("  ·  average {0} per day", Fmt.Hm(secAll / days)) : "");
        return true;
    }

    static string Flat(string s) => (s ?? "").Replace("\r", "").Replace("\n", " / ");

    static string Csv(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";

    ReportData BuildReportData()
    {
        string cur = string.IsNullOrWhiteSpace(S.Currency) ? "$" : S.Currency;
        var rd = new ReportData
        {
            Title = Lang.T("Hours report"),
            Range = (repFrom?.ToString("yyyy-MM-dd") ?? Lang.T("start")) + "  →  " + (repTo?.ToString("yyyy-MM-dd") ?? Lang.T("today")),
            Summary = RepSummary.Text,
            Generated = Lang.T("Generated on {0}", DateTime.Now.ToString("yyyy-MM-dd HH:mm"))
        };
        var tasks = new List<string[]>();
        foreach (var r in (RepTasks.ItemsSource as IEnumerable<Row>) ?? Enumerable.Empty<Row>())
        {
            var todo = S.Todos.FirstOrDefault(t => string.Equals(t.Text, r.Name, StringComparison.OrdinalIgnoreCase));
            var links = todo?.Links.Where(l => !string.IsNullOrWhiteSpace(l)).ToList() ?? new List<string>();
            var notes = (todo?.Notes ?? "").Trim();
            if (links.Count > 0) notes += (notes.Length > 0 ? "\n" : "") + Lang.T("Links: {0}", string.Join("  ", links));
            tasks.Add(new[] { r.Name, r.Hours, r.Money, r.Count.ToString(), notes });
        }
        var days = ((RepDays.ItemsSource as IEnumerable<Row>) ?? Enumerable.Empty<Row>()).Select(r => new[] { r.Name, r.Hours, r.Money }).ToList();
        var ents = lastRep.OrderBy(x => x.Start).Select(x => new[] { x.Date, x.Task, x.Manual ? Lang.T("manual") : x.Start.ToString("HH:mm"), Fmt.Hm(x.Seconds), Fmt.Money(x.Seconds / 3600 * x.Rate, x.Currency) }).ToList();
        rd.Tables = new[]
        {
            (Lang.T("By task"), new[] { Lang.T("Task"), Lang.T("Hours"), Lang.T("Earned"), Lang.T("Sess."), Lang.T("Notes") }, new[] { 3.0, 1.1, 1.5, 0.7, 4.2 }, tasks),
            (Lang.T("By day"), new[] { Lang.T("Day"), Lang.T("Hours"), Lang.T("Earned") }, new[] { 3.0, 1.5, 2.0 }, days),
            (Lang.T("Session details"), new[] { Lang.T("Date"), Lang.T("Task"), Lang.T("Start time"), Lang.T("Duration"), Lang.T("Earned") }, new[] { 1.5, 4.5, 1.0, 1.2, 1.6 }, ents),
        };
        return rd;
    }

    void ExportFile(string filterKey, string ext, Action<string, ReportData> write)
    {
        if (!GenReport()) { MessageBox.Show(RepSummary.Text); return; }
        var rd = BuildReportData();
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = Lang.T(filterKey),
            FileName = $"{Lang.T("hours-report")}-{(repFrom?.ToString("yyyy-MM-dd") ?? Lang.T("start"))}_{(repTo?.ToString("yyyy-MM-dd") ?? Lang.T("today"))}.{ext}"
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            write(dlg.FileName, rd);
            try { Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true }); } catch { }
        }
        catch (Exception ex) { MessageBox.Show(Lang.T("Could not save the file:\n{0}", ex.Message)); }
    }

    void Invoice_Click(object s, RoutedEventArgs e)
    {
        if (!GenReport()) { MessageBox.Show(RepSummary.Text); return; }
        if (lastRep.Count == 0) { MessageBox.Show(Lang.T("There are no hours in the selected range.")); return; }
        string cur = string.IsNullOrWhiteSpace(S.Currency) ? "$" : S.Currency;
        string period = (repFrom?.ToString("yyyy-MM-dd") ?? Lang.T("start")) + " → " + (repTo?.ToString("yyyy-MM-dd") ?? Lang.T("today"));
        var snapshot = lastRep.ToList();
        invoiceWindow?.Close();
        invoiceWindow = new InvoiceWindow(S, Save, o => Invoice.Build(snapshot, S.Todos, cur, period, o));
        invoiceWindow.Show();
    }

    void Word_Click(object s, RoutedEventArgs e) => ExportFile("Word (document)|*.docx", "docx", Export.Docx);
    void Pdf_Click(object s, RoutedEventArgs e) => ExportFile("PDF|*.pdf", "pdf", Export.Pdf);

    void Csv_Click(object s, RoutedEventArgs e)
    {
        if (!GenReport()) { MessageBox.Show(RepSummary.Text); return; }
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "CSV (Excel)|*.csv",
            FileName = $"{Lang.T("hours-report")}-{(repFrom?.ToString("yyyy-MM-dd") ?? Lang.T("start"))}_{(repTo?.ToString("yyyy-MM-dd") ?? Lang.T("today"))}.csv"
        };
        if (dlg.ShowDialog() != true) return;
        var sb = new StringBuilder();
        sb.AppendLine(Lang.T("Date;Task;Start;Hours;Decimal hours;Earned;Currency;Link;Notes"));
        foreach (var x in lastRep.OrderBy(x => x.Start))
        {
            var todo = S.Todos.FirstOrDefault(t => string.Equals(t.Text, x.Task, StringComparison.OrdinalIgnoreCase));
            sb.AppendLine($"{x.Date};{Csv(x.Task)};{x.Time};{Fmt.Hm(x.Seconds)};{(x.Seconds / 3600):0.00};{(x.Seconds / 3600 * x.Rate):0.00};{Csv(x.Currency)};{Csv(string.Join(" | ", todo?.Links ?? new List<string>()))};{Csv(Flat(todo?.Notes))}");
        }
        sb.AppendLine($"TOTAL;;;{Fmt.Hm(lastRep.Sum(x => x.Seconds))};{(lastRep.Sum(x => x.Seconds) / 3600):0.00};{lastRep.Sum(x => x.Seconds / 3600 * x.Rate):0.00};;;");
        try
        {
            File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
            MessageBox.Show(Lang.T("Report saved:\n{0}", dlg.FileName));
        }
        catch (Exception ex) { MessageBox.Show(Lang.T("Could not save the file:\n{0}", ex.Message)); }   // e.g. open in Excel
    }
}

// colors of the tray icon menu
sealed class DarkMenu : System.Windows.Forms.ProfessionalColorTable
{
    static System.Drawing.Color C(int r, int g, int b) => System.Drawing.Color.FromArgb(r, g, b);
    public override System.Drawing.Color ToolStripDropDownBackground => C(0x24, 0x24, 0x2C);
    public override System.Drawing.Color MenuBorder => C(0x45, 0x45, 0x52);
    public override System.Drawing.Color MenuItemBorder => C(0x2F, 0x4F, 0x9E);
    public override System.Drawing.Color MenuItemSelected => C(0x2F, 0x4F, 0x9E);
    public override System.Drawing.Color SeparatorDark => C(0x45, 0x45, 0x52);
    public override System.Drawing.Color SeparatorLight => C(0x24, 0x24, 0x2C);
}
