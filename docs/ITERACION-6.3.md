# Iteración 6.3 · Estabilidad y rendimiento

28 de noviembre de 2026. La línea base fue el árbol local de la Iteración 6.2 en `feature/phase-1-foundation`, con HEAD en `96f135d5d415f700af97d8d0dd736962c448a3d2`. Ya contenía la extracción de AppBarSupport, su integración con el dock y el prototipo, y las pruebas de modo. La validación manual de 6.2 y sus 13 pruebas de Fase 0 y 30 grupos de Fase 1 eran antecedentes. Los resultados siguientes corresponden a ejecuciones de esta iteración.

## Diagnóstico y cambios

| Componente | Evidencia | Corrección y prueba |
|---|---|---|
| FloatingDock | La misma prueba, con referencias débiles y el dock abierto, encontró vivos 16 de 16 botones retirados al usar los binarios archivados de 6.2. Se sacó el arreglo temporal de referencias fuertes del marco que ejecuta la recolección para evitar que la prueba retuviera los botones. | Se desasocia cada botón de `ToolTip` al retirar su ventana. Con 6.3 se recogen los 16. La recolección forzada ocurre exclusivamente en la prueba. El smoke también comprueba estado, título, descripción accesible, imagen y geometría después de eliminar asignaciones de interfaz duplicadas. |
| WindowTracking | Cada señal disparaba una enumeración completa del escritorio. Una lectura detenida mientras llegan 24 señales produjo 25 enumeraciones. El consumidor también despertaba cada 100 ms en reposo. | Una señal de trabajo pendiente agrupa los cambios y otra despierta al consumidor al cerrar. El mismo ensayo produce dos lecturas, incluida la que recoge cambios llegados durante la primera. |
| Cierre del tracker | `Dispose` liberaba los eventos de espera al vencer el plazo de tres segundos o al cerrar desde el propio trabajador. Ese trabajador todavía podía usarlos. El consumidor podía drenar trabajo obsoleto durante la salida. | Se descartan pendientes y resultados tardíos, se limpia la instantánea y el último trabajador libera los eventos. Las pruebas cierran desde un callback y con una lectura retenida más allá del plazo, liberan la lectura y verifican la terminación. |
| Consultas Win32 | Se leía el título de las ventanas del propio proceso antes de excluirlas. Esa lectura envía un mensaje síncrono a un hilo que puede estar esperando al tracker. | La enumeración descarta el PID propio antes de consultar título y metadatos. Una ventana WinForms instrumentada comprueba que recibe cero consultas de título durante la enumeración. [GetWindowTextW](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getwindowtextw) |
| Iconos y acciones | Una carga en curso podía iniciar los siguientes intentos de `WM_GETICON` después de cancelar. Una acción en la cola del pool podía comenzar después de cerrar el dock. | Se consulta la cancelación entre mensajes y se vincula la tarea de acción al cierre. Una ventana cancela en el primer mensaje. Otro caso ocupa el único trabajador del pool de pruebas, pulsa el botón, cierra el dock y comprueba que la acción encolada nunca se ejecutó. |
| AppBarSupport y cierre del dock | La ruta directa de `DockForm.Dispose` podía destruir el HWND si fallaba `ABM_REMOVE`. El lector de área del prototipo importaba el símbolo exacto `SystemParametersInfo`, ausente en user32 en este equipo. | `Dispose` conserva el HWND y comunica el fallo para permitir otro intento. Una Shell simulada rechaza la retirada y acepta el segundo intento sobre el mismo HWND. El lector usa la exportación Unicode `SystemParametersInfoW`; el ensayo real comprueba el borde reservado y la recuperación. |

**Inspección de recursos.** WindowIconProvider copia el HICON prestado y destruye la copia en un bloque de limpieza. El dock libera bitmaps reemplazados, pendientes y retirados. Los recursos de pintura de BarButton y las previsualizaciones de ThemeSettings tienen propietario y liberación explícitos. Personalization limita la caché de píxeles a 12 entradas en el renderizador, usa flujos de vida acotada y guarda mediante reemplazo. WindowActions cierra handles de proceso y token y libera el búfer nativo. WinEventSource intenta retirar sus hooks en el hilo instalador al salir, incluso tras una instalación parcial. Las pruebas cubren salida del hilo y ausencia de publicaciones tardías. El conteo individual de hooks en el sistema operativo quedó sin instrumentar.

