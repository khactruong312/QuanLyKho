using System.Net;
using System.Text.RegularExpressions;

internal sealed class HttpSession : IDisposable
{
    private readonly HttpClientHandler handler = new() { AllowAutoRedirect = false, CookieContainer = new CookieContainer() };
    internal HttpClientHandler Handler => handler;
    internal HttpClient Client { get; }

    internal HttpSession(Uri address, TimeSpan? timeout = null)
    {
        Client = new HttpClient(handler) { BaseAddress = address, Timeout = timeout ?? TimeSpan.FromSeconds(20) };
    }

    internal Task<HttpResponseMessage> GetAsync(string path) => Client.GetAsync(path);

    internal async Task<(HttpResponseMessage Response, string Html)> PageAsync(string path)
    {
        var response = await GetAsync(path);
        return (response, await response.Content.ReadAsStringAsync());
    }

    internal async Task<HttpResponseMessage> PostAsync(string path, Dictionary<string, string> fields, bool antiforgery = true, string? formPath = null)
    {
        if (antiforgery)
        {
            var (page, html) = await PageAsync(formPath ?? path);
            if (page.StatusCode != HttpStatusCode.OK)
                throw new AuthTestFailure($"Không đọc được form {formPath ?? path}: {(int)page.StatusCode}.");
            fields["__RequestVerificationToken"] = Token(html);
        }
        return await Client.PostAsync(path, new FormUrlEncodedContent(fields));
    }

    /// <summary>Gửi một tệp (multipart) kèm Anti-forgery Token lấy từ trang <paramref name="formPath"/>.</summary>
    internal async Task<HttpResponseMessage> UploadAsync(string path, string field, string fileName, byte[] data, string formPath)
    {
        var (page, html) = await PageAsync(formPath);
        if (page.StatusCode != HttpStatusCode.OK)
            throw new AuthTestFailure($"Không đọc được form {formPath}: {(int)page.StatusCode}.");
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent(Token(html)), "__RequestVerificationToken");
        var file = new ByteArrayContent(data);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
        content.Add(file, field, fileName);
        return await Client.PostAsync(path, content);
    }

    internal Task<HttpResponseMessage> LoginAsync(string login, string password, string? returnUrl = null)
        => PostAsync("/Account/Login", new()
        {
            ["Login"] = login,
            ["Password"] = password,
            ["RememberMe"] = "false",
            ["ReturnUrl"] = returnUrl ?? "/"
        });

    internal static string Token(string html)
    {
        foreach (Match input in Regex.Matches(html, "<input\\b[^>]*>", RegexOptions.IgnoreCase))
        {
            var attributes = Attributes(input.Value);
            if (attributes.TryGetValue("name", out var name) && name == "__RequestVerificationToken"
                && attributes.TryGetValue("value", out var value))
                return value;
        }
        throw new AuthTestFailure("Form không có Anti-forgery Token.");
    }

    internal static Dictionary<string, string> Form(string html)
    {
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match input in Regex.Matches(html, "<input\\b[^>]*>", RegexOptions.IgnoreCase))
        {
            var attributes = Attributes(input.Value);
            if (!attributes.TryGetValue("name", out var name)) continue;
            attributes.TryGetValue("type", out var type);
            if (type is "submit" or "button" or "password") continue;
            if (type is "checkbox" or "radio")
            {
                if (Regex.IsMatch(input.Value, "\\bchecked(?:\\s|=|>)", RegexOptions.IgnoreCase))
                    fields[name] = attributes.GetValueOrDefault("value", "true");
                else if (!fields.ContainsKey(name)) fields[name] = "false";
                continue;
            }
            if (!fields.ContainsKey(name)) fields[name] = attributes.GetValueOrDefault("value", "");
        }
        foreach (Match select in Regex.Matches(html, "<select\\b(?<attributes>[^>]*)>(?<options>.*?)</select>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
        {
            var attributes = Attributes(select.Groups["attributes"].Value);
            if (!attributes.TryGetValue("name", out var name)) continue;
            var options = Regex.Matches(select.Groups["options"].Value, "<option\\b(?<attributes>[^>]*)>", RegexOptions.IgnoreCase);
            var selected = options.Cast<Match>().FirstOrDefault(option => Regex.IsMatch(option.Value, "\\bselected(?:\\s|=|>)", RegexOptions.IgnoreCase)) ?? options.Cast<Match>().FirstOrDefault();
            if (selected is not null) fields[name] = Attributes(selected.Groups["attributes"].Value).GetValueOrDefault("value", "");
        }
        return fields;
    }

    private static Dictionary<string, string> Attributes(string html)
    {
        var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match attribute in Regex.Matches(html, "(?<key>[\\w:-]+)\\s*=\\s*(?:\"(?<value>[^\"]*)\"|'(?<value>[^']*)')"))
            attributes[attribute.Groups["key"].Value] = WebUtility.HtmlDecode(attribute.Groups["value"].Value);
        return attributes;
    }

    public void Dispose() => Client.Dispose();
}

internal sealed class AuthTestFailure(string message) : Exception(message);
