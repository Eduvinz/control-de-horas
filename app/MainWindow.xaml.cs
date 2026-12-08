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
    bool ready;
    string lastState;
    List<Entry> lastRep = new();
    DateTime? repFrom, repTo;

    public MainWindow()
    {
        InitializeComponent();
        dir = Environment.GetEnvironmentVariable("CONTROL_DE_HORAS_DATA") is { Length: > 0 } custom ? custom : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ControlDeHoras");
        file = Path.Combine(dir, "datos.json");
        photoDir = Path.Combine(dir, "fotos");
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
        Closing += (s, e) => { S.CurrentTask = TaskBox.Text; Save(); };
    }

    // ---------- persistencia ----------
    Store LoadStore()
    {
        try { if (File.Exists(file)) return JsonSerializer.Deserialize<Store>(File.ReadAllText(file)) ?? new Store(); }
        catch { try { File.Copy(file, file + ".corrupto-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")); } catch { } }
        return new Store();
    }

    void Save()
    {
        try
        {
            Directory.CreateDirectory(dir);
            var tmp = file + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(S, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, file, true);
        }
        catch { }
    }

    // ---------- posición y ventana ----------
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
        if (t.Length == 0) { Toast(Lang.T("Escribe una tarea primero"), false); TaskBox.Focus(); return; }
        if (S.Todos.Any(x => string.Equals(x.Text, t, StringComparison.OrdinalIgnoreCase))) { Toast(Lang.T("Ya está en Tareas"), false); return; }
        S.Todos.Add(new Todo { Text = t });
        S.CurrentTask = t; Save(); RefreshTodos();
        Toast(Lang.T("✓ Agregada a Tareas"), true);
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

    // ---------- icono de la bandeja ----------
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
        menu.Items.Add(Lang.T("Mostrar / ocultar"), null, (s, e) => ToggleVisible());
        menu.Items.Add(Lang.T("Iniciar / Pausa"), null, (s, e) => Start_Click(this, new RoutedEventArgs()));
        menu.Items.Add(Lang.T("Detener y guardar"), null, (s, e) => Stop_Click(this, new RoutedEventArgs()));
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add(Lang.T("Salir"), null, (s, e) => Close());
        tray.ContextMenuStrip = menu;
    }

    void Lang_Click(object s, RoutedEventArgs e)
    {
        S.Lang = Lang.En ? "es" : "en";
        Lang.Set(S.Lang);
        ApplyLang(); Save();
    }

    void ApplyLang()
    {
        BtnLang.Content = Lang.En ? "EN" : "ES";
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
        Hide();   // se guarda en el icono de la bandeja; las ventanas de notas siguen abiertas
        if (!trayHintShown) { trayHintShown = true; tray.ShowBalloonTip(2500, "Control de Horas", Lang.T("Sigue corriendo aquí abajo. Clic en el icono para mostrarlo."), System.Windows.Forms.ToolTipIcon.Info); }
    }
    void Close_Click(object s, RoutedEventArgs e) => Close();

    void Expand_Click(object s, RoutedEventArgs e)
    {
        S.Expanded = PanelBox.Visibility != Visibility.Visible;
        PanelBox.Visibility = S.Expanded ? Visibility.Visible : Visibility.Collapsed;
        if (S.Expanded) ShowTab("Log");
        Save();
    }

    // ---------- cronómetro ----------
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
                Task = name.Length == 0 ? Lang.T("(sin tarea)") : name,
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
            StatusText.Text = Lang.T(st == "Running" ? "TRABAJANDO" : st == "Paused" ? "EN PAUSA" : "DETENIDO");
            StatusText.Foreground = new SolidColorBrush(st == "Stopped" ? Color.FromRgb(0x8E, 0x8E, 0x9A) : (st == "Running" ? green : amber));
            StatusDot.BeginAnimation(OpacityProperty, st == "Running"
                ? new DoubleAnimation(1, 0.25, TimeSpan.FromSeconds(0.9)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever }
                : null);
            TimerText.Foreground = new SolidColorBrush(st == "Running" ? Colors.White : st == "Paused" ? amber : Color.FromRgb(0x8E, 0x8E, 0x9A));
            BtnStart.Content = st == "Running" ? "" : "";
            BtnStart.Background = new SolidColorBrush(st == "Running" ? amber : green);
            BtnStart.ToolTip = Lang.T(st == "Running" ? "Pausa" : st == "Paused" ? "Continuar" : "Iniciar");
            BtnStop.IsEnabled = st != "Stopped";
        }

        var today = DateTime.Today;
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        double hoy = el, sem = el, tot = el;
        double mHoy = el / 3600 * S.Rate, mSem = mHoy, mTot = mHoy;
        foreach (var x in S.Entries)
        {
            tot += x.Seconds; mTot += x.Seconds / 3600 * x.Rate;
            if (x.Start.Date >= weekStart) { sem += x.Seconds; mSem += x.Seconds / 3600 * x.Rate; }
            if (x.Start.Date == today) { hoy += x.Seconds; mHoy += x.Seconds / 3600 * x.Rate; }
        }
        string tip = $"{Fmt.Clock(el)} · " + Lang.T(S.State == "Running" ? "trabajando" : S.State == "Paused" ? "en pausa" : "detenido");
        if (tray != null && tip != lastTip) { lastTip = tip; tray.Text = tip; }
        StatHoy.Text = Fmt.Hm(hoy); StatHoyM.Text = Fmt.Money(mHoy, cur);
        StatSem.Text = Fmt.Hm(sem); StatSemM.Text = Fmt.Money(mSem, cur);
        StatTot.Text = Fmt.Hm(tot); StatTotM.Text = Fmt.Money(mTot, cur);
    }

    void MTaskPick_Click(object s, RoutedEventArgs e) => ShowTaskMenu((FrameworkElement)s, n => MTask.Text = n);

    void Recent_Click(object s, RoutedEventArgs e) => ShowTaskMenu(BtnRecent, n => TaskBox.Text = n);

    void ShowTaskMenu(FrameworkElement target, Action<string> pick)
    {
        var names = S.Todos.Where(t => !t.Done).Select(t => t.Text)
            .Concat(S.Entries.OrderByDescending(x => x.Start).Select(x => x.Task))
            .Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase).Take(15).ToList();
        var menu = new ContextMenu();
        if (names.Count == 0) menu.Items.Add(new MenuItem { Header = Lang.T("(sin tareas todavía)"), IsEnabled = false });
        foreach (var n in names)
        {
            var name = n; double used = S.Entries.Where(x => string.Equals(x.Task, name, StringComparison.OrdinalIgnoreCase)).Sum(x => x.Seconds);
            var mi = new MenuItem { Header = used > 0 ? "✓ " + name + "   · " + Fmt.Hm(used) : name };
            mi.Click += (a, b) => pick(name);
            menu.Items.Add(mi);
        }
        menu.PlacementTarget = target; menu.IsOpen = true;
    }

    // ---------- pestañas ----------
    void Tab_Click(object s, RoutedEventArgs e) => ShowTab((string)((Button)s).Tag);

    void ShowTab(string t)
    {
        ViewLog.Visibility = t == "Log" ? Visibility.Visible : Visibility.Collapsed;
        ViewTodo.Visibility = t == "Todo" ? Visibility.Visible : Visibility.Collapsed;
        ViewRep.Visibility = t == "Rep" ? Visibility.Visible : Visibility.Collapsed;
        var on = new SolidColorBrush(Color.FromRgb(0x2F, 0x4F, 0x9E)); Brush off = Brushes.Transparent;
        TabLog.Background = t == "Log" ? on : off; TabTodo.Background = t == "Todo" ? on : off; TabRep.Background = t == "Rep" ? on : off;
        if (t == "Rep" && string.IsNullOrEmpty(FromBox.Text) && string.IsNullOrEmpty(ToBox.Text)) { SetPreset("Semana"); }
        RefreshAll();
    }

    void RefreshAll() { RefreshLog(); RefreshTodos(); if (ViewRep.Visibility == Visibility.Visible) GenReport(); }

    // ---------- registro ----------
    void RefreshLog() => LogGrid.ItemsSource = S.Entries.OrderByDescending(x => x.Start).ToList();

    void LogGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e) =>
        Dispatcher.BeginInvoke(new Action(() => { Save(); UpdateUi(); RefreshAll(); }), DispatcherPriority.Background);

    void AddManual_Click(object s, RoutedEventArgs e)
    {
        if (!DateTime.TryParseExact(MDate.Text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
        { MessageBox.Show(Lang.T("Fecha inválida. Usa AAAA-MM-DD, por ejemplo 2026-12-05.")); return; }
        if (!Fmt.Duration(MDur.Text, out double sec))
        { MessageBox.Show(Lang.T("Duración inválida. Usa 1:30, 1.5 o 90m.")); return; }
        var name = MTask.Text.Trim();
        if (name.Length > 0 && !S.Todos.Any(x => string.Equals(x.Text, name, StringComparison.OrdinalIgnoreCase))) S.Todos.Add(new Todo { Text = name });
        S.Entries.Add(new Entry { Task = name.Length == 0 ? Lang.T("(sin tarea)") : name, Start = d.AddHours(12), Seconds = sec, Rate = S.Rate, Currency = S.Currency, Manual = true });
        MDur.Text = ""; Save(); UpdateUi(); RefreshAll();
    }

    void DelEntry_Click(object s, RoutedEventArgs e)
    {
        if (LogGrid.SelectedItem is not Entry en) { MessageBox.Show(Lang.T("Selecciona una fila del registro.")); return; }
        if (MessageBox.Show(Lang.T("¿Eliminar {0} · {1} · {2}?", en.Date, en.Task, en.Dur), Lang.T("Eliminar"), MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        S.Entries.Remove(en); Save(); UpdateUi(); RefreshAll();
    }

    // ---------- tareas ----------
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
        if (MessageBox.Show(Lang.T("¿Borrar la tarea \"{0}\" (y sus fotos)?", t.Text), Lang.T("Borrar"), MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        foreach (var p in t.Photos) { try { File.Delete(p); } catch { } }
        S.Todos.Remove(t); Save(); RefreshTodos();
    }
    void TodoDetail_Click(object s, RoutedEventArgs e)
    {
        var t = TodoOf(s);
        var w = new DetailWindow(t, photoDir, Save) { Topmost = S.Pinned };   // sin Owner: no se oculta ni minimiza con la barra
        w.Closed += (a, b) => RefreshTodos();
        w.Show();
    }

    // ---------- informe ----------
    void SetPreset(string p)
    {
        var today = DateTime.Today; DateTime? f = null, t = null;
        switch (p)
        {
            case "Hoy": f = t = today; break;
            case "Semana": f = today.AddDays(-(((int)today.DayOfWeek + 6) % 7)); t = today; break;
            case "Mes": f = new DateTime(today.Year, today.Month, 1); t = today; break;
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

    void GenReport()
    {
        if (!ParseDay(FromBox.Text, out repFrom) || !ParseDay(ToBox.Text, out repTo)) { RepSummary.Text = Lang.T("Fecha inválida. Usa AAAA-MM-DD."); return; }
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

        double tot = lastRep.Sum(x => x.Seconds), mon = lastRep.Sum(x => x.Seconds / 3600 * x.Rate);
        int days = byDay.Count;
        RepSummary.Text = Lang.T("Total {0}  ·  Ganado {1}  ·  {2} tareas  ·  {3} días", Fmt.Hm(tot), Fmt.Money(mon, cur), byTask.Count, days) +
            (days > 0 ? Lang.T("  ·  promedio {0} por día", Fmt.Hm(tot / days)) : "");
    }

    static string Flat(string s) => (s ?? "").Replace("\r", "").Replace("\n", " / ");

    static string Csv(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";

    ReportData BuildReportData()
    {
        GenReport();
        string cur = string.IsNullOrWhiteSpace(S.Currency) ? "$" : S.Currency;
        var rd = new ReportData
        {
            Title = Lang.T("Informe de horas"),
            Range = (repFrom?.ToString("yyyy-MM-dd") ?? Lang.T("inicio")) + "  →  " + (repTo?.ToString("yyyy-MM-dd") ?? Lang.T("hoy")),
            Summary = RepSummary.Text,
            Generated = Lang.T("Generado el {0}", DateTime.Now.ToString("yyyy-MM-dd HH:mm"))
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
            (Lang.T("Por tarea"), new[] { Lang.T("Tarea"), Lang.T("Horas"), Lang.T("Ganado"), Lang.T("Ses."), Lang.T("Notas") }, new[] { 3.0, 1.1, 1.5, 0.7, 4.2 }, tasks),
            (Lang.T("Por día"), new[] { Lang.T("Día"), Lang.T("Horas"), Lang.T("Ganado") }, new[] { 3.0, 1.5, 2.0 }, days),
            (Lang.T("Detalle de sesiones"), new[] { Lang.T("Fecha"), Lang.T("Tarea"), Lang.T("Inicio"), Lang.T("Duración"), Lang.T("Ganado") }, new[] { 1.5, 4.5, 1.0, 1.2, 1.6 }, ents),
        };
        return rd;
    }

    void ExportFile(string filterKey, string ext, Action<string, ReportData> write)
    {
        var rd = BuildReportData();
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = Lang.T(filterKey),
            FileName = $"{Lang.T("informe-horas")}-{(repFrom?.ToString("yyyy-MM-dd") ?? Lang.T("inicio"))}_{(repTo?.ToString("yyyy-MM-dd") ?? Lang.T("hoy"))}.{ext}"
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            write(dlg.FileName, rd);
            try { Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true }); } catch { }
        }
        catch (Exception ex) { MessageBox.Show(Lang.T("No se pudo guardar el archivo:\n{0}", ex.Message)); }
    }

    void Word_Click(object s, RoutedEventArgs e) => ExportFile("Word (documento)|*.docx", "docx", Export.Docx);
    void Pdf_Click(object s, RoutedEventArgs e) => ExportFile("PDF|*.pdf", "pdf", Export.Pdf);

    void Csv_Click(object s, RoutedEventArgs e)
    {
        GenReport();
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "CSV (Excel)|*.csv",
            FileName = $"{Lang.T("informe-horas")}-{(repFrom?.ToString("yyyy-MM-dd") ?? Lang.T("inicio"))}_{(repTo?.ToString("yyyy-MM-dd") ?? Lang.T("hoy"))}.csv"
        };
        if (dlg.ShowDialog() != true) return;
        var sb = new StringBuilder();
        sb.AppendLine(Lang.T("Fecha;Tarea;Inicio;Horas;Horas decimales;Ganado;Moneda;Link;Notas"));
        foreach (var x in lastRep.OrderBy(x => x.Start))
        {
            var todo = S.Todos.FirstOrDefault(t => string.Equals(t.Text, x.Task, StringComparison.OrdinalIgnoreCase));
            sb.AppendLine($"{x.Date};{Csv(x.Task)};{x.Time};{Fmt.Hm(x.Seconds)};{(x.Seconds / 3600):0.00};{(x.Seconds / 3600 * x.Rate):0.00};{Csv(x.Currency)};{Csv(string.Join(" | ", todo?.Links ?? new List<string>()))};{Csv(Flat(todo?.Notes))}");
        }
        sb.AppendLine($"TOTAL;;;{Fmt.Hm(lastRep.Sum(x => x.Seconds))};{(lastRep.Sum(x => x.Seconds) / 3600):0.00};{lastRep.Sum(x => x.Seconds / 3600 * x.Rate):0.00};;;");
        File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
        MessageBox.Show(Lang.T("Informe guardado:\n{0}", dlg.FileName));
    }
}
