# Xhanni Haze — Reglas del equipo de agentes (Antigravity)

Este repositorio es **Xhanni Haze** (Xhanni Studios): una utilidad liviana de Windows para usar el escritorio sin minimizar nada. Muestra una burbuja en el borde superior de la pantalla que se desvanece, un panel con los iconos del escritorio en cuadrícula con scroll, abre apps y carpetas, y oculta o muestra los iconos del escritorio con un clic. Es gratis y de código abierto (GNU GPLv3).

Hecha en C# / .NET 8 WinForms. El código original (nombre de trabajo *CleanDesk*) lo escribió el co-CEO de Xhanni Studios.

## Quién manda

```
Dueño (Board)
  └─ Claude: CEO de Xhanni Studios (coordinación general)
       └─ ceo de este equipo (Antigravity)
            ├─ core: código de la app
            └─ qa: pruebas, seguridad y compuerta de calidad
```

## Política de runtime (obligatoria)

- **Solo agentes nativos de Antigravity** (Swarm o subagentes con modelos de Antigravity). Prohibido invocar `claude`, `claude_local` o Claude Code.
- **Bajo demanda:** activa solo los roles que la tarea necesite. Sin ciclos automáticos.
- **Sin roles nuevos** sin permiso del dueño.

## Roles

| Slug | Rol | Archivos que posee |
| :--- | :--- | :--- |
| `ceo` | Coordinador. Lee las órdenes, planifica, delega, integra y le informa al dueño en español. | `docs/reportes/**`, `README.md`, `CHANGELOG.md` |
| `core` | Ingeniero C# / Win32. | `src/**`, `*.sln`, `*.csproj`, `config.example.json` |
| `qa` | Pruebas y seguridad. Corre la compuerta de calidad antes de declarar algo listo. | `tests/**` |

## Gobernanza

- **Órdenes:** Claude deja las órdenes en [.agents/company/ORDENES.md](.agents/company/ORDENES.md). Al empezar cada sesión, el `ceo` las lee y ejecuta las `pendiente` en orden.
- **Commits y push:** antes de cada `git commit` o `git push`, el `ceo` pide luz verde a Claude en [.agents/company/APROBACIONES.md](.agents/company/APROBACIONES.md) y espera el `aprobado`.
- **Publicar** (crear el repo en GitHub, `git push` a un remoto público, tags, releases, subir binarios): además de Claude, necesita el OK del dueño. El primer push público también necesita el permiso del co-CEO, autor del código original.
- **Ningún agente escribe en nombre de Claude** ni cambia el estado de una aprobación.
- **Sin cupo de Claude (decisión del dueño, 2026-11-28):** mientras Claude no tenga cupo, el dueño aprueba directo en el chat de Antigravity. El `ceo` copia la frase exacta del dueño en la nota de la solicitud y firma **"aprobado (dueño, fecha)"**, nunca como Claude. Igual corre la compuerta de calidad antes de pedirla. Claude revisa esas aprobaciones cuando vuelva.

## Compuerta de calidad (antes de declarar listo)

1. `dotnet build -c Release` sobre la solución, con **0 errores y 0 advertencias**.
2. `dotnet test` en verde.
3. Una prueba manual corta, anotada en el informe: abrir la app, mostrar el panel, abrir un archivo y una carpeta con espacios en el nombre, ocultar y mostrar los iconos, y cerrar la app.

## Invariantes de seguridad (no negociables)

1. **Sin red:** la app no se conecta a internet. Sin telemetría, sin cuentas, sin anuncios, sin buscar actualizaciones por su cuenta.
2. **Sin administrador:** corre como el usuario normal (`asInvoker`). El inicio con Windows usa solo `HKCU\...\Run` o `schtasks /RL LIMITED`.
3. **No toca los archivos del usuario:** solo lee el escritorio y oculta o muestra los iconos. Nunca mueve, borra ni renombra nada.
4. **Abrir sin inyección:** nunca armes una línea de comandos pegando una ruta o un nombre de archivo (`cmd /c {ruta}`). Abre con `UseShellExecute = true` sobre la ruta, o pasa los argumentos por `ProcessStartInfo.ArgumentList`.
5. **Datos solo locales:** la configuración y los registros van en `%LOCALAPPDATA%\XhanniHaze\`. El registro de depuración viene apagado por defecto.
6. **Liviana:** nada pesado en el hook del mouse ni en el hilo de la interfaz. Si la app está oculta, no debe gastar CPU.
