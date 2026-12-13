#define Nombre "Gestion de tiendas"
#define Servicio "GestionTiendas"
#define ServicioPg "GestionTiendasPostgreSQL"

[Setup]
AppId={{6C861AC5-4945-4370-BECC-81B27F548263}
AppName={#Nombre}
AppVersion={#Version}
DefaultDirName={autopf}\GestionTiendas
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
OutputDir={#Paquete}
OutputBaseFilename=GestionTiendas-Setup
SetupIconFile=..\src\GestionTiendas.Desktop\Recursos\icono.ico
UninstallDisplayIcon={app}\Desktop\GestionTiendas.Desktop.exe
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
UsePreviousSetupType=yes

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Types]
Name: "principal"; Description: "PC principal"
Name: "terminal"; Description: "Terminal adicional"

[Components]
Name: "escritorio"; Description: "Aplicacion de escritorio"; Types: principal terminal; Flags: fixed
Name: "principal"; Description: "Servicio local y PostgreSQL"; Types: principal; Flags: fixed

[Files]
Source: "{#Paquete}\Desktop\*"; DestDir: "{app}\Desktop"; Flags: ignoreversion recursesubdirs createallsubdirs; Components: escritorio
Source: "{#Paquete}\Servicio\*"; DestDir: "{app}\Servicio"; Flags: ignoreversion recursesubdirs createallsubdirs; Components: principal
Source: "{#Paquete}\PostgreSQL\*"; DestDir: "{app}\PostgreSQL"; Flags: ignoreversion recursesubdirs createallsubdirs; Components: principal
Source: "{#Paquete}\Prerequisitos\vc_redist.x64.exe"; Flags: dontcopy

[Icons]
Name: "{commonprograms}\Gestion de tiendas"; Filename: "{app}\Desktop\GestionTiendas.Desktop.exe"

[Registry]
Root: HKLM; Subkey: "Software\GestionTiendas"; ValueType: string; ValueName: "Modo"; ValueData: "{code:ModoElegido}"; Flags: uninsdeletevalue

[Code]
const
  SCMConectar = $0001;
  ServicioCambiarConfiguracion = $0002;
  ServicioInicioAutomatico = 2;
  ServicioSinCambio = $FFFFFFFF;

var
  ModoInstalado: String;
  ReinicioPendiente: Boolean;
  PreparacionFallida: Boolean;

function OpenSCManager(Equipo, Base: NativeUInt; Acceso: Cardinal): THandle;
  external 'OpenSCManagerW@advapi32.dll stdcall';
function OpenService(Gestor: THandle; Nombre: String; Acceso: Cardinal): THandle;
  external 'OpenServiceW@advapi32.dll stdcall';
function ChangeServiceConfig(Servicio: THandle; Tipo, Inicio, Error: Cardinal;
  Ejecutable: String; Grupo, Etiqueta, Dependencias: NativeUInt;
  Cuenta, Clave: String; NombreVisible: NativeUInt): Integer;
  external 'ChangeServiceConfigW@advapi32.dll stdcall';
function CloseServiceHandle(Servicio: THandle): Integer;
  external 'CloseServiceHandle@advapi32.dll stdcall';

function ModoElegido(Parametro: String): String;
begin
  if WizardIsComponentSelected('principal') then Result := 'principal'
  else Result := 'terminal';
end;

function Ejecutar(Programa, Argumentos: String): Boolean;
var
  Codigo: Integer;
  Salida: TExecOutput;
  I: Integer;
begin
  Result := ExecAndCaptureOutput(ExpandConstant(Programa), Argumentos, '', SW_HIDE,
    ewWaitUntilTerminated, Codigo, Salida) and (Codigo = 0);
  for I := 0 to GetArrayLength(Salida.StdErr) - 1 do Log(Salida.StdErr[I]);
  if not Result then
  begin
    Log(Programa + ' devolvio el codigo ' + IntToStr(Codigo) + '.');
    for I := 0 to GetArrayLength(Salida.StdOut) - 1 do Log(Salida.StdOut[I]);
  end;
end;

function AdministrarServicio(Comando: String): Boolean;
begin
  Result := Ejecutar('{sys}\sc.exe', Comando);
end;

procedure ConfigurarServicioExistente(Nombre, Ejecutable, Cuenta: String);
var
  Gestor, Servicio: THandle;
begin
  Gestor := OpenSCManager(0, 0, SCMConectar);
  if Gestor = 0 then
    RaiseException('No se pudo abrir el gestor de servicios. Codigo: ' + IntToStr(DLLGetLastError));
  try
    Servicio := OpenService(Gestor, Nombre, ServicioCambiarConfiguracion);
    if Servicio = 0 then
      RaiseException('No se pudo abrir ' + Nombre + '. Codigo: ' + IntToStr(DLLGetLastError));
    try
      if ChangeServiceConfig(Servicio, ServicioSinCambio, ServicioInicioAutomatico, ServicioSinCambio,
        Ejecutable, 0, 0, 0, Cuenta, '', 0) = 0 then
        RaiseException('No se pudo configurar ' + Nombre + '. Codigo: ' + IntToStr(DLLGetLastError));
    finally
      CloseServiceHandle(Servicio);
    end;
  finally
    CloseServiceHandle(Gestor);
  end;
end;

function EsperarServicio(Nombre, Estado: String): Boolean;
begin
  Result := Ejecutar('{app}\Servicio\GestionTiendas.Servicio.exe',
    '--esperar-servicio ' + Nombre + ' ' + Estado);
end;

function DetenerServicio(Nombre: String): Boolean;
begin
  Result := True;
  if not AdministrarServicio('query ' + Nombre) then Exit;
  AdministrarServicio('stop ' + Nombre);
  Result := EsperarServicio(Nombre, 'Stopped');
end;

procedure InitializeWizard;
begin
  RegQueryStringValue(HKLM, 'Software\GestionTiendas', 'Modo', ModoInstalado);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if (ModoInstalado <> '') and (ModoElegido('') <> ModoInstalado) then
    Result := 'La actualizacion debe conservar el modo instalado.'
  else if ModoElegido('') = 'principal' then
  begin
    if not DetenerServicio('{#Servicio}') then
      Result := 'No se pudo detener Gestion de tiendas.'
    else if not DetenerServicio('{#ServicioPg}') then
      Result := 'No se pudo detener PostgreSQL.';
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Ejecutable, Datos, BinariosPg, ArgumentosPg: String;
  Codigo: Integer;
begin
  if (CurStep <> ssPostInstall) or (ModoElegido('') <> 'principal') then Exit;
  PreparacionFallida := True;

  ExtractTemporaryFile('vc_redist.x64.exe');
  if not Exec(ExpandConstant('{tmp}\vc_redist.x64.exe'), '/install /quiet /norestart', '',
    SW_HIDE, ewWaitUntilTerminated, Codigo) or
    ((Codigo <> 0) and (Codigo <> 1638) and (Codigo <> -2147023258) and (Codigo <> 3010)) then
    RaiseException('No se pudo instalar el runtime de Visual C++ x64.');
  ReinicioPendiente := Codigo = 3010;

  Ejecutable := ExpandConstant('{app}\Servicio\GestionTiendas.Servicio.exe');
  BinariosPg := ExpandConstant('{app}\PostgreSQL\bin');
  Datos := ExpandConstant('{commonappdata}\GestionTiendas');
  if not Ejecutar('{app}\Servicio\GestionTiendas.Servicio.exe',
    '--preparar-postgresql "' + BinariosPg + '" "' + Datos + '"') then
    RaiseException('No se pudo preparar la base local de PostgreSQL.');

  ArgumentosPg := ' -N "{#ServicioPg}" -D "' + Datos + '\pgdata"';
  if AdministrarServicio('query {#ServicioPg}') then
    ConfigurarServicioExistente('{#ServicioPg}',
      '"' + BinariosPg + '\pg_ctl.exe" runservice' + ArgumentosPg + ' -w', 'NT AUTHORITY\NetworkService')
  else if not Ejecutar('{app}\PostgreSQL\bin\pg_ctl.exe',
    'register' + ArgumentosPg + ' -S auto -U "NT AUTHORITY\NetworkService"') then
    RaiseException('No se pudo registrar el servicio de PostgreSQL.');
  if not AdministrarServicio('failure {#ServicioPg} reset= 86400 actions= restart/5000/restart/15000') then
    RaiseException('No se pudo configurar el reinicio automatico de PostgreSQL.');

  if AdministrarServicio('query {#Servicio}') then
    ConfigurarServicioExistente('{#Servicio}', '"' + Ejecutable + '"', 'NT AUTHORITY\LocalService')
  else if not AdministrarServicio('create {#Servicio} binPath= "\"' + Ejecutable +
    '\"" start= auto obj= "NT AUTHORITY\LocalService" depend= {#ServicioPg}') then
    RaiseException('No se pudo registrar el servicio de Gestion de tiendas.');

  if not AdministrarServicio('failure {#Servicio} reset= 86400 actions= restart/5000/restart/15000') then
    RaiseException('No se pudo configurar el reinicio automatico del servicio.');

  if not AdministrarServicio('start {#Servicio}') or not EsperarServicio('{#Servicio}', 'Running') then
    RaiseException('No se pudo iniciar el servicio de Gestion de tiendas.');
  PreparacionFallida := False;
end;

function GetCustomSetupExitCode: Integer;
begin
  Result := 0;
  if PreparacionFallida then Result := 10;
end;

function NeedRestart: Boolean;
begin
  Result := ReinicioPendiente;
end;

function InitializeUninstall: Boolean;
begin
  Result := True;
  if not RegQueryStringValue(HKLM, 'Software\GestionTiendas', 'Modo', ModoInstalado) or
     (ModoInstalado <> 'principal') then Exit;
  if AdministrarServicio('query {#Servicio}') then
    Result := DetenerServicio('{#Servicio}') and AdministrarServicio('delete {#Servicio}');
  if Result and AdministrarServicio('query {#ServicioPg}') then
    Result := DetenerServicio('{#ServicioPg}') and AdministrarServicio('delete {#ServicioPg}');
end;
