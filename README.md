# Xhanni Haze

Utilidad local para Windows de **Xhanni Studios** que mantiene el escritorio limpio y muestra **solo los elementos
que hay realmente en él** en una cuadrícula compacta de iconos, que aparece desde el borde superior.

- **Burbuja superior:** sube el cursor al **centro del borde superior** (`y = 0`, configurable) → aparece una burbuja alargada y translúcida, centrada en ese monitor, con cristal suave y un resplandor perimetral muy tenue que responde al hover. Al sacar el cursor se desvanece gradualmente en lugar de desaparecer de golpe; haz clic para desplegar el menú. El resto del borde no activa nada.
- **Cuadrícula de iconos:** solo programas, accesos directos, carpetas y archivos del escritorio del usuario y del público, con su nombre debajo y sin la flecha de acceso directo.
- **Buscador:** el logo de Xhanni Studios, arriba a la izquierda, se convierte en lupa al pasar el cursor. Haz clic, pulsa `Ctrl+F` o empieza a escribir para filtrar los iconos (sin importar mayúsculas ni tildes). `Enter` abre el primer resultado y `Esc` borra o cierra la búsqueda.
- **Controles mínimos:** en la cabecera, Ocultar/Mostrar iconos del escritorio y Cerrar. El resto de acciones están en la bandeja.
- **Diseño:** sigue el modo claro u oscuro de Windows, con material translúcido, animaciones suaves y foco de teclado visible. Respeta los ajustes de Windows de transparencia, animaciones y alto contraste.
- **Scroll fluido:** la rueda del ratón desplaza la cuadrícula; los iconos se extraen del Shell y se cachean, por lo que no se pierde tiempo al volver sobre celdas ya vistas.
- **Atajo global:** `Ctrl + Shift + Space` abre/cierra el menú; `Esc` lo cierra. Configurable en `config.json`.
- **Cero desperdicio en pantalla completa:** si la ventana activa cubre el monitor (juego exclusivo, *borderless*, F11), se desinstala el hook del ratón, se ocultan y liberan las ventanas y se detiene todo dibujo. Quedan solo un `WinEvent` y un timer de 750 ms para detectar la salida.
- **Arranque silencioso:** sin ventanas al iniciar sesión; solo el icono de bandeja (oculto en pantalla completa si se configura).

## Descargar

