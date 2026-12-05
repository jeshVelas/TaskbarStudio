# Iteración 2.6C — Presentación de paneles secundarios y cierre

Base publicada: `6ad4503c41106a383d45afa9a0b1487b32d687fb` (2.6B). Rama de preparación: `feature/phase-1-foundation`. Fecha del cierre: 5 de diciembre de 2026.

## Aprobaciones manuales

| Subiteración | Aprobación comunicada por el propietario |
|---|---|
| 2.6C.1 — Base visual y Búsqueda | 12/12 |
| 2.6C.1b — Brave y Minimal Light | 8/8 |
| 2.6C.2 — Audio y Conexiones | 12/12 |
| 2.6C.3 — Perfiles, Configuración y Calendario | 18/18 |

Todas las comprobaciones manuales reportadas están aprobadas, sin observaciones finales. Estas aprobaciones cierran la revisión funcional de 2.6C. Los límites del harness descritos abajo se conservan como límites de cobertura automatizada.

## Alcance y funcionalidades conservadas

Se unifica la presentación de los paneles secundarios mediante controles WinForms y `PanelPresentation`. Se conservan las tres cápsulas, acciones, foco aprobado e indicadores del dock, seguimiento y agrupación de ventanas, servicios de audio/red, protocolo de Búsqueda, perfiles, importaciones y persistencia atómica. No se añaden dependencias, framework visual, animaciones, sondeo continuo, funciones de batería, Bluetooth o notificaciones.

Las pruebas de escritura usan almacenes temporales. No cambian perfiles, preferencias, volumen, redes, hora, fecha ni zona horaria del propietario. Las transiciones AppBar del harness usan un Shell simulado; no modifican Explorer ni la barra original de Windows.

## Auditoría inicial y cambios realizados

| Componente real | Diferencias encontradas y solución de 2.6C |
|---|---|
| Audio | Tabla con filas porcentuales, textos con elipsis y emoji; ahora usa encabezado con altavoz integrado, filas ajustables, mensajes envueltos, separadores, acciones comunes y scroll. Conserva TrackBar, silencio, seguimiento de la salida predeterminada y retorno de foco. No existía selector de salida y no se inventó uno. |
| Conexiones | Estilos locales, botones con foco duplicado y textos específicos; adopta los helpers y el foco nativo de botones, también en la confirmación de cambio de red. Conserva listas owner draw, selección, foco de lista vacía, Ethernet, adaptadores Wi-Fi, permisos y comandos reales. Se reserva la altura efectiva del ComboBox y una fila de lista que evita solapamientos al escalar. |
| Búsqueda | Usa superficie, campo y botones del helper; margen común de 10 DIP. Conserva consultas, validaciones, errores, cancelación asíncrona, Enter/Escape y protocolo de Windows Search. |
| ThemeSettings | Una sola ventana reúne Perfiles, apariencia, accesos, iconos y preferencia de bandeja. Ahora comparte superficies, encabezados, botones, entradas, separadores y scroll, con límite de área de trabajo. La vista previa actualiza el diálogo; el dock y los archivos solo cambian al Aplicar. |
| Crear/renombrar perfiles | El diálogo auxiliar adopta estilos y controles comunes. Se conservan validación, Enter/Escape, selección inicial de texto, confirmación nativa para eliminar y protección del perfil predeterminado. |
| Calendario | Se mantiene MonthCalendar nativo, idioma regional, navegación, selección, marcador de hoy, botón Hoy y Escape. Se añaden encabezado, recurso integrado, separador y espaciado común. Se recalcula el tamaño mínimo nativo tras cambios de fuente/DPI. |
| Configuración de Windows | Es un ContextMenuStrip de páginas reales, no otro formulario. Conserva selección nativa, allowlist, teclado y cancelación del despacho; no se transforma en un panel ficticio. |

`PanelPresentation` compone `StudioStyle`: superficie, tipografía, botones, campos, encabezados, filas, mensajes y separadores. El espaciado base es 10 DIP de contenido y 6 DIP entre filas. WinForms escala las medidas de diseño. El refresco de tema conserva fuentes ya escaladas. Los mensajes de error exponen rol Alert; en Conexiones también se anuncian los resultados finales de una operación.

