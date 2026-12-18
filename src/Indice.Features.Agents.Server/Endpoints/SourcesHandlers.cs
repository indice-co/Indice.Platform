using System.Net;
using System.Security.Claims;
using System.Text;
using Indice.Features.Agents.Core.Models;
using Indice.Features.Agents.Core.Services;
using Indice.Features.Agents.Server.Services;
using Indice.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Indice.Features.Agents.Server.Endpoints;

internal static class SourcesHandlers
{
    public static async Task<Results<FileContentHttpResult, NotFound, UnauthorizedHttpResult>> GetActualSource(string path, bool? download, ClaimsPrincipal currentUser, HttpResponse response, IDocumentsService documentsService,
        [FromKeyedServices(SourceMarkdownProcessor.ServiceKey)] IMarkdownProcessor markdownProcessor, CancellationToken cancellationToken) {
        var document = await documentsService.FindBySourceAsync($"local://{path}", includeData: true, cancellationToken: cancellationToken);
        
        if (document == null || document.Data == null) {
            return TypedResults.NotFound();
        }
        
        if (document.IsPrivate && !KnowledgeAccess.CanReadPrivate(currentUser)) {
            return TypedResults.Unauthorized();
        }

        if (download != true && IsMarkdown(document)) {
            // Rendered from untrusted content: sandbox the page so no script can run under the app's origin.
            response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; img-src 'self' https: data:; base-uri 'none'; form-action 'none'; sandbox allow-downloads";
            response.Headers.XContentTypeOptions = "nosniff";
            return TypedResults.File(RenderMarkdownPage(document, markdownProcessor), contentType: "text/html; charset=utf-8", lastModified: document.LastModified);
        }

        var contentType = document.ContentType.StartsWith("text", StringComparison.OrdinalIgnoreCase) ? 
                          $"{document.ContentType}; charset=utf-8" : 
                          document.ContentType;
        
        // Implementation for retrieving the actual source document
        return TypedResults.File(document.Data, contentType: contentType,
                                 fileDownloadName: download == true ? document.FileName : null,  // trigger download with content disposition if 'download' query parameter is true
                                 lastModified: document.LastModified);
    }

    public static async Task<Results<ContentHttpResult, NotFound, RedirectHttpResult>> GetActualSourceFavicon(Guid sourceId, ClaimsPrincipal currentUser, IDocumentsService documentsService, IHttpClientFactory httpClientFactory, CancellationToken cancellationToken) {
        var document = await documentsService.FindBySourceAsync(sourceId.ToString(), includeData: false, cancellationToken: cancellationToken);
        
        if (document is null) {
            return TypedResults.NotFound();
        }

        if (document.Source.StartsWith("local://", StringComparison.OrdinalIgnoreCase)) {
            return TypedResults.Redirect("/favicon.ico"); // Favicon retrieval is not supported for local sources
        }
        var httpClient = httpClientFactory.CreateClient("favicon");
        var faviconUrl = await httpClient.GetFaviconUrlAsync(document.Source, cancellationToken: cancellationToken);
        if (string.IsNullOrEmpty(faviconUrl)) {
            return TypedResults.Content(content: GlobeSvg, contentType: "image/svg+xml", contentEncoding: System.Text.Encoding.UTF8);
        }
        
        // Implementation for retrieving the favicon of the actual source document
        return TypedResults.Redirect(faviconUrl, permanent: true);
    }

