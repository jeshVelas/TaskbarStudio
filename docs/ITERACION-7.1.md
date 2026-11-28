# Iteración 7.1 · Identidad de aplicación y grupos de ventanas

Base local: `feature/phase-1-foundation` en `f120221bdb8b24889caa3d9d0cc5ed4d0889abbe`. El dock mantiene un modelo de grupos en memoria. Los controles y los clics siguen el recorrido de 6.3. Por ejemplo, en la prueba de integración, 17 ventanas de la misma aplicación producen un grupo con 17 miembros y siguen apareciendo como 17 botones.

## De la ventana al grupo

| Componente | Datos anteriores | Papel en 7.1 |
|---|---|---|
| `IBarItem` / `LauncherItem` | ID fijo, etiqueta, icono, visibilidad por perfil y destino de lanzamiento | El lanzador también expone al modelo su ruta y, para las tres aplicaciones integradas, el identificador conocido de Windows. El ID del acceso sigue siendo el mismo al cambiar de tema. |
| `WindowBarItem` / `WindowActions` | Ventana concreta, HWND, PID, hilo, estado y acción | Cada acción sigue recibiendo una ventana concreta. WindowActions conserva su validación de identidad, elegibilidad e integridad al actuar. |
| `WindowTracking` | El candidato tenía la ruta de imagen, pero la ventana publicada sólo llevaba HWND, PID, hilo, nombre de proceso, título y estado | La enumeración consulta metadatos de aplicación. Publica una identidad tipada si puede resolverla. El tracker distingue vidas observadas de una ventana y entrega instantáneas con revisión creciente. |
| Perfil y tema | Tres accesos configurables, visibilidad y referencias a recursos de icono | Alimentan los pines y la prioridad del icono al iniciar el dock y después de aplicar el perfil. Se utiliza el esquema de perfiles existente. |
| `ApplicationGrouping` | Biblioteca nueva | Depende de WindowTracking y Personalization. Recibe lanzadores, perfil, tema e instantáneas. Funciona sin formularios, procesos auxiliares ni handles gráficos. |

Un grupo conserva su clave, el lanzador fijado cuando corresponde, los miembros y la ventana activa. Expone el total, el número de minimizadas y el estado individual. El grupo temporal desaparece al perder su último miembro. Un pin conserva su grupo vacío. Cambiar el foco actualiza los miembros afectados y preserva los objetos de grupo existentes. Aplicar otro perfil puede convertir un grupo temporal en fijado o viceversa sin volver a consultar el escritorio.

## Cómo se atribuye una ventana

