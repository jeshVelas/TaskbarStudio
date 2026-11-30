# Fase 2 · Iteración 2.3 · Accesos a Configuración de Windows

El botón de engranaje **Configuración de Windows** abre un menú de cuatro páginas. Microsoft publica el esquema `ms-settings:` para Configuración y documenta los tres identificadores específicos. En Win32 se puede delegar la apertura de un URI registrado al Shell. FloatingDock lo hace mediante `Process.Start` con `UseShellExecute = true`, sin intérprete de comandos ni argumentos externos. [Esquemas de URI](https://learn.microsoft.com/en-us/windows/apps/develop/launch/launch-default-app) · [Páginas de Configuración](https://learn.microsoft.com/en-us/windows/apps/develop/launch/launch-settings) · [ShellExecuteExW](https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shellexecuteexw)

## Comprobación en Windows 11 build 26200

Se inició FloatingDock Release x64 y se activaron las cuatro entradas de su menú mediante UI Automation. Se leyó el nombre de los elementos de la ruta de navegación de Configuración después de cada apertura. La observación de Bluetooth incluyó la presencia del control Bluetooth en la página. La prueba se limitó a navegar y leer.

| Entrada | URI permitido | Página observada |
|---|---|---|
| Configuración general | `ms-settings:` | Inicio de la aplicación Configuración |
| Sonido | `ms-settings:sound` | Sonido |
| Red e Internet | `ms-settings:network-status` | Red e Internet |
| Bluetooth | `ms-settings:bluetooth` | Bluetooth y dispositivos → Dispositivos |

La edición de Windows, el hardware y las directivas pueden cambiar los controles visibles o restringir el acceso a una página. Un envío aceptado por el Shell acredita la entrega de la solicitud. La confirmación de la página anterior procede de la observación interactiva y se limita al equipo probado. Si una página específica resulta inaccesible, el usuario puede elegir **Configuración general** o pulsar **Windows + I** y navegar por las categorías permitidas. [Visibilidad de páginas por directiva](https://learn.microsoft.com/en-us/windows/configuration/settings/page-visibility) · [Atajos de Windows](https://support.microsoft.com/en-us/accessibility/windows/keyboard-shortcuts-in-windows)

Configuración rápida es la superficie de la barra de tareas que Windows permite abrir manualmente con **Windows + A** o desde el área de red, volumen y batería. En las interfaces públicas consultadas no se identificó un contrato Win32 para abrir directamente ese panel. FloatingDock delega la navegación en la aplicación Configuración. [Configuración rápida en la barra de tareas](https://support.microsoft.com/en-gb/windows/experience/personalization/customize-the-taskbar-in-windows)

## Despacho y cierre

`WindowsSettings` compara el destino completo con cuatro constantes. Rechaza otros esquemas, páginas y parámetros. Admite una sola apertura en curso y ejecuta la llamada al Shell fuera del hilo de interfaz. El cierre del dock cancela el trabajo en cola. Windows gestiona las aperturas ya enviadas. La falta de asociación del protocolo, la denegación por permisos o directivas y otros errores del Shell producen mensajes en el botón y en su descripción accesible.

El menú comparte los colores del tema y usa los colores de selección del sistema para el elemento activo. El dock libera el menú con sus cuatro entradas al cerrar. El acceso funciona bajo demanda, sin temporizadores, sondeo ni procesos auxiliares propios. No se midieron CPU ni memoria.

## Verificación manual

1. Con FloatingDock abierto, usa Tab hasta **Configuración de Windows**. Pulsa Espacio o Entrar. Recorre el menú con las flechas. Escape debe cerrarlo y devolver el foco al botón.
2. Abre las cuatro entradas por turno y comprueba el encabezado o la ruta de la tabla. Para verificar Bluetooth basta con observar la página.
3. Repite la apertura del menú en AppBar experimental y vuelve al modo flotante. Comprueba la posición del menú, el reloj y el acceso a Buscar en Documentos.

El ejecutable Release de Phase1.Tests admite `--windows-settings`. Sus tres grupos de pruebas usan destinos simulados para comprobar la lista permitida, errores, duplicados, reintento, cancelación al cerrar, liberación del menú, navegación y coexistencia con los demás controles. El cambio de perfil y tema de esas pruebas utiliza almacenamiento temporal.
