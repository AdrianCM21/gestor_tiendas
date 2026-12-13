# Instalador de desarrollo

El perfil inicial permite comprobar la conexión entre una terminal WPF, el servicio y una instancia de PostgreSQL. Los módulos del negocio se incorporarán sobre esta base.

## Punto de pausa

- La solución de escritorio, servicio y contratos compila en modo Release. La pantalla disponible comprueba la conexión y muestra si el servicio puede acceder a PostgreSQL.
- F00 quedó cerrada por decisión del usuario. Pasaron las dos pruebas HTTP con PostgreSQL 16.15 temporal y tres de los cuatro casos de escritorio en Wine 10. Quedó sin confirmar el caso de dirección errónea. [Plan de desarrollo](../../plan-desarrollo-por-fases.md)
- El instalador de laboratorio 0.1.1 se compiló con Inno Setup 7.1.1 en Wine 10. Está en `app/artifacts/windows/0.1.1/GestionTiendas-Setup.exe` junto a su SHA-256.

## Compilar

Desde Linux, con el SDK de .NET 10 y PowerShell 7, preparar la publicación con el ZIP **PostgreSQL 16.16-4 para Windows x64**. El script comprueba su SHA-256. [Archivo de PostgreSQL](https://get.enterprisedb.com/postgresql/postgresql-16.16-4-windows-x64-binaries.zip) · [SHA-256 publicado por EDB](https://get.enterprisedb.com/postgresql/postgresql-16.16-4-windows-x64-binaries.zip.sha256)

```bash
pwsh -File app/instalador/Compilar.ps1 -Version 0.1.1 \
  -ArchivoPostgres /ruta/postgresql-16.16-4-windows-x64-binaries.zip -SoloPreparar
```

Para generar `app/artifacts/windows/0.1.1/GestionTiendas-Setup.exe`, reemplazá `-SoloPreparar` por `-CompiladorInno /ruta/ISCC.exe -RedistribuibleVc /ruta/vc_redist.x64.exe`. Indicá el perfil de Wine que contiene la instalación de Inno Setup en `WINEPREFIX`. PostgreSQL importa el runtime de Visual C++ x64, que el instalador incluye para el modo PC principal. Al reinstalar, elegí el mismo modo. [Redistribuible de Microsoft](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist)

## Probar una PC principal en Wine

- Usar Wine 11 para las pruebas de F01. Wine 10.0 falla al preparar la base con la autenticación SCRAM que usa el servicio .NET. [Soporte PBKDF2 en Wine](https://www.winehq.org/news/2025042001)
- En un perfil limpio de Wine y sin acceso a internet, instalar en modo **PC principal**. Abrir el acceso directo, pulsar **Probar conexión** y comprobar que se confirma la disponibilidad de la base.
- Reiniciar el perfil y consultar `http://127.0.0.1:5184/api/v1/estado` antes de abrir la aplicación y después de cerrarla. En ambos momentos debe responder HTTP 200 con `baseDisponible: true`.
- El instalador registra `GestionTiendasPostgreSQL` y `GestionTiendas`. PostgreSQL usa el puerto local 55432. El clúster y `servicio.json` se guardan en `ProgramData/GestionTiendas`.

## Antes de distribuir a clientes

Inno Setup solicita una licencia para uso comercial. Conservá los avisos de .NET, PostgreSQL y las dependencias del ZIP de EDB. La revisión queda abierta hasta verificar el contenido del paquete final y los términos aplicables al redistribuible de Visual C++. También quedan el respaldo, las migraciones al actualizar y la firma del instalador. [Licencia de Inno Setup](https://jrsoftware.org/inno-setup/purchase) · [Licencia de PostgreSQL](https://www.postgresql.org/about/licence/) · [Avisos de .NET](https://learn.microsoft.com/en-us/dotnet/core/build/distribution-packaging) · [Redistribución de Visual Studio](https://learn.microsoft.com/en-us/visualstudio/releases/2026/redistribution)