**Riesgos que siguen siendo hipótesis.** Una llamada nativa ya iniciada puede terminar después de pedir cancelación. Las ráfagas espaciadas todavía pueden producir lecturas completas. Una prueba breve tampoco determina el comportamiento de todos los controladores gráficos o de una sesión de varias horas. Las muestras no justifican cambiar el proveedor de iconos, la persistencia de perfiles, el servicio WindowActions ni añadir sondeo periódico.

## Calculadora y lanzadores

La prueba anterior aceptaba un HWND de Calculadora de clase conocida únicamente si su proceso propietario se llamaba `CalculatorApp`. Después del lanzamiento enviaba `WM_CLOSE` a un HWND recién observado y exigía que perdiera visibilidad en cuatro segundos. El éxito de `PostMessageW` indica que el mensaje se encoló. `IsWindowVisible` consulta un estilo de ventana. Los datos de la ejecución anterior carecen de identidad del HWND, clase y PID suficientes para reconstruir qué recibió ese mensaje o cuánto tardó en procesarlo. [PostMessageW](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-postmessagew) · [IsWindowVisible](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-iswindowvisible)

En Windows Calculator **11.2607.0.0** se observó una ventana superior `ApplicationFrameWindow` de `ApplicationFrameHost`, con la identidad del paquete de Calculadora en un descendiente. Esto demuestra un caso real que el filtro anterior excluía. El smoke actual observa ventanas visibles, comprueba el estado de ocultación de DWM y, para Calculadora, la familia del paquete en el propietario o dentro del marco. Reconoce una presentación nueva o la activación de una ventana existente y continúa con los demás accesos si una presentación queda sin confirmar. Las acciones se prueban aparte sobre un proceso auxiliar propio.

| Lanzador real | Clase superior | Aparición desde la activación por teclado* |
|---|---|---:|
| Bloc de notas | Notepad | 894 ms |
| Calculadora | ApplicationFrameWindow | 1218 ms |
| Explorador | CabinetWClass | 447 ms |

\* El cronómetro del smoke se inicia al volver de despachar Enter. Las tres ventanas fueron nuevas respecto de la lista de ventanas visibles de cada aplicación. El smoke las dejó abiertas. El cierre histórico exacto, el plazo necesario para aquella ventana y otras versiones de Calculadora quedan indeterminados.

## Mediciones individuales

Windows 11 **26200.9974**, i7-13620H, 16 procesadores lógicos disponibles, escritorio primario de 1920 × 1080 y ventana de prueba a 120 DPI. SDK portátil .NET **10.0.404**, Windows Desktop Runtime **10.0.15**, Release x64. La sonda del escritorio aislado no encontró la barra. Las mediciones gráficas proceden del escritorio interactivo.

