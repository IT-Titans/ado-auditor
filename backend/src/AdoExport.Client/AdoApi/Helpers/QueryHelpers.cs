using System.Text;
using System.Text.Encodings.Web;

namespace AdoExport.Client.AdoApi.Helpers;

public static class QueryHelpers
{
    // UrlEncoder.Default is the encoder QueryString.Create used, so the URLs stay byte-identical.
    // Uri.EscapeDataString is not equivalent: it escapes ( ) * ! and treats lone surrogates differently.
    public static string BuildUrlWithQueryString(string basePath, Dictionary<string, string?> queryParams)
    {
        if (queryParams.Count == 0)
        {
            return basePath;
        }

        var builder = new StringBuilder(basePath);
        var separator = '?';
        foreach (var (key, value) in queryParams)
        {
            builder.Append(separator)
                .Append(UrlEncoder.Default.Encode(key))
                .Append('=')
                .Append(UrlEncoder.Default.Encode(value ?? string.Empty));
            separator = '&';
        }

        return builder.ToString();
    }
}
