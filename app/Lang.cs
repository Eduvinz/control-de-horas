using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;

namespace ControlDeHoras;

// UI language (English is the primary language, Spanish is the secondary one).
// Keys are the English texts; the dictionary holds the Spanish translations.
public sealed class Lang : INotifyPropertyChanged
{
    public static readonly Lang I = new();
    public static readonly IValueConverter Conv = new LangConv();
    public event PropertyChangedEventHandler PropertyChanged;

    public static bool Es { get; private set; }
    public static CultureInfo Culture { get; private set; } = new CultureInfo("en-US");
    public static string Code => Es ? "es" : "en";
    public int Rev { get; private set; }

    public static string Detect() => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es" ? "es" : "en";

    public static void Set(string code)
    {
        Es = code == "es";
        Culture = Es ? new CultureInfo("es-CL") : new CultureInfo("en-US");
        I.Rev++;
        I.PropertyChanged?.Invoke(I, new PropertyChangedEventArgs(nameof(Rev)));
    }

    public static string T(string en) => Es && Dict.TryGetValue(en, out var es) ? es : en;
    public static string T(string en, params object[] a) => string.Format(T(en), a);

    sealed class LangConv : IValueConverter
    {
        public object Convert(object v, Type t, object p, CultureInfo c) => T((string)p);
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => Binding.DoNothing;
    }