Baja el `.exe` de la última versión en [Releases](https://github.com/Xanssj/XhanniHaze/releases/latest) y ejecútalo: no necesita instalación. Cada versión trae `SHA256SUMS.txt` para verificar el archivo.

## Requisitos

- Windows 10/11 (x64).
- **.NET 8 Desktop Runtime** (`Microsoft.WindowsDesktop.App 8.x`). No se necesita SDK para ejecutar.

## Compilar

Con .NET 8 SDK:

```powershell
dotnet build XhanniHaze.sln -c Release
```

Publicar como un único ejecutable (recomendado):

```powershell
dotnet publish src\XhanniHaze\XhanniHaze.csproj -c Release `
  -r win-x64 --self-contained false `
  -p:PublishSingleFile=true `
  -o "$env:LOCALAPPDATA\XhanniHaze"
```

Para un exe totalmente autocontenido (≈70 MB, sin runtime previo), cambia
`--self-contained false` por `--self-contained true`.

Ejecutar:

```powershell
& "$env:LOCALAPPDATA\XhanniHaze\XhanniHaze.exe"
```

## Arranque automático

Hay **tres modos**, elegibles en la bandeja (*Iniciar con Windows*: Al iniciar sesión, Con el Programador de tareas o No) o en `config.json`:

```json
"startup": "registry"
```

| Modo | Nombre | Descripción |
|---|---|---|
| `registry` | Registro de usuario | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, sin permisos de administrador (por defecto) |
| `task` | Programador de tareas | Tarea `XhanniHaze` con trigger `ONLOGON`, nivel `LIMITED` |
| `none` | Desactivado | Sin arranque automático |

Aplicar el modo actual sin abrir la interfaz:

```powershell
& "$env:LOCALAPPDATA\XhanniHaze\XhanniHaze.exe" --install-autostart
```

El resultado se escribe en `%LOCALAPPDATA%\XhanniHaze\autostart.log`. Cambiar de modo
desinstala automáticamente el anterior (incluyendo entradas heredadas de `CleanDesk`) para no duplicar arranques.

Equivalente manual para el registro:

```powershell
$p = "$env:LOCALAPPDATA\XhanniHaze\XhanniHaze.exe"
New-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run" `
  -Name XhanniHaze -Value "`"$p`" --minimized" -PropertyType String -Force
```

Equivalente manual para la tarea programada:

```powershell
$p = "$env:LOCALAPPDATA\XhanniHaze\XhanniHaze.exe"
$a = New-ScheduledTaskAction -Execute $p -Argument '--minimized'
$t = New-ScheduledTaskTrigger -AtLogOn
$s = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit 0
Register-ScheduledTask -TaskName XhanniHaze -Action $a -Trigger $t -Settings $s -Force
```

## Configuración

Ruta: `%LOCALAPPDATA%\XhanniHaze\config.json`. Si existe un `config.json` junto al `.exe`,
se usa ese (modo portátil). Si ya existía una configuración previa en `%LOCALAPPDATA%\CleanDesk\config.json`
y aún no existe la nueva, se copia automáticamente al iniciar sin borrar la original. Copia `config.example.json` como punto de partida.

- **Contenido:** el menú se construye al abrir con los elementos actuales del escritorio;
  no hay que configurar una lista. Los elementos ocultos y `desktop.ini` se omiten.
- **Categorías antiguas:** el array `categories` de `config.json` se conserva en el archivo
  para no perder datos, pero la interfaz ya no lo utiliza.
- **Interacción:** clic o `Enter` en un icono lo abre con su aplicación asociada; las flechas
  mueven la selección y la rueda desplaza la cuadrícula.
- **Recarga en caliente:** al guardar el JSON se recarga en 300 ms sin reiniciar. Si el JSON
  es inválido, se conserva la última configuración válida y se avisa en la bandeja.
- **Tema:** sigue el modo claro u oscuro de Windows en vivo, con los colores de Xhanni Studios,
  bordes redondeados, transparencia per-píxel sin halo y transiciones cortas.
- **Iconos:** se obtienen con `SHGetFileInfo` (sin la flecha de acceso directo) y se
  cachean por ruta y tamaño. Solo se extraen los visibles.

Opciones principales:

| Clave | Default | Significado |
|---|---:|---|
| `edgeHeightPx` | 4 | Alto de la franja superior sensible (DIP) |
| `edgeZoneWidthPx` | 240 | Ancho de la zona **central** que activa la pestaña (DIP) |
| `tabWidthPx` / `tabHeightPx` | 160 / 16 | Tamaño de la burbuja (DIP) |
| `tabOpacity` | 0.42 | Opacidad de la burbuja |
| `panelOpacity` | 0.96 | Opacidad del panel |
| `hideTabAfterMs` | 2500 | Autoocultado de la burbuja (con fade-out) |
| `menuWidthPx` / `menuMaxHeightPx` | 520 / 420 | Tamaño máximo del menú (DIP); crece solo lo necesario |
| `desktopIconsVisible` | false | Estado de los iconos del escritorio al arrancar |
| `hideTrayOnFullscreen` | true | Oculta también el icono de bandeja en pantalla completa |
| `fullscreen.minCoverage` | 0.98 | Porcentaje mínimo del monitor cubierto |
| `fullscreen.tolerancePx` | 2 | Tolerancia de borde |
| `fullscreen.checkMs` | 750 | Intervalo del único timer (detección de salida) |

## Detalles técnicos

- C# / .NET 8 + WinForms como contenedor de `HWND`; dibujo propio con GDI+ y
  `UpdateLayeredWindow` (alpha por píxel: las zonas transparentes no capturan clics).
  El bitmap se convierte con `GetHbitmap(Color.Transparent)` para que los píxeles `A=0`
  tengan RGB=0; el `GetHbitmap()` simple mezcla gris claro y produce halo en las esquinas.
  El fondo cristalino se captura una sola vez antes de mostrar cada ventana, se desenfoca
  por downscale/upscale y se recorta con una máscara alfa anti-aliased; no se captura en
  cada frame ni durante la suspensión.
- `WH_MOUSE_LL` con callback O(1) que solo hace `PostMessage`. Además de detectar la zona
  central del borde, considera “dentro” el rectángulo real de la burbuja (para que no quede
  pegada al bajar el cursor) y enruta hover, clics y rueda a la burbuja y al panel: las
  ventanas layered no reciben mensajes de ratón de forma fiable en todas las sesiones de
  Windows. Cada monitor tiene su propia zona central (cacheada y recalculada solo ante
  cambios de pantalla o configuración). Se desinstala por completo en pantalla completa.
- `SetWinEventHook(EVENT_SYSTEM_FOREGROUND, WINEVENT_OUTOFCONTEXT | SKIPOWNPROCESS)` para
  reaccionar a cambios de foco sin inyectar DLL.
- `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)` frente a `GetMonitorInfo` para
  evitar falsos positivos con ventanas maximizadas.
- `SHELLDLL_DefView` + `SysListView32` + `WM_COMMAND 0x7402` para iconos del escritorio.
- `SHGetFileInfo` + caché de bitmaps para la cuadrícula: solo se extraen iconos de celdas
  visibles y se liberan al suspender, recargar o cambiar DPI.
- DPI `PerMonitorV2`; posición y tamaño escalados por monitor.
- Instancia única por sesión mediante mutex `Local\XhanniHaze_SingleInstance`.

## Solución de problemas

- **El atajo no responde:** otro programa usa `Ctrl+Shift+Space`. Cambia `hotkey` en el JSON
  o usa la pestaña / bandeja.
- **Los iconos del escritorio no se ocultan:** en escritorios remotos o shells modificados,
  `SHELLDLL_DefView` puede no existir; se muestra el aviso en la bandeja y el menú sigue funcionando.
- **Diagnóstico:** define `XHANNIHAZE_DEBUG=1` antes de iniciar para registrar los cambios de
  estado en `%LOCALAPPDATA%\XhanniHaze\debug.log`. Por defecto no se escribe ningún archivo.

## Contribuir

Los reportes de errores y las mejoras son bienvenidos en los issues y pull requests de GitHub. Antes de abrir un pull request, compila con 0 advertencias y corre `dotnet test XhanniHaze.sln`. Lee el [Código de Conducta](CODE_OF_CONDUCT.md); para fallos de seguridad, sigue [SECURITY.md](SECURITY.md).

## Licencia

Xhanni Haze es software libre publicado bajo la licencia **GNU General Public License v3.0 (GPLv3)**.
Consulta el archivo [LICENSE](LICENSE) para ver el texto completo.
