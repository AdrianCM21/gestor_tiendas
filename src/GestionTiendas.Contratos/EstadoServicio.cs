namespace GestionTiendas.Contratos;

public sealed record EstadoServicio(string Version, bool BaseDisponible)
{
    public const string Ruta = "/api/v1/estado";
    public const string VersionActual = "1.0";
    public const string DireccionLocal = "http://127.0.0.1:5184";
}
