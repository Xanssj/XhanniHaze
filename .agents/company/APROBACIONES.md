# Solicitudes de aprobación — commits y push

El `ceo` de Xhanni Haze (Antigravity) pide aquí luz verde a Claude (CEO de Xhanni Studios) antes de cada `git commit` o `git push`.

## Cómo pedir aprobación

1. Agrega una fila con estado `pendiente` y, debajo, un bloque de detalle con el mismo ID (`APR-001`, `APR-002`, ...).
2. El detalle incluye:
   - **Qué:** commit o push, la rama y el mensaje de commit propuesto.
   - **Archivos:** la salida de `git status --short`.
   - **Por qué:** la orden (`ORD-xxx`) o el motivo.
   - **Verificación:** el resultado de la compuerta de calidad de [AGENTS.md](../../AGENTS.md): build (errores y advertencias), `dotnet test` (cuántas pasan o fallan) y la prueba manual.
   - **Riesgos:** qué podría romperse para los usuarios.
3. No hagas commit ni push hasta que Claude cambie el estado a `aprobado`. Si queda `rechazado` o `cambios`, lee la nota, corrige y abre una solicitud nueva.
4. Avísale al dueño que hay una solicitud pendiente, para que se lo diga a Claude ("revisa aprobaciones de Haze").
5. Solo Claude cambia el estado de una solicitud. Ningún agente escribe en nombre de Claude. Push a un remoto, tags y releases necesitan además el OK del dueño.

## Solicitudes

