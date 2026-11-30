# Iteración 2.4B · Icono propio de Taskbar Studio

El dock puede mostrar un icono propio en la bandeja nativa de Windows 11. La preferencia está desactivada inicialmente. Desde el dock, pulsa **Ctrl+,**, marca **Mostrar icono de Taskbar Studio en la bandeja del sistema** y elige **Aplicar**. Desmarcarla y aplicar retira el icono. **Cancelar** descarta el cambio.

## Uso y recuperación del dock

Abre el menú contextual de **Taskbar Studio** en la bandeja. Si Windows sitúa el icono entre los ocultos, abre el desbordamiento. Con teclado, **Win+B** lleva el foco a la bandeja. Recorre los iconos con las flechas y usa la tecla de menú contextual o **Mayús+F10** sobre Taskbar Studio. En el menú, usa flechas y Entrar para elegir, o Esc para cerrarlo. La ubicación del icono depende de las preferencias de Windows. [Navegación por la barra de Windows](https://support.microsoft.com/en-us/accessibility/windows/navigate-and-explore-the-windows-taskbar)

| Acción | Efecto |
|---|---|
| Mostrar dock | Muestra y activa la ventana existente. Si hay un diálogo modal abierto, da prioridad a ese diálogo. |
| Ocultar dock | Cierra calendario, búsqueda y menús del dock y oculta su ventana. El proceso sigue atendiendo mensajes. Solo está disponible desde el propio icono, con el dock visible y sin un diálogo modal. |
| Salir de Taskbar Studio | Solicita el cierre normal de la aplicación, también desde el estado oculto. **Cerrar** y **Esc** en el dock conservan su función de salida. |

El estado oculto solo dura la sesión. El siguiente arranque muestra el dock incluso si el anterior terminó oculto. Windows controla la apariencia del menú de bandeja, que utiliza los colores del sistema. Cambiar entre Minimal Dark y Minimal Light conserva el mismo icono.

## Ciclo de vida y persistencia

`Application.Run(DockForm)` mantiene el bucle WinForms y la ventana principal durante toda la sesión. Cambiar de modo modifica la geometría de esa ventana. `DockTrayIcon` administra su propio `NotifyIcon`, menú e imagen y envía las tres acciones al formulario. Se crea una vez al habilitar la preferencia y se libera al deshabilitarla o salir. En la retirada se establece `Visible = false`, se desvincula el menú y se liberan los tres recursos. El ICO integrado incluye tamaños de 16, 20, 24, 32, 40, 48 y 64 píxeles. El componente utiliza el hilo de interfaz existente, sin temporizador ni proceso auxiliar.

La preferencia `showTrayIcon` pertenece al catálogo local `%LOCALAPPDATA%\TaskbarStudio\Profiles\profiles.json`. Es común a todos los perfiles porque controla la recuperación de la aplicación. La ausencia de la propiedad equivale a `false` en un catálogo anterior. Se lee junto con el perfil activo y usa la edición, la escritura atómica y el control de ediciones concurrentes de `ProfileStore`.

## AppBar y recreación de la barra de Windows

Antes de ocultar una AppBar, el dock recuerda el monitor y solicita `ABM_REMOVE`. Si Windows rechaza la retirada, el dock sigue visible y permite reintentar. Al mostrarlo, localiza el monitor por su nombre actual y vuelve a negociar la reserva con el Shell. Si ese monitor desapareció, usa el de la ventana recuperada. Si el registro falla, se aplica la recuperación existente a flotante. Si el Shell conserva una reserva sin confirmar su retirada, la ventana permanece visible para permitir un nuevo intento. Al salir se aplica la misma protección.

Se revisó el código de **WinForms 10.0.15**, la versión del runtime usada en la validación. Cada `NotifyIcon` tiene su propia ventana de mensajes. Al recibir `TaskbarCreated`, WinForms descarta la marca interna de alta y vuelve a enviar el icono si sigue habilitado, con el mismo identificador. Esto evita una segunda suscripción para el icono. El formulario maneja esa señal únicamente para renovar una reserva AppBar activa. Un dock oculto continúa oculto y conserva la intención de restaurar AppBar al mostrarlo. [Implementación de NotifyIcon v10.0.15](https://github.com/dotnet/winforms/blob/v10.0.15/src/System.Windows.Forms/System/Windows/Forms/NotifyIcon.cs) · [Mensaje TaskbarCreated del Shell](https://learn.microsoft.com/en-us/windows/win32/shell/taskbar)

## Validación en Windows 11

La compilación Release x64 de la solución completó los 11 proyectos con cero errores y cero advertencias. Pasaron Fase 0 (13 pruebas), Fase 1 (30 grupos), ApplicationGrouping (15 pruebas) y los smokes de FloatingDock, grupos y foco, WindowActions, AppBar, búsqueda, reloj, calendario, Configuración, recursos y cierre.

| Tipo de prueba | Resultado |
|---|---|
| Lógica, `--tray` | Pasó la lectura de un catálogo antiguo, la preferencia desactivada inicialmente, la persistencia y el rechazo de escrituras desde un borrador obsoleto. Los datos de prueba se guardaron en un directorio temporal. |
| Interfaz WinForms, `--tray` | Pasaron Aplicar y Cancelar, desactivación y liberación, teclado y foco, cambio de tema y perfil, recuperación del mismo HWND, cierre de búsqueda y calendario al ocultar y salida con el diálogo de configuración abierto. |
| AppBar simulada, `--tray` | Pasaron cuatro ciclos de cambio de modo con el mismo icono, retirada rechazada, fallo de registro al recuperar, recreación de una AppBar visible y finalización del bucle WinForms mediante Salir. |
| Integración del Shell, `--tray-shell` | La prueba registró su propio icono y una AppBar real. Comparó el área de trabajo al ocultar, recuperar y salir. Retiró dos veces el registro de ese icono y envió la señal simulada solo a su HWND. El Shell volvió a aceptar operaciones sobre el mismo HWND/ID. Tras Salir se verificaron la retirada del icono, la liberación del menú y el área de trabajo inicial. El adaptador de prueba identifica la ventana y el ID internos de la versión examinada de WinForms dentro del propio proceso de prueba. |

### Medición breve

`--measure-tray` ejecutó un DockForm con seguimiento normal de ventanas y perfiles temporales dentro del proceso de pruebas Release x64. En cada estado abrió y aplicó el diálogo de preferencias, dejó estabilizar 1,5 segundos y tomó una muestra de aproximadamente 3 segundos. La CPU es la diferencia de `Process.TotalProcessorTime`. La memoria es la lectura final del proceso completo.

| Estado, en orden de ejecución | Intervalo | CPU del proceso | Memoria residente | Memoria privada |
|---|---:|---:|---:|---:|
| Desactivado | 3,016 s | 15,6 ms | 68,53 MiB | 17,54 MiB |
| Activado | 3,014 s | 0,0 ms | 74,43 MiB | 20,41 MiB |
| Desactivado de nuevo | 3,013 s | 15,6 ms | 81,91 MiB | 26,71 MiB |

La muestra activa quedó por debajo de la resolución observada del contador de CPU. La memoria también aumentó después de retirar el icono. El orden fijo, el diálogo, el calentamiento de WinForms y el recolector de .NET impiden atribuir esas diferencias al icono o determinar una tendencia a largo plazo.

Para ejecutar la compilación validada desde la raíz del repositorio, con el runtime de escritorio .NET 10 disponible:

```powershell
.\src\FloatingDock\bin\Release\net10.0-windows\FloatingDock.exe
```

## Comprobaciones manuales

El usuario reportó diez comprobaciones manuales satisfactorias de la iteración 2.4B. Quedan pendientes dos escenarios físicos.

1. **Desconexión de un monitor.** En un equipo con dos monitores, oculta la AppBar en el segundo, desconecta ese monitor y comprueba que **Mostrar dock** recupera la ventana en el escritorio disponible.
2. **Reinicio voluntario de Explorer.** En una sesión de ensayo y sin operaciones de archivos en curso, habilita el icono y oculta el dock en AppBar. En el Administrador de tareas selecciona **Explorador de Windows → Reiniciar** y espera a que vuelva la barra nativa. Comprueba que hay un único icono de Taskbar Studio, que el borde está libre y que **Mostrar dock** recupera AppBar. Repite con AppBar visible y verifica que **Salir** devuelve el área de trabajo. La prueba automatizada solo simula la pérdida del icono propio.
