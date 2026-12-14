using System.Net;
using System.Text;

namespace Octopus.OpenFeature.Provider.Tests;

/// <summary>
/// Stands in for the handler an application would configure with its proxy and certificate trust.
/// Records every request and answers the check and evaluations endpoints with canned responses.
/// </summary>
class RecordingHttpMessageHandler : HttpMessageHandler
{
    public const string CheckPath = "/api/feature-flags/check/v4/";
    public const string EvaluationsPath = "/api/feature-flags/evaluations/v4/";
    public const string FlagSlug = "my-flag";

    static readonly byte[] ContentHash = [0x01, 0x02];

    public List<HttpRequestMessage> Requests { get; } = [];
    public bool IsDisposed { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);

        var response = request.RequestUri!.AbsolutePath switch
        {
            EvaluationsPath => Evaluations(),
            CheckPath => Json($$"""{"contentHash":"{{Convert.ToBase64String(ContentHash)}}"}"""),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        };

        return Task.FromResult(response);
    }

    static HttpResponseMessage Evaluations()
    {
        var response = Json($$"""[{"slug":"{{FlagSlug}}","value":true,"reason":"The flag is enabled for this environment."}]""");
        response.Headers.Add("ContentHash", Convert.ToBase64String(ContentHash));
        return response;
    }

    static HttpResponseMessage Json(string body)
        => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        base.Dispose(disposing);
    }
}
