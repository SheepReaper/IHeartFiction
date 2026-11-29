using System.Globalization;
using System.Text;

namespace IHFiction.SharedWeb;

public partial class FictionApiClient
{
    public async Task<HttpResponseMessage> GetStoryCoverResponseAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, BuildStoryCoverUri(id));

        HttpResponseMessage response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        return response;
    }

    private Uri BuildStoryCoverUri(string id)
    {
        StringBuilder urlBuilder = new();
        urlBuilder.Append("stories/");
        urlBuilder.Append(Uri.EscapeDataString(ConvertToString(id, CultureInfo.InvariantCulture)));
        urlBuilder.Append("/cover");

        return new Uri(urlBuilder.ToString(), UriKind.RelativeOrAbsolute);
    }
}