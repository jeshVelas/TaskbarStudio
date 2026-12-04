# Iteración 2.6A · Sistema visual e iconos del dock

FloatingDock incorpora seis dibujos del paquete del usuario. Búsqueda, Explorador y Configuración muestran su función directamente. Audio y Conexiones combinan el dibujo con el estado que conoce la aplicación. El reloj flotante incorpora el calendario junto a la hora y la fecha. La AppBar conserva las dos líneas del reloj y su reserva de 72 unidades lógicas.

## Inventario verificado

Directorio de origen `src/iconsdesing/taskbar_minimal_icons_svg_png_ico/`. Cada nombre de la tabla identifica los tres archivos `svg/<nombre>.svg`, `png/<nombre>.png` e `ico/<nombre>.ico`. El archivo 49 es `README.txt`. La huella visible indica el ancho y el alto del rectángulo de píxeles con alfa mayor que cero del PNG de 256 px.

| Nombre base exacto | Huella visible (px) | Correspondencia en esta versión |
| --- | ---: | --- |
| `01_menu_inicio` | 186 × 186 | Sin asignar. El menú del dock remite a la tecla Windows. |
| `02_busqueda` | 190 × 190 | Buscar en Documentos. |
| `03_vista_tareas` | 186 × 186 | Sin asignar. Los grupos de ventanas tienen su propio selector. |
| `04_explorador_archivos` | 215 × 172 | Lanzador y grupo reconocido del Explorador, con vista previa en perfiles. |
| `05_navegador_web` | 196 × 182 | Sin asignar. |
| `06_tienda_aplicaciones` | 192 × 211 | Sin asignar. |
| `07_ajustes` | 210 × 210 | Acceso existente a las páginas de Configuración de Windows. |
| `08_correo` | 208 × 154 | Sin asignar. |
| `09_chat` | 226 × 186 | Sin asignar. |
| `10_musica` | 158 × 176 | Sin asignar. El control de volumen usa el altavoz. |
| `11_terminal` | 198 × 182 | Sin asignar. |
| `12_calendario` | 204 × 198 | Botón que abre el calendario desde el reloj flotante. |
| `13_wifi` | 224 × 172 | Conexiones. El distintivo expresa el enlace Wi‑Fi y el tooltip informa de Ethernet. |
| `14_bateria` | 213 × 116 | Sin asignar. |
| `15_volumen` | 202 × 168 | Botón Audio, con variantes de presentación derivadas del mismo dibujo. |
| `16_notificaciones` | 190 × 221 | Sin asignar. La bandeja identifica a Taskbar Studio con su ICO de aplicación. |

Los 16 SVG declaran dimensiones de 24 × 24 y `viewBox="0 0 24 24"`, con fondo transparente y trazo `#C2DCF9`. El grosor es 1,65 salvo Vista de tareas (1,5) y Wi‑Fi (1,75). Los 16 PNG son RGBA de 256 × 256, con alfa de 0 a 255. Los 16 ICO contienen fotogramas cuadrados de 16, 24, 32, 48, 64, 128 y 256 px con fondo transparente. En los fotogramas de 16 px de Vista de tareas, Explorador, Calendario y Volumen el suavizado deja el máximo de alfa por debajo de 255.

Los 49 archivos tienen hashes SHA-256 distintos. Para cada diseño, el fotograma ICO de 256 px y el PNG tienen exactamente los mismos píxeles RGBA. El paquete ofrece una variante cromática. El azul original sobre la superficie blanca de Minimal Light tiene un contraste de 1,41 a 1. El catálogo conserva la transparencia y cambia la tinta en memoria.

Antes de editar el README se reprodujo la huella original `52796198992f241823b08fd47887509e3fc3aaa7871f533f17fc84d6ce41d657` al concatenar los 49 digests SHA-256 binarios en orden de ruta y calcular el SHA-256 del conjunto. Se validó el XML de cada SVG, el alfa de cada PNG y la decodificación de los siete tamaños de cada ICO. El directorio contiene únicamente las tres series y su README.

La comparación individual de 2.6A.1 confirmó que el único cambio entre los 49 archivos fue la ampliación autorizada de `README.txt`. Con ese README, la huella conjunta fue `df4ba65d8a6da0556a277d3cfc9d4f6b5d837b06c9808b0c4783f29cc2341184`. Al cierre de 2.6A.2, las **48 imágenes originales** conservan su huella conjunta `cad51ba5d660c8040a18f07c5d7f364244500dd1abb856cbf4f0814902472a50`. La huella de los 49 archivos con el README definitivo es `e0d88ae81ba0716715634728215959c0389ddb3325794072087a7af51706b4a8`.

