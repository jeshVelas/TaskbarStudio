# Iteración 2.3C · Panel de conexiones

El botón **Conexiones** abre un panel de Wi-Fi y Ethernet en el dock flotante y en la AppBar vertical. Desde 2.3C.2, al mostrarse el dock comienza una observación básica del enlace. Abrir el panel habilita las consultas de detalles y de redes disponibles. El estado «conectado» describe el enlace del adaptador. La aplicación no hace peticiones a Internet para comprobar su alcance.

## Arquitectura y contratos de Windows

| Componente | Responsabilidad |
|---|---|
| `NetworkAdapters` | Lee `NetworkInterface.GetAllNetworkInterfaces` y `OperationalStatus`. Completa la lectura con el tipo, el indicador de hardware y el estado administrativo de `GetIfTable2` para distinguir Ethernet físico, desconexión y adaptadores deshabilitados que Windows todavía enumera. Escucha cambios de direcciones y de disponibilidad. |
| `WifiService` y `WlanApi` | Abren una sesión Native Wi-Fi, enumeran las interfaces y consultan la radio y la asociación actual. Cruzan las redes visibles con los nombres de perfil de la misma interfaz. Reciben notificaciones del módulo de configuración automática (ACM). |
| `ConnectionSession` | Serializa las lecturas, las notificaciones y las órdenes en un trabajador asíncrono. Agrupa avisos de cambio y utiliza un temporizador de una sola ejecución por operación pendiente. |
| `ConnectionsPanel` | Muestra Ethernet, el adaptador Wi-Fi seleccionado, la conexión actual y las redes. Conserva la selección mientras siga identificando el mismo destino. Aplica el tema del dock y coloca el panel dentro del área de trabajo del monitor. |

