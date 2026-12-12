using System.Net;

namespace ModEasyHub.Core.Tests.TestDoubles;

/// <summary>Devuelve una respuesta programada y registra la última petición. Nunca usa la red.</summary>
public sealed class FakeHttpHandler : HttpMessageHandler
{
    /// <summary>Construye la respuesta para cada petición. Por defecto, 200 sin contenido.</summary>
    public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } =
        _ => new HttpResponseMessage(HttpStatusCode.OK);

    /// <summary>Si se asigna, la petición lanza esta excepción (fallo de red).</summary>
    public Exception? Throw { get; set; }

    public HttpRequestMessage? LastRequest { get; private set; }

    public int Calls { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Calls++;
        LastRequest = request;
        cancellationToken.ThrowIfCancellationRequested();
        if (Throw is not null)
            throw Throw;
        var response = Respond(request);
        response.RequestMessage = request;
        return Task.FromResult(response);
    }

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK, string? etag = null)
    {
        var response = new HttpResponseMessage(status) { Content = new StringContent(json) };
        if (etag is not null)
            response.Headers.ETag = System.Net.Http.Headers.EntityTagHeaderValue.Parse(etag);
        return response;
    }
}
