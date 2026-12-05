# Catálogo de iconos de 2.6B

Este inventario registra los PNG suministrados localmente por el propietario. El propietario indicó que los generó con Google Gemini y los seleccionó para Taskbar Studio. Esa procedencia no resuelve por sí sola los permisos de redistribución ni los derechos de marcas de terceros. **Los 61 recursos de estas dos carpetas tienen distribución pública pendiente y no se incluyen en `PublicFallback`.** Los archivos originales permanecen intactos.

Estado de distribución de cada fila: `Pendiente de revisión`; inclusión: solo en la compilación local `LocalFull`, no en el repositorio publicado mientras persista la revisión pendiente. Los nombres de ejecutable son candidatos conservadores; únicamente las asociaciones indicadas en la tabla de aplicaciones están implementadas, por coincidencia exacta de identidad ejecutable y de todos los procesos del grupo. No se usan títulos de ventana.

## Barra de tareas (16 PNG)

| Archivo | Función | Asociación | Marca / derechos | Uso local `LocalFull` |
|---|---|---|---|---|
| `01_inicio.png` | Inicio | Sin acción integrada | Genérico; revisión pendiente | Catálogo disponible, sin botón funcional |
| `02_busqueda.png` | Búsqueda | Control del dock | Genérico; revisión pendiente | Integrado en el recurso Taskbar |
| `03_vista_tareas.png` | Vista de tareas | Sin acción integrada | Diseño de función del sistema; revisión pendiente | Catálogo disponible, sin control |
| `04_widgets.png` | Widgets | Sin acción integrada | Diseño de función del sistema; revisión pendiente | Catálogo disponible, sin control |
| `05_explorador.png` | Explorador | Control/anclaje del Explorador | Puede aludir a producto Windows; revisión pendiente | Integrado en Taskbar |
| `06_ajustes.png` | Configuración | Control del dock | Genérico; revisar semejanza con diseños de terceros | Integrado en Taskbar |
| `07_wifi.png` | Wi-Fi | Control del dock | Genérico; revisión pendiente | Integrado en Taskbar |
| `08_bluetooth.png` | Bluetooth | Sin función implementada | Símbolo genérico; revisión pendiente | Catálogo disponible, no se usa |
| `09_volumen.png` | Volumen | Control del dock | Genérico; revisión pendiente | Integrado en Taskbar |
| `10_bateria.png` | Batería | Sin función implementada | Genérico; revisión pendiente | Catálogo disponible, no se usa |
| `11_notificaciones.png` | Notificaciones | Sin función implementada | Genérico; revisión pendiente | Catálogo disponible, no se usa |
| `12_reloj.png` | Reloj | Control existente usa calendario/clock propio | Genérico; revisión pendiente | Catálogo disponible, no se usa |
| `13_red_ethernet.png` | Ethernet | Estado de conectividad existente | Genérico; revisión pendiente | Catálogo disponible, no se usa como estado dedicado |
| `14_seguridad.png` | Seguridad | Sin acción integrada | Puede evocar productos de seguridad; revisión pendiente | Catálogo disponible, no se usa |
| `15_captura_pantalla.png` | Captura de pantalla | Sin acción integrada | Genérico; revisión pendiente | Catálogo disponible, no se usa |
| `16_energia.png` | Energía | Sin acción integrada | Genérico; revisión pendiente | Catálogo disponible, no se usa |

## Aplicaciones diarias (32 PNG)

