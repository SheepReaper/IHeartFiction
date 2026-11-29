using System.Text;

using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.Net.Http.Headers;

namespace IHFiction.WebClient.Features.Reading;

internal sealed class MarkdownResponseMiddleware(RequestDelegate next)
{
    private const string ContentSignal = "ai-train=no, search=yes, ai-input=yes";

    public async Task InvokeAsync(HttpContext context, HtmlToMarkdownConverter converter)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!HttpMethods.IsGet(context.Request.Method)
            || context.GetEndpoint()?.Metadata.GetMetadata<ComponentTypeMetadata>() is null)
        {
            await next(context);
            return;
        }

        context.Response.OnStarting(() =>
        {
            MergeVary(context.Response.Headers);
            return Task.CompletedTask;
        });

        if (!MarkdownRequestNegotiator.PrefersMarkdown(context.Request))
        {
            await next(context);
            return;
        }

        Stream originalBody = context.Response.Body;
        await using MemoryStream bufferedBody = new();
        context.Response.Body = bufferedBody;
        context.Items[MarkdownRequestNegotiator.HttpContextItemKey] = true;

        try
        {
            await next(context);

            bufferedBody.Position = 0;

            if (context.Response.StatusCode != StatusCodes.Status200OK
                || !IsHtml(context.Response.ContentType))
            {
                await bufferedBody.CopyToAsync(originalBody, context.RequestAborted);
                return;
            }

            using StreamReader reader = new(bufferedBody, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
            string html = await reader.ReadToEndAsync(context.RequestAborted);
            string? markdown = converter.Convert(html);

            if (markdown is null)
            {
                bufferedBody.Position = 0;
                await bufferedBody.CopyToAsync(originalBody, context.RequestAborted);
                return;
            }

            context.Response.ContentType = "text/markdown; charset=utf-8";
            context.Response.ContentLength = null;
            context.Response.Headers["Content-Signal"] = ContentSignal;
            MergeVary(context.Response.Headers);

            await originalBody.WriteAsync(Encoding.UTF8.GetBytes(markdown), context.RequestAborted);
        }
        finally
        {
            context.Response.Body = originalBody;
        }
    }

    private static bool IsHtml(string? contentType)
    {
        return MediaTypeHeaderValue.TryParse(contentType, out MediaTypeHeaderValue? parsed)
        && string.Equals(parsed.MediaType.Value, "text/html", StringComparison.OrdinalIgnoreCase);
    }


    private static void MergeVary(IHeaderDictionary headers)
    {
        List<string> values = [.. headers.Vary
            .SelectMany(static value => value?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [])
            .Distinct(StringComparer.OrdinalIgnoreCase)];

        if (values.Contains("*"))
        {
            headers.Vary = "*";
            return;
        }

        if (!values.Any(static value => value.Equals(HeaderNames.Accept, StringComparison.OrdinalIgnoreCase)))
        {
            values.Add(HeaderNames.Accept);
        }


        headers.Vary = string.Join(", ", values);
    }
}