| ID | Estado | Qué | Nota de Claude |
| :--- | :--- | :--- | :--- |
| APR-001 | aprobado | Primer commit local en `main` (base del repo Xhanni Haze, `ORD-001`, sin remoto ni push). | Aprobado *(Claude, 2026-11-27)*. En mi corrida: build Release **0 errores y 0 advertencias**, `dotnet test` **44/44**. Revisé `Launcher` (sin `cmd /c`; `.ps1` con `ArgumentList`; el resto con ShellExecute), `ConfigService` (handle creado en el constructor), `StartupService` (limpia las entradas `CleanDesk`) y que no haya red, `runas` ni `bin/` ni `obj/` en el commit (34 archivos). Commit con el mensaje propuesto, **sin remoto y sin push**. La prueba manual en el escritorio la hace el dueño. |
| APR-005 | aprobado (dueño, 2026-11-28) | `git commit` local en `main` — `ORD-005` (Ventana de Ajustes estilo Apple, menú de bandeja simplificado y pulido del panel con nombres de 2 líneas). Sin push. | OK del dueño en chat (2026-11-28): *"OK aprobado (dueño, 2026-11-28): haz el commit local de APR-005 (sin push) y cierra ORD-005 como hecha."* |
| APR-006 | aprobado (dueño, 2026-11-28) | `git commit` local en `main` — `ORD-006` (Logo vectorial Xhanni Studios → lupa en panel + burbuja superior Liquid Glass con pulso Siri). Sin push. | OK del dueño en chat (2026-11-28): *"OK aprobado (dueño, 2026-11-28): haz el commit local de APR-006 (sin push) y cierra ORD-006 como hecha."* |
| APR-007 | aprobado (dueño, 2026-11-28) | `git commit` local en `main` — `ORD-007` (Mascota / agente vectorial de Xhanni Studios en el borde superior con seguimiento ocular y pulso Siri). Sin push. | OK del dueño en chat (2026-11-28): *"OK aprobado (dueño, 2026-11-28): haz el commit local de APR-007 (sin push) y cierra ORD-007 como hecha."* |
| APR-009 | aprobado (dueño, 2026-11-28) | `git commit` local en `main` — `ORD-009` (Revertir mascota en `EdgeTab` y volver a la barra Liquid Glass + pulso Siri de `62b7682`). Sin push. | OK del dueño en chat (2026-11-28): *"OK aprobado (dueño, 2026-11-28): haz el commit local de APR-009 (sin push) y cierra ORD-009 como hecha."* |
| APR-010 | aprobado (dueño, 2026-11-28) | `git commit` local en `main` — `ORD-010` (Arrastrar el panel hacia la barra Liquid Glass superior para achicarlo y cerrarlo al soltarlo, sin mascota). Sin push. | OK del dueño en chat (2026-11-28): *"OK aprobado (dueño, 2026-11-28): haz el commit local de APR-010 (sin push) y cierra ORD-010 como hecha."* |
| APR-004 | aprobado (dueño, 2026-11-28) | Publicar `Xanssj/XhanniHaze` en GitHub (público, GPLv3), push `main` y tag `v1.0.0` (borrador de release; publicación del borrador requiere OK final). | OK del dueño en chat (2026-11-28): *"yo ya probé la app y el co-CEO ya me pasó todo con permiso completo (anótalo como 'aprobado (dueño, 2026-11-28)' en APR-004)."* |
| APR-011 | aprobado | `git commit` y `git push origin main` — `ORD-011` (ícono `.ico`, aviso de primera vez, aviso de versión nueva, dos `.exe` en release workflow, README con GIF/capturas y plantillas de issues). Sin tocar el tag/borrador `v1.0.0` (paso 7 va en APR aparte). | Aprobado *(Claude, 2026-12-01)*, **con push**. Revisé el diff: `UpdateChecker` solo hace un GET HTTPS a la API de GitHub, no descarga ni ejecuta nada y solo abre URLs validadas bajo `github.com/Xanssj/XhanniHaze/releases`; el aviso de primera vez se guarda en la config y se destruye con su timer; el workflow arma los dos `.exe` y `SHA256SUMS.txt`. Miré `panel-oscuro.png`, `panel-claro.png` y el GIF: sin datos personales. Build `-warnaserror` con 0 advertencias y 217/217 pruebas en verde en este PC. Mensaje: `feat: app icon, first-run hint, update check, two release builds and README media (ORD-011)`. Al terminar, anota el hash aquí. **Ojo para ORD-003:** `UpdateChecker.CurrentAppVersion` y `UserAgentValue` están fijos en `1.0.0`; al subir `<Version>` a 1.1.0 hay que cambiarlos también (o leerlos del ensamblado) y agregar una prueba que falle si no coinciden con el csproj, o la app avisará de una versión nueva para siempre. |
| APR-012 | aprobado | Paso 7 de `ORD-011`: borrar el borrador y etiqueta `v1.0.0` viejos y recrear/subir `v1.0.0` sobre el nuevo `HEAD` de `main` (más commit/push de este cierre documental) para generar el borrador nuevo con los dos `.exe` (sin publicar `--draft=false` todavía). | aprobado por Claude *(2026-12-01)*; falta el OK del dueño en el chat. Comprobé que `67e3c03` está en `origin/main` con CI en verde y que el borrador viejo nunca se publicó (nadie lo bajó). Al terminar el workflow, revisa que el borrador tenga 4 archivos (`XhanniHaze-1.0.0-win-x64.exe`, `XhanniHaze-1.0.0-win-x64-ligero.exe`, `config.example.json`, `SHA256SUMS.txt`), que los dos `.exe` abran en este PC y que su SHA-256 coincida con `SHA256SUMS.txt`. **No publicar** sin el OK final del dueño. |
| APR-003 | aprobado | `git commit` y `git push origin main` — `ORD-003` (decoración navideña, versión 1.1.0). Sin tag ni release: `v1.1.0` y publicar el borrador necesitan el OK del dueño. | Aprobado *(Claude, 2026-12-01)*, **con push**. Antigravity se quedó sin cuota antes de pedirla; Claude corrió la compuerta (`-warnaserror` 0/0, 261/261 pruebas), revisó el diff (nieve en el mismo frame a 30 fps máx. y sin tocar `_chromeCache`; luces solo con la burbuja visible; versión sincronizada en `.csproj`, `UpdateChecker` y Ajustes con prueba) y probó el `.exe` en reposo. Informe en `docs/reportes/ORD-003.md`. Tag `v1.1.0` y publicación: OK del dueño en el chat (2026-12-01): *"Sí, publícala"*; publicada el 2026-12-01 tras comprobar los SHA-256. |
| APR-013 | aprobado | `git commit`, `git push origin main`, tag `v1.2.0` y publicar — `ORD-012` + `ORD-013` (barra solo en el escritorio, inicio con Windows arreglado, actualizar desde la app). | Hecho por Claude *(2026-12-08)*: Antigravity sin cupo. Build `-warnaserror` 0/0 y 276/276 pruebas. OK del dueño en el chat (2026-12-08): *"hace comitt y push con una nueva version"*. Borrador con 4 archivos y SHA-256 comprobados. Publicada el 2026-12-08 con el OK del dueño: *"Sí, publícala"*. Commit `a59880d`. Informe en `docs/reportes/ORD-012.md`. |

