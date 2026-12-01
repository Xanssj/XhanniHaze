# Cambios

## 1.1.0 — temporada navideña

- Decoración de temporada automática y sobria: luces cálidas (dorado `#E8B04B` y menta `#8FE3C3` en Navidad del 28 de noviembre al 30 de diciembre; dorado y champagne `#FFF6DF` en Año Nuevo del 31 de diciembre al 2 de enero) en la barra superior Liquid Glass, y nieve suave detrás de los iconos mientras el panel está abierto.
- Opción **«Decoración navideña»** en el menú de la bandeja (y en Ajustes) para activarla o apagarla en un clic (`seasonalDecor`). Se desactiva sola el 3 de enero.
- Accesibilidad y rendimiento: sin nieve y con luces fijas cuando Windows desactiva las animaciones, sin decoración en Alto Contraste, sin invalidar la caché del panel y con 0 % de CPU cuando la app está oculta.

## 1.0.0 — primera versión pública

- Burbuja en el borde superior y panel con los iconos del escritorio, con nombre y sin flecha de acceso directo.
- Buscador: el logo de Xhanni Studios se convierte en lupa; filtra sin importar mayúsculas ni tildes.
- Diseño claro y oscuro según Windows, con material translúcido y animaciones suaves que respetan los ajustes de accesibilidad.
- Ventana de Ajustes estilo Apple, aviso de primera vez y comprobación opcional de versiones nuevas.
- Ocultar y mostrar los iconos del escritorio con un clic, y cerrar el panel arrastrándolo hacia la barra superior.
- Inicio con Windows sin permisos de administrador (registro de usuario o Programador de tareas).
- Seguridad: los archivos `.bat`, `.cmd` y `.ps1` se abren sin pasar la ruta por `cmd /c`.
- La configuración se recarga en caliente al guardar `config.json`.
- Licencia GNU GPLv3.
