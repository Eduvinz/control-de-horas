using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;

namespace ControlDeHoras;

// Idioma de la interfaz (ES / EN). Las claves son los textos en español.
public sealed class Lang : INotifyPropertyChanged
{
    public static readonly Lang I = new();
    public static readonly IValueConverter Conv = new LangConv();
    public event PropertyChangedEventHandler PropertyChanged;

    public static bool En { get; private set; }
    public static CultureInfo Culture { get; private set; } = new CultureInfo("es-CL");
    public static string Code => En ? "en" : "es";
    public int Rev { get; private set; }

    public static string Detect() => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es" ? "es" : "en";

    public static void Set(string code)
    {
        En = code == "en";
        Culture = En ? new CultureInfo("en-US") : new CultureInfo("es-CL");
        I.Rev++;
        I.PropertyChanged?.Invoke(I, new PropertyChangedEventArgs(nameof(Rev)));
    }

    public static string T(string es) => En && Dict.TryGetValue(es, out var en) ? en : es;
    public static string T(string es, params object[] a) => string.Format(T(es), a);

    sealed class LangConv : IValueConverter
    {
        public object Convert(object v, Type t, object p, CultureInfo c) => T((string)p);
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => Binding.DoNothing;
    }

    static readonly Dictionary<string, string> Dict = new()
    {
        // cabecera
        ["Pegar arriba de la pantalla"] = "Dock to the top of the screen",
        ["Pegar abajo de la pantalla"] = "Dock to the bottom of the screen",
        ["Siempre visible encima"] = "Always on top",
        ["Contador más chico"] = "Smaller counter",
        ["Contador más grande"] = "Bigger counter",
        ["Registro, tareas e informe"] = "Time log, tasks and report",
        ["Esconder en el icono de la bandeja"] = "Hide to the tray icon",
        ["Cerrar (el contador sigue contando)"] = "Close (the timer keeps counting)",
        ["Idioma / Language"] = "Language / Idioma",
        ["DETENIDO"] = "STOPPED", ["TRABAJANDO"] = "WORKING", ["EN PAUSA"] = "PAUSED",
        // contador
        ["Moneda"] = "Currency",
        ["Lo que ganas por hora (clic para cambiar)"] = "What you earn per hour (click to change)",
        ["por hora"] = "per hour",
        ["Detener y guardar"] = "Stop and save",
        ["Iniciar"] = "Start", ["Pausa"] = "Pause", ["Continuar"] = "Resume",
        ["Agregar a la lista de Tareas (Enter)"] = "Add to the Tasks list (Enter)",
        ["Tareas recientes"] = "Recent tasks",
        ["¿En qué estás trabajando?"] = "What are you working on?",
        ["HOY"] = "TODAY", ["ESTA SEMANA"] = "THIS WEEK", ["TOTAL"] = "TOTAL",
        // pestañas y registro
        ["Registro de horas"] = "Time log", ["Tareas"] = "Tasks", ["Informe"] = "Report",
        ["Agregar horas pasadas"] = "Add past hours",
        ["Tarea"] = "Task",
        ["Fecha AAAA-MM-DD"] = "Date YYYY-MM-DD",
        ["Duración: 1:30, 1.5 o 90m"] = "Duration: 1:30, 1.5 or 90m",
        ["Agregar"] = "Add",
        ["Escribe una tarea nueva o elige una de la lista"] = "Type a new task or pick one from the list",
        ["Elegir una tarea existente"] = "Pick an existing task",
        ["Para trabajo que hiciste antes y no medimos con el contador."] = "For work you did earlier that the timer did not track.",
        ["TAREA (QUÉ HICISTE)"] = "TASK (WHAT YOU DID)",
        ["DÍA (AAAA-MM-DD)"] = "DAY (YYYY-MM-DD)",
        ["CUÁNTO (1:30 · 1.5 · 90m)"] = "HOW LONG (1:30 · 1.5 · 90m)",
        ["Eliminar seleccionada"] = "Delete selected",
        ["Doble clic en una celda para editar fecha, tarea, hora o duración."] = "Double-click a cell to edit the date, task, time or duration.",
        ["NOTAS"] = "NOTES",
        ["FECHA"] = "DATE", ["TAREA"] = "TASK", ["INICIO"] = "START", ["DURACIÓN"] = "DURATION", ["GANADO"] = "EARNED",
        ["manual"] = "manual",
        // tareas
        ["Agregar tarea"] = "Add task",
        ["Escribe una tarea y Enter"] = "Type a task and press Enter",
        ["Links, notas y fotos"] = "Links, notes and photos",
        ["Poner como tarea del momento"] = "Set as current task",
        ["Borrar"] = "Delete",
        ["nota "] = "note ", ["links:"] = "links:", ["fotos:"] = "photos:",
        // informe
        ["Desde"] = "From", ["hasta"] = "to", ["Generar"] = "Generate",
        ["Hoy"] = "Today", ["Semana"] = "Week", ["Mes"] = "Month", ["Todo"] = "All",
        ["Exportar CSV"] = "Export CSV", ["Exportar Word"] = "Export Word", ["Exportar PDF"] = "Export PDF",
        ["Informe de horas"] = "Hours report", ["Por tarea"] = "By task", ["Por día"] = "By day", ["Detalle de sesiones"] = "Session details",
        ["Horas"] = "Hours", ["Ganado"] = "Earned", ["Ses."] = "Sess.", ["Notas"] = "Notes", ["Día"] = "Day", ["Fecha"] = "Date", ["Inicio"] = "Start", ["Duración"] = "Duration",
        ["Generado el {0}"] = "Generated on {0}", ["Links: {0}"] = "Links: {0}", ["Word (documento)|*.docx"] = "Word (document)|*.docx", ["PDF|*.pdf"] = "PDF|*.pdf",
        ["No se pudo guardar el archivo:\n{0}"] = "Could not save the file:\n{0}",
        ["HORAS"] = "HOURS", ["SES."] = "SES.", ["LINK"] = "LINKS", ["FOTOS"] = "PHOTOS", ["DÍA"] = "DAY",
        // mensajes
        ["Escribe una tarea primero"] = "Type a task first",
        ["Ya está en Tareas"] = "Already in Tasks",
        ["✓ Agregada a Tareas"] = "✓ Added to Tasks",
        ["(sin tarea)"] = "(no task)",
        ["(sin tareas todavía)"] = "(no tasks yet)",
        ["Mostrar / ocultar"] = "Show / hide",
        ["Iniciar / Pausa"] = "Start / Pause",
        ["Salir"] = "Exit",
        ["Sigue corriendo aquí abajo. Clic en el icono para mostrarlo."] = "It keeps running down here. Click the icon to show it.",
        ["trabajando"] = "working", ["en pausa"] = "paused", ["detenido"] = "stopped",
        ["Fecha inválida. Usa AAAA-MM-DD, por ejemplo 2026-12-05."] = "Invalid date. Use YYYY-MM-DD, for example 2026-12-05.",
        ["Duración inválida. Usa 1:30, 1.5 o 90m."] = "Invalid duration. Use 1:30, 1.5 or 90m.",
        ["Selecciona una fila del registro."] = "Select a row in the log.",
        ["¿Eliminar {0} · {1} · {2}?"] = "Delete {0} · {1} · {2}?",
        ["Eliminar"] = "Delete",
        ["¿Borrar la tarea \"{0}\" (y sus fotos)?"] = "Delete the task \"{0}\" (and its photos)?",
        ["Fecha inválida. Usa AAAA-MM-DD."] = "Invalid date. Use YYYY-MM-DD.",
        ["Total {0}  ·  Ganado {1}  ·  {2} tareas  ·  {3} días"] = "Total {0}  ·  Earned {1}  ·  {2} tasks  ·  {3} days",
        ["  ·  promedio {0} por día"] = "  ·  average {0} per day",
        ["Informe guardado:\n{0}"] = "Report saved:\n{0}",
        ["Fecha;Tarea;Inicio;Horas;Horas decimales;Ganado;Moneda;Link;Notas"] = "Date;Task;Start;Hours;Decimal hours;Earned;Currency;Link;Notes",
        ["informe-horas"] = "hours-report", ["inicio"] = "start", ["hoy"] = "today",
        // ventana de detalle
        ["Detalle de tarea"] = "Task details",
        ["Agregar fotos..."] = "Add photos...",
        ["Pegar imagen"] = "Paste image",
        ["Cerrar"] = "Close",
        ["Fotos (varias: Agregar fotos, Ctrl+V o arrastra imágenes aquí)"] = "Photos (several: Add photos, Ctrl+V or drag images here)",
        ["+ Agregar link"] = "+ Add link",
        ["Links"] = "Links",
        ["Notas / informe"] = "Notes / report",
        ["Abrir"] = "Open",
        ["Solo se abren links http o https."] = "Only http or https links can be opened.",
        ["Imágenes|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp"] = "Images|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp",
        ["No hay una imagen en el portapapeles."] = "There is no image on the clipboard.",
        ["Clic: abrir. Clic derecho: quitar"] = "Click: open. Right-click: remove",
        ["¿Quitar esta foto de la tarea?"] = "Remove this photo from the task?",
        ["Quitar"] = "Remove",
        ["Sin fotos todavía."] = "No photos yet.",
    };
}

// {l:T 'texto en español'} → se traduce solo y cambia al vuelo
[MarkupExtensionReturnType(typeof(string))]
public class TExtension : MarkupExtension
{
    public string Key { get; set; }
    public TExtension() { }
    public TExtension(string key) { Key = key; }
    public override object ProvideValue(IServiceProvider sp) =>
        new Binding(nameof(Lang.Rev)) { Source = Lang.I, Converter = Lang.Conv, ConverterParameter = Key, Mode = BindingMode.OneWay }.ProvideValue(sp);
}
