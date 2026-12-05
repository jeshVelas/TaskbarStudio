# Iteración 2.6B — Rediseño estructural del dock

## Estado

Esta iteración sigue local y sin publicar en `feature/phase-1-foundation`, sobre el commit publicado `8d5f65e39c1bac7fdba7499dcb0ef643baec6454`. No se hizo commit ni push y `main` no se modificó.

El usuario aprobó la estructura general y, tras las correcciones de 2.6B.1–2.6B.9, confirmó 6/6 comprobaciones manuales de 2.6B.9 sin observaciones adicionales. El diseño general del dock, sus indicadores, iconos y comportamiento del foco quedan aprobados manualmente. Esta auditoría no crea commit ni push.

## Comentarios manuales de la versión anterior

| Comprobación | Resultado comunicado |
| --- | --- |
| Minimal Dark | Aprobada |
| Diferenciación entre aplicaciones ancladas y abiertas | Aprobada |
| Indicador de ventana activa | Aprobada |
| Estado de ventana minimizada | Aprobada |
| Agrupación de ventanas | Aprobada |
| Navegación por teclado | Aprobada |
| AppBar sin alterar la barra original de Windows | Aprobada |
| Reloj, audio y conectividad | Aprobada |
| Movimiento, apertura y cierre | Aprobada |
| El rediseño general no era perceptible | Rechazada |
| Iconos desalineados o recortados | Rechazada |
| Minimal Light no presentaba el resultado esperado | Rechazada |

## Causa y reorganización

La presentación anterior usaba un `FlowLayoutPanel` compartido: lanzadores, grupos y controles del sistema competían por el mismo flujo. La lógica de grupos ordenaba los accesos fijados y las ventanas temporales como subsecciones, mientras los controles de sistema se agregaban en ese mismo contenedor. Al cambiar la orientación o el DPI, el ajuste podía envolver elementos de aplicación en una fila adicional y recortarlos.

`DockForm` ahora compone tres zonas independientes en `dock-layout`:

1. **Búsqueda:** Buscar en Documentos y el asa de movimiento.
2. **Aplicaciones:** accesos fijados en el orden del perfil, grupos fijados y ventanas abiertas no ancladas. Las aplicaciones fijadas con ventanas abiertas siguen siendo un único botón de grupo.
3. **Sistema:** separador, conexiones, audio, configuración, cierre y reloj/calendario.

Las fichas de aplicaciones tienen ancho lógico uniforme de 48 px, no muestran títulos largos, y conservan `AccessibleName`, descripciones y nombres en tooltips. El diálogo ya no ofrece la opción obsoleta de rotular cada ficha; el campo `ShowLabels` de los perfiles se conserva para compatibilidad de datos y no se cambia su formato.

En FloatingDock, las zonas se colocan horizontalmente como búsqueda, aplicaciones y sistema. La zona de aplicaciones permanece en una sola fila; si no cabe, se desplaza horizontalmente en vez de envolver iconos a una segunda fila fuera de la altura medida. En AppBar, las zonas se apilan: búsqueda arriba, aplicaciones en el tramo flexible desplazable y sistema/reloj en el extremo inferior. La barra original de Windows no se oculta ni se desplaza.

Los botones conservan los indicadores de ventanas abiertas, activas y minimizadas basados en el seguimiento existente. No se modificó `IBarItem`, la persistencia de perfiles, la prioridad de iconos, las acciones de ventanas ni el seguimiento WinEvent.

## Temas, iconos y estados del sistema

Minimal Light usa la tinta de texto del tema en el arte generado por el catálogo y ahora define fondo, superficie blanca y borde con contraste. Minimal Dark mantiene sus colores. Ambos modos y temas se prueban sin reiniciar el dock.

Audio usa una única sesión Core Audio compartida entre el dock y el panel. El dock se suscribe al mismo callback desde que aparece, actualiza el arte en cambios externos de nivel/silencio/dispositivo y muestra un estado neutro con descripción cuando la lectura no está disponible. Los callbacks se agrupan en una publicación de UI; no hay temporizador de sondeo. Cerrar el panel conserva la observación; cerrar el dock libera la sesión.

Conexiones conserva la sesión notificada existente y actualiza el indicador del dock al recibir cambios WLAN/Ethernet, aunque el panel esté cerrado. El badge inferior muestra el estado Wi‑Fi; un distintivo `E` independiente muestra el estado Ethernet para no presentar Ethernet conectado como Wi‑Fi ni dejar el estado cableado estático. El tooltip aclara que no se comprobó acceso a Internet y que Windows puede restringir detalles de Wi‑Fi por ubicación; una restricción no se convierte en desconexión. No se agregaron sondeos ni se guardan datos de redes.

Se mantienen los recursos gráficos originales y `THIRD_PARTY_NOTICES.md`; no se introdujeron dependencias gráficas.

## Capturas del harness visual

Las capturas fueron generadas desde controles WinForms por `Phase1.Tests --visual <directorio>`. Las revisé antes de preparar esta versión pública: muestran iconos de la interfaz cuyo permiso de redistribución todavía está pendiente. Por precaución, las imágenes se conservan localmente y se excluyen de esta documentación pública. Las pruebas de AppBar usan un Shell simulado y no verifican una reserva real.

## Archivos de esta actualización

- `src/FloatingDock/Program.cs`: contenedores de zonas, geometría por orientación, fila compacta y foco por zonas.
- `src/FloatingDock/DockGroups.cs`: orden de fichas/grupos dentro de la zona de aplicaciones y títulos accesibles sin texto en las fichas.
- `src/FloatingDock/ThemeSettings.cs`: texto informativo de tooltips compactos; mantiene el formato de perfiles.
- `src/FloatingDock/AudioPanel.cs`: observación compartida y arte dinámico de audio.
- `src/FloatingDock/ConnectionsPanel.cs`: estado de enlace, ethernet y descripción accesible dinámica.
- `src/FloatingDock/DockSystemSettings.cs`: integración de configuración con la zona de sistema.
- `src/FloatingDock/VisualCatalog.cs`, `StudioStyle.cs`, `BarAppearance.cs` y `src/Personalization/Themes/minimal-light.json`: arte dinámico, estilo y contraste.
- `tests/Phase1.Tests/Program.cs`, `AudioSmoke.cs`, `BarSmoke.cs`, `ConnectionsSmoke.cs`, `ConnectionPresentationSmoke.cs`, `DockSmoke.cs`, `VisualCatalogTests.cs`, `VisualGroupSmoke.cs`, `SystemAccessSmoke.cs` y `WindowsSettingsSmoke.cs`: escenarios estructurales, estados, teclado y clasificación explícita de limitaciones del escritorio.
- Las capturas del harness permanecen en el árbol local y se excluyen de la publicación porque contienen iconografía pendiente de revisión de distribución.
- `docs/ITERACION-2.6B.md`: este informe.

## Compilación

SDK .NET 10.0.404 disponible en el entorno; se utilizó una salida Release x64 aislada.

Comando:

```powershell
dotnet build TaskbarStudio.slnx -c Release -p:PlatformTarget=x64
```

Resultado de la compilación final del código: **11 proyectos, cero errores y cero advertencias**.

## Regresión

Resultados de ejecuciones con la salida Release reconstruida después de las correcciones de esta reorganización:

| Suite / comando | Resultado | Detalle |
| --- | --- | --- |
| Fase 0 | PASS | 13 pruebas. |
| Fase 1 | PASS | 30 grupos de pruebas; una ejecución previa tuvo un fallo transitorio en el cierre de WindowTracker, la repetición completa pasó. |
| ApplicationGrouping (`--grouping`) | PASS | 15 escenarios de fijados, ventanas, duplicados, foco, minimización, perfiles e iconos. |
| ResourceSmoke (`--resource-smoke`) | PASS | Seis escenarios de eventos, cierre, carga de iconos y acciones pendientes. |
| VisualCatalog / VisualSmoke (`--visual`) | PASS | Arte, transparencias, estados de volumen, contraste, recursos, temas, orientación, foco, cierre y DPI 96/120/144/192 (100/125/150/200 %). El harness generó capturas locales que se excluyen de publicación por la iconografía pendiente. |
| DockSmoke (`--dock-smoke`) | PARCIAL / BLOCKED | Selección del dock, perfiles, iconos y seguimiento de ventanas pasaron. El caso `Surface` quedó bloqueado porque el entorno no ofrece una barra de tareas verificable (`Windows taskbar unavailable`). |
| GroupAccessibility (`--group-smoke`) | BLOCKED | Windows rechazó `SetForegroundWindow` (`False`); el dock no estaba activo y MSAA reportó `Focusable`, no `Focused`. No se forzó el primer plano. Las pruebas de grupos fijados, grupos temporales, perfiles e iconos pasaron. El aislamiento de Surface requiere Shell y queda bloqueado. |
| Audio (`--audio`) | PASS | Tres suites con endpoint simulado: callback, cambios de nivel/silencio/dispositivo, desconocido, reflejo del dock con panel cerrado, temas, perfiles y liberación. No cambió el volumen real. |
| Wi‑Fi/Ethernet (`--connections`) | PARCIAL / BLOCKED | Inventario, badges independientes Wi‑Fi/Ethernet (incluidos desconectado, conectado, deshabilitado e indeterminado), eventos, selección y cierre pasaron en las suites simuladas. El panel/teclado quedó BLOCKED porque el dock no era primer plano. |
| Conexiones reales, solo lectura (`--connections-read-only`) | PASS | Wi‑Fi Connected, Ethernet desconectado; no hizo escrituras, escaneos ni conexión. |
| Integración de ventanas (`--window-integration`) | PASS | Estado activo/minimizado, agrupación y cierre con plataforma simulada. |
| Reloj/calendario (`--clock-calendar`) | PASS | Cuatro suites de hora local, calendario, temas, DPI y filas de reloj AppBar simuladas. |
| Búsqueda (`--system-access`) | PARCIAL / BLOCKED | Lógica y cierre de búsqueda pendiente pasaron; teclado/tema quedó bloqueado por falta de primer plano. |
| Configuración (`--windows-settings`) | PARCIAL / BLOCKED | Allowlist y cancelación/cierre pasaron; menú/teclado quedó bloqueado por falta de primer plano. |
| Bandeja (`--tray`) | PASS | Cuatro suites, incluida transición AppBar simulada y cierre. |
| Transición AppBar (`--appbar-mode-smoke`) | BLOCKED | El harness requiere consultar el área de trabajo del Shell real; `DesktopProbe` informa que la barra de tareas no está disponible. No certifica una reserva AppBar real. |
| Lanzadores (`--launch-smoke`) y Clock AppBar Live | No ejecutadas | Requieren abrir aplicaciones reales o reservar espacio con el Shell; quedan para una sesión interactiva normal. |

Los casos dependientes de foco o Shell no se marcan como aprobados. La salida de GroupAccessibility diferencia la capacidad de recibir foco (`Focusable`) de poseerlo (`Focused`).

## Rendimiento observado

`--measure-visual` ejecutó tres ciclos en un solo proceso de prueba. Arranque medido desde creación del formulario hasta `Show/Update`, seis cambios de tema por ciclo y cierre. Los números son exploratorios, no una comparación estadística ni una medición del ejecutable autónomo.

| Fase | ms | Privada MiB | Working set MiB | GDI | USER |
| --- | ---: | ---: | ---: | ---: | ---: |
| apertura 1 (fría) | 622.2 | 18.61 | 60.42 | 29 | 37 |
| seis temas 1 | 544.9 | 23.77 | 74.60 | 31 | 40 |
| cierre 1 | 11.6 | 23.67 | 74.82 | 26 | 12 |
| apertura 2 | 32.1 | 23.94 | 75.17 | 31 | 37 |
| seis temas 2 | 432.5 | 26.88 | 79.15 | 31 | 40 |
| cierre 2 | 4.6 | 26.83 | 79.21 | 26 | 12 |
| apertura 3 | 27.6 | 27.09 | 79.48 | 31 | 37 |
| seis temas 3 | 409.9 | 29.68 | 82.18 | 31 | 40 |
| cierre 3 | 3.8 | 29.14 | 82.14 | 26 | 12 |

Selector de grupo simulado: 21.5, 5.0 y 5.7 ms. GDI/USER vuelven a 26/12 tras cada cierre. Estas muestras no registraron CPU ni handles de proceso, no prueban fugas y no son comparables con una ejecución de la base bajo las mismas condiciones. El ensayo de AppBar real/CPU requiere el Shell y no pudo ejecutarse aquí. No se atribuye causalidad ni mejora de rendimiento.

Como contexto histórico de la iteración 2.6B previa a esta reorganización, una medición anterior en el mismo harness registró aperturas de 4845.2, 185.0 y 421.5 ms; cambios de seis temas de 2305.7, 1172.9 y 2452.9 ms; cierre de 46.1, 69.6 y 89.9 ms. Cambiaron el calentamiento y las condiciones del proceso, así que no se comparan directamente con la tabla nueva.

## Limitaciones y comprobación manual pendiente

- Confirmar visualmente que la nueva estructura resuelve los tres rechazos del usuario en FloatingDock real, ambos temas y escalas del sistema 100/125/150/200 %.
- Confirmar en una sesión Windows normal el foco visible y GroupAccessibility; si Windows no activa el dock, conservar BLOCKED.
- Validar la reserva y liberación AppBar real, orientación, reloj e iconos en la parte inferior sin modificar la barra original.
- Confirmar en hardware real que Wi‑Fi, Ethernet y Core Audio actualizan los badges con el panel cerrado al cambiar enlace, dispositivo, volumen y silencio.
- Medir CPU de reposo, handles, alternancia FloatingDock/AppBar real y comparar con `8d5f65e` en condiciones repetibles. La muestra actual no aporta esos datos.

No se comenzó 2.6C, no se implementó Bluetooth ni se cambiaron las funciones de audio/conectividad, Explorer.exe, la barra original, licencias o monetización. No se hizo commit ni push. La validación visual del usuario queda pendiente.

La configuración local `core.autocrlf=true` hace que Git avise que LF se convertirá a CRLF en algunos archivos modificados; sus atributos `text/eol` no están fijados por `.gitattributes`. `git diff --check` no encontró errores. No se modificó la configuración global ni se normalizaron finales de línea.

## Iteración 2.6B.2 — pulido visual y funcional (en revisión)

Las observaciones manuales recibidas después de 2.6B.1 fueron: AppBar vertical con iconos grandes; icono de volumen desaparecido a nivel 0; sin acción primaria de minimizar en AppBar; contorno demasiado prominente en ventanas minimizadas; botón Cerrar mezclado con Sistema; búsqueda limitada a Documentos; y ausencia de botón Inicio.

### Cambios aplicados