### Procedencia y condiciones de distribución

El desarrollador dirigió la generación de los 16 diseños en la aplicación web de Google Gemini Apps y seleccionó los recursos para Taskbar Studio. La fecha de revisión de las condiciones es el **3 de diciembre de 2026**. [Aplicación utilizada](https://gemini.google.com/)

- **Gemini Apps.** Google indica en sus términos generales que no reclama la propiedad del contenido original generado. La ayuda contempla la publicación de resultados y remite a las condiciones del servicio y a la política de usos prohibidos, que exige respetar la propiedad intelectual y otros derechos de terceros. La revisión no identificó una prohibición general de incorporar estos gráficos a un producto comercial. La generación asistida por IA no acredita exclusividad ni despeja por sí sola los derechos sobre formas concretas. [Términos de Google](https://policies.google.com/terms) · [Ayuda oficial de Gemini Apps](https://support.google.com/gemini/answer/14286560) · [Política de usos prohibidos](https://policies.google.com/terms/generative-ai/use-policy)
- **Diseños de terceros.** Se revisaron los 16 símbolos a la vista y sus SVG. Inicio tiene cuatro contornos redondeados en cuadrícula y el navegador una órbita alrededor de un círculo. Son asociaciones visuales a tener en cuenta en el contexto de una barra de Windows. Ninguno de los dos está asignado al dock. La inspección visual no constituye una autorización de marca. [Directrices de marcas e iconos de Microsoft](https://www.microsoft.com/en-us/legal/intellectualproperty/trademarks)
- **Ajustes.** El contorno de `07_ajustes.svg` comparte con `settings.svg` de Feather numerosas coordenadas y curvas en el mismo orden. El proyecto trata por precaución el engranaje como potencialmente derivado de Feather. La atribución de Cole Bemis y el texto MIT completo acompañan a sus representaciones SVG, PNG e ICO, incluido el PNG incrustado en FloatingDock. El archivo de avisos se copia junto al ejecutable al compilar y al publicar. La atribución se limita a Ajustes. [Aviso del proyecto](../THIRD_PARTY_NOTICES.md) · [Original de Feather](https://github.com/feathericons/feather/blob/main/icons/settings.svg) · [Licencia de Feather](https://github.com/feathericons/feather/blob/main/LICENSE)
- **Repositorio público.** No se encontró una licencia general del proyecto en el árbol auditado ni una concesión independiente sobre el paquete. En GitHub, hacer público el repositorio permite a otros verlo y bifurcarlo dentro del servicio. El README respeta ese alcance. Una futura licencia general requeriría revisar expresamente qué recursos cubre y cómo se conservan los avisos de terceros. [Condiciones de GitHub, apartado D](https://docs.github.com/en/site-policy/github-terms/github-terms-of-service#d-user-generated-content)

## Catálogo, prioridad y ciclo de vida

El proyecto incrusta seis PNG originales, 81 819 bytes en total, con nombres de manifiesto estables. Se usan rutas relativas durante la compilación. El ejecutable distribuido lee los recursos de su ensamblado. Los SVG quedan como fuentes editables y los ICO quedan disponibles para destinos nativos que necesiten esos símbolos. La bandeja conserva `TaskbarStudio.ico`. Las ventanas secundarias conservan su presentación de esta fase.

`VisualCatalog` lee y decodifica el conjunto una sola vez en un trabajador. Reutiliza el decodificador de imágenes del proyecto. Cada recurso válido ocupa 128 × 128 × 4 bytes de píxeles administrados, 384 KiB para el conjunto completo. La lectura, la validación y la decodificación de los PNG integrados se hacen fuera del hilo WinForms. Mientras carga, el formulario puede pintar sus alternativas. Cuando el catálogo está disponible se actualizan las imágenes del dock abierto. Cada bitmap de presentación pertenece a su control. Al sustituirlo o destruir el control se libera. Los repintados reutilizan la imagen instalada.

Las referencias de perfil y tema siguen pasando por `IconRenderer` y su caché acotada. El orden para lanzadores y grupos reconocidos es **perfil → tema → integrado → alternativa**. El tinte solo se aplica a los símbolos del catálogo. El Explorador conserva su dibujo anterior como alternativa. Bloc de notas y Calculadora mantienen sus dibujos integrados. Para un grupo sin lanzador conocido se utiliza el icono de su ventana y, cuando falta, la silueta genérica. Los perfiles existentes siguen usando el mismo formato y la misma ubicación. La vista previa sigue la selección, incluidos los cambios pendientes de aplicar.

## Estilo y estados observables

| Elemento | Minimal Dark | Minimal Light |
| --- | --- | --- |
| Fondo / superficie | `#191C20` / `#272C32` | `#EDF0F2` / `#FFFFFF` |
| Texto / separador | `#F4F5F7` / `#69737F` | `#18212B` / `#647587` |
| Tinta de icono | `#C2DCF9` | `#274F76` |
| Contraste del trazo pleno sobre la superficie | 9,98 a 1 | 8,51 a 1 |
| Contraste del texto sobre la superficie | 12,90 a 1 | 16,26 a 1 |
| Icono nominal / espacio entre controles | 28 / 6 unidades | 24 / 4 unidades |

`StudioStyle` resuelve colores desde el tema, tipografía de interfaz de WinForms, márgenes, tinta, borde, estados del botón y tiempos de tooltip. El radio nominal es de 9 unidades a 96 DPI. Para hover se mezcla un 10 % de tinta de texto con la superficie y para pulsación un 22 %. Los grupos activos usan el borde de acento y mantienen los puntos y las marcas de minimización. El foco usa el segundo marco interior de `KeyboardIndicator`. Los controles deshabilitados conservan el tratamiento nativo de WinForms. En alto contraste se emplean los colores de Windows. Los temas locales usan su propio color de texto para el dibujo. Las etiquetas accesibles y los tooltips siguen disponibles en modo compacto.

- **Audio.** Con el panel cerrado se muestra el cono del altavoz. Con lectura confirmada, el sonido habilitado muestra las ondas y el silencio muestra una cruz. La pérdida del dispositivo y el cierre del panel vuelven al cono neutro. La suscripción de Core Audio conserva la vida del panel.
- **Conexiones.** El distintivo dibuja ✓, ×, –, … o ? para conectado, desconectado, radio apagada, transición o desconocido. La descripción accesible mantiene los detalles del enlace, las restricciones y Ethernet.
- **Calendario.** En flotante se reservan 18 unidades para el icono junto a la hora y fecha. En vertical, ambas líneas ocupan todo el ancho disponible. El calendario continúa accesible desde el mismo botón por teclado.
- **Geometría.** Los accesos compactos conservan 34 unidades de ancho en flotante. En vertical se usa el ancho negociado con el Shell. El tamaño de la imagen se limita al espacio interior del botón, incluidos los grupos y los lanzadores con icono propio.

## Archivos de implementación y pruebas

| Directorio | Archivos |
| --- | --- |
| `src/FloatingDock/`, nuevos | `VisualCatalog.cs`, `StudioStyle.cs` |
| `src/FloatingDock/`, integración | `FloatingDock.csproj`, `Program.cs`, `BarAppearance.cs`, `BarItem.cs`, `IconRenderer.cs`, `DockGroups.cs`, `DockClock.cs`, `AudioPanel.cs`, `ConnectionsPanel.cs`, `ThemeSettings.cs` |
| `src/ApplicationGrouping/` | `ApplicationGroups.cs` documenta el orden de resolución visual. |
| `tests/Phase1.Tests/` | Nuevo `VisualCatalogTests.cs`. Cambios en `Program.cs`, `DockSmoke.cs`, `Icons.cs`, `AudioSmoke.cs`, `DockMeasurements.cs`, `GroupAccessibilitySmoke.cs` y `ConnectionPresentationSmoke.cs`. |
| Raíz del repositorio | `THIRD_PARTY_NOTICES.md` contiene el aviso que se distribuye con FloatingDock. `.gitattributes` conserva los finales de línea originales del paquete gráfico y el tratamiento binario de PNG e ICO. |
| `docs/` | Este informe, `ITERACION-2.6A.md`. |

## Validación y reproducción

Comandos desde la raíz con Windows x64 y el SDK .NET 10.

```powershell
dotnet build TaskbarStudio.slnx -c Release -p:PlatformTarget=x64
.\tests\Phase0.Tests\bin\Release\net10.0-windows\Phase0.Tests.exe
$suite = '.\tests\Phase1.Tests\bin\Release\net10.0-windows\Phase1.Tests.exe'
& $suite
& $suite --visual
& $suite --measure-visual
git diff --check
.\src\FloatingDock\bin\Release\net10.0-windows\FloatingDock.exe
```

La prueba visual recorre las dos paletas, los seis recursos, una fuente ausente y una dañada. Comprueba transparencia, proporciones y el centrado del engranaje mediante píxeles. Entrega `WM_DPICHANGED` al HWND de prueba a 96, 120, 144 y 192 DPI, en horizontal y vertical, y comprueba los límites y la intersección de los botones. La reserva simulada ofrece como máximo 72 píxeles físicos, lo que también ejercita el ajuste de los grupos en un borde estrecho. Comprueba el foco con Tab inverso, la reutilización en repintados y la liberación de las imágenes al cerrar. Los smokes de audio, conexiones, grupos y perfiles verifican los cambios en sus entradas normales.

También se compiló una variante aislada con `-p:DockArtworkFolder=__missing_visual_pack__`. Pasaron los cinco grupos de `--dock-smoke` con el paquete ausente. Se verificaron de nuevo los seis recursos y el diseño con `--visual` en la compilación de entrega.

Resultados del 3 de diciembre de 2026 sobre Windows 11 build 26200, escritorio real a 120 DPI y SDK portátil 10.0.404. La solución compiló sus 11 proyectos en Release con cero advertencias y cero errores. El ejecutable de FloatingDock declara máquina PE AMD64 (`0x8664`). `git diff --check` terminó con código cero.

| Cobertura | Ejecución y resultado |
| --- | --- |
| Fase 0, Fase 1 y agrupación | Pasaron 13 pruebas de Fase 0, 30 grupos de Fase 1 y 15 pruebas de `--grouping`. Pasó la observación real `--grouping-observe`. `Test-NativeTrial.ps1` verificó la consulta y la protección por posición sin cambiar la ocultación. |
| Catálogo, perfiles, teclado y grupos | Pasaron `--visual`, `--dock-smoke` y los seis grupos de `--group-smoke`. En la primera ejecución en segundo plano Windows indicó `Focusable` al consultar el foco. La repetición en primer plano y la regresión final pasaron la comprobación de `Focused`. |
| Ventanas y cierre | Pasaron `--resource-smoke`, `--window-integration`, `--window-action-live` y `--launch-smoke` para los tres lanzadores existentes. |
| Audio y conexiones | Pasaron `--audio`, `--connections` y sus variantes `--audio-read-only` y `--connections-read-only`. El enlace Wi‑Fi conectado coincidió entre Windows, el panel y el dock. Ethernet figuraba desconectado. |
| Búsqueda, calendario y Configuración | Pasaron `--system-access`, `--clock-calendar` y `--windows-settings`. El despacho de las páginas de Configuración se probó con un adaptador simulado. |
| AppBar y bandeja | Pasaron `--appbar-mode-smoke`, `--clock-appbar-live`, `--tray` y `--tray-shell`. La reserva real midió 90 × 1080 px. El reloj ocupó 78 × 50 px. Se comprobó la recuperación del área de trabajo. |
| Mediciones existentes | Pasaron `--measure-profile-appbar`, `--measure-tray`, `--measure-audio` y `--measure-connections`. Las tres muestras de conexiones contaron cero eventos de pintura del formulario durante sus intervalos de dos segundos. |

### Auditoría final de publicación del 3 de diciembre de 2026

La compilación aislada de los 11 proyectos en Release x64 con el SDK 10.0.404 terminó con cero advertencias y cero errores. Se verificó la cabecera AMD64 del ejecutable de FloatingDock. Los resultados siguientes corresponden a esta pasada final.

| Pruebas | Resultado |
| --- | --- |
| Fase 0, Fase 1 y `--grouping` | Pasaron 13 pruebas, 30 grupos y 15 pruebas, respectivamente. |
| `--dock-smoke`, `--window-integration`, `--window-action-live`, `--appbar-mode-smoke` | Pasaron los cambios de perfil, tema e icono, el manejo de ventanas y la transición de AppBar simulada. |
| `--system-access`, `--clock-calendar`, `--windows-settings`, `--tray`, `--tray-shell` | Pasaron búsqueda, reloj y calendario, Configuración y bandeja. |
| `--audio`, `--audio-read-only`, `--connections`, `--connections-read-only` | Pasaron los escenarios simulados y las lecturas reales. Windows, el panel y el dock coincidieron en el estado Wi-Fi conectado. |
| `--group-smoke` | Falló la primera prueba, `GroupAccessibility`. La comprobación del botón anclado esperaba el estado accesible `Focused` y obtuvo `Focusable`. El diagnóstico indicó que el dock estaba fuera de primer plano. |
| `--resource-smoke`, `--visual`, `--clock-appbar-live` | Pendientes de repetición en esta pasada. La ejecución se detuvo al fallar accesibilidad. |

### Corrección de accesibilidad y regresión de 2.6A.1

El botón previsto era el grupo anclado `owned-launcher` («Aplicación de prueba»). Tab debía llevar el foco al grupo temporal y Mayús+Tab devolverlo al anclado. La prueba llamaba a `Activate()` y `Focus()` sin verificar el primer plano. Se reprodujo el caso en segundo plano con `SetForegroundWindow=False`, formulario inactivo, `tile.Focused=True` en el hilo de WinForms y estado accesible `Focusable`. Este último expresa que el botón puede recibir foco. Con el dock en primer plano, el proveedor informó también `Focused`, que identifica al poseedor del foco. El diagnóstico anterior no permite distinguir si el dock nunca obtuvo el primer plano o si lo perdió antes de la lectura. [Activación en Windows](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setforegroundwindow) · [Alcance del foco del hilo](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getfocus)

La corrección está en `tests/Phase1.Tests/GroupAccessibilitySmoke.cs`. Si hace falta, la prueba solicita la activación una vez y procesa mensajes durante un máximo de tres segundos. Comprueba el primer plano durante la navegación, los estados accesibles de ambos botones y los píxeles del marco visible. `ConnectionPresentationSmoke.cs` comparte la comprobación existente del marco. `Program.cs` informa `BLOCKED` y devuelve código 2 cuando falta el escritorio requerido. Un estado de foco incorrecto con el dock en primer plano sigue provocando un fallo. Para reproducir, ejecutar `& $suite --group-smoke` desde una consola interactiva en primer plano con permisos normales.

| Tipo de comprobación | Resultado de la nueva pasada |
| --- | --- |
| Compilación | Los 11 proyectos de `TaskbarStudio.slnx` compilaron en una salida temporal con el SDK 10.0.404, Release x64, cero advertencias y cero errores. Cabecera PE AMD64 confirmada. |
| Unitarias y de integración local | Fase 0, 13 pruebas. Fase 1, 30 grupos. `--grouping`, 15 pruebas. Todas pasaron, incluidas persistencia, prioridad de iconos, ventanas y AppBarSupport. |
| Servicios simulados con controles reales | Pasaron `--dock-smoke`, `--window-integration`, `--appbar-mode-smoke`, `--system-access`, `--windows-settings`, `--tray`, `--audio` y `--connections`. Se ejercitaron temas, perfiles, búsqueda, teclado, representaciones dinámicas y cierre. |
| Catálogo, DPI y recursos | Pasaron `--visual` y `--resource-smoke`. Se verificaron los seis recursos y sus alternativas, 96/120/144/192 DPI, reutilización de bitmaps en repintados y liberación al cerrar. |
| Accesibilidad interactiva | Primera invocación desde el proceso de automatización: una prueba bloqueada por falta de primer plano (código 2) y cinco aprobadas. Repetición desde una consola visible: seis aprobadas, código 0. El grupo anclado informó `Focused, Focusable` tras Mayús+Tab en las cuatro combinaciones de Minimal Dark, Minimal Light, flotante y AppBar simulada. El contraste del marcador minimizado fue 12,90 y 16,26, respectivamente. |
| Windows y Shell reales | Pasaron `--window-action-live`, `--clock-calendar`, `--clock-appbar-live`, `--tray-shell`, `--audio-read-only`, `--connections-read-only` y `--launch-smoke`. `--grouping-observe` terminó con código 0. La AppBar real reservó 90 × 1080 px a 120 DPI, con 78 × 50 px para el reloj. |
| Pruebas físicas manuales | El usuario confirmó las 12 de 2.6A. No se registró una nueva sesión física de prueba en 2.6A.1. |

La corrección solo se ejecuta en el proceso de pruebas. El dock conserva el mismo código de producción de 2.6A y, por tanto, el cambio de foco no introduce temporizadores, activación repetida, repintados ni carga persistente en la aplicación. En una ejecución adicional de `--measure-visual`, los tres cierres terminaron con 26 objetos GDI y 12 USER. Esta muestra breve complementa las mediciones originales.

### Cierre de 2.6A.2 · 3 de diciembre de 2026

La solución completa compiló en Release x64 en una salida aislada con el SDK 10.0.404. Los 11 proyectos terminaron con cero errores y cero advertencias. En el escritorio interactivo pasaron las seis pruebas de `--group-smoke`, las seis de `--resource-smoke` y las dos de `--visual`. El botón anclado informó `Focused, Focusable` en las cuatro combinaciones de tema y modo. La regresión completa de 2.6A.1 queda registrada arriba.

Se comparó el texto MIT de `THIRD_PARTY_NOTICES.md` con el original de Feather y se verificó la integridad de las 48 imágenes. Tanto la compilación como `dotnet publish` de FloatingDock generaron una copia del aviso junto a `FloatingDock.exe`, idéntica en bytes a la de la raíz del proyecto.

## Coste observado

Se midió el dock antes de integrar el paquete. Para comparar ambos ejecutables en la misma sesión se recompiló además el código de `70d550b` en un directorio temporal. El arnés de medición era idéntico en ambas versiones. Se ejecutaron tres procesos por versión en el orden base, 2.6A, 2.6A, base, base, 2.6A. La tabla recoge la mediana de cada contador.

| Muestra | Duración base → 2.6A | Privada base → 2.6A (MiB) | Working set base → 2.6A (MiB) | GDI / USER base → 2.6A |
| --- | ---: | ---: | ---: | --- |
| Ejecutable real, aparición de su ventana principal | 387 → 480 ms | 15,34 → 19,08 | 61,05 → 66,43 | 29 / 41 → 29 / 41 |
| Primera apertura del formulario aislado | 231,3 → 244,9 ms | 13,86 → 17,33 | 54,40 → 59,73 | 26 / 25 → 26 / 26 |
| Seis cambios de tema del tercer ciclo | 384,4 → 435,7 ms | 24,93 → 26,70 | 77,39 → 79,36 | 31 / 35 → 31 / 35 |
| Tercer cierre del formulario | 15,6 → 20,9 ms | 24,85 → 26,57 | 77,37 → 79,41 | 26 / 12 → 26 / 12 |

En la primera fila se cronometró desde el lanzamiento hasta detectar el título de FloatingDock, con sondeos cada 15 ms. Se tomaron los contadores un segundo después y se cerró cada proceso normalmente. Los tiempos individuales de arranque fueron 471, 377 y 387 ms para la base y 1926, 480 y 377 ms para 2.6A. Las medianas muestran 3,74 MiB más de memoria privada y 5,38 MiB más de memoria residente. Con tres procesos por versión, estas diferencias de tiempo y memoria no demuestran causalidad.

Las otras filas usan `--measure-visual`, con perfiles temporales y servicios de ventanas y conexiones simulados. Cada proceso abrió y cerró el dock tres veces y aplicó seis cambios de tema por apertura mediante el diálogo real. Los tres cierres de cada ejecución comparativa terminaron con 26 GDI y 12 USER. La prueba de liberación comprobó también que las imágenes capturadas antes de cerrar ya estaban desechadas. Las lecturas de memoria incluyen WinForms, JIT, recolector y diálogos. Queda pendiente la observación prolongada y el traslado entre monitores físicos de DPI distinto.

## Aceptación manual

El usuario confirmó que las **12 de 12 comprobaciones manuales** de la Iteración 2.6A fueron satisfactorias. La confirmación recibida es conjunta. La guía de reproducción agrupa los escenarios visuales por tarea.

1. Alternar los dos temas y un perfil con Explorador personalizado. Comprobar color y transparencia de la vista previa, el lanzador y el grupo con ventanas abiertas.
2. Mover el dock entre monitores físicos de distinta escala. Alternar flotante y AppBar, revisar el reloj con el formato regional habitual y recorrer los botones con Tab y Mayús+Tab. Probar un grupo múltiple con Narrador y alto contraste.
3. Abrir Audio, cambiar el silencio y cerrar el panel. Comparar las marcas de Conexiones con el enlace que informa Windows. Comprobar que el calendario recupera el foco al cerrarse.

## Pendientes de diseño para la Iteración 2.6B

Aplicar primero las superficies, separadores y tipografía comunes a búsqueda y calendario. Continuar con las filas y botones de audio y conexiones. Revisar al final los cuadros de perfiles y menús, con pruebas de teclado, contraste y recursos en cada cambio.