    static readonly Dictionary<string, string> Dict = new()
    {
        ["Dock to the top of the screen"] = "Pegar arriba de la pantalla",
        ["Dock to the bottom of the screen"] = "Pegar abajo de la pantalla",
        ["Always on top"] = "Siempre visible encima",
        ["Smaller counter"] = "Contador más chico",
        ["Bigger counter"] = "Contador más grande",
        ["Time log, tasks and report"] = "Registro, tareas e informe",
        ["Hide to the tray icon"] = "Esconder en el icono de la bandeja",
        ["Close (the timer keeps counting)"] = "Cerrar (el contador sigue contando)",
        ["Language / Idioma"] = "Idioma / Language",
        ["STOPPED"] = "DETENIDO",
        ["WORKING"] = "TRABAJANDO",
        ["PAUSED"] = "EN PAUSA",
        ["Currency"] = "Moneda",
        ["What you earn per hour (click to change)"] = "Lo que ganas por hora (clic para cambiar)",
        ["per hour"] = "por hora",
        ["Stop and save"] = "Detener y guardar",
        ["Start"] = "Iniciar",
        ["Pause"] = "Pausa",
        ["Resume"] = "Continuar",
        ["Add to the Tasks list (Enter)"] = "Agregar a la lista de Tareas (Enter)",
        ["Recent tasks"] = "Tareas recientes",
        ["What are you working on?"] = "¿En qué estás trabajando?",
        ["TODAY"] = "HOY",
        ["THIS WEEK"] = "ESTA SEMANA",
        ["TOTAL"] = "TOTAL",
        ["Time log"] = "Registro de horas",
        ["Tasks"] = "Tareas",
        ["Report"] = "Informe",
        ["Add past hours"] = "Agregar horas pasadas",
        ["Task"] = "Tarea",
        ["Date YYYY-MM-DD"] = "Fecha AAAA-MM-DD",
        ["Duration: 1:30, 1.5 or 90m"] = "Duración: 1:30, 1.5 o 90m",
        ["Add"] = "Agregar",
        ["Type a new task or pick one from the list"] = "Escribe una tarea nueva o elige una de la lista",
        ["Pick an existing task"] = "Elegir una tarea existente",
        ["For work you did earlier that the timer did not track."] = "Para trabajo que hiciste antes y no medimos con el contador.",
        ["TASK (WHAT YOU DID)"] = "TAREA (QUÉ HICISTE)",
        ["DAY (YYYY-MM-DD)"] = "DÍA (AAAA-MM-DD)",
        ["HOW LONG (1:30 · 1.5 · 90m)"] = "CUÁNTO (1:30 · 1.5 · 90m)",
        ["Delete selected"] = "Eliminar seleccionada",
        ["Double-click a cell to edit the date, task, time or duration."] = "Doble clic en una celda para editar fecha, tarea, hora o duración.",
        ["NOTES"] = "NOTAS",
        ["DATE"] = "FECHA",
        ["TASK"] = "TAREA",
        ["START"] = "INICIO",
        ["DURATION"] = "DURACIÓN",
        ["EARNED"] = "GANADO",
        ["manual"] = "manual",
        ["Add task"] = "Agregar tarea",
        ["Type a task and press Enter"] = "Escribe una tarea y Enter",
        ["Links, notes and photos"] = "Links, notas y fotos",
        ["Set as current task"] = "Poner como tarea del momento",
        ["Delete task"] = "Borrar",
        ["note "] = "nota ",
        ["links:"] = "links:",
        ["photos:"] = "fotos:",
        ["From"] = "Desde",
        ["to"] = "hasta",
        ["Generate"] = "Generar",
        ["Today"] = "Hoy",
        ["Week"] = "Semana",
        ["Month"] = "Mes",
        ["All"] = "Todo",
        ["WHAT WAS DONE"] = "QUÉ SE HIZO", ["SESSIONS"] = "SESIONES", ["REFERENCE LINKS"] = "LINKS DE REFERENCIA", ["No description written."] = "Sin descripción escrita.",
        ["Duration"] = "Duración", ["Amount"] = "Monto",
        ["TRANSLATE REPORT"] = "TRADUCIR INFORME", ["Translate"] = "Traducir", ["Original"] = "Original", ["Pick a language"] = "Elegir un idioma",
        ["Language code, for example en, es, pt, fr, de, it, ja, zh-CN"] = "Código de idioma, por ejemplo en, es, pt, fr, de, it, ja, zh-CN",
        ["Translating..."] = "Traduciendo...", ["Translated to {0}"] = "Traducido a {0}",
        ["Translation failed. Check your internet connection."] = "Falló la traducción. Revisa tu conexión a internet.",
        ["To translate, the text of this report (task names and notes) is sent to the Google Translate online service. Continue?"] = "Para traducir, el texto de este informe (nombres de tareas y notas) se envía al servicio en línea Google Translate. ¿Continuar?",
        ["EXTRA AMOUNTS (added to the total)"] = "MONTOS EXTRA (se suman al total)", ["+ Add amount"] = "+ Agregar monto",
        ["INVOICE"] = "FACTURA", ["WORK REPORT"] = "INFORME DE TRABAJO", ["Description"] = "Descripción", ["Rate"] = "Tarifa", ["Amount"] = "Monto", ["Total"] = "Total",
        ["Days"] = "Días", ["Total hours"] = "Total de horas", ["Invoice no."] = "Factura n.º", ["Period"] = "Período", ["FROM"] = "DE", ["BILL TO"] = "FACTURAR A",
        ["Work done"] = "Trabajo realizado", ["Invoice / full report"] = "Factura / informe completo", ["Include prices (invoice)"] = "Incluir precios (factura)",
        ["Include photos"] = "Incluir fotos", ["Include notes and links"] = "Incluir notas y links", ["FROM (your name or company)"] = "DE (tu nombre o empresa)",
        ["BILL TO (client)"] = "FACTURAR A (cliente)", ["INVOICE NUMBER"] = "NÚMERO DE FACTURA", ["PAYMENT INFO OR NOTES"] = "DATOS DE PAGO O NOTAS",
        ["The period and the tasks come from the dates chosen in the Report tab."] = "El período y las tareas vienen de las fechas elegidas en la pestaña Informe.",
        ["Save PDF"] = "Guardar PDF", ["Save Word"] = "Guardar Word", ["Print"] = "Imprimir", ["There are no hours in the selected range."] = "No hay horas en el rango elegido.",
        ["Export CSV"] = "Exportar CSV",
        ["Export Word"] = "Exportar Word",
        ["Export PDF"] = "Exportar PDF",
        ["Hours report"] = "Informe de horas",
        ["By task"] = "Por tarea",
        ["By day"] = "Por día",
        ["Session details"] = "Detalle de sesiones",
        ["Hours"] = "Horas",
        ["Earned"] = "Ganado",
        ["Sess."] = "Ses.",
        ["Notes"] = "Notas",
        ["Day"] = "Día",
        ["Date"] = "Fecha",
        ["Start time"] = "Inicio",
        ["Duration"] = "Duración",
        ["Generated on {0}"] = "Generado el {0}",
        ["Links: {0}"] = "Links: {0}",
        ["Word (document)|*.docx"] = "Word (documento)|*.docx",
        ["PDF|*.pdf"] = "PDF|*.pdf",
        ["Could not save the file:\n{0}"] = "No se pudo guardar el archivo:\n{0}",
        ["HOURS"] = "HORAS",
        ["SES."] = "SES.",
        ["LINKS"] = "LINK",
        ["PHOTOS"] = "FOTOS",
        ["DAY"] = "DÍA",
        ["Type a task first"] = "Escribe una tarea primero",
        ["Already in Tasks"] = "Ya está en Tareas",
        ["✓ Added to Tasks"] = "✓ Agregada a Tareas",
        ["(no task)"] = "(sin tarea)",
        ["(no tasks yet)"] = "(sin tareas todavía)",
        ["Show / hide"] = "Mostrar / ocultar",
        ["Start / Pause"] = "Iniciar / Pausa",
        ["Exit"] = "Salir",
        ["It keeps running down here. Click the icon to show it."] = "Sigue corriendo aquí abajo. Clic en el icono para mostrarlo.",
        ["working"] = "trabajando",
        ["paused"] = "en pausa",
        ["stopped"] = "detenido",
        ["Invalid date. Use YYYY-MM-DD, for example 2026-12-05."] = "Fecha inválida. Usa AAAA-MM-DD, por ejemplo 2026-12-05.",
        ["Invalid duration. Use 1:30, 1.5 or 90m."] = "Duración inválida. Usa 1:30, 1.5 o 90m.",
        ["Select a row in the log."] = "Selecciona una fila del registro.",
        ["Delete {0} · {1} · {2}?"] = "¿Eliminar {0} · {1} · {2}?",
        ["Delete"] = "Eliminar",
        ["Delete the task \"{0}\" (and its photos)?"] = "¿Borrar la tarea \"{0}\" (y sus fotos)?",
        ["Invalid date. Use YYYY-MM-DD."] = "Fecha inválida. Usa AAAA-MM-DD.",
        ["Total {0}  ·  Earned {1}  ·  {2} tasks  ·  {3} days"] = "Total {0}  ·  Ganado {1}  ·  {2} tareas  ·  {3} días",
        ["  ·  average {0} per day"] = "  ·  promedio {0} por día",
        ["Report saved:\n{0}"] = "Informe guardado:\n{0}",
        ["Date;Task;Start;Hours;Decimal hours;Earned;Currency;Link;Notes"] = "Fecha;Tarea;Inicio;Horas;Horas decimales;Ganado;Moneda;Link;Notas",
        ["hours-report"] = "informe-horas",
        ["start"] = "inicio",
        ["today"] = "hoy",
        ["Task details"] = "Detalle de tarea",
        ["Add photos..."] = "Agregar fotos...",
        ["Paste image"] = "Pegar imagen",
        ["Close"] = "Cerrar",
        ["Photos (several: Add photos, Ctrl+V or drag images here)"] = "Fotos (varias: Agregar fotos, Ctrl+V o arrastra imágenes aquí)",
        ["+ Add link"] = "+ Agregar link",
        ["Links"] = "Links",
        ["Notes / report"] = "Notas / informe",
        ["Open"] = "Abrir",
        ["Only http or https links can be opened."] = "Solo se abren links http o https.",
        ["Images|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp"] = "Imágenes|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp",
        ["There is no image on the clipboard."] = "No hay una imagen en el portapapeles.",
        ["Click: open. Right-click: remove"] = "Clic: abrir. Clic derecho: quitar",
        ["Remove this photo from the task?"] = "¿Quitar esta foto de la tarea?",
        ["Remove"] = "Quitar",
        ["No photos yet."] = "Sin fotos todavía.",
        ["Cut"] = "Cortar", ["Copy"] = "Copiar", ["Paste"] = "Pegar", ["Select all"] = "Seleccionar todo",
        ["PENDING TASKS"] = "TAREAS PENDIENTES", ["ALREADY IN THE LOG"] = "YA REGISTRADAS",
        ["Your data file could not be read, so the app will close without touching it:\n{0}"] = "No se pudo leer tu archivo de datos, así que la app se cerrará sin tocarlo:\n{0}",
        ["Your data file could not be read. A copy was kept here:\n{0}"] = "No se pudo leer tu archivo de datos. Se guardó una copia aquí:\n{0}",
        ["Your data could not be saved:\n{0}"] = "No se pudieron guardar tus datos:\n{0}",
        ["Could not add the photo:\n{0}"] = "No se pudo agregar la foto:\n{0}",
        ["Something went wrong:\n{0}"] = "Algo falló:\n{0}",
    };
}

// {l:T 'English text'} in XAML: translated automatically and switches live.
[MarkupExtensionReturnType(typeof(string))]
public class TExtension : MarkupExtension
{
    public string Key { get; set; }
    public TExtension() { }
    public TExtension(string key) { Key = key; }
    public override object ProvideValue(IServiceProvider sp) =>
        new Binding(nameof(Lang.Rev)) { Source = Lang.I, Converter = Lang.Conv, ConverterParameter = Key, Mode = BindingMode.OneWay }.ProvideValue(sp);
}
