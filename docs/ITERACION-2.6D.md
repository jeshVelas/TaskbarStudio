# Iteración 2.6D — Transparencia entre cápsulas

## Estado inicial y auditoría

Base publicada verificada: `8916b9a66a5d2d25d36c5afd4e0f738ed32f80ea`
(`feat: unify secondary panels and fix themed icon rendering`). HEAD local y remoto
coinciden en `feature/phase-1-foundation`. `main` permanece en
`5fce2429e42a9abec072d2b1f5cca0ae03aba7d8`.

## Aprobación manual y cierre

El propietario reportó **14/14 pruebas manuales correctas, sin observaciones**,
y aprobó la Iteración 2.6D para preparar su publicación. Se registran como
comprobados la transparencia visual entre las tres cápsulas, los clics físicos
que llegan al escritorio o ventana situada detrás, el comportamiento de
**Minimal Dark y Minimal Light** y la compatibilidad de Audio, Conexiones,
Búsqueda, Calendario y Configuración/Perfiles.

Esta aprobación procede del propietario y es independiente del harness. Los
resultados automatizados de la entrega se conservan: **61 PASS, 3 BLOCKED y
0 FAIL por variante**. La aprobación física no reclasifica los BLOCKED del
harness como PASS.

El cierre prepara exclusivamente las seis rutas enumeradas abajo. No incorpora
cambios de diseño ni funciones nuevas. **Commit y push siguen pendientes de
autorización de publicación.**

## Auditoría inicial

Antes de modificar código:

- `DockForm` (`Program.cs`) es una única ventana sin marco. Contiene un
  `TableLayoutPanel` y tres `DockCapsule` (búsqueda, aplicaciones y sistema).
- El formulario y el contenedor pintan `StudioStyle.Background`, opaco. Cada
  cápsula pinta `StudioStyle.Surface`, su borde y una región redondeada propia.
  Los márgenes exponen el fondo rectangular del padre, que también recibe clics.
- `BarAppearance.RequestRoundCorners` solo solicita redondear las esquinas
  exteriores mediante DWM; no elimina las separaciones interiores.
- `ApplyTheme`, `ConfigureZoneLayout` y `FitToArea` cambian orientación, dimensiones,
  padding y márgenes según tema/DPI. El modo flotante usa tres columnas; AppBar
  usa tres filas. Los grupos pueden redimensionar la zona de aplicaciones.
- El arrastre captura el ratón desde el agarre y utiliza `DockPlacement`.
  AppBar conserva su registro y reserva rectangular mediante `IAppBarPlatform`.
  Los eventos de pantalla y DPI reposicionan la ventana. No hay transparencia
  global, color clave ni región del formulario en la base.

## Decisión

Recortar la ventana existente con la unión de las tres regiones redondeadas ya
utilizadas por las cápsulas. `Form.Region` aplica una región nativa de ventana:
las separaciones y las esquinas excluidas dejan de ser superficie del dock.
No se cambia el color, radio, borde, icono, indicador ni opacidad de los controles.

Referencias de arquitectura:

- [SetWindowRgn](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowrgn):
  recorte del dibujo y propiedad del HRGN por Windows.
- [Redondeado DWM](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/ui/apply-rounded-corners):
  no sustituye las regiones personalizadas ni produce tres contornos separados.
- [WM_NCHITTEST](https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-nchittest):
  `HTTRANSPARENT` por sí solo limita la búsqueda a ventanas del mismo hilo.
  No resuelve el fondo opaco ni es el mecanismo elegido.

## Implementación

- Nuevo parcial `DockTransparency.cs`: une copias de los contornos de las cápsulas
  trasladados a coordenadas del formulario sin marco. No cambia `DockCapsule`,
  `StudioStyle`, `BarAppearance`, sus colores ni sus dimensiones.
- Actualización por eventos de layout, posición, región y visibilidad. Se conservan
  los eventos existentes de DPI, tema, contenido y reposicionamiento. Si los
  contornos y sus posiciones no cambian, se reutiliza la región del formulario.
- La clave incluye la identidad del contorno: durante un resize el layout puede
  observar el tamaño nuevo antes de que la cápsula reemplace su región anterior.
  La notificación de esa sustitución provoca una segunda actualización correcta.
