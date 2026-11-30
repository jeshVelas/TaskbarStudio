# Fase 2 · Iteración 2.1 · Inicio y búsqueda

## Investigación en Windows 11

Microsoft incluye `SC_TASKLIST` en el contrato público de `WM_SYSCOMMAND` y describe cómo entregar un comando del sistema al procedimiento de ventana predeterminado. En Windows 11 build 26200 se envió el mensaje a un formulario propio con foco y se despachó su cola. Windows aceptó el mensaje. Durante la observación breve no se confirmó la aparición de Inicio por foco ni por una ventana accesible identificable. La entrega del mensaje por sí sola resulta insuficiente para habilitar este acceso. El menú contextual del dock indica la limitación y el atajo manual. [WM_SYSCOMMAND](https://learn.microsoft.com/en-us/windows/win32/menurc/wm-syscommand) · [Tecla Windows para abrir Inicio](https://support.microsoft.com/en-us/accessibility/windows/use-a-screen-reader-to-explore-and-navigate-the-start-menu-in-windows)

Microsoft documenta `search-ms:` para consultar Windows Search y presentar resultados en el Explorador. El parámetro `query` contiene la consulta y `crumb=location:` delimita la carpeta. En la misma build, al enviar una consulta no vacía con una carpeta temporal, UI Automation detectó una ventana del Explorador con título de resultados y el término de prueba en el campo de búsqueda. La interfaz de automatización del Shell no devolvió una ruta que permitiera confirmar el alcance efectivo. La prueba con consulta vacía tampoco aportó confirmación suficiente. El dock solicita texto y envía la ruta de Documentos como alcance. [Plataforma Windows Search](https://learn.microsoft.com/en-us/windows/win32/search/-search-3x-wds-development-ovr) · [Protocolo search-ms](https://learn.microsoft.com/en-us/windows/win32/search/-search-3x-wds-qryidx-searchms) · [Parámetro crumb](https://learn.microsoft.com/en-us/windows/win32/search/-search-3x-wds-qryidx-crumb)

El usuario puede abrir el panel de búsqueda de la barra original con **Windows + S**. El acceso del dock se llama **Buscar en Documentos** para identificar la experiencia del Explorador. El protocolo genérico `search:` puede delegar en el proveedor de búsqueda predeterminado. Los URI `ms-settings:` abren páginas de configuración. [Atajos de Windows](https://support.microsoft.com/en-us/accessibility/windows/keyboard-shortcuts-in-windows) · [Protocolo search](https://learn.microsoft.com/en-us/windows/win32/shell/search-protocol) · [URI de Configuración](https://learn.microsoft.com/en-us/windows/apps/develop/launch/launch-settings-app)

La antigua clase `SearchPane` correspondía al acceso de búsqueda de Windows 8. Microsoft la declara obsoleta. En las interfaces públicas revisadas no se identificó un contrato de Win32 para que este dock abra directamente el panel de búsqueda de la barra de Windows 11. [SearchPane](https://learn.microsoft.com/en-us/uwp/api/windows.applicationmodel.search.searchpane)

La sesión interactiva, las políticas de ejecución, la asociación del protocolo, la ubicación de Documentos y el estado del índice dependen del equipo. Una actualización puede cambiar la presentación, el foco y la respuesta del Shell. La aceptación de una solicitud por el Shell no acredita que el usuario haya visto resultados. Las clases de ventana y los nombres de procesos usados para observar el ensayo no forman parte del mecanismo del dock. [Ejecución mediante el Shell](https://learn.microsoft.com/en-us/windows/win32/shell/launch)

## Implementación

`DocumentSearch` limita el envío a consultas con texto, codifica por separado consulta y ruta y devuelve un resultado tipado. `WindowsSearchPlatform` resuelve la carpeta conocida Documentos y consulta el estado de `WSearch` con permisos de lectura. La iteración requiere el servicio en ejecución. Si está detenido, ausente o inaccesible, el servicio de la aplicación devuelve un error. Windows puede disponer de otras formas de buscar archivos fuera del índice. La aplicación no inicia el indexador. [Consulta de estado de servicios](https://learn.microsoft.com/en-us/windows/win32/api/winsvc/nf-winsvc-queryservicestatus)

El dock mantiene un único formulario de búsqueda por instancia. La lupa usa los colores del tema, conserva su nombre accesible en modo de solo iconos y permanece separada de los grupos de aplicaciones. El formulario admite Entrar, Espacio en los botones, Tab, Mayús + Tab y Escape. Un error conserva el término para reintentar. Las llamadas al sistema se realizan bajo demanda en segundo plano y los identificadores se liberan al terminar. Cerrar el formulario cancela una solicitud pendiente de envío. Una operación ya entregada pertenece al Shell. El dock no almacena las consultas; el historial del Explorador depende de Windows.

## Comprobación manual breve

1. En PowerShell, desde la raíz del repositorio, con el SDK .NET 10 x64, ejecuta:

   ```powershell
   dotnet build TaskbarStudio.slnx -c Release -p:PlatformTarget=x64
   & .\src\FloatingDock\bin\Release\net10.0-windows\FloatingDock.exe
   ```

2. Usa Tab hasta **Buscar en Documentos**, pulsa Espacio y escribe parte del nombre de un archivo que conozcas en Documentos. Pulsa Entrar. En el Explorador, comprueba el término, el alcance y el archivo esperado. El contenido y el tiempo de aparición dependen de la carpeta y del índice. Cierra esa vista cuando termines.
3. Abre de nuevo el acceso, escribe un término y cancela con Escape. El dock debe seguir abierto. Usa Mayús + Tab para retroceder. Con Narrador, comprueba el nombre de la lupa, la etiqueta del campo y la lectura de los botones.
4. Comprueba el menú contextual del dock. Su entrada de Inicio indica que el acceso directo está indisponible. Pulsa tú mismo la tecla Windows para abrir Inicio, o Windows + S para la búsqueda de la barra original.
5. Si deseas comprobar la presentación vertical, selecciona **Modo de barra → AppBar experimental (borde izquierdo)** en el menú contextual, repite la búsqueda y vuelve a **Modo flotante**. Los perfiles y temas pueden probarse en una carpeta de datos temporal con el smoke de accesos. No es necesario cambiar el perfil personal ni detener servicios para probar los errores.

Para reproducir las pruebas deterministas, ejecuta el binario Release de Phase0.Tests y después Phase1.Tests sin argumentos. Con el mismo binario de Fase 1 ejecuta, en este orden, `--grouping`, `--dock-smoke`, `--group-smoke`, `--appbar-mode-smoke`, `--resource-smoke` y `--system-access`. Los smokes gráficos requieren el escritorio interactivo. Termina con `git diff --check`.

## Evidencia con el Shell real

En Windows 11 build 26200 se inició FloatingDock Release, se activó su botón mediante UI Automation y se envió un término único. En el primer intento la sonda no localizó la vista dentro de su plazo. En la repetición se observó el término en el campo de búsqueda del Explorador y Documentos en el título de la ventana. El dock de prueba terminó normalmente. No se inspeccionaron nombres ni contenidos de los archivos del usuario. La relevancia de resultados, Documentos redirigidos y los anuncios de un lector de pantalla requieren validación manual.

## Validación automatizada final

| Comprobación | Resultado |
|---|---|
| Compilación Release x64 | 11 proyectos, 0 advertencias, 0 errores |
| Fase 0 / Fase 1 / agrupación | 13/13, 30/30 grupos y 15/15 |
| Smoke del dock / grupos / AppBar con Shell simulado | 5/5, 6/6 y 1/1 |
| Recursos y cierre | 6/6 |
| Accesos del sistema | 3/3 grupos. Incluyen codificación y alcance, errores, reintento por teclado, cambio de tema, modo de solo iconos y cancelación al cerrar |
