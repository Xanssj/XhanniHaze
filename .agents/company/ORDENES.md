# Bandeja de órdenes — Coordinación general de Xhanni Studios

Claude (CEO de Xhanni Studios) escribe aquí las órdenes para el equipo de Xhanni Haze.
El `ceo` de Antigravity las ejecuta con las reglas de [AGENTS.md](../../AGENTS.md).

## Cómo se usa

1. Al empezar una sesión, el `ceo` lee esta bandeja y toma las órdenes con estado `pendiente`, en orden.
2. Al tomar una orden, cambia su estado a `en curso`. Al terminar, la cambia a `hecha` (o `bloqueada`, con el motivo) y anota la ruta del informe.
3. Cada orden deja su informe en `docs/reportes/<ID>.md`: qué se hizo, qué se verificó (build, `dotnet test`, prueba manual), qué queda pendiente y qué necesita una decisión del dueño.
4. Commits y push solo con luz verde de Claude en [APROBACIONES.md](APROBACIONES.md).
5. Solo Claude agrega órdenes nuevas. Si el equipo propone trabajo, lo anota en su informe.

## Órdenes

| ID | Estado | Orden | Informe |
| :--- | :--- | :--- | :--- |
| ORD-001 | hecha | **Base del repo: nombre, 2 bugs, licencia y pruebas.** Detalle abajo. Sin remoto ni push. | `docs/reportes/ORD-001.md` |
| ORD-002 | hecha (terminada por Claude: logo vectorial sin fondo, panel que se ajusta al buscar, contraste del acento claro #0066CC) | **Diseño estilo Apple, logo con búsqueda y animaciones fluidas.** Detalle abajo. Antes de empezar, haz el commit de APR-001 (ya aprobado). Sin remoto ni push. | `docs/reportes/ORD-002.md` |
| ORD-003 | hecha (publicada por Claude con el OK del dueño, 2026-12-01: https://github.com/Xanssj/XhanniHaze/releases/tag/v1.1.0) | **Decoración navideña.** Detalle abajo. Va **después** de ORD-004 y sale como **1.1.0**: sube `<Version>` a 1.1.0, agrega la entrada en `CHANGELOG.md`, commit y push con APR, y tag `v1.1.0` + publicar el borrador solo con el OK del dueño (mismos pasos 5 a 7 de ORD-004). Idealmente publicada la primera semana de diciembre. | `docs/reportes/ORD-003.md` |
| ORD-004 | hecha (publicada por Claude con el OK del dueño, 2026-12-01: https://github.com/Xanssj/XhanniHaze/releases/tag/v1.0.0) | **Publicar Xhanni Haze 1.0.0 en GitHub (open source).** Detalle abajo. Va **antes** de ORD-003. Necesita el OK del dueño y el permiso del co-CEO. | `docs/reportes/ORD-004.md` |
| ORD-005 | hecha | **Ventana de Ajustes (sin tocar config.json) y pulido de diseño estilo Apple.** Detalle abajo. Va **antes** de ORD-004: se publica la 1.0.0 con esto incluido. | `docs/reportes/ORD-005.md` |
| ORD-006 | hecha | **Logo Xhanni Studios en la lupa + burbuja superior Liquid Glass con efecto Siri al presionar.** Detalle abajo. Va **antes** de ORD-004 (entra en la 1.0.0). | `docs/reportes/ORD-006.md` |
| ORD-007 | hecha | **Mascota / agente de Xhanni Studios en el borde superior (reemplaza la barrita).** Detalle abajo. Va **antes** de ORD-004 (entra en la 1.0.0). | `docs/reportes/ORD-007.md` |
| ORD-008 | cancelada (decisión del dueño: la mascota pasa a la web) | **Arrastrar el panel hacia la mascota para achicarlo y cerrarlo al soltarlo (efecto absorción).** Detalle abajo. Va **antes** de ORD-004 (entra en la 1.0.0). | `docs/reportes/ORD-008.md` |
| ORD-009 | hecha | **Revertir la mascota en `EdgeTab` y volver a la barra Liquid Glass + pulso Siri de `62b7682`.** Detalle abajo. Va **antes** de ORD-004 (entra en la 1.0.0). | `docs/reportes/ORD-009.md` |
| ORD-010 | hecha | **Arrastrar el panel hacia la barra Liquid Glass superior para achicarlo y cerrarlo al soltarlo.** Detalle abajo. Va **antes** de ORD-004 (entra en la 1.0.0). | `docs/reportes/ORD-010.md` |
| ORD-011 | hecha | **Dejar la 1.0.0 lista para quien la descubre en GitHub: capturas, versión autocontenida, aviso de primera vez, aviso de versión nueva, ícono y plantillas.** Detalle abajo. Va **antes** de terminar ORD-004: el borrador `v1.0.0` actual se rehace con esto incluido. | `docs/reportes/ORD-011.md` |
| ORD-012 | hecha por Claude (2026-12-08; Antigravity sin cupo). Sale junto con ORD-013 en la **1.2.0**. Falta la prueba manual del dueño, el commit y publicar | **Arreglos 1.1.1: la barra no se mete en otras apps, y el inicio con Windows funciona de verdad.** Detalle abajo. Sale como **1.1.1** (commit, push, tag y publicar con APR y OK del dueño, como ORD-003). | `docs/reportes/ORD-012.md` |
| ORD-013 | hecha por Claude (2026-12-08). Falta la prueba de punta a punta con un borrador de prueba, el commit y publicar | **Actualizar desde la app (con clic del usuario).** Detalle abajo. Va **después** de ORD-012 y sale como **1.2.0**. Reemplaza la regla de ORD-011 «solo avisa». | `docs/reportes/ORD-012.md` (informe conjunto) |

### ORD-001 — detalle

Contexto: Claude revisó el código (nombre de trabajo *CleanDesk*). Compila sin errores con .NET 8 SDK 8.0.428, pero tiene dos bugs.

1. **Renombrar CleanDesk → Xhanni Haze** (`core`):
   - `CleanDesk.sln` → `XhanniHaze.sln`, `src/CleanDesk/` → `src/XhanniHaze/`, `CleanDesk.csproj` → `XhanniHaze.csproj`.
   - `AssemblyName` y `RootNamespace` `XhanniHaze`, y todos los `namespace CleanDesk...`. En el csproj, `Product` "Xhanni Haze" y `Company` "Xhanni Studios".
   - Textos que ve el usuario (bandeja, globos, ventanas): "Xhanni Haze".
   - Carpeta de datos `%LOCALAPPDATA%\XhanniHaze\`. Si existe `%LOCALAPPDATA%\CleanDesk\config.json` y no existe el nuevo, **cópialo** (no lo borres ni lo muevas).
   - Variable de depuración `XHANNIHAZE_DEBUG`.
   - `StartupService`: la entrada de `HKCU\...\Run` y la tarea programada pasan a llamarse `XhanniHaze`. Al activar o desactivar el inicio, borra también las entradas viejas `CleanDesk` si existen, para que la app no arranque dos veces.
2. **Bug de seguridad en `Launcher.cs`** (`core`): `Process.Start("cmd.exe", $"/c {path}")` no pone comillas a la ruta. Falla con espacios y un nombre de archivo armado a propósito (con `&`, por ejemplo) puede ejecutar otros comandos.
   - `.bat` y `.cmd`: abre con `UseShellExecute = true` sobre la ruta, con `WorkingDirectory` en su carpeta.
   - `.ps1`: `powershell.exe` con `ArgumentList` = `-NoProfile`, `-ExecutionPolicy`, `Bypass`, `-File`, `<ruta>`. Nunca un string armado.
   - Cumple el invariante 4 de AGENTS.md.
3. **Bug en `ConfigService.cs`** (`core`): `_invoker = new Control()` nunca crea su handle, así que `InvokeRequired` da `false` y el temporizador de WinForms arranca desde el hilo del `FileSystemWatcher`. Lo más probable es que la recarga en caliente del `config.json` nunca se dispare. Créale el handle en el constructor, en el hilo de la interfaz (`_ = _invoker.Handle;`), o usa el `SynchronizationContext` de ese hilo. Pruébalo a mano: cambia el config con la app abierta y verifica que se aplica.
4. **Hook del mouse más liviano** (`core`): `MouseEdgeHook.OnMouse` llama a `_targets()` y a `MonitorHelper.ForPoint` en cada movimiento del mouse. Guarda los monitores y los bordes en caché, y recalcúlalos solo cuando cambian las pantallas (`SystemEvents.DisplaySettingsChanged`) o el config.
5. **Licencia GPLv3** (`ceo`): archivo `LICENSE` con el texto completo de la GNU GPL v3, y una sección "Licencia" en el README. Actualiza el README con el nombre nuevo, la ruta de datos y la variable de depuración.
6. **Pruebas** (`qa`): proyecto `tests/XhanniHaze.Tests` (xUnit, agregado a la solución). Como mínimo:
   - que el config cargue los valores por defecto y no se caiga con un JSON inválido;
   - el tipo de ítem según la extensión;
   - el lanzador: que una ruta con espacios y `&` en el nombre se pase como una sola ruta y nunca como texto de `cmd`. Extrae a una función pura lo que arma el `ProcessStartInfo` para poder probarlo.
7. **Git** (`ceo`): `.gitignore` para .NET (`bin/`, `obj/`, `.vs/`, `*.user`) y `git init` con rama `main`. **Sin remoto y sin push.** Cuando pase la compuerta de calidad, pide el primer commit en APROBACIONES.md (APR-001).

**Fuera de alcance:** funciones nuevas, cambios de diseño, instalador, firma y publicar. Si ves algo más que arreglar, anótalo en el informe.

### ORD-002 — detalle

Pedido del dueño: aplicar diseño estilo Apple acorde al sistema de diseño de Xhanni Studios; en la esquina superior izquierda del panel, el logo de Xhanni Studios, que al pasar el cursor se convierte en lupa y al presionarlo sirve para buscar; efectos visuales y fluidez.

Las reglas de diseño de Apple (HIG) se aplican como principios, traducidos a Windows 11: controles con el comportamiento de Windows y la identidad en color, tipografía, material y movimiento. Todo lo de abajo es una especificación: si algo no se puede hacer en WinForms con capas (`UpdateLayeredWindow`), propón la alternativa en el informe antes de cambiar de tecnología.

**1. Tokens (del sistema de diseño de la web, `allmighty/Web/assets/css/ui.css`)** (`core`)
- Sigue el modo claro u oscuro de Windows (`AppsUseLightTheme`), sin interruptor propio. Cambia en vivo si el usuario cambia el tema.
- Oscuro: fondo `#1C1C1E` al 72 %, texto `#F5F5F7`, texto secundario `#F5F5F7` al 60 %, acento `#2997FF`, borde 1 px blanco al 10 %.
- Claro: fondo `#F5F5F7` al 72 %, texto `#1D1D1F`, texto secundario `#1D1D1F` al 60 %, acento `#0071E3`, borde 1 px negro al 8 %.
- Tipografía `Segoe UI Variable` (en Windows 10, `Segoe UI`): nombres de iconos 12 px, texto del buscador 13 px.
- Radio de esquinas del panel 16 px; celdas, botones y buscador 10 px. Sombra suave debajo del panel (estilo `--shadow-float`).
- Curva de animación `cubic-bezier(0.25, 0.1, 0.25, 1)`, la misma de la web.

**2. Material** (`core`)
- Panel y burbuja con fondo translúcido con desenfoque (acrílico) si se puede con ventanas por capas. Si no, el fondo translúcido de arriba sin desenfoque.
- Si Windows tiene apagados los "Efectos de transparencia" o el alto contraste está activo: fondo sólido (`#1C1C1E` o `#F5F5F7`); en alto contraste, los colores del sistema.

**3. Cabecera del panel** (`core`), 44 px de alto
- **Izquierda:** el logo de Xhanni Studios a 20 px, dentro de un área de clic de 28 × 28. El logo es la X con anillo de `D:\XhanniStudios\allmighty\Marca\svg\logo-servidor.svg` (PNG en `Marca\png\logo-servidor.png`). Cópialo a `src/XhanniHaze/Assets/`, como recurso incrustado, renderizado a 1×, 1,5× y 2× para que se vea nítido con cualquier escala de pantalla.
- **Logo → lupa:** al pasar el cursor, el logo se funde (150 ms) en una lupa (glifo `E721` de `Segoe Fluent Icons`; en Windows 10, `Segoe MDL2 Assets`), con fondo de hover redondeado y el tooltip "Buscar (Ctrl+F)". Al salir el cursor, vuelve al logo.
- **Buscar:** al hacer clic en la lupa, con `Ctrl+F` o al empezar a escribir con el panel abierto, la lupa se expande (250 ms) en un campo de búsqueda que ocupa la cabecera, con el texto de ayuda "Buscar en el escritorio".
  - Filtra la cuadrícula mientras se escribe, sin importar mayúsculas ni tildes.
  - `Enter` abre el primer resultado y las flechas mueven la selección.
  - `Esc` borra el texto; un segundo `Esc` cierra la búsqueda y vuelve el logo.
  - Sin resultados: "Sin resultados para «texto»".
  - La función que filtra va aparte, en una función pura con pruebas (`qa`).
- **Derecha:** ojo (ocultar o mostrar los iconos) y cerrar, cada uno con área de 28 × 28, hover redondeado y tooltip: "Ocultar iconos del escritorio" (o "Mostrar…") y "Cerrar".

**4. Cuadrícula** (`core`)
- **Quitar la flecha de acceso directo** sobre los iconos (hoy sale en todos). Usa el icono del destino del `.lnk`, o pide el icono sin overlay.
- Agregar el **nombre** debajo de cada icono: 1 línea, 12 px, con "…" si no cabe y el nombre completo en el tooltip. Icono de 48 px, celda de unos 84 × 88.
- Hover: fondo redondeado (blanco al 8 % en oscuro, negro al 5 % en claro) y el icono sube a 1,04× en 120 ms. Al presionar, baja a 0,96×.
- Foco de teclado visible: anillo de 2 px del color de acento. Navegación con flechas, `Enter` para abrir.

**5. Movimiento y fluidez** (`core`)
- **Abrir el panel:** se desvanece y crece de 0,96× a 1×, bajando 8 px, en 220 ms. Los iconos entran escalonados, 15 ms cada uno, con un máximo de 150 ms en total.
- **Cerrar:** 160 ms, a la inversa. La burbuja usa el mismo lenguaje.
- Las animaciones van al ritmo de la pantalla y no trabajan cuando el panel está cerrado (invariante 6: si la app está oculta, CPU en 0).
- Si Windows tiene apagadas las animaciones (`SPI_GETCLIENTAREAANIMATION`), sin movimiento: solo aparece y desaparece.

**6. Menú de la bandeja** (`core`)
- Que siga el modo claro u oscuro.
- Textos más claros:
  - "Abrir panel"
  - "Ocultar iconos del escritorio" (o "Mostrar…")
  - "Recargar configuración"
  - "Editar configuración"
  - "Iniciar con Windows" ▸ "Al iniciar sesión" / "Con el Programador de tareas" / "No"
  - "Salir de Xhanni Haze"
- Sin jerga como "HKCU".

**7. Accesibilidad** (`qa` revisa)
- Nombres accesibles en todos los botones (logo/lupa, ojo, cerrar, buscador y cada icono).
- Contraste del texto de al menos 4,5:1 sobre el fondo real. Anota los números en el informe.
- Se puede usar entero con el teclado.

**8. Cierre** (`ceo`)
- Pasa la compuerta de calidad.
- En `docs/reportes/ORD-002.md`, capturas de antes y después: panel claro, panel oscuro, hover del logo, búsqueda con resultados y búsqueda sin resultados.
- Pide el commit en APROBACIONES.md (APR-002).

**Fuera de alcance:** funciones nuevas fuera del buscador, cambiar de WinForms a otra tecnología sin preguntar, instalador y publicar.

### ORD-003 — detalle

Sigue las reglas comunes de `D:\XhanniStudios\navidad-2026.md`. En Xhanni Haze:

- **Burbuja superior:** una fila de 5 a 7 luces de 3 px (dorado `#E8B04B` y menta `#8FE3C3` alternados) dentro de la burbuja, con parpadeo lento y desfasado.
- **Panel:** a lo sumo 20 copos de 2 a 3 px, blancos al 35 % o menos, cayendo lento detrás de los iconos. Solo mientras el panel está abierto; cerrado, cero CPU.
- **Bandeja:** opción "Decoración navideña" con check, que se guarda en `config.json` (`seasonalDecor`, por defecto `true`).
- **Fechas (decisión del dueño, 2026-11-28):** **Navidad** del 28 de noviembre al 30 de diciembre; **Año Nuevo** del 31 de diciembre al 2 de enero (luces dorado `#E8B04B` + champagne `#FFF6DF`, sin nieve o destellos muy suaves); **modo normal** desde el 3 de enero. La lógica va en una función pura con prueba (27/11 apagada; 28/11 y 30/12 Navidad; 31/12 y 2/1 Año Nuevo; 3/1 apagada).
- **Accesibilidad:** con las animaciones de Windows apagadas, luces fijas y sin nieve. En alto contraste, sin decoración.
- **Rendimiento (lo más importante):** la nieve no puede volver a hacer lento el hover. Dibuja los copos en el mismo frame (sin un segundo temporizador) y a 30 fps como máximo. Si el panel ya está quieto, no redibujes el fondo en caché (`_chromeCache`) por la nieve.
- **Cierre:** compuerta de calidad, capturas con y sin decoración en el informe, y APR-003 para el commit.

### ORD-004 — detalle

Claude dejó el código listo: rediseño estilo Spotlight, render optimizado, 75 pruebas, README, `LICENSE` (GPLv3), `CODE_OF_CONDUCT.md`, `SECURITY.md`, `CHANGELOG.md` y dos workflows (`build.yml` prueba cada push; `release.yml` compila el `.exe` al subir un tag y crea la release **en borrador**).

**Antes de empezar (obligatorio):**
1. El dueño confirma en el chat que **probó la app** y que se siente fluida.
2. El dueño confirma que el **co-CEO dio permiso** para publicar su código como open source GPLv3.
3. Anota las dos frases del dueño en APROBACIONES.md (APR-004, "aprobado (dueño, fecha)"). Sin eso, no sigas.

**Pasos:**
1. Compuerta de calidad: `dotnet build XhanniHaze.sln -c Release -warnaserror` (0 y 0) y `dotnet test XhanniHaze.sln -c Release` en verde. Revisa `git status`: nada de `bin/`, `obj/` ni `docs/reportes/assets/`.
2. Revisa que no se cuelen datos privados: `git grep -nIiE "gmail|Users\xan|password|token"` sin resultados reales.
3. Crea el repo y súbelo (la cuenta `Xanssj` ya está conectada en `gh`):
   ```powershell
   gh repo create Xanssj/XhanniHaze --public --source . --remote origin --description "Utilidad liviana para Windows: los iconos de tu escritorio en un panel con buscador. Gratis y open source (GPLv3)." --push
   ```
4. Espera a que el workflow "Compilar y probar" termine en verde (`gh run list --limit 3`). Si falla, arréglalo antes de seguir.
5. Tag de la versión (el workflow comprueba que coincida con `<Version>1.0.0</Version>`):
   ```powershell
   git tag -a v1.0.0 -m "Xhanni Haze 1.0.0"
   git push origin v1.0.0
   ```
6. Espera el workflow "Publicar versión". Revisa el borrador con `gh release view v1.0.0`: tiene que tener `XhanniHaze-1.0.0-win-x64.exe`, `config.example.json` y `SHA256SUMS.txt`.
7. **Publicar el borrador solo con un OK final del dueño:** `gh release edit v1.0.0 --draft=false`.
8. Temas del repo: `gh repo edit Xanssj/XhanniHaze --add-topic windows,desktop,dotnet,winforms,open-source`.
9. Informe `docs/reportes/ORD-004.md` con los links (repo, release, runs de Actions) y ORD-004 marcada `hecha`.

**Después (sugerido, no parte de esta orden):** agregar Xhanni Haze al menú "Apps" de la web (`allmighty/Web/assets/js/apps-menu.js`); eso lo decide el dueño.

### ORD-005 — detalle

Pedido del dueño (2026-11-28): que los usuarios puedan cambiar las opciones con un menú simple, sin abrir un Bloc de notas, y pulir el diseño con criterio de Apple (HIG aplicado a Windows: controles con comportamiento de Windows, identidad en color, tipografía y movimiento).

Ya hecho por Claude: la lupa se expande en campo de búsqueda solo al presionarla, y el panel se puede mover arrastrándolo desde una zona vacía (vuelve a su sitio al reabrir).

**1. Ventana "Ajustes de Xhanni Haze"** (`core`, archivo nuevo `UI/SettingsWindow.cs`)
- Ventana normal de Windows: barra de título del sistema y tamaño fijo de unos 440 × 420 DIP. Centrada en la pantalla, nunca dos abiertas a la vez, se cierra con `Esc`.
- Sigue el tema claro u oscuro (`ThemeService` / `ThemePalette`). Barra de título oscura con `DWMWA_USE_IMMERSIVE_DARK_MODE` y fondo `BackgroundOpaque`.
- **Grupos con título** al estilo de Ajustes de Apple: tarjetas redondeadas de 12 px con filas de 44 px, etiqueta a la izquierda y control a la derecha. Los interruptores se dibujan como switch (40 × 22, acento `Accent` cuando están encendidos) y reaccionan a teclado (`Espacio`) y a lector de pantalla (`AccessibleName`).
- **Los cambios se aplican al instante**, sin botón Guardar: escriben con `ConfigService.Save()` y la recarga en caliente los aplica.
- Opciones:
  - **General:**
    - "Iniciar con Windows" (switch). Con el switch encendido, debajo, "Método": Al iniciar sesión / Con el Programador de tareas (`Startup`).
    - "Atajo para abrir el panel": un campo que muestra el atajo actual (ej. "Ctrl + Shift + Espacio"). Al hacer clic dice "Presiona el nuevo atajo…" y graba la combinación. Valida que tenga al menos un modificador. Si está ocupado, avisa con texto en la misma fila, no con una alerta.
  - **Panel:** "Tamaño": Pequeño / Mediano / Grande, como control segmentado (`MenuWidthPx`/`MenuMaxHeightPx` = 440/340, 520/420, 640/540).
  - **Burbuja:** "Ocultar la burbuja después de": 1,5 s / 2,5 s / 5 s (`HideTabAfterMs`).
  - **Escritorio:**
    - "Ocultar los iconos del escritorio al iniciar" (`DesktopIconsVisible` invertido).
    - "Ocultar el icono de la bandeja en pantalla completa" (`HideTrayOnFullscreen`).
  - **Pie:** el enlace "Abrir archivo de configuración (avanzado)", que abre el `config.json` como hoy, y el texto "Xhanni Haze 1.0.0 · GPLv3" en texto secundario.
- **Pruebas** (`qa`): el mapeo de cada opción a su clave de config (tamaños, tiempos y el switch invertido) y el formato del atajo.

**2. Menú de la bandeja** (`core`), más corto y en este orden:
- Abrir panel
- Mostrar/Ocultar iconos del escritorio
- separador
- **Ajustes…**, con puntos suspensivos porque abre una ventana
- separador
- Salir de Xhanni Haze

"Recargar configuración", "Editar configuración" e "Iniciar con Windows ▸" salen del menú: quedan dentro de Ajustes.

**3. Pulido del panel** (`core`)
- Los nombres de los iconos pueden ocupar **2 líneas** como máximo, centradas y con "…" al final. Hoy se cortan en "Xhanni Con…". Ajusta el alto de la celda para que no salte.
- Hover de celda con radio de 12 px, y la misma fluidez de ahora: no agregues trabajo por frame.
- Cursor de "mover" (`SizeAll`) al pasar por una zona vacía de la cabecera, para que se note que se puede arrastrar. *(Ajuste del dueño, 2026-11-28 00:57: **quitar** `Cursors.SizeAll` — mantener el cursor normal `Cursors.Default` en la zona vacía de la cabecera porque el cambio de cursor se ve mal; el panel igual se puede seguir arrastrando desde zonas vacías.)*
- Campo de búsqueda expandido: píldora (radio igual a la mitad del alto) con el borde de acento solo mientras está activo.
- Glifos de la cabecera a 16 px con el mismo grosor. Áreas de clic de 32 × 32.

**4. Cierre** (`ceo`)
- Compuerta de calidad.
- Capturas de los Ajustes en claro y oscuro, y del panel con nombres de 2 líneas.
- Informe y APR-005.

**Fuera de alcance:** opciones nuevas fuera de esta lista, temas personalizados, cambiar de WinForms.

### ORD-006 — detalle

Pedido del dueño (2026-11-28): (1) que en el botón de la esquina superior izquierda del panel aparezca el **logo de Xhanni Studios** en lugar de la lupa fija, y (2) darle a la **burbuja / isla superior del escritorio** (`UI/EdgeTab.cs`) un aspecto **Liquid Glass estilo Apple** con un **efecto luminoso estilo Siri / Apple Intelligence al presionarla**.

**1. Logo de Xhanni Studios → lupa en `UI/MenuPanel.cs`** (`core`)
- En reposo (buscador cerrado y sin hover), el botón de la esquina superior izquierda (`32 × 32`) muestra el **logo vectorial de Xhanni Studios** (la X limpia con anillo/punto menta `#8FE3C3` y trazos nítidos sin fondo; puedes tomar como referencia el dibujo vectorial que existía en el commit `18ee24f` o `D:\XhanniStudios\allmighty\Marca\svg\logo-servidor.svg`, renderizado vectorial nítido a 18–20 px, sin bitmap borroso).
- Al pasar el cursor sobre el botón (`_logoHoverProgress`), el logo hace un crossfade suave (`150 ms`) a la **lupa** de `16 px`, con tooltip `"Buscar (Ctrl+F)"`. Al salir el cursor, vuelve al logo.
- Al hacer clic (o `Ctrl+F`), se expande el campo de búsqueda en píldora igual que ahora.

**2. Burbuja superior Liquid Glass + efecto Siri al presionar en `UI/EdgeTab.cs` y `AppContext.cs`** (`core`)
- **Material Liquid Glass (reposo y hover):**
  - Aumentar el área interna de dibujo con margen sutil para sombra y glow exterior (sin recortar el halo) manteniendo la cápsula centrada y proporcionada en el borde superior.
  - Vidrio translúcido real (`DrawGlass` con blur del fondo capturado), gradiente vertical sutil de luz en la mitad superior (reflejo especular estilo Apple Liquid Glass), borde interior luminoso de 1 px (más brillante arriba, suave abajo) y píldora/indicador central refinado que reacciona suavemente al hover.
  - En modo claro y oscuro, que se vea nítido sobre fondos claros y oscuros. Si Windows tiene apagados los efectos de transparencia o está en alto contraste, degradar limpiamente a fondo sólido / colores del sistema.
- **Efecto Siri / Apple Intelligence al hacer clic:**
  - Al presionar la burbuja, antes/durante la apertura del panel, disparar una animación corta y fluida (`220–280 ms`, respetando `Motion.EaseStandard` y el refresh rate del monitor):
    - Un **halo/borde iridiscente animado** (gradiente luminoso en movimiento alrededor de la cápsula con tonos de la marca + Siri: azul `#2997FF`, menta `#8FE3C3`, violeta `#9D7BFF` y destello blanco suave) + un ligero pulso/bloom suave (`1.0 → 1.06 → 1.0` o destello interno) antes de desvanecerse hacia el panel.
    - La apertura del panel sigue sintiéndose instantánea (no bloquear 500 ms; el pulso acompaña la transición de apertura o arranca al instante del clic).
  - **Accesibilidad y rendimiento (invariante 6):**
    - Si `SPI_GETCLIENTAREAANIMATION` está apagado (`!AnimationsEnabled`) o en alto contraste: sin pulso ni animación, abre directo.
    - Cuando la burbuja está oculta o la app suspendida: **0 timers corriendo y 0 % CPU**.

**3. Pruebas y cierre** (`qa` + `ceo`)
- `dotnet build XhanniHaze.sln -c Release -warnaserror` (0 errores, 0 advertencias) y `dotnet test XhanniHaze.sln -c Release` en verde (incluyendo prueba de `RenderPreview` de `EdgeTab` en reposo, hover y pulso Siri en claro/oscuro, y de `MenuPanel` con logo en reposo y lupa en hover).
- Capturas en `docs/reportes/assets/` (logo en panel, burbuja Liquid Glass y pulso Siri) y reporte en `docs/reportes/ORD-006.md`.
- Abrir **`APR-006`** en `APROBACIONES.md` y pedir el OK al dueño antes del commit (sin push).

### ORD-007 — detalle

Pedido del dueño (2026-11-28): reemplazar la barrita superior de `EdgeTab.cs` por una **mascota / agente propio de Xhanni Studios** que se asoma desde el borde superior de la pantalla cuando acercas el cursor, con diseño minimalista de alta gama (estilo Apple / Astro Bot / EVE).

**1. Diseño de la mascota-agente de Xhanni Studios (`UI/EdgeTab.cs`)** (`core`)
- **Silueta y proporciones (100 % vectorial GDI+ nítido con `AntiAlias`, sin bitmaps borrosos):**
  - Tamaño compacto y elegante: cápsula/cabeza flotante redondeada de unos **56 × 42 DIP** (con margen exterior para sombra y aura Siri sin recorte, pegada/asomándose desde el borde superior).
  - **Cuerpo:** cápsula suave estilo cerámica/vidrio Liquid Glass (en oscuro: `#1C1C1E` con reflejo especular superior y borde fino 1 px; en claro: `#F5F5F7` con sombra suave y borde sutil; en alto contraste: colores del sistema).
  - **Visor facial interno:** óvalo/píldora oscura redondeada (`#0D0F14`) dentro del cuerpo con brillo de cristal muy sutil.
  - **Ojos expresivos:** dos ojitos luminosos redondeados en **menta de marca `#8FE3C3`** (con brillo suave) que le dan vida e identidad instantánea.
  - **Sello Xhanni Studios:** un micro-detalle de marca sutil en la parte superior/frente o como antenita/punto luminoso en `#8FE3C3` / `#2997FF` (sin sobrecargar).
- **Micro-interacciones fluidas (respetando `Motion.EaseStandard` y `SPI_GETCLIENTAREAANIMATION`):**
  1. **Asomarse (entrada):** al acercar el mouse al borde superior, la mascota **baja asomándose suavemente desde el borde superior** (`offsetY` de `-18 DIP` a `0`) con desvanecimiento limpio (`220 ms`). Al ocultarse, vuelve a esconderse hacia arriba (`160 ms`).
  2. **Hover (viva):** al pasar el cursor encima, los ojos **miran suavemente hacia la posición X del cursor** (desplazamiento sutil de ±2–3 px) y sonríen/se arquean levemente o intensifican su brillo menta, con un pequeño halo exterior.
  3. **Clic (efecto Siri / Apple Intelligence):** al hacer clic, los ojos hacen un **guiño/destello alegre** y un **halo iridiscente estilo Siri** (`#2997FF`, `#8FE3C3`, `#9D7BFF` + destello blanco) envuelve la silueta (`220–260 ms`) mientras abre el panel de Xhanni Haze al instante.
- **Compatibilidad y rendimiento (invariante 6):**
  - Mantiene `HideTabAfterMs` (configurable desde Ajustes), `AccessibleName = "Abrir panel de Xhanni Haze"` y todo el flujo de `MouseEdgeHook` y `AppContext`.
  - Si `!AnimationsEnabled` o Alto Contraste: aparece/desaparece sin animaciones ni halo.
  - Cuando la mascota está oculta o la app suspendida: **0 timers corriendo y 0 % CPU**.

**2. Pruebas y cierre** (`qa` + `ceo`)
- `dotnet build XhanniHaze.sln -c Release -warnaserror` (0 errores, 0 advertencias) y `dotnet test XhanniHaze.sln -c Release` en verde (actualizar `EdgeTabAndLogoTests.cs` con `RenderPreview` de la mascota en reposo, hover mirando, pulso Siri, claro y oscuro).
- Capturas reales en `docs/reportes/assets/` (`ord007-mascota-oscuro.png`, `ord007-mascota-claro.png`, `ord007-mascota-siri.png`) mostradas al dueño en el informe `docs/reportes/ORD-007.md`.
- Abrir **`APR-007`** en `APROBACIONES.md` y pedir el OK al dueño antes del commit (sin push).

### ORD-008 — detalle

Pedido del dueño (2026-11-28): al arrastrar el panel (`MenuPanel`) hacia la mascota superior (`EdgeTab`), el panel se va **achicando** conforme se acerca y, si el usuario lo suelta cerca o encima de la mascota, **se cierra** cumpliendo exactamente la misma función que el botón `×` del panel.

**1. Interacción de arrastre y absorción (`UI/MenuPanel.cs`, `UI/EdgeTab.cs`, `AppContext.cs`)** (`core`)
- **Función pura de proximidad (testeable):** dada la posición actual del cursor / parte superior del panel y el centro de la mascota en el monitor actual, calcula:
  - `proximity` (`0.0` fuera del rango de atracción ~`180 DIP`, sube suavemente hasta `1.0` encima de la mascota);
  - `panelScale` (`1.0` fuera de rango → baja suavemente hasta `0.55` al acercarse, usando `Motion.EaseStandard`);
  - `inDropZone` (`true` si está dentro del radio de cierre, ej. ≤ `95 DIP` del centro de la mascota o solapando sus bounds).
- **Al empezar a arrastrar el panel (`DragStarted` / `DragMoved` / `DragEnded`):**
  - `AppContext` asoma la mascota (`EdgeTab`) en modo «zona de guardado» en el borde superior del monitor del panel (manteniéndola visible sin que se oculte por timer mientras dure el arrastre).
  - Mientras el usuario mueve el panel hacia arriba:
    - `MenuPanel` escala su dibujo en vivo según `panelScale` (y baja suavemente la opacidad hasta ~`0.78` si `inDropZone`) sin crear bitmaps extra por frame ni romper `_chromeCache`.
    - `EdgeTab` (la mascota) reacciona a `proximity`: mira hacia el panel, intensifica su halo menta/azul y, cuando `inDropZone == true`, enciende un brillo cálido/Siri indicando claramente que al soltarlo se cerrará.
- **Al soltar el panel (`DragEnded`):**
  - Si `inDropZone == true`: cierra el panel (`Dismissed` / `CloseMenu()`, igual que pulsar la `×`) y dispara el **pulso Siri + guiño** de la mascota antes de ocultarla.
  - Si `inDropZone == false`: el panel recupera su escala `1.0` y opacidad normal en su nueva posición, y la mascota vuelve a esconderse limpiamente.
- **Accesibilidad y rendimiento (invariante 6):**
  - Si `!AnimationsEnabled` o Alto Contraste: omitir animación de escala progresiva, pero conservar el cierre al soltar sobre la mascota.
  - Con panel y mascota cerrados: `0` timers y `0 %` CPU.

**2. Pruebas y cierre** (`qa` + `ceo`)
- Pruebas unitarias en `tests/XhanniHaze.Tests` para la función pura de proximidad, escala (`1.0 → 0.55`) y `inDropZone` (fuera de rango, aproximándose, encima de la mascota).
- `dotnet build XhanniHaze.sln -c Release -warnaserror` (0 errores, 0 advertencias) y `dotnet test XhanniHaze.sln -c Release` en verde.
- Informe en `docs/reportes/ORD-008.md` y **`APR-008`** en `APROBACIONES.md` pidiendo el OK al dueño antes del commit (sin push).

### ORD-009 — detalle

Decisión del dueño (2026-11-28): quitar la mascota de Xhanni Haze (la mascota se reserva para la web de Xhanni Studios) y volver a la **barra/burbuja superior Liquid Glass con pulso Siri** del commit `62b7682`, manteniendo intactos Ajustes (`ORD-005`) y el logo vectorial del panel (`ORD-006`).

1. Descartar cualquier cambio sin commitear de `ORD-008` (si estaba en curso) y restaurar `src/XhanniHaze/UI/EdgeTab.cs`, `src/XhanniHaze/Input/MouseEdgeHook.cs` y `tests/XhanniHaze.Tests/EdgeTabAndLogoTests.cs` al estado del commit `62b7682` (barra Liquid Glass + pulso Siri, sin mascota).
2. Compuerta de calidad: `dotnet build XhanniHaze.sln -c Release -warnaserror` (0 errores, 0 advertencias) y `dotnet test XhanniHaze.sln -c Release` en verde.
3. Informe corto en `docs/reportes/ORD-009.md`, abrir **`APR-009`** en `APROBACIONES.md` y pedir el OK al dueño antes del commit local (sin push).

### ORD-010 — detalle

Pedido del dueño (2026-11-28): conservar el gesto de **arrastrar el panel hacia la barra Liquid Glass superior** (`EdgeTab`) para achicarlo progresivamente al acercarse y **cerrarlo al soltarlo cerca o encima de la barra** (misma función que la `×`), pero sobre la **barra Liquid Glass** actual (sin mascota).

1. **Función pura de proximidad (`UI/DragAbsorption.cs`):** calcula `Proximity` (`0.0 → 1.0` dentro de `180 DIP`), `PanelScale` (`1.0 → 0.55` con `Motion.EaseStandard`), `PanelOpacity` (`1.0 → 0.78`) e `InDropZone` (`≤ 95 DIP` o solapando la barra Liquid Glass), escalados por DPI y preservando `InDropZone` con animaciones apagadas o Alto Contraste.
2. **Interacción sobre la barra Liquid Glass (`MenuPanel.cs`, `EdgeTab.cs`, `AppContext.cs`, `MouseEdgeHook.cs`):**
   - Al iniciar el arrastre del panel, la **barra Liquid Glass** se asoma arriba en el monitor actual (sin autoocultarse mientras dura el arrastre).
   - Al acercar el panel hacia la barra, el panel se achica suavemente (`1.0 → 0.55`) sin romper `_chromeCache` ni crear bitmaps extra; la barra Liquid Glass intensifica su brillo y enciende el halo iridiscente estilo Siri cuando `InDropZone == true`.
   - Al soltar dentro de `InDropZone`: cierra el panel (`CloseMenu()`, igual que pulsar `×`) y dispara el **pulso Siri** en la barra antes de ocultarla.
   - Al soltar fuera: el panel vuelve a escala `1.0` y opacidad normal, y la barra se oculta limpiamente.
   - Invariante 6: `0` timers y `0 %` CPU cuando panel y barra están ocultos o suspendidos.
3. **Compuerta de calidad:** pruebas unitarias (`DragAbsorptionTests.cs`), `dotnet build XhanniHaze.sln -c Release -warnaserror` (0 errores, 0 advertencias), `dotnet test XhanniHaze.sln -c Release` en verde, informe `docs/reportes/ORD-010.md` y **`APR-010`** pidiendo el OK al dueño antes del commit local (sin push).

### ORD-011 — detalle

Pedido del dueño (2026-11-30): que la 1.0.0 quede "perfecta para subir a GitHub". El diseño **no se toca**; lo que falta es lo que nota alguien que encuentra la app en GitHub y no la conoce. Todo entra en la **1.0.0** (no subir `<Version>`).

1. **Ícono de la app.** Hoy el `.exe` no tiene `<ApplicationIcon>` y sale con el ícono genérico. Crear `src/XhanniHaze/Assets/XhanniHaze.ico` desde el logo vectorial de Xhanni Studios que ya dibuja la app (tamaños 16, 24, 32, 48, 64 y 256 px, fondo transparente), declararlo en `XhanniHaze.csproj` y usar el mismo ícono en la bandeja.
2. **Aviso de primera vez.** La primera vez que se abre la app (nada guardado en la configuración), mostrar **una sola vez** un globo de la bandeja o una burbuja discreta junto a la barra Liquid Glass: *"Xhanni Haze está arriba: pasa el cursor por el borde superior o pulsa Ctrl+Shift+Espacio."* El atajo se lee de `Settings.Hotkey` (no escribirlo fijo). Guardar `FirstRunShown = true` en la configuración y no volver a mostrarlo. Respetar Alto Contraste y reducir movimiento. Agregar la clave a `config.example.json`.
3. **Aviso de versión nueva.**
   - Al arrancar (y como máximo una vez cada 24 h), consultar `https://api.github.com/repos/Xanssj/XhanniHaze/releases/latest` por HTTPS, con timeout corto y sin bloquear el arranque. Sin conexión, no hacer nada y no mostrar errores.
   - Si `tag_name` es mayor que la versión de la app, mostrar un globo de la bandeja: *"Hay una versión nueva de Xhanni Haze (vX.Y.Z)"*. Al hacer clic, abrir la página de la versión en el navegador.
   - Agregar en el menú de la bandeja el elemento **"Buscar actualizaciones"**, y en Ajustes un interruptor **"Avisarme de versiones nuevas"** (encendido por defecto).
   - **Nunca descargar ni ejecutar nada por sí sola**: solo avisa. No se envía ningún dato del usuario, solo la petición GET.
   - La comparación de versiones va en una función pura con pruebas unitarias (`1.0.0 < 1.0.1 < 1.1.0`, etiquetas con `v`, valores inválidos = no avisar).
4. **Dos `.exe` en cada versión** (`.github/workflows/release.yml`; cambiar este workflow está autorizado por esta orden):
   - `XhanniHaze-<versión>-win-x64.exe`: **autocontenido**, de un solo archivo (`--self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true`). Funciona sin instalar nada.
   - `XhanniHaze-<versión>-win-x64-ligero.exe`: el actual (`--self-contained false`), para quien ya tiene el .NET 8 Desktop Runtime.
   - `SHA256SUMS.txt` con los dos archivos y `config.example.json`.
   - Actualizar el texto de las notas del borrador: *"Recomendado: XhanniHaze-<versión>-win-x64.exe (no necesita instalar nada). La versión «ligero» necesita el .NET 8 Desktop Runtime."*
   - Comprobar en local que los dos `.exe` abren en este PC antes de pedir el APR.
5. **README que se entienda en 5 segundos.**
   - Arriba de todo, un **GIF corto** (≤ 10 s, ≤ 5 MB): pasar el cursor por el borde superior, abrir el panel, buscar con la lupa, abrir algo y cerrar arrastrando el panel hacia la barra.
   - Después, **2 capturas**: panel en modo oscuro y en modo claro.
   - Guardar todo en `docs/media/` (no en `docs/reportes/assets/`, que está ignorado). Las capturas **no pueden mostrar datos personales**: usar una configuración de ejemplo con apps comunes, sin nombres de usuario, rutas de `C:\Users\...` ni archivos privados.
   - Sección **Descargar**: cuál `.exe` elegir (autocontenido o ligero).
   - Sección **"Windows dice «Windows protegió tu PC»"**: la app no tiene firma comercial; explicar *Más información → Ejecutar de todas formas* y cómo comprobar el `SHA256SUMS.txt` con `Get-FileHash`.
   - Mencionar el atajo `Ctrl+Shift+Espacio` y cómo cambiarlo en Ajustes.
6. **Plantillas de GitHub** en `.github/ISSUE_TEMPLATE/`:
   - `reportar-problema.yml`: versión de Xhanni Haze, versión de Windows, qué pasó, qué esperabas, pasos y captura opcional.
   - `idea.yml`: qué te gustaría y para qué lo usarías.
   - `config.yml`: `blank_issues_enabled: false` y un enlace al Discord `https://discord.gg/QKmUekvX2X` para dudas.
7. **Rehacer el borrador `v1.0.0`.** El borrador actual apunta a un commit viejo. Con el OK del dueño en un APR:
   - Borrar el borrador `v1.0.0` (`gh release delete v1.0.0 --yes`; es un borrador, nadie lo ve) y la etiqueta (`git push --delete origin v1.0.0` y `git tag -d v1.0.0`).
   - Crear la etiqueta de nuevo sobre el commit final y subirla, para que el workflow arme el borrador nuevo con los dos `.exe`.
   - **Publicar el borrador solo con el OK del dueño**, igual que en ORD-004.
8. **Compuerta de calidad:**
   - `dotnet build XhanniHaze.sln -c Release -warnaserror` con 0 errores y 0 advertencias, y `dotnet test XhanniHaze.sln -c Release` en verde.
   - Prueba manual en este PC: ícono en el explorador y en la bandeja; el aviso de primera vez sale una vez y no vuelve; "Buscar actualizaciones" responde "Tienes la última versión"; los dos `.exe` abren.
   - Invariante 6: `0` timers y `0 %` CPU con panel y barra ocultos. La revisión de versiones no deja timers corriendo.
   - Informe `docs/reportes/ORD-011.md` con el GIF y las capturas enlazadas. **`APR-011`** pide el OK para el commit **y el push** a `main` (el repo ya es público), y el paso 7 va en su propio APR.

### ORD-012 — detalle

Reporte del dueño (2026-12-08), con captura: en el navegador, al llevar el cursor arriba para elegir una pestaña, sale la barra Liquid Glass encima de las pestañas y estorba. Y al reiniciar o apagar el PC, la app no vuelve a abrirse sola.

1. **La barra del borde superior solo reacciona en el escritorio.**
   - Hoy `MouseEdgeHook` muestra la barra con el cursor en el borde superior sin importar qué ventana hay debajo. Por eso tapa las pestañas del navegador, la barra de título de las apps, etc.
   - Regla nueva: el cursor en el borde **solo** asoma la barra si debajo del cursor está el escritorio. Se mira la ventana raíz bajo el cursor (`WindowFromPoint` + `GetAncestor(GA_ROOT)`): la clase es `Progman` o `WorkerW`, o la ventana es de la propia app (barra o panel abiertos).
   - En cualquier otra app la barra no aparece con el cursor. Solo se abre con el **atajo** (`Settings.Hotkey`) o desde la bandeja.
   - En **pantalla completa** no hace nada: ni el cursor ni el atajo. Esto ya lo hace la suspensión (`ShouldSuspend`), así que solo hay que comprobar que siga igual.
   - La comprobación va en el momento en que el cursor toca el borde, no en cada movimiento. Nada de timers ni polling nuevos (invariante 6).
   - Poner la decisión en una función pura (por ejemplo `EdgeTargetFilter.ShouldReact(rootClassName, isOwnProcess)`) con pruebas: escritorio sí, navegador no, ventana propia sí.
   - El arrastre del panel hacia la barra (ORD-010) tiene que seguir funcionando aunque el panel esté sobre otra app.
2. **El inicio con Windows funciona.**
   - Causa (revisada por Claude en el PC del dueño): `config.json` dice `"Startup": "registry"`, que es el valor por defecto, pero **no hay** valor `XhanniHaze` en `HKCU\...\Run` ni tarea `XhanniHaze`. `StartupService.Apply` solo se llama al cambiar el modo en Ajustes o con `--install-autostart`. Nadie lo instala la primera vez, y si el `.exe` se mueve o se actualiza, la entrada queda apuntando a otra ruta.
   - Arreglo: al arrancar la app, comprobar que el arranque real coincide con `Settings.Startup` y con la ruta actual del `.exe`. Si falta o apunta a otra ruta, aplicarlo en silencio con `StartupService.Apply`. Si falla, dejarlo en `DebugLog` y no mostrar errores en cada arranque.
   - Probar los dos modos, `registry` y `task`. Con `"off"` no se instala nada.
   - Si el arranque está en `"off"`, al salir de la app o al cerrar la sesión de Windows (`SystemEvents.SessionEnding`), volver a mostrar los iconos del escritorio. Así nadie queda con el escritorio escondido y sin la app para recuperarlo. Con arranque activado, se mantiene como está.
3. **Compuerta de calidad:**
   - `dotnet build XhanniHaze.sln -c Release -warnaserror` con 0 errores y 0 advertencias, y `dotnet test XhanniHaze.sln -c Release` en verde.
   - Prueba manual en este PC:
     - En Chrome o Edge, con el cursor arriba sobre las pestañas, la barra **no** sale. El atajo sí abre el panel.
     - En el escritorio vacío, la barra sale con el cursor como antes.
     - En un video en pantalla completa, nada responde.
     - Reiniciar el PC: Xhanni Haze arranca solo y el escritorio queda como estaba.
   - Subir `<Version>` a 1.1.1 y sincronizar `CurrentAppVersion` y `UserAgentValue`. Agregar la entrada en `CHANGELOG.md`.
   - Informe `docs/reportes/ORD-012.md` y **`APR-013`** para el commit y el push. El tag `v1.1.1` y la publicación van en su propio APR, con el OK del dueño.

### ORD-013 — detalle

Pedido del dueño (2026-12-08): que las actualizaciones se hagan desde el programa. Cambia la regla de ORD-011 «nunca descargar ni ejecutar nada»: ahora la app **puede** descargar e instalar una versión nueva, pero **solo cuando el usuario lo pide con un clic**.

1. **Aviso con botón.** Cuando hay versión nueva, el globo o aviso dice: *"Hay una versión nueva de Xhanni Haze (vX.Y.Z). ¿Actualizar ahora?"*, con las opciones **Actualizar** y **Ver novedades**. Ver novedades abre la página de la versión, como hoy. "Buscar actualizaciones" de la bandeja y de Ajustes ofrece lo mismo.
2. **Descarga segura.**
   - Del JSON de `releases/latest` tomar el asset de la **misma variante** que se está usando: autocontenido o `-ligero`, según el nombre del `.exe` o según `RuntimeInformation`. Tomar también `SHA256SUMS.txt`.
   - Solo URLs `https://github.com/Xanssj/XhanniHaze/releases/download/...` o del dominio de descarga de GitHub al que redirige. Si no, no descargar. Ampliar `IsSafeReleaseUrl` con pruebas.
   - Descargar en `%LOCALAPPDATA%\XhanniHaze\update\`, mostrar el progreso en la bandeja o en Ajustes, y dejar cancelar.
   - **Comprobar el SHA-256** contra `SHA256SUMS.txt`. Si no coincide, borrar la descarga, avisar *"La descarga no es válida, no se instaló nada"* y no seguir.
3. **Reemplazo y reinicio.**
   - Un `.exe` que está corriendo no se puede sobrescribir, pero sí renombrar. Renombrar el actual a `XhanniHaze.exe.old`, mover el nuevo a la misma ruta y lanzarlo con `--updated`. La app vieja se cierra (soltar el mutex antes) y la nueva borra el `.old` al arrancar.
   - Si algo falla a mitad de camino, dejar el `.exe` original en su lugar. La app nunca puede quedar rota.
   - Si la carpeta no se puede escribir (por ejemplo, en `Program Files`), avisar y ofrecer abrir la página de descarga. No pedir permisos de administrador.
   - Después de actualizar, rehacer el arranque con Windows con la ruta nueva (reusar el arreglo de ORD-012).
4. **Lo que no cambia:**
   - Nada se descarga ni se instala sin el clic del usuario. El interruptor "Avisarme de versiones nuevas" sigue apagando todo.
   - No se envía ningún dato del usuario.
   - Sin timers nuevos con la app en reposo (invariante 6).
5. **Compuerta de calidad:**
   - Pruebas unitarias de la elección del asset, la validación de URL y la comprobación del SHA-256 (que coincide, que no coincide, que falta en la lista).
   - Build `-warnaserror` y `dotnet test` en verde.
   - Prueba manual de punta a punta: con un `.exe` 1.1.1 local, actualizar a 1.2.0 desde un **borrador o pre-release de prueba**, nunca una versión publicada sin OK. Probar las dos variantes. Probar también un hash roto, que no debe instalar nada.
   - `<Version>` 1.2.0, `CHANGELOG.md`, informe `docs/reportes/ORD-013.md` y **APR** para el commit y el push. Tag y publicación con el OK del dueño.