- Se vuelve a aplicar el recorte al recrear el HWND y se liberan región y
  suscripciones al destruir el dock. WinForms administra el HRGN nativo y desecha
  la región administrada anterior al asignar `Control.Region`.
- `WM_WINDOWPOSCHANGED` generado por actualizar el recorte no se comunica a
  AppBar como un movimiento. El protocolo de reserva y posicionamiento de
  `AppBarSupport` permanece igual.
- No hay ventanas adicionales en producción, timers nuevos, sondeo, cambio de
  opacidad, `TransparencyKey`, estilos layered ni filtros de clics globales.
  El formulario sigue pintando su color aprobado, pero Windows lo recorta a las
  tres islas. Los huecos, padding exterior y esquinas excluidas quedan fuera de
  la región nativa. Los controles conservan sus HWND, hover y tooltips.

## Compatibilidad y riesgos

El modo flotante conserva sus dimensiones, anclaje y arrastre. AppBar conserva
la reserva rectangular existente: este cambio recorta dibujo y área de entrada,
no reduce la franja que el Shell reserva. Las pruebas usan un Shell simulado;
no registran una AppBar real ni cambian Explorer o la barra original.

Los contornos son los mismos que ya recortaban las cápsulas. No se usan colores
clave que puedan eliminar píxeles de iconos o introducir un halo de otro color.
Las regiones nativas tienen un límite de píxeles enteros. La presentación visual
y el compositor forman parte de la aprobación manual reportada. La pista
DWM de redondeado exterior se sustituye, solo en el dock, por estos tres
contornos; las demás ventanas conservan su presentación.

## Pruebas automatizadas

Nuevo comando del harness: `--capsule-transparency`.

1. Lee los HRGN del formulario y de las tres cápsulas mediante `GetWindowRgn`;
   compara su unión con `EqualRgn`, comprueba esquinas, centros, huecos, padding
   y centros de controles con `PtInRegion`. Recorre dos temas, modo flotante y
   AppBar simulado, y 96/120/144/192 DPI mediante mensajes al HWND propio.
   Incluye desplazamiento, cambio de contenido, ocultar/mostrar y ausencia de
   notificaciones de movimiento de AppBar al cambiar solo un contorno.
2. Crea una ventana de fondo de prueba y consulta `WindowFromPoint` en huecos y
   botones. Solo envía mensajes sintéticos a HWND propios y lee píxeles del
   escritorio. Si otra aplicación cubre la prueba, devuelve BLOCKED sin enviarle
   clics. No mueve el cursor ni usa `SendInput`.
3. Comprueba reutilización tras 100 layouts, recreación de HWND, 400 cambios de
   contorno, handles GDI/USER y liberación al cerrar.

Las simulaciones de DPI y Shell no acreditan DPI físico ni interacción física.
Los resultados finales de compilación y regresiones se registran abajo.

### Compilación y resultados finales

SDK verificado: **.NET 10.0.404**. Solución completa de 11 proyectos en Release;
`Directory.Build.props` fija `PlatformTarget=x64` y los ejecutables resultantes
confirman PE AMD64 (`0x8664`). La solución no declara una configuración
`Release|x64`: se usa `-c Release` y la plataforma definida por los proyectos.

```powershell
$dotnet = Join-Path $env:TEMP 'TaskbarStudio-Phase0-SDK10/dotnet.exe'
& $dotnet build TaskbarStudio.slnx -c Release -p:IconCatalogMode=PublicFallback --artifacts-path (Join-Path $env:TEMP 'TBS26D-20261205/PublicFallback') -m:1
& $dotnet build TaskbarStudio.slnx -c Release -p:IconCatalogMode=LocalFull --artifacts-path (Join-Path $env:TEMP 'TBS26D-20261205/LocalFull') -m:1
```

| Variante | Compilación | Catálogo pendiente barra/apps/volumen |
|---|---|---|
| PublicFallback | PASS, 0 errores y 0 advertencias | 0/0/0; recursos públicos y fallback existentes |
| LocalFull | PASS, 0 errores y 0 advertencias | 16/32/13; paquetes privados locales |

Las salidas y objetos están separados por variante bajo `%TEMP%`, fuera del
repositorio. PublicFallback no incorpora los recursos pendientes. LocalFull es
solo para uso y revisión local, sin publicación de esos recursos.