`PanelArtwork` posee un bitmap del catálogo por encabezado, lo renueva al cambiar tamaño/color o finalizar la carga y lo libera al cerrar. Paint no decodifica imágenes. `InputRow` reserva la altura real de los ComboBox nativos en FlowLayout. Los controles y fuentes nativos conservan accesibilidad y foco; los separadores y encabezados no añaden paradas a Tab. Alto contraste usa colores y estilos del sistema.

En MonthCalendar, `TitleBackColor` también determina la tinta de los días de la semana, como indica la [documentación de Microsoft](https://learn.microsoft.com/en-us/dotnet/desktop/winforms/controls/how-to-change-monthcalendar-control-appearance). La banda de título y sus colores contrastados mantienen legibles el título y los días. La excepción de tema y los mensajes de color afectan únicamente al HWND del calendario.

Se conserva el valor legado `ShowLabels`: el diseño compacto aprobado explica los nombres mediante tooltips y no incorpora un nuevo control que altere las cápsulas. Los MessageBox de eliminación y errores siguen siendo nativos.

## Brave y uniformidad de iconos

La investigación de 2.6C.1a distinguió las compilaciones y recursos efectivamente incrustados. La comprobación posterior encontró una ventana real con AppUserModelId exacto `Brave`; el resolutor anterior solo aceptaba identidades ejecutables. La corrección admite ese AppUserModelId únicamente cuando todos los miembros del grupo pertenecen al proceso `brave`, sin coincidencias por título, prefijos, hosts o grupos mixtos. Se conserva también la resolución por ruta ejecutable y la identidad usada para agrupar.

El tinte compartido se aplica después del escalado bicúbico, conservando el alfa: la aplicación de la matriz durante el escalado podía aclarar píxeles respecto a la tinta solicitada. Minimal Dark conserva `#C2DCF9` y Minimal Light usa `#142438`. No se modifican los PNG ni los colores de iconos explícitos de perfil/tema. La prioridad permanece perfil > tema > catálogo > icono original/alternativa.

La corrección del resolutor no incorpora el PNG de Brave al contenido público. En PublicFallback, si el recurso no está disponible, el grupo conserva su icono original o alternativa.

## Recursos, derechos y variantes de compilación

| Variante | Recursos y comportamiento |
|---|---|
| PublicFallback (predeterminada) | Usa los seis PNG públicos ya presentes en HEAD y alternativas existentes. No necesita los paquetes pendientes. Sus recursos nuevos Taskbar/App/Volume deben contar 0/0/0. |
| LocalFull (solo local) | Incorpora 16 PNG de barra, 32 de aplicaciones y 13 de volumen de los paquetes privados pendientes. El origen contiene 183 archivos PNG/ICO/SVG locales; solo los PNG seleccionados entran en esta variante. |

Se mantienen fuera del índice y de la distribución pública:

- Los 183 archivos de los paquetes locales bajo `src/iconsdesing/Iconos_Wireframe_C2DCF9_PNG_ICO_SVG` y `src/iconsdesing/Secuencia_Volumen_Wireframe_C2DCF9`.
- Las 28 capturas excluidas de 2.6B bajo `docs/assets`.
- Binarios, objetos, logs, preferencias, sondas y capturas nuevas de validación, que se generan fuera del contenido preparado.

Estas rutas identifican exclusiones; no son enlaces a material publicado ni dependencias de PublicFallback. Este informe no incrusta imágenes ni enlaza capturas privadas. La revisión de derechos de los paquetes continúa pendiente. `THIRD_PARTY_NOTICES.md` conserva el aviso existente de Feather Icons sin cambios ni nuevas atribuciones no demostradas.

## Pruebas automatizadas de 2.6C

SDK de validación: **.NET 10.0.404**, configuración **Release x64**, solución de **11 proyectos**. Ambas variantes compilaron con **0 errores y 0 advertencias** antes del cierre.

| Suite | PublicFallback | LocalFull |
|---|---|---|
| `--profiles` | PASS, 14 casos | PASS, 14 casos |
| `--settings-panels` | PASS, 5 suites | PASS, 5 suites |
| `--clock-calendar` | PASS, 4 suites | PASS, 4 suites |
| `--catalog-resource-smoke` | PASS, 0/0/0 | PASS, 16/32/13 |
| `--visual` | PASS, 2 suites | PASS, 2 suites |
| `--resource-smoke` | PASS, 6 casos | PASS, 6 casos |
| `--grouping` | PASS, 15 casos | PASS, 15 casos |
| `--panel-visual` | PASS, 3 suites | PASS, 3 suites |
| `--audio` | PASS, 3 suites | PASS, 3 suites |
| `--connections` | 3 suites PASS; teclado desde dock BLOCKED | 3 suites PASS; teclado desde dock BLOCKED |
| `--system-access` | Protocolo y cancelación PASS; teclado BLOCKED | Protocolo y cancelación PASS; teclado BLOCKED |
| `--windows-settings` | Allowlist y cancelación PASS; teclado de menú BLOCKED | Allowlist y cancelación PASS; teclado de menú BLOCKED |

PASS devuelve código 0, BLOCKED código 2 y FAIL código 1. El ejecutor conserva FAIL sobre BLOCKED y registra las excepciones sin dejarlas como terminaciones sin manejar. La prueba de rechazo de volumen observa la publicación de error en Changed para evitar perder un estado transitorio entre callbacks; no cambia AudioSession.

Las pruebas de perfiles cubren guardado atómico, fallos de reemplazo, recuperación del perfil activo, protección del predeterminado, borradores obsoletos, importaciones, restauración y cancelación. La eliminación de prueba actúa solo sobre el MessageBox del propio proceso y el borrador temporal. La comprobación de iconos incluye reapertura en un proceso independiente. El reloj se prueba con fuentes inyectadas y mediante observación local de solo lectura.

Las pruebas de presentación cubren Dark/Light y DPI simulados 96/120/144/192, textos largos, scroll hasta la última acción, no solapamiento, contraste, controles deshabilitados, mensajes accesibles, teclado y disposición. Se conservan regresiones de Brave, aplicaciones identificadas, lanzadores, grupos, indicadores y foco aprobado del dock. Las capturas se revisaron localmente y no forman parte de la publicación.

En ensayos intermedios se corrigieron aserciones del harness, solapamientos y recortes nativos detectados en capturas. Un ensayo de reapertura agotó su espera de diez segundos; la repetición contra los binarios finales pasó en ambas variantes. Los resultados finales indicados arriba no contienen FAIL.

## Límites de la evidencia

Las guardas de primer plano de los recorridos del dock producen BLOCKED cuando el entorno no consigue activarlo; no se fuerza foreground ni se presenta ese resultado como PASS. Los paneles directos sí tienen pruebas de navegación y foco nativo.

El escalado del harness no equivale a cuatro monitores físicos. Las pruebas automatizadas no acreditan por sí solas Narrador, alto contraste físico, cambios reales de monitor o integración real del Shell. Las aprobaciones manuales del propietario se conservan tal como fueron reportadas, sin inferir cobertura física adicional a partir de una simulación. No se hizo una nueva medición de rendimiento sostenido.

Los derechos pendientes y esas limitaciones de cobertura se documentan; no hay observaciones funcionales finales comunicadas por el propietario.

## Reproducción

Usar el ejecutable dotnet del SDK **10.0.404** (sustituir `dotnet` por su ruta si se utiliza un SDK portátil). Desde una copia limpia del contenido público:

```powershell
$artifacts = Join-Path $env:TEMP 'TaskbarStudio-2.6C-PublicFallback'
dotnet build TaskbarStudio.slnx -c Release -p:PlatformTarget=x64 -p:IconCatalogMode=PublicFallback --artifacts-path $artifacts
dotnet (Join-Path $artifacts 'bin/Phase1.Tests/release/Phase1.Tests.dll') --catalog-resource-smoke
```

Ejecutar las suites de la tabla contra ese mismo directorio de pruebas. Los logs se guardan en un directorio temporal de validación, no en el repositorio.

LocalFull se compila por separado con `-p:IconCatalogMode=LocalFull` y otra salida de artefactos. Requiere los paquetes locales excluidos; desde una copia limpia se pueden indicar sus rutas mediante `PendingArtworkRoot` y `VolumeArtworkFolder`. Esas rutas y los binarios LocalFull no se incorporan al índice ni se redistribuyen como parte de este cambio.

## Preparación pública del cierre

La lista autorizada comprende 16 archivos de texto: siete de producción, ocho de pruebas y este informe. La auditoría compara rama, HEAD, referencia de main, índice, archivos nuevos e ignorados, recursos excluidos y aviso de terceros. Los cambios de producción se limitan a presentación, resolución/tinte de iconos y su adopción en los paneles; las pruebas y documentación corresponden a esas subiteraciones.

La preparación usa git add selectivo. La comprobación pública se realiza en una copia temporal de HEAD más el parche binario del índice, sin copiar el árbol de trabajo completo ni los recursos excluidos. Se compila PublicFallback y se ejecutan las regresiones relevantes contra su DLL. LocalFull se comprueba independientemente, con recursos externos solo para esa compilación privada.

La aprobación de un commit o push queda fuera de esta tarea. HEAD permanece en `6ad4503c41106a383d45afa9a0b1487b32d687fb` y main en `5fce2429e42a9abec072d2b1f5cca0ae03aba7d8`. Se conservan los 211 archivos excluidos fuera del índice y se preparan únicamente los 16 archivos revisados:

```text
docs/ITERACION-2.6C.md
src/FloatingDock/PanelPresentation.cs
src/FloatingDock/AudioPanel.cs
src/FloatingDock/ConnectionsPanel.cs
src/FloatingDock/DocumentSearchForm.cs
src/FloatingDock/ThemeSettings.cs
src/FloatingDock/CalendarPopup.cs
src/FloatingDock/VisualCatalog.cs
tests/Phase1.Tests/Program.cs
tests/Phase1.Tests/AudioSmoke.cs
tests/Phase1.Tests/ConnectionPresentationSmoke.cs
tests/Phase1.Tests/ConnectionsSmoke.cs
tests/Phase1.Tests/VisualCatalogTests.cs
tests/Phase1.Tests/PanelPresentationSmoke.cs
tests/Phase1.Tests/SecondaryPanelsSmoke.cs
tests/Phase1.Tests/SettingsPanelsSmoke.cs
```

## Comprobación reproducible del cierre

La primera copia limpia se construyó desde el archivo de HEAD y la lista selectiva de archivos candidatos. Se comprobó que no contenía los dos paquetes pendientes, `docs/assets` ni `.git`. PublicFallback confirmó su valor predeterminado y compiló los 11 proyectos con SDK 10.0.404, Release x64, cero errores y advertencias. LocalFull compiló los mismos fuentes con otra salida y referencias externas a los paquetes privados, también sin errores ni advertencias; esos paquetes no se copiaron a los fuentes públicos.

| Validación de cierre | Compilación | Regresiones por comando |
|---|---|---|
| PublicFallback, copia limpia candidata | PASS, 11 proyectos, 0 errores/advertencias | 9 PASS, 3 BLOCKED, 0 FAIL |
| LocalFull independiente, fuentes candidatos | PASS, 11 proyectos, 0 errores/advertencias | 9 PASS, 3 BLOCKED, 0 FAIL |

Los doce comandos son los de la tabla de pruebas de 2.6C. Los tres BLOCKED corresponden exclusivamente a los recorridos de primer plano ya descritos. La lectura de recursos confirma 0/0/0 en PublicFallback y 16/32/13 en LocalFull; dentro de cada variante coinciden los DLL de aplicación y pruebas.

Tras la preparación selectiva, la validación pública final vuelve a exportar HEAD más el parche del índice y repite la compilación y esas regresiones sobre esa copia, sin utilizar el árbol de trabajo local. El registro detallado del cierre se conserva fuera del repositorio: inventario, hashes de exclusiones, logs, parche del índice y resultados por comando. Los archivos preparados son texto; no contienen payloads de imágenes pendientes, binarios, secretos o preferencias locales. `THIRD_PARTY_NOTICES.md` y la configuración de recursos del proyecto permanecen idénticos a HEAD.