| Archivo | Identidad ejecutable aceptada | Posible marca representada | Uso local y estado |
|---|---|---|---|
| `01_word.png` | `winword.exe` | Microsoft Word | Grupo por identidad exacta; distribución pendiente |
| `02_excel.png` | `excel.exe` | Microsoft Excel | Grupo por identidad exacta; distribución pendiente |
| `03_powerpoint.png` | `powerpnt.exe` | Microsoft PowerPoint | Grupo por identidad exacta; distribución pendiente |
| `04_onenote.png` | `onenote.exe` | Microsoft OneNote | Grupo por identidad exacta; distribución pendiente |
| `05_outlook.png` | `outlook.exe`, `olk.exe` | Microsoft Outlook | Grupo por identidad exacta; distribución pendiente |
| `06_pdf.png` | Sin asociación genérica | Formato PDF y posibles marcas | No asociar por extensión; distribución pendiente |
| `07_chatgpt.png` | Sin asociación segura | OpenAI ChatGPT | Proceso empaquetado/host ambiguo; no asociar; pendiente |
| `08_gemini.png` | Sin asociación segura | Google Gemini | Proceso empaquetado/host ambiguo; no asociar; pendiente |
| `09_claude.png` | Sin asociación segura | Anthropic Claude | Proceso empaquetado/host ambiguo; no asociar; pendiente |
| `10_copilot.png` | Sin asociación segura | Microsoft Copilot | Proceso empaquetado/host ambiguo; no asociar; pendiente |
| `11_chrome.png` | Sin asociación | Google Chrome | Host compartido/ambigüedad; no asociar; pendiente |
| `12_edge.png` | Sin asociación | Microsoft Edge | Host compartido/ambigüedad; no asociar; pendiente |
| `13_brave.png` | `brave.exe` | Brave | Grupo por identidad exacta; distribución pendiente |
| `14_firefox.png` | `firefox.exe` | Mozilla Firefox | Grupo por identidad exacta; distribución pendiente |
| `15_whatsapp.png` | `whatsapp.exe` | WhatsApp/Meta | Grupo por identidad exacta; distribución pendiente |
| `16_discord.png` | `discord.exe` | Discord | Grupo por identidad exacta; distribución pendiente |
| `17_telegram.png` | `telegram.exe` | Telegram | Grupo por identidad exacta; distribución pendiente |
| `18_teams.png` | `teams.exe`, `ms-teams.exe` | Microsoft Teams | Grupo por identidad exacta; distribución pendiente |
| `19_zoom.png` | `zoom.exe` | Zoom | Grupo por identidad exacta; distribución pendiente |
| `20_vscode.png` | `code.exe` | Microsoft Visual Studio Code | Grupo por identidad exacta; distribución pendiente |
| `21_terminal.png` | `windowsterminal.exe` | Windows Terminal | Grupo por identidad exacta; distribución pendiente |
| `22_github.png` | `githubdesktop.exe` | GitHub Desktop | Grupo por identidad exacta; distribución pendiente |
| `23_docker.png` | Sin asociación | Docker | Nombres auxiliares/servicio ambiguos; no asociar; pendiente |
| `24_spotify.png` | `spotify.exe` | Spotify | Grupo por identidad exacta; distribución pendiente |
| `25_vlc.png` | `vlc.exe` | VLC | Grupo por identidad exacta; distribución pendiente |
| `26_youtube.png` | Sin asociación | YouTube/Google | Navegador o WebView no identifica el sitio; no asociar; pendiente |
| `27_camara.png` | Sin asociación | Cámara de Windows o fabricante | Paquete/proceso no confirmado; no asociar; pendiente |
| `28_calculadora.png` | Lanzador integrado; grupos empaquetados sin asociación | Calculadora de Windows | Usado en lanzador; identidad de ventanas empaquetadas pendiente |
| `29_calendario.png` | Control del dock | Puede evocar calendario de Windows | Usado como imagen Taskbar; distribución pendiente |
| `30_correo.png` | Sin asociación | Microsoft Mail u otros clientes | Identidad ambigua; no asociar; pendiente |
| `31_notas.png` | `notepad.exe` (grupo solo con identidad/proceso exactos) | Bloc de notas de Windows | Lanzador y asociación exacta de grupo; distribución pendiente |
| `32_papelera.png` | Sin asociación | Papelera de Windows | No es una aplicación ejecutable; no asociar; pendiente |

Las asociaciones implementadas son estrictas, basadas en basename ejecutable exacto y verificación de que todos los miembros del grupo tengan el mismo proceso. La identidad del lanzador y la identidad del grupo no se enlazan si la identidad fiable no está disponible. La prioridad del renderizado existente se conserva: icono explícito del perfil, icono del tema, icono integrado disponible y, finalmente, icono de Windows. Los recursos específicos de aplicación se cargan bajo demanda; el catálogo no decodifica los 61 PNG a la vez al inicio.

## Secuencia de volumen (13 PNG)

| Archivo | Función | Estado | Distribución |
|---|---|---|---|
| `01_volumen_mute.png` | Silencio confirmado | LocalFull selecciona para mute | Pendiente |
| `02_volumen_10.png` | Nivel 10 | Disponible; no corresponde al conjunto activo de cinco niveles | Pendiente |
| `03_volumen_50.png` | Nivel 50 | LocalFull selecciona para nivel bajo/medio | Pendiente |
| `04_volumen_80.png` | Nivel 80 | LocalFull selecciona para nivel alto | Pendiente |
| `05_volumen_100.png` | Nivel 100 | LocalFull selecciona para nivel máximo | Pendiente |
| `06_volumen_10_ascendente.png` | Animación/indicador ascendente, nivel 10 | No se usa como icono estático | Pendiente |
| `07_volumen_50_ascendente.png` | Animación/indicador ascendente, nivel 50 | No se usa como icono estático | Pendiente |
| `08_volumen_80_ascendente.png` | Animación/indicador ascendente, nivel 80 | No se usa como icono estático | Pendiente |
| `09_volumen_100_ascendente.png` | Animación/indicador ascendente, nivel 100 | No se usa como icono estático | Pendiente |
| `10_volumen_10_descendente.png` | Animación/indicador descendente, nivel 10 | No se usa como icono estático | Pendiente |
| `11_volumen_50_descendente.png` | Animación/indicador descendente, nivel 50 | No se usa como icono estático | Pendiente |
| `12_volumen_80_descendente.png` | Animación/indicador descendente, nivel 80 | No se usa como icono estático | Pendiente |
| `13_volumen_100_descendente.png` | Animación/indicador descendente, nivel 100 | No se usa como icono estático | Pendiente |

Los 61 PNG inventariados son 256×256, transparentes y sin duplicados SHA-256 exactos dentro de los paquetes examinados. Los SVG e ICO acompañantes se conservan en sus ubicaciones originales y no se necesitan para este catálogo en tiempo de ejecución.
