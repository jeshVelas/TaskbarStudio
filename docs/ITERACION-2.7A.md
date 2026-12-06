# Iteración 2.7A — Batería y alimentación

## Estado al cierre de 2.7A

| Subiteración | Validación aprobada |
|---|---|
| 2.7A.1 | **10/10 PASS manual en laptop Windows 11**, reportado por el propietario |
| 2.7A.2 | **PASS por simulación de PC sin batería**; no acredita otra computadora física |
| 2.7A.3 | **14/14 PASS manual en Windows 11**, reportado por el propietario, sin observaciones |

La incidencia del menú contextual está corregida y aprobada. Los registros de
implementación y ejecución siguientes conservan su contexto histórico; sus
BLOCKED del harness no se convierten en PASS automatizados por la aprobación
manual. El cierre prepara únicamente 2.7A, sin cambios de funcionalidad ni diseño,
sin commit ni push y sin iniciar 2.7B.

## Aprobación de 2.7A.1 y alcance de 2.7A.2

El propietario reportó **10/10 PASS manuales en una laptop con Windows 11** para
2.7A.1. Solicitó verificar también equipos de escritorio sin batería. Esa
aprobación de laptop no se extrapola a una validación física en otra computadora.

La auditoría inicial de 2.7A.2 confirma que presencia y alimentación ya son datos
independientes: AC conectado no implica batería. `BatteryFlag=128` confirma
ausencia; `255` indica desconocido y un fallo de API es otro estado de lectura.
El monitor conserva únicamente la última presencia confirmada para decidir si
un estado desconocido debe mantener el indicador; no conserva porcentajes viejos.

Se amplía la cobertura del escritorio sin modificar inicialmente producción,
estilos, icono o integración aprobada. Solo se corregirá un defecto demostrado.

## Auditoría inicial — 2.7A.1

Base publicada verificada: `621de552b83108305297f773722d36b4d25b4574`, rama
`feature/phase-1-foundation`. `main` permanece en
`5fce2429e42a9abec072d2b1f5cca0ae03aba7d8`. Sin cambios rastreados al inicio;
los 183 recursos pendientes y las 28 capturas están fuera de Git.

- La cápsula de sistema es un `DockCapsule` de la única ventana `DockForm`.
  Sus controles siguen un flujo horizontal/flotante o vertical/AppBar. `MeasureZone`,
  `FitToArea`, `UpdateTabOrder` y `DockTransparency` gestionan tamaño, foco y región.
- Audio y Conexiones comparten sus sesiones con sus paneles. Los paneles usan
  controles accesibles y `PanelPresentation`; se cierran al cambiar tema/modo
  o abrir otras herramientas y se reposicionan con el dock.
- `WndProc` ya recibe `WM_POWERBROADCAST` para reanudar audio y reloj. Se reutiliza
  ese HWND; no hace falta una ventana de notificaciones ni otro servicio global.
- `MinuteClock` ya tiene un temporizador de interfaz que se ajusta al minuto.
  Una señal de sincronización permitirá reconciliar energía cada cinco minutos
  sin un temporizador o hilo nuevo ni depender de que cambie el texto del reloj.
- `StudioStyle` aporta paleta, foco y dimensiones. El catálogo público tiene
  búsqueda, explorador, ajustes, calendario, Wi-Fi y volumen. El recurso de
  batería de los paquetes pendientes no está autorizado para publicación.
  Se empleará un dibujo vectorial original, independiente de esos paquetes.
- Las pruebas existentes inyectan plataformas de audio/red/AppBar y perfiles
  temporales. Energía recibirá también una plataforma simulable; las regresiones
  existentes utilizarán por defecto una máquina simulada sin batería.

## Decisión de arquitectura

