# Xhanni Haze

**Tus iconos del escritorio en un panel limpio que baja desde el borde superior, sin minimizar nada.** Gratis, liviana y de código abierto (GPLv3) para Windows 10 y 11.

![Demostración de Xhanni Haze](docs/media/demo.gif)

| Modo oscuro | Modo claro |
| :---: | :---: |
| ![Panel en modo oscuro](docs/media/panel-oscuro.png) | ![Panel en modo claro](docs/media/panel-claro.png) |

## Qué hace

- **Barra Liquid Glass arriba:** acerca el cursor al centro del borde superior (o pulsa **`Ctrl+Shift+Espacio`**) para abrir el panel sobre cualquier ventana.
- **Buscador instantáneo:** pasa por el logo de Xhanni Studios (arriba a la izquierda), haz clic en la lupa o empieza a escribir para filtrar sin importar mayúsculas ni tildes; `Enter` abre el primer resultado.
- **Escritorio despejado en un clic:** oculta o vuelve a mostrar los iconos reales del escritorio desde el botón del ojo o desde la bandeja, sin mover ni borrar tus archivos.
- **Cierre rápido:** pulsa `Esc`, haz clic fuera o arrastra el panel hacia la barra superior para guardarlo.
- **Ajustes visuales sin editar archivos:** desde el icono de la bandeja abre **Ajustes…** para cambiar el atajo (por defecto `Ctrl+Shift+Espacio`), el tamaño del panel, el inicio con Windows o los avisos de versiones nuevas.
- **Cero gasto en juegos y pantalla completa:** cuando una app o juego ocupa la pantalla completa, desinstala el hook del ratón y no consume CPU.

## Descargar

Descarga la última versión desde [**Releases**](https://github.com/Xanssj/XhanniHaze/releases/latest) y ejecútala directamente (no requiere instalador ni permisos de administrador):

| Archivo | Para quién es |
| :--- | :--- |
| **`XhanniHaze-1.0.0-win-x64.exe`** *(Recomendado)* | **Versión autocontenida.** Incluye todo lo necesario: descárgala y ábrela sin instalar nada más. |
| **`XhanniHaze-1.0.0-win-x64-ligero.exe`** | **Versión ligera.** Pesa mucho menos, pensada para quien ya tiene instalado el [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0). |

## Windows dice «Windows protegió tu PC»

Xhanni Haze es un proyecto gratuito y de código abierto y no cuenta con un certificado comercial de firma de código, por lo que SmartScreen puede mostrar este aviso la primera vez que abres el `.exe`:

1. Haz clic en **Más información**.
2. Pulsa **Ejecutar de todas formas**.

Si quieres comprobar que el ejecutable descargado es exactamente el que compiló GitHub Actions, descarga también `SHA256SUMS.txt` en la misma carpeta y ejecuta en PowerShell:

```powershell
Get-FileHash .\XhanniHaze-1.0.0-win-x64.exe -Algorithm SHA256
Get-Content .\SHA256SUMS.txt
```

Ambos códigos SHA-256 deben coincidir letra por letra.

## Uso rápido y configuración

- **Abrir / cerrar el panel:** acerca el cursor al centro del borde superior o pulsa **`Ctrl+Shift+Espacio`**. Para cambiar el atajo, haz clic derecho en el icono de Xhanni Haze en la bandeja del sistema → **Ajustes…** → **Atajo para abrir el panel**.
- **Datos locales:** la configuración se guarda en `%LOCALAPPDATA%\XhanniHaze\config.json` (o junto al `.exe` si colocas un `config.json` ahí para modo portátil). Puedes usar [`config.example.json`](config.example.json) como referencia avanzada.
- **Diagnóstico opcional:** el registro está apagado por defecto; define `XHANNIHAZE_DEBUG=1` antes de iniciar si necesitas generar `%LOCALAPPDATA%\XhanniHaze\debug.log`.

## Compilar desde el código fuente

Requiere Windows 10/11 (x64) y el **.NET 8 SDK**:

```powershell
dotnet build XhanniHaze.sln -c Release -warnaserror
dotnet test XhanniHaze.sln -c Release
```

Publicar el ejecutable autocontenido de un solo archivo:

```powershell
dotnet publish src\XhanniHaze\XhanniHaze.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
  -o publish
```

## Contribuir y soporte

- ¿Encontraste un fallo o tienes una idea? Abre un issue usando las plantillas del repositorio.
- ¿Tienes una duda rápida? Pásate por el [Discord oficial de Xhanni Studios](https://discord.gg/QKmUekvX2X).
- Antes de enviar un pull request, verifica `dotnet build -c Release -warnaserror` (0 advertencias) y `dotnet test`. Lee el [Código de Conducta](CODE_OF_CONDUCT.md) y, para reportes de seguridad, sigue [SECURITY.md](SECURITY.md).

## Licencia

Xhanni Haze es software libre publicado bajo la licencia **GNU General Public License v3.0 (GPLv3)**. Consulta [LICENSE](LICENSE) para el texto completo.
