using IHFiction.SharedWeb.Configuration;

using Microsoft.Extensions.Options;

namespace IHFiction.SharedWeb.Services;

public sealed class MetadataUrlService(IOptions<SiteUrlOptions> siteUrlOptions)
{
    public Uri BaseUri
    {
        get
        {
            Uri? baseUri = siteUrlOptions.Value.BaseUrl;

            return baseUri is null ? throw new InvalidOperationException("BaseUrl must be configured as an absolute HTTP(S) URL.") : baseUri;
        }
    }

    public string ToAbsolute(string pathOrUrl, bool preserveQueryParameters = false)
    {
        ArgumentNullException.ThrowIfNull(pathOrUrl);

        string normalizedPathOrUrl = pathOrUrl.Trim();

        return normalizedPathOrUrl.Length == 0
            ? BaseUri.ToString()
            : ToAbsolute(new Uri(normalizedPathOrUrl, UriKind.RelativeOrAbsolute), preserveQueryParameters);
    }

    public string ToAbsolute(Uri uri, bool preserveQueryParameters = false)
    {
        ArgumentNullException.ThrowIfNull(uri);

        Uri absoluteUri;
        if (uri.IsAbsoluteUri)
        {
            if (IsHttpScheme(uri))
            {
                absoluteUri = uri;
                return preserveQueryParameters ? absoluteUri.ToString() : RemoveQueryParameters(absoluteUri);
            }

            if (!IsFileScheme(uri))
            {
                throw new InvalidOperationException("Metadata URLs must use HTTP(S) or be relative paths.");
            }

            string path = preserveQueryParameters ? uri.PathAndQuery : uri.AbsolutePath;
            string candidate = string.IsNullOrWhiteSpace(path)
                ? "/"
                : string.Concat(path, uri.Fragment);

            absoluteUri = new Uri(BaseUri, candidate);
            return preserveQueryParameters ? absoluteUri.ToString() : RemoveQueryParameters(absoluteUri);
        }

        absoluteUri = new Uri(BaseUri, uri);
        return preserveQueryParameters ? absoluteUri.ToString() : RemoveQueryParameters(absoluteUri);
    }

    public string? ToAbsoluteOrNull(string? pathOrUrl, bool preserveQueryParameters = false)
    {
        return string.IsNullOrWhiteSpace(pathOrUrl)
            ? null
            : ToAbsoluteOrNull(new Uri(pathOrUrl.Trim(), UriKind.RelativeOrAbsolute), preserveQueryParameters);
    }


    public string? ToAbsoluteOrNull(Uri? uri, bool preserveQueryParameters = false)
    {
        return uri is null || (uri.IsAbsoluteUri && !IsSupportedAbsoluteScheme(uri))
            ? null
            : ToAbsolute(uri, preserveQueryParameters);
    }

    private static string RemoveQueryParameters(Uri uri)
    {
        UriBuilder builder = new(uri)
        {
            Query = string.Empty
        };

        return builder.Uri.ToString();
    }

    private static bool IsSupportedAbsoluteScheme(Uri uri)
    {
        return IsHttpScheme(uri) || IsFileScheme(uri);
    }


    private static bool IsHttpScheme(Uri uri)
    {
        return string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
    }


    private static bool IsFileScheme(Uri uri)
    {
        return string.Equals(uri.Scheme, Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase);
    }

}