    public static async Task<Results<ContentHttpResult, RedirectHttpResult>> GetFaviconFor([FromQuery] string? domain, IHttpClientFactory httpClientFactory, CancellationToken cancellationToken) {
        if (string.IsNullOrWhiteSpace(domain)) {
            return TypedResults.Content(content: GlobeSvg, contentType: "image/svg+xml", contentEncoding: System.Text.Encoding.UTF8);
        }

        var input = domain.Contains("://", StringComparison.Ordinal) ? domain : $"https://{domain}";
        if (!Uri.TryCreate(input, UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(uri.Host) ||
            uri.Host.Contains("localhost", StringComparison.OrdinalIgnoreCase) ||
            System.Net.IPAddress.TryParse(uri.Host, out _)) {
            return TypedResults.Content(content: GlobeSvg, contentType: "image/svg+xml", contentEncoding: System.Text.Encoding.UTF8);
        }

        var uriBuilder = new UriBuilder(uri) { Scheme = "https", Port = 443, Path = string.Empty, Query = string.Empty, Fragment = string.Empty };
        var httpClient = httpClientFactory.CreateClient("favicon");
        var faviconUrl = await httpClient.GetFaviconUrlAsync(uriBuilder.ToString(), cancellationToken: cancellationToken);
        if (faviconUrl == null) {
            return TypedResults.Content(content: GlobeSvg, contentType: "image/svg+xml", contentEncoding: System.Text.Encoding.UTF8);
        }
        // Implementation for retrieving the favicon of the actual source document
        return TypedResults.Redirect(faviconUrl, permanent: true);
    }

    private static bool IsMarkdown(SourceDocument document) {
        var mediaType = document.ContentType?.Split(';', 2)[0].Trim();
        return string.Equals(mediaType, "text/markdown", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(mediaType, "text/x-markdown", StringComparison.OrdinalIgnoreCase) ||
               Path.GetExtension(document.FileName) is { } extension &&
               (extension.Equals(".md", StringComparison.OrdinalIgnoreCase) || extension.Equals(".markdown", StringComparison.OrdinalIgnoreCase));
    }

    private static byte[] RenderMarkdownPage(SourceDocument document, IMarkdownProcessor markdownProcessor) {
        string markdown;
        using (var reader = new StreamReader(new MemoryStream(document.Data!), Encoding.UTF8, detectEncodingFromByteOrderMarks: true)) {
            markdown = reader.ReadToEnd();
        }
        var title = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(document.FileName) ? "Source" : document.FileName);
        var html = $$"""
            <!DOCTYPE html>
            <html>
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <meta name="color-scheme" content="light dark">
              <title>{{title}}</title>
              <style>{{MarkdownPageCss}}</style>
            </head>
            <body>
              <header class="source__header">
                <span class="source__name">{{title}}</span>
                <a class="source__download" href="?download=true" title="Download" aria-label="Download">{{DownloadSvg}}</a>
              </header>
              <main class="source__content">
            {{markdownProcessor.Convert(markdown)}}
              </main>
            </body>
            </html>
            """;
        return Encoding.UTF8.GetBytes(html);
    }

    private const string MarkdownPageCss = """
        :root { --fg: #1f2328; --muted: #59636e; --border: #d1d9e0; --bg: #ffffff; --subtle: #f6f8fa; --link: #0969da; }
        @media (prefers-color-scheme: dark) { :root { --fg: #e6edf3; --muted: #9198a1; --border: #3d444d; --bg: #0d1117; --subtle: #151b23; --link: #4493f8; } }
        * { box-sizing: border-box; }
        body { margin: 0; background: var(--bg); color: var(--fg); font: 16px/1.6 -apple-system, BlinkMacSystemFont, "Segoe UI", "Noto Sans", Helvetica, Arial, sans-serif; }
        a { color: var(--link); }
        .source__header { position: sticky; top: 0; display: flex; align-items: center; justify-content: space-between; gap: 1rem; padding: .5rem 1.5rem; background: var(--subtle); border-bottom: 1px solid var(--border); font-size: .875rem; color: var(--muted); }
        .source__name { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
        .source__download { display: inline-flex; color: var(--muted); }
        .source__download:hover { color: var(--link); }
        .source__content { max-width: 960px; margin: 0 auto; padding: 2rem 1.5rem 4rem; overflow-wrap: break-word; }
        h1, h2 { padding-bottom: .3em; border-bottom: 1px solid var(--border); }
        h1, h2, h3, h4, h5, h6 { margin: 1.5em 0 .75em; line-height: 1.25; }
        img { max-width: 100%; }
        hr { border: 0; border-top: 1px solid var(--border); }
        blockquote { margin: 0 0 1em; padding: 0 1em; color: var(--muted); border-left: .25em solid var(--border); }
        code { padding: .2em .4em; font: .875em ui-monospace, SFMono-Regular, Consolas, "Liberation Mono", monospace; background: var(--subtle); border-radius: 6px; }
        pre { padding: 1em; overflow: auto; background: var(--subtle); border-radius: 6px; }
        pre code { padding: 0; background: none; }
        table { display: block; width: max-content; max-width: 100%; overflow: auto; border-collapse: collapse; margin-bottom: 1em; }
        th, td { padding: .375em .8em; border: 1px solid var(--border); }
        tr:nth-child(2n) { background: var(--subtle); }
        """;

    private const string DownloadSvg = """<svg xmlns="http://www.w3.org/2000/svg" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3v12"/><path d="m7 10 5 5 5-5"/><path d="M5 21h14"/></svg>""";

    public const string GlobeSvg = """
        <svg xmlns="http://www.w3.org/2000/svg"
             width="64"
             height="64"
             viewBox="0 0 24 24"
             fill="none"
             stroke="#9AA0A6"
             stroke-width="1.75"
             stroke-linecap="round"
             stroke-linejoin="round">
          <circle cx="12" cy="12" r="9"/>
          <path d="M3 12h18" />
          <path d="M12 3a14 14 0 0 1 0 18"/>
          <path d="M12 3a14 14 0 0 0 0 18"/>
          <path d="M5.6 7.5c2 .8 4.2 1.2 6.4 1.2s4.4-.4 6.4-1.2"/>
          <path d="M5.6 16.5c2-.8 4.2-1.2 6.4-1.2s4.4.4 6.4 1.2"/>
        </svg>        
        """;
}