La CPU es la diferencia de tiempo de procesador dividida por tiempo de pared y por 16, expresada en porcentaje. Un cero significa que el contador no avanzó en ese intervalo. WS es el conjunto residente, que puede incluir páginas compartidas. Privada mide memoria de uso exclusivo del proceso, incluida la que puede no estar residente. Una región virtual reservada aparta direcciones para uso futuro y puede seguir sin compromiso ni respaldo físico. No se midieron por separado los bytes en estado `MEM_RESERVE`. Los contadores son muestras puntuales, no máximos del intervalo. [Working set](https://learn.microsoft.com/en-us/windows/win32/memory/working-set) · [Memoria privada](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.process.privatememorysize64) · [Estados de página](https://learn.microsoft.com/en-us/windows/win32/memory/page-state)

### Ejecutable FloatingDock observado desde PowerShell

A mide reposo tras dos segundos de calentamiento. B añade dos ventanas WinForms de procesos de prueba. C incluye la operación y un segundo para que el dock la procese. Las dos series usaron el mismo escritorio inicial, perfil, protocolo y número de ventanas auxiliares, antes de abrir las aplicaciones del smoke de lanzadores. El tráfico externo de WinEvent, el JIT y la actividad del sistema no se fijaron. Los recuentos de USER entre las series difieren en una unidad incluso al empezar. La segunda serie corresponde a las correcciones de tracking, recursos y cancelación, antes de ajustar el tratamiento de retirada rechazada y la consulta del prototipo.

| Serie | Escenario | Intervalo ms | CPU % | WS MiB | Privada MiB | Hilos | Handles | GDI | USER |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 6.2 | A1 | 1012 | 0 | 57.88 | 15.15 | 19 | 358 | 26 | 32 |
| 6.2 | A2 | 1011 | 0.193 | 57.88 | 15.15 | 19 | 358 | 26 | 32 |
| 6.2 | A3 | 1010 | 0 | 57.88 | 15.15 | 19 | 358 | 26 | 32 |
| 6.2 | C-abrir | 3118 | 6.641 | 74.90 | 29.66 | 19 | 359 | 26 | 36 |
| 6.2 | B1 | 1013 | 5.303 | 78.79 | 33.11 | 19 | 359 | 26 | 36 |
| 6.2 | B2 | 1017 | 0.096 | 78.79 | 33.11 | 19 | 359 | 26 | 36 |
| 6.2 | B3 | 1013 | 0 | 78.79 | 33.11 | 19 | 359 | 26 | 36 |
| 6.2 | C-minimizar | 1096 | 0.713 | 78.81 | 33.11 | 19 | 359 | 26 | 36 |
| 6.2 | C-restaurar | 1026 | 1.332 | 78.80 | 33.11 | 19 | 359 | 26 | 36 |
| 6.2 | C-cerrar | 1778 | 5.273 | 80.92 | 33.38 | 21 | 386 | 26 | 32 |
| 6.3 | A1 | 1008 | 0 | 57.94 | 15.19 | 19 | 360 | 26 | 33 |
| 6.3 | A2 | 1004 | 0 | 57.94 | 15.19 | 19 | 360 | 26 | 33 |
| 6.3 | A3 | 1013 | 0 | 57.92 | 15.11 | 18 | 357 | 26 | 33 |
| 6.3 | C-abrir | 2497 | 5.828 | 71.58 | 26.86 | 19 | 361 | 26 | 37 |
| 6.3 | B1 | 1007 | 4.171 | 71.95 | 26.90 | 19 | 361 | 26 | 37 |
| 6.3 | B2 | 1012 | 0 | 71.95 | 26.90 | 19 | 361 | 26 | 37 |
| 6.3 | B3 | 1014 | 0 | 71.95 | 26.90 | 19 | 361 | 26 | 37 |
| 6.3 | C-minimizar | 1051 | 1.672 | 74.58 | 29.50 | 19 | 361 | 26 | 37 |
| 6.3 | C-restaurar | 1026 | 4.377 | 78.95 | 33.76 | 19 | 361 | 26 | 37 |
| 6.3 | C-cerrar | 2046 | 4.391 | 81.30 | 34.22 | 21 | 388 | 26 | 33 |

| Operación individual | 6.2 | 6.3 |
|---|---:|---:|
| Arranque hasta detectar HWND principal | 1221 ms | 1281 ms |
| Minimización observada por IsIconic desde el retorno de ShowWindowAsync | 6 ms | 7 ms |
| Restauración observada con el mismo criterio | 21 ms | 21 ms |
| G · petición de cierre normal hasta salida y comprobación de proceso | 2096 ms | 105 ms |
| Código de salida y escritorio recuperado | 0, sí | 0, sí |

En ambas series GDI se mantuvo en 26 y USER volvió al recuento inicial tras cerrar las dos ventanas. Hilos, handles y memoria privada seguían por encima del reposo en la muestra inmediata al cierre de los auxiliares. Al cerrar FloatingDock se confirmó la salida de su PID. Los contadores de un proceso terminado dejan de estar disponibles. La duración de un solo cierre por versión no permite prometer un tiempo de salida ni atribuir la diferencia a una sola corrección.

### Dock real en el proceso de pruebas, con perfiles temporales y Shell real

D crea y activa un perfil temporal con el tema claro, luego aplica el oscuro. E registra y retira AppBar. F toma tres muestras sin interacción. Aquí los contadores incluyen el anfitrión de pruebas, el formulario real y el trabajo efectuado por el propio medidor. La columna de operación cronometra la llamada de cambio, la de intervalo incluye además la espera y el retorno al hilo de interfaz. Se muestran las dos series anteriores al smoke de lanzadores y la regresión final, realizada con las aplicaciones de ese smoke ya abiertas.

| Serie | Escenario | Operación ms | Intervalo ms | CPU % | WS MiB | Privada MiB | Hilos | Handles | GDI | USER |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 6.2 | D-claro | 523.9 | 1542.2 | 4.179 | 74.34 | 20.55 | 22 | 450 | 34 | 40 |
| 6.2 | D-oscuro | 181.4 | 1189.9 | 3.611 | 83.16 | 28.18 | 22 | 451 | 34 | 40 |
| 6.2 | E-registrar | 1013.6 | 2021.7 | 0.483 | 83.51 | 28.23 | 22 | 452 | 34 | 40 |
| 6.2 | F1 | — | 1008.2 | 0.194 | 83.57 | 28.23 | 22 | 452 | 34 | 40 |
| 6.2 | F2 | — | 1004.7 | 0.000 | 76.38 | 21.45 | 22 | 452 | 34 | 40 |
| 6.2 | F3 | — | 1010.6 | 0.097 | 76.03 | 20.63 | 22 | 452 | 34 | 40 |
| 6.2 | E-retirar | 398.6 | 1405.3 | 1.112 | 77.10 | 21.57 | 22 | 452 | 34 | 40 |
| 6.3 | D-claro | 482.0 | 1493.3 | 3.989 | 72.05 | 18.74 | 22 | 457 | 34 | 41 |
| 6.3 | D-oscuro | 147.1 | 1155.4 | 4.648 | 81.20 | 26.40 | 22 | 458 | 34 | 41 |
| 6.3 | E-registrar | 1075.4 | 2079.9 | 0.704 | 81.59 | 26.45 | 22 | 459 | 34 | 41 |
| 6.3 | F1 | — | 1017.0 | 0.288 | 81.64 | 26.45 | 22 | 459 | 34 | 41 |
| 6.3 | F2 | — | 1009.4 | 0.193 | 74.13 | 19.07 | 22 | 459 | 34 | 41 |
| 6.3 | F3 | — | 1001.7 | 0.097 | 74.30 | 19.07 | 22 | 459 | 34 | 41 |
| 6.3 | E-retirar | 481.3 | 1488.9 | 1.312 | 75.08 | 19.68 | 22 | 459 | 34 | 41 |
| Final | D-claro | 305.2 | 1321.4 | 4.065 | 72.57 | 18.95 | 22 | 452 | 34 | 44 |
| Final | D-oscuro | 124.9 | 1141.4 | 4.962 | 81.74 | 26.85 | 22 | 453 | 34 | 44 |
| Final | E-registrar | 1006.3 | 2010.2 | 0.972 | 82.24 | 26.90 | 22 | 454 | 34 | 44 |
| Final | F1 | — | 1016.2 | 0.192 | 82.22 | 26.90 | 22 | 454 | 34 | 44 |
| Final | F2 | — | 1014.2 | 0.193 | 75.61 | 20.64 | 22 | 454 | 34 | 44 |
| Final | F3 | — | 1006.2 | 0.000 | 75.50 | 20.09 | 22 | 454 | 34 | 44 |
| Final | E-retirar | 659.9 | 1664.2 | 1.056 | 75.70 | 20.17 | 22 | 454 | 34 | 44 |

En las tres ejecuciones, el borde izquierdo del área útil pasó de **60 a 90 px** y volvió a **60 px**. El rectángulo de la barra original fue `0,0,60,1080`, con flags 0 y ocultación automática desactivada. En la regresión final, la memoria privada del anfitrión pasó de 26.90 a 20.09 MiB durante F, con 22 hilos, 454 handles, 34 GDI y 44 USER en las tres muestras. La retención demostrada de botones se identificó con referencias débiles, independientemente de estas oscilaciones de memoria.

## Regresión y reproducción

| Orden | Ejecución final | Cobertura y resultado |
|---:|---|---|
| 1 | Rebuild Release x64 | 10 proyectos, 0 advertencias, 0 errores |
| 2 | Phase0.Tests | 13/13. ABI y lógica con plataforma simulada, sin ejecutar NativeTrial sobre el escritorio |
| 3 | Phase1.Tests | 30/30 grupos. Datos, persistencia, iconos, seguimiento, acciones y AppBar. Incluye retirada rechazada y reintento de Dispose con Shell simulada |
| 4 | --window-integration | Aprobado. Dock WinForms real con fuente de eventos, ventanas y acciones simuladas. Hasta 17 ventanas, cambios efectivos, botones retirados y cierre |
| 5 | --window-action-live | Aprobado. Win32 y tracker reales sobre proceso auxiliar propio. Minimización, restauración y rechazo del HWND obsoleto. La activación admite la denegación de foco prevista por Windows |
| 6 | --appbar-mode-smoke y --measure-profile-appbar | Ambos aprobados. Diseño y cierre con Shell simulada, seguido de negociación y recuperación del escritorio reales |
| 7 | --dock-smoke | 5/5. Tema en vivo y reapertura, perfiles, iconos y persistencia en proceso nuevo, integración de ventanas y superficie/teclado/cierre. Datos temporales |
| 8 | --resource-smoke | 6/6. Ráfaga, cierre desde callback, lectura lenta, exclusión del hilo de interfaz, cancelación de iconos y acción encolada |
| Adicional | --launch-smoke | 3/3 presentaciones reales. Se ejecutó antes de la última corrección de retirada y lectura de área, en una sesión aparte de la serie comparada |

Desde la raíz, en Windows con el SDK y el Desktop Runtime .NET 10 x64, ejecutar en el escritorio interactivo. Para un SDK portátil, definir `DOTNET_ROOT` y usar su ejecutable de dotnet. Mantener los mismos monitores, DPI, ventanas y perfil entre mediciones y evitar interacción durante las muestras. El ensayo de reserva comprueba el **monitor primario**.

```powershell
dotnet build TaskbarStudio.slnx -c Release -p:PlatformTarget=x64 -t:Rebuild
$phase1 = '.\tests\Phase1.Tests\bin\Release\net10.0-windows\Phase1.Tests.exe'
& .\tests\Phase0.Tests\bin\Release\net10.0-windows\Phase0.Tests.exe
& $phase1
& $phase1 --window-integration
& $phase1 --window-action-live
& $phase1 --appbar-mode-smoke
& $phase1 --measure-profile-appbar
& $phase1 --dock-smoke
& $phase1 --resource-smoke
& .\tests\Measure-Dock63.ps1
& $phase1 --launch-smoke
```

`Measure-Dock63.ps1` arranca un dock en modo flotante con el perfil habitual, toma muestras externas A/B/C/G y cierra normalmente sus propios procesos. `--measure-profile-appbar` ejecuta D/E/F con datos aislados y una reserva breve. `--launch-smoke` va al final para que las aplicaciones que abre no cambien la carga de una comparación. Ninguna de estas mediciones requiere cerrar aplicaciones personales.

## Archivos de 6.3 y seguimiento

- Producto: `src/FloatingDock/Program.cs`, `src/FloatingDock/WindowIconProvider.cs`, `src/WindowTracking/WindowTracker.cs`, `src/WindowTracking/Win32WindowPlatform.cs` y `src/AppBarSupport/Win32AppBarPlatform.cs`.
- Pruebas: `tests/Phase1.Tests/BarSmoke.cs`, `Program.cs`, `WindowIntegrationSmoke.cs`, `WindowTrackerTests.cs`, `DockPositionModeTests.cs` y el nuevo `DockMeasurements.cs` en ese directorio. Medidor externo nuevo en `tests/Measure-Dock63.ps1`.
- Informe: este documento. Los demás cambios locales de 6.2 permanecen en la rama de trabajo.

Para la siguiente validación manual conviene repetir el smoke de lanzamiento en otra versión de Calculadora y la reserva en un monitor secundario con otro DPI. Si vuelve a aparecer crecimiento sostenido, repetir la misma secuencia de ventanas y localizar qué objetos sobreviven en el mismo proceso antes de introducir más cambios. La evidencia actual respalda la corrección de retención y de enumeraciones redundantes. El horizonte medido es de segundos y no permite estimar tendencias de larga duración.