- AppBar usa iconos de 18 unidades lógicas (`StudioStyle.AppBarIconSize`), escalados por DPI; se mantienen las dimensiones de botones y el reloj.
- El indicador de volumen conserva el cuerpo visible del altavoz a volumen 0 y lo diferencia de mute; los estados desconocido y sin dispositivo tienen marcas neutras distintas. La suscripción del dock continúa basada en los eventos de `AudioSession` / Core Audio compartidos, sin sondeo periódico.
- En AppBar, un clic en una ventana única activa la minimiza; un clic posterior en la minimizada ejecuta la ruta existente de activación/restauración. Los grupos con más de una ventana siguen abriendo el selector; las acciones por ventana continúan pasando por la validación existente de identidad de la instancia.
- Las ventanas completamente minimizadas ya no dibujan el contorno de superficie; conservan los indicadores discretos de abierta/minimizada. El foco de teclado sigue usando `KeyboardIndicator`.
- Se quitó Cerrar de la jerarquía visual y de la zona Sistema. Cerrar sigue disponible en el menú contextual/opciones y Escape cierra el dock por una ruta de teclado explícita.
- La búsqueda cambió de `search-ms:` con `crumb=location:<Documentos>` a `search:query=<texto>&`, protocolo documentado que usa Windows Search sin limitar la consulta a la carpeta Documentos. El alcance real es el índice de Windows Search y lo que el proveedor/controlador del protocolo resuelva; no equivale al panel moderno de búsqueda de Inicio ni incluye necesariamente archivos no indexados o búsqueda web. Fuentes oficiales revisadas: [protocolo search de Windows](https://learn.microsoft.com/en-us/windows/win32/shell/search-protocol) y [protocolo search-ms](https://learn.microsoft.com/en-us/windows/win32/search/-search-3x-wds-qryidx-searchms), 4 de diciembre de 2026.
- Inicio permanece sin botón en el dock. No se encontró una API pública de Shell que garantice mostrar el menú Inicio desde otra ventana. `SendInput` puede sintetizar teclas, pero está sujeto a foco/UIPI y no garantiza el comportamiento para todas las aplicaciones; no se usa. La alternativa fiable para el usuario es la tecla Windows física. Fuentes: [SendInput (Microsoft Learn)](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput).

### Verificación de 2.6B.2

- Release x64 con .NET SDK portátil 10.0.404: pasó después de las primeras modificaciones; 11 proyectos, cero errores y cero advertencias. Se repetirá tras ajustar la prueba de píxeles del indicador.
- La primera ejecución de `--visual` tras ese build encontró una aserción de prueba demasiado específica: exigía tinta en el píxel fijo (12,16), que no representa todas las formas del glifo. No se considera defecto de renderizado confirmado; la prueba se está sustituyendo por una comprobación de tinta no transparente en cualquier píxel.
- Suite completa Fase 1 iniciada; se interrumpió al observar el error que causaba el control de cierre invisible como `ActiveControl`. La ruta se corrigió eliminando el control huérfano y usando Escape en `ProcessCmdKey`; esta ejecución inicial no valida el código corregido.
- Las demás suites de 2.6B.2 aún no se han repetido con el build final. El informe final distinguirá PASS, FAIL y BLOCKED por suite.
- Pruebas físicas pendientes: teclas multimedia/controles físicos a volumen 0, cambio real de dispositivo, restauración/minimización con ventanas reales, AppBar del Shell y comportamiento de Inicio/búsqueda en una sesión Windows interactiva.
- Mediciones exploratorias anteriores de 2.6B.1 quedan como referencia histórica; no representan esta revisión. No se atribuyen diferencias de rendimiento a 2.6B.2 hasta medirlo.

### Archivos tocados específicamente por 2.6B.2

- `src/FloatingDock/StudioStyle.cs`, `Program.cs`, `DockGroups.cs`, `BarAppearance.cs`, `VisualCatalog.cs`, `AudioPanel.cs`, `DocumentSearch.cs`, `DocumentSearchForm.cs`.
- `tests/Phase1.Tests/VisualCatalogTests.cs`, `VisualGroupSmoke.cs`, `SystemAccessSmoke.cs`, `DockSmoke.cs`, `BarSmoke.cs`, `WindowsSettingsSmoke.cs`, `Program.cs`.

No se modificaron los iconos originales ni `THIRD_PARTY_NOTICES.md`; no hubo commit ni push.

## Cierre técnico de 2.6B.2 (4 de diciembre de 2026)

Esta sección sustituye los estados «pendiente» anteriores para las tareas ejecutadas en la revisión final. No implica aprobación visual manual de 2.6B.2.

### Compilación y pruebas desde el último build

SDK .NET 10.0.404 portátil; salida aislada localmente. `TaskbarStudio.slnx`, Release x64: **11 proyectos, 0 errores, 0 advertencias**.

| Suite real | Resultado | Resultado registrado |
| --- | --- | --- |
| Fase 0 | PASS | 13 pruebas. |
| Fase 1 | PASS | 30 grupos. Incluye disposición, DPI 96/120/144/192/288, acciones de ventana y ciclo de vida. |
| ApplicationGrouping (`--grouping`) | PASS | 15 casos. |
| DockSmoke (`--dock-smoke`) | PARCIAL | Selección, perfiles, iconos, seguimiento de ventanas y cierre por Escape pasan; `Surface` BLOCKED: no hay barra de tareas comprobable en el escritorio. |
| GroupAccessibility / `--group-smoke` | BLOCKED + PASS parcial | `Focused` bloqueado: `SetForegroundWindow=False`, MSAA `Focusable`, control sin foco de teclado. Las suites de grupos fijados (incluye minimizar/restaurar por clic en AppBar simulado), temporales, perfiles e iconos pasan. Surface también BLOCKED por Shell no disponible. |
| VisualCatalog / VisualSmoke (`--visual`) | PASS | Dos pruebas: glifos/alpha/fallbacks y layout en ambos temas, FloatingDock y AppBar simulado, foco, cierre y DPI 96/120/144/192 (100/125/150/200 %). Verificó iconos AppBar de 18 unidades lógicas como máximo y ausencia de Cerrar en Sistema. |
| Recursos (`--resource-smoke`) | PASS | Seis pruebas de eventos, cancelación, carga de iconos y cierre. |
| Audio (`--audio`) | PASS | Tres suites simuladas; callbacks, volumen 0, mute, cambios de dispositivo, panel abierto/cerrado y liberación. No cambió el volumen real. |
| Audio real de solo lectura (`--audio-read-only`) | PASS | Dispositivo Realtek disponible, 36 %, no silenciado en el instante consultado. No valida la actualización física en vivo. |
| Búsqueda (`--system-access`) | PASS + BLOCKED | URI global, encoding, servicio y errores pasan; surface/teclado bloqueados por falta de primer plano. Cancelar una solicitud pendiente pasa. |
| Reloj/calendario (`--clock-calendar`) | PASS | Cuatro pruebas, incluidas filas AppBar simuladas, temas, formatos regionales y DPI. |
| Configuración (`--windows-settings`) | PASS + BLOCKED | Allowlist, errores y cierre pasan; menú/teclado bloqueados por falta de primer plano. |
| Wi-Fi/Ethernet (`--connections`) | PASS + BLOCKED | Inventario, enlace, cambios y adapters pasan en pruebas simuladas; surface/teclado bloqueados por falta de primer plano. |
| Conectividad real de solo lectura (`--connections-read-only`) | PASS | Wi-Fi conectado y Ethernet desconectado; no se cambió la red. |
| Bandeja (`--tray`) | PASS | Cuatro pruebas, incluida salida y transiciones AppBar simuladas. |
| Ventanas (`--window-integration`) | PASS | Estado, acciones y cierre mediante plataforma simulada. |
| AppBar real (`--appbar-mode-smoke`, `--clock-appbar-live`) | BLOCKED | El escritorio indica `Windows taskbar unavailable`; no se verificó reserva Shell real ni reloj en una AppBar real. `--tray-shell` llegó a su precondición de reserva viva y no pudo completarla por el mismo entorno. |
| Lanzadores reales (`--launch-smoke`) | FAIL / no concluyente | Notepad fue observado (PID de prueba, 164 ms); Calculadora y Explorador no se confirmaron. No se determina si faltan aplicaciones/ventanas en esta imagen de Windows o si hay un defecto de lanzamiento. La prueba se interrumpió y no se terminaron procesos externos. |

La primera pasada de `--visual` falló solo por una aserción de prueba que consultaba un píxel transparente fijo; la comprobación se cambió a presencia de tinta en cualquier píxel y el `--visual` final pasó. La primera pasada de Fase 1 también reveló que un botón de cierre ya separado del layout quedaba como destino de `ActiveControl`; se eliminó el botón huérfano, Escape se maneja explícitamente y la ejecución completa posterior de Fase 1 pasó. No se debilitó ninguna aserción funcional de ventanas o accesibilidad.

### Medición exploratoria 2.6B.2

`--measure-visual`, tres ciclos en el mismo proceso; tiempo desde creación del formulario hasta Show/Update, cambios de seis temas, y cierre. No es una comparación controlada con `8d5f65e`.

| Fase | ms | Privada MiB | Working set MiB | GDI | USER |
| --- | ---: | ---: | ---: | ---: | ---: |
| apertura 1 (fría) | 715.9 | 18.42 | 59.01 | 26 | 29 |
| seis temas 1 | 889.6 | 23.79 | 74.93 | 31 | 39 |
| cierre 1 | 19.7 | 23.61 | 75.10 | 26 | 12 |
| apertura 2 | 60.4 | 23.96 | 75.44 | 31 | 30 |
| seis temas 2 | 814.8 | 26.81 | 79.45 | 31 | 39 |
| cierre 2 | 10.9 | 26.68 | 79.39 | 26 | 12 |
| apertura 3 | 53.7 | 27.53 | 79.95 | 31 | 30 |
| seis temas 3 | 1309.9 | 29.34 | 83.86 | 31 | 39 |
| cierre 3 | 9.3 | 29.25 | 83.80 | 26 | 12 |

Selector de grupo en tres aperturas: 28.3, 17.0 y 13.0 ms. GDI/USER volvieron a 26/12 tras el cierre. El harness no toma muestras de CPU ni handles; la memoria retenida entre ciclos no prueba una fuga. Los cambios reales de volumen/red, alternancia con Shell y liberación de recursos en AppBar real requieren validación manual.

### Estado manual pendiente

1. Comparar ambos temas en FloatingDock y AppBar real: tamaño reducido, recorte, alineación, reloj y foco; DPI 100/125/150/200 %.
2. Con el panel de audio abierto y cerrado, probar volumen 0 con teclas multimedia y controles físicos, mute/unmute y cambio/desconexión del dispositivo.
3. En AppBar real, minimizar una ventana activa desde el dock, restaurarla, y probar el menú contextual de una ventana dentro de un grupo.
4. Confirmar la diferencia activa / abierta no activa / minimizada en ambos temas, incluyendo un grupo mixto.
5. Confirmar que Sistema contiene Wi-Fi, audio, configuración y reloj, y que Cerrar solo aparece en opciones; Escape sigue cerrando.
6. Probar la consulta `search:` en una instalación de Windows con protocolo y Windows Search disponibles; confirmar alcance del índice y accesos web frente al panel nativo de Inicio.
7. Inicio sigue sin botón. La tecla Windows física es la alternativa. No se implementó síntesis de entrada ni se modificó Explorer.
8. Repetir lanzadores reales en escritorio interactivo y comprobar los estados de Wi-Fi/audio ante hardware real.
9. Minimal Light había sido rechazado en la revisión manual de 2.6B.1; las pruebas automatizadas confirman contraste/layout y estado minimizado, pero no sustituyen la nueva aceptación visual del usuario.

Los iconos originales (16 SVG, 16 PNG y 16 ICO) y `THIRD_PARTY_NOTICES.md` permanecen intactos. Sin commit ni push; rama `feature/phase-1-foundation`, HEAD publicado `8d5f65e39c1bac7fdba7499dcb0ef643baec6454`.

## Iteración 2.6B.3 — dock compacto, volumen y fecha (4 de diciembre de 2026)

Esta actualización responde a las capturas del usuario: el icono de volumen parecía una línea, la fecha no se veía en FloatingDock horizontal y las fichas conservaban demasiado fondo y margen. La estructura de tres zonas de 2.6B.1 se mantiene.

### Cambios aplicados

- Las fichas de aplicaciones usan superficie igual al fondo del dock, sin borde persistente. Hover y pressed mantienen una superficie discreta; el estado activo conserva sus marcas, minimizada conserva el indicador de ventana y el foco por teclado conserva su contorno accesible. Se redujo el ancho lógico de ficha a 44, el arte compacto a 24, el padding a 2 y el hueco entre controles a 4 unidades lógicas. AppBar conserva un máximo de 18 unidades lógicas para sus iconos. El tamaño clicable y su foco se mantienen separados del tamaño visual del arte.
- El reloj horizontal ahora dibuja hora y fecha local en dos líneas; mantiene nombre y descripción accesibles completos, el acceso al calendario y el formato regional. AppBar conserva las dos líneas. La pintura mide DPI y trunca con ellipsis dentro del ancho existente, sin aumentar la ventana.
- Se integran localmente cinco fotogramas estáticos del paquete de volumen: mute confirmado, nivel 10, 50, 80 y 100 %. Los niveles intermedios seleccionan el fotograma más cercano (por ejemplo, 63 % usa 50 %). El nivel 0 sin mute, estado desconocido y dispositivo ausente conservan el altavoz neutro con marcas distintas: 0, ? y guion. No se interpreta nivel 0 como mute. Se usa la sesión Core Audio compartida y sus notificaciones; no se añadió polling.

La causa del icono estrecho era el render de reserva existente: si mute/dispositivo eran desconocidos o el endpoint faltaba, se recortaba el icono integrado al cono y luego se comprimía a menos de todo el ancho del botón. El panel podía mostrar un valor conocido sin que eso demostrara que el render del dock ya había recibido ese estado. Los cinco recursos por nivel ahora se seleccionan desde el mismo estado compartido de `AudioSession`; la prueba de audio verifica callbacks con el panel abierto y cerrado. La suite no puede sustituir la validación física de teclas multimedia.

La causa de la fecha ausente en horizontal era que el control del reloj se dejaba con `Text` vacío y solo tenía un pintado de dos filas en AppBar. `DrawFloatingClock` ahora pinta explícitamente ambas filas en FloatingDock. La causa de los recuadros permanentes era el uso de la superficie/borde del tema en las fichas normales; las fichas ahora usan el fondo del dock y dejan hover, estado de ventana y foco como señales puntuales.

La primera prueba visual también detectó que los recursos estaban embebidos bajo un nombre de manifiesto distinto al solicitado; se corrigió el prefijo. Otra pasada confirmó que la comprobación de proporciones era más estricta que el propio arte de wireframe a 24 px; se ajustó el umbral al tamaño realmente visible, conservando la prueba de recorte y presencia.

### Inventario local de recursos nuevos

| Carpeta exacta | Total | SVG | PNG | ICO | Observación |
| --- | ---: | ---: | ---: | ---: | --- |
| `Iconos_Wireframe_C2DCF9_PNG_ICO_SVG/Paquete_1_Barra_de_Tareas_16` | 48 | 16 | 16 | 16 | No integrado en esta revisión. |
| `Iconos_Wireframe_C2DCF9_PNG_ICO_SVG/Paquete_2_Aplicaciones_Diarias_32` | 96 | 32 | 32 | 32 | No integrado; contiene marcas reconocibles de software y servicios de terceros. |
| `Secuencia_Volumen_Wireframe_C2DCF9` | 39 | 13 | 13 | 13 | Se usan solo cinco PNG de estado para la salida del dock. |

Los 61 PNG inspeccionados son RGBA de 256×256. Los SVG inspeccionados usan trazo `#C2DCF9`; no hay variantes claro/oscuro. Los ICO contienen siete entradas de tamaño (16, 24, 32, 48, 64, 128 y 256 px). No se encontraron hashes SHA-256 duplicados entre los recursos nuevos ni archivos ejecutables; no se encontraron otros formatos dentro de estos tres paquetes. Las imágenes originales y los paquetes recibidos no se modificaron. Los paquetes nuevos no incluyen avisos de procedencia/licencia propios: sus derechos de distribución aún no se han verificado. Por ello, los recursos nuevos quedan sin publicar y los iconos de marcas de terceros no se usan en la interfaz. El uso local de cinco imágenes de volumen en este build no equivale a aprobación de redistribución.

### Verificación 2.6B.3

| Prueba | Resultado actual | Detalle |
| --- | --- | --- |
| Release x64, `TaskbarStudio.slnx` | PASS | SDK portátil .NET 10.0.404; 11 proyectos, 0 errores, 0 advertencias en el último build exitoso. |
| `--visual <directorio>` | PASS | Arte/fallback/transparencia/estados de volumen; ambas paletas, FloatingDock y layout AppBar simulado, grupos, foco, liberación y DPI 96/120/144/192. Capturas del harness en `directorio temporal local aislado`; AppBar real no se ejercitó. |
| `--audio` | PASS | Tres escenarios simulados: callbacks, nivel/mute, endpoint ausente/cambio, panel abierto/cerrado, tema, perfil y cierre. Sin cambiar el volumen físico. |
| `--dock-smoke` | PASS parcial + BLOCKED | Selección, perfil, iconos y seguimiento de ventanas pasan. `Surface` queda BLOCKED: `Windows taskbar unavailable`. Código de salida 2 para la suite completa. |
| `--group-smoke` | PASS parcial + BLOCKED | Grupos fijados/temporales, perfiles e iconos pasan; foco accesible BLOCKED, `SetForegroundWindow=False`, MSAA `Focusable`, el dock no activo. Código de salida 2. |
| `--clock-calendar` | PASS | Cuatro escenarios: límites/minutos, cambio regional/calendario, dos filas AppBar en ambos temas y DPI, fecha/hora reales locales con las dos líneas dibujadas y descripción accesible. |
| Fase 0 | PASS | 13 pruebas con el build Release final. |
| Fase 1 | PASS | 30 grupos con el build Release final. |
| ApplicationGrouping (`--grouping`) | PASS | 15 escenarios con el build Release final. |
| ResourceSmoke (`--resource-smoke`) | PASS | 6 escenarios con el build Release final. |
| Búsqueda (`--system-access`) | PASS parcial + BLOCKED | Protocolo global, codificación, errores y cancelación pasan; surface/teclado BLOCKED por activación de primer plano denegada. Código 2. |
| Configuración (`--windows-settings`) | PASS parcial + BLOCKED | Allowlist, errores/reintentos y cierre pasan; teclado/surface BLOCKED por activación de primer plano denegada. Código 2. |
| Wi-Fi/Ethernet (`--connections`) | PASS parcial + BLOCKED | Inventario, badges, eventos, selección/revalidación y cierre pasan; superficie de teclado BLOCKED por activación de primer plano denegada. Código 2. |
| Bandeja (`--tray`) | PASS | Cuatro escenarios, incluidas opciones, preferencias, AppBar simulada y salida. |
| Integración de ventanas (`--window-integration`) | PASS | Estado, identidad, acciones y cierre del seguimiento. |
| `--dock-smoke` | PASS parcial + BLOCKED | Selección, perfiles, iconos e integración de ventanas pasan; layout/teclado/arrastre requiere el Shell y queda BLOCKED (`Windows taskbar unavailable`). Código 2. |
| `--group-smoke` | PASS parcial + BLOCKED | Grupos, perfiles e iconos pasan; foco accesible BLOCKED: `SetForegroundWindow=False`, dock no activo, control sin foco de teclado, MSAA `Focusable`. `Floating surface` también BLOCKED por falta de barra de tareas. Código 2. |
| `--clock-appbar-live` | BLOCKED | No hay barra de tareas del Shell verificable (`Windows taskbar unavailable`). Código 2; el AppBar simulado de `--visual`/`--clock-calendar` sí pasó. |
| AppBar real, interacción real de tecla multimedia/controles físicos, conmutación física de audio | BLOCKED / validación manual | El escritorio de prueba no ofrece Shell/AppBar funcional. La suite Core Audio usa endpoints simulados; no se altera volumen ni red reales. |

La corrección visual del reloj cambió una aserción de prueba que suponía una fecha abreviada dentro de la descripción de Narrador. El formato visible respeta la cultura; la prueba ahora compara la fecha completa producida por la misma fuente regional.

Las capturas nuevas del harness WinForms se conservan localmente y se excluyen de esta publicación por la iconografía pendiente. La reserva AppBar se simuló.

Las capturas del harness se conservan localmente y quedan excluidas por la revisión pendiente de los iconos que muestran.

### Rendimiento y estado de revisión

`--measure-visual`, tres ciclos en un mismo proceso Release x64 del harness. Apertura mide creación/Show/Update de un DockForm aislado; cambio de tema hace seis selecciones; cierre mide `Close`/`DoEvents`; `idle` muestrea CPU por un segundo mientras se bombea UI. La CPU es del proceso completo de pruebas, no del dock como proceso aislado. Los ciclos no son comparables con la base `8d5f65e` bajo las mismas condiciones.

| Fase | ms | CPU % | Privada MiB | Working set MiB | Handles | GDI | USER |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| apertura 1 | 5884.1 | — | 18.79 | 59.64 | 352 | 26 | 29 |
| reposo 1 s | 1000 | 4.594 | 19.50 | 64.36 | 411 | 26 | 32 |
| seis cambios de tema 1 | 1525.2 | — | 24.47 | 76.55 | 454 | 31 | 39 |
| cierre 1 | 35.1 | — | 24.28 | 76.70 | 449 | 26 | 12 |
| apertura 2 | 156.4 | — | 24.55 | 77.05 | 451 | 31 | 30 |
| reposo ciclo 2 | 1000 | 6.184 | 24.73 | 78.32 | 465 | 31 | 33 |
| seis cambios de tema 2 | 1233.0 | — | 27.00 | 81.22 | 469 | 31 | 39 |
| cierre 2 | 13.7 | — | 26.87 | 81.20 | 463 | 26 | 12 |
| apertura 3 | 272.7 | — | 27.14 | 81.55 | 465 | 31 | 30 |
| reposo ciclo 3 | 1000 | 6.228 | 29.41 | 84.68 | 479 | 31 | 33 |
| seis cambios de tema 3 | 1204.7 | — | 31.68 | 87.53 | 479 | 31 | 39 |
| cierre 3 | 38.8 | — | 31.58 | 87.48 | 472 | 26 | 12 |

Selector de grupo de dos ventanas: 95.3, 24.0 y 15.7 ms. Los ciclos muestran CPU, memoria y handles del harness, que también contiene tests/catálogo WinForms; no se atribuyen al dock de producción. CPU inactiva del proceso fue 4.6–6.2 % en estas muestras y no permite inferir una carga del dock por separado. GDI/USER bajaron respectivamente a 26/12 después de cada cierre, pero los handles del proceso no volvieron al valor inicial dentro del mismo proceso; esto no demuestra una fuga. No se midió GPU, dispositivo de audio/red físico, CPU de un proceso FloatingDock autónomo ni AppBar real. No se afirma mejora ni causalidad.

La rama continúa en `feature/phase-1-foundation`, HEAD publicado `8d5f65e39c1bac7fdba7499dcb0ef643baec6454`; no se hizo commit ni push. La apariencia, particularmente el tamaño del nuevo pictograma de audio y el reloj horizontal, queda pendiente de confirmación manual del usuario. Los recursos nuevos y sus derechos siguen pendientes de aprobación antes de cualquier publicación.

## Iteración 2.6B.4 — cápsulas e iconografía integrada (4 de diciembre de 2026)

### Alcance visual y diferencias

La referencia suministrada por el usuario motivó una composición de tres cápsulas redondeadas independientes: acceso/búsqueda a la izquierda, aplicaciones al centro y controles del sistema/reloj a la derecha. La versión anterior distribuía estos elementos sobre una superficie continua y mantenía un contorno alrededor de cada botón. Ahora las cápsulas, sus separaciones y sus superficies establecen la jerarquía; los botones de aplicación comparten la superficie de su cápsula y no conservan un borde protagonista. Hover y pressed siguen usando los estados de `StudioStyle`; activo, abierta/minimizada y foco de teclado se comunican con indicadores discretos distintos.

En horizontal el flujo es búsqueda, aplicaciones y sistema, y la fila de aplicaciones no envuelve iconos a una segunda línea. En AppBar vertical se apilan búsqueda y aplicaciones, la zona de aplicaciones ocupa el espacio flexible/desplazable y el sistema/reloj permanece abajo. El ancho de AppBar no se amplía para esconder recortes; los controles y el arte se recalculan según el área interior de la cápsula. En los cambios de tema, DPI o modo, los iconos de grupos se vuelven a generar después de medir y acomodar los controles. La regresión visual detectó y corrigió iconos de grupo que conservaban el bitmap del modo anterior.

Minimal Dark adopta superficies azul marino y tinta clara; Minimal Light conserva la misma composición con superficies claras y tinta oscura. El ajuste de `StudioStyle.Apply` elimina los bordes persistentes, sin retirar los indicadores de foco, actividad, ventanas abiertas o minimizadas. Las capturas WinForms correspondientes permanecen locales y se excluyen de esta publicación por los iconos pendientes; AppBar usa `FakeAppBarPlatform` y no certifica una reserva del Shell.

Las capturas del harness se conservan localmente y quedan excluidas por la revisión pendiente de los iconos que muestran.

### Inventario y uso de los paquetes gráficos

Se inspeccionaron recursivamente los paquetes nuevos: `Iconos_Wireframe_C2DCF9_PNG_ICO_SVG/Paquete_1_Barra_de_Tareas_16` (16 diseños en SVG/PNG/ICO, 48 archivos), `.../Paquete_2_Aplicaciones_Diarias_32` (32 diseños en los tres formatos, 96 archivos) y `Secuencia_Volumen_Wireframe_C2DCF9` (13 estados en los tres formatos, 39 archivos). Total: 183 archivos. El conjunto anterior `taskbar_minimal_icons_svg_png_ico` conserva sus 48 recursos; no se alteraron imágenes originales. Los nuevos PNG observados son transparentes, 256 × 256; los SVG son trazos monocromos C2DCF9; los ICO tienen variantes multirresolución. No se encontraron duplicados binarios exactos en los paquetes revisados. No se encontraron ejecutables en esos directorios.

| Nombre del recurso | Fuente/archivo PNG | Acción representada | Procedencia/licencia | Temas | Uso en esta iteración |
| --- | --- | --- | --- | --- | --- |
| Búsqueda | Paquete 1 `02_busqueda.png` | Windows Search global disponible en esta app | Paquete proporcionado por el usuario; autorización de distribución pendiente | Tinta de tema, Dark y Light | Integrado |
| Explorador | Paquete 1 `05_explorador.png` | Explorador de archivos | Pendiente | Tinta de tema, Dark y Light | Integrado para el lanzador y grupo builtin |
| Ajustes | Paquete 1 `06_ajustes.png` | Configuración de Windows | Pendiente | Tinta de tema, Dark y Light | Integrado |
| Wi-Fi | Paquete 1 `07_wifi.png` | Conexiones | Pendiente; el estado de enlace continúa viniendo del servicio real | Tinta de tema, Dark y Light | Base del indicador dinámico |
| Altavoz | Paquete 1 `09_volumen.png` | Audio | Pendiente; el estado continúa viniendo de Core Audio | Tinta de tema, Dark y Light | Alternativa si faltan los frames de nivel |
| Calendario | Paquete 2 `29_calendario.png` | Acceso existente al calendario | Pendiente | Tinta de tema, Dark y Light | Integrado |
| Calculadora | Paquete 2 `28_calculadora.png` | Calculadora | Pendiente | Tinta de tema, Dark y Light | Integrado como arte builtin |
| Notas | Paquete 2 `31_notas.png` | Bloc de notas | Pendiente | Tinta de tema, Dark y Light | Integrado como arte builtin |
| Volumen 0/10/50/80/100 | Secuencia `01_volumen_mute.png` a `05_volumen_100.png` | Mute confirmado y niveles conocidos | Pendiente | Monocromo recoloreado al tema | Cinco frames integrados; 0 sin mute usa alternativa visible y no se etiqueta como mute |

Las restantes variantes ascendentes/descendentes de la secuencia no representan un estado estable de volumen y no se usan como indicador permanente. Tampoco se integraron decoraciones de Inicio, vista de tareas, widgets, Bluetooth, batería o notificaciones: esas funciones no están disponibles en el dock en esta iteración. El paquete diario incluye iconos de marcas (por ejemplo Office, navegadores y servicios); no se seleccionaron esos diseños. La comprobación visual/técnica no concede derechos de distribución. Los recursos nuevos permanecen locales y sin seguimiento de Git; la autorización/procedencia y las condiciones de distribución de cada paquete deben resolverse antes de publicar o entregar binarios. No se añadió licencia propia ni se modificó `THIRD_PARTY_NOTICES.md`.

Las aplicaciones fijadas y los grupos abiertos comparten `DockIcon`/identidad de launcher y pasan por la precedencia ya existente: icono explícito del perfil, icono del tema, arte builtin y alternativa. Una preferencia explícita del perfil nunca se sobrescribe. La prueba Release comprueba que el icono builtin renderizado de Bloc de notas, Calculadora y Explorador coincide píxel a píxel entre el lanzador fijado y el grupo asociado. Las ventanas abiertas no ancladas conservan su icono/identidad real; no se asigna una app por texto de título ambiguo.

### Pruebas realizadas con el build final

SDK .NET portátil 10.0.404, Release x64, salida aislada en `directorio temporal local aislado`: **11 proyectos, 0 errores, 0 advertencias**. El comando fue:

```powershell
dotnet build TaskbarStudio.slnx -c Release -p:PlatformTarget=x64
```

| Suite/comando | Resultado de esta ejecución | Detalle |
| --- | --- | --- |
| Fase 0 | PASS | 13 pruebas. |
| Fase 1 completa | PASS | 31 grupos; incluye precedencia de iconos, consistencia fijado/abierto, acciones de ventana y transición simulada de modo. |
| `--grouping` | PASS | 15 pruebas de identidad, pin/unpin, grupos, estado minimizado, perfil e icono personalizado. |
| `--visual <directorio>` | PASS | Recursos y dibujo; cápsulas, ambos temas/modos, distribución, foco, bitmap en 96/120/144/192 DPI y liberación. Generó capturas locales que se excluyen de publicación por la iconografía pendiente. AppBar simulada. |
| `--resource-smoke` | PASS | 6 casos de recursos, eventos y cierre. |
| `--audio` | PASS | Tres suites funcionales con Core Audio simulado: volumen, mute, callbacks, endpoint, panel y cierre. No cambió el volumen real. |
| `--clock-calendar` | PASS | 4 suites: cultura es-GT/en-US/en-GB, cambio de día, calendario y dos filas AppBar en ambos temas y anchos/DPI simulados. |
| `--tray` | PASS | 4 casos con bandeja y AppBar simulados. |
| `--connections` | PASS parcial / BLOCKED | Inventario/eventos/estados/transiciones simuladas: 3 PASS. Prueba de teclado y ambos modos: BLOCKED porque la ventana no pudo activarse en primer plano. No se modificó la red real. |
| `--system-access` | PASS parcial / BLOCKED | Búsqueda global/protocolo/cancelación: 2 PASS. Teclado y foco: BLOCKED por primer plano denegado. |
| `--windows-settings` | PASS parcial / BLOCKED | Allowlist/cierre: 2 PASS. Menú/teclado: BLOCKED por activación de primer plano. |
| `--dock-smoke` | PASS parcial / BLOCKED | Selección, perfil, iconos e integración de ventanas: 4 PASS. Superficie/arrastre y verificación del Shell: BLOCKED (`Windows taskbar unavailable`). |
| `--group-smoke` | PASS parcial / BLOCKED | Grupos fijados/temporales, perfil e iconos: 5 PASS. Accesibilidad: BLOCKED; `SetForegroundWindow=False`, el dock no estaba activo, MSAA `Focusable` y el control no tenía foco de teclado. La superficie requiere el Shell y quedó BLOCKED. No se alteraron las aserciones. |
| `--window-integration` | PASS | Estado de ventanas/agrupación y cierre con tracker. |
| `--appbar-mode-smoke` | BLOCKED | El entorno informa `Windows taskbar unavailable`; no verifica reserva real. |
| `--clock-appbar-live` | BLOCKED | Requiere una reserva Shell real ausente en este entorno. |
| `--launch-smoke` | FAIL | Bloc de notas se observó a los 160 ms; la prueba no confirmó presentación de Calculadora ni Explorador y terminó con `Launch presentation unconfirmed: Calculadora, Explorador`. No se cambia la aplicación por una coincidencia de título ni se afirma que estos lanzamientos reales pasaron. |
| `--tray-shell` | BLOCKED con fallo de precondición | El chequeo terminó en `Live AppBar reservation`; esta máquina tampoco ofrece la barra verificable que requieren las otras pruebas Shell. No se considera PASS. |

El harness de la prueba visual es WinForms real con plataforma AppBar simulada; no equivale a un AppBar negociado con Explorer/Shell. El entorno tampoco dejó activar el dock para las pruebas de teclado: las comprobaciones Focused se mantienen bloqueadas, no aprobadas. La ejecución de lanzadores dejó abierto el Bloc de notas iniciado por esa prueba (PID observado por la prueba); no se cerró ningún proceso automáticamente.

### Rendimiento observado y límites

`--measure-visual` ejecutó tres ciclos dentro del proceso `Phase1.Tests.dll`, no el proceso autónomo de FloatingDock. El tiempo de “open” es desde construir/mostrar/actualizar el formulario; “themes” aplica seis cambios; “idle” muestrea CPU del runner durante un segundo. Los valores son exploratorios, con cachés y JIT compartidos, y no se comparan con 2.6B.3 ni con el commit base.

| Fase | Tiempo (ms) | CPU runner en reposo (%) | Privada MiB | Working set MiB | Handles | GDI/USER |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Apertura 1/2/3 | 817.7 / 40.6 / 92.1 | — | 19.51 / 24.93 / 27.55 | 60.40 / 77.78 / 82.16 | 352 / 450 / 463 | 26/29, 31/30, 31/30 |
| Reposo de 1 s 1/2/3 | 1000 cada ciclo | 2.585 / 4.868 / 5.870 | 20.25 / 25.71 / 29.10 | 65.17 / 78.40 / 84.39 | 411 / 464 / 479 | 26/32, 31/33, 31/34 |
| Seis cambios de tema 1/2/3 | 920.2 / 1672.6 / 1723.8 | — | 24.75 / 27.40 / 32.60 | 77.21 / 81.90 / 88.62 | 454 / 468 / 479 | 31/39, 31/39, 31/40 |
| Cierre 1/2/3 | 12.8 / 11.7 / 23.7 | — | 25.27 / 27.30 / 32.50 | 77.46 / 81.88 / 88.59 | 448 / 461 / 472 | 26/12, 26/12, 26/13 |

Selector de grupo: 45.1 / 14.1 / 12.4 ms. El runner retuvo más memoria privada y handles a lo largo de ciclos; no demuestra una fuga del dock. GDI volvió a 26 y USER a 12–13 tras cerrar cada formulario. GPU no se midió. `--measure-audio` pasó después de corregir una expectativa obsoleta: la sesión compartida debe permanecer activa al cerrar el panel y terminar al cerrar el dock. En cinco muestras de 2 s (panel cerrado tibio, abierto, cerrado tras 10 y 20 ciclos y tras GC), CPU de `Phase1.Tests` fue 890.6/1078.1/1406.2/656.2/93.8 ms; privada 21.36/21.15/23.29/26.51/21.79 MiB; working set 69.19/69.90/73.22/77.07/72.85 MiB; handles 445/446/446/446/446; GDI 36/40/36/36/36; USER 39/49/39/39/39. Son medidas del runner con JIT/Core Audio y callbacks, no una medición aislada del dock. `--measure-tray` tampoco aísla el costo del dock y su CPU varió ampliamente (0, 718.8 y 1578.1 ms en intervalos de unos 3 s). `--measure-connections` pasó, pero sus CPU/memoria son del runner de prueba y compilación/JIT, no del FloatingDock autónomo. No hay medición comparable contra `8d5f65e` en las mismas condiciones; no se atribuye causa ni mejora.

### Archivos y estado local

Las capturas WinForms relacionadas se conservan localmente y quedan excluidas temporalmente del contenido público por la iconografía de distribución pendiente.

### Comprobaciones manuales pendientes

1. Abrir la versión Release local con el comando que se indica en la entrega y verificar las cápsulas en FloatingDock, Minimal Dark/Light.
2. Verificar que la superficie no tenga bordes persistentes y que foco/hover/pressed, ventana activa y minimizada sigan siendo reconocibles con teclado y ratón.
3. Confirmar visualmente la nueva iconografía de Bloc de notas, Calculadora y Explorador. Los perfiles con iconos personalizados pueden mostrar intencionalmente otra imagen.
4. En una sesión Windows con Shell disponible, revisar AppBar real, el reloj completo, la reserva/liberación del espacio y que la barra original no se mueva ni oculte.
5. Revisar que los controles reales de volumen y Wi-Fi/Ethernet sigan reflejando eventos cuando sus paneles están cerrados.
6. Resolver procedencia y autorización de distribución de los nuevos paquetes antes de incorporar esos recursos a un commit o distribución pública.

Las pruebas manuales previas 12/12 corresponden a la versión 2.6B.3, no a esta composición 2.6B.4. La nueva distribución no se declara aprobada hasta una nueva revisión del usuario.

## Iteración 2.6B.5 — estado visual único de ventanas (4 de diciembre de 2026)

### Hallazgo y causa confirmada

En la revisión manual de 2.6B.4 se aprobaron 8 de 12 comprobaciones; quedaron fallos de coherencia de iconos/estados. La captura real del Explorador mostró punto blanco y línea inferior al mismo tiempo.

La causa era `BarButton.OnPaint`: las condiciones de activo, ventana abierta y minimizada se dibujaban en bloques independientes. Una ventana activa también satisface “abierta”, por lo que el control dibujaba una línea en una esquina y puntos aparte; las marcas de minimización podían añadirse además. `DockGroups` entregaba cantidades y un booleano de activa, sin reducirlos a un estado visual exclusivo. También trataba como activa una muestra que marcaba simultáneamente activa y minimizada, aunque una ventana minimizada no puede representar foco válido.

### Modelo y corrección

`DockWindowVisualState` representa un único estado de ventana para cada control:

| Estado | Dibujo |
| --- | --- |
| Cerrada | Sin marca |
| Abierta no activa | Un punto discreto |
| Activa | Una línea corta resaltada; no se dibuja el punto de abierta |
| Minimizada | Una línea más corta y tenue; sin contorno permanente |
| Foco de teclado | Marco independiente de `KeyboardIndicator`; no cambia el estado de ventana |

Las marcas de estado ocupan la misma zona centrada en el borde inferior y no cambian el tamaño ni la posición del icono. `StudioStyle` determina los colores de activa, abierta y minimizada para ambos temas; las pruebas comprueban contraste mínimo 3:1. `DockGroups` resuelve grupos con prioridad: ventana activa no minimizada; si no, abierta si existe alguna no minimizada; si todas están minimizadas, minimizada; sin ventanas, cerrada. El número de ventanas ya no genera puntos adicionales. Las acciones y validación de instancias/HWND no cambiaron.

Bloc de notas, Calculadora y Explorador conservan una única identidad de aplicación por ejecutable/AppUserModelId. Para un grupo asociado a un lanzador, `GroupIcon` reutiliza la preferencia configurada y respeta perfil > tema > builtin > alternativa; cargar el icono de ventana no desplaza una selección explícita. Las pruebas completas de Fase 1 y agrupación confirman identidad de icono builtin entre lanzador fijado y grupo asociado, incluidos alias de ejecutable/paquete. Para una ventana sin identidad fiable no se infiere la aplicación por su título: el grupo temporal conserva el icono recuperado de la ventana o una alternativa segura. Esa es la excepción deliberada.

### Capturas

Las capturas principales y las imágenes sintéticas de estado se conservan localmente y se excluyen de esta documentación pública por los iconos pendientes. La AppBar era simulada y los estados sintéticos no representan ventanas reales.

Capturas del harness conservadas localmente; excluidas de la documentación pública porque muestran recursos gráficos con distribución pendiente. La AppBar representada es simulada.


### Cambios y regresión

- `src/FloatingDock/BarAppearance.cs`: enum único, prioridad de estado y un solo dibujo centrado por estado; el foco permanece separado.
- `src/FloatingDock/StudioStyle.cs`: paleta contrastada para las marcas en Dark/Light.
- `src/FloatingDock/DockGroups.cs`: estado válido activo excluye ventanas minimizadas; mezcla de miembros produce un solo estado de grupo.
- `tests/Phase1.Tests/VisualCatalogTests.cs`: precedencia, contraste, estado único/centrado en cuatro DPI, temas y capturas.
- `tests/Phase1.Tests/VisualGroupSmoke.cs`: cerrada, abierta, activa, minimizada, grupo mixto, activa obsoleta en miembro minimizado, perfil y FloatingDock/AppBar simulada.
Las capturas WinForms relacionadas se conservan localmente y quedan excluidas temporalmente del contenido público por la iconografía de distribución pendiente.

Compilación con .NET SDK portátil 10.0.404, Release x64 y salida aislada localmente: **11 proyectos, 0 errores y 0 advertencias**.

| Suite | Resultado |
| --- | --- |
| Fase 0 | PASS, 13 pruebas |
| Fase 1 completa | PASS, 31 grupos; incluye precedencia y correspondencia de iconos builtin |
| ApplicationGrouping (`--grouping`) | PASS, 15 pruebas |
| Visual / catálogo (`--visual`) | PASS; cuatro DPI, dos temas, FloatingDock/AppBar simulada, contraste y estado por control |
| ResourceSmoke (`--resource-smoke`) | PASS, 6 pruebas |
| Integración de ventanas (`--window-integration`) | PASS; actividad, minimización, restauración, agrupación y liberación |
| Grupos (`--group-smoke`) | 4 casos PASS; GroupAccessibility BLOCKED porque Windows rechazó `SetForegroundWindow` (`Focusable`, no `Focused`); superficie bloqueada por `Windows taskbar unavailable` |
| Dock (`--dock-smoke`) | 4 casos PASS; superficie/teclado/arrastre BLOCKED por falta de barra verificable |

Las pruebas de primer plano/Shell no se marcan como PASS. No se cambió el diseño de tres cápsulas, seguimiento de ventanas, persistencia, audio, conectividad ni recursos gráficos. Las imágenes nuevas permanecen sin autorización de distribución verificada como se documentó en 2.6B.4.

### Revisión manual pendiente

El usuario aprobó el diseño general de tres cápsulas, pero notificó 8/12 pruebas aprobadas en 2.6B.4. Esta entrega elimina la superposición reportada y registra la nueva jerarquía; todavía falta que el usuario revise en FloatingDock real, Minimal Dark/Light y AppBar disponible que los iconos de Explorador, Bloc de notas y Calculadora sean consistentes y que cada estado muestre una sola marca. No hay commit ni push. El HEAD y `main` permanecen en sus commits publicados.

## Iteración 2.6B.6 — indicador de foco e iconografía por identidad (4 de diciembre de 2026)

### Hallazgo y corrección del foco

El usuario aprobó 11 de 12 comprobaciones de 2.6B.5; el defecto restante era el marco de selección. La causa confirmada en el código era que `BarButton.OnPaint` dibujaba el marco solo con `Focused`. Windows puede conservar el foco nativo de un botón después de un clic; esa propiedad por sí sola no distingue foco de teclado de foco recibido por ratón ni indica que el dock conserve el primer plano.

Ahora el marco se dibuja solamente cuando coinciden las tres condiciones: el control tiene foco, Windows muestra sus pistas de teclado (`ShowFocusCues`) y la ventana raíz del dock es la ventana de primer plano. El control se invalida en `WM_UPDATEUISTATE`, cambio de foco y activación/desactivación del formulario. Hover sigue siendo un estado de superficie independiente, y la marca de ventana abierta/activa/minimizada no se modifica. No se falsifica el estado activo de una ventana.

### Correspondencia de iconos

| Aplicación | Identidad usada | Recurso | Lanzador y grupo |
| --- | --- | --- | --- |
| Bloc de notas | Ejecutable `notepad.exe` y AppUserModelId de Windows | `31_notas.png` | Se conserva la asociación existente; el grupo reutiliza prioridad perfil > tema > integrado |
| Calculadora | Ejecutable `calc.exe` y AppUserModelId de Windows | `28_calculadora.png` | Se conserva la asociación existente y la misma precedencia |
| Explorador | `explorer.exe` y AppUserModelId reconocido | `05_explorador.png` | Se conserva la asociación existente y la misma precedencia |
| Brave | Identidad de ventana de tipo ejecutable cuyo nombre de archivo es exactamente `brave.exe`; no se consulta el título | `13_brave.png` | El grupo abierto obtiene el recurso integrado. El modelo de perfiles actual solo permite anclar los tres lanzadores indicados; no existe lanzador Brave configurable que unificar. |
| Otras aplicaciones | Identidad original, sin una correspondencia inequívoca en el catálogo | Icono original de ventana o alternativa existente | No se reasigna por parecido ni por título |

La imagen de Brave se integra en el binario de revisión local mediante el recurso del paquete 2. Los controles de prioridad perfil/tema preceden a esta resolución y el icono original queda como alternativa si falta el recurso. Las preferencias de perfiles no se modifican. Los PNG/ICO/SVG adicionales permanecen locales y sin publicar; la procedencia y autorización de distribución de esos paquetes de marcas de terceros continúa pendiente. No se tocó `THIRD_PARTY_NOTICES.md` ni ningún archivo de imagen original.

### Cambios y pruebas de 2.6B.6

- `src/FloatingDock/BarAppearance.cs`: foco visual depende de foco real, pistas de teclado y primer plano; invalida durante cambios de modalidad/activación y desuscribe eventos al cerrar.
- `src/FloatingDock/VisualCatalog.cs`, `IconRenderer.cs`, `BarItem.cs`, `FloatingDock.csproj`: carga de `13_brave.png` en la caché existente y resolución por identidad de ejecutable para grupos de Brave. No se cargan imágenes en cada repintado.
- `tests/Phase1.Tests/VisualCatalogTests.cs`: matriz lógica de foco, recurso Brave, exclusión de otras identidades, consumo del icono desde un grupo y dimensiones/temas/layout.
Capturas del harness conservadas localmente; excluidas de la documentación pública porque muestran recursos gráficos con distribución pendiente. La AppBar representada es simulada.

Compilación Release x64 con SDK portátil .NET 10.0.404 y artefactos aislados localmente: **11 proyectos, 0 errores y 0 advertencias**.

| Ejecución | Resultado |
| --- | --- |
| Fase 0 | PASS, 13 pruebas |
| Fase 1 | PASS, 31 grupos; incluye perfiles, iconos y la regresión de agrupación |
| ApplicationGrouping (`--grouping`) | PASS, 15 pruebas |
| Integración de ventanas (`--window-integration`) | PASS |
| DockSmoke (`--dock-smoke`) | 4 casos PASS; superficie real BLOCKED por `Windows taskbar unavailable` |
| Group smoke (`--group-smoke`) | Grupos fijados/temporales, perfiles e iconos PASS; accesibilidad BLOCKED (`SetForegroundWindow=False`, MSAA `Focusable`, sin primer plano) y superficie BLOCKED por falta de Shell |
| Visual/catálogo (`--visual`) | Recursos, Dark/Light, distribución, estados y cuatro DPI ejecutados; el chequeo visual de foco real queda BLOCKED (`foreground=False`). El resultado total de esta suite se conserva como BLOCKED, no PASS. |

La prueba visual usa el layout WinForms y AppBar simulado, no reserva del Shell. El test ejercitó el cambio de cues de Windows y el avance con Tab; no hubo primer plano para validar por captura el marco de foco físico. Se añadieron predicados deterministas para asegurar que cualquier condición ausente oculta el marco. La navegación por flechas y Shift+Tab sigue cubierta por regresiones existentes; la observación de teclado físico y pérdida real de primer plano requiere validación interactiva.

No se realizaron mediciones nuevas de rendimiento en esta corrección: la resolución usa recursos ya cargados/caché y no añade temporizadores ni sondeo. Se mantienen como referencia exploratoria, no comparable, las mediciones de 2.6B.4 anotadas anteriormente. Los PNG nuevos están compilados localmente para verificar su uso; esto no autoriza su distribución.

### Validación manual pendiente

1. Con el dock en primer plano, navegar entre cápsulas con Tab, Shift+Tab y flechas; confirmar que el marco aparece en el elemento enfocado y desaparece al hacer clic o al activar otra ventana.
2. Revisar FloatingDock y AppBar vertical en Minimal Dark y Minimal Light, incluyendo DPI 100/125/150/200 y los estados cerrado/abierto/activo/minimizado.
3. Abrir Brave y confirmar que su grupo usa el recurso wireframe. Brave no está disponible como lanzador configurable en el modelo actual; no debe interpretarse como soporte de pin de Brave.
4. Verificar que personalizaciones explícitas de perfil siguen teniendo prioridad para los tres lanzadores existentes.
5. Revisar los paquetes gráficos nuevos y resolver derechos/procedencia antes de publicar o distribuir el ejecutable que los contiene.

Sin commit ni push. Se conserva `main`; la composición de tres cápsulas no cambia y 2.6C no comienza.

## Iteracion 2.6B.7 - foco de teclado y correspondencia de Brave (4 de diciembre de 2026)

### Incidencias y causa

El usuario aprobo 4 de 10 comprobaciones de 2.6B.6 y reporto un contorno blanco grueso en FloatingDock, lineas recortadas en AppBar, recorrido de teclado inconsistente y un marco que podia permanecer despues de usar el raton. En el codigo coexistian las pistas nativas de `ButtonBase` (estado UI de Windows) y el marco personalizado de `BarButton.OnPaint`; `Focused` por si solo tampoco distingue si el foco llego por teclado o raton. La correccion suprime la pista nativa del boton y deja un unico trazo redondeado de 1 DIP, con inset de 2 DIP, dibujado en coordenadas cliente del propio control. La modalidad de teclado se activa por Tab/flechas y se desactiva por entrada de raton, al perder activacion o al cambiar de FloatingDock/AppBar. El foco accesible/nativo no se altera. Se separaron las llamadas `Draw` (tinta ya resuelta) y `DrawForSurface` (tinta derivada de superficie), evitando que la sobrecarga reinterpretara el color del tema. Para alto contraste, `StudioStyle` elige el color de sistema con mayor contraste contra la superficie. El marco usa `StudioStyle` para ambos temas; la marca de ventana mantiene su region y no se duplica.

El recorte de AppBar se corrige manteniendo la ruta dentro de los bounds locales del boton, sin coordenadas de formulario ni expansion de AppBar. Las pruebas recorrieron FloatingDock horizontal y AppBar vertical simulada a 96, 120, 144 y 192 DPI en Minimal Dark/Light. La prueba comprueba tinta dentro de los bounds; la reserva del Shell y el escritorio fisico no estuvieron disponibles.

Brave seguia naranja porque la carga asincrona del icono original de ventana podia reemplazar el bitmap integrado. `DockGroups` ahora omite esa carga cuando existe correspondencia segura y todos los miembros del grupo provienen de `brave.exe`; el resolver no consulta titulos. Un grupo identificado con AUMID solo usa el recurso cuando cada ventana agrupada tiene `ProcessName=brave`. El bitmap integrado `13_brave.png` se ve como escudo wireframe monocromatico azul claro en el control WinForms. Los grupos reciben el mismo resultado que el renderizador integrado; no se asigna el icono a Chrome aunque un titulo contenga "Brave". Para lanzadores anclados continua la prioridad de icono personalizado del perfil, tema y recurso integrado, con el original como alternativa. No se cambia ninguna preferencia guardada.

### Cambios

- `src/FloatingDock/KeyboardIndicator.cs`: trazo unico redondeado de 1 DIP, color con contraste segun superficie y restauracion segura del antialiasing. Los botones de panel separan modalidad de teclado y raton.
- `src/FloatingDock/BarAppearance.cs`: oculta la pista nativa para evitar el segundo rectangulo; `BarButton` dibuja el marco propio cuando tiene foco y el dock esta en modalidad de teclado. Hover, marca de ventana y foco accesible permanecen independientes.
- `src/FloatingDock/Program.cs`: Tab y flechas establecen modalidad de teclado; el eje principal avanza con flechas y la modalidad se reinicia al usar raton, perder activacion o cambiar de modo.
- `src/FloatingDock/IconRenderer.cs`, `BarItem.cs` y `DockGroups.cs`: resolucion de Brave por identidad de proceso fiable y prevencion del reemplazo posterior por el icono naranja original.
- `tests/Phase1.Tests/VisualCatalogTests.cs`, `ConnectionPresentationSmoke.cs`: pruebas de marco dentro de bounds, modalidad, Tab/Shift+Tab/flechas, foco simultaneo con actividad, Brave exacto y ausencia de naranja. Se producen capturas desde controles WinForms reales.

### Capturas de controles WinForms

Las capturas del harness se conservaron localmente y se excluyen de publicación; la AppBar real no se ejercitó.

- `minimal-dark-flotante-foco-tab.png` y `minimal-light-flotante-foco-tab.png`.
- `minimal-dark-appbar-foco-tab.png` y `minimal-light-appbar-foco-tab.png`.
- `*-activa-con-foco.png` y `*-activa-sin-foco.png` para ambos temas y modos.
- `brave-grupo-control.png` muestra un `BarButton` WinForms con el bitmap personalizado del grupo Brave.
- Tambien hay capturas generales de los cuatro modos/temas y de estados de aplicacion.

Son renderizados de controles WinForms mediante `DrawToBitmap`; AppBar usa `FakeAppBarPlatform`. No son capturas de primer plano ni prueban la reserva real del Shell. La captura de Brave comprueba su bitmap en un control; mostrar una ventana real de Brave queda pendiente de validacion manual.

### Validacion de 2.6B.7

SDK portatil .NET 10.0.404. Salida aislada localmente.

| Suite / comando | Resultado | Detalle |
| --- | --- | --- |
| Release x64, `dotnet build TaskbarStudio.slnx -c Release -p:PlatformTarget=x64 --no-restore --artifacts-path ...` | PASS | 11 proyectos, 0 errores, 0 advertencias; ejecutable AMD64 generado en la salida aislada. |
| Fase 0 | PASS | 13 pruebas. |
| Fase 1 | PASS | 31 grupos. |
| ApplicationGrouping (`--grouping`) | PASS | 15 escenarios. |
| ResourceSmoke (`--resource-smoke`) | PASS | 6 escenarios, incluida cancelacion y cierre de recursos. |
| VisualCatalog/VisualSmoke (`--visual <directorio>`) | PASS | Recursos y bitmap Brave; dos temas, FloatingDock y AppBar simulada, foco/raton/teclado, grupos, cierre y DPI 96/120/144/192. Genero las capturas indicadas. |
| DockSmoke (`--dock-smoke`) | PASS parcial + BLOCKED | Seleccion, perfiles, iconos e integracion de ventanas pasaron. La superficie con escritorio/Shell fue BLOCKED (`Windows taskbar unavailable`), salida 2. |
| GroupAccessibility (`--group-smoke`) | PASS parcial + BLOCKED | Grupos fijados/temporales, selector, perfiles e iconos pasaron. El foco accesible fue BLOCKED: Windows rechazo `SetForegroundWindow`; MSAA indico `Focusable`, no `Focused`. La superficie tambien fue bloqueada por Shell ausente; salida 2. |
| Integracion de ventanas (`--window-integration`) | PASS | Estados, acciones, exclusion del dock y cierre. |

La prueba de foco visual ahora es determinista con controles WinForms y no depende de activar la ventana del dock. Esto no sustituye `GroupAccessibility`: sus aserciones de primer plano y foco accesible permanecen intactas y bloqueadas por el entorno actual. No se realizaron mediciones nuevas de rendimiento; la correccion no introduce temporizadores ni polling. Se conservan como referencia exploratoria las mediciones anteriores.

### Validacion manual pendiente

1. Abrir la compilacion Release aislada y recorrer FloatingDock con Tab, Shift+Tab y flechas; confirmar un solo marco fino, dentro del control, y que desaparece al usar el raton o cambiar de ventana.
2. Repetir en AppBar vertical real, ambos temas y escalas 100/125/150/200 %, con grupos activos/minimizados.
3. Abrir una ventana real de Brave y confirmar que el grupo muestra el escudo personalizado; los derechos de distribucion de los paquetes nuevos siguen pendientes y los recursos permanecen locales.
4. Confirmar que Notepad, Calculadora y Explorer mantienen la identidad visual coincidente entre pin y grupo, y que las personalizaciones del perfil prevalecen.

Sin commit ni push. Se conservan las tres capsulas, no se modifica `main`, no se alteran recursos originales ni avisos de terceros y 2.6C no comienza.

## Iteracion 2.6B.8 - modalidad de foco al recibir entrada de raton (4 de diciembre de 2026)

### Observacion y causa

El usuario observo el marco de teclado en Wi-Fi al pasar el puntero y despues de hacer clic. El boton WinForms conserva su foco nativo despues de un clic; por eso `Focused` no basta para decidir si dibujar el marco. La causa visible era que el cambio de modalidad solo encolaba una invalidacion: el ultimo marco pintado podia permanecer hasta que Windows procesara otro `WM_PAINT`, mientras hover o tooltip ya eran visibles. La verificacion automatizada tambien mostro que mover el cambio al callback administrado posterior a `ButtonBase` deja el orden de repintado sujeto a la ruta de entrada. La correccion final maneja los mensajes Win32 de raton antes del procesamiento nativo y fuerza el repintado del control enfocado en la transicion a raton.

La primera prueba de la nueva matriz tambien detecto dos limites del propio detector: el borde superior recto no existe en el boton vertical de 20 px de ancho, y el glifo Wi-Fi comparte el color del foco. El test se corrigio para inspeccionar el perimetro redondeado y comparar los pixeles de la captura con foco frente a la captura posterior a la entrada del raton; no se eliminaron las aserciones de foco ni se oculto el estado accesible.

### Correccion

- `src/FloatingDock/BarAppearance.cs`: la modalidad visual ahora se cambia en `WndProc` al recibir movimiento y pulsaciones izquierda, derecha, central o laterales, antes del procesamiento nativo del boton. Tab y teclas del sistema siguen activando la modalidad de teclado. El foco WinForms/MSAA no se mueve artificialmente. El cambio invalida y actualiza el control que conserva el foco, limpiando el marco antes de hover, clic o tooltip.
- `src/FloatingDock/Program.cs`: al cambiar modalidad, solo se invalida el boton enfocado; al pasar al raton, `Update()` retira sin demora el marco personalizado. No se cambian los estados de actividad de ventanas ni la conectividad.
- `tests/Phase1.Tests/ConnectionPresentationSmoke.cs`: transiciones Tab, Shift+Tab y flechas a raton, hover, clic sin ejecutar la accion, tooltip de Wi-Fi, actualizacion visual de Wi-Fi y retorno al teclado. Comprueba que el control conserva foco nativo, que la modalidad cambia y que el trazo se elimina/reaparece en el bitmap.

### Resultados de esta ejecucion

SDK portatil .NET 10.0.404. La compilacion y ejecuciones usaron `directorio temporal local aislado` y no sustituyeron salidas del repositorio.

| Suite / comando | Resultado | Detalle |
| --- | --- | --- |
| `dotnet build TaskbarStudio.slnx -c Release -p:PlatformTarget=x64 --artifacts-path ...` | PASS | 11 proyectos, 0 errores y 0 advertencias. |
| Fase 0 (`Phase0.Tests.dll`) | PASS | 13 pruebas. |
| Fase 1 (`Phase1.Tests.dll`) | PASS | 31 grupos. |
| ApplicationGrouping (`Phase1.Tests.dll --grouping`) | PASS | 15 escenarios. |
| Visual / catalogo (`Phase1.Tests.dll --visual`) | PASS | Render de recursos y modalidad en Minimal Dark/Light, FloatingDock y AppBar vertical simulada, DPI 96/120/144/192. Se recorrieron hover, tooltip Wi-Fi, actualizacion de descripcion y cambio raton/teclado; el foco nativo permanecio y el marco visual desaparecio y retorno. |
| Dock smoke (`Phase1.Tests.dll --dock-smoke`) | PASS parcial + BLOCKED | Seleccion, perfiles, iconos e integracion de ventanas: PASS. Superficie/aislamiento de escritorio: BLOCKED, `Windows taskbar unavailable`, codigo 2. |
| Group smoke (`Phase1.Tests.dll --group-smoke`) | PASS parcial + BLOCKED | Grupos fijados/temporales, perfiles e iconos: PASS. GroupAccessibility: BLOCKED, Windows rechazo la activacion (`SetForegroundWindow=False`, ventana no activa, MSAA `Focusable`); superficie flotante: BLOCKED por Shell no disponible. Codigo 2. |

La matriz de `--visual` crea controles WinForms y usa AppBar simulada; no comprueba primer plano ni reserva real del Shell. Por eso la prueba de accesibilidad basada en activacion permanece BLOCKED. Las pruebas automatizadas de visual no sustituyen la comprobacion con raton y teclado fisicos. No se midio rendimiento en esta correccion; solo cambia el estado de modalidad y el repintado puntual del boton enfocado, sin temporizadores, hooks ni sondeo.

### Revision manual pendiente

Ejecutar FloatingDock.exe desde la salida Release x64 local.

1. Usar Tab, Shift+Tab y flechas; verificar un contorno fino solo en el control enfocado.
2. Pasar el puntero sobre Wi-Fi sin hacer clic y esperar el tooltip; confirmar que el contorno desaparece sin perder el foco accesible.
3. Hacer clic en un control enfocado y comprobar que el marco desaparece, sin alterar el indicador activo/abierto/minimizado.
4. Mientras el puntero sigue sobre Wi-Fi, provocar una actualizacion de estado y confirmar que no reaparece el marco.
5. Pulsar Tab para confirmar que el marco vuelve al elemento correcto; cambiar a otra ventana y regresar.
6. Repetir en 100 %, 125 %, 150 % y 200 % DPI, prestando atencion al borde dentro del boton vertical estrecho.

Los recursos originales y `THIRD_PARTY_NOTICES.md` no se modificaron en 2.6B.8. Sin commit ni push; `main` permanece intacta y la composicion de tres capsulas se conserva.

## Iteracion 2.6B.9 - verificacion de foco durante tooltip y actualizacion Wi-Fi (4 de diciembre de 2026)

### Observacion del usuario

En la revision manual de 2.6B.8, 10 de 12 comprobaciones fueron aprobadas. Quedaron dos fallas reportadas en Wi-Fi: el marco parecia reaparecer al mostrarse el tooltip y al actualizarse la conectividad con el puntero encima. La desaparicion inmediata tras un clic habia sido aprobada.

### Causa investigada

La ruta de produccion `ConnectionSession.Changed -> QueueLink -> RenderLink` no cambia `KeyboardNavigationMode`, no mueve el foco y no reconstruye el boton. `RenderLink` actualiza estado/descripcion, cambia el texto asociado al tooltip e invalida el boton. El tooltip tampoco llama a `SetKeyboardNavigationMode(true)`. El marco se dibuja solo cuando coinciden el foco nativo del control y la modalidad de teclado.

La prueba anterior de 2.6B.8 podia dar falsos resultados: reutilizaba la captura inicial con foco despues de las operaciones y buscaba el color del marco por toda la imagen con una tolerancia amplia. Un pixel verde del badge Wi-Fi se clasifico como tinta de foco; el bitmap no contenia un contorno nuevo. La inspeccion del pixel lo ubico en el glifo/badge, no en el trazo perimetral. En la reproduccion nueva, despues del tooltip y del callback real de la sesion simulada, `Focused` permanece por accesibilidad, `KeyboardNavigationMode` y `ShowsKeyboardFocus` permanecen falsos, y el perimetro no recibe tinta de foco nueva.

Por tanto, la reaparicion del contorno reportada en el escritorio fisico no se reprodujo en esta ejecucion; no hay evidencia para atribuirla a `RenderLink` ni a los callbacks Wi-Fi. Se conserva pendiente la confirmacion manual del usuario en FloatingDock y AppBar reales.

### Prueba y cambios

- `tests/Phase1.Tests/VisualCatalogTests.cs`: el dock de la matriz visual usa `FakeWifi`/`FakeAdapters` y una `ConnectionSession` real de prueba; cada cambio alterna conectado/desconectado mediante `WifiEventKind.Changed`, que recorre `QueueLink` y `RenderLink`. No se accede a redes reales ni se revela SSID.
- `tests/Phase1.Tests/ConnectionPresentationSmoke.cs`: despues de Tab y movimiento de raton, toma una referencia sin marco y la compara separadamente tras el tooltip y tras cada callback Wi-Fi. La mascara se limita a los segmentos rectos del perimetro redondeado para excluir los glifos centrales y los badges de esquina. La tolerancia contempla el antialiasing de 1 DIP. Tab, Shift+Tab y flechas vuelven a mostrar el foco.
- La misma prueba de presentacion del enlace ya no exige RGB exacto para un pixel antialiasado de 1 DIP; conserva la comprobacion del trazo y del fondo interior.
- No se requirio cambio de codigo de produccion en 2.6B.9: las pruebas confirman que tooltip y actualizacion de enlace no activan modalidad de teclado. Se mantiene la correccion de repintado inmediato de 2.6B.8.

### Resultados

SDK portatil .NET 10.0.404. Salida aislada localmente.

| Suite / comando | Resultado | Detalle |
| --- | --- | --- |
| Release x64, solucion completa | PASS | 11 proyectos, 0 errores y 0 advertencias. |
| Fase 0 | PASS | 13 pruebas. |
| Fase 1 | PASS | 31 grupos. |
| ApplicationGrouping (`--grouping`) | PASS | 15 escenarios. |
| VisualSmoke/VisualCatalog (`--visual`) | PASS | Ambos temas, FloatingDock y AppBar simulada, 96/120/144/192 DPI; foco, hover, tooltip, evento Wi-Fi, regreso al teclado y cierre. |
| ConnectionPresentationSmoke (`--connections`) | PASS parcial + BLOCKED | Recursos WLAN, presentacion dinamica y ciclo de sesion: PASS. La prueba de superficie necesita un dock activado; el entorno no permitio forzar primer plano, por lo que quedo BLOCKED. Codigo 2. |
| Audio (`--audio`) | PASS | Volumen, silencio, callbacks, dispositivos, entrada rapida y cierre. |
| Recursos/cierre (`--resource-smoke`) | PASS | 6 escenarios, incluidos cancelacion, liberacion de recursos y acciones pendientes al cerrar. |
| DockSmoke (`--dock-smoke`) | PASS parcial + BLOCKED | Seleccion, perfiles, iconos e integracion de ventanas: PASS. Superficie real BLOCKED: `Windows taskbar unavailable`. Codigo 2. |
| GroupAccessibility (`--group-smoke`) | PASS parcial + BLOCKED | Grupos, perfiles e iconos: PASS. Activacion accesible BLOCKED (`SetForegroundWindow=False`, MSAA `Focusable`); superficie real BLOCKED por Shell no disponible. Codigo 2. |

La matriz visual ejecuta controles WinForms y AppBar simulada. No demuestra la reserva real del Shell ni reproduce el cursor fisico mientras Windows emite eventos; `GroupAccessibility` permanece intacta y bloqueada, no aprobada. No se hicieron mediciones de rendimiento: no se agregaron temporizadores, sondeo ni trabajo persistente.

### Validacion manual pendiente

1. Con Tab enfocado en Wi-Fi, mover el raton y hacer clic; verificar que el trazo se oculta y no se confunde con el badge dinamico.
2. Mantener el cursor encima hasta que aparezca el tooltip; confirmar que no aparece contorno rectangular.
3. Con el panel de conexiones cerrado y luego abierto, provocar un cambio Wi-Fi real y observar el boton y el tooltip mientras el puntero permanece encima.
4. Repetir con Minimal Dark/Light y FloatingDock/AppBar; despues pulsar Tab y confirmar que el marco reaparece en el elemento correcto.
5. Repetir en 100 %, 125 %, 150 % y 200 % DPI, y cambiar a otra ventana y regresar.

Sin commit ni push. `main`, los iconos originales, los temas y la estructura de tres capsulas permanecen sin cambios por 2.6B.9.

## Auditoría final y cierre técnico de 2.6B (4 de diciembre de 2026)

### Validación manual

El usuario confirmó **6/6 comprobaciones manuales aprobadas en 2.6B.9**, sin observaciones nuevas. Quedan aprobados el diseño de tres cápsulas, sus indicadores de ventana, la iconografía y el comportamiento del foco. Esta aprobación física/manual se registra separada de las suites automatizadas bloqueadas por el Shell.

### Resumen acumulado de 2.6B a 2.6B.9

- Se reorganizó el dock en cápsulas independientes para búsqueda, aplicaciones y sistema; la presentación horizontal y AppBar vertical comparten catálogo y estilo.
- Se conservaron grupos y orden de perfiles, acciones de ventanas, estados abierta/activa/minimizada, prioridad de iconos personalizados, temas Minimal Dark/Light, reloj/calendario y las sesiones notificadas de audio y conectividad.
- Se compactaron botones y se unificó el indicador de estado de ventana. El foco de teclado se distingue de actividad, hover y foco WinForms retenido; entrada de ratón elimina el marco visual sin cambiar el foco accesible.
- 2.6B.9 no requirió cambios de producción. En esta auditoría se refinó únicamente el detector de píxeles de la regresión Wi-Fi: la comparación anterior confundía cambios verdes/turquesa del propio glifo con tinta de foco. Ahora compara posiciones del trazo observadas entre las capturas con foco y sin foco, sin basarse solo en un umbral de color. La matriz `--visual` pasó después de esa corrección del test.

### Archivos y alcance de los cambios

Al inicio de esta auditoría había 31 archivos versionados modificados, más archivos nuevos sin seguimiento: `docs/ITERACION-2.6B.md`, capturas locales excluidas de publicación, `src/FloatingDock/DockCapsule.cs` y dos paquetes gráficos locales. El ajuste de la prueba final modificó `tests/Phase1.Tests/ConnectionPresentationSmoke.cs`. El inventario final exacto se conserva en `git status --short`; no se prepararon cambios en el índice.

Los cambios de código observados corresponden al dock, estilo/catálogo visual, audio y conexiones integrados, reloj, búsqueda/configuración, controles y pruebas. No se identificaron modificaciones de `main`, de los recursos del paquete inicial publicado ni de `THIRD_PARTY_NOTICES.md`.

### Recursos gráficos y reproducibilidad

- Paquete inicial `src/iconsdesing/taskbar_minimal_icons_svg_png_ico/`: 49 archivos ya presentes en el repositorio (16 SVG, 16 PNG, 16 ICO y README). Se conserva intacto.
- `Iconos_Wireframe_C2DCF9_PNG_ICO_SVG/`: 144 archivos locales (48 SVG, 48 PNG y 48 ICO), divididos en `Paquete_1_Barra_de_Tareas_16` y `Paquete_2_Aplicaciones_Diarias_32`.
- `Secuencia_Volumen_Wireframe_C2DCF9/`: 39 archivos locales (13 SVG, 13 PNG y 13 ICO).
- El proyecto usa 14 PNG de los paquetes nuevos: seis iconos de barra (búsqueda, Explorador, ajustes, Wi-Fi, volumen y calendario); tres de aplicaciones (Calculadora, notas/Bloc de notas y Brave); y cinco estados de volumen (mute, 10, 50, 80 y 100). Los restantes 169 archivos adicionales no son necesarios para esta integración actual y no se agregaron indiscriminadamente.
- Los seis PNG del paquete inicial siguen declarados como recursos de respaldo.

Los 183 archivos nuevos siguen sin seguimiento y no se publican en esta auditoría. La procedencia detallada, licencias y autorización de distribución comercial de los paquetes nuevos —incluidos los gráficos que representan marcas— no quedaron acreditadas. Antes de publicar el código que los usa debe autorizarse su distribución e incluirse exactamente los recursos necesarios, o cambiar la integración para depender solo de recursos distribuibles. `THIRD_PARTY_NOTICES.md` no se alteró.

Se compiló Release x64 con SDK portátil .NET **10.0.404** y salida aislada. El build del árbol actual pasó con **11 proyectos, 0 errores y 0 advertencias**. También se hizo una copia limpia temporal del código actual, omitiendo los dos directorios gráficos no versionados: en esa copia faltan los 14 PNG nuevos referenciados (seis de barra, tres de aplicaciones y cinco de volumen). La compilación también pasó porque el `.csproj` filtra recursos faltantes con `Exists()`, pero `Phase1.Tests.dll --visual` se detuvo primero con `All five selected volume-sequence frames must load`. Por ello, la compilación por sí sola es reproducible, pero la ejecución y apariencia visual aprobadas no lo son desde un clon limpio hasta resolver la disponibilidad/distribución de esos activos. No se declaró la matriz visual del clon limpio como aprobada.

### Regresión de esta auditoría

Comandos ejecutados con binarios de la compilación aislada final:

| Suite/comando | Resultado | Detalle |
| --- | --- | --- |
| Release x64, `TaskbarStudio.slnx` | PASS | 11 proyectos; 0 errores; 0 advertencias. Compilación repetida tras el ajuste de prueba con el mismo resultado. |
| Fase 0 | PASS | 13 pruebas. |
| Fase 1 | PASS | 31 grupos. |
| `Phase1.Tests.dll --grouping` | PASS | 15 escenarios. |
| `--visual` | PASS | Repetido tras corregir el detector; arte, temas, grupos, modos simulados, DPI, foco y liberación. La copia limpia sin nuevos recursos falló por los cinco PNG de volumen ausentes. |
| `--resource-smoke` | PASS | 6 escenarios de recursos y cierre. |
| `--audio-read-only` | PASS | Lectura únicamente: dispositivo Realtek, 100 %, no silenciado. No se cambió el volumen. |
| `--connections-read-only` | PASS | Wi-Fi conectado y Ethernet desconectado; lectura únicamente, sin cambiar red ni registrar SSID. |
| `--clock-calendar` | PASS | Formato regional y hora/fecha local, calendario, tema, DPI y cierre. |
| `--tray` | PASS | Preferencias, menú, perfiles, AppBar simulada y salida. |
| `--system-access` | PASS parcial + BLOCKED, código 2 | Protocolo de búsqueda y cancelación: PASS; superficie de teclado requiere dock interactivo activo. |
| `--windows-settings` | PASS parcial + BLOCKED, código 2 | Reglas, errores y cierre: PASS; menú accesible/teclado requiere dock activo. |
| `--appbar-mode-smoke` | BLOCKED, código 2 | Windows taskbar no disponible para la reserva requerida. |
| `--dock-smoke` | PASS parcial + BLOCKED, código 2 | Selector, perfiles, iconos e integración de ventanas: PASS; superficie Shell bloqueada porque la taskbar no está disponible. |
| `--group-smoke` / GroupAccessibility | PASS parcial + BLOCKED, código 2 | Grupos, perfiles e iconos: PASS; activación bloqueada (`SetForegroundWindow=False`, dock fuera del primer plano, MSAA `Focusable`). No se debilitó la aserción. Superficie flotante también bloqueada por la taskbar. |
| `--window-integration` | PASS | Elementos de ventanas, indicadores, exclusión del propio proceso y cierre del dock. |
| `--window-action-live` | PASS | Activación, minimizar/restaurar y manejo de ventanas obsoletas. |

Las pruebas automatizadas que requieren reserva real del Shell o primer plano siguen BLOCKED; no se marcaron aprobadas. La prueba de `--visual` usa AppBar simulada. La aprobación manual del usuario no cambia ese alcance.

### Rendimiento

No fue posible obtener una serie autónoma válida en esta auditoría. El proceso `FloatingDock.exe` que se observó inicialmente ya no estaba disponible al iniciar el muestreo. No se relanzó ni se manipuló la aplicación para evitar interferir con el escritorio/configuración del usuario. Por tanto, no hay nuevas cifras de CPU en reposo, memoria privada, working set, handles, GDI/USER, arranque, cambio de tema o cierre; tampoco se presenta comparación causal con `8d5f65e`. Las mediciones exploratorias históricas de las iteraciones anteriores conservan su contexto y limitaciones en las secciones previas.

### Estado de publicación

No se creó commit ni se hizo push. El árbol mantiene los cambios locales de 2.6B y el índice sigue sin preparar. La aprobación manual es satisfactoria, pero la publicación continúa bloqueada por la procedencia/derechos pendientes de los 14 recursos integrados localmente y por su ausencia en un clon limpio. Además, las pruebas de Shell interactivo permanecen BLOCKED en este entorno. No se inició 2.6C.

## Catálogo de iconos personalizados (preparación local, 4 de diciembre de 2026)

El propietario confirmó que los dos paquetes nuevos fueron generados por él mediante Google Gemini. Es un dato de procedencia, no prueba de que Google transfiera derechos ni de que todos los elementos estén libres de derechos de terceros. Todos los recursos de esos paquetes siguen sin seguimiento y no se incorporaron al índice. Las imágenes que representan marcas quedan pendientes de autorización/atribución suficiente antes de cualquier distribución.

### Inventario de los 48 PNG de barra y aplicaciones

El campo “marca” señala que el nombre o diseño puede representar una marca/producto reconocible; no es una determinación legal.

| Archivo | Función representada | Marca/producto | Uso/identidad |
| --- | --- | --- | --- |
| Paquete 1 — `01_inicio.png` | Inicio | Símbolo tipo Windows; revisar | No se usa; Inicio no está implementado. |
| `02_busqueda.png` | Buscar | Genérico | Recurso de barra ya referenciado localmente. |
| `03_vista_tareas.png` | Vista de tareas | Función Windows | No se usa; no se ha añadido esa función. |
| `04_widgets.png` | Widgets | Función Windows | No se usa; no se ha añadido esa función. |
| `05_explorador.png` | Explorador de archivos | Microsoft/Windows | Recurso de barra; grupos fijados usan identidad existente del Explorador. |
| `06_ajustes.png` | Configuración | Genérico | Recurso de barra ya referenciado localmente. |
| `07_wifi.png` | Wi-Fi | Símbolo estándar | Recurso de barra ya referenciado localmente. |
| `08_bluetooth.png` | Bluetooth | Símbolo estándar | No se usa; Bluetooth no está implementado. |
| `09_volumen.png` | Audio | Genérico | Recurso de barra ya referenciado localmente. |
| `10_bateria.png` | Batería | Genérico | No se usa; no se ha añadido esa función. |
| `11_notificaciones.png` | Notificaciones | Función Windows | No se usa; no se ha añadido esa función. |
| `12_reloj.png` | Reloj | Genérico | No se usa; el reloj utiliza el control existente. |
| `13_red_ethernet.png` | Ethernet | Símbolo estándar | No se usa; Ethernet se representa con el indicador actual. |
| `14_seguridad.png` | Seguridad | Genérico | No se usa. |
| `15_captura_pantalla.png` | Captura de pantalla | Genérico | No se usa; no se ha añadido esa función. |
| `16_energia.png` | Energía | Genérico | No se usa; no se ha añadido esa función. |
| Paquete 2 — `01_word.png` | Procesador de texto | Microsoft Word | Recurso candidato; `WINWORD.EXE` exacto. |
| `02_excel.png` | Hoja de cálculo | Microsoft Excel | Candidato; `EXCEL.EXE` exacto. |
| `03_powerpoint.png` | Presentaciones | Microsoft PowerPoint | Candidato; `POWERPNT.EXE` exacto. |
| `04_onenote.png` | Notas | Microsoft OneNote | Candidato; `ONENOTE.EXE` exacto. |
| `05_outlook.png` | Correo/calendario | Microsoft Outlook | Candidato; `OUTLOOK.EXE` y `olk.exe` exactos. |
| `06_pdf.png` | Documento PDF | Formato genérico; lectores diversos | No se asocia: no identifica una aplicación concreta. |
| `07_chatgpt.png` | Asistente ChatGPT | Marca OpenAI | No se asocia: app/PWA y procesos no verificados. |
| `08_gemini.png` | Asistente Gemini | Marca Google | No se asocia: app/web/PWA sin identidad local estable verificada. |
| `09_claude.png` | Asistente Claude | Marca Anthropic | No se asocia: app/PWA y procesos no verificados. |
| `10_copilot.png` | Asistente Copilot | Marca Microsoft | No se asocia: producto y proceso pueden variar. |
| `11_chrome.png` | Navegador Chrome | Marca Google | No se asocia: Chrome es host multiproceso y WindowTracking lo excluye sin identidad de app exacta. |
| `12_edge.png` | Navegador Edge | Marca Microsoft | No se asocia: Edge/WebView2 son hosts compartidos; falta AUMID fiable por ventana. |
| `13_brave.png` | Navegador Brave | Marca Brave | Asociación activa local para `brave.exe` exacto; el PNG ya está entre los seleccionados localmente. |
| `14_firefox.png` | Navegador Firefox | Marca Mozilla | Candidato; `firefox.exe` exacto. |
| `15_whatsapp.png` | Mensajería | Marca Meta/WhatsApp | Candidato solo para `whatsapp.exe`; paquete/AUMID no verificado. |
| `16_discord.png` | Mensajería | Marca Discord | Candidato; `discord.exe` exacto. |
| `17_telegram.png` | Mensajería | Marca Telegram | Candidato; `telegram.exe` exacto. |
| `18_teams.png` | Reuniones/chat | Microsoft Teams | Candidato; `teams.exe` o `ms-teams.exe` exactos; AUMID no verificado. |
| `19_zoom.png` | Reuniones | Marca Zoom | Candidato; `zoom.exe` exacto. |
| `20_vscode.png` | Editor de código | Microsoft Visual Studio Code | Candidato; `Code.exe` exacto, no `code-insiders.exe`. |
| `21_terminal.png` | Terminal | Genérico/Windows Terminal | Candidato solo para `WindowsTerminal.exe`; no se asocia a PowerShell, cmd o procesos host. |
| `22_github.png` | GitHub Desktop | Marca GitHub | Candidato; `GitHubDesktop.exe` exacto. |
| `23_docker.png` | Contenedores | Marca Docker | No se asocia: servicios auxiliares y ventanas no tienen correspondencia verificada. |
| `24_spotify.png` | Música | Marca Spotify | Candidato; `spotify.exe` exacto. |
| `25_vlc.png` | Reproductor multimedia | Marca VLC | Candidato; `vlc.exe` exacto. |
| `26_youtube.png` | Vídeo/web | Marca Google/YouTube | No se asocia: normalmente es contenido web en un host compartido. |
| `27_camara.png` | Cámara | Aplicación de Windows | No se asocia: aplicación empaquetada; se requiere AUMID de ventana validado. |
| `28_calculadora.png` | Calculadora | Microsoft/Windows | Integrada localmente; lanzador y grupo usan los alias AUMID/exe existentes. |
| `29_calendario.png` | Calendario | Genérico/Windows | Recurso de barra ya referenciado localmente; el acceso conserva la acción existente. |
| `30_correo.png` | Correo | Genérico | No se asocia: no determina Outlook u otro cliente. |
| `31_notas.png` | Bloc de notas | Microsoft/Windows | Integrada localmente; lanzador y grupo usan la identidad existente. |
| `32_papelera.png` | Papelera | Windows | No se usa; no representa una aplicación con ventana rastreada. |

### Inventario de los 13 PNG de volumen

| Archivo | Estado/función | Uso |
| --- | --- | --- |
| `01_volumen_mute.png` | Silencio | Seleccionado localmente. |
| `02_volumen_10.png` | Nivel bajo | Seleccionado localmente. |
| `03_volumen_50.png` | Nivel medio | Seleccionado localmente. |
| `04_volumen_80.png` | Nivel alto | Seleccionado localmente. |
| `05_volumen_100.png` | Nivel máximo | Seleccionado localmente. |
| `06_volumen_10_ascendente.png` | Animación/secuencia ascendente, nivel bajo | No se usa; no se añadieron animaciones. |
| `07_volumen_50_ascendente.png` | Secuencia ascendente, nivel medio | No se usa. |
| `08_volumen_80_ascendente.png` | Secuencia ascendente, nivel alto | No se usa. |
| `09_volumen_100_ascendente.png` | Secuencia ascendente, nivel máximo | No se usa. |
| `10_volumen_10_descendente.png` | Secuencia descendente, nivel bajo | No se usa. |
| `11_volumen_50_descendente.png` | Secuencia descendente, nivel medio | No se usa. |
| `12_volumen_80_descendente.png` | Secuencia descendente, nivel alto | No se usa. |
| `13_volumen_100_descendente.png` | Secuencia descendente, nivel máximo | No se usa. |

### Asociaciones de identidad preparadas

`VisualCatalog.ResolveIdentifiedApplicationResource` ahora usa asociaciones declarativas por basename exacto del ejecutable y exige que todos los miembros de un grupo tengan el `ProcessName` correspondiente. No mira títulos de ventanas, no usa coincidencias parciales y rechaza grupos mixtos o procesos desconocidos. En esta pasada quedaron preparados los siguientes pares ejecutable/recurso:

| Ejecutable exacto | Recurso asociado |
| --- | --- |
| `brave.exe` | `13_brave` |
| `winword.exe` | `01_word` |
| `excel.exe` | `02_excel` |
| `powerpnt.exe` | `03_powerpoint` |
| `onenote.exe` | `04_onenote` |
| `outlook.exe`, `olk.exe` | `05_outlook` |
| `firefox.exe` | `14_firefox` |
| `whatsapp.exe` | `15_whatsapp` |
| `discord.exe` | `16_discord` |
| `telegram.exe` | `17_telegram` |
| `teams.exe`, `ms-teams.exe` | `18_teams` |
| `zoom.exe` | `19_zoom` |
| `code.exe` | `20_vscode` |
| `windowsterminal.exe` | `21_terminal` |
| `githubdesktop.exe` | `22_github` |
| `spotify.exe` | `24_spotify` |
| `vlc.exe` | `25_vlc` |

Las asociaciones que solo se probaron con identidades simuladas no se declaran como validación de aplicaciones reales. Solo Brave tiene actualmente un PNG app-específico disponible en los recursos ensamblados locales. Calculadora, Bloc de notas y Explorador usan los iconos integrados de sus lanzadores y alias de grupos ya probados. Los demás candidatos permanecen en fallback de Windows porque sus PNG no se han agregado al ensamblado; los AUMID de paquetes no se adivinan. Chrome, Edge/WebView2, procesos de UWP alojados, PDF genérico, aplicaciones web/PWA y procesos auxiliares quedan pendientes hasta obtener identidad específica verificable.

El catálogo app-específico decodifica la imagen bajo demanda en la primera solicitud de identidad reconocida y conserva el buffer BGRA administrado durante la vida del catálogo. No precarga las 48 imágenes ni crea bitmaps en cada repintado; cada bitmap renderizado sigue perteneciendo al control llamador y se libera al sustituirse/cerrarse. Los PNG de las asociaciones pendientes no se incluyeron en `FloatingDock.csproj`; por ello, un recurso ausente sigue usando el icono de Windows.

### Pruebas de asociaciones y derechos

Se agregaron pruebas deterministas de los basenames exactos, procesos no asociados, nombre de título engañoso, grupo con procesos incompatibles, AppUserModelId no documentado y recurso no integrado. Brave y los lanzadores integrados se verifican mediante controles y grupos simulados; no se inició Word, Firefox ni otra aplicación externa durante esta validación. La prioridad personalizada del perfil/tema y el fallback permanecen en las pruebas existentes.

Resultados tras preparar el catálogo: Release x64, 11 proyectos, 0 errores y 0 advertencias; Fase 0 13/13; Fase 1 31 grupos; `--visual` PASS; `--grouping` 15 escenarios PASS; `--resource-smoke` 6 escenarios PASS. `--dock-smoke` y `--group-smoke` pasaron sus pruebas simuladas de perfil/grupo/iconos, pero la superficie real y GroupAccessibility quedaron BLOCKED por la taskbar/primer plano (`SetForegroundWindow=False`, MSAA `Focusable`). No se modificó el estado real de audio o red. No hay nueva medición de memoria: el proceso autónomo no estaba disponible y no se inició una segunda instancia.

Pendientes antes de distribuir cualquiera de los PNG nuevos: verificar términos aplicables de Gemini Apps y derechos de terceros; identificar logos que requieran autorización o atribución; documentar permisos por recurso. La procedencia Gemini comunicada por el usuario no resuelve por sí sola esos puntos. No se creó licencia nueva ni se cambió `THIRD_PARTY_NOTICES.md`.

Sin commit ni push. Los paquetes originales permanecen intactos y fuera del índice; `main` no se modificó.

## Medición de rendimiento y estabilidad (4 de diciembre de 2026)

**Nota de actualización:** la autorización controlada se recibió y la instancia propia se inició posteriormente; véase «Prueba controlada de rendimiento en Windows» al final de este documento. Las frases de esta sección que indicaban que no se había iniciado el proceso describen el estado previo a esa autorización y ya no son el resultado final.

### Configuración comprobada

- Windows `10.0.26200.0`, sistema y proceso x64.
- SDK portátil .NET `10.0.404`.
- Compilación aislada: `dotnet build TaskbarStudio.slnx -c Release -p:PlatformTarget=x64`.
- Resultado: 11 proyectos, 0 errores y 0 advertencias. Ejecutable: `directorio temporal local aislado`; cabecera PE `HWND propio` (AMD64). `FloatingDock.dll` y el runtimeconfig también están presentes.
- El ensamblado contiene 21 recursos: icono de aplicación, seis recursos base de respaldo, seis imágenes de barra, tres imágenes de lanzador y cinco estados de volumen.

### Medición del proceso autónomo

No se encontró ningún proceso `FloatingDock.exe` activo al preparar la prueba. No se lanzaron instancias ni se obtuvieron muestras de CPU, Private Bytes, Working Set, handles, objetos GDI/USER, hilos o tiempo de arranque; los resultados de esos contadores quedan **BLOCKED**, no estimados. Tampoco se midieron interacción, cambio de tema, grupos, apertura de audio/conexiones, reposo posterior ni cierre limpio del proceso.

Se comprobó el aislamiento antes de iniciar la interfaz: establecer `LOCALAPPDATA` en una carpeta temporal dentro del proceso de PowerShell no cambia `Environment.GetFolderPath(LocalApplicationData)`, que sigue señalando el perfil actual. Como `FloatingDock.exe` no tiene parámetro para usar otro almacén y el entorno no ofrece un perfil Windows aislado, iniciar o cambiar tema/modo/paneles podría utilizar datos y preferencias del usuario. Se solicitó autorización para una prueba gráfica controlada; hasta recibirla, las mediciones interactivas siguen BLOCKED. No se cerró ni alteró una instancia del usuario.

### Revisión estática de recursos

La inspección del código confirma que el catálogo decodifica al inicio seis imágenes de dock, dos iconos integrados de lanzador y cinco fotogramas de volumen. Los iconos específicos de aplicaciones se resuelven/cargan bajo demanda; el buffer decodificado se conserva en el catálogo y los bitmaps renderizados pertenecen a los controles. `BarButton.ReplaceImage` y los elementos de grupo liberan la imagen sustituida; las pruebas existentes cubren reemplazo y cierre. Esta revisión no equivale a una medición de memoria ni demuestra ausencia de fugas. No se observó una regresión estática que justifique cambiar producción.

### Comparación y recomendaciones

No se realizó comparación contra `8d5f65e`: no hubo una instancia comparable del commit base con el mismo perfil, DPI, pantalla y secuencia interactiva. Para completar la medición hace falta una sesión autorizada con una instancia propia en FloatingDock, recopilar muestras temporizadas en reposo e interacción y cerrar solo esa instancia. Para AppBar, el Shell debe estar disponible y la reserva se debe validar por separado. Si se autoriza la interacción, cambiar el tema y abrir/cerrar los paneles, pero no alterar volumen ni conectividad reales. Repetir periodos de reposo antes/después y varias aperturas/cierres; una observación corta no basta para concluir que hay o no hay fugas.

No se modificó código de producción ni se ejecutaron pruebas nuevas en esta medición. Estado de Git, recursos y ausencia de publicación permanecen como en la sección anterior; no hubo commit ni push.

## Prueba controlada de rendimiento en Windows (4 de diciembre de 2026)

### Autorización y preparación

El propietario autorizó iniciar instancias propias y medirlas en su sesión, con la condición de no tocar preferencias importantes, volumen, conectividad, Explorer ni la barra original. Antes de iniciar no había procesos `FloatingDock.exe`. Se utilizó el Release x64 aislado indicado arriba: .NET SDK 10.0.404, 11 proyectos, 0 errores/advertencias, ejecutable AMD64 y 21 recursos manifest presentes.

La revisión del flujo de inicio muestra que `LoadActive`, `ThemeCatalog.Resolve` y la sesión de perfiles leen el almacén; no llaman a `ProfileStore.Apply`. No se abrió el editor de perfiles/tema ni se alteró una preferencia. Audio solo se observó mediante el servicio existente y conectividad mediante sus callbacks; no se cambió volumen ni red. AppBar no fue activada. El proceso propio inició con PID **32296** a las 21:11:21 hora local.

### Hallazgo de visibilidad

La consulta inicial del proceso encontró un `MainWindowHandle` no nulo. En las observaciones posteriores el PID seguía activo y respondía, pero `MainWindowHandle` era cero y `EnumWindows` no encontró ninguna ventana propiedad del proceso; solo se observó otra ventana del escritorio, que no se inspeccionó ni manipuló. No se pudo determinar si el dock se ocultó, si el entorno dejó de exponer su ventana o si hubo otra transición. Por esta razón no se consideró que la aplicación gráfica permaneciera en superficie visible y **no se realizaron clics, navegación ni apertura de paneles**.

### Muestras puntuales del proceso

Las lecturas fueron instantáneas y no una serie con intervalos regulares; se muestran como tales, sin promedios ni máximos de fase:

| Momento de observación | CPU acumulada | Private Bytes | Working Set | Handles | GDI | USER | Hilos | Estado de ventana |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| Primera lectura tras aparecer un handle principal | 1,02 s | 21.688.320 B (20,68 MiB) | 74.293.248 B (70,86 MiB) | 494 | No capturado | No capturado | 24 | Se había observado handle no nulo; no se capturó pantalla. |
| Lectura posterior | 1,75 s | 22,46 MiB | 74,58 MiB | 486 | 29 | 42 | 16 | Después no quedó una ventana enumerada. |
| Última lectura antes del cierre | 2,48 s | 24.432.640 B (23,26 MiB) | 82.833.408 B (78,96 MiB) | 515 | No capturado | No capturado | 16 | PID respondía, pero `MainWindowHandle=0`. |

El contador acumulado de CPU llegó a 2,62 s antes del cierre. No se derivó porcentaje medio: no hay marcas temporales sincronizadas para cada muestra y el proceso no mantuvo una ventana observable. Los valores puntuales no permiten inferir una fuga ni un comportamiento estable de reposo.

### Escenarios solicitados

| Escenario | Resultado | Motivo |
| --- | --- | --- |
| A — Arranque | BLOCKED como tiempo de inicio visible | El proceso inició y llegó a reportar un handle, pero el intervalo de la herramienta hasta observarlo fue aproximadamente 25,7 s e incluye la detección del handle; no se confirmó el primer frame ni se obtuvo captura, así que no se presenta como tiempo de aparición del dock. |
| B — Reposo de cinco minutos | BLOCKED | No se mantuvo una superficie visible ni se guardó muestreo periódico durante cinco minutos. |
| C — Interacciones | BLOCKED | No hubo ventana propia visible que permitiera Tab, flechas, hover, tooltips o abrir/cerrar paneles de forma controlada. No se cambiaron red ni volumen. |
| D — Estabilidad de diez minutos | BLOCKED | Las instantáneas separadas no constituyen una serie de diez minutos; no se concluye presencia ni ausencia de fugas. |
| E — Cierre | Proceso terminado; cierre normal de formulario no confirmado | `CloseMainWindow()` no pudo enviar cierre porque el PID ya no exponía ventana principal. Se envió `WM_QUIT` al hilo principal de la instancia propia con llamada autorizada fuera del sandbox; el proceso terminó. No se pudo verificar `FormClosing`/`Dispose` ni contadores GDI/USER posteriores al cierre. No se registró una reserva AppBar ni se iniciaron procesos de aplicación adicionales durante la prueba. |

### Comparación, estabilidad y conclusión

No se compiló ni ejecutó la base `8d5f65e` en esta sesión: faltó una ventana controlable para igualar tema, DPI, resolución e interacciones. No hay comparación válida. Las muestras mostraron variación de memoria y handles mientras el estado de ventana cambiaba/desaparecía; no son evidencia suficiente para diagnosticar fuga o consumo excesivo.

La prueba real quedó limitada por el comportamiento de visibilidad de la instancia en este entorno. Para cerrar el análisis hace falta repetirla cuando el dock permanezca visible, con la misma build, DPI y resolución, y recoger muestras periódicas; solo entonces se podrán completar CPU de reposo/interacción, cinco minutos de reposo, diez minutos de estabilidad, memoria y recursos GDI/USER. No se alteró producción ni se repitieron suites porque el código no cambió. La única modificación de esta prueba fue esta documentación. Sin commit ni push.

## Diagnóstico de observabilidad y rendimiento (2.6B.10, 4 de diciembre de 2026)

### Causa y evidencia de ventana

Se inició una única instancia Release aislada, PID de prueba, a las 21:26:25 hora local. No se encontró otra instancia de `FloatingDock.exe` antes del arranque. La consulta directa del HWND que devolvía `Process.MainWindowHandle` confirmó:

| Dato | Resultado |
| --- | --- |
| HWND principal | `HWND propio`, propiedad del PID de prueba |
| `IsWindow` / `IsWindowVisible` | `true` / `true` |
| Estado | no minimizada, no maximizada |
| Rectángulo Win32 | `(475,775)-(1108,854)`; dentro de la pantalla observada de `1536 × 864` |
| DPI de ventana | `120` (125 %) |
| Respuesta del proceso | Responding |

La enumeración por hilo halló el mismo HWND principal y varias ventanas auxiliares ocultas, entre ellas la ventana de notificación; por ello la presencia de una ventana auxiliar no se debe interpretar como que el formulario desapareció. En una comprobación previa, la enumeración global usada por el medidor no devolvió el HWND principal, aunque `MainWindowHandle` sí lo devolvía. La causa exacta de esa discrepancia de enumeración anterior no quedó establecida; no prueba una ruta de ocultamiento de producción.

La evidencia decisiva para esta ejecución fue la captura de pantalla limitada al rectángulo del HWND: los píxeles mostraron la consola del propio entorno de medición, no el dock. `WindowFromPoint` en el centro del rectángulo devolvió un HWND de otro PID. No se consultó su título ni se manipuló esa ventana. Así, `IsWindowVisible=true` significaba que la ventana tenía estilo visible, pero no que estuviera expuesta al usuario. **La falta de observabilidad de esta sesión fue causada por la obstrucción de la consola de medición; no se reprodujo que FloatingDock ocultara o destruyera su formulario.** La observación del PID de prueba de la sesión anterior no puede atribuirse retroactivamente a esta causa con certeza.

No se añadió instrumentación al código de producción. La revisión encontró rutas explícitas para ocultar el formulario únicamente mediante «Ocultar dock» en el menú de bandeja, y para volver a mostrarlo desde esa misma bandeja. En la instancia de prueba no se usó esa acción, no se activó AppBar ni se cambió el perfil. El HWND principal permaneció válido y visible durante el diagnóstico. No hay evidencia que justifique una corrección de producción.

### Cierre normal de la instancia

Se publicó `WM_CLOSE` únicamente al HWND propio; `PostMessage` devolvió `true` y el proceso de prueba ya no existía cuatro segundos después. Este es el mensaje normal de cierre que Windows Forms procesa como `Form.Close`, a diferencia del `WM_QUIT` por hilo empleado para terminar el PID de prueba en la prueba anterior. No se instrumentaron los eventos `FormClosing`, `FormClosed` o `Dispose`, así que su ejecución no se afirma como observada directamente. No quedó otra instancia de `FloatingDock.exe` activa. Las pruebas de ciclo de vida reportadas abajo ejercitan el cierre y liberación en el arnés.

### Compilación y suites

Se volvió a compilar sin cambios de código:

```text
dotnet build TaskbarStudio.slnx -c Release -p:PlatformTarget=x64
SDK 10.0.404; 11 proyectos; 0 errores; 0 advertencias; 38,78 s.
```

Resultados de las suites ejecutadas con los binarios recién compilados:

| Suite / comando | Resultado | Detalle |
| --- | --- | --- |
| `Phase1.Tests.dll --resource-smoke` | PASS, salida 0 | 6 comprobaciones; incluye cancelación de acción pendiente al cerrar y liberación/seguimiento. |
| `Phase1.Tests.dll --visual` | PASS, salida 0 | 2 comprobaciones de recursos, temas, grupos, modos, foco, DPI y disposición; son pruebas gráficas del arnés, no captura física del Shell. |
| `Phase1.Tests.dll --dock-smoke` | PARCIAL/BLOCKED, salida 2 | 4 pruebas PASS (selección/reapertura, perfiles, iconos y ventanas/cierre); 1 prueba BLOCKED: `Windows taskbar unavailable.` |
| `Phase1.Tests.dll --group-smoke` | PARCIAL/BLOCKED, salida 2 | 4 pruebas PASS; accesibilidad BLOCKED porque `SetForegroundWindow=False`; superficie flotante BLOCKED por `Windows taskbar unavailable.` |

No hubo FAIL de aserción en estas suites. Los bloqueos no se cuentan como aprobados. `WindowFromPoint` probó que el entorno de comandos cubría el rectángulo, de modo que no se hicieron clics, navegación ni apertura de controles sobre una instancia no observable.

### Mediciones y limitaciones

Las lecturas del proceso durante el diagnóstico fueron instantáneas, no un muestreo de rendimiento: CPU acumulada `1,125 s`, memoria privada `22.847.488 B` (≈ `21,79 MiB`), working set `76.054.528 B` (≈ `72,51 MiB`), `477` handles y ventana a `120 DPI`. No se registraron GDI/USER, promedio o máximo de CPU por intervalo, ni series temporales. Estos valores de una sola observación no representan reposo ni estabilidad.

Se marcaron BLOCKED, sin promediar ni extrapolar:

- Inicio hasta primer fotograma realmente expuesto.
- Reposo de cinco minutos e interacciones controladas.
- Estabilidad de diez minutos.
- Cierre y contadores posteriores de GDI/USER.
- Comparación con `8d5f65e` bajo condiciones equivalentes.

La prueba se detuvo después de comprobar que la consola ocultaba el dock. No se intentó subir la ventana al primer plano ni mover otras ventanas. Para medir rendimiento con evidencia visual, hace falta iniciar el monitor de contadores sin una consola que cubra la cápsula (por ejemplo, un recolector oculto y una verificación de pantalla separada), registrar la primera presentación y repetir las muestras de 5 y 10 minutos. No cambiar volumen, conectividad ni preferencias durante esa sesión.

No se hicieron cambios de producción. `git diff --check` terminó sin errores de whitespace; Git conserva advertencias LF/CRLF en archivos locales preexistentes. Rama `feature/phase-1-foundation`, HEAD `8d5f65e39c1bac7fdba7499dcb0ef643baec6454`; `main` continúa en `5fce2429e42a9abec072d2b1f5cca0ae03aba7d8`. No se creó commit ni se hizo push. El árbol sigue con los cambios locales de las iteraciones 2.6B y documentación no publicada.

### Medición reanudada con recolector oculto (4 de diciembre de 2026)

La autorización permitió repetir el escenario con una instancia propia y un recolector Win32/WinForms temporal sin ventana de consola. El recolector guardó una línea JSON por intervalo en `directorio temporal local aislado`, y eventos en `events.jsonl`.

**Prueba de exposición:** PID de prueba; HWND principal propio, obtenido tras enumerar los HWND de los hilos del PID y corroborado con `Process.MainWindowHandle`. La primera comprobación positiva se registró a los `0,869 s` del inicio del proceso; es el momento de verificación por sondeo, no el instante exacto del primer píxel. `IsWindow` e `IsWindowVisible` fueron verdaderos; rectángulo `(526,775)-(1059,854)` dentro de la pantalla `1536 × 864`; DPI HWND `120` (125 %), sin indicación de ventana oculta por DWM. Los cinco puntos representativos del dock apuntaron al PID medido antes del muestreo y los cinco siguieron perteneciendo al proceso en las 180 muestras. No se consultaron títulos de otras ventanas ni se manipuló ninguna.

La captura de pantalla desde el recolector devolvió `Win32Exception: Controlador no válido`; no se usa como evidencia visual. La exposición se confirmó mediante HWND, rectángulo en monitor, visibilidad Win32, estado DWM y `WindowFromPoint` en cinco posiciones.

Se tomaron 180 muestras a intervalos de 5 s: 60 en reposo (≈5 min) y 120 de estabilidad (≈10 min). El porcentaje de CPU se normalizó respecto de los 16 procesadores lógicos del equipo. Valores por fase:

| Fase / métrica | Mínimo | Promedio | Máximo |
| --- | ---: | ---: | ---: |
| Reposo — CPU total de máquina atribuible al proceso | 0,000 % | 0,015 % | 0,370 % |
| Reposo — memoria privada | 21,379 MiB | 21,461 MiB | 21,785 MiB |
| Reposo — Working Set | 70,113 MiB | 70,251 MiB | 70,641 MiB |
| Reposo — handles | 470 | 472,450 | 481 |
| Reposo — GDI | 29 | 29 | 29 |
| Reposo — USER | 41 | 41,100 | 43 |
| Reposo — hilos | 13 | 14,867 | 22 |
| Estabilidad — CPU total de máquina atribuible al proceso | 0,000 % | 0,008 % | 0,291 % |
| Estabilidad — memoria privada | 21,527 MiB | 22,092 MiB | 22,309 MiB |
| Estabilidad — Working Set | 68,887 MiB | 69,612 MiB | 70,766 MiB |
| Estabilidad — handles | 470 | 478,075 | 486 |
| Estabilidad — GDI | 29 | 29 | 29 |
| Estabilidad — USER | 41 | 41,942 | 43 |
| Estabilidad — hilos | 13 | 14,292 | 18 |

Las series mantuvieron exposición en las 180 muestras. La memoria privada y los handles variaron durante la observación; esta prueba acotada no demuestra ni descarta fugas. No se calculó una comparación con la base publicada.

**Interacciones:** BLOCKED. Se intentó preparar automatización accesible en el recolector temporal, pero el SDK portátil .NET 10.0.404 carece de las referencias WPF/UI Automation que ese mecanismo requiere. Para no forzar primer plano, mover el cursor global ni cambiar volumen o conectividad, no se abrió ningún panel. La métrica de interacción y el pico asociado quedan pendientes.

**Cierre:** el recolector publicó `WM_CLOSE` al HWND principal propio; `PostMessage=true` y registró `exited=true`. El proceso `FloatingDock.exe` ya no está activo. No se instrumentaron individualmente los eventos `FormClosing`, `FormClosed` y `Dispose`; la salida del proceso y el cierre normal por `WM_CLOSE` sí quedaron registrados.

Esta medición sustituye los bloqueos previos de reposo de cinco minutos y estabilidad de diez minutos para esta ejecución; no sustituye el escenario de interacción. No se modificó código de producción, perfiles, audio, red, AppBar ni Explorer. No se hizo commit ni push.

### Interacciones seguras reanudadas (5 de diciembre de 2026)

Para completar el escenario pendiente se reutilizó el ejecutable Release x64 aislado compilado el 4 de diciembre con .NET SDK 10.0.404. Ese ejecutable era posterior a las últimas modificaciones de los archivos de código y no hubo cambios de producción desde entonces, por lo que no fue necesario recompilar. La automatización se ejecutó con Windows PowerShell/.NET Framework y UI Automation del sistema, en un proceso auxiliar oculto; no se usaron las referencias WPF que faltaban en el SDK portátil.

La instancia de interacción fue PID de prueba, HWND `HWND propio`, en el rectángulo `(526,775)-(1059,854)`, pantalla `1536 × 864`, DPI `120` (125 %). Los cinco puntos de exposición pertenecían al PID. Los botones accesibles con AutomationId `audio` y `connections` abrieron sus paneles; la segunda invocación de cada botón los cerró. UI Automation confirmó una ventana visible propia al abrir y ninguna ventana secundaria visible tras cerrar. No se llamó a `SetForegroundWindow`, no se movió el cursor y no se tocó el control de volumen ni una acción de conexión.

| Interacción | Resultado | Duración del evento | CPU de proceso | CPU promedio normalizada a 16 CPU lógicas | Private Bytes al final | Working Set al final | Handles | GDI / USER | Hilos |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Abrir Audio | PASS | 4,25 s | 1,453 s | 2,139 % | 20,684 MiB | 65,984 MiB | 461 | 43 / 62 | 21 |
| Cerrar Audio | PASS | 4,54 s | 0,500 s | 0,689 % | 22,781 MiB | 76,645 MiB | 530 | 39 / 51 | 24 |
| Abrir Conexiones | PASS | 4,20 s | 1,938 s | 2,883 % | 22,781 MiB | 76,645 MiB | 530 | 53 / 70 | 24 |
| Cerrar Conexiones | PASS | 4,63 s | 0,906 s | 1,224 % | 25,938 MiB | 82,145 MiB | 534 | 50 / 51 | 23 |

En los cinco intervalos de un segundo observados con Audio abierto, CPU normalizada fue 0,000–0,094 % (promedio 0,069 %); con Conexiones abierto fue 0 % a la resolución de `TotalProcessorTime` en esos cinco intervalos. Los eventos de apertura incluyen inicialización de los paneles/servicios y son ventanas cortas, no máximos de larga duración. Los contadores de memoria, USER y handles fueron mayores al final de esta única secuencia de apertura/cierre; esto no demuestra una fuga ni permite distinguir recursos retenidos por diseño de una acumulación. Haría falta repetir ciclos y muestrear un periodo de recuperación si se requiere diagnosticar liberación acumulativa.

El recolector publicó `WM_CLOSE` a la ventana principal propia; `PostMessage=true` y proceso de prueba finalizado (`exited=true`). No queda un proceso de prueba activo. La captura mediante `CopyFromScreen` sigue sin estar disponible en el recolector oculto por `Win32Exception: Controlador no válido`; la prueba de exposición se basó en HWND, rectángulo y cinco comprobaciones `WindowFromPoint`.

Con esta ejecución, los escenarios disponibles quedan así: reposo 5 min y estabilidad 10 min medidos en 2.6B.10 el 4 de diciembre; apertura/cierre de paneles Audio y Conexiones medidos el 5 de diciembre; cambio de tema/perfil, navegación de teclado, hover/tooltips y comparación con el commit base no incluidos en esta medición. No se cambiaron preferencias ni se alteró producción. No hubo commit ni push.

## Cierre de 2.6B: catálogo reproducible de iconos (5 de diciembre de 2026)

### Resultado y estado previo

Se conservó la rama `feature/phase-1-foundation`, HEAD `8d5f65e39c1bac7fdba7499dcb0ef643baec6454`, el índice limpio y todos los cambios locales acumulados. `main` sigue en `5fce2429e42a9abec072d2b1f5cca0ae03aba7d8`. No hay commit ni push. La evaluación exploratoria de rendimiento ya estaba concluida: 180 muestras en reposo/estabilidad; CPU media normalizada 0,015 % y 0,008 %; memoria privada media 21,461 MiB y 22,092 MiB; GDI estable en 29; Audio y Conexiones PASS con UI Automation. No se repitió esa auditoría.

### Catálogo y reproducibilidad

Se inventariaron los 61 PNG locales: 16 de barra, 32 de aplicaciones y 13 de volumen. Todos son 256×256 con transparencia; no se encontraron duplicados SHA-256 exactos dentro de los paquetes. El inventario por archivo, función, identidad candidata, posible marca, uso y estado de distribución está en [CATALOGO-ICONOS-2.6B.md](CATALOGO-ICONOS-2.6B.md). Se conservaron los paquetes y sus SVG/ICO originales sin alteraciones. Los SVG/ICO no son necesarios para el renderizado PNG de esta iteración.

`src/FloatingDock/FloatingDock.csproj` ahora ofrece dos modos explícitos:

- `-p:IconCatalogMode=LocalFull`: requiere los paquetes locales y comprueba exactamente 16/32/13 PNG. Incrusta los 61 recursos; el código sigue decodificando bajo demanda los iconos de aplicaciones y no precarga todos los PNG.
- `-p:IconCatalogMode=PublicFallback`: modo predeterminado. Compila solo con los seis recursos de respaldo que ya están versionados y no incorpora imágenes locales con distribución pendiente. Esta versión usa iconos/fallbacks distintos y no es visualmente equivalente a `LocalFull`.

Se eliminó el filtro silencioso `Exists()` que permitía omitir archivos seleccionados. La compilación falla si faltan los seis recursos de respaldo, si un modo no es válido, o si los paquetes `LocalFull` no están completos o contienen cantidades inesperadas. Las rutas son relativas al proyecto y no dependen de TEMP ni de carpetas personales.

La prueba `--catalog-resource-smoke` confirma el modo de recursos en el ensamblado, verifica los seis recursos de respaldo y renderiza los controles y el volumen con el catálogo cargado. En `LocalFull` también comprueba el icono integrado de Bloc de notas; en `PublicFallback` verifica su fallback sin paquete local. `--visual` valida el catálogo completo o el modo fallback explícito: en `PublicFallback`, el altavoz genérico no codifica los niveles 20/50/85 por separado, aunque volumen 0, mute, estado desconocido y dispositivo ausente conservan marcas visibles distintas. La caché y la propiedad/liberación de bitmaps siguen usando el mecanismo existente; las asociaciones de aplicaciones continúan bajo identidad ejecutable exacta y los grupos mixtos o desconocidos conservan el fallback. Se mantiene la prioridad perfil > tema > integrado > Windows. Las asociaciones implementadas y las aplicaciones deliberadamente ambiguas están enumeradas en el inventario.

### Compilación y regresión

SDK portátil .NET 10.0.404, Release x64, salida aislada localmente:

| Variante / comprobación | Resultado |
|---|---|
| `dotnet build TaskbarStudio.slnx -c Release -p:PlatformTarget=x64 -p:IconCatalogMode=LocalFull --artifacts-path <temp>\local-full` | PASS, 11 proyectos, 0 errores, 0 advertencias |
| `Phase1.Tests.dll --catalog-resource-smoke` contra `LocalFull` | PASS, 16/32/13 |
| `Phase1.Tests.dll --visual` contra `LocalFull` | PASS, recursos, fallbacks, alpha, contraste, DPI, grupos, modos, foco y liberación |
| `Phase1.Tests.dll --resource-smoke` contra `LocalFull` | PASS, 6 comprobaciones |
| `Phase1.Tests.dll --grouping` contra `LocalFull` | PASS, 15 comprobaciones |
| Release x64 desde una copia fuente sin `.git`, `bin/obj` ni los dos paquetes locales, modo `PublicFallback` | PASS, 11 proyectos, 0 errores, 0 advertencias |
| `Phase1.Tests.dll --catalog-resource-smoke` contra `PublicFallback` | PASS, 0/0/0 recursos pendientes y seis recursos publicados presentes |

La copia de prueba de `PublicFallback` se produjo desde el árbol actual para excluir explícitamente los paquetes no autorizados; no es un checkout de un commit remoto limpio porque los cambios 2.6B todavía no están publicados. Por ello verifica independencia de rutas y assets pendientes, no reproduce un clon de GitHub byte por byte. La compilación pública es funcional, pero su apariencia no equivale a la local completa.

Durante la primera ejecución visual falló una aserción antigua que esperaba que Word careciera de recurso integrado. Al incrustar el catálogo completo, esa expectativa dejó de corresponder al modo `LocalFull`; se ajustó la prueba para exigir el recurso mapeado exacto y conservar la expectativa de fallback para identidades desconocidas/grupos mixtos. Las suites afectadas volvieron a pasar.

No se repitieron suites ajenas al cambio (audio, red, Shell/AppBar o rendimiento). La verificación de agrupación es simulada/determinista; no constituye validación de aplicaciones reales. Las pruebas de escritorio manuales aprobadas para 2.6B.9 (6/6) y la medición exploratoria previa se conservan como evidencia histórica, no como resultados de esta compilación nueva.

### Procedencia, derechos y bloqueos antes de publicar

El propietario confirmó que los diseños se generaron mediante Google Gemini y fueron dirigidos/seleccionados por él. La procedencia no confirma por sí sola los permisos de redistribución ni resuelve los derechos de marcas de terceros. El inventario marca todos los recursos de ambos paquetes como **pendientes de revisión de distribución**, con posibles marcas señaladas. No se añadió licencia ni atribución que atribuya permisos no verificados; `THIRD_PARTY_NOTICES.md` no se modificó.

Los paquetes adicionales siguen sin seguimiento y no deben agregarse al repositorio ni a binarios públicos hasta resolver la revisión de derechos. `PublicFallback` permite compilar sin ellos, pero presenta una experiencia gráfica diferente. Antes de cerrar/publicar el catálogo completo se necesita autorización de distribución suficientemente documentada para los recursos que se incluirían, o una selección autorizada con su manifest actualizado. No se hizo commit ni push.

### Preparación del contenido público (5 de diciembre de 2026)

Se preparó el índice mediante adición selectiva de 34 rutas: código del dock y del catálogo, temas, pruebas y los dos documentos de 2.6B. Los 183 archivos de los paquetes gráficos locales y las 28 capturas del harness quedaron fuera del índice. Las capturas se conservaron en el árbol local; se revisaron y excluyeron porque muestran iconografía cuya distribución sigue pendiente. No se enlazan desde esta versión del informe. Las representaciones de AppBar en el harness son simuladas, no capturas de una reserva real de Explorer/Shell.

La copia de verificación se construyó con el contenido de `HEAD` más el parche binario del índice, sin copiar archivos no rastreados. No contenía `docs/assets/` ni los paquetes gráficos locales. Desde esa copia, SDK .NET 10.0.404, `PublicFallback`, Release x64: **11 proyectos, 0 errores, 0 advertencias**. Pasaron `--catalog-resource-smoke` (0/0/0 recursos pendientes), `--visual` (ambos temas/modos del harness; fallback genérico de volumen descrito arriba), `--resource-smoke` (6 casos) y `--grouping` (15 casos). En el árbol local con los paquetes presentes, `LocalFull` también compiló con 11 proyectos, 0 errores y 0 advertencias; `--catalog-resource-smoke` confirmó 16/32/13 y `--visual` pasó. Estas dos variantes no son visualmente equivalentes.

El informe y el inventario identifican que el propietario indicó generación con Google Gemini, pero la revisión de derechos de redistribución y de marcas sigue pendiente para los 61 PNG nuevos. Ninguno se incluyó en la preparación pública. Las comprobaciones que requieren activación de primer plano o un AppBar real del Shell permanecen BLOCKED según las ejecuciones históricas; no se convierten aquí en PASS. Las mediciones de rendimiento citadas son exploratorias, no una comparación controlada para esta preparación. El índice queda listo para revisión; no se creó commit ni se realizó push.
