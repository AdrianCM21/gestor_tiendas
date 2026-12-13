# Pruebas del gestor

## F00-01 · Estado del servicio

Desde la carpeta que contiene `app/`:

```text
dotnet test app/GestionTiendas.slnx -c Release
```

El proyecto `GestionTiendas.Integracion` levanta el servicio en el servidor de pruebas de ASP.NET Core. La prueba sin conexión configurada debe devolver HTTP 503 con la versión del contrato. Para verificar la caída y la recuperación contra PostgreSQL real, configurá `GESTION_TIENDAS_POSTGRES_BIN` con la carpeta que contiene `initdb` y `pg_ctl`.

```bash
export GESTION_TIENDAS_POSTGRES_BIN=/usr/lib/postgresql/16/bin
dotnet test app/GestionTiendas.slnx -c Release
```

Ajustá la versión y la ruta según la instalación. Ejecutá las pruebas con un usuario normal que pueda abrir un puerto local. La suite inicia una instancia aislada en una carpeta temporal propia y un puerto libre de loopback, y la detiene y limpia al terminar. El servicio de pruebas permanece en ejecución durante la secuencia **200 → 503 → 200**. Si la variable está ausente, el caso con PostgreSQL real queda omitido de forma explícita.

Para ejecutar un caso individual:

```text
dotnet test app/tests/GestionTiendas.Integracion/GestionTiendas.Integracion.csproj -c Release --filter "FullyQualifiedName~ConPostgresReal"
```

## F00-02 · Escritorio con Wine sobre Linux

Este es el flujo de pruebas de escritorio del proyecto. La prueba automatizada abre WPF en un escritorio Xvfb aislado, usa preferencias temporales y verifica los mensajes de la pantalla. El servidor HTTP simulado escucha en loopback. F00-01 cubre por separado el servicio con PostgreSQL real.

Requiere `wine64`, `Xvfb`, `xdotool`, `xwininfo`, `ffmpeg`, `tesseract`, `pwsh` y Python 3 con Pillow. Desde la carpeta que contiene `app/`:

```bash
dotnet publish app/src/GestionTiendas.Desktop/GestionTiendas.Desktop.csproj -c Release -r win-x64 --self-contained true -o app/artifacts/f00-wpf
python3 app/tests/wine/probar_conexion.py app/artifacts/f00-wpf/GestionTiendas.Desktop.exe
```

El resultado esperado es **4 de 4 escenarios aprobados en Linux con Wine**. Las capturas y registros quedan en `app/artifacts/f00-02-wine/`. También podés abrir WPF con Wine y usar **Probar conexión** en los mismos escenarios.

| Entrada o estado | Resultado esperado |
| --- | --- |
| Servicio disponible con PostgreSQL | La pantalla confirma que la base del negocio está disponible. |
| Servicio disponible que devuelve 503 | La pantalla indica que respondió el servicio y que la base no está disponible. |
| Dirección mal escrita, puerto cerrado o servicio apagado | La pantalla indica cómo corregir la dirección o revisar la conexión. |
| Un servicio de prueba que responde `{"version":"0.0","baseDisponible":true}` en `/api/v1/estado` | La pantalla indica que la terminal y el servicio necesitan versiones compatibles. |

Registrá los mensajes que aparecieron, la versión probada y el entorno. El resultado de los tests HTTP y la compilación WPF sirven como evidencia separada de la ejecución de esta pantalla.

### Prueba visual en Linux con Wine

Desde la carpeta que contiene `app/`, con la aplicación publicada para `win-x64`, ejecutá en Bash:

```bash
export WINEPREFIX="$PWD/app/artifacts/wine-f00"
export WINEDLLOVERRIDES='mscoree=b;mshtml='
wine64 cmd.exe /c ver
wine64 "$PWD/app/artifacts/f00-wpf/GestionTiendas.Desktop.exe"
```

El primer comando de Wine prepara el perfil y puede tardar en una instalación nueva. El perfil concentra la configuración de esta prueba en `app/artifacts/`.