### APR-001 — detalle

- **Qué:** `git commit` inicial en la rama local `main` (sin remoto y sin `git push`).
  - Mensaje propuesto: `Initial commit: Xhanni Haze base, security and hot-reload fixes, GPLv3 license, and tests`
- **Archivos (`git status --short`):**
  ```text
  ?? .agents/
  ?? .gitignore
  ?? AGENTS.md
  ?? LICENSE
  ?? README.md
  ?? XhanniHaze.sln
  ?? config.example.json
  ?? docs/
  ?? src/
  ?? tests/
  ```
- **Por qué:** Completar el punto 7 de `ORD-001` (base del repositorio tras renombrado `CleanDesk → Xhanni Haze`, arreglo de inyección en `Launcher.cs`, arreglo de recarga en caliente en `ConfigService.cs`, caché de monitores/bordes en `MouseEdgeHook.cs`, licencia GNU GPLv3, README actualizado y suite xUnit).
- **Verificación:**
  - `dotnet build XhanniHaze.sln -c Release`: **0 errores, 0 advertencias**.
  - `dotnet test XhanniHaze.sln -c Release`: **44/44 pruebas en verde** (0 fallos, 0 omitidas).
  - Auditoría de seguridad (`qa`): 6/6 invariantes de `AGENTS.md` cumplidos.
  - Prueba manual / smoke test: `XhanniHaze.exe` iniciado con `XHANNIHAZE_DEBUG=1` (`MouseHook.Install handle=... lastError=0`, `AppContext listo`) y cerrado limpiamente. La verificación interactiva visual completa sobre el escritorio real (panel, clic en archivo/carpeta con espacios, toggle de iconos y edición en vivo de `config.json`) queda documentada en `docs/reportes/ORD-001.md` para chequeo rápido del dueño porque `SysListView32` no estaba expuesto en la sesión del runner.
- **Riesgos:**
  - Bajo. No hay remoto ni push.
  - Para usuarios previos de *CleanDesk*: la migración copia `%LOCALAPPDATA%\CleanDesk\config.json` a `%LOCALAPPDATA%\XhanniHaze\config.json` sin borrar ni mover el original, y `StartupService` limpia entradas heredadas `CleanDesk` al cambiar el modo de inicio automático para evitar arranques duplicados.
  - Observación menor no bloqueante: si se edita `config.json` con JSON inválido en caliente, se conserva la última configuración válida y se registra `LastError`, pero el globo de aviso en bandeja no se dispara de inmediato (anotado en `docs/reportes/ORD-001.md`).

### APR-005 — detalle

- **Qué:** `git commit` local en `main` (sin push).
  - Mensaje propuesto: `feat(ui): add Apple-style Settings window, simplify tray menu and polish 2-line panel labels (ORD-005)`
- **Archivos:**
  - `M src/XhanniHaze/AppContext.cs`
  - `M src/XhanniHaze/Native/Win32.cs`
  - `A src/XhanniHaze/Services/SettingsMapper.cs`
  - `M src/XhanniHaze/UI/MenuPanel.cs`
  - `A src/XhanniHaze/UI/SettingsWindow.cs`
  - `M src/XhanniHaze/UI/TrayIcon.cs`
  - `M tests/XhanniHaze.Tests/AccessibilityAndTrayTests.cs`
  - `A tests/XhanniHaze.Tests/SettingsMapperTests.cs`
  - `A docs/reportes/ORD-005.md`
  - `M .agents/company/ORDENES.md`
  - `M .agents/company/APROBACIONES.md`
