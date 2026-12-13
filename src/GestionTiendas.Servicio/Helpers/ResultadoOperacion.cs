using GestionTiendas.Contratos.Acceso;

namespace GestionTiendas.Servicio.Helpers;

public readonly record struct ResultadoOperacion<T>(int CodigoHttp, T? Datos, string? Error)
{
    public static ResultadoOperacion<T> Ok(T datos) => new(StatusCodes.Status200OK, datos, null);
    public static ResultadoOperacion<T> Creado(T datos) => new(StatusCodes.Status201Created, datos, null);
    public static ResultadoOperacion<T> Fallo(int codigoHttp, string error) => new(codigoHttp, default, error);

    public IResult ComoRespuesta() => Error is null
        ? Results.Json(Datos, statusCode: CodigoHttp)
        : Results.Json(new ErrorApi(Error), statusCode: CodigoHttp);
}