El lector libera la tabla de interfaces con `FreeMibTable`. El servicio Wi-Fi libera los búferes mediante `WlanFreeMemory`, desregistra el callback y cierra el handle mediante `WlanCloseHandle`. Al cerrar el panel se retira su suscripción gráfica, se invalidan sus órdenes pendientes y la sesión vuelve a la consulta básica. Al cerrar el dock terminan el trabajador y las suscripciones de WLAN y NetworkChange. [NetworkInterface](https://learn.microsoft.com/en-us/dotnet/api/system.net.networkinformation.networkinterface) · [NetworkChange](https://learn.microsoft.com/en-us/dotnet/api/system.net.networkinformation.networkchange) · [GetIfTable2](https://learn.microsoft.com/en-us/windows/win32/api/netioapi/nf-netioapi-getiftable2) · [Estructura de cada interfaz](https://learn.microsoft.com/en-us/windows/win32/api/netioapi/ns-netioapi-mib_if_row2)

**Lecturas.** La interfaz WLAN informa de su estado básico. En una asociación autorizada se leen SSID y calidad de señal. La lista se agrupa por los bytes del SSID, tipo BSS, autenticación y cifrado dentro del adaptador. Los nombres ocultos tienen una etiqueta propia. Los nombres con bytes UTF-8 inválidos o caracteres de control se representan en hexadecimal en el panel. Los diagnósticos omiten nombres de red, BSSID y perfiles. [WlanOpenHandle](https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlanopenhandle) · [WlanEnumInterfaces](https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlanenuminterfaces) · [WlanQueryInterface](https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlanqueryinterface) · [WlanGetAvailableNetworkList](https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlangetavailablenetworklist) · [WlanGetProfileList](https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlangetprofilelist)

**Actualización manual.** Actualizar vuelve a consultar los adaptadores y, cuando es posible, solicita un escaneo del adaptador seleccionado. Espera un aviso de éxito o fallo, con un límite de ocho segundos. Los clics cercanos pueden releer la caché. El servicio deja al menos cinco segundos entre escaneos solicitados en la misma sesión. Las notificaciones espontáneas solo actualizan las lecturas. [WlanScan](https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlanscan) · [WlanRegisterNotification](https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlanregisternotification)

**Conexión.** Conectar requiere una selección explícita, un SSID identificable y un perfil guardado compatible para una red de infraestructura. Si ya existe una conexión, **Cambiar de red…** advierte que el cambio interrumpirá el enlace y ofrece cancelar. El trabajador relee la interfaz, la conexión previa, la lista y el perfil antes de enviar una solicitud en modo perfil con el SSID exacto. Cada sesión admite una operación pendiente. El panel muestra «Conectando…» hasta que recibe el resultado y comprueba la asociación del adaptador al SSID y al perfil. Un fallo, la desaparición del adaptador o el vencimiento de 20 segundos liberan el control. El cierre del panel o el vencimiento del plazo pueden ocurrir después de que Windows acepte la orden, y Windows puede terminarla más tarde. [WlanConnect](https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlanconnect) · [Parámetros de conexión](https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/ns-wlanapi-wlan_connection_parameters) · [Avisos de ACM](https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/ne-wlanapi-wlan_notification_acm-r1)

## Ubicación y límites

Windows 11 build 26200 corresponde a la versión 25H2 e incluye las restricciones de ubicación introducidas en 24H2. Windows puede mostrar su propio aviso inicial al abrir por primera vez un escenario que requiere ubicación precisa. El panel usa Native Wi-Fi con los permisos del usuario. [Versiones de Windows 11](https://learn.microsoft.com/en-us/windows/release-health/windows11-release-information) · [Acceso Wi-Fi y ubicación](https://learn.microsoft.com/en-us/windows/win32/nativewifi/wi-fi-access-location-changes)

| Condición | Qué ofrece el panel |
|---|---|
| Ubicación autorizada y servicio WLAN disponible | Nombre y señal cuando Windows los proporciona, redes visibles, actualización manual y conexión con perfil compatible. |
| Windows deniega la lista, la asociación detallada o el escaneo por ubicación | Borra los detalles restringidos. Mantiene Ethernet y los estados básicos que devuelven la enumeración WLAN y la consulta de radio. La sesión suprime las consultas restringidas posteriores hasta que el usuario pulsa Actualizar. |
| Servicio WLAN detenido, radio apagada o interfaz ausente | Informa del estado que Windows permite comprobar. Un dispositivo deshabilitado que desaparece de ambas enumeraciones solo puede describirse como «sin adaptador visible». |
| Sin perfil compatible, sin SSID identificable o sin notificaciones | Conexión deshabilitada. Una directiva también puede denegar una orden previamente habilitada. |

**Privacidad de ubicación** abre `ms-settings:privacy-location` por acción del usuario. **Red e Internet** abre la configuración avanzada. El panel consulta únicamente nombres de perfiles, sin leer XML ni claves. La única escritura sobre la conexión es la solicitud explícita de asociarse con un perfil existente. [URI oficiales de Configuración](https://learn.microsoft.com/en-us/windows/apps/develop/launch/launch-settings)

## Pruebas de la iteración

La solución de 11 proyectos compiló en Release x64 con cero advertencias y cero errores. Pasaron Fase 0 (13 pruebas), Fase 1 (30 grupos) y ApplicationGrouping (15 pruebas).

| Entrada de Phase1.Tests | Cobertura |
|---|---|
| `--connections` · datos Native Wi-Fi | Disposición de estructuras x64, redes duplicadas, perfil guardado compatible o ausente, SSID oculto y nombres no representables. |
| `--connections` · sesión simulada | Wi-Fi presente y ausente, Ethernet conectado y desconectado, lista poblada o vacía, acceso denegado, actualización manual, éxito confirmado, fallo, solicitud duplicada y expiración. También prueba cambios de interfaz o perfil entre selección y envío, aviso ajeno, retirada del adaptador, cierre durante una conexión y liberación de ambos servicios. |
| `--connections` · WinForms | Modo flotante y AppBar con Shell simulada, foco, teclado, tema y perfil, selección explícita y enlace de privacidad con lanzador simulado. Comprueba convivencia con audio, calendario, búsqueda, Configuración y bandeja. |
| `--connections-read-only` | Lectura real en build 26200. Windows enumeró una interfaz WLAN conectada y Ethernet desconectado. Se usaron consultas básicas sin solicitar ubicación, enumerar redes cercanas ni iniciar una conexión o un escaneo. |
| Regresión | Pasaron `--dock-smoke`, `--group-smoke`, `--window-action-live`, `--appbar-mode-smoke`, `--system-access`, `--clock-calendar`, `--windows-settings`, `--tray`, `--audio` y `--resource-smoke`. |

### Muestra histórica de 2.3C, anterior a la corrección

`--measure-connections` ejecutó el dock con seguimiento de ventanas simulado, adaptadores reales y consultas Wi-Fi básicas. Tras calentar el proceso, tomó intervalos de unos dos segundos. Cada cierre esperó a que terminara la sesión. La prueba dejó el control de la recolección de memoria al runtime.

| Estado del panel | Intervalo (ms) | CPU del proceso (ms) | Memoria privada (MiB) | Working set (MiB) | Handles | Hilos | GDI / USER |
|---|---:|---:|---:|---:|---:|---:|---:|
| Cerrado tras calentamiento | 2008 | 0,0 | 17,20 | 67,09 | 482 | 22 | 37 / 37 |
| Abierto en reposo | 2004 | 281,2 | 20,74 | 73,07 | 488 | 23 | 40 / 52 |
| Cerrado tras diez ciclos adicionales | 2010 | 1609,4 | 28,90 | 83,17 | 485 | 22 | 37 / 37 |

Los hilos y objetos GDI y USER volvieron al valor inicial. Quedaron tres handles más y mayor memoria privada y residente. La última muestra registró actividad de CPU considerable después de cerrar. Son mediciones del proceso completo de pruebas con WinForms y .NET. La atribución de esa actividad y la evolución sostenida de los recursos requieren un perfilado más largo.

## Corrección 2.3C.2 · Estado Wi-Fi y navegación

Durante la validación manual se reportaron un símbolo de desconexión con Wi-Fi asociado y un foco difícil de distinguir en AppBar. La tabla sigue el dato en el equipo Windows 11 build 26200.

| Punto observado | Hallazgo y corrección |
|---|---|
| Windows | En build 26200, `WlanEnumInterfaces` devolvió una interfaz con estado nativo `1`. La tabla de interfaces físicas también indicó Wi-Fi conectado. Ethernet figuraba desconectado. La prueba omitió SSID y perfiles. |
| Sesión | La lectura real publicó `Connected`. Si WLAN omite un adaptador físico o devuelve un estado indeterminado, la sesión busca el mismo GUID en `GetIfTable2`. Conserva los estados conocidos de WLAN y las restricciones sobre los detalles. Si ambas fuentes carecen de un estado conocido, publica desconocido. |
| Panel | El selector elegía la primera interfaz enumerada. Ahora da prioridad a una conectada y recuerda por GUID el adaptador que el usuario elige explícitamente. Si desaparece, vuelve a elegir entre los que quedan. La lectura real del panel indicó «Wi-Fi · conectado». |
| Botón del dock | El globo era un texto constante. El dock carecía de una lectura de enlace mientras el panel estaba cerrado. Ahora una única sesión observa WLAN y cambios de adaptador por eventos desde que se muestra el dock. La vista inicial consume también cualquier resultado recibido antes de la suscripción gráfica. |

El globo existente lleva una marca de estado: ✓ para un enlace conectado, × para desconexión observada, – para radio deshabilitada, … para transición y ? para información insuficiente. El texto accesible y la ayuda del botón explican el estado. La selección de una interfaz en el panel afecta a sus controles, mientras el dock resume los enlaces Wi-Fi del equipo. La lectura básica del dock prescinde de la lista de redes y los nombres de perfil. La asociación y el acceso a Internet son comprobaciones distintas. [Estados WLAN de Windows](https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/ne-wlanapi-wlan_interface_state)

**Foco y selección.** El botón personalizado condicionaba su contorno de foco a `Focused && ShowFocusCues` y lo dibujaba sobre el mismo borde de la tesela. Windows puede ocultar esas pistas, incluso si el control tiene foco. El selector de redes dependía del resaltado nativo. Además, reconstruir las filas deshabilitaba transitoriamente el botón Conectar al perder la selección. La corrección dibuja un segundo marco interior, escalado por DPI, en el control enfocado. La fila elegida también tiene contorno, incluso cuando el foco pasa al botón de acción. Se conserva la selección durante las actualizaciones y se difiere el cálculo de los botones hasta restaurarla. El diálogo de cambio de red usa el mismo marco y se abre con Cancelar enfocado. [Control.ShowFocusCues](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.control.showfocuscues)

Las pruebas comparan los píxeles de las cinco marcas, verifican el marco con Tab y flechas, el cambio de interfaz y la conservación del foco tras cambiar los datos de red. Prueban el diálogo de confirmación con una red simulada. El dibujo del contorno se verificó en superficies claras y oscuras a 96, 120, 144 y 192 DPI. Las ventanas WinForms se ejercitaron al DPI del escritorio de prueba.

La prueba de arranque hace terminar la primera lectura antes de suscribir el dock. Otra prueba reordena la lista y cambia la señal con el botón de confirmación enfocado. Ambas verifican lo que ve el usuario después de la actualización.

La fuente física aporta el estado administrativo y el del medio de cada interfaz de hardware 802.11. Una fila que solo figura en esa fuente carece de redes seleccionables. El trabajador siempre valida las operaciones con una lectura nueva de Native Wi-Fi. La denegación de detalles de ubicación se conserva por separado del estado básico. [Campos de MIB_IF_ROW2](https://learn.microsoft.com/en-us/windows/win32/api/netioapi/ns-netioapi-mib_if_row2) · [Consultas WLAN afectadas por ubicación](https://learn.microsoft.com/en-us/windows/win32/nativewifi/wi-fi-access-location-changes)

### Investigación del pico de CPU

Se repitió el ensayo original de diez ciclos con el binario anterior. En la ventana posterior al cierre consumió **671,9 ms de CPU en 2004 ms**, frente a los **1609,4 ms en 2010 ms** del informe anterior. Con el mismo ejecutable y la compilación por niveles desactivada únicamente en el proceso de control, el contador avanzó **0,0 ms en 2006 ms**. El pico varía entre ejecuciones.

En la ejecución instrumentada final, el proceso de pruebas consumió 515,6 ms de CPU en 2004 ms tras diez ciclos. En ese intervalo se compilaron 294 métodos, con 571,2 ms acumulados de tiempo de compilación JIT. Los contadores del lector WLAN, el lector de adaptadores, sus callbacks y los eventos Paint de ambos formularios permanecieron a cero durante la muestra. El test verificó una sola sesión y esperó su finalización al cerrar el dock. El tiempo acumulado de compilación y el tiempo de CPU miden magnitudes distintas. El control experimental identifica la compilación del runtime como contribuyente al pico. El producto conserva la configuración normal de .NET. [Métrica de tiempo de compilación JIT](https://learn.microsoft.com/en-us/dotnet/api/system.runtime.jitinfo.getcompilationtime)

`tests/Measure-Connections.ps1` mide por separado el ejecutable Release real con seguimiento de ventanas y configuración normal. Un observador externo opera exclusivamente sobre el PID que creó, espera a que Actualizar esté disponible y limita sus acciones a abrir y cerrar el panel. Durante cada intervalo lee los contadores del proceso al principio y al final. El script admite `-IdleSeconds 90` para prolongar la última observación.

**Proceso real.** Cada fila recoge una ventana de observación del proceso completo. Las dos últimas observaciones de reposo tuvieron distinta duración.

| Versión y estado | Tiempo (ms) | CPU (ms) | Privada (MiB) | Working set (MiB) | Handles | Hilos | GDI / USER |
|---|---:|---:|---:|---:|---:|---:|---:|
| 2.3C · cerrado tras calentamiento | 2011 | 31,2 | 17,64 | 72,14 | 518 | 24 | 40 / 52 |
| 2.3C · abierto | 2008 | 359,4 | 21,86 | 78,57 | 522 | 25 | 43 / 68 |
| 2.3C · cerrado tras 20 ciclos | 2005 | 0,0 | 40,14 | 100,73 | 524 | 25 | 40 / 53 |
| 2.3C · reposo posterior | 30003 | 78,1 | 37,67 | 98,12 | 512 | 20 | 40 / 50 |
| 2.3C.2 · cerrado tras calentamiento | 2013 | 15,6 | 18,86 | 73,63 | 516 | 24 | 44 / 51 |
| 2.3C.2 · abierto | 2004 | 281,2 | 22,57 | 79,55 | 517 | 24 | 48 / 68 |
| 2.3C.2 · cerrado tras 20 ciclos | 2011 | 296,9 | 41,45 | 103,23 | 538 | 25 | 45 / 53 |
| 2.3C.2 · reposo posterior | 90007 | 125,0 | 40,94 | 102,99 | 512 | 16 | 45 / 49 |

En 2.3C.2 el pico inmediato dio paso a una media de aproximadamente **0,14 % de un núcleo** durante 90 segundos. Al final había menos handles e hilos que en la muestra de calentamiento, un objeto GDI adicional y un working set mayor. Esta observación acota el consumo durante esos ciclos. Para determinar retención a largo plazo harían falta más ciclos y medidas de asignaciones. Los intervalos cortos varían con el calentamiento del proceso.

**Regresión final.** Compilación Release x64 de 11 proyectos con cero advertencias y cero errores. Pasaron Fase 0 (13), Fase 1 (30 grupos), ApplicationGrouping (15), FloatingDock, grupos de ventanas, WindowActions, AppBar, búsqueda, reloj y calendario, Configuración, bandeja, audio simulado y de solo lectura, recursos y cierre. Los cuatro grupos de conectividad pasaron, además de la lectura real y las mediciones. Un ensayo intermedio detectó que el marco de foco invadía los puntos de ventanas agrupadas. El marco reserva ahora esa franja y la prueba de píxeles volvió a pasar. Se ejercitaron ambos modos con ambos temas a 125 % y se probó el dibujo a las cuatro escalas indicadas.

### Repetición con la lectura física por GUID

Se midió el PID de `FloatingDock.exe` desde PowerShell. El observador esperó a que el panel pudiera actualizarse en cada apertura. Durante los intervalos de reposo dejó de consultar la interfaz gráfica.

| Panel | Intervalo (ms) | CPU (ms) | Privada (MiB) | Working set (MiB) | Handles | Hilos | GDI / USER |
|---|---:|---:|---:|---:|---:|---:|---:|
| Cerrado tras calentamiento | 2021 | 234,4 | 21,67 | 76,66 | 522 | 25 | 44 / 52 |
| Abierto | 2012 | 375,0 | 23,20 | 80,05 | 523 | 25 | 48 / 69 |
| Cerrado tras 20 ciclos | 2003 | 125,0 | 41,65 | 102,92 | 537 | 26 | 45 / 54 |
| Reposo posterior | 90016 | 62,5 | 41,10 | 102,75 | 515 | 16 | 45 / 49 |

La última muestra equivale al 0,069 % de un núcleo. El working set quedó 26,09 MiB por encima del calentamiento, con siete handles y nueve hilos menos. Estos contadores describen el proceso completo durante 20 ciclos y 90 segundos de reposo.

El ensayo instrumentado de diez ciclos registró 859,4 ms de CPU en 2005 ms. Durante ese intervalo contó 239 métodos compilados y 899,3 ms acumulados de JIT. Registró cero lecturas de WLAN y de adaptadores, cero callbacks de ambos lectores y cero eventos Paint de los formularios observados. El trabajador finalizó al cerrar el dock. La magnitud del pico histórico de 1609,4 ms varió entre ejecuciones.

Al repetir el mismo ensayo con `DOTNET_TieredCompilation=0` solo en el proceso de control, los diez ciclos dieron paso a 0,0 ms de CPU y de JIT en 2008 ms, con cero métodos compilados durante la muestra. La prueba apoya la atribución de una parte del pico transitorio a la compilación por niveles. El binario distribuible mantiene la configuración habitual de .NET.

En la regresión de accesibilidad, una ejecución en segundo plano recorrió correctamente los botones con Tab y Mayús+Tab, pero Windows informó `Focusable` al consultar el botón fuera del primer plano. Se repitió `--group-smoke` en una ventana normal de prueba. Pasaron sus seis grupos, incluida la aserción original de foco accesible. La prueba comprueba ahora por separado el foco del control, ambos sentidos de navegación y el estado que expone la API de accesibilidad.

La compilación Release x64 de los 11 proyectos terminó con cero advertencias y errores. Pasaron Fase 0 (13), Fase 1 (30 grupos), agrupación (15), dock, grupos, acciones e integración de ventanas, AppBar, búsqueda, reloj y calendario, Configuración, bandeja, audio, recursos y lanzadores. También pasaron las pruebas reales de bandeja y AppBar, las lecturas de audio y Wi-Fi y las mediciones de perfil, bandeja, audio y conexiones. El escritorio de las pruebas WinForms funcionó a 120 DPI (125 %).

| Archivos del árbol local | Función |
|---|---|
| `src/FloatingDock/NetworkAdapters.cs`, `WlanApi.cs`, `WifiService.cs`, `ConnectionSession.cs` | Lecturas de Windows, permisos, selección por GUID y publicación del enlace. |
| `src/FloatingDock/ConnectionsPanel.cs`, `KeyboardIndicator.cs`, `BarAppearance.cs`, `Program.cs`, `DockGroups.cs` | Panel, marca del dock, navegación, orden de controles y ciclo de vida. La marca visual se decide en el dock a partir de `WifiLink`. |
| `src/FloatingDock/AudioPanel.cs`, `DockClock.cs`, `DockTrayIcon.cs`, `WindowsSettings.cs` | Integración local de 2.3C para cerrar el panel al utilizar otra superficie. |
| `tests/Phase1.Tests/ConnectionsSmoke.cs`, `ConnectionPresentationSmoke.cs`, `GroupAccessibilitySmoke.cs`, `BarSmoke.cs`, `DockSmoke.cs`, `Program.cs` | Regresión de estados y presentación, lectura real, accesibilidad y puntos de entrada de pruebas. |
| `tests/Measure-Connections.ps1`, `docs/ITERACION-2.3C.md` | Medición externa e informe de validación. |

## Compilación y validación manual

Desde la raíz del repositorio con el SDK .NET 10 x64 y Windows Desktop Runtime:

```powershell
dotnet build TaskbarStudio.slnx -c Release -p:PlatformTarget=x64
.\src\FloatingDock\bin\Release\net10.0-windows\FloatingDock.exe
```

En el equipo de desarrollo, el SDK utilizado es portátil. Para compilar con él y ejecutar la aplicación desde la misma sesión:

```powershell
$env:DOTNET_ROOT = Join-Path $env:TEMP 'TaskbarStudio-Phase0-SDK10'
& "$env:DOTNET_ROOT\dotnet.exe" build TaskbarStudio.slnx -c Release -p:PlatformTarget=x64
.\src\FloatingDock\bin\Release\net10.0-windows\FloatingDock.exe
```

1. Abre **Conexiones**. Compara Ethernet, el adaptador Wi-Fi y su estado con Windows. Comprueba que abrir y cerrar el panel conserva la conexión.
2. Si Windows restringe la lista, comprueba el mensaje y la disponibilidad de Ethernet. Para revisar el permiso, abre **Privacidad de ubicación**. Vuelve al panel y pulsa **Actualizar** si decides cambiar el permiso.
3. Con acceso autorizado, pulsa **Actualizar**, recorre la lista con las flechas y comprueba la señal y la indicación del perfil guardado. Selecciona una red sin perfil y comprueba que Conectar queda deshabilitado.
4. Si dispones de otra red de prueba con perfil guardado y puedes interrumpir el enlace, selecciona esa red. Cancela primero el diálogo de cambio y verifica el enlace original. Repite la selección y acepta. Observa «Conectando…», espera la confirmación y compara el resultado con Windows. Al terminar, vuelve a la red inicial si corresponde.
5. Repite la navegación con Tab, Mayús+Tab, flechas, Enter y Espacio en modo flotante y en AppBar. Cierra con Escape y comprueba el foco en Conexiones. Revisa la posición en el monitor y los temas Minimal Dark y Minimal Light.
6. Con el panel abierto, prueba audio, calendario, búsqueda, Configuración y bandeja. Comprueba el cierre de la ventana al cambiar de modo, tema o perfil.

### Pruebas manuales aprobadas

El usuario confirmó las diez comprobaciones manuales de la corrección 2.3C.2 y las seis comprobaciones adicionales con Wi-Fi real. En la prueba física seleccionó otra red con perfil guardado, vio la confirmación previa y canceló conservando la conexión original. Después aceptó el cambio, verificó el nuevo estado de conexión y regresó satisfactoriamente a la red original.

Las pruebas automatizadas de cambio de red, errores y permisos usan adaptadores simulados. La comprobación automatizada en Windows consulta el estado del enlace en modo de solo lectura. Las seis comprobaciones físicas corresponden a la sesión manual del usuario.

### Pendientes

- Observar la desconexión física de un adaptador y la actualización del dock con el panel cerrado.
- Verificar la denegación real del permiso de ubicación en Windows. La cobertura confirmada de este caso es simulada.
- Evaluar la memoria durante una ejecución más larga y con más ciclos. La observación documentada de 90 segundos mide el reposo inmediato.
- Ampliar la validación tras suspensión o reanudación y al cambiar de monitor.