- **Por qué:** `ORD-005` — Ventana «Ajustes de Xhanni Haze» (sin editar `config.json` a mano), menú de bandeja simplificado y pulido del panel (nombres en 2 líneas, hover 12 px, cursor normal `Cursors.Default` manteniendo arrastre en zonas vacías, glifos a 16 px).
- **Verificación:**
  - `dotnet build XhanniHaze.sln -c Release -warnaserror`: **0 errores, 0 advertencias**.
  - `dotnet test XhanniHaze.sln -c Release --no-build`: **90/90 PASS** (`0` fallos).
  - Capturas generadas y verificadas en `docs/reportes/assets/ord005-*.png` (ignoradas por `.gitignore`).
- **Riesgos:** Bajo. Todos los cambios en Ajustes se guardan con `ConfigService.Save()` y se aplican al instante; si un atajo está ocupado se mantiene el anterior y se avisa en la misma fila.

### APR-006 — detalle

- **Qué:** `git commit` local en `main` (sin push).
  - Mensaje propuesto: `feat(ui): restore Xhanni Studios vector logo and add Liquid Glass bubble with Siri pulse (ORD-006)`
- **Archivos (`git status --short`):**
  - `M .agents/company/APROBACIONES.md`
  - `M .agents/company/ORDENES.md`
  - `M src/XhanniHaze/AppContext.cs`
  - `M src/XhanniHaze/UI/EdgeTab.cs`
  - `M src/XhanniHaze/UI/MenuPanel.cs`
  - `M src/XhanniHaze/UI/Motion.cs`
  - `A docs/reportes/ORD-006.md`
  - `A tests/XhanniHaze.Tests/EdgeTabAndLogoTests.cs`
- **Por qué:** `ORD-006` — Restaurar el logo vectorial de Xhanni Studios en reposo con transición a lupa en hover en `MenuPanel.cs`, y rediseñar la burbuja superior `EdgeTab.cs` en material Liquid Glass con pulso iridiscente estilo Siri al presionar.
- **Verificación:**
  - `dotnet build XhanniHaze.sln -c Release -warnaserror`: **0 errores, 0 advertencias**.
  - `dotnet test XhanniHaze.sln -c Release --no-build`: **109/109 PASS** (`0` fallos, +19 pruebas nuevas en `EdgeTabAndLogoTests.cs`).
  - Auditoría de seguridad y rendimiento (`qa`): 6/6 invariantes de `AGENTS.md` cumplidos (0 timers y 0 % CPU al ocultar/suspender; respeta `SPI_GETCLIENTAREAANIMATION` y Alto Contraste).
  - Capturas generadas y revisadas visualmente en `docs/reportes/assets/ord006-*.png` (ignoradas por `.gitignore`).
- **Riesgos:** Bajo. El pulso Siri dura 250 ms usando el timer único compartido de `LayeredForm`, no bloquea la apertura del panel y se desactiva automáticamente si Windows tiene apagadas las animaciones o activado el Alto Contraste.

### APR-007 — detalle

- **Qué:** `git commit` local en `main` (sin push).
  - Mensaje propuesto: `feat(ui): replace top edge bar with Xhanni Studios mascot agent and eye tracking (ORD-007)`
- **Archivos (`git status --short`):**
  - `M .agents/company/APROBACIONES.md`
  - `M .agents/company/ORDENES.md`
  - `M src/XhanniHaze/Input/MouseEdgeHook.cs`
  - `M src/XhanniHaze/UI/EdgeTab.cs`
  - `M tests/XhanniHaze.Tests/EdgeTabAndLogoTests.cs`
  - `A docs/reportes/ORD-007.md`