| Comando Phase1.Tests | PublicFallback | LocalFull |
|---|---|---|
| `--capsule-transparency` | 2 PASS, 1 BLOCKED | 2 PASS, 1 BLOCKED |
| `--catalog-resource-smoke` | 1 PASS | 1 PASS |
| `--visual` | 2 PASS | 2 PASS |
| `--resource-smoke` | 6 PASS | 6 PASS |
| `--grouping` | 15 PASS | 15 PASS |
| `--panel-visual` | 3 PASS | 3 PASS |
| `--profiles` | 14 PASS | 14 PASS |
| `--settings-panels` | 5 PASS | 5 PASS |
| `--clock-calendar` | 4 PASS | 4 PASS |
| `--audio` | 3 PASS | 3 PASS |
| `--connections` | 3 PASS, 1 BLOCKED | 3 PASS, 1 BLOCKED |
| `--system-access` (Búsqueda) | 2 PASS, 1 BLOCKED | 2 PASS, 1 BLOCKED |
| `--appbar-mode-smoke` | 1 PASS | 1 PASS |
| **Total por variante** | **61 PASS, 3 BLOCKED, 0 FAIL** | **61 PASS, 3 BLOCKED, 0 FAIL** |

Se ejecutaron 13 comandos por variante (10 PASS y 3 BLOCKED a nivel de comando).
Después del último ajuste que evita notificar AppBar al cambiar el recorte se
recompilaron ambas variantes. En PublicFallback se repitieron solo transparencia,
visual y AppBar; las otras regresiones ya habían pasado con el resto de la
implementación final. LocalFull ejecutó la matriz completa con ese ajuste.

Los dos temas y los cuatro DPI simulados pasan la comparación de contornos
nativos en ambas orientaciones. Reutilización, recreación de HWND y liberación
pasan. En ambas variantes, 400 cambios de contorno mantienen **GDI 45 → 45 y
USER 34 → 34** sin forzar GC. No se introducen repintados o tareas periódicas.

Los tres BLOCKED de cada variante son:

- La prueba de destinos de ratón/composición detectó una ventana del IDE por
  encima de su ventana de fondo. Se detuvo antes de enviar mensajes a cualquier
  HWND ajeno. Por ello no acredita clics al fondo ni píxeles de escritorio.
- Conexiones requiere el dock en primer plano para recorrer su superficie por
  teclado. Windows no otorgó esa activación; no se forzó.
- Búsqueda requiere también primer plano para su recorrido por teclado.

La ejecución inicial dentro del sandbox carecía de acceso a la barra/captura;
las verificaciones anteriores se ejecutaron en el escritorio interactivo con
permiso de la herramienta. Eso sigue siendo un harness, no una prueba física.

Regresiones conservadas: Brave e identificación de aplicaciones, iconos de
Bloc de notas/Calculadora/Explorador, agrupación, indicadores, foco dibujado,
temas, Audio, lógica de Conexiones/Búsqueda, Calendario y Configuración/Perfiles.
Los módulos aprobados de 2.6C y el catálogo no tienen cambios de producción.
Audio y redes utilizan simuladores; perfiles y preferencias usan directorios
temporales. No se modifica el volumen, conexión, fecha/hora, zona horaria ni
configuración real del propietario.

### Archivos y estado Git

Se modifican únicamente estas seis rutas de 2.6D:

- `src/FloatingDock/Program.cs`: integración, recreación de HWND, filtro de
  notificación AppBar y liberación.
- `src/FloatingDock/DockTransparency.cs`: nuevo recorte compartido por las tres
  cápsulas dentro de la ventana existente.
- `tests/Phase1.Tests/Program.cs`: entrada del nuevo grupo de pruebas.
- `tests/Phase1.Tests/CapsuleTransparencySmoke.cs`: nuevas pruebas nativas.
- `tests/Phase1.Tests/DockPositionModeTests.cs`: contador de notificaciones en
  el simulador para verificar que un recorte no se anuncia como movimiento.
- `docs/ITERACION-2.6D.md`: auditoría, implementación, resultados y pendientes.

Tres archivos rastreados modificados y tres nuevos; el cierre prepara
selectivamente **exactamente estas seis rutas**. HEAD y rama permanecen en la
base publicada indicada arriba. `main` intacta.
`git diff --check` y `git diff --cached --check` pasan.

