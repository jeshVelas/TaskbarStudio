# Iteración 2.3B · Panel de audio

El botón **Audio** de FloatingDock abre un panel con la salida multimedia predeterminada, su volumen maestro y el estado de silencio. El deslizador permite elegir del 0 al 100 %. **Silenciar** y **Activar sonido** actúan sobre el mismo endpoint. El engranaje del dock sigue dando acceso a la configuración avanzada de Windows.

## Servicio y contratos de Windows

El proyecto ya disponía de un patrón de lectura de propiedades COM x64 en WindowTracking, del anclaje de ventanas al área de trabajo y de controles accesibles para el dock. El servicio de audio tiene su propio ciclo de vida. Usa la interoperabilidad COM de .NET y el SDK público de Windows, sin paquetes adicionales. [Interfaces de Core Audio](https://learn.microsoft.com/en-us/windows/win32/coreaudio/core-audio-interfaces)

| Componente | Responsabilidad |
|---|---|
| `CoreAudio` | Resuelve `IMMDeviceEnumerator.GetDefaultAudioEndpoint(eRender, eMultimedia)`, obtiene el ID y el nombre descriptivo con `IMMDevice` e `IPropertyStore` y activa `IAudioEndpointVolume`. Al cambiar de ID retira la suscripción anterior y enlaza la nueva. |
| `AudioSession` | Posee el backend en un hilo MTA durante la apertura del panel. Un evento de espera lo despierta por interacción, callback o reanudación. Agrupa las posiciones pendientes del slider y conserva el ID que el usuario tenía a la vista. |
| `AudioPanel` | Muestra las lecturas en el hilo WinForms. Utiliza un `TrackBar` y un botón con nombre accesible. Solo el desplazamiento del usuario o un clic en silencio generan órdenes. Esc devuelve el foco al botón Audio. |

La selección de rol es explícita. En un equipo con roles separados, el panel controla la **salida multimedia de reproducción**. Una propiedad de nombre ausente se muestra como «Salida predeterminada». El escalar de Core Audio usa una curva perceptual de 0 a 1. El porcentaje se redondea para presentarlo y, después de escribir, se vuelve a leer el valor que aceptó el controlador. El nivel y el silencio se consultan por separado. Si el controlador indica que una operación no está implementada, se deshabilita el control afectado. [Dispositivo predeterminado](https://learn.microsoft.com/en-us/windows/win32/api/mmdeviceapi/nf-mmdeviceapi-immdeviceenumerator-getdefaultaudioendpoint) · [Activación](https://learn.microsoft.com/en-us/windows/win32/api/mmdeviceapi/nf-mmdeviceapi-immdevice-activate) · [Nombre descriptivo](https://learn.microsoft.com/en-us/windows/win32/coreaudio/pkey-device-friendlyname) · [Volumen del endpoint](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nn-endpointvolume-iaudioendpointvolume)

## Sincronización, errores y cierre

`IAudioEndpointVolumeCallback` señala cambios de volumen o silencio. `IMMNotificationClient` señala cambios del dispositivo predeterminado, de topología o del nombre. Los callbacks solo señalan trabajo. El hilo propietario vuelve a leer el estado, comprueba la identidad antes de escribir y publica los cambios para la interfaz. Un callback tardío de un dispositivo anterior solo provoca una lectura de la salida actual. Asignar el valor leído al deslizador no inicia una escritura. [Callbacks de volumen](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nn-endpointvolume-iaudioendpointvolumecallback) · [Cambios de dispositivo](https://learn.microsoft.com/en-us/windows/win32/api/mmdeviceapi/nn-mmdeviceapi-immnotificationclient)

Al desconectar la salida, el panel puede pasar a otra predeterminada o mostrar la indisponibilidad y borrar el porcentaje. Al reanudar Windows, se descartan órdenes pendientes y se vuelve a crear el enlace COM. Un rechazo de escritura muestra el error y vuelve a consultar el estado. Si el servicio de audio deja de responder y no emite más eventos, cerrar y reabrir el panel vuelve a intentar la conexión.

Al cerrar se descartan las órdenes en cola. Una llamada que Windows ya está atendiendo puede terminar. El hilo MTA desregistra callbacks, libera sus referencias COM y termina sin hacer esperar al hilo de interfaz. El dock usa el área de trabajo de su monitor para colocar el panel junto a la AppBar o encima/debajo del modo flotante. El cambio de modo, tema o perfil cierra la ventana. La apertura del calendario y de los menús del dock también la cierra.

## Verificación

La compilación Release x64 completó los 11 proyectos con cero errores y cero advertencias. Pasaron Fase 0 (13 pruebas), Fase 1 (30 grupos), ApplicationGrouping (15 pruebas) y los smokes de FloatingDock, WindowActions, AppBar, búsqueda, reloj y calendario, Configuración, bandeja y cierre. Las tres entradas de audio de la tabla terminaron satisfactoriamente. La prueba de posición detectó inicialmente un solapamiento con el margen del dock. Se corrigió usando el borde exterior de la ventana como referencia y se repitió la prueba en ambos modos.

| Entrada de Phase1.Tests | Qué comprueba |
|---|---|
| `--audio` | Tres grupos con dispositivos simulados. Comprueban lectura, escrituras de volumen y silencio, cambios externos sin escrituras de retorno, ráfagas del slider, cambio de ID con una orden pendiente, hardware ausente, desconexión, errores de lectura y escritura, reanudación y liberación en el MTA. El smoke WinForms recorre teclado, foco, temas, perfiles, calendario y posición en flotante y AppBar simulada. |
| `--audio-read-only` | Abre el backend real y lee nombre, porcentaje y silencio. En el equipo de prueba se leyó una salida de altavoces Realtek al **78 %**, con el sonido activo. |
| `--measure-audio` | Abre y cierra el panel con el backend real y perfiles temporales. Espera la finalización de cada sesión y toma muestras del proceso de pruebas. Solo realiza lecturas de audio. |

### Coste observado

Proceso Release x64 de pruebas con un dock, seguimiento de ventanas simulado y backend de audio real. Tras una apertura de calentamiento, cada muestra esperó 0,5 s y midió la diferencia de tiempo de CPU del proceso durante unos 2 s. La memoria y los objetos son lecturas al final de cada intervalo. El cierre de cada ciclo esperó a que el servicio liberase sus recursos.

| Estado | Intervalo (ms) | CPU (ms) | Privada (MiB) | Residente (MiB) | Handles | Hilos | GDI / USER |
|---|---:|---:|---:|---:|---:|---:|---:|
| Cerrado, tras calentamiento | 2015 | 62,5 | 15,94 | 64,15 | 466 | 21 | 36 / 36 |
| Abierto, en reposo | 2003 | 0,0 | 16,42 | 65,96 | 478 | 22 | 40 / 48 |
| Cerrado tras 10 ciclos | 2007 | 1078,1 | 20,57 | 71,83 | 503 | 21 | 36 / 37 |
| Cerrado tras 20 ciclos | 2002 | 328,1 | 24,21 | 76,42 | 533 | 21 | 36 / 37 |
| Cerrado tras GC de diagnóstico | 2015 | 15,6 | 20,00 | 71,36 | 467 | 21 | 36 / 37 |

El contador de CPU del panel abierto no avanzó durante su muestra. Tras los ciclos, aumentaron la memoria y los handles del proceso. El número de hilos y el de objetos GDI volvieron al valor inicial. Una recolección solicitada únicamente por la prueba redujo los handles de 533 a 467. Estas muestras cortas incluyen actividad de WinForms, COM, el runtime y el ejecutable de pruebas. No permiten cuantificar por separado el coste sostenido del panel ni concluir que esté libre de fugas.

## Validación manual del panel

El usuario confirmó que las doce comprobaciones manuales de la Iteración 2.3B fueron satisfactorias.

- Comprobó el dispositivo de salida y su volumen en Windows, modificó el volumen maestro con el deslizador y activó y desactivó el silencio.
- Verificó que el panel reflejaba los cambios realizados con las teclas multimedia de Windows.
- Probó el panel en modo flotante y en AppBar, junto con las funciones anteriores del dock.
- Navegó por teclado, cerró el panel con Escape y comprobó que el botón Audio recuperaba el foco.
- Al terminar, restauró el volumen y el estado de silencio originales.

### Procedimiento de referencia

Desde la raíz del repositorio:

```powershell
.\src\FloatingDock\bin\Release\net10.0-windows\FloatingDock.exe
```

1. Abre **Audio** y anota el dispositivo, el porcentaje y el estado de silencio actuales. Compáralos con el control de volumen de Windows.
2. Con el deslizador enfocado, pulsa la flecha izquierda para bajar el volumen ligeramente. Comprueba el cambio en Windows. Prueba **Silenciar** y **Activar sonido** y verifica ambos estados.
3. Con el panel abierto, usa una tecla multimedia o el control de volumen de Windows. Comprueba que se actualizan el porcentaje y el estado de silencio en Taskbar Studio.
4. Si dispones de dos salidas, elige otra desde Windows y comprueba el nombre y el porcentaje **antes** de mover el deslizador. Comprueba también la reanudación tras suspensión. El dock deja la selección de la salida en manos del usuario.
5. Restaura los valores iniciales y, si cambiaste de dispositivo, la selección original. Prueba Esc, Tab y Mayús+Tab, Minimal Light y Minimal Dark, y el panel en el borde izquierdo de AppBar.

### Pruebas pendientes

- Desconectar físicamente un dispositivo de audio y observar la respuesta del panel.
- Suspender y reanudar Windows con el panel abierto.
- Evaluar el consumo sostenido y las posibles fugas de recursos durante una ejecución prolongada.

La prueba automatizada `--audio` cubre la desconexión y la reanudación mediante dispositivos simulados. Las mediciones de `--measure-audio` corresponden a los intervalos breves de la tabla de coste observado.

En modo exclusivo, un flujo puede omitir los controles implementados por software. Core Audio admite control software en modo compartido aunque el hardware carezca de control físico. [Alcance del control de hardware](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nf-endpointvolume-iaudioendpointvolume-queryhardwaresupport)

Para una futura investigación de conectividad, conviene identificar por separado los contratos de lectura de estado, los permisos y las operaciones que requieren intención explícita del usuario. Las decisiones sobre Wi-Fi y Bluetooth quedan fuera de esta iteración.