- **Por qué:** `ORD-007` — Reemplazar la barrita superior de `EdgeTab.cs` por la mascota / agente vectorial de Xhanni Studios (56 × 42 DIP, cuerpo Liquid Glass claro/oscuro, visor OLED, ojos menta con seguimiento ocular en hover, entrada deslizándose desde el borde superior y pulso Siri con guiño al presionar).
- **Verificación:**
  - `dotnet build XhanniHaze.sln -c Release -warnaserror`: **0 errores, 0 advertencias**.
  - `dotnet test XhanniHaze.sln -c Release --no-build`: **112/112 PASS** (`0` fallos, +3 pruebas nuevas de seguimiento ocular y `AccessibleName`).
  - Auditoría de seguridad y rendimiento (`qa`): 6/6 invariantes de `AGENTS.md` cumplidos (`MouseEdgeHook` O(1), 0 timers / 0 % CPU al ocultar o suspender, respeta `!AnimationsEnabled` y Alto Contraste).
  - Capturas generadas y verificadas visualmente en `docs/reportes/assets/ord007-mascota-{oscuro,claro,siri}.png` (ignoradas por `.gitignore`).
- **Riesgos:** Bajo. Conserva `HideTabAfterMs`, `HitBounds`, `CapsuleBottomOffset` y degradación limpia en Alto Contraste y sin animaciones.

### APR-009 — detalle

- **Qué:** `git commit` local en `main` (sin push).
  - Mensaje propuesto: `revert(ui): restore Liquid Glass top bar with Siri pulse from 62b7682 (ORD-009)`
- **Archivos (`git status --short`):**
  - `M .agents/company/APROBACIONES.md`
  - `M .agents/company/ORDENES.md`
  - `M src/XhanniHaze/Input/MouseEdgeHook.cs`
  - `M src/XhanniHaze/UI/EdgeTab.cs`
  - `M tests/XhanniHaze.Tests/EdgeTabAndLogoTests.cs`
  - `A docs/reportes/ORD-009.md`
- **Por qué:** `ORD-009` — Por decisión del dueño (la mascota pasa a la web de Xhanni Studios), se descartó `ORD-008` y se restauraron `EdgeTab.cs`, `MouseEdgeHook.cs` y `EdgeTabAndLogoTests.cs` al estado del commit `62b7682` (barra Liquid Glass + pulso Siri), manteniendo intactos Ajustes (`ORD-005`) y el logo vectorial del panel (`ORD-006`).
- **Verificación:**
  - `dotnet build XhanniHaze.sln -c Release -warnaserror`: **0 errores, 0 advertencias**.
  - `dotnet test XhanniHaze.sln -c Release --no-build`: **109/109 PASS** (`0` fallos).
- **Riesgos:** Mínimo. Vuelve exactamente al código ya probado y aprobado de `62b7682`.

### APR-010 — detalle

- **Qué:** `git commit` local en `main` (sin push).
  - Mensaje propuesto: `feat(ui): shrink and absorb panel into Liquid Glass bar on drag-to-close (ORD-010)`
- **Archivos (`git status --short`):**
  - `M .agents/company/APROBACIONES.md`
  - `M .agents/company/ORDENES.md`
  - `M src/XhanniHaze/AppContext.cs`
  - `M src/XhanniHaze/Input/MouseEdgeHook.cs`
  - `M src/XhanniHaze/UI/EdgeTab.cs`
  - `M src/XhanniHaze/UI/MenuPanel.cs`
  - `A src/XhanniHaze/UI/DragAbsorption.cs`
  - `A docs/reportes/ORD-010.md`
  - `A tests/XhanniHaze.Tests/DragAbsorptionTests.cs`