Lectura mediante [GetSystemPowerStatus](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-getsystempowerstatus)
y [SYSTEM_POWER_STATUS](https://learn.microsoft.com/en-us/windows/win32/api/winbase/ns-winbase-system_power_status).
Se distinguirán presencia, porcentaje válido, fuente de alimentación, carga y
estado desconocido. No se mostrarán autonomías estimadas ni se cambiará ninguna
preferencia de energía.

Notificaciones de porcentaje y alimentación mediante
[RegisterPowerSettingNotification](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerpowersettingnotification),
más los broadcasts existentes de estado, suspensión y reanudación. Cada aviso
solicita una nueva lectura completa; el payload no se usa como porcentaje fiable.
Las solicitudes próximas se agrupan en la cola de interfaz del dock.

## Implementación

`PowerStatus.cs` contiene el contrato `IPowerPlatform`, su implementación Win32,
la interpretación pura `BatteryState` y el único `PowerMonitor` del dock.
`GetSystemPowerStatus` aporta una instantánea agregada del sistema; no se usa WMI,
un servicio adicional, un proceso auxiliar ni un hilo dedicado. Solo se llaman
APIs de lectura y registro/retirada de notificaciones del HWND propio.

| Dato nativo | Tratamiento |
|---|---|
| `BatteryFlag = 128` | Batería ausente; se ignoran porcentaje y carga contradictorios |
| `BatteryFlag = 0`, 1, 2, 4 u 8 y combinaciones válidas | Batería presente; 0 también es un estado documentado válido |
| `BatteryFlag = 255` o bits no reconocidos | Presencia/carga desconocidas; no se interpretan como todos los flags activos |
| `BatteryLifePercent` entre 0 y 100 | Porcentaje real, incluido 0; se muestra sin inventar una estimación |
| Porcentaje 101–255 | Porcentaje desconocido, nunca 0 ni un valor limitado artificialmente |
| `ACLineStatus = 1 / 0 / otro` | Alimentación eléctrica conectada / desconectada / desconocida |
| Flag de carga activo y fuente compatible | Cargando; se distingue de conectado sin cargar |
| Sin carga y alimentación desconectada | Descargando |
| Fuente/flags incompatibles o insuficientes | Estado desconocido |
| Fallo de lectura | Se descartan porcentaje, carga y fuente anteriores; mensaje accesible de indisponibilidad |

No se utilizan `BatteryLifeTime` ni `BatteryFullLifeTime`, ni se presentan
autonomías, salud, fabricante, batería por dispositivo o ajustes avanzados.

### Indicador

`DockBattery.cs` añade un `BarButton` de tamaño compacto existente dentro de la
cápsula de sistema, después de Audio. El icono es vectorial original: contorno,
nivel, rayo al cargar, flecha al descargar y marca de conexión sin carga. El
porcentaje se dibuja debajo; `?` indica nivel desconocido. Usa la paleta y fuente
existentes de `StudioStyle`, el foco de `BarButton` y una descripción accesible
con porcentaje, estado y fuente. No cambia el catálogo ni sus recursos.

La presencia confirmada añade una celda al flujo y amplía la cápsula; se recalcula
el tamaño total y el centrado del dock. Los controles existentes conservan su
tamaño, orden relativo y comportamiento. No se superponen ni se añaden nuevas
cápsulas. `FitToArea` y los eventos ya usados por `DockTransparency` actualizan el
recorte nativo cuando cambia la anchura/altura. Las actualizaciones de porcentaje
no cambian el tamaño del indicador.

Con ausencia confirmada, el indicador es invisible, no ocupa espacio y no está
en Tab. Una lectura inicial desconocida o fallida tampoco inventa una batería.
Si ya había batería confirmada y la lectura pasa a desconocida/error, conserva
el indicador con estado explícitamente desconocido; no conserva un porcentaje
antiguo. Una ausencia confirmada posterior lo oculta y cierra su panel.

### Panel informativo

`BatteryPanel.cs` comparte el mismo monitor y utiliza `PanelPresentation` para
superficie, encabezado, información, separador, mensajes y acción de cierre.
Muestra nivel válido o desconocido, cargando/descargando/conectado/desconocido,
fuente y disponibilidad. Los errores tienen rol accesible de alerta. Los textos
pueden envolver y el contenedor permite scroll. El único botón es **Cerrar**,
funcional; Enter y Escape cierran el panel, y Escape devuelve el foco al ancla.

Se reposiciona con el dock y comparte las reglas de convivencia de Audio,
Conexiones, Búsqueda, Calendario y Configuración/Perfiles. Se cierra al cambiar
tema o modo y al desaparecer la batería. No cambia planes de energía, brillo,
suspensión ni preferencias; no abre páginas de energía ni genera notificaciones
generales.

### Actualización y ciclo de vida

- Lectura inicial al mostrar el dock y lectura al abrir el panel.
- Dos suscripciones: `GUID_BATTERY_PERCENTAGE_REMAINING` y
  `GUID_ACDC_POWER_SOURCE`, sobre el HWND existente. Sus handles están protegidos
  por `SafeHandle` y se retiran antes de destruir/recrear el HWND.
- `PBT_APMPOWERSTATUSCHANGE` y los dos GUID solicitan una lectura completa. La
  lectura diferida no conserva punteros a los mensajes; descarta GUID ajenos y
  tamaños de payload incorrectos, y agrupa ráfagas en la cola de interfaz.
- `PBT_APMSUSPEND` detiene las lecturas. Los eventos de reanudación recuperan una
  instantánea nueva; no se suspende ni reanuda Windows desde la aplicación.
- Reconciliación ocasional, cada cinco minutos según tiempo monotónico, usando
  la nueva señal `MinuteClock.Synchronized` del temporizador existente. Funciona
  aunque el texto del reloj no cambie. No se añade ningún temporizador.
- Si el registro de notificaciones falla, la lectura y la reconciliación siguen
  funcionando. Estados idénticos no vuelven a publicar ni repintar batería.
- Cierre/destrucción invalida lecturas pendientes, desuscribe panel y dock y
  libera notificaciones. La recreación de HWND vuelve a registrar las dos
  suscripciones sin duplicarlas.

Impacto estimado: un control compacto, un monitor, dos registros nativos y el
panel solo cuando se abre. No hay hilos o temporizadores nuevos, sondeo de alta
frecuencia, animación ni bitmaps persistentes para batería. Pens y brushes del
dibujo se liberan en cada Paint. La lectura es una llamada nativa síncrona en
el hilo de interfaz; no se afirma una medida de CPU o memoria de larga duración.

## Compilación y pruebas — 2.7A.1

SDK **.NET 10.0.404**, solución de 11 proyectos en **Release x64** mediante
`PlatformTarget=x64` en `Directory.Build.props`. Objetos, ejecutables y logs están
separados por variante bajo `%TEMP%\TBS27A1-20261205-185833`, fuera de Git.

| Variante | Compilación | Catálogo pendiente barra/apps/volumen |
|---|---|---|
| PublicFallback | PASS, 0 errores y 0 advertencias | 0/0/0 |
| LocalFull | PASS, 0 errores y 0 advertencias | 16/32/13 |

La batería se dibuja igual en las dos variantes. LocalFull utiliza los paquetes
locales pendientes ya existentes; PublicFallback no los incorpora. No se agregan
recursos ni se modifica `THIRD_PARTY_NOTICES.md`.

Nuevo comando: `Phase1.Tests --battery`.

- ABI nativa, batería ausente, 0/3/10/50/100 %, carga, descarga, alimentación,
  flags/porcentajes desconocidos, datos incompatibles y sentinels.
- Cambios de estado, error y recuperación, no retener porcentajes antiguos,
  no inventar presencia, eventos redundantes, reconciliación de cinco minutos
  con reloj sin cambios, suspensión/reanudación simuladas y fallo de registro.
- Minimal Dark/Light × flotante/AppBar simulado × 96/120/144/192 DPI; panel,
  mensajes, scroll, roles accesibles, iconos distintos y botones sin solapamiento.
- Comparación de HRGN y puntos transparentes con el helper de 2.6D; aparición y
  desaparición del indicador y cierre del panel al retirarlo.
- Cien avisos consecutivos agrupados en una lectura; el payload con porcentaje
  99 no sustituye la lectura simulada de 50. Recreación de handle, liberación de
  suscripciones y cancelación de una lectura pendiente al cerrar con panel abierto.
- Cuatrocientas actualizaciones y dibujos para detectar crecimiento GDI/USER.
- Convivencia con Audio, Conexiones, Búsqueda, Calendario, configuración, temas
  y cambios de modo; teclado y foco nativos cuando el escritorio lo permite.
- Lectura real de `GetSystemPowerStatus` y registro/retirada de suscripciones sobre
  una ventana de prueba propia. Es lectura nativa, no una prueba de carga física.

Las regresiones existentes usan por defecto `TestPower` sin batería. Solo los
dos recorridos que enumeraban controles visuales sin filtrar invisibles se
ajustan para considerar los visibles. La ausencia y presencia del indicador se
prueban explícitamente en el nuevo grupo; no se alteran las expectativas de
iconos, colores, foco ni funcionalidad de los controles existentes.

| Comando | PublicFallback | LocalFull |
|---|---|---|
| `--battery` | 6 PASS, 1 BLOCKED | 6 PASS, 1 BLOCKED |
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
| `--system-access` | 2 PASS, 1 BLOCKED | 2 PASS, 1 BLOCKED |
| `--appbar-mode-smoke` | 1 PASS | 1 PASS |
| **Total** | **67 PASS, 4 BLOCKED, 0 FAIL** | **67 PASS, 4 BLOCKED, 0 FAIL** |

En PublicFallback, las 400 actualizaciones mantienen **GDI 51 → 51 y USER 56 → 55**;
en LocalFull, **GDI 53 → 53 y USER 55 → 54**. Son 14 comandos por variante:
10 PASS y 4 BLOCKED a nivel de comando; no hay FAIL finales.
No se fuerza GC. Las pruebas de energía y configuración usan estados y datos
temporales: no cambian alimentación, planes, volumen, redes, fecha ni hora.

Los cuatro BLOCKED corresponden a teclado de batería, Conexiones y Búsqueda
(Windows no concedió primer plano; no se forzó) y al destino de clic/composición
de los huecos (el IDE cubrió la ventana de prueba; no se le enviaron clics).
La geometría y región nativa sí pasan. No se presenta el harness como validación
física ni se reutiliza la aprobación manual de 2.6D para aprobar esta función.

## Archivos y estado de trabajo — 2.7A.1

- Nuevos: `PowerStatus.cs`, `DockBattery.cs`, `BatteryPanel.cs`,
  `tests/Phase1.Tests/BatterySmoke.cs` y este documento.
- Integración: `Program.cs`, `DockClock.cs`, `AudioPanel.cs` y
  `ConnectionsPanel.cs` de FloatingDock.
- Harness: `tests/Phase1.Tests/Program.cs`, `DockSmoke.cs` y `VisualCatalogTests.cs`.

No se cambia la lógica del catálogo, Brave, agrupación, indicadores de ventanas,
cápsulas o recorte transparente. Las modificaciones de los paneles existentes
solo agregan el cierre coordinado del nuevo panel.

Siete archivos rastreados modificados y cinco nuevos de esta subiteración;
índice vacío. HEAD conserva la base publicada y `main` permanece intacta. Las
comprobaciones `git diff --check` y `git diff --cached --check` pasan. Los 183
recursos gráficos y las 28 capturas locales siguen excluidos y conservan sus
211 SHA-256 originales. No se preparan archivos para commit en esta entrega.

## Limitaciones y cobertura física

Windows aporta un estado agregado, sin desglose de varias baterías o UPS. La
información puede faltar por hardware, driver o sesión; se representa como
desconocida. La laptop tiene la aprobación manual 10/10 indicada arriba; las
simulaciones no acreditan una PC física sin batería, un UPS físico, suspensión
física, DPI físico en varios monitores, alto contraste o Narrador.

Ejecutable de la entrega 2.7A.1 (la ruta de 2.7A.2 figura al final):
`%TEMP%\TBS27A1-20261205-185833\LocalFull\bin\FloatingDock\release\FloatingDock.exe`.
Si se usa el runtime portátil de compilación:

```powershell
$env:DOTNET_ROOT = Join-Path $env:TEMP 'TaskbarStudio-Phase0-SDK10'
& (Join-Path $env:TEMP 'TBS27A1-20261205-185833/LocalFull/bin/FloatingDock/release/FloatingDock.exe')
```

Validaciones recomendadas, sin desconectar alimentación ni cambiar preferencias:

1. Comparar el porcentaje y alimentación que ya presenta Windows con el dock.
   En un equipo que ya esté sin batería, verificar que no aparezca ni reserve
   espacio. Los estados que el hardware no presente se prueban con el simulador.
2. En ambos temas, abrir/cerrar el panel por clic, Enter/Espacio y Escape;
   recorrer Tab/Shift+Tab y verificar foco visible, tooltips, textos y lectura con
   Narrador. El panel debe ser informativo y Cerrar debe funcionar.
3. Revisar las tres cápsulas, sus huecos con clics físicos, iconos, indicadores y
   convivencia con Audio, Conexiones, Búsqueda, Calendario y Configuración/Perfiles.
4. Mover/recentrar el dock y revisar flotante/AppBar mediante las opciones
   existentes. Verificar tamaños y posición en los DPI físicos y monitores ya
   disponibles, sin alterar configuraciones de energía para generar estados.
5. Observar próximos cambios naturales de energía o reanudaciones durante el
   uso habitual; no forzarlos desde las pruebas automatizadas.

Sin commit ni push. No se inicia Bluetooth ni notificaciones generales.

## Verificación específica de escritorio — 2.7A.2

Auditoría: `PowerStatus.cs`, `DockBattery.cs`, `BatteryPanel.cs`, integración en
`Program.cs`, `DockClock.cs`, `DockTransparency.cs` y pruebas de batería/regiones.

| Caso | Comportamiento auditado |
|---|---|
| AC conectado, batería ausente | Indicador oculto; porcentaje/carga nulos; no espacio ni Tab |
| Presencia desconocida al iniciar | No se supone una batería instalada; indicador oculto |
| Error tras ausencia confirmada | Sigue oculto; el error no se convierte en batería presente |
| Desconocido/error tras batería confirmada | Indicador con estado desconocido y sin porcentaje anterior |
| Recuperación | Nueva instantánea; se elimina el error y se muestran solo datos actuales |
| UPS que Windows exponga como batería | Se respeta esa presencia; no se oculta por estar conectado a AC |

`SYSTEM_POWER_STATUS` no identifica laptop, escritorio ni UPS individualmente.
La prueba de UPS usa un estado agregado compatible con batería y AC, no afirma
haber identificado o probado un UPS real. No se agregan heurísticas por tipo de
computadora. Referencia: [SYSTEM_POWER_STATUS](https://learn.microsoft.com/en-us/windows/win32/api/winbase/ns-winbase-system_power_status).

Nuevo grupo de pruebas: `--battery-desktop`, con estados completamente simulados.
Incluye estado nativo `WS_VISIBLE`, capacidad de selección/foco, accesibilidad,
`PerformClick`, acción accesible y `BM_CLICK` sobre el control propio oculto.
Los destinos de entrada dentro de la cápsula se consultan con
`RealChildWindowFromPoint`; eso no equivale a un clic físico a otra ventana.

Para demostrar que no se reserva espacio, se compara el tamaño, alineación y
HRGN antes y después de retirar temporalmente el control oculto en el fixture,
restaurándolo en un `finally`. Es una intervención solo del test; no se cambia
el árbol de controles de producción. Se repite en dos temas, flotante/AppBar
simulado y DPI 96/120/144/192, con transiciones presente/ausente/desconocido,
errores y recuperación, suspensión/reanudación simuladas y ciclos de recursos.

### Resultado y cambios de 2.7A.2

**No se encontró un defecto de producción ni fue necesaria una corrección.**
Los siete archivos de producción de 2.7A.1 conservan sus SHA-256 respecto a la
entrega aprobada en laptop. `DockTransparency`, las cápsulas, estilos, catálogo
y configuración de recursos también permanecen sin cambios. No se rediseña el
indicador ni se alteran eventos, cadencia o lógica de alimentación.

El objeto WinForms se conserva para futuras transiciones, pero oculto, sin
`WS_VISIBLE`, no seleccionable ni enfocable y marcado invisible/offscreen para
accesibilidad. No es un área invisible que reciba entrada. La consulta nativa
local devuelve los HWND de Audio, Conexiones, Configuración y Reloj, y ninguna de
las tres formas de invocar el control oculto abre un panel. La geometría y el
HRGN coinciden exactamente con el fixture sin ese control.

La matriz comprueba inicio ausente y presente, presente→ausente y ausente→presente,
desconocido antes/después de presencia confirmada, error temporal, recuperación,
batería baja, carga, descarga, fuente eléctrica y suspensión/reanudación simuladas.
Las transiciones restauran tamaño y alineación exactos, borran porcentajes y
errores anteriores y cierran el panel al desaparecer la batería. Cuatrocientas
alternancias adicionales comprueban regiones dinámicas y handles.

Cambios de esta subiteración: nuevo `tests/Phase1.Tests/BatteryDesktopSmoke.cs`,
entrada `--battery-desktop` en `tests/Phase1.Tests/Program.cs` y este documento.
Los demás cambios locales pertenecen a la implementación previa de 2.7A.1.

### Compilación y regresiones de compatibilidad

Ambos catálogos compilan los 11 proyectos en Release x64 con SDK **10.0.404**,
sin errores ni advertencias. Se utilizan salidas independientes bajo
`%TEMP%\TBS27A2-20261205-201719`.

Se seleccionaron diez grupos relevantes. Perfiles y persistencia de configuración
no se repiten: sus fuentes y cobertura de 2.7A.1 no cambiaron. El grupo de batería
sí vuelve a comprobar convivencia con Audio, Conexiones, Búsqueda, Calendario,
Configuración, cambios de tema y modo. El resultado inicial de escritorio de
PublicFallback se reutiliza en el resumen de esta misma ejecución; no se vuelve
a ejecutar esa matriz sin una modificación que lo justifique.

| Grupo | PublicFallback | LocalFull |
|---|---|---|
| `--battery-desktop` | 3 PASS, 1 BLOCKED | 3 PASS, 1 BLOCKED |
| `--battery` | 7 PASS | 6 PASS, 1 BLOCKED |
| `--capsule-transparency` | 2 PASS, 1 BLOCKED | 2 PASS, 1 BLOCKED |
| `--catalog-resource-smoke` | 1 PASS | 1 PASS |
| `--visual` | 2 PASS | 2 PASS |
| `--resource-smoke` | 6 PASS | 6 PASS |
| `--grouping` | 15 PASS | 15 PASS |
| `--panel-visual` | 3 PASS | 3 PASS |
| `--clock-calendar` | 4 PASS | 4 PASS |
| `--appbar-mode-smoke` | 1 PASS | 1 PASS |
| **Total de compatibilidad** | **44 PASS, 2 BLOCKED, 0 FAIL** | **43 PASS, 3 BLOCKED, 0 FAIL** |

En el caso de escritorio PublicFallback, 400 cambios presente/ausente mantienen
**GDI 44 → 43 y USER 39 → 39**; LocalFull mantiene **GDI 43 → 43 y USER 39 → 39**,
sin forzar GC. La región nativa y los destinos de
entrada locales pasan. Tab/Shift+Tab del caso de escritorio quedaron BLOCKED al
no concederse primer plano en ese intento; el recorrido de teclado de laptop
del grupo de batería sí pasó después. No se fuerza activación ni se reetiqueta
el bloqueo anterior. El otro BLOCKED es la prueba de clics al fondo cubierta por
el IDE. Los resultados pueden diferir entre variantes por disponibilidad del
primer plano; siempre se mantienen separados de la validación física.
En LocalFull también quedó BLOCKED el recorrido de teclado de laptop. Son diez
comandos por variante: ocho PASS y dos BLOCKED en PublicFallback, siete PASS y
tres BLOCKED en LocalFull. Los catálogos confirman 0/0/0 recursos pendientes en
PublicFallback y 16/32/13 en LocalFull; la batería no añade recursos gráficos.

### Entrega y límites

Ejecutable LocalFull 2.7A.2:
`%TEMP%\TBS27A2-20261205-201719\LocalFull\bin\FloatingDock\release\FloatingDock.exe`.
Con el runtime portátil:

```powershell
$env:DOTNET_ROOT = Join-Path $env:TEMP 'TaskbarStudio-Phase0-SDK10'
& (Join-Path $env:TEMP 'TBS27A2-20261205-201719/LocalFull/bin/FloatingDock/release/FloatingDock.exe')
```

La laptop conserva su aprobación manual **10/10 en Windows 11**. La PC de
escritorio sin batería y el UPS solo se simulan; su validación física sigue
pendiente, igual que la cobertura no reportada de DPI físico, alto contraste y
Narrador. Los clics físicos entre huecos en otra computadora no se acreditan con
`GetWindowRgn`, `RealChildWindowFromPoint` o mensajes sintéticos. No se desconecta
el cargador ni se cambian opciones reales para generar estados.

Sin commit ni push; índice vacío y `main` intacta. Los recursos y capturas
pendientes permanecen locales y excluidos, con 211 SHA-256 sin cambios. El estado
acumulado de 2.7A.1 y 2.7A.2 contiene siete archivos rastreados modificados y seis
nuevos; solo las tres rutas de pruebas/documentación indicadas cambian en 2.7A.2.
HEAD permanece en `621de552b83108305297f773722d36b4d25b4574` sobre la rama
`feature/phase-1-foundation`. No se inicia otra función.

## Corrección de ventanas auxiliares — 2.7A.3

### Incidencia, auditoría y evidencia

El propietario reportó un elemento adicional en la cápsula central al abrir el
menú contextual del escritorio de Windows 11. Al registrarse la incidencia se
suspendió la publicación hasta corregirla y validarla. El propietario aprobó
posteriormente 2.7A.3 con **14/14 PASS manuales**, sin observaciones. Se conserva la aprobación
10/10 de batería en laptop y la cobertura simulada de escritorio de 2.7A.2.
No se atribuye el defecto a batería: el filtro insuficiente ya existe en HEAD.

Se revisaron `WindowEnumerator`, `WindowCandidate`, `Win32WindowPlatform`,
`WindowTracker`, `WinEventSource`, `DockGroups` y su proyección a botones.
WinEvent no inserta directamente ventanas: solicita reconciliación de la misma
enumeración utilizada al iniciar. La agrupación recibe la ventana que el filtro
admitió; ocultar el botón habría dejado incorrecto el estado interno.

Una sonda temporal fuera del repositorio registró metadatos Win32, sin títulos
ni contenido de documentos y con rutas de procesos normalizadas. El escritorio
estaba cubierto por el IDE: no se envió ningún clic al no encontrarse un punto
verificado de fondo. Para observar la implementación real se solicitó
`WM_CONTEXTMENU` al `SysListView32` de `SHELLDLL_DefView`, después de comprobar
que no hubiera iconos seleccionados. No se ejecutaron comandos del menú ni se
modificaron preferencias; se envió `WM_CANCELMODE` al finalizar. Esta observación
programática no acredita un clic físico ni una coincidencia exacta con la captura
del propietario.

| Metadato observado antes de la corrección | Valor |
|---|---|
| HWND representativo / PID / TID | `0x19E098C` / `13436` / `27592` (efímeros) |
| Proceso verificado / ruta normalizada | `explorer.exe` / `%WINDIR%\explorer.exe` |
| Clase | `Microsoft.UI.Content.PopupWindowSiteBridge` |
| GA_ROOT | El mismo HWND; es raíz por relación de padre |
| GW_OWNER y GA_ROOTOWNER | `0x1010678` |
| Clase propietaria | `XamlExplorerHostIslandWindow_WASDK` |
| Estilo / extendido | `0x94000000` / `0x08200008` |
| Propiedades relevantes | Visible, NOACTIVATE; sin TOOLWINDOW ni APPWINDOW |
| DWM | HRESULT 0, cloaked 0 |
| Filtro anterior / instantánea | Elegible / incluida |
| Grupo asignado | `window:27134348:13436`, independiente por HWND/PID |

Se observaron diez HWND auxiliares con esta estructura. Los diez entraron en la
instantánea y obtuvieron grupo con el código anterior. En la repetición con el
filtro corregido se observaron diez ventanas de la misma clase/propietario/estilos:
**cero entraron en la instantánea y cero obtuvieron grupo**. Un HWND representativo
de la segunda ejecución fue `0x2490AA8`; estos identificadores no son constantes.

La causa demostrada es la elegibilidad insuficiente: `GA_ROOT` recorre padres,
no propietarios. El criterio anterior aceptaba una raíz visible con texto aunque
fuera una ventana auxiliar poseída y NOACTIVATE. `Win32WindowPlatform` solo asigna
identidad de Explorer a `CabinetWClass`/`ExploreWClass`; por eso el menú
admitido terminaba como grupo temporal independiente. No se excluye el proceso
Explorer ni se cambia su resolución de identidad.

Referencias de semántica nativa: [GetAncestor](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getancestor),
[GetWindow/GW_OWNER](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getwindow),
[estilos extendidos](https://learn.microsoft.com/en-us/windows/win32/winmsg/extended-window-styles)
y [botones de la barra](https://learn.microsoft.com/en-us/windows/win32/shell/taskbar).

### Cambios y alcance

`WindowCandidate` incorpora propietario, NOACTIVATE y clase. Los adaptadores de
enumeración y acciones obtienen los mismos datos nativos y aplican la política
estructural antes de consultar texto o identidad. El título permanece disponible
para presentar aplicaciones legítimas; no interviene en su clasificación.

Se conservan las exclusiones de ventanas hijas, ocultas, cloaked, TOOLWINDOW,
proceso propio y HWND/PID inválidos. Una raíz sin propietario y activable es
elegible incluso sin título ni barra de título; APPWINDOW mantiene la solicitud
explícita de entrada independiente para raíces poseídas o NOACTIVATE. No se
excluye WS_POPUP en bloque ni se rechaza globalmente una clase moderna de XAML.
Los diálogos independientes `#32770` siguen siendo elegibles.

Las clases exactas `#32768`, `Progman`, `WorkerW`, `Shell_TrayWnd` y
`Shell_SecondaryTrayWnd` se excluyen como menús/superficies del sistema. Esta
lista acotada también evita admitir el escritorio al retirar el antiguo criterio
de título. No pretende cubrir todos los frameworks: una futura ventana auxiliar
sin propietario, activable y con clase propia podría requerir evidencia y una
regla adicional. Una aplicación que utilice deliberadamente clases reservadas
del Shell queda fuera de esta política. La prioridad TOOLWINDOW previa se
conserva incluso con APPWINDOW.

Cuando el primer plano pertenece a un auxiliar excluido, el enumerador busca un
propietario elegible para conservar el indicador activo de su aplicación. La
cadena está limitada a 32 pasos y detecta ciclos. Una raíz APPWINDOW elegible
mantiene su propio estado activo. No se introducen sondeos, hilos, hooks ni
ventanas adicionales en producción.

Ocho rutas de esta corrección: los cinco archivos de producción
`src/WindowTracking/{WindowCandidate,IWindowPlatform,Win32WindowPlatform,WindowEnumerator}.cs`
y `src/WindowActions/Win32WindowActionPlatform.cs`; el nuevo
`tests/Phase1.Tests/AuxiliaryWindowTests.cs`, su entrada en
`tests/Phase1.Tests/Program.cs` y este documento. Los demás cambios locales
pertenecen a 2.7A.1/2. No se modifica el diseño, catálogo, iconos, batería,
regiones, Audio, Conexiones ni otros paneles en 2.7A.3.

### Validación dirigida

El grupo nuevo `--window-filter` comprende ocho pruebas: reproducción estructural
del popup observado; independencia del título y APPWINDOW; raíces legítimas de
Explorer, Bloc de notas, Calculadora y Brave; diálogos independientes y ventanas
minimizadas; rechazo en instantánea inicial y ante cada tipo de señal WinEvent;
metadatos nativos de un fixture poseído NOACTIVATE y revalidación de acciones;
estado interno/agrupación/foco; y ciclos rápidos en el dock con ambos temas y
flotante/AppBar simulado. Los grupos y acciones utilizan HWND/servicios simulados;
no se lanzan ni manipulan aplicaciones del propietario. La observación del Shell
descrita arriba utiliza el tracker y hooks reales.

La composición, DPI y posición se verifican con las regresiones existentes; los
valores DPI 96/120/144/192 son simulados. Los cambios de foco que Windows no
conceda y los clics al fondo cubierto se clasifican BLOCKED, no PASS físico.

### Compilación y ejecución de 2.7A.3

PublicFallback y LocalFull compilan los once proyectos en **Release x64** con
SDK **10.0.404**, cero errores y cero advertencias. Las salidas son independientes
en `%TEMP%\TBS27A3-20261205-224516\{PublicFallback,LocalFull}`. Los manifiestos
confirman 0/0/0 recursos pendientes en PublicFallback y 16/32/13 en LocalFull.
No se incorpora ninguna imagen nueva ni se altera el catálogo.

Los resultados automatizados de esta corrección se contabilizan por variante y
separados de las comprobaciones físicas pendientes. La observación nativa del
menú (10 admitidas antes, 0 después) es evidencia adicional a la matriz.

| Grupo | PublicFallback | LocalFull |
|---|---|---|
| `--window-filter` (nuevo) | 8 PASS | 8 PASS |
| `--grouping` | 15 PASS | 15 PASS |
| `--resource-smoke` | 6 PASS | 6 PASS |
| `--group-smoke` | 5 PASS, 1 BLOCKED | No repetido |
| `--window-integration` | 1 PASS | 1 PASS |
| `--visual` | 2 PASS | 2 PASS |
| `--catalog-resource-smoke` | 1 PASS | 1 PASS |
| `--capsule-transparency` | 2 PASS, 1 BLOCKED | 2 PASS, 1 BLOCKED |
| `--panel-visual` | 3 PASS | 3 PASS |
| `--battery` | 6 PASS, 1 BLOCKED | 6 PASS, 1 BLOCKED |
| `--battery-desktop` | 3 PASS, 1 BLOCKED | 3 PASS, 1 BLOCKED |
| `--clock-calendar` | 4 PASS | 4 PASS |
| `--appbar-mode-smoke` | 1 PASS | 1 PASS |
| `--audio` | 3 PASS | 3 PASS |
| `--connections` | 3 PASS, 1 BLOCKED | 3 PASS, 1 BLOCKED |
| `--system-access` (Búsqueda) | 2 PASS, 1 BLOCKED | 2 PASS, 1 BLOCKED |
| `--settings-panels` | 5 PASS | No repetido |
| **Total** | **70 PASS, 6 BLOCKED, 0 FAIL** | **60 PASS, 5 BLOCKED, 0 FAIL** |

Son 17 comandos en PublicFallback y 15 en LocalFull. El resultado inicial de
`--window-filter` PublicFallback y los dos comandos puros de LocalFull se
reutilizan en el resumen; no se repiten. `--group-smoke` y `--settings-panels` no
se duplican en LocalFull: sus escenarios de perfiles/persistencia no cambiaron y
ya pasan en PublicFallback; agrupación, integración, iconos, presentación,
paneles y convivencia de batería se comprueban nuevamente con el catálogo local.

En ambas variantes quedan BLOCKED el clic/composición sobre una ventana de
prueba oculta por otra ventana de Explorer y cuatro recorridos que exigen primer
plano (batería laptop, escritorio sin batería, Conexiones y Búsqueda). En
PublicFallback se añade el recorrido inicial de accesibilidad del selector de
grupos. Windows no concedió la activación: no se forzó foco ni se contabiliza
como éxito físico. Las restantes pruebas de lógica, regiones, estados y
accesibilidad programática sí pasan.

Los ciclos de 400 actualizaciones de contorno mantienen GDI 45→45 en ambos
catálogos y USER 33→33 / 35→35. Las 400 transiciones presente/ausente mantienen
GDI 44→43 / 43→43 y USER 39→39 / 38→38 (PublicFallback / LocalFull), sin
crecimiento anormal. La corrección no añade handles ni objetos GDI de producción.
Una comparación nativa de solo lectura también conserva los HWND reales estables
de Brave y del IDE; Explorer/Bloc de notas/Calculadora y los casos de diálogos,
minimizadas y vidas rápidas tienen cobertura dirigida simulada. No se afirma que
se hayan abierto y probado físicamente todas esas aplicaciones.

`git diff --check` y `git diff --cached --check` terminan con código 0 usando la
configuración del repositorio. Los avisos de normalización LF/CRLF de Git no
implican errores de espacios. Los registros de ejecución y la sonda permanecen
en la carpeta temporal de auditoría, fuera del índice.

Ejecutable LocalFull de 2.7A.3:
`%TEMP%\TBS27A3-20261205-224516\LocalFull\bin\FloatingDock\release\FloatingDock.exe`.
Si el runtime portátil no está en PATH:

```powershell
$env:DOTNET_ROOT = Join-Path $env:TEMP 'TaskbarStudio-Phase0-SDK10'
& (Join-Path $env:TEMP 'TBS27A3-20261205-224516/LocalFull/bin/FloatingDock/release/FloatingDock.exe')
```

Al entregar 2.7A.3 el índice continuaba vacío: sus 181 entradas coincidían
con la auditoría inicial. No se había ejecutado `git add`, commit ni push. HEAD continuaba
en `621de552b83108305297f773722d36b4d25b4574`, rama
`feature/phase-1-foundation`; `main` local y su referencia remota permanecen en
`5fce2429e42a9abec072d2b1f5cca0ae03aba7d8`. Los 183 recursos y 28 capturas
conservan sus 211 SHA-256 y siguen fuera del índice. El estado acumulado 2.7A
contiene 12 archivos rastreados modificados y siete nuevos propios de la iteración,
además de esos 211 archivos excluidos. Respecto a 2.7A.2, únicamente cambian
`tests/Phase1.Tests/Program.cs` y este documento dentro de sus trece rutas previas;
se añaden los cinco archivos rastreados de seguimiento/acciones y la prueba nueva.

### Lista manual entregada con 2.7A.3 — aprobación posterior 14/14

Lista de referencia entregada antes del cierre. El propietario reportó la
aprobación manual global **14/14 en Windows 11**, sin observaciones; se registra
separadamente de las pruebas automatizadas y de la sonda programática.

1. Abrir LocalFull y hacer clic derecho en un área vacía del escritorio; recorrer
   sus submenús y «Mostrar más opciones», cerrar con Escape y repetir rápidamente.
   No deben aparecer iconos, grupos ni contadores adicionales.
2. Abrir menús contextuales de archivos en Explorador y menús de aplicaciones.
   Comprobar que Explorador, Bloc de notas, Calculadora y Brave con una y varias
   ventanas siguen presentes; minimizar/restaurar y cambiar el foco.
3. Comprobar diálogos independientes y ventanas legítimas sin barra de título;
   los diálogos poseídos mantienen el indicador de su aplicación propietaria.
4. Revisar ambos temas, flotante/AppBar, teclado, indicadores y los huecos con
   clics físicos. Abrir Audio, Conexiones, Búsqueda, Calendario, Perfiles,
   Configuración y batería sin cambiar opciones reales para producir estados.

La validación manual de 2.7A.3 ya está aprobada por el propietario. La sonda del
agente no acredita por sí sola clics físicos; esa evidencia sigue siendo distinta
de la aprobación manual reportada. Permanecen sin acreditar PC/UPS físicos sin
batería, la matriz completa de DPI físico, alto contraste y Narrador. Las
simulaciones no sustituyen estas comprobaciones. Sin commit ni push.

## Auditoría final y preparación del índice — cierre 2.7A

Base verificada: rama `feature/phase-1-foundation`, HEAD
`621de552b83108305297f773722d36b4d25b4574`, origin
`https://github.com/jeshVelas/TaskbarStudio.git`. `main` se conserva en
`5fce2429e42a9abec072d2b1f5cca0ae03aba7d8`. El índice estaba vacío al comenzar.
Las 19 rutas coinciden por SHA-256 con la entrega previa aprobada antes de esta
actualización documental; no se modifica código de producción ni pruebas.

### Alcance exacto para publicación

Producción: doce rutas, nueve rastreadas modificadas y tres nuevas.

```text
src/FloatingDock/AudioPanel.cs
src/FloatingDock/BatteryPanel.cs
src/FloatingDock/ConnectionsPanel.cs
src/FloatingDock/DockBattery.cs
src/FloatingDock/DockClock.cs
src/FloatingDock/PowerStatus.cs
src/FloatingDock/Program.cs
src/WindowActions/Win32WindowActionPlatform.cs
src/WindowTracking/IWindowPlatform.cs
src/WindowTracking/Win32WindowPlatform.cs
src/WindowTracking/WindowCandidate.cs
src/WindowTracking/WindowEnumerator.cs
```

Pruebas: seis rutas, tres rastreadas modificadas y tres nuevas.

```text
tests/Phase1.Tests/AuxiliaryWindowTests.cs
tests/Phase1.Tests/BatteryDesktopSmoke.cs
tests/Phase1.Tests/BatterySmoke.cs
tests/Phase1.Tests/DockSmoke.cs
tests/Phase1.Tests/Program.cs
tests/Phase1.Tests/VisualCatalogTests.cs
```

Documentación: una ruta nueva, `docs/ITERACION-2.7A.md`. En total son **19 rutas**:
12 modificaciones y siete incorporaciones. Se utiliza `git add` con esta lista
explícita, sin `git add -A`. No se incluyen otros cambios.

La auditoría confirma lectura nativa de energía sin escritura, ocultación completa
sin batería, tratamiento explícito de desconocidos/errores, notificaciones con
liberación de handles, reconciliación de cinco minutos sobre el reloj existente,
panel informativo y dibujo vectorial original. La clasificación de ventanas usa
propietario/NOACTIVATE/APPWINDOW y clases acotadas, sin títulos ni exclusión global
de Explorer. Los eventos reconcilian el mismo filtro de la instantánea inicial;
la revalidación de acciones aplica la misma política. No se cambian iconos,
transparencia ni funcionalidades previamente aprobadas.

### Exclusiones y derechos

Los 183 recursos gráficos y las 28 capturas conservan sus 211 SHA-256 y permanecen
fuera del índice. No se redistribuyen los paquetes pendientes ni se modifica
`THIRD_PARTY_NOTICES.md`. No se detectan recursos incrustados, secretos, rutas
personales, preferencias, temporales ni compilaciones entre las 19 rutas. Las
rutas sintéticas `C:\Apps` de los fixtures no identifican archivos del propietario.
Los diagnósticos y metadatos de ventanas se conservaron solo en TEMP, sin títulos
ni rutas privadas completas; el documento registra identificadores efímeros y
una ruta normalizada `%WINDIR%`.

PublicFallback utiliza los recursos públicos ya rastreados y excluye los paquetes
pendientes (manifiesto 0/0/0). LocalFull incluye localmente 16/32/13 imágenes de
esos paquetes y no es el contenido público exportado. Ambos comparten el vector
original de batería, el panel y la lógica. La verificación de publicación exporta
el índice completo (HEAD más cambios preparados) a TEMP; no copia el árbol de
trabajo ni los paquetes privados. LocalFull se verifica en una salida independiente.

### Compilación reproducible del cierre

Auditoría y salidas: `%TEMP%\TBS27A-Cierre-20261206-003459`.
`git checkout-index --all --prefix=.../PublicSource/` exportó los **188 archivos**
del índice completo: HEAD más las 19 rutas preparadas. Cada archivo exportado se
contrastó mediante `git hash-object --path` con su blob del índice, sin diferencias.
No hay `.git`, capturas, paquetes gráficos pendientes, bin/obj locales ni
preferencias del propietario en esa fuente pública. No se copia el árbol de trabajo.

Compilación inicial completa de once proyectos por variante, **Release x64**,
SDK **10.0.404**, **0 advertencias y 0 errores**. PublicFallback se construyó
desde `PublicSource`; LocalFull desde el repositorio local con sus recursos,
utilizando otra carpeta de artefactos. Los dos manifiestos se verificaron durante
las regresiones: PublicFallback 0/0/0, LocalFull 16/32/13.

```powershell
$audit = Join-Path $env:TEMP 'TBS27A-Cierre-20261206-003459'
$sdk = Join-Path $env:TEMP 'TaskbarStudio-Phase0-SDK10/dotnet.exe'
& $sdk build (Join-Path $audit 'PublicSource/TaskbarStudio.slnx') -c Release `
  -p:IconCatalogMode=PublicFallback --artifacts-path (Join-Path $audit 'PublicFallback') -m:1
& $sdk build TaskbarStudio.slnx -c Release -p:IconCatalogMode=LocalFull `
  --artifacts-path (Join-Path $audit 'LocalFull') -m:1
```

### Regresiones del cierre

Resultados nuevos de los ejecutables de este cierre; no se reutilizan los totales
históricos de 2.7A.3. Las pruebas WinForms se ejecutan secuencialmente para evitar
competencia entre fixtures. Los datos de escritura, perfiles y plataformas de
energía/red/AppBar están aislados; la comprobación nativa de energía solo lee y
registra notificaciones sobre una ventana propia. No se cambia volumen, conexión,
plan de energía, fecha/hora ni configuración real.

| Grupo | PublicFallback desde índice | LocalFull independiente |
|---|---|---|
| `--window-filter`: auxiliares, tracker y acciones | 8 PASS | 8 PASS |
| `--grouping` | 15 PASS | 15 PASS |
| `--resource-smoke` | 6 PASS | 6 PASS |
| `--window-integration` | 1 PASS | 1 PASS |
| `--visual` | 2 PASS | 2 PASS |
| `--catalog-resource-smoke` | 1 PASS | 1 PASS |
| `--capsule-transparency` | 2 PASS, 1 BLOCKED | 2 PASS, 1 BLOCKED |
| `--panel-visual` | 3 PASS | 3 PASS |
| `--battery` | 6 PASS, 1 BLOCKED | 6 PASS, 1 BLOCKED |
| `--battery-desktop` | 3 PASS, 1 BLOCKED | 3 PASS, 1 BLOCKED |
| `--clock-calendar` | 4 PASS | 4 PASS |
| `--appbar-mode-smoke` | 1 PASS | 1 PASS |
| `--audio` | 3 PASS | 3 PASS |
| `--connections` | 3 PASS, 1 BLOCKED | 3 PASS, 1 BLOCKED |
| `--system-access`: Búsqueda | 2 PASS, 1 BLOCKED | 2 PASS, 1 BLOCKED |
| `--group-smoke` | 5 PASS, 1 BLOCKED | No repetido |
| `--settings-panels` | 5 PASS | No repetido |
| **Total** | **70 PASS, 6 BLOCKED, 0 FAIL** | **60 PASS, 5 BLOCKED, 0 FAIL** |

Son 17 comandos públicos y 15 locales. Los dos grupos de perfiles/configuración
adicionales pasan sobre la copia pública; no se repiten en LocalFull porque no
cambió esa lógica. LocalFull vuelve a comprobar agrupación, presentación, iconos,
paneles, modos, batería y convivencia de controles con su propio catálogo.

Los BLOCKED corresponden al clic/composición sobre un fixture cubierto por otra
ventana y a cuatro recorridos sin primer plano concedido (batería laptop, batería
ausente, Conexiones y Búsqueda). PublicFallback añade el recorrido inicial de
accesibilidad del selector de grupos. No se fuerza activación ni se interpreta
un bloqueo como fallo de lógica o como aprobación física. La aprobación manual
14/14 de 2.7A.3 permanece registrada por separado.

| Ciclo de 400 actualizaciones, GDI / USER | PublicFallback | LocalFull |
|---|---|---|
| Batería y repintado | 53→53 / 54→54 | 54→54 / 55→54 |
| Presencia/ausencia y geometría | 44→43 / 39→39 | 43→43 / 40→39 |
| Contorno de cápsulas | 45→45 / 33→33 | 45→45 / 34→34 |

No se detecta crecimiento anormal en esos ciclos. Las matrices de temas y DPI
96/120/144/192 son simuladas; PC/UPS físicos sin batería, suspensión/reanudación
física, la matriz completa de DPI físico, alto contraste y Narrador siguen sin
acreditarse. La clasificación estructural cubre las clases y relaciones probadas;
no garantiza toda ventana auxiliar de futuros frameworks o versiones de Windows.

### Estado preparado para revisión

Al concluir se actualiza únicamente este documento con las aprobaciones y
resultados; los otros 18 archivos conservan sus SHA-256 de la entrega aprobada.
Se vuelve a preparar solo `docs/ITERACION-2.7A.md`, se reexporta el índice final
y se comprueba que el único blob cambiado respecto a la fuente probada es el
documento. Se comprueba otra vez PublicFallback con ese contenido final. No se
repiten las pruebas de ejecución por un cambio exclusivamente documental.

El índice final contiene exclusivamente las **19 rutas** enumeradas; las
comprobaciones `git diff --cached --check`, `--stat` y `--name-status` se registran
en la auditoría temporal. No quedan cambios rastreados fuera del índice.
Los 183 recursos y 28 capturas permanecen locales e íntegros; bin/obj y las
otras salidas ignoradas no se incorporan. No cambia `main`, HEAD ni origin.

Ejecutable LocalFull del cierre:
`%TEMP%\TBS27A-Cierre-20261206-003459\LocalFull\bin\FloatingDock\release\FloatingDock.exe`.
PublicFallback queda en la ruta equivalente bajo `PublicFallback`.
Los registros de compilación, exportación, resultados e índice permanecen en
esa carpeta temporal, fuera del repositorio y del contenido preparado.

Mensaje propuesto, sin ejecutar commit:
`feat: integrate battery status and filter auxiliary windows`.

**Detenido para revisión. Sin commit ni push; no se inicia 2.7B.**
