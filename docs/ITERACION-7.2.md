# Iteración 7.2 · Grupos en FloatingDock

FloatingDock proyecta cada `ApplicationGroup.Key` en un `GroupBarItem`, un botón y un menú de ventanas. Los lanzadores fijados siguen el orden del catálogo. La sección «Ventanas abiertas» contiene los grupos temporales. Una identidad desconocida conserva la clave de su propia instancia. Se utiliza el modelo local de 7.1 y el formato existente de perfiles.

| Ventanas | Botón | Clic o Intro |
| --- | --- | --- |
| Ninguna | Lanzador fijado | Ejecuta el lanzador |
| Una | Un punto inferior | Activa la ventana o solicita restauración si está minimizada |
| Varias | Dos puntos inferiores | Abre el selector |

El punto superior señala que una ventana del grupo está activa. La raya inferior derecha aparece cuando todas están minimizadas. En un grupo mixto se conserva el indicador de actividad si corresponde. La descripción accesible y el tooltip indican el total y cuántas están minimizadas. El menú identifica cada estado por ventana. Al cerrar la última ventana, un fijado vuelve al estado de lanzador y un temporal desaparece.

El selector usa un menú WinForms con una fila por instancia. Las flechas recorren la lista, Intro elige y Escape cierra el menú. Las filas numeradas distinguen títulos repetidos. Se abrevia el texto que excede el ancho disponible y se conserva el título completo en el nombre accesible. El menú contextual de un grupo múltiple coloca Activar, Minimizar o Restaurar dentro de la fila de la ventana correspondiente. Los títulos pertenecen a la sesión en memoria.

### Actualización y recursos

Los eventos del tracker pendientes comparten una notificación al hilo WinForms. El dock concilia la revisión más reciente. Los cambios de foco conservan los controles y las imágenes. Los cambios de tamaño o de composición actualizan la disposición. Una selección captura HWND, PID, TID y generación observada. El dock comprueba la pertenencia actual y el trabajador verifica la instancia antes de delegar en WindowActions, que aplica sus validaciones nativas. Una desaparición observada descarta la selección. Un ciclo completo de cierre y reutilización que Windows y el tracker no alcancen a distinguir sigue sujeto a los límites de identidad de 7.1.

Los iconos configurados por perfil o tema tienen prioridad. Para los grupos temporales se consultan como máximo dos iconos nativos a la vez, fuera del hilo gráfico. Las imágenes sustituidas, filas, menús, tooltips asociados y botones se liberan al retirarlos. El cierre cancela el trabajo pendiente. La integración se activa por eventos.

### Validación reproducible

Con el SDK .NET 10 y Windows x64, compilar con `dotnet build TaskbarStudio.slnx -c Release -p:PlatformTarget=x64`. Ejecutar el binario Release de Phase0.Tests, luego Phase1.Tests sin argumentos y después Phase1.Tests con `--grouping`, `--group-smoke` y `--resource-smoke`, en ese orden. Completar con `git diff --check`.

El smoke de grupos usa controles WinForms, disposición y menús reales. Alimenta el tracker con ventanas de prueba, registra las acciones en un servicio simulado y simula las reservas de AppBar. Los perfiles e iconos utilizados por los tests son temporales.

### Comprobación manual en Windows 11

1. Abrir el FloatingDock de Release. En modo flotante, pulsar un lanzador fijado sin ventanas y comprobar el indicador tras el lanzamiento.
2. Abrir dos ventanas independientes de la misma aplicación con documentos de prueba. Usar Tab e Intro para abrir el selector y elegir la segunda con las flechas. Comprobar que Windows trae al frente el documento correcto. Repetir mediante el mouse.
3. Minimizar una ventana desde su fila del menú contextual. Revisar los indicadores y restaurarla desde el selector. Con el menú abierto, cerrar una de las ventanas de prueba y comprobar que desaparece su fila o se cierra el selector cuando queda una.
4. Probar Minimal Light y Minimal Dark, un icono personalizado y un perfil que oculte el lanzador de la aplicación abierta. El grupo debe conservar sus ventanas al cambiar entre temporal y fijado. Comprobar la lectura de las filas con Narrador si se utiliza.
5. Alternar entre modo flotante y AppBar experimental desde el menú del dock. Abrir el selector cerca de un borde y, si se dispone de dos monitores, repetir con distinta escala. Volver a modo flotante, cerrar el dock y comprobar la recuperación del área de trabajo.