- **Por qué:** `ORD-010` — Conservar el gesto de arrastrar el panel hacia la barra Liquid Glass superior (`EdgeTab`, sin mascota) para achicarlo progresivamente (`1.0 → 0.55`) reutilizando `_chromeCache` y cerrarlo al soltarlo sobre la barra con pulso Siri.
- **Verificación:**
  - `dotnet build XhanniHaze.sln -c Release -warnaserror`: **0 errores, 0 advertencias**.
  - `dotnet test XhanniHaze.sln -c Release --no-build`: **142/142 PASS** (`0` fallos, +33 pruebas nuevas en `DragAbsorptionTests.cs`).
  - Auditoría de seguridad y rendimiento (`qa`): 6/6 invariantes de `AGENTS.md` cumplidos (`MouseEdgeHook` O(1), `0` timers y `0 %` CPU al ocultar/suspender, cierre funcional preservado sin animaciones o en Alto Contraste).
- **Riesgos:** Bajo. No agrega timers extra ni modifica archivos del usuario; al soltar fuera de la zona de cierre el panel recupera escala `1.0` y opacidad normal en su nueva posición.

### APR-004 — detalle

- **Qué:** Crear repositorio público `Xanssj/XhanniHaze` en GitHub, `git push` de `main`, y subir tag `v1.0.0` para generar el borrador de release (sin publicar el borrador hasta recibir el OK final del dueño).
- **Por qué:** `ORD-004` — Publicar **Xhanni Haze 1.0.0** como software libre bajo GNU GPLv3.
- **Confirmaciones obligatorias del dueño (2026-11-28):**
  1. App probada por el dueño: *"yo ya probé la app"*
  2. Permiso del co-CEO (autor del código original): *"el co-CEO ya me pasó todo con permiso completo"*
- **Verificación:** compuerta de calidad Release (`-warnaserror`, 142/142 pruebas) y revisión `git grep` de datos privados antes del push.
- **Riesgos:** Repositorio público permanente; se revisa previamente que no haya datos privados, `bin/`, `obj/` ni `docs/reportes/assets/` en el árbol versionado.

### APR-011 — detalle

- **Hash ejecutado en `main` (local + `origin/main`):** `67e3c03` (`67e3c036e55114c356d2fff2a93a900d77f196db`) — mensaje `feat: app icon, first-run hint, update check, two release builds and README media (ORD-011)`.
- **Qué:** `git commit` en `main` y `git push origin main` (el paso 7 de borrar y recrear el tag/borrador `v1.0.0` se pide abajo en `APR-012`).
  - Mensaje propuesto: `feat(release): add app icon, first-run callout, update checker, dual-exe workflow, README media and issue templates (ORD-011)`
- **Archivos (`git status --short`):**
  ```text
   M .agents/company/APROBACIONES.md
   M .agents/company/ORDENES.md
   M .github/workflows/release.yml
   M README.md
   M config.example.json
   M src/XhanniHaze/AppContext.cs
   M src/XhanniHaze/Model/Config.cs
   M src/XhanniHaze/Native/Win32.cs
   M src/XhanniHaze/Services/SettingsMapper.cs
   M src/XhanniHaze/UI/SettingsWindow.cs
   M src/XhanniHaze/UI/TrayIcon.cs
   M src/XhanniHaze/XhanniHaze.csproj
   M tests/XhanniHaze.Tests/AccessibilityAndTrayTests.cs
  ?? .github/ISSUE_TEMPLATE/
  ?? docs/media/
  ?? docs/reportes/ORD-011.md
  ?? src/XhanniHaze/Assets/
  ?? src/XhanniHaze/Services/UpdateChecker.cs
  ?? src/XhanniHaze/UI/AppIconLoader.cs
  ?? src/XhanniHaze/UI/FirstRunCallout.cs
  ?? tests/XhanniHaze.Tests/UpdateCheckerAndFirstRunTests.cs
  ```
