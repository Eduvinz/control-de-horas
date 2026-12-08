# Control de Horas — Contador de horas de trabajo

[English](README.md) · [Español](README.es.md)

Un **contador de horas de trabajo para Windows**, pequeño y bonito: una barra compacta siempre visible con **Iniciar / Pausa / Detener**, tu **tarifa por hora** al lado del contador, horas de **hoy / esta semana / total**, una **lista de tareas con links y fotos** e **informes de horas**. Todo es local: sin cuenta y sin nube.

![Barra trabajando](docs/screenshots/01-bar-running.png)

## Funciones

- **Cronómetro** con Iniciar, Pausa/Continuar y Detener. Si cierras la app mientras corre, sigue contando.
- **Tarifa por hora y moneda** justo al lado del contador, editables cuando quieras. Lo ganado en vivo se ve bajo el contador. Cada sesión guarda la tarifa que tenías al detenerla, así que cambiar el valor después nunca altera lo ya trabajado.
- **Horas**: hoy, esta semana y total, cada una con el dinero ganado.
- Campo de **tarea del momento**. Pulsa **Enter** (o el botón **+**) para agregarla a tu lista de tareas.
- **Registro de horas**: revisa las sesiones de hoy y de días anteriores, renombra tareas, elimina registros y **agrega horas pasadas** con fecha y duración (`1:30`, `1.5` o `90m`).
- **Lista de tareas** con casillas, tiempo acumulado por tarea, **varios links**, **notas / informe** escritas y **varias fotos** por tarea (desde archivo, pegando con `Ctrl+V` o arrastrando imágenes).
- **Informes** por rango de fechas (Hoy / Semana / Mes / Todo): totales, horas y dinero **por tarea** y **por día**, con **exportación a PDF, Word (.docx) y CSV**. La ventana **Factura / informe completo** arma un documento terminado dentro de la app (factura con precios, o informe de trabajo sin ellos) con las tareas realizadas, notas, links y **fotos**, vista previa en vivo y Guardar PDF / Guardar Word / Imprimir, sin abrir Word. Un botón **Traducir** convierte todo el informe (etiquetas, nombres de tareas y notas) al idioma que escribas o elijas (usa el servicio web de Google Translate y pregunta antes).
- **Barra chica**: pégala **arriba o abajo** de la pantalla, déjala fija encima de otras ventanas, agranda o achica el contador (`A−` / `A+`), haz zoom a todo con `Ctrl + rueda del mouse` o minimízala al **icono de la bandeja** (clic en el icono para mostrar/ocultar, clic derecho para Iniciar/Pausa/Detener/Salir). Las ventanas de notas de tareas siguen abiertas por su cuenta, así puedes seguir escribiendo.
- Diseño oscuro y moderno, ícono de reloj, **asistente de instalación** gráfico y desinstalador.

> La interfaz de la app está en **español e inglés**: pulsa el botón `ES`/`EN` de la barra para cambiar (parte con el idioma de Windows y recuerda tu elección). El asistente de instalación también es bilingüe.

## Capturas

| En pausa | Registro de horas |
|---|---|
| ![En pausa](docs/screenshots/02-bar-paused.png) | ![Registro](docs/screenshots/03-panel-log.png) |
| **Tareas** | **Informe** |
| ![Tareas](docs/screenshots/04-panel-tasks.png) | ![Informe](docs/screenshots/05-panel-report.png) |

![Detalle de tarea: link y fotos](docs/screenshots/06-task-detail.png)

*Las capturas usan datos de demostración (tareas de ejemplo e imágenes de relleno generadas).*

## Instalación

Descarga `Control-de-Horas-Setup.exe` desde la [última versión](../../releases/latest) y ejecuta el asistente. Instala **por usuario** (no necesita permisos de administrador), crea accesos directos en el Escritorio y el menú Inicio si quieres, y registra un desinstalador en *Configuración → Aplicaciones*. También se adjunta `ControlDeHoras.exe` portable.

Es autocontenido: no hace falta tener .NET instalado.

## Compilar desde el código

Requisitos: Windows 10/11 y el [SDK de .NET 9](https://dotnet.microsoft.com/download).

```powershell
./build.ps1
```

Genera la app portable (`app/publish/ControlDeHoras.exe`) y el asistente de instalación (`installer/publish/Control-de-Horas-Setup.exe`, que lleva la app dentro).

Estructura del proyecto:

| Ruta | Qué es |
|---|---|
| `app/` | La aplicación WPF (.NET 9) |
| `installer/` | El asistente de instalación y desinstalación (incluye la app) |
| `docs/screenshots/` | Imágenes de este README |

## Tus datos

Se guardan en local en `%APPDATA%\ControlDeHoras\`: `datos.json` (sesiones, tareas y ajustes) y `fotos\` (fotos de las tareas). Define la variable de entorno `CONTROL_DE_HORAS_DATA` para usar otra carpeta. Al desinstalar se conservan tus datos, salvo que pidas borrarlos.

## Licencia

[MIT](LICENSE)