- **Ventana directa.** Se lee la propiedad explícita `System.AppUserModel.ID` del HWND. Si la propiedad está vacía, se usa el AppUserModelID del proceso cuando está disponible. Cuando Windows confirma su ausencia, se admite la ruta absoluta de un ejecutable identificable. El modelo conserva el identificador completo del paquete, incluida la entrada de aplicación después de `!`. Dos entradas de la misma familia pueden pertenecer a grupos distintos. [Propiedad de ventana](https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shgetpropertystoreforwindow) · [Identidad de proceso](https://learn.microsoft.com/en-us/windows/win32/api/appmodel/nf-appmodel-getapplicationusermodelid)
- **Ventana alojada.** Para atribuir contenido de otro proceso se verifican la clase `ApplicationFrameWindow` y la ruta del `ApplicationFrameHost.exe` del sistema. Se consideran descendientes `Windows.UI.Core.CoreWindow`, se vuelve a comprobar su propietario y su raíz, y se exige que todos los descendientes pertinentes tengan un AppUserModelID empaquetado concordante. Un identificador explícito de paquete en el marco también sirve si ningún descendiente lo contradice. Un marco vacío sin identificador, ilegible o con identidades contradictorias queda separado.
- **Aplicación clásica.** La ruta se normaliza de forma léxica, sin abrir el ejecutable. Se unifican separadores, componentes relativos dentro de una ruta absoluta y la letra de unidad. Se conserva el resto de las mayúsculas para respetar directorios sensibles a ellas. El código rechaza rutas relativas, rutas de dispositivo y rutas que no terminan en `.exe`. Los hosts compartidos conocidos necesitan una identidad más fuerte. El respaldo por ruta de Explorer se limita a ventanas de carpeta.
- **Documentos y procesos múltiples.** Documentos con títulos distintos o procesos con PID distintos se agrupan si comparten identidad. Coincidir en título, nombre corto, familia de paquete o PID es insuficiente. Una ventana sin identificación recibe una clave individual. Si la evidencia cambia o deja de ser concluyente, se vuelve a evaluar la pertenencia.
- **Lanzadores.** El catálogo de código relaciona el ejecutable de cada acceso integrado con su AppUserModelID conocido. Así, una ventana empaquetada de Calculadora puede coincidir con el lanzador de `calc.exe`. Sólo se utilizan las correspondencias declaradas. Los perfiles siguen guardando preferencias y referencias a iconos.
- **Icono representativo.** Se consulta primero la personalización del perfil y luego el recurso del tema. Un grupo temporal puede recurrir al icono de una ventana miembro. Completan la cadena el dibujo integrado, si se conoce, y el icono genérico. El modelo conserva referencias a recursos y a la instancia de ventana. Un recurso configurado puede acompañar a un grupo temporal si el usuario oculta el acceso.

## Orden, coste y límites

La instancia de ventana se identifica mediante HWND, PID, hilo y un número de vida asignado por el tracker. El título, el foco y la minimización pueden cambiar dentro de la misma vida. Una desaparición observada o un cambio de propietario o hilo dan lugar a una vida nueva. Si Windows destruye y reutiliza el mismo HWND en el mismo PID e hilo entre dos observaciones, sin dejar rastro en las instantáneas, esos datos no permiten distinguir ambas vidas. La revisión de la instantánea evita que una entrega antigua resucite ventanas cerradas.

Se aprovechan las reconciliaciones por WinEvent de 6.3. El trabajador existente filtra ventanas elegibles, abre cada proceso consultado como máximo una vez por pasada y reutiliza sus metadatos también para contenido alojado. Las consultas del Shell y de procesos se hacen fuera del hilo del formulario. El consumidor del modelo realiza una pasada lineal por la instantánea; las entregas duplicadas se descartan por revisión. En el cierre se comprueba la señal de parada entre ventanas y descendientes. Los handles de proceso, los valores de propiedad y las referencias COM se liberan tras la lectura. Los títulos sólo forman parte de la descripción volátil de ventanas abiertas.

El coste adicional depende de los HWND elegibles, los PID distintos y el número de descendientes en los marcos. Un escritorio con muchas ventanas y cambios frecuentes puede provocar más lecturas del almacén de propiedades. Una llamada nativa ya iniciada puede terminar después de solicitar la parada. Esta iteración no midió CPU ni latencia. Una caché prolongada de propietarios o de contenido alojado requeriría demostrar primero que se invalida al reutilizar PID y HWND.

Los identificadores explícitos son declaraciones de las aplicaciones. Windows también emplea identificadores internos que las aplicaciones no pueden recuperar. Los perfiles de navegador, intérpretes o hosts de terceros sin identidad específica pueden resultar indistinguibles cuando comparten ejecutable. Los hosts conocidos sin evidencia suficiente quedan separados. Dos copias, alias o variantes de ruta del mismo programa también pueden quedar separadas. La observación de esta máquina cubre las aplicaciones instaladas aquí; conviene comprobar otros hosts, versiones de paquetes y denegaciones de acceso en equipos reales. [Comportamiento documentado de los AppUserModelID](https://learn.microsoft.com/en-us/windows/win32/shell/appids)

## Validación

| Ejecución | Resultado |
|---|---|
| Release x64 | 11 proyectos, 0 advertencias, 0 errores |
| Fase 0 | 13/13 |
| Fase 1 | 30/30 grupos |
| `--grouping` | 15/15 pruebas deterministas. Pines con cero, una y varias ventanas, grupos temporales, identidades similares y desconocidas, marcos/paquetes, apertura y cierre, foco, minimización, perfiles, reutilización de HWND, revisiones, iconos y liberación |
| `--dock-smoke` | 5/5. Incluye perfiles e iconos en formularios reales e integración con ventanas simuladas. Se comprueba que el perfil aplicado cambia los pines y que el grupo de 17 ventanas conserva 17 botones |
| `--resource-smoke` | 6/6. Cierre, señales, consulta propia y cancelación |
| `--grouping-observe` | Lectura real del escritorio. 5 ventanas identificadas, 5 grupos, una ventana asociada a cada uno de los tres pines. Sólo se imprimieron recuentos e IDs de los accesos integrados |

Desde la raíz del repositorio se puede repetir la validación con un SDK .NET 10 x64 y el Desktop Runtime correspondiente. La sonda de observación es opcional y sus recuentos dependen del escritorio abierto.

```powershell
dotnet build TaskbarStudio.slnx -c Release -p:PlatformTarget=x64 -t:Rebuild
& .\tests\Phase0.Tests\bin\Release\net10.0-windows\Phase0.Tests.exe
$phase1 = '.\tests\Phase1.Tests\bin\Release\net10.0-windows\Phase1.Tests.exe'
& $phase1
& $phase1 --grouping
& $phase1 --dock-smoke
& $phase1 --resource-smoke
& $phase1 --grouping-observe
git diff --check
```

## Archivos de esta iteración

| Directorio | Creados | Modificados |
|---|---|---|
| Raíz | — | `TaskbarStudio.slnx` |
| `src/ApplicationGrouping/` | `ApplicationGrouping.csproj`, `ApplicationGroups.cs` | — |
| `src/WindowTracking/` | `ApplicationIdentity.cs`, `WindowAppIdProperty.cs` | `IWindowPlatform.cs`, `TrackedWindow.cs`, `Win32WindowPlatform.cs`, `WindowCandidate.cs`, `WindowEnumerator.cs`, `WindowTracker.cs` |
| `src/FloatingDock/` | — | `BarItem.cs`, `FloatingDock.csproj`, `Program.cs` |
| `tests/Phase1.Tests/` | `ApplicationGroupTests.cs` | `DockSmoke.cs`, `Program.cs`, `WindowIntegrationSmoke.cs`, `WindowTrackerTests.cs` |
| `docs/` | `ITERACION-7.1.md` | — |

**Para 7.2.** Usar `ApplicationGroup.Key` para asociar cada control a un grupo y conservar su control cuando cambia el foco. Al elegir una ventana, pasar el miembro vigente a WindowActions para que vuelva a validar el destino. La vista podrá resolver el descriptor de icono con los proveedores ya existentes.