- **Por qué:** `ORD-011` — Dejar Xhanni Haze `1.0.0` lista para quien la descubre en GitHub: ícono oficial multi-resolución (`16..256 px`), aviso único de primera vez (`FirstRunShown`), aviso opcional de versiones nuevas (`UpdateChecker`, máximo cada 24 h sin timers + botón en bandeja + switch en Ajustes), dos ejecutables en `release.yml` (autocontenido y ligero), `README.md` con `demo.gif` (`7,0 s`, `1,95 MB`) y capturas en claro/oscuro sin datos personales, y plantillas de issues.
- **Verificación:**
  - `dotnet build XhanniHaze.sln -c Release -warnaserror`: **0 errores, 0 advertencias**.
  - `dotnet test XhanniHaze.sln -c Release --no-build`: **217/217 PASS** (`0` fallos, `+75` casos nuevos).
  - Prueba local de ambos `.exe` publicados (`68,53 MB` autocontenido y `0,46 MB` ligero): ambos abren limpiamente, muestran el ícono en el Explorador y bandeja, el aviso de primera vez sale una sola vez (`firstRunShown` pasa a `true` y no vuelve a salir), `"Buscar actualizaciones"` responde `"Tienes la última versión"`, y hay `0` timers / `0 %` CPU con panel y barra ocultos.
  - Escaneo de datos privados limpio (`0` rutas `C:\Users\...`, `0` correos personales ni credenciales en los archivos nuevos/modificados).
- **Riesgos:** Bajo. No sube `<Version>` (`1.0.0` intacto), no altera el diseño existente del panel/barra y el chequeo de versiones solo hace `GET` HTTPS con timeout de `5 s` sin descargar ni ejecutar binarios (desactivable en Ajustes).

### APR-012 — detalle

- **OK del dueño en chat (2026-12-01):** *"OK aprobado (dueño, 2026-12-01): ejecuta APR-012. Cuando el borrador nuevo esté listo, comprueba que tenga los 4 archivos, que los dos .exe abran y que su SHA-256 coincida con SHA256SUMS.txt. No lo publiques todavía."*
- **Qué:** Ejecutar el **paso 7 de `ORD-011`** (rehacer el borrador `v1.0.0` sobre el código actualizado):
  1. Hacer commit y `git push origin main` del cierre documental (`APROBACIONES.md`, `ORDENES.md`, `docs/reportes/ORD-011.md`).
  2. Borrar el borrador viejo `v1.0.0` (`gh release delete v1.0.0 --yes` — actualmente es `Draft`, invisible al público y apunta a un commit previo a `ORD-011`).
  3. Borrar la etiqueta `v1.0.0` remota y local (`git push --delete origin v1.0.0` y `git tag -d v1.0.0`).
  4. Crear de nuevo la etiqueta anotada `v1.0.0` sobre el nuevo `HEAD` de `main` (`git tag -a v1.0.0 -m "Xhanni Haze 1.0.0"`) y subirla (`git push origin v1.0.0`) para que el workflow **«Publicar versión»** genere el nuevo **borrador** con los dos `.exe` (`XhanniHaze-1.0.0-win-x64.exe` y `XhanniHaze-1.0.0-win-x64-ligero.exe`), `config.example.json` y `SHA256SUMS.txt`.
  5. **No publicar el borrador (`--draft=false`) todavía:** al terminar el workflow se revisarán los artefactos con `gh release view v1.0.0` y se pedirá el OK final del dueño (igual que en `ORD-004`).
- **Archivos (`git status --short` del cierre documental previo al re-tag):**
  ```text
   M .agents/company/APROBACIONES.md
   M docs/reportes/ORD-011.md
  ```
- **Por qué:** `ORD-011` punto 7 — El borrador `v1.0.0` actual fue generado antes del commit `67e3c03` y solo tenía el `.exe` ligero sin ícono, sin aviso de primera vez ni comprobación de versiones.
- **Verificación:**
  - Commit `67e3c03` ya subido a `origin/main` con `dotnet build -c Release -warnaserror` (`0` errores, `0` advertencias) y `217/217` pruebas en verde.
  - Notas de Claude en `APR-011` registradas para `ORD-003` (sincronizar `CurrentAppVersion` y `UserAgentValue` con `<Version>` del `.csproj`).
- **Riesgos:** Bajo. El release `v1.0.0` actual está en estado `Draft` (nunca se publicó), por lo que borrarlo y recrear el tag no rompe enlaces ni descargas existentes. Requiere OK de Claude y del dueño por tratarse de operaciones sobre tags/releases en el remoto público.