Los **183 recursos gráficos** y las **28 capturas** excluidos se conservan
localmente fuera del índice, con sus **211 SHA-256 sin cambios** respecto al
inicio. No se agregan capturas, binarios, preferencias ni recursos nuevos.
`THIRD_PARTY_NOTICES.md` y el manifiesto de recursos permanecen sin cambios.
Logs detallados, inventarios y resultados JSON quedan bajo
`%TEMP%\TBS26D-20261205`, fuera de Git.

### Procedimiento de verificación del índice para el cierre

Se exporta todo el contenido del índice a una carpeta temporal nueva mediante
`git checkout-index --all --prefix=...`: incluye HEAD más las seis rutas
preparadas, no el resto del árbol de trabajo. Se cotejan sus blobs con el índice
aplicando los filtros Git de cada ruta. Esa copia no contiene `.git`, los dos
paquetes gráficos privados, `docs/assets`, compilaciones ni preferencias locales.

PublicFallback se compila en Release x64 con SDK 10.0.404 desde esa copia y se
ejecutan las regresiones de transparencia/geometría, recursos, presentación,
agrupación, perfiles, configuración, calendario, audio, conexiones, búsqueda y
AppBar simulado. LocalFull se comprueba con una salida independiente y referencias
externas a los dos paquetes privados originales; no se copian a los fuentes
públicos. Los inventarios, logs y resultados de cierre quedan en una carpeta
`%TEMP%\TBS26D-close-*`, fuera del índice.

La preparación usa rutas explícitas; no utiliza `git add -A`. Se revisan
`git diff --cached --check`, `--stat` y `--name-status`, además de comprobar que
no queden cambios rastreados fuera del índice. La copia temporal y la validación
no crean commits ni publican contenido.

## Guía para repetir la validación manual

Ejecutable LocalFull de esta entrega:
`%TEMP%\TBS26D-20261205\LocalFull\bin\FloatingDock\release\FloatingDock.exe`.
Si solo está disponible el runtime portátil usado para compilar, ejecutar desde
PowerShell:

```powershell
$env:DOTNET_ROOT = Join-Path $env:TEMP 'TaskbarStudio-Phase0-SDK10'
& (Join-Path $env:TEMP 'TBS26D-20261205/LocalFull/bin/FloatingDock/release/FloatingDock.exe')
```

1. Abrir una ventana con elementos clicables detrás del dock. En Minimal Dark y
   Minimal Light, revisar ambas separaciones, padding y esquinas: deben mostrar
   el contenido real de detrás, con cápsulas, texto e iconos opacos y sin halos.
2. Hacer clic físico en ambos huecos y en márgenes/esquinas excluidos. Debe
   responder la ventana o el escritorio de detrás. Hacer clic y hover sobre los
   botones, comprobar tooltips y arrastrar desde el agarre; soltar sobre un hueco
   y comprobar que no queda captura de ratón.
3. Comprobar Tab, Shift+Tab, Enter, Escape, foco, indicadores y cambios de tema;
   abrir Audio, Conexiones, Búsqueda, Calendario y Configuración/Perfiles.
4. Mover/recentrar el dock y cambiar accesos. Revisar AppBar y retorno a flotante
   mediante sus controles existentes, sin modificar la barra original de Windows.
   La reserva rectangular de AppBar sigue siendo la esperada.
5. Repetir a DPI físicos 100 %, 125 %, 150 % y 200 % en los monitores disponibles;
   revisar cambios entre pantallas, contornos, alto contraste y Narrador.

La validación manual de 14/14 está aprobada según el reporte del propietario.
El reporte no desglosa una matriz de monitores y DPI físicos ni verificaciones
específicas de alto contraste y Narrador; esa cobertura adicional permanece sin
acreditar por separado. Los DPI 100 %, 125 %, 150 % y 200 % del harness son
simulados, y sus pruebas de AppBar no constituyen un registro real con el Shell.
La reserva rectangular de AppBar se conserva por diseño. No hay fallos conocidos
ni observaciones manuales pendientes en el alcance aprobado.

No se inicia otra iteración. Se detiene el cierre sin commit ni push para
autorización de publicación.
